using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class ProjectileWindowTests
{
    private static BattleSimulation Mirror(JsonNode doc)
    {
        var fighter = Load(doc);
        return new BattleSimulation(new(fighter, fighter));
    }

    private static void DelayedHitDef(JsonNode doc)
    {
        var shot = Shot(doc);
        shot["timeline"] = new JsonObject
        {
            ["movementFrames"] = 90, ["projectileClash"] = true, ["removeAfterFirstContact"] = true,
            ["hitSpans"] = new JsonArray(new JsonObject
            {
                ["firstFrame"] = 10, ["lastFrame"] = 50, ["localHitbox"] = Box(-8, 8),
                ["hit"] = shot["hit"]!.DeepClone(), ["guardDamage"] = 7
            })
        };
    }

    [Fact]
    public void SeparationAfterAnAgeZeroClashDoesNotChargeAgainOnFirstFlight()
    {
        var doc = Example();
        Policy(doc)["clashSpans"] = new JsonArray(Span(0, 10, Box(-2, 2)));
        Shot(doc)["hit"]!["offsetForward"]!["numerator"] = 100;
        var sim = Mirror(doc);
        var state = new BattleState(0, [Actor(0, -100), Actor(1, 100)], BattleState.CurrentStateVersion);
        for (int t = 0; t < 7; t++)
        {
            var key = t == 0 ? InputBits.LightKick : InputBits.None;
            var step = Replay(sim, state, key, key);
            if (t == 5) Assert.Single(step.EventAnchors);
            else Assert.Empty(step.EventAnchors);
            state = step.State;
        }
        Assert.Equal(2, state.Projectiles.Count);
        Assert.All(state.Projectiles, p => Assert.Equal(2, p.RemainingClashHits));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FirstFlightUsesThePreviousHitDefOnlyWhenLiveAtBirth(bool contactOnSpawn)
    {
        var doc = Example();
        DelayedHitDef(doc);
        var timeline = Shot(doc)["timeline"]!;
        timeline["contactOnSpawnFrame"] = contactOnSpawn;
        timeline["hitSpans"]![0]!["firstFrame"] = 1;
        Policy(doc)["clashHitbox"] = Box(-1, 1);
        Policy(doc)["clashHits"] = 1;
        var sim = Mirror(doc);
        var state = new BattleState(0, [Actor(0, -55), Actor(1, 55)], BattleState.CurrentStateVersion);
        for (int frame = 0; frame <= 5; frame++)
        {
            var key = frame == 0 ? InputBits.LightKick : InputBits.None;
            state = Replay(sim, state, key, key).State;
        }
        // At birth the two shots are at -4 and +4. They exchange sides on the
        // next tick without overlapping at either endpoint.
        Assert.Equal(new[] { FixedPoint.FromInt(-4), FixedPoint.FromInt(4) }, state.Projectiles.Select(p => p.PositionX));
        var step = Replay(sim, state);
        Assert.Equal(contactOnSpawn ? 1 : 0, step.EventAnchors.Count);
        Assert.Equal(contactOnSpawn ? 0 : 2, step.State.Projectiles.Count);
    }

    [Fact]
    public void IsolatedWindowsWorkBeforeFirstHitDefAndAreVisibleInDebugProjection()
    {
        var doc = Example();
        DelayedHitDef(doc);
        Policy(doc)["reflectionSpans"] = new JsonArray(Span(1, 1, Box(48, 51)));
        Policy(doc)["clashSpans"] = new JsonArray(Span(2, 2, Box(-8, 8)));
        var sim = Mirror(doc);
        var first = ShotAt(1, 0, -6);
        var second = ShotAt(2, 0, -22);
        var turn = Replay(sim, Duel([second, first], reflect1: true));
        Assert.Equal(1, Assert.Single(turn.Events).ProjectileId);
        var wave = turn.State.Projectiles[0];
        var def = sim.Roster.Player1.FindMoveById("Fireball")!.Projectiles[0];
        Assert.Null(BattleSimulation.ProjectileHitboxForDisplay(wave, def));
        Assert.Empty(BattleSimulation.ProjectileInteractionBoxesForDisplay(wave, def, false));
        Assert.Equal(new FixedRect(-51, -48, 56, 64),
            Assert.Single(BattleSimulation.ProjectileInteractionBoxesForDisplay(wave, def, true)));
        var clash = Replay(sim, turn.State);
        Assert.Single(clash.EventAnchors);
        Assert.All(clash.State.Projectiles, p => Assert.Equal(2, p.RemainingClashHits));
        Assert.Empty(clash.ContactBoxes);
        Assert.All(clash.State.Fighters, f => Assert.Equal(1000, f.Health));
    }

    [Theory]
    [InlineData("ReverseHorizontal", -6, 6)]
    [InlineData("ResponderFacing", -6, -6)]
    [InlineData("ReverseHorizontal", 0, 0)]
    [InlineData("ResponderFacing", 0, 0)]
    public void ReverseOrFollowReflectorWithoutChangingVerticalSpeed(string direction, int horizontal, int result)
    {
        var doc = Example();
        Window(doc)["reflectionDirection"] = direction;
        Policy(doc)["reflectionSpans"] = new JsonArray(Span(1, 8, Box(-10, 4)));
        var sim = Mirror(doc);
        var shot = ShotAt(1, 0, 55) with { VelocityX = horizontal, VelocityY = 2, SpawnFacing = Facing.Left };
        var turn = Replay(sim, Duel([shot], reflect1: true));
        var entity = Assert.Single(turn.State.Projectiles);
        Assert.Equal(direction == "ReverseHorizontal" ? Facing.Right : Facing.Left, entity.SpawnFacing);
        Assert.Equal((FixedPoint.FromInt(result), FixedPoint.FromInt(2)), (entity.VelocityX, entity.VelocityY));
        var next = Assert.Single(Replay(sim, turn.State).State.Projectiles);
        Assert.Equal((entity.PositionX + result, entity.PositionY + 2), (next.PositionX, next.PositionY));
        Assert.Equal(1, next.ReflectionCount);
    }

    [Theory]
    [InlineData("default", 40)]
    [InlineData("scale", 60)]
    [InlineData("fixed", 41)]
    [InlineData("zero", 0)]
    [InlineData("ko", 1000)]
    public void LastSuccessfulResponseReplacesFixedOrScaledDamageAndCreditsActualOwner(string mode, int expected)
    {
        var first = Example();
        var second = Example();
        foreach (var doc in new[] { first, second })
        {
            Window(doc)["boxes"] = new JsonArray(Box(-25, 200, 0, 100));
            Policy(doc)["maxReflections"] = 2;
            Shot(doc)["hit"]!["getPowerHit"] = 17;
            Shot(doc)["hit"]!["givePowerHit"] = 9;
        }
        Window(second)["reflectionFixedDamage"] = 73;
        switch (mode)
        {
            case "scale": Window(first)["reflectionDamageMultiplier"] = 1.5m; break;
            case "fixed": Window(first)["reflectionFixedDamage"] = 41; break;
            case "zero": Window(first)["reflectionFixedDamage"] = 0; break;
            case "ko": Window(first)["reflectionFixedDamage"] = int.MaxValue; break;
        }
        var sim = new BattleSimulation(new(Load(first), Load(second)));
        var step = Replay(sim, Duel([ShotAt(1, 0, -6)], true, true));
        Assert.Equal(73, Assert.Single(step.State.Projectiles).ReflectionFixedDamage);
        Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileReflected);
        step = Replay(sim, step.State);
        Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileReflected);
        var twice = Assert.Single(step.State.Projectiles);
        Assert.Equal((0, 0, 2, 88), (twice.OwnerFighterId, twice.DefinitionOwner, twice.ReflectionCount, twice.RemainingLifetime));
        for (int i = 0; i < 32 && step.State.Projectiles.Count > 0; i++)
        {
            step = Replay(sim, step.State);
            Assert.DoesNotContain(step.Events, e => e.Type == BattleEventType.ProjectileReflected);
        }
        var hit = Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((1, 0, 1, expected), (hit.ProjectileId, hit.SourceFighterId, hit.TargetFighterId, hit.Amount));
        Assert.Equal(1000 - expected, step.State.Fighter(1).Health);
        Assert.Equal((17, 9), (step.State.Fighter(0).Power, step.State.Fighter(1).Power));
        Assert.Equal(mode == "ko", step.Events.Any(e => e.Type == BattleEventType.Knockout));
    }

    [Theory]
    [InlineData(false, 49)]
    [InlineData(true, 8)]
    public void FixedDamageUsesNewOwnerScaleAndLeavesGuardChipAlone(bool guard, int expected)
    {
        var caster = Example();
        var responder = Example();
        DelayedHitDef(caster);
        Policy(caster)["reflectionSpans"] = new JsonArray(Span(1, 1, Box(-5, 5)));
        Window(responder)["reflectionFixedDamage"] = 41;
        responder["outgoingDamageMultiplier"] = 1.5m;
        caster["incomingDamageMultiplier"] = 0.8m;
        var sim = new BattleSimulation(new(Load(caster), Load(responder)));
        var result = Replay(sim, Duel([ShotAt(1, 0, 50)], reflect1: true));
        for (int i = 0; i < 36 && result.ContactBoxes.Count == 0; ++i)
            result = Replay(sim, result.State, guard ? InputBits.Left : InputBits.None);
        Assert.Equal(guard, Assert.Single(result.ContactBoxes).Blocked);
        Assert.Equal(1, Assert.Single(result.Events, e => e.Type == (guard
            ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit)).ProjectileId);
        Assert.Equal(1000 - expected, result.State.Fighter(0).Health);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStaticReflectionBoxCanDifferFromTheProjectileClashAndBodyBoxes(bool timeline)
    {
        var doc = Example();
        Policy(doc)["clashHitbox"] = Box(-5, 5);
        Policy(doc)["reflectionHitbox"] = Box(50, 53);
        if (timeline)
        {
            DelayedHitDef(doc);
            var hit = Shot(doc)["timeline"]!["hitSpans"]![0]!;
            hit["firstFrame"] = 1;
            hit["clashHitbox"] = Box(-10, 10);
        }
        var sim = Mirror(doc);
        var p = ShotAt(1, 0, -6);
        var result = Replay(sim, Duel([p], reflect1: true));
        var shot = Assert.Single(result.State.Projectiles);
        Assert.Single(result.Events, e => e.Type == BattleEventType.ProjectileReflected);
        var def = sim.Roster.Player1.FindMoveById("Fireball")!.Projectiles[0];
        var clash = Assert.Single(BattleSimulation.ProjectileInteractionBoxesForDisplay(shot, def, false));
        var sensor = Assert.Single(BattleSimulation.ProjectileInteractionBoxesForDisplay(shot, def, true));
        Assert.Equal(timeline ? new FixedRect(-10, 10, 56, 64) : new FixedRect(-5, 5, 56, 64), clash);
        Assert.Equal(new FixedRect(-53, -50, 56, 64), sensor);
        Assert.NotEqual(sensor, BattleSimulation.ProjectileHitboxForDisplay(shot, def));
        Assert.Empty(result.ContactBoxes);
    }
}
