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
    [Fact]
    public async Task FailedTradeVerificationNeverPublishesACancelCue()
    {
        var actor = FighterDataLoader.Load(await ProjectileRemovalTests.Compile());
        var roster = new FightRoster(actor, actor);
        var clock = new ProjectileRemovalTimeline();
        var recording = new LocalMatchTimeline(Header with { Player1 = actor.FighterId, Player2 = actor.FighterId });
        recording.BeginRound(1, []);
        MatchSession match = null!;
        match = new MatchSession(Rules, (_, _) => roster, ProjectileStart, framePresented: frame =>
        {
            Assert.Null(frame.ProjectileRemovals);
            clock.Observe(frame);
            var input = match.CurrentRound!.LastCommittedStep!.Input;
            recording.Observe(frame, input, match.State, input);
        });
        match.StartMatch();
        var peer = match.CurrentRound!.StartRollback(0, Delay, Window);
        var sim = new BattleSimulation(roster);
        var state = ProjectileStart(Rules);
        for (int i = 0; i < 8; i++)
        {
            var fire = i == Delay ? LightKick : None;
            var step = sim.Step(state, new(i, fire, fire));
            state = step.State;
            if (i == 7) Assert.Equal(2, step.ProjectileRemovals!.Count);
            if (i != Delay) Assert.True(peer.ReceiveInput(i, fire));
            var hash = RollbackCheckpoint.ComputeHash(state);
            Assert.True(peer.ReceiveHash(i, i == 7 ? hash ^ 1UL : hash));
            Assert.True(peer.TryAdvance(i == 0 ? LightKick : None));
        }
        Assert.Equal(2, recording.Total);
        Assert.False(peer.ReceiveInput(Delay, LightKick));
        Assert.Contains("Desync at frame 7", peer.Error);
        Assert.Equal(6, peer.VerifiedFrame);
        Assert.Equal(7, match.CurrentBattleState!.Frame);
        Assert.Equal(7, recording.Total);
        Assert.Null(recording.Completed);
        Assert.Empty(clock.Poses);
    }

    // The source fixtures go through the real CLI. Only the harness wires
    // confirmed online steps to an NKMR recorder. FriendRoom stays unchanged.
    [Theory]
    [InlineData("trade", 0)]
    [InlineData("trade", 1)]
    [InlineData("points", 0)]
    [InlineData("points", 1)]
    [InlineData("ttl", 0)]
    [InlineData("ttl", 1)]
    [InlineData("edge", 0)]
    [InlineData("edge", 1)]
    public async Task RemovalAfterLateInputsMatchesIndependentRecording(string path, int caster)
    {
        int other = 1 - caster;
        bool close = path is "trade" or "points";
        int distance = close ? 27 : 40;
        var source = new string[2];
        source[caster] = await ProjectileRemovalTests.Compile(duration: path == "trade" ? 32 : 3);
        source[other] = await ProjectileRemovalTests.Compile(ttl: path == "ttl" ? 4 : 90,
            high: path == "edge", points: path == "points" ? 1 : 2);
        var roster = new FightRoster(FighterDataLoader.Load(source[0]), FighterDataLoader.Load(source[1]));
        var header = Header with
        {
            Player1 = roster.Player1.FighterId, Player2 = roster.Player2.FighterId,
            Configuration = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { source, distance })))
        };
        MatchSession Create(Action<PresentationFrame> present) => new(Rules, (_, _) => roster,
            rules => new(0, [FighterState.Create(0, 35, -distance, Facing.Right),
                FighterState.Create(1, 35, distance, Facing.Left)], BattleState.CurrentStateVersion,
                roundTimerRemainingFrames: rules.RoundTimerFrames),
            framePresented: present, stageFactory: _ => new(-160, 160, 0, 20), roundEndOutro: true);

        FrameInput Plan(int tick)
        {
            var first = (tick == 2 && path != "edge") || path == "trade" && tick is 22 or 49 ||
                (path is "ttl" or "edge") && tick == 44 ? LightKick : None;
            var second = tick == 2 || path == "ttl" && tick == 22 ? LightKick :
                path == "trade" && tick == 28 ? Down | (caster == 0 ? Right : Left) : None;
            return caster == 0 ? new(tick, first, second) : new(tick, second, first);
        }

        var expected = new List<Entry>();
        var referenceClock = new ProjectileRemovalTimeline();
        var poses = new List<ProjectileRemovalPose[]>();
        var reference = Create(frame =>
        {
            referenceClock.Observe(frame);
            poses.Add(referenceClock.Poses.ToArray());
        });
        var published = new[] { new List<PresentationFrame>(), new List<PresentationFrame>() };
        var recordings = new[] { new LocalMatchTimeline(header), new LocalMatchTimeline(header) };
        var seen = new[] { new HashSet<(int, int)>(), new HashSet<(int, int)>() };
        var clocks = new[] { new ProjectileRemovalTimeline(), new ProjectileRemovalTimeline() };
        MatchSession Client(int seat) => Create(frame =>
        {
            var stream = published[seat];
            var clock = clocks[seat];
            clock.Observe(frame);
            Assert.Equal(poses[stream.Count], clock.Poses);
            clock.Observe(frame);
            Assert.Equal(poses[stream.Count], clock.Poses);
            stream.Add(frame);
        });
        var clients = new[] { Client(0), Client(1) };
        var cable = new Cable((seat, tick) => tick switch
        {
            2 => 10, // hide both launch samples (including copies) for the full window
            28 when path == "trade" && seat == other => 36,
            _ => 0
        });
        for (int round = 1; round <= 2; round++)
        {
            foreach (var match in clients.Append(reference))
                if (round == 1) match.StartMatch(); else match.StartNextRound();
            foreach (var recording in recordings) recording.BeginRound(round, []);
            var rows = new List<Entry>();
            while (reference.State.IsRoundLive)
            {
                Assert.InRange(rows.Count, 0, 399);
                var input = Plan(rows.Count);
                reference.StepExact(1, _ => input);
                var step = reference.CurrentRound!.LastCommittedStep!;
                rows.Add(new(input, step, reference.State, RollbackCheckpoint.ComputeHash(step.State)));
            }
            VerifyRemovalRound(path, caster, rows, poses.Skip(expected.Count).ToArray());

            void Inspect(int tick, RollbackSession[] sessions, bool delivered)
            {
                if (path == "points" && delivered && tick is 25 or 26 or 27 or 40)
                {
                    // Before this tick's Repair, both ends have confirmed
                    // the KO. No extra publication when the copies arrive.
                    Assert.Equal((tick < 26 ? 2 : 4, tick < 27 ? 32 : 36), (cable.Requests, cable.Copies));
                    foreach (var s in sessions)
                    {
                        Assert.Equal(19, s.ConfirmedFrame);
                        Assert.Equal(tick < 27 ? 17 : 19, s.VerifiedFrame);
                        Assert.Equal(1, cable.Links[s.LocalSeat].ReliableHashFrame);
                        Assert.Equal(expected.Count + 20, recordings[s.LocalSeat].Total);
                    }
                }
                if (tick == 10 && !delivered)
                {
                    foreach (var s in sessions)
                    {
                        Assert.Equal(1, s.ConfirmedFrame);
                        Assert.False(s.CanAdvance);
                        Assert.Equal(expected.Count + 2, recordings[s.LocalSeat].Total);
                        Assert.Empty(clocks[s.LocalSeat].Poses);
                        if (!close) continue;
                        Assert.Single(s.SpeculativeStep(8).Events, e => e.Type == BattleEventType.ProjectileHit);
                        var revoked = Assert.Single(s.SpeculativeStep(9).ProjectileRemovals!);
                        Assert.Equal((s.LocalSeat, ProjectileRemovalReason.Hit), (revoked.DefinitionOwner, revoked.Reason));
                        int projected = 0;
                        var prediction = new PredictedPoseTimeline(() => { }, f =>
                        {
                            Assert.Null(f.ProjectileRemovals);
                            projected++;
                        });
                        Assert.True(prediction.Project(s, round));
                        Assert.True(prediction.Project(s, round));
                        Assert.Equal(Window, projected);
                    }
                }
                if (tick == 10 && delivered && path == "trade")
                {
                    foreach (var clock in clocks)
                    {
                        Assert.Equal(2, clock.Poses.Count);
                        Assert.All(clock.Poses, p => Assert.Equal((303, 1), (p.Animation.Action, p.Age)));
                    }
                    Assert.All(clients, c => Assert.All(c.CurrentBattleState!.Fighters,
                        f => Assert.Equal((35, 20), (f.Health, f.Power))));
                }
                if (tick != 36 || path != "trade") return;
                var attack = sessions[caster];
                if (!delivered)
                {
                    Assert.Equal(27, attack.ConfirmedFrame);
                    Assert.Equal(0, attack.CurrentState.Fighter(other).Health);
                    Assert.True(attack.CurrentState.RoundOutro.IsActive);
                    Assert.Empty(clocks[caster].Poses);
                    Assert.Equal(expected.Count + 28, recordings[caster].Total);
                    Assert.Equal(3, Assert.Single(attack.SpeculativeStep(29).ProjectileRemovals!).ProjectileId);
                }
                else
                {
                    Assert.Equal(Window, attack.LastRollbackLength);
                    Assert.False(attack.CurrentState.RoundOutro.IsActive);
                    Assert.Equal(32, attack.ConfirmedState.Fighter(other).Health);
                    var block = Assert.Single(clocks[caster].Poses);
                    Assert.Equal((3, 301, 6), (block.Cue.ProjectileId, block.Animation.Action, block.Age));
                }
            }
            // The points KO ends on F19. Its final reliable hold starts at F4,
            // before F2 is released at F10. Only F0/F1 can arrive reliably
            // before the seal check. One batch verifies F2..17. L9 requests
            // F18..19 at tick 25. Only the originals can authorize Seal.
            if (path == "points") Assert.Equal(20, rows.Count);
            RunRound(cable, round, caster, rows, clients, recordings, published, seen, Inspect,
                reliableBeforeSeal: path == "points" ? Delay - 1 : null);
            expected.AddRange(rows);
            Assert.All(clients, c => Assert.Equal(reference.State, c.State));
            Assert.All(clocks, c => Assert.Empty(c.Poses));
        }
        Assert.Equal(caster == 0 ? (2, 0) : (0, 2), (reference.State.P1Wins, reference.State.P2Wins));
        Assert.True(seen[0].SetEquals(seen[1]));
        byte[] Replay(int seat)
        {
            var clock = new ProjectileRemovalTimeline();
            int index = 0;
            var file = PersistAndReplay(recordings[seat], expected, header, Create, frame =>
            {
                clock.Observe(frame);
                Assert.Equal(poses[index++], clock.Poses);
            });
            Assert.Equal(poses.Count, index);
            return file;
        }
        var left = Replay(0);
        Assert.Equal(left, Replay(1));
        output.WriteLine($"removal {path} P{caster+1} frames={poses.Count} pictures={poses.Sum(p => p.Length)} " +
            $"events={seen[0].Count} sha256={Convert.ToHexString(SHA256.HashData(left))}");
    }

    private static void VerifyRemovalRound(string path, int caster, List<Entry> rows, ProjectileRemovalPose[][] pictures)
    {
        var all = rows.SelectMany(r => r.Step.Events).ToArray();
        Assert.Single(all, e => e.Type == BattleEventType.ProjectileHit && e.SourceFighterId == caster);
        Assert.Single(all, e => e.Type == BattleEventType.Knockout);
        Assert.Single(all, e => e.Type == BattleEventType.RoundEnded);
        Assert.Equal(path == "trade" ? 1 : 0, all.Count(e => e.Type == BattleEventType.ProjectileBlocked));
        Assert.Equal(path == "edge" ? 0 : 1, all.Count(e => e.Type == BattleEventType.ProjectileClash));
        var removed = new HashSet<int>();
        for (int i = 0; i < rows.Count; i++)
        {
            var step = rows[i].Step;
            foreach (var cue in step.ProjectileRemovals ?? []) Assert.True(removed.Add(cue.ProjectileId));
            Assert.DoesNotContain(step.State.Projectiles, p => removed.Contains(p.ProjectileId));
            Assert.All(pictures[i], p => Assert.Contains(p.Cue.ProjectileId, removed));
        }
        if (path != "edge")
        {
            var ids = path == "points" ? new[] { 2 - caster } : new[] { 1, 2 };
            Assert.Equal(ids, pictures[7].Select(p => p.Cue.ProjectileId));
            Assert.All(pictures[7], p => Assert.Equal((300, true), (p.Animation.Action, p.LastFlight)));
            foreach (int i in new[] { 8, 9 })
                Assert.Equal(ids, pictures[i].Where(p => p.Animation.Action == 303 && p.Age == i-8)
                    .Select(p => p.Cue.ProjectileId));
            Assert.DoesNotContain(pictures[10], p => p.Animation.Action == 303);
        }
        if (path == "trade")
        {
            var live = Assert.Single(rows[54].Step.State.Projectiles);
            Assert.Equal(4, live.ProjectileId);
            Assert.Equal(3, Assert.Single(pictures[54]).Cue.ProjectileId);
            Assert.Contains(pictures, list => list.Length == 2 && list[0].Cue.ProjectileId == 3 && list[1].Cue.ProjectileId == 4);
            var state = rows[28].Step.State;
            Assert.Equal((50, 28), (state.Fighter(caster).Power, state.Fighter(1-caster).Power));
        }
        if (path is "ttl" or "edge")
        {
            int first = path == "ttl" ? 31 : 36;
            for (int age = 0; age < 2; age++)
            {
                var p = Assert.Single(pictures[first + age]);
                Assert.Equal((302, age, path == "ttl" ? 3 : 1), (p.Animation.Action, p.Age, p.Cue.ProjectileId));
                Assert.Equal(path == "ttl" ? ProjectileRemovalReason.Expired : ProjectileRemovalReason.Boundary, p.Cue.Reason);
            }
            Assert.Empty(pictures[first + 2]);
        }
    }
}
