using System.Security.Cryptography;
using System.Text.Json.Nodes;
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
    // Keep the two kinds of shots distinct. The imported P1 shot has finite
    // endings and cannot reflect. The authored orb can reflect and spends
    // source points. Its existing SameId gate observes the changed ownership.
    private static string WithOrb(string finite, JsonNode actions, int seat)
    {
        var doc = JsonNode.Parse(finite)!;
        doc["fighterId"] = seat == 0 ? "ContactGroupExampleA" : "ContactGroupExampleB";
        foreach (string key in new[] { "commands", "moves" })
            foreach (var node in actions[key]!.AsArray().TakeLast(2))
                doc[key]!.AsArray().Add(node!.DeepClone());
        return doc.ToJsonString();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ConfirmedEndingAndReturnShareOneSealedMatch(int caster)
    {
        int other = 1 - caster;
        var (strong, weak) = ContactProjectileIntegrationTests.RollbackFixtures("reflect");
        string finite = await ProjectileRemovalTests.Compile();
        var source = Enumerable.Range(0, 2).Select(i => WithOrb(finite, i == caster ? strong : weak, i)).ToArray();
        var roster = new FightRoster(FighterDataLoader.Load(source[0]), FighterDataLoader.Load(source[1]));
        var stage = new StageDefinition(-160, 160, 0, 20);
        string CombatDigest(int seat) => Convert.ToHexString(SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(source[seat])));
        var header = new LocalMatchHeader(roster.Player1.FighterId, roster.Player2.FighterId, "compat-arena",
            "", 1337, 2, 5, 99, null).Bind(CombatDigest(0), CombatDigest(1), roster, 30, stage);
        var rules = new MatchRules(header.Wins, header.MaxRounds, header.Seconds);
        MatchSession Create(Action<PresentationFrame> present) =>
            new(rules, (_, _) => roster, ProjectileStart,
                framePresented: present, stageFactory: _ => stage, roundEndOutro: true);

        var expected = new List<Entry>();
        var poses = new List<ProjectileRemovalPose[]>();
        var referenceClock = new ProjectileRemovalTimeline();
        var reference = Create(frame =>
        {
            referenceClock.Observe(frame);
            poses.Add(referenceClock.Poses.ToArray());
        });
        var published = new[] { new List<PresentationFrame>(), new List<PresentationFrame>() };
        var clients = published.Select(stream => Create(stream.Add)).ToArray();
        var recordings = new[] { new LocalMatchTimeline(header), new LocalMatchTimeline(header) };
        var seen = new[] { new HashSet<(int, int)>(), new HashSet<(int, int)>() };
        var cable = new Cable((from, frame) => frame == Delay || from == other && frame == 29 ? frame + Window : 0);
        for (int round = 1; round <= 2; round++)
        {
            foreach (var match in clients.Append(reference))
                if (round == 1) match.StartMatch(); else match.StartNextRound();
            foreach (var recording in recordings) recording.BeginRound(round, []);
            var rows = new List<Entry>();
            while (reference.State.IsRoundLive)
            {
                int f = rows.Count;
                Assert.InRange(f, 0, 220);
                var shared = f switch { 2 => LightKick, 25 or 36 => HeavyPunch, _ => None };
                var a = f == 110 ? LightKick : shared;
                var b = f == 29 ? HeavyKick : shared;
                var input = caster == 0 ? new FrameInput(f, a, b) : new FrameInput(f, b, a);
                reference.StepExact(1, _ => input);
                var step = reference.CurrentRound!.LastCommittedStep!;
                rows.Add(new(input, step, reference.State, RollbackCheckpoint.ComputeHash(step.State)));
            }
            VerifyJointFlight(rows, caster);

            void Inspect(int tick, RollbackSession[] sessions, bool delivered)
            {
                if (tick is not (10 or 37)) return;
                var local = sessions[caster];
                int start = tick - Window;
                if (!delivered)
                {
                    Assert.False(local.CanAdvance);
                    Assert.Equal(start-1, local.ConfirmedFrame);
                    Assert.Equal(expected.Count + start, recordings[caster].Total);
                    if (tick == 10)
                        Assert.Single(local.SpeculativeStep(9).Events, e => e.Type == BattleEventType.ProjectileHit);
                    else
                        Assert.Equal(caster, Assert.Single(local.SpeculativeStep(30).State.Projectiles).OwnerFighterId);
                    return;
                }
                Assert.Equal(Window, local.LastRollbackLength);
                Assert.Equal(tick-1, local.ConfirmedFrame);
                Assert.Equal(expected.Count + tick, recordings[caster].Total);
            }

            RunRound(cable, round, caster, rows, clients, recordings, published, seen, Inspect);
            if (round == 1) CheckProjectileTerminal(rows, Create, caster);
            expected.AddRange(rows);
        }
        Assert.True(seen[0].SetEquals(seen[1]));
        foreach (var stream in published)
        {
            var clock = new ProjectileRemovalTimeline();
            Assert.Equal(expected.Count, stream.Count);
            for (int i = 0; i < stream.Count; i++)
            {
                var frame = stream[i];
                clock.Observe(frame);
                clock.Observe(frame);
                Assert.Equal(poses[i], clock.Poses);
                Assert.All(clock.Poses, p => Assert.DoesNotContain(frame.StateAfter.Projectiles,
                    entity => entity.ProjectileId == p.Cue.ProjectileId));
                if (frame.LogicFrame != 7) continue;
                var row = expected[i];
                byte[] Digest(PresentationFrame f) => LocalMatchTimeline.Digest(f, row.Submitted, row.Score, null, row.Step.Input);
                var stripped = new PresentationFrame(frame.Scope, frame.LogicFrame, frame.StateBefore,
                    frame.StateAfter, frame.Events, frame.EventAnchors, frame.ObjectContacts);
                Assert.NotEqual(Digest(frame), Digest(stripped));
            }
        }
        byte[] Replay(LocalMatchTimeline timeline)
        {
            var clock = new ProjectileRemovalTimeline();
            int index = 0;
            var bytes = PersistAndReplay(timeline, expected, header, Create, frame =>
            {
                clock.Observe(frame);
                Assert.Equal(poses[index++], clock.Poses);
            });
            Assert.Equal(expected.Count, index);
            return bytes;
        }
        byte[] left = Replay(recordings[0]);
        Assert.Equal(left, Replay(recordings[1]));
        if (Environment.GetEnvironmentVariable("NEWKOF_PROJECTILE_L9_EXPORT") is { Length: > 0 } dir)
        {
            Assert.True(Path.IsPathFullyQualified(dir) && Directory.Exists(dir));
            var stem = Path.Combine(dir, $"mixed-p{caster+1}");
            using var file = new FileStream(stem+".nkmr", FileMode.CreateNew);
            file.Write(left);
            for (int seat = 0; seat < 2; seat++)
            {
                using var actor = new FileStream($"{stem}.{seat}.json", FileMode.CreateNew);
                actor.Write(System.Text.Encoding.UTF8.GetBytes(source[seat]));
            }
        }
        output.WriteLine($"joint P{caster+1} frames={expected.Count} events={seen[0].Count} " +
            $"pictures={poses.Sum(p => p.Length)} sha256={Convert.ToHexString(SHA256.HashData(left))}");
    }

    private static void VerifyJointFlight(List<Entry> rows, int caster)
    {
        var events = rows.SelectMany(r => r.Step.Events).ToArray();
        Assert.Equal(new[] { 7, 26, 37 }, events.Where(e => e.Type == BattleEventType.ProjectileClash).Select(e => e.Frame));
        Assert.Equal(2, rows[7].Step.ProjectileRemovals!.Count);
        Assert.Empty(rows[7].Step.State.Projectiles);
        var winner = Assert.Single(rows[26].Step.State.Projectiles);
        Assert.Equal((caster, 2), (winner.OwnerFighterId, winner.RemainingClashHits));
        Assert.Equal(30, Assert.Single(events, e => e.Type == BattleEventType.ProjectileReflected).Frame);
        var returned = Assert.Single(rows[30].Step.State.Projectiles);
        Assert.Equal((winner.ProjectileId, caster, 1-caster, 1, 1_500_000, 2),
            (returned.ProjectileId, returned.DefinitionOwner, returned.OwnerFighterId, returned.ReflectionCount,
             returned.ReflectionDamageUnits, returned.RemainingClashHits));
        var again = Assert.Single(rows[37].Step.State.Projectiles);
        Assert.Equal((5, caster, 2), (again.ProjectileId, again.OwnerFighterId, again.RemainingClashHits));
        Assert.Null(again.ReflectionDamageUnits);
        Assert.All(rows.Take(110), row => Assert.All(row.Step.State.Fighters, f => Assert.Equal(35, f.Health)));
        var hit = Assert.Single(events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((117, caster, 35), (hit.Frame, hit.SourceFighterId, hit.Amount));
        var end = Assert.Single(rows[118].Step.ProjectileRemovals!);
        Assert.Equal((6, caster, ProjectileRemovalReason.Hit), (end.ProjectileId, end.DefinitionOwner, end.Reason));
        Assert.Single(events, e => e.Type == BattleEventType.Knockout);
        Assert.True(rows[^1].Step.State.Round.IsFinished);
    }
}
