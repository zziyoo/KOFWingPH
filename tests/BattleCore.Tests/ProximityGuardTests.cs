using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class ProximityGuardTests
{
    private const string MoveId = "Threat";
    private const string EntityId = "ThreatEntity";
    private const int EntityLifetime = 25;
    private const int GuardDistance = 230;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BackMovementStopsOnCommittedStartupThreatAndResumesAtTheExclusiveEnd(bool mirrored)
    {
        var (simulation, initial) = Setup(mirrored, moveThreatFrames: 3, targetX: 60);
        int sign = mirrored ? -1 : 1;
        InputBits back = mirrored ? InputBits.Left : InputBits.Right;

        BattleState state = Step(simulation, initial, back, InputBits.LightPunch);
        FixedPoint guardX = sign * FixedPoint.FromFraction(123, 2);
        Assert.Equal(guardX, state.Fighter(1).PositionX);
        Assert.Equal(FighterLogicState.Startup, state.Fighter(0).LogicState);
        Assert.Equal(0, state.Fighter(0).MoveElapsedFrames);

        for (int elapsed = 1; elapsed <= 3; elapsed++)
        {
            state = Step(simulation, state, back);
            Assert.Equal(elapsed, state.Fighter(0).MoveElapsedFrames);
            Assert.Equal(guardX, state.Fighter(1).PositionX);
        }

        state = Step(simulation, state, back);
        Assert.Equal(4, state.Fighter(0).MoveElapsedFrames);
        Assert.Equal(guardX + sign * FixedPoint.FromFraction(3, 2), state.Fighter(1).PositionX);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OptInGuardEntryUsesPriorBackwardMomentumUntilBelowOne(bool mirrored)
    {
        var (legacy, initial) = Setup(mirrored, moveThreatFrames: 7, targetX: 60);
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json"));
        JsonNode configuration = JsonNode.Parse(json)!;
        configuration["preserveGuardEntryMomentum"] = true;
        configuration["movement"]!["walkBackwardSpeed"] = JsonNode.Parse("""{"numerator":811,"denominator":256}""");
        configuration["movement"]!["groundReaction"] = JsonNode.Parse("""
            {"velocityRetention":{"numerator":17,"denominator":20},"lastHitStepScale":{"numerator":3,"denominator":5}}
            """);
        FighterDefinition target = FighterDataLoader.Load(configuration.ToJsonString());
        var simulation = new BattleSimulation(new FightRoster(legacy.Roster.Player1, target));
        int sign = mirrored ? -1 : 1;
        InputBits back = mirrored ? InputBits.Left : InputBits.Right;
        BattleState state = Step(simulation, initial, back, InputBits.LightPunch);
        FixedPoint expected = initial.Fighter(1).PositionX + sign * target.Movement.WalkBackwardSpeed;
        Assert.Equal(expected, state.Fighter(1).PositionX);

        FixedPoint retention = FixedPoint.FromFraction(17, 20);
        FixedPoint residual = target.Movement.WalkBackwardSpeed * retention;
        for (int tick = 1; tick <= 7; tick++)
        {
            if (residual >= FixedPoint.One)
                expected += sign * residual;
            state = Step(simulation, state, back);
            Assert.Equal(expected, state.Fighter(1).PositionX);
            Assert.Equal(FighterLogicState.Standing, state.Fighter(1).LogicState);
            residual *= retention;
        }

        state = Step(simulation, state, back);
        Assert.Equal(expected + sign * target.Movement.WalkBackwardSpeed, state.Fighter(1).PositionX);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void GroundBlockstunExitCanHoldPositionForOnlyTheTransitionTick(bool hold, bool mirrored)
    {
        var (legacy, initial) = Setup(mirrored, targetX: 60);
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json"));
        JsonNode configuration = JsonNode.Parse(json)!;
        if (hold)
            configuration["holdGroundBlockstunExitPosition"] = true;
        FighterDefinition target = FighterDataLoader.Load(configuration.ToJsonString());
        var simulation = new BattleSimulation(new FightRoster(legacy.Roster.Player1, target));
        FighterState guarding = initial.Fighter(1) with
        {
            LogicState = FighterLogicState.Blockstun,
            StunRemainingFrames = 1,
            HitstopRemainingFrames = 1,
        };
        var duringStop = new BattleState(0, [initial.Fighter(0), guarding], initial.StateVersion);
        InputBits back = mirrored ? InputBits.Left : InputBits.Right;
        FixedPoint step = target.Movement.WalkBackwardSpeed * (mirrored ? -1 : 1);

        BattleState frozen = Step(simulation, duringStop, back);
        Assert.Equal(guarding.PositionX, frozen.Fighter(1).PositionX);
        Assert.Equal(FighterLogicState.Blockstun, frozen.Fighter(1).LogicState);

        BattleState exit = Step(simulation, frozen, back);
        FixedPoint exitX = guarding.PositionX + (hold ? FixedPoint.Zero : step);
        Assert.Equal(FighterLogicState.Standing, exit.Fighter(1).LogicState);
        Assert.Equal(exitX, exit.Fighter(1).PositionX);
        Assert.Equal(0, exit.Fighter(1).ProjectileGuardRecoveryRemaining);
        Assert.Equal(exitX + step, Step(simulation, exit, back).Fighter(1).PositionX);
    }

    [Theory]
    [InlineData(229, true, true, true)]
    [InlineData(230, true, true, false)]
    [InlineData(231, true, true, false)]
    [InlineData(60, false, true, false)]
    [InlineData(60, true, false, false)]
    public void ThreatRequiresSourceOptInAndStrictForwardDistance(
        int distance, bool sourceOptIn, bool forward, bool stationary)
    {
        var (simulation, initial) = Setup(mirrored: false, moveThreatFrames: 3, targetX: distance,
            sourceOptIn: sourceOptIn, sourceFacing: forward ? Facing.Right : Facing.Left);
        BattleState started = Step(simulation, initial, InputBits.None, InputBits.LightPunch);
        BattleState back = Step(simulation, started, InputBits.Right);
        FixedPoint expectedX = stationary ? distance : FixedPoint.FromFraction(2 * distance + 3, 2);
        Assert.Equal(expectedX, back.Fighter(1).PositionX);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedEntityThreatUsesItsSpawnFacingAndEndsBeforeItDisappears(bool mirrored)
    {
        const int threatFrames = 13;
        int sign = mirrored ? -1 : 1;
        Facing facing = mirrored ? Facing.Left : Facing.Right;
        var (simulation, initial) = Setup(mirrored, targetX: 60, entityThreatFrames: threatFrames,
            sourceFacing: mirrored ? Facing.Right : Facing.Left);
        InputBits back = mirrored ? InputBits.Left : InputBits.Right;
        ProjectileState entity = new(1, 0, EntityId, MoveId, FixedPoint.Zero, FixedPoint.Zero, sign,
            FixedPoint.Zero, EntityLifetime - (threatFrames - 1), facing, HasContact: true);
        var duringThreat = new BattleState(0, initial.Fighters, initial.StateVersion,
            projectiles: [entity], nextProjectileId: 2);

        BattleState atEnd = Step(simulation, duringThreat, back);
        Assert.Equal(initial.Fighter(1).PositionX, atEnd.Fighter(1).PositionX);
        Assert.Equal(EntityLifetime - threatFrames, Assert.Single(atEnd.Projectiles).RemainingLifetime);
        Assert.Equal(FighterLogicState.Standing, atEnd.Fighter(0).LogicState);

        BattleState afterThreat = Step(simulation, atEnd, back);
        Assert.Equal(initial.Fighter(1).PositionX + sign * FixedPoint.FromFraction(3, 2),
            afterThreat.Fighter(1).PositionX);
        Assert.True(Assert.Single(afterThreat.Projectiles).HasContact);
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(0, true, true)]
    [InlineData(1, true, false)]
    [InlineData(1, false, true)]
    public void BoxOnlyThreatFreezesWithItsSourceAndNeverGeneratesContact(int source, bool mirrored, bool corner)
    {
        int sign = mirrored ? -1 : 1;
        int target = 1 - source;
        var (prototype, initial) = Setup(mirrored, 80, moveThreatFrames: 2, sourceOptIn: false,
            moveBox: new FixedRect(40, 100, 30, 90));
        var simulation = source == 0 ? prototype :
            new BattleSimulation(new FightRoster(prototype.Roster.Player2, prototype.Roster.Player1));
        FixedPoint targetX = corner ? (mirrored ? simulation.Stage.MinX : simulation.Stage.MaxX) : sign * 80;
        FighterState[] fighters = new FighterState[2];
        fighters[source] = initial.Fighter(0) with { Id = source, PositionX = targetX - sign * 80 };
        fighters[target] = initial.Fighter(1) with { Id = target, PositionX = targetX };
        var opening = new BattleState(0, fighters, initial.StateVersion);
        var command = source == 0 ? new FrameInput(0, InputBits.LightPunch, InputBits.None)
            : new FrameInput(0, InputBits.None, InputBits.LightPunch);
        BattleState started = simulation.Step(opening, command).State;
        fighters[source] = started.Fighter(source) with { HitstopRemainingFrames = 2 };
        fighters[target] = started.Fighter(target);
        var checkpoint = new BattleState(started.Frame, fighters, started.StateVersion);
        InputBits back = mirrored ? InputBits.Left : InputBits.Right;
        FrameInput[] inputs = Enumerable.Range(checkpoint.Frame, 5).Select(frame => source == 0
            ? new FrameInput(frame, InputBits.None, back) : new FrameInput(frame, back, InputBits.None)).ToArray();
        BattleState state = checkpoint;
        for (int i = 0; i < inputs.Length; i++)
        {
            BattleStepResult result = simulation.Step(state, inputs[i]);
            FighterState after = result.State.Fighter(target);
            Assert.Empty(result.Contacts);
            Assert.Empty(result.ContactBoxes);
            Assert.Empty(result.Events);
            Assert.Equal(1000, after.Health);
            Assert.Equal(0, after.StunRemainingFrames);
            Assert.Equal(0, after.HitstopRemainingFrames);
            Assert.Equal(FighterLogicState.Standing, after.LogicState);
            Assert.Equal(i < 4 || corner, after.PositionX == targetX);
            Assert.Equal(i < 4, AnimationResolver.ResolveGuardStance(state.Fighter(target), after,
                state.Fighter(source), prototype.Roster.Player1, null, [], defenderDefinition: prototype.Roster.Player2));
            state = result.State;
        }
        BattleState replay = inputs.Aggregate(checkpoint, (s, input) => simulation.Step(s, input).State);
        Assert.Equal(state.Fighter(0), replay.Fighter(0));
        Assert.Equal(state.Fighter(1), replay.Fighter(1));
    }

    [Fact]
    public void LoaderAcceptsLocalGuardAreasOnlyWithAValidWindowAndGeometry()
    {
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json"));
        JsonNode data = JsonNode.Parse(json)!;
        JsonNode move = data["moves"]!.AsArray().Single(m => m!["moveId"]!.GetValue<string>() == "Fireball")!;
        JsonNode entity = move["projectiles"]![0]!;
        JsonNode box = JsonNode.Parse("""
            {"minX":{"numerator":-3,"denominator":2},"maxX":{"numerator":182,"denominator":1},
             "minY":{"numerator":-5,"denominator":1},"maxY":{"numerator":71,"denominator":1}}
            """)!;
        move["guardThreatBox"] = box;
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(data.ToJsonString()));
        move["guardThreatFrames"] = 4;
        JsonObject timeline = new()
        {
            ["movementFrames"] = 10,
            ["guardThreatBox"] = box.DeepClone(),
            ["hitSpans"] = new JsonArray(new JsonObject
            {
                ["firstFrame"] = 1, ["lastFrame"] = 2,
                ["localHitbox"] = box.DeepClone(), ["hit"] = entity["hit"]!.DeepClone(),
            }),
        };
        entity["timeline"] = timeline;
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(data.ToJsonString()));
        timeline["guardThreatFrames"] = 5;
        MoveDefinition loaded = FighterDataLoader.Load(data.ToJsonString()).FindMoveById("Fireball")!;
        Assert.Equal(new FixedRect(FixedPoint.FromFraction(-3, 2), 182, -5, 71), loaded.GuardThreatBox);
        Assert.Equal(loaded.GuardThreatBox, Assert.Single(loaded.Projectiles).Timeline!.GuardThreatBox);

        timeline["guardThreatFrames"] = 91;
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(data.ToJsonString()));
        timeline["guardThreatFrames"] = 5;
        box["maxY"]!["numerator"] = -5;
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(data.ToJsonString()));
        box["maxY"]!["numerator"] = GroundHurtboxes.MaxLocalCoordinate + 1;
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(data.ToJsonString()));
    }

    [Theory]
    [InlineData(30, 0, false)]
    [InlineData(31, 119, true)]
    [InlineData(31, 120, false)]
    [InlineData(220, 121, false)]
    public void ExplicitAreaReplacesLegacyRangeAndRequiresPositiveOverlap(int reach, int bottom, bool expected)
    {
        var (simulation, initial) = Setup(false, 60, 3, moveBox: new FixedRect(0, reach, bottom, 150));
        BattleState started = Step(simulation, initial, InputBits.None, InputBits.LightPunch);
        BattleState back = Step(simulation, started, InputBits.Right);
        FighterState defender = started.Fighter(1);
        Assert.Equal(expected, defender.PositionX == back.Fighter(1).PositionX);
        Assert.Equal(expected, AnimationResolver.ResolveGuardStance(defender, back.Fighter(1), started.Fighter(0),
            simulation.Roster.Player1, GuardDistance, [], defenderDefinition: simulation.Roster.Player2));

        // Use actual posture boxes when present, even if the generic standing rectangle overlaps.
        var shortBody = new FighterDefinition("ShortBody", [], [], groundHurtboxes:
            new GroundHurtboxes([new FixedRect(-5, 5, 0, 80)], [new FixedRect(-5, 5, 0, 40)]));
        Assert.False(GuardThreat.ForMove(started.Fighter(0), simulation.Roster.Player1)!.Value.Covers(defender, shortBody));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    public void RetainedEntityBoxUsesSpawnFacingAndHeightWithoutOwnerDistance(bool mirrored, int y)
    {
        int sign = mirrored ? -1 : 1;
        var (simulation, initial) = Setup(mirrored, 80, entityThreatFrames: 13, sourceOptIn: false,
            sourceFacing: mirrored ? Facing.Right : Facing.Left, entityBox: new FixedRect(40, 60, 119, 132));
        ProjectileState entity = new(1, 0, EntityId, MoveId, 10 * sign, y, sign, 0,
            EntityLifetime - 12, mirrored ? Facing.Left : Facing.Right, HasContact: true);
        var state = new BattleState(0, initial.Fighters, initial.StateVersion, projectiles: [entity], nextProjectileId: 2);
        ProjectileDefinition definition = Assert.Single(simulation.Roster.Player1.FindMoveById(MoveId)!.Projectiles);
        Assert.Equal(mirrored ? new FixedRect(-70, -50, y + 119, y + 132) : new FixedRect(50, 70, y + 119, y + 132),
            GuardThreat.ForProjectile(entity, definition, null)!.Value.Box);

        InputBits back = mirrored ? InputBits.Left : InputBits.Right;
        BattleState atEnd = Step(simulation, state, back);
        Assert.Equal(y == 0, state.Fighter(1).PositionX == atEnd.Fighter(1).PositionX);
        Assert.Equal(y == 0, AnimationResolver.ResolveGuardStance(state.Fighter(1), atEnd.Fighter(1), state.Fighter(0),
            simulation.Roster.Player1, null, state.Projectiles, defenderDefinition: simulation.Roster.Player2));
        Assert.Null(GuardThreat.ForProjectile(Assert.Single(atEnd.Projectiles), definition, null));
        Assert.NotEqual(atEnd.Fighter(1).PositionX, Step(simulation, atEnd, back).Fighter(1).PositionX);
    }

    private static (BattleSimulation, BattleState) Setup(bool mirrored, int targetX, int? moveThreatFrames = null,
        int? entityThreatFrames = null, bool sourceOptIn = true, Facing? sourceFacing = null,
        FixedRect? moveBox = null, FixedRect? entityBox = null)
    {
        var command = new CommandDefinition("5A", [], InputBits.LightPunch);
        ProjectileDefinition[] entities = [];
        if (entityThreatFrames is not null)
        {
            var attack = new AttackDefinition(0, 0, 1, 1);
            var timeline = new ProjectileTimeline(11,
                [new ProjectileHitSpan(1, 2, new FixedRect(0, 1, 0, 1), attack)],
                guardThreatFrames: entityThreatFrames, guardThreatBox: entityBox);
            entities = [new ProjectileDefinition(EntityId, attack, 1, lifetimeFrames: EntityLifetime, timeline: timeline)];
        }

        var move = new MoveDefinition(MoveId, command.CommandId, 2, 1, 4,
            projectiles: entities, guardThreatFrames: moveThreatFrames, guardThreatBox: moveBox);
        var source = new FighterDefinition("ThreatSource", [command], [move],
            forwardGuardDistance: sourceOptIn ? GuardDistance : null);
        var target = new FighterDefinition("Target", [], []);
        var simulation = new BattleSimulation(new FightRoster(source, target));
        FighterState one = FighterState.Create(0, 1000, 0, sourceFacing ?? (mirrored ? Facing.Left : Facing.Right));
        FighterState two = FighterState.Create(1, 1000, mirrored ? -targetX : targetX, mirrored ? Facing.Right : Facing.Left);
        return (simulation, new BattleState(0, [one, two], BattleState.CreateDefault().StateVersion));
    }

    private static BattleState Step(BattleSimulation simulation, BattleState state, InputBits target,
        InputBits source = InputBits.None) => simulation.Step(state, new FrameInput(state.Frame, source, target)).State;
}
