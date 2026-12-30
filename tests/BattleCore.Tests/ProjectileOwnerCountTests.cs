using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class ProjectileOwnerCountTests
{
    // Use the same synthetic CNS/AIR pair as the native probe. Do not import
    // its VarSet observers, extra guard states or any engine output.
    internal static async Task<string> Compile(string path, bool all)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        var temp = Directory.CreateTempSubdirectory("owner-count-");
        try
        {
            string source = Path.Combine(temp.FullName, "src");
            using var generate = Process.Start(new ProcessStartInfo("python")
            {
                WorkingDirectory = root,
                ArgumentList = { "-B", "tests/ProjectileInteractions/owner_count_fixture.py",
                    path, all ? "all" : "id", source }
            })!;
            await generate.WaitForExitAsync();
            Assert.Equal(0, generate.ExitCode);
            string FileIn(string name) => Path.Combine(source, name);
            var (fighter, _) = await ProjectileImportContractTests.RunCompiler(root, FileIn("shot.cns"),
                FileIn("shot.air"), FileIn("policy.json"), Path.Combine(temp.FullName, "out"));
            return fighter;
        }
        finally { temp.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("hit")]
    [InlineData("last")]
    [InlineData("block")]
    [InlineData("expire")]
    [InlineData("cancel")]
    [InlineData("edge")]
    [InlineData("edgeRepeat")]
    public async Task PositiveStateObservesOnlyActiveShots(string path)
    {
        foreach (bool all in new[] { false, true })
        {
            var actor = FighterDataLoader.Load(await Compile(path, all));
            var move = Assert.Single(actor.Moves);
            var shot = Assert.Single(move.Projectiles);
            Assert.Equal(all ? "ActiveOwnerUntilExit" : "ActiveSameIdUntilExit", shot.SpawnWhenEmpty.ToString());
            Assert.Equal(shot.SpawnWhenEmpty.ToString(),
                Assert.Single(Assert.Single(FighterAuthoring.FromDefinition(actor).Moves).Projectiles).SpawnWhenEmpty);
            Assert.False(move.RequiresNoActiveProjectiles);
            Assert.Equal(9, shot.SourceProjectileId);
            foreach (int side in new[] { 0, 1 }) Verify(new(actor, actor), path, side);
        }
    }

    private static void Verify(FightRoster roster, string path, int side)
    {
        bool trade = path == "cancel";
        bool touch = path is "last" or "hit" or "block";
        var stage = new StageDefinition(-160, 160, 0, 20);
        var sim = new BattleSimulation(roster, stage);
        var clock = new ProjectileRemovalTimeline();
        var state = new BattleState(0, [FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left)], BattleState.CurrentStateVersion);
        var log = new List<BattleStepResult>();
        var pictures = new List<ProjectileRemovalPose[]>();
        var snapshots = new List<ProjectileRemovalTimeline.Snapshot>();
        var births = new List<int>();
        var retired = new HashSet<int>();
        for (int f = 0; f <= 37; f++)
        {
            var fire = f == 0 ? LightKick : None;
            var other = trade ? fire : path == "block" && f is >= 3 and <= 20 ?
                Down | (side == 0 ? Right : Left) : None;
            var result = sim.Step(state, side == 0 ? new(f, fire, other) : new(f, other, fire));
            var after = result.State;
            if (state.NextProjectileId != after.NextProjectileId)
            {
                births.Add(f);
                Assert.Equal(state.NextProjectileId + (trade ? 2 : 1), after.NextProjectileId);
            }
            var presented = Present(state, result);
            clock.Observe(presented);
            foreach (var cue in result.ProjectileRemovals ?? []) Assert.True(retired.Add(cue.ProjectileId));
            Assert.DoesNotContain(after.Projectiles, p => retired.Contains(p.ProjectileId));
            Assert.All(clock.Poses, p => Assert.Contains(p.Cue.ProjectileId, retired));
            Assert.InRange(after.Projectiles.Count, 0, 1);
            if (trade)
            {
                Assert.Empty(after.Projectiles);
                int count = f is >= 5 and <= 16 ? 1 : 0;
                Assert.Equal(count, result.Events.Count(e => e.Type == BattleEventType.ProjectileClash));
                Assert.Equal(count * 2, result.ProjectileRemovals?.Count ?? 0);
                Assert.All(result.ProjectileRemovals ?? [], p => Assert.Equal(ProjectileRemovalReason.Cancel, p.Reason));
            }
            if (touch && f == 9)
            {
                var contact = Assert.Single(after.Projectiles);
                Assert.True(contact.HasContact);
                Assert.Equal(path == "last" ? 1 : 86, contact.RemainingLifetime);
                Assert.Equal(path == "block" ? 997 : 960, after.Fighter(1-side).Health);
                Assert.Contains(result.Events, e => e.Type ==
                    (path == "block" ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit));
                Assert.Null(result.ProjectileRemovals);
            }
            if (path == "expire" && f == 9)
            {
                Assert.Equal(1, Assert.Single(state.Projectiles).RemainingLifetime);
                Assert.Empty(after.Projectiles);
                Assert.Equal(2, after.NextProjectileId);
                Assert.Equal(ProjectileRemovalReason.Expired, Assert.Single(result.ProjectileRemovals!).Reason);
            }
            if ((touch || path == "expire") && f == 10)
            {
                var next = Assert.Single(after.Projectiles);
                Assert.Equal((2, side, false), (next.ProjectileId, next.OwnerFighterId, next.HasContact));
                var old = Assert.Single(clock.Poses);
                Assert.Equal((1, touch ? 301 : 302), (old.Cue.ProjectileId, old.Animation.Action));
                Assert.DoesNotContain(result.Events, e => e.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked);
                Assert.Equal(state.Fighter(side).Power, after.Fighter(side).Power);
            }
            if (path is "edge" or "edgeRepeat" && f == 34)
            {
                Assert.Equal(ProjectileRemovalReason.Boundary, Assert.Single(result.ProjectileRemovals!).Reason);
                Assert.Empty(after.Projectiles);
            }
            state = after;
            log.Add(result);
            pictures.Add(clock.Poses.ToArray());
            snapshots.Add(clock.Capture());
        }
        Assert.Equal(5, births[0]);
        Assert.All(births, tick => Assert.InRange(tick, 5, path == "edgeRepeat" ? 36 : 16));
        if (trade) Assert.Equal(Enumerable.Range(5, 12), births);
        if (path == "edge") Assert.Single(births);
        if (path == "edgeRepeat") Assert.Equal(new[] { 5, 35 }, births);
        if (path == "expire" || touch) Assert.Equal(new[] { 5, 10, 15 }, births);
        if (touch)
        {
            var kind = path == "block" ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit;
            Assert.Equal(new[] { 9, 14, 19 }, log.SelectMany(s => s.Events).Where(e => e.Type == kind).Select(e => e.Frame));
            Assert.Equal(path == "block" ? (991, 50, 24) : (880, 110, 36),
                (state.Fighter(1-side).Health, state.Fighter(side).Power, state.Fighter(1-side).Power));
        }

        // One fork from before firing, one with the previous shot still
        // present, and one from within overlapping pictures.
        foreach (int start in new[] { 4, 9, 10 })
        {
            var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(log[start].State));
            var replay = new BattleSimulation(roster, stage);
            var display = new ProjectileRemovalTimeline();
            display.Restore(snapshots[start], restored, 1);
            for (int n = start+1; n < log.Count; n++)
            {
                var actual = replay.Step(restored, log[n].Input);
                display.Observe(Present(restored, actual));
                Assert.Equal(pictures[n], display.Poses);
                Assert.Equal(log[n].Events, actual.Events);
                Assert.Equal(log[n].ProjectileRemovals, actual.ProjectileRemovals);
                Assert.Equal(BattleCheckpoint.Write(log[n].State), BattleCheckpoint.Write(actual.State));
                restored = actual.State;
            }
        }
    }

    private static PresentationFrame Present(BattleState before, BattleStepResult step) =>
        new(1, before.Frame, before, step.State, step.Events, step.EventAnchors, step.ObjectContacts, step.ProjectileRemovals);

    [Fact]
    public async Task FiniteClockCannotBeAppliedToOtherProfiles()
    {
        var json = await Compile("last", false);
        Assert.True(FighterAuthoring.Load(json, "WaveProbe").Ok);
        foreach (var change in new Action<JsonNode>[] {
            p => p["spawnWhenEmpty"] = "SameIdUntilExit",
            p => p["spawnWhenEmpty"] = "Owner",
            p => p["spawnWhenEmpty"] = "3",
            p => p["spawnWhenEmpty"] = "activeowneruntilexit",
            p => p["maxAlive"] = 2,
            p => p["sourceProjectileId"] = null,
            p => p["removalAnimations"] = null,
            p => p["sourcePriorityPoints"] = null,
            p => p["interaction"]!["reflectable"] = true,
            p => p["interaction"]!["freezeDuringSuperPause"] = false,
            p => p["hit"]!["groundKnockback"]!["numerator"] = 3,
            p => p["timeline"]!["hitSpans"]![0]!["hit"]!["blockKnockback"]!["numerator"] = 2,
            p => p["timeline"]!["hitSpans"]![0]!["hit"]!["hitstunFrames"] = 12,
            p => p["timeline"]!["hitSpans"]![0]!["hit"]!["blockstunFrames"] = 8,
            p => p["timeline"]!["hitSpans"]![0]!["hit"]!["hitstopByOutcome"]!["block"]!["defenderFrames"] = 1
        })
        {
            var doc = JsonNode.Parse(json)!;
            change(doc["moves"]![0]!["projectiles"]![0]!);
            Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(doc.ToJsonString()));
        }
        var mixed = JsonNode.Parse(json)!;
        var moves = mixed["moves"]!.AsArray();
        var clone = moves[0]!.DeepClone();
        clone["moveId"] = "AnotherShot";
        moves.Add(clone);
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(mixed.ToJsonString()));
    }
}
