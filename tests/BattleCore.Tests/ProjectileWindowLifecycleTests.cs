using System.Text.Json.Nodes;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class ProjectileWindowTests
{
    private static BattleState PauseCaster(BattleState state, int frames) => new(
        state.Frame, [state.Fighter(0) with { HitstopRemainingFrames = frames }, state.Fighter(1)],
        state.StateVersion, projectiles: state.Projectiles, nextProjectileId: state.NextProjectileId);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachBirthSlotOwnsOneBitEvenWhenCappedAndPaused(bool early)
    {
        var doc = Example();
        Move(doc, "Fireball")["activeFrames"] = 5;
        var shot = Shot(doc);
        shot["maxAlive"] = 2;
        shot["lifetimeFrames"] = 4;
        shot["additionalSpawnFrames"] = new JsonArray(1, 2, 4);
        if (early) Policy(doc)["clashSpans"] = new JsonArray(Span(0, 3, Box(-5, 5)));
        var sim = Mirror(doc);
        var state = new BattleState(0, [Actor(0, -140), Actor(1, 140)], BattleState.CurrentStateVersion);
        for (int t = 0; t <= 7; ++t)
            state = Replay(sim, state, t == 0 ? InputBits.LightKick : 0).State;
        Assert.Equal(7, state.Fighter(0).ProjectileSpawnMask);
        Assert.Equal(new[] { (1, 2), (2, 3) }, state.Projectiles.Select(p => (p.ProjectileId, p.RemainingLifetime)));
        // The first shot expires while the actor remains on the already refused slot.
        state = PauseCaster(state, 2);
        for (int i = 0; i < 2; ++i) state = Replay(sim, state).State;
        Assert.Equal(3, state.NextProjectileId);
        Assert.Equal(2, Assert.Single(state.Projectiles).ProjectileId);
        state = Replay(sim, state).State;
        Assert.Empty(state.Projectiles);
        state = Replay(sim, state).State;
        var final = Assert.Single(state.Projectiles);
        Assert.Equal((3, 4, 15), (final.ProjectileId, final.RemainingLifetime, state.Fighter(0).ProjectileSpawnMask));
        for (int i = 0; i < 8; ++i) state = Replay(sim, state).State;
        Assert.Empty(state.Projectiles);
        Assert.Equal(4, state.NextProjectileId);
    }

    [Fact]
    public void NativeBirthBodyHitLosesToExplicitAgeZeroClash()
    {
        var doc = Example();
        DelayedHitDef(doc);
        var timeline = Shot(doc)["timeline"]!;
        timeline["contactOnSpawnFrame"] = true;
        timeline["hitSpans"]![0]!["firstFrame"] = 1;
        timeline["hitSpans"]![0]!["localHitbox"] = Box(-90, 90);
        Policy(doc)["clashSpans"] = new JsonArray(Span(0, 0, Box(-5, 5)));
        Policy(doc)["clashHits"] = 1;
        foreach (bool both in new[] { true, false })
        {
            var sim = Mirror(doc);
            var state = new BattleState(0, [Actor(0, -50), Actor(1, 50)], BattleState.CurrentStateVersion);
            for (int i = 0; i < 5; i++)
            {
                var key = i == 0 ? InputBits.LightKick : InputBits.None;
                state = Replay(sim, state, key, both ? key : InputBits.None).State;
            }
            var birth = Replay(sim, state);
            if (both)
            {
                Assert.Empty(birth.ContactBoxes);
                Assert.Single(birth.EventAnchors);
                Assert.Empty(birth.State.Projectiles);
                Assert.All(birth.State.Fighters, f => Assert.Equal(1000, f.Health));
            }
            else
            {
                Assert.Equal(40, Assert.Single(birth.Events, e => e.Type == BattleEventType.ProjectileHit).Amount);
                Assert.True(Assert.Single(birth.State.Projectiles).HasContact);
            }
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ActiveStrikeAndExplicitResponseUseSeparateIncomingBoxes(bool canReflect, bool canErase)
    {
        var doc = Example();
        Move(doc, "Reflect")["attacks"] = Move(doc, "StandLightPunch")["attacks"]!.DeepClone();
        Policy(doc)["reflectionSpans"] = new JsonArray(Span(1, 1, canReflect ? Box(-2, 2) : Box(180, 190)));
        Policy(doc)["clashSpans"] = new JsonArray(Span(1, 1, canReflect || canErase ? Box(-5, 5) : Box(-130, -120)));
        var sim = Mirror(doc);
        var step = Replay(sim, Duel([ShotAt(1, 0, 49)], reflect1: true));
        var responses = step.Events.Where(e => e.Type is BattleEventType.ProjectileDestroyed or BattleEventType.ProjectileReflected);
        if (canReflect || canErase)
            Assert.Equal(canReflect ? BattleEventType.ProjectileReflected : BattleEventType.ProjectileDestroyed,
                Assert.Single(responses).Type);
        else
            Assert.Empty(responses);
        if (canErase) Assert.Empty(step.State.Projectiles);
        else Assert.Equal(canReflect ? 1 : 0, Assert.Single(step.State.Projectiles).OwnerFighterId);
        Assert.Empty(step.ContactBoxes);
        Assert.All(step.State.Fighters, f => Assert.Equal((1000, 0, 0), (f.Health, f.Combo.Count, f.Power)));
    }

    [Fact]
    public void ReversedStorageOrderDoesNotChangeWhichEntityPaysEachTarget()
    {
        var doc = Example();
        Policy(doc)["clashesWithProjectiles"] = false;
        Shot(doc)["maxAlive"] = 3;
        var sim = Mirror(doc);
        var shots = new[] { ShotAt(1, 0, 78), ShotAt(2, 0, 79), ShotAt(3, 1, -78), ShotAt(4, 1, -79) };
        var a = Replay(sim, Duel(shots));
        var b = Replay(sim, Duel(shots.Reverse().ToArray()));
        Assert.Equal(BattleCheckpoint.Write(a.State), BattleCheckpoint.Write(b.State));
        Assert.Equal(a.Events, b.Events);
        Assert.Equal(new int?[] { 1, 3 }, a.Events.Where(e => e.Type == BattleEventType.ProjectileHit).Select(e => e.ProjectileId));
        Assert.Equal(new[] { 2, 4 }, a.State.Projectiles.Select(p => p.ProjectileId));
        Assert.All(a.State.Fighters, f => Assert.Equal(960, f.Health));
    }

    [Fact]
    public void ReflectionFreezePreservesAgeAndStopsClashWithFormerAllyUntilTheNextLiveTick()
    {
        var doc = Example();
        Window(doc)["targetHitstop"] = 2;
        Policy(doc)["reflectionSpans"] = new JsonArray(Span(1, 1, Box(0, 2)));
        Policy(doc)["clashSpans"] = new JsonArray(Span(1, 10, Box(-25, 25)));
        var sim = Mirror(doc);
        var step = Replay(sim, Duel([ShotAt(2, 0, 25), ShotAt(1, 0, 42)], reflect1: true));
        var first = step.State.Projectiles[0];
        Assert.Equal(1, Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileReflected).ProjectileId);
        Assert.Empty(step.EventAnchors);
        for (int i = 1; i >= 0; --i)
        {
            step = Replay(sim, step.State);
            Assert.Equal(first with { EntityHitstopRemainingFrames = i }, step.State.Projectiles[0]);
            Assert.Empty(step.EventAnchors);
        }
        step = Replay(sim, step.State);
        Assert.Single(step.EventAnchors);
        Assert.All(step.State.Projectiles, p => Assert.Equal(2, p.RemainingClashHits));
        Assert.Equal((88, 86), (step.State.Projectiles[0].RemainingLifetime, step.State.Projectiles[1].RemainingLifetime));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ANewAgeZeroWindowRespectsItsOwnSuperPausePolicy(bool freeze)
    {
        var doc = Example();
        Policy(doc)["freezeDuringSuperPause"] = freeze;
        Policy(doc)["clashSpans"] = new JsonArray(Span(0, 3, Box(-12, 12)));
        Policy(doc)["clashHits"] = 1;
        var sim = Mirror(doc);
        var state = new BattleState(0, [Actor(0, -100), Actor(1, 100)], BattleState.CurrentStateVersion);
        for (int i = 0; i < 5; ++i)
            state = Replay(sim, state, i == 0 ? InputBits.LightKick : 0).State;
        // Only the initiator can advance. The in-flight wave is from a different
        // definition that explicitly continues to move during the pause.
        var other = Example();
        Policy(other)["freezeDuringSuperPause"] = false;
        Policy(other)["clashHits"] = 1;
        sim = new BattleSimulation(new(Load(doc), Load(other)));
        state = new BattleState(state.Frame, state.Fighters, state.StateVersion,
            projectiles: [ShotAt(1, 1, -49)], nextProjectileId: 2, superPause: new SuperPauseState(0, 1, 1));
        var step = Replay(sim, state);
        if (freeze)
        {
            Assert.Empty(step.EventAnchors);
            Assert.Equal(2, step.State.Projectiles.Count);
            Assert.Equal(90, step.State.Projectiles[1].RemainingLifetime);
            step = Replay(sim, step.State);
        }
        Assert.Single(step.EventAnchors);
        Assert.Empty(step.State.Projectiles);
    }

    [Fact]
    public void BirthMaskFromAnotherScheduleCannotSuppressAFutureShot()
    {
        var doc = Example();
        Shot(doc)["additionalSpawnFrames"] = new JsonArray(1);
        Shot(doc)["maxAlive"] = 2;
        var sim = Mirror(doc);
        var state = new BattleState(0, [Actor(0, -100), Actor(1, 100)], BattleState.CurrentStateVersion);
        for (int i = 0; i <= 5; ++i)
            state = Replay(sim, state, i == 0 ? InputBits.LightKick : 0).State;
        Assert.Equal(1, state.Fighter(0).ProjectileSpawnMask);
        foreach (int mask in new[] { 0, 3, 4 })
        {
            var bad = new BattleState(state.Frame, [state.Fighter(0) with { ProjectileSpawnMask = mask }, state.Fighter(1)],
                state.StateVersion, projectiles: state.Projectiles, nextProjectileId: state.NextProjectileId);
            Assert.Throws<InvalidOperationException>(() => sim.Step(bad, FrameInput.Empty(bad.Frame)));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LateOpponentInputReplacesPredictedHitsWithThreeSeparateClashes(int caster)
    {
        var doc = Example();
        Move(doc, "Fireball")["activeFrames"] = 5;
        Shot(doc)["maxAlive"] = 3;
        Shot(doc)["additionalSpawnFrames"] = new JsonArray(2, 4);
        Policy(doc)["clashSpans"] = new JsonArray(Span(0, 89, Box(-8, 26)));
        Policy(doc)["clashHits"] = 1;
        var sim = Mirror(doc);
        var state = new BattleState(0, [Actor(0, -120), Actor(1, 120)], BattleState.CurrentStateVersion);
        var live = new List<BattleStepResult>();
        for (int frame = 0; frame < 50; ++frame)
        {
            var result = ReplaySide(sim, state, caster, frame == 0 ? InputBits.LightKick : 0,
                frame == 1 ? InputBits.LightKick : 0);
            live.Add(result);
            state = result.State;
        }
        Assert.Equal(5, live[9].State.Projectiles.Count);
        Assert.Equal(7, state.NextProjectileId);
        Assert.Empty(state.Projectiles);
        Assert.All(state.Fighters, f => Assert.Equal(1000, f.Health));
        var pairs = live.SelectMany(s => s.EventAnchors).ToArray();
        Assert.Equal(new[] { (1, 2), (3, 4), (5, 6) },
            pairs.Select(a => (a.ProjectileId!.Value, a.OtherProjectileId!.Value)));
        Assert.DoesNotContain(live.SelectMany(s => s.Events), e => e.Type == BattleEventType.ProjectileHit);

        var noInput = BattleCheckpoint.Read(BattleCheckpoint.Write(live[0].State));
        while (noInput.Frame < live.Count)
            noInput = sim.Step(noInput, FrameInput.Empty(noInput.Frame)).State;
        Assert.True(noInput.Fighter(1 - caster).Health < 1000);
        Assert.Equal(4, noInput.NextProjectileId);

        foreach (var from in new[] { 1, 8, 11, pairs[0].EventId / sim.EventIdStride + 1 })
        {
            var restore = BattleCheckpoint.Read(BattleCheckpoint.WriteHistorical(live[from - 1].State));
            var fresh = Mirror(doc);
            while (restore.Frame < live.Count)
            {
                var expected = live[restore.Frame];
                var actual = fresh.Step(restore, expected.Input);
                Assert.Equal(expected.Events, actual.Events);
                Assert.Equal(expected.EventAnchors, actual.EventAnchors);
                Assert.Equal(expected.ContactBoxes, actual.ContactBoxes);
                Assert.Equal(BattleCheckpoint.Write(expected.State), BattleCheckpoint.Write(actual.State));
                restore = actual.State;
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroStartupFollowUpOwnsTheNewlyEmittedSlotAcrossHitstop(bool early)
    {
        var doc = Example();
        Move(doc, "StandLightPunch")["contactTransition"] = new JsonObject
        {
            ["targetMoveId"] = "Fireball", ["earliestTick"] = 3, ["latestTick"] = 6, ["whiffTick"] = 5
        };
        Move(doc, "Fireball")["isFollowUp"] = true;
        Move(doc, "Fireball")["startupFrames"] = 0;
        Shot(doc)["maxAlive"] = 3;
        Shot(doc)["additionalSpawnFrames"] = new JsonArray(1);
        if (early) Policy(doc)["clashSpans"] = new JsonArray(Span(0, 4, Box(-3, 3)));
        var sim = Mirror(doc);
        var state = new BattleState(0, [Actor(0, -135), Actor(1, 135)], BattleState.CurrentStateVersion);
        for (int t = 0; t < 10 && state.Projectiles.Count == 0; t++)
            state = Replay(sim, state, t == 0 ? InputBits.LightPunch : 0).State;
        Assert.Equal("Fireball", state.Fighter(0).MoveId);
        Assert.Equal(1, Assert.Single(state.Projectiles).ProjectileId);
        Assert.Equal(1, state.Fighter(0).ProjectileSpawnMask);
        state = PauseCaster(state, 2);
        for (int i = 0; i < 2; i++)
        {
            state = Replay(sim, state).State;
            Assert.Equal(1, Assert.Single(state.Projectiles).ProjectileId);
        }
        state = Replay(sim, state).State;
        Assert.Equal(new[] { 1, 2 }, state.Projectiles.Select(p => p.ProjectileId));
        Assert.Equal(3, state.Fighter(0).ProjectileSpawnMask);
    }
}
