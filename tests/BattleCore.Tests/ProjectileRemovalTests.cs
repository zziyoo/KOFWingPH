using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class ProjectileRemovalTests
{
    internal static async Task<string> Compile(int ttl = 90, bool high = false, int points = 2, int duration = 3,
        string endings = "projhitanim=301\nprojremanim=302\nprojcancelanim=303\nguard.dist=0,0")
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        string Read(string name) => File.ReadAllText(Path.Combine(root, "tests/fixtures/generic-import/p1", name))
            .ReplaceLineEndings("\n");
        string text = Read("shot.cns")
            .Replace("projhitanim = -1", endings)
            .Replace("projremovetime = 90", $"projremovetime = {ttl}")
            .Replace("projpriority = 2", $"projpriority = {points}");
        if (high) text = text.Replace("16,-60", "16,-120");
        string air = Read("shot.air") + $"\n[Begin Action 301]\n1,1,0,0,1\n1,1,0,0,{duration-1}\n" +
            "[Begin Action 302]\n1,1,0,0,1\n1,1,0,0,1\n[Begin Action 303]\n1,1,0,0,2\n";
        var policy = JsonNode.Parse(Read("policy.json"))!;
        var review = policy["projectileInteractions"]!;
        var entry = review["projectiles"]![0]!;
        entry["removalSource"] = "ikemenFinite";
        entry["interaction"]!["freezeDuringSuperPause"] = true;
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new[] { text, air },
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        review["reviewedSourceSha256"] = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var temp = Directory.CreateTempSubdirectory("removal-");
        try
        {
            string FileIn(string name) => Path.Combine(temp.FullName, name);
            File.WriteAllText(FileIn("shot.cns"), text);
            File.WriteAllText(FileIn("shot.air"), air);
            File.WriteAllText(FileIn("policy.json"), policy.ToJsonString());
            var (json, binding) = await ProjectileImportContractTests.RunCompiler(root, FileIn("shot.cns"),
                FileIn("shot.air"), FileIn("policy.json"), FileIn("out"));
            var clips = SpriteBinding.Parse(binding, "wave-probe").Clips;
            var plan = JsonNode.Parse(json)!["moves"]![0]!["projectiles"]![0]!["removalAnimations"]!;
            foreach (string name in new[] { "Hit", "Remove", "Cancel" })
            {
                string key = $"projectile{name}_WaveProbeProjectile9";
                if (plan[name.ToLowerInvariant()] is not { } action)
                {
                    Assert.False(clips.ContainsKey(key));
                    continue;
                }
                var clip = clips[key];
                Assert.Equal(action["action"]!.GetValue<int>(), clip.Action);
                Assert.False(clip.Loop);
            }
            return json;
        }
        finally { temp.Delete(recursive: true); }
    }

    [Fact]
    public async Task FiniteProfileLoadsWithoutChangingTheFlightTimeline()
    {
        var json = await Compile();
        Assert.True(FighterAuthoring.Load(json, "WaveProbe").Ok);
        var fighter = FighterDataLoader.Load(json);
        var projectile = Assert.Single(Assert.Single(fighter.Moves).Projectiles);
        Assert.Equal(90, projectile.LifetimeFrames);
        Assert.Equal(89, Assert.Single(projectile.Timeline!.HitSpans).LastFrame);
        var view = FighterAuthoring.FromDefinition(fighter);
        var clips = Assert.Single(view.Moves.SelectMany(m => m.Projectiles)).RemovalAnimations;
        Assert.Equal(projectile.RemovalAnimations, clips);
        Assert.Equal(new ProjectileAnimation(301, 3), clips!.Hit);

        foreach (var alter in new Action<JsonNode>[] {
            p => p["sourcePriorityPoints"] = null, p => p["spawnWhenEmpty"] = "Owner",
            p => p["interaction"]!["reflectable"] = true, p => p["interaction"]!["destructibleByStrikes"] = true,
            p => p["timeline"]!["movementFrames"] = 20, p => p["edgeBound"] = null,
            p => p["removalAnimations"]!["flight"] = null, p => p["removalAnimations"]!["flight"]!["frames"] = 89,
            p => p["removalAnimations"]!["remove"]!["action"] = 301, // same AIR action, different duration
            p => p["removalAnimations"]!["hit"]!["action"] = 300,
            p => p["removalAnimations"]!["hit"]!["action"] = -1,
            p => p["removalAnimations"]!["cancel"]!["frames"] = 601,
            p => p["removalAnimations"]!["cancel"]!["frames"] = 0,
            p => p["removalAnimations"]!["cancel"]!["frames"] = "2",
            p => p["removalAnimations"]!["cancel"]!["loop"] = true,
            p => { foreach (string key in new[]{"hit","remove","cancel"}) p["removalAnimations"]![key] = null; }
        })
        {
            var doc = JsonNode.Parse(json)!;
            alter(doc["moves"]![0]!["projectiles"]![0]!);
            Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(doc.ToJsonString()));
        }
    }

    private static BattleState Initial() => new(0, [FighterState.Create(0, 1000, -40, Facing.Right),
        FighterState.Create(1, 1000, 40, Facing.Left)], BattleState.CurrentStateVersion);

    private static readonly StageDefinition Stage = new(-160, 160, 0, 20);

    private static PresentationFrame Present(BattleState before, BattleStepResult step, int scope = 1) =>
        new(scope, before.Frame, before, step.State, step.Events, step.EventAnchors, step.ObjectContacts, step.ProjectileRemovals);

    private static FighterDefinition WithoutClips(string json)
    {
        var doc = JsonNode.Parse(json)!;
        doc["moves"]![0]!["projectiles"]![0]!.AsObject().Remove("removalAnimations");
        return FighterDataLoader.Load(doc.ToJsonString());
    }

    [Theory]
    [InlineData("projhitanim=301\nguard.dist=0,0", false, 301)]
    [InlineData("projhitanim=301\nguard.dist=0,0", true, 301)]
    [InlineData("projhitanim=301\nprojremanim=-1", false, -1)]
    [InlineData("projhitanim=301\nprojremanim=-1", true, -1)]
    [InlineData("projremanim=302\nguard.dist=0,0", true, 302)]
    [InlineData("projremanim=302\nguard.dist=0,0\nprojcancelanim=-1", true, -1)]
    public async Task ResolvedDefaultAndExplicitAbsence(string endings, bool trade, int action)
    {
        var fighter = FighterDataLoader.Load(await Compile(ttl: 4, endings: endings));
        var sim = new BattleSimulation(new FightRoster(fighter, fighter), Stage);
        var clock = new ProjectileRemovalTimeline();
        var state = Initial();
        for (int tick = 0; tick <= 14; tick++)
        {
            var fire = tick == 0 ? LightKick : None;
            var step = sim.Step(state, new(tick, fire, trade ? fire : None));
            clock.Observe(Present(state, step));
            state = step.State;
            int age = tick - (trade ? 6 : 9);
            bool last = tick == 5 && trade;
            int length = action switch { 301 => 3, 302 => 2, _ => 0 };
            Assert.Equal(last || age >= 0 && age < length ? trade ? 2 : 1 : 0, clock.Poses.Count);
            foreach (var pose in clock.Poses)
            {
                Assert.Equal(last ? (300, 0) : (action, age), (pose.Animation.Action, pose.Age));
                Assert.StartsWith(last ? "projectile_" : trade ? "projectileCancel_" : "projectileRemove_", pose.Clip);
            }
            if (step.ProjectileRemovals is not null)
                foreach (var codec in new[] { O2.ReplayV29.Trace, O2.ReplayV29.Fields })
                    Assert.Throws<NotSupportedException>(() => JsonSerializer.SerializeToUtf8Bytes(step, codec));
        }
    }

    [Fact]
    public async Task InertPictureLeavesRoomForNextCastAndCannotTradeOrPay()
    {
        var fighter = FighterDataLoader.Load(await Compile(duration: 30));
        var sim = new BattleSimulation(new FightRoster(fighter, fighter), Stage);
        var state = Initial();
        var clock = new ProjectileRemovalTimeline();
        var events = new List<BattleEvent>();
        for (int tick = 0; tick <= 42; tick++)
        {
            var step = sim.Step(state, new(tick, tick is 0 or 21 ? LightKick : None, tick == 21 ? LightKick : None));
            events.AddRange(step.Events);
            clock.Observe(Present(state, step));
            state = step.State;
            if (tick >= 10 && tick < 40)
            {
                var pose = Assert.Single(clock.Poses, p => p.Cue.ProjectileId == 1);
                Assert.Equal(tick - 10, pose.Age);
                Assert.Equal(301, pose.Animation.Action);
                Assert.DoesNotContain(state.Projectiles, p => p.ProjectileId == 1);
            }
            if (tick > 9) Assert.Empty(step.ContactBoxes);
        }
        Assert.Equal(4, state.NextProjectileId);
        Assert.Equal(960, state.Fighter(1).Health);
        Assert.Equal((70, 32), (state.Fighter(0).Power, state.Fighter(1).Power));
        Assert.Single(events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Single(events, e => e.Type == BattleEventType.ProjectileClash);
        Assert.Empty(clock.Poses);
    }

    [Fact]
    public async Task PresentationFreezeResetAndCorrectedPrediction()
    {
        var fighter = FighterDataLoader.Load(await Compile());
        var sim = new BattleSimulation(new FightRoster(fighter, fighter), Stage);
        var clock = new ProjectileRemovalTimeline();
        var state = Initial();
        for (int tick = 0; tick <= 10; tick++)
        {
            var step = sim.Step(state, new(tick, tick == 0 ? LightKick : None, None));
            clock.Observe(Present(state, step));
            state = step.State;
        }
        var hit = Assert.Single(clock.Poses);
        var snapshot = clock.Capture();
        // Independent presentation inputs. No fabricated inputs enter BattleSimulation.
        BattleState Frame(int index, ScriptedPauseState pause = default, SuperPauseState super = default) =>
            new(index, state.Fighters, state.StateVersion, nextProjectileId: state.NextProjectileId,
                scriptedPause: pause, superPause: super);
        clock.Observe(new(1, 11, Frame(11), Frame(12)), maxFrozen: true);
        clock.Observe(new(1, 12, Frame(12, new(1, 0, true)), Frame(13)));
        clock.Observe(new(1, 13, Frame(13, super: new(1, 2, 0)), Frame(14)));
        Assert.Equal(hit, Assert.Single(clock.Poses));
        clock.Observe(new(1, 14, Frame(14), Frame(15)));
        Assert.Equal(1, Assert.Single(clock.Poses).Age);
        clock.Observe(new(2, 15, Frame(15), Frame(16)));
        Assert.Empty(clock.Poses);
        clock.Restore(snapshot, state, 1);
        Assert.Equal(hit, Assert.Single(clock.Poses));
        // Replace predicted hit with simultaneous launches and an immediate trade.
        state = Initial();
        for (int tick = 0; tick <= 10; tick++)
        {
            var fire = tick == 0 ? LightKick : None;
            var step = sim.Step(state, new(tick, fire, fire));
            clock.Observe(Present(state, step));
            state = step.State;
            Assert.Equal(tick is >= 5 and <= 7 ? 2 : 0, clock.Poses.Count);
            Assert.All(clock.Poses, p => Assert.Equal(ProjectileRemovalReason.Cancel, p.Cue.Reason));
        }
        Assert.Equal(1000, state.Fighter(1).Health);
        clock.Clear();
        Assert.Throws<InvalidOperationException>(() => clock.Capture());
    }

    [Theory]
    [InlineData("hit", 10, 16)]
    [InlineData("last", 10, 16)]
    [InlineData("block", 10, 16)]
    [InlineData("expire", 9, 8)]
    [InlineData("edge", 34, 208)]
    [InlineData("equal", 5, -16)]
    [InlineData("wins", 10, 16)]
    public async Task BothSeatsAndPairedRewind(string path, int start, int anchor)
    {
        string json = await Compile(path switch { "last" => 5, "expire" => 4, _ => 90 }, path == "edge");
        string opponent = path == "wins" ? await Compile(points: 1) : json;
        bool trade = path is "equal" or "wins";
        bool touch = path is "hit" or "last" or "block" or "wins";
        bool block = path == "block";
        var kind = path switch { "equal" => ProjectileRemovalReason.Cancel, "expire" => ProjectileRemovalReason.Expired,
            "edge" => ProjectileRemovalReason.Boundary, _ => ProjectileRemovalReason.Hit };
        foreach (int side in new[] { 0, 1 })
        {
            FightRoster Pair(FighterDefinition a, FighterDefinition b) => side == 0 ? new(a, b) : new(b, a);
            var roster = Pair(FighterDataLoader.Load(json), FighterDataLoader.Load(opponent));
            var sim = new BattleSimulation(roster, Stage, recordTargetAcquisitions: true);
            var control = new BattleSimulation(Pair(WithoutClips(json), WithoutClips(opponent)), Stage, recordTargetAcquisitions: true);
            var clock = new ProjectileRemovalTimeline();
            var state = Initial();
            var plain = Initial();
            var steps = new List<BattleStepResult>();
            var snapshots = new List<ProjectileRemovalTimeline.Snapshot>();
            var pictures = new List<ProjectileRemovalPose[]>();
            for (int tick = 0; tick <= 39; tick++)
            {
                var fire = tick == 0 ? LightKick : None;
                var guard = side == 0 ? Right : Left;
                var other = trade ? fire : block && tick == 9 ? guard | Down : None;
                var step = sim.Step(state, side == 0 ? new(tick, fire, other) : new(tick, other, fire));
                var reference = control.Step(plain, step.Input);
                Assert.Null(reference.ProjectileRemovals);
                Assert.Equal(reference.Events, step.Events);
                Assert.Equal(reference.EventAnchors, step.EventAnchors);
                Assert.Equal(reference.ContactBoxes, step.ContactBoxes);
                Assert.Equal(BattleCheckpoint.Write(reference.State), BattleCheckpoint.Write(step.State));
                plain = reference.State;
                var frame = Present(state, step);
                clock.Observe(frame);
                clock.Observe(frame); // presentation retry cannot advance the clock
                steps.Add(step);
                snapshots.Add(clock.Capture());
                pictures.Add(clock.Poses.ToArray());
                state = step.State;
                int expectedCues = (tick == start ? 1 : 0) + (trade && tick == 5 ? 1 : 0);
                Assert.Equal(expectedCues, step.ProjectileRemovals?.Count ?? 0);
                Assert.Equal(touch && tick == 9 ? 1 : 0, step.Events.Count(e =>
                    e.Type == (block ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit)));
                Assert.Equal(trade && tick == 5 ? 1 : 0, step.Events.Count(e => e.Type == BattleEventType.ProjectileClash));
                int age = tick - start;
                bool primary = age >= 0 && age < (touch || path == "equal" ? 3 : 2);
                bool secondary = trade && tick is >= 5 and <= 7;
                Assert.Equal((primary ? 1 : 0) + (secondary ? 1 : 0), clock.Poses.Count);
                foreach (var pose in clock.Poses)
                {
                    var cue = pose.Cue;
                    bool own = cue.DefinitionOwner == side;
                    Assert.True(own ? primary : secondary);
                    Assert.Equal(own ? kind : ProjectileRemovalReason.Cancel, cue.Reason);
                    Assert.Equal(cue.DefinitionOwner == 1, cue.Left);
                    Assert.Equal(FixedPoint.FromInt((cue.Left ? -1 : 1) * (own ? anchor : -16)), cue.X);
                    Assert.Equal(FixedPoint.FromInt(path == "edge" ? 120 : 60), cue.Y);
                    Assert.DoesNotContain(state.Projectiles, p => p.ProjectileId == cue.ProjectileId);
                    Assert.Empty(step.ContactBoxes);
                    var expected = cue.Reason switch {
                        ProjectileRemovalReason.Cancel => tick == 5 ? (300, 0) : (303, tick - 6),
                        ProjectileRemovalReason.Hit => (301, age), _ => (302, age)
                    };
                    Assert.Equal(expected, (pose.Animation.Action, pose.Age));
                }
            }
            Assert.Equal(touch ? block ? 997 : 960 : 1000, state.Fighter(1 - side).Health);
            Assert.Equal(touch ? block ? 30 : 50 : 20, state.Fighter(side).Power);
            Assert.Equal((trade ? 20 : 0) + (touch ? block ? 8 : 12 : 0), state.Fighter(1 - side).Power);
            foreach (int index in new[] { 4, start - 1, start, start + 1 }.Distinct())
            {
                var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(steps[index].State));
                var replay = new BattleSimulation(roster, Stage, recordTargetAcquisitions: true);
                var display = new ProjectileRemovalTimeline();
                Assert.Throws<ArgumentException>(() => display.Restore(snapshots[index], restored, 2));
                Assert.Throws<ArgumentException>(() => display.Restore(snapshots[index], steps[index+1].State, 1));
                display.Restore(snapshots[index], restored, 1);
                Assert.Equal(pictures[index], display.Poses);
                for (int i = index + 1; i < steps.Count; i++)
                {
                    var actual = replay.Step(restored, steps[i].Input);
                    display.Observe(Present(restored, actual));
                    Assert.Equal(steps[i].ProjectileRemovals, actual.ProjectileRemovals);
                    Assert.Equal(pictures[i], display.Poses);
                    Assert.Equal(steps[i].Events, actual.Events);
                    Assert.Equal(BattleCheckpoint.Write(steps[i].State), BattleCheckpoint.Write(actual.State));
                    restored = actual.State;
                }
            }
        }
    }
}
