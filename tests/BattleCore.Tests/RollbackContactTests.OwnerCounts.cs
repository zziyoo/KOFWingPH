using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed partial class RollbackContactTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task ActiveCountReplacesThePredictedRefireOnBothRecordings(int caster, bool all)
    {
        var source = await ProjectileOwnerCountTests.Compile("last", all);
        var actor = FighterDataLoader.Load(source);
        var roster = new FightRoster(actor, actor);
        const int distance = 27;
        var header = Header with
        {
            Player1 = actor.FighterId, Player2 = actor.FighterId,
            Configuration = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { source, distance })))
        };
        MatchSession Create(Action<PresentationFrame> present) => new(Rules, (_, _) => roster,
            rules => new(0, [FighterState.Create(0, 35, -distance, Facing.Right),
                FighterState.Create(1, 35, distance, Facing.Left)], BattleState.CurrentStateVersion,
                roundTimerRemainingFrames: rules.RoundTimerFrames),
            framePresented: present, stageFactory: _ => new(-160, 160, 0, 20), roundEndOutro: true);

        var expected = new List<Entry>();
        var reference = Create(_ => { });
        var published = new[] { new List<PresentationFrame>(), new List<PresentationFrame>() };
        var clients = published.Select(stream => Create(stream.Add)).ToArray();
        var recordings = new[] { new LocalMatchTimeline(header), new LocalMatchTimeline(header) };
        var seen = new[] { new HashSet<(int, int)>(), new HashSet<(int, int)>() };
        var cable = new Cable((_, frame) => frame == Delay ? Delay + Window : 0);
        for (int round = 1; round <= 2; round++)
        {
            foreach (var match in clients.Append(reference))
                if (round == 1) match.StartMatch(); else match.StartNextRound();
            foreach (var recording in recordings) recording.BeginRound(round, []);
            var rows = new List<Entry>();
            while (reference.State.IsRoundLive)
            {
                int f = rows.Count;
                Assert.InRange(f, 0, 399);
                var input = new FrameInput(f, f == Delay || f == 34 && caster == 0 ? LightKick : None,
                    f == Delay || f == 34 && caster == 1 ? LightKick : None);
                reference.StepExact(1, _ => input);
                var step = reference.CurrentRound!.LastCommittedStep!;
                rows.Add(new(input, step, reference.State, RollbackCheckpoint.ComputeHash(step.State)));
            }

            // Each previous trade is visible for two more ticks. Its pictures
            // neither occupy the gate nor allow a second contact on that ID.
            var events = rows.SelectMany(r => r.Step.Events).ToArray();
            Assert.Equal(Enumerable.Range(7, 12),
                events.Where(e => e.Type == BattleEventType.ProjectileClash).Select(e => e.Frame));
            for (int f = 7; f <= 18; f++)
            {
                var step = rows[f].Step;
                int first = 1 + (f - 7) * 2;
                Assert.Empty(step.State.Projectiles);
                Assert.Equal(first + 2, step.State.NextProjectileId);
                Assert.Equal(new[] { first, first + 1 }, step.ProjectileRemovals!.Select(c => c.ProjectileId));
                Assert.All(step.ProjectileRemovals!, c => Assert.Equal(ProjectileRemovalReason.Cancel, c.Reason));
                Assert.All(step.State.Fighters, ftr => Assert.Equal((35, 20), (ftr.Health, ftr.Power)));
            }
            Assert.Equal(25, rows[38].Step.State.NextProjectileId);
            var hit = Assert.Single(events, e => e.Type == BattleEventType.ProjectileHit);
            Assert.Equal((40, caster, 35), (hit.Frame, hit.SourceFighterId, hit.Amount));
            var old = Assert.Single(rows[40].Step.State.Projectiles);
            Assert.Equal((25, true), (old.ProjectileId, old.HasContact));
            // A knockout masks further damage. The owner's current action
            // still runs, including the conditional controller on the next tick.
            var next = rows[41].Step;
            var removal = Assert.Single(next.ProjectileRemovals!);
            Assert.Equal((25, ProjectileRemovalReason.Hit), (removal.ProjectileId, removal.Reason));
            var fresh = Assert.Single(next.State.Projectiles);
            Assert.Equal((26, caster, false), (fresh.ProjectileId, fresh.OwnerFighterId, fresh.HasContact));
            Assert.Equal((70, 32), (next.State.Fighter(caster).Power, next.State.Fighter(1 - caster).Power));
            Assert.Single(events, e => e.Type == BattleEventType.Knockout);

            void Inspect(int tick, RollbackSession[] sessions, bool delivered)
            {
                if (tick != Delay + Window) return;
                foreach (var s in sessions)
                {
                    int seat = s.LocalSeat;
                    if (!delivered)
                    {
                        Assert.Equal(1, s.ConfirmedFrame);
                        Assert.False(s.CanAdvance);
                        Assert.Equal(expected.Count + 2, recordings[seat].Total);
                        Assert.Single(s.SpeculativeStep(8).Events, e => e.Type == BattleEventType.ProjectileHit);
                        var predicted = s.SpeculativeStep(9);
                        var cue = Assert.Single(predicted.ProjectileRemovals!);
                        Assert.Equal((1, seat, ProjectileRemovalReason.Hit), (cue.ProjectileId, cue.DefinitionOwner, cue.Reason));
                        Assert.Equal(2, Assert.Single(predicted.State.Projectiles).ProjectileId);
                    }
                    else
                    {
                        Assert.Equal(Window, s.LastRollbackLength);
                        Assert.Equal(9, s.ConfirmedFrame);
                        Assert.Equal(expected.Count + 10, recordings[seat].Total);
                        Assert.Empty(s.ConfirmedState.Projectiles);
                        Assert.Equal(7, s.ConfirmedState.NextProjectileId);
                        Assert.False(s.ConfirmedState.RoundOutro.IsActive);
                    }
                }
            }
            RunRound(cable, round, caster, rows, clients, recordings, published, seen, Inspect);
            expected.AddRange(rows);
        }
        Assert.True(seen[0].SetEquals(seen[1]));
        Assert.Equal(caster == 0 ? (2, 0) : (0, 2), (reference.State.P1Wins, reference.State.P2Wins));
        var left = PersistAndReplay(recordings[0], expected, header, Create);
        Assert.Equal(left, PersistAndReplay(recordings[1], expected, header, Create));
        output.WriteLine($"active-count all={all} P{caster + 1} frames={expected.Count} events={seen[0].Count} " +
            $"sha256={Convert.ToHexString(SHA256.HashData(left))}");
    }
}
