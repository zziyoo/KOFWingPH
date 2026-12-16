using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R17ProjectileInteractionTests
{
    private static FixedPoint N(int x) => FixedPoint.FromInt(x);
    private static readonly FixedRect ReflectBox = new(-50, 50, 0, 100);

    private static (BattleSimulation Sim, BattleState State) Setup(
        ProjectileInteractionProfile? a = null, ProjectileInteractionProfile? b = null,
        ProjectileResponse response = ProjectileResponse.LegacyReversal, bool strike = false, bool mirror = false)
    {
        FighterDefinition Fighter(string id, ProjectileInteractionProfile? policy, bool responding) => new(id,
            [new CommandDefinition("A", [], InputBits.LightPunch), new CommandDefinition("B", [], InputBits.LightKick)],
            [new MoveDefinition(id + "Cast", "A", 1, 2, 1,
                projectiles: [new ProjectileDefinition(id + "Wave", new AttackDefinition(0, 50, 12, 12,
                    damage: 31, hitstunFrames: 10, blockstunFrames: 5), 2, maxAlive: 4, interaction: policy)]),
             new MoveDefinition(id + "Response", "B", 1, 8, 1,
                attacks: strike && responding ? [new AttackDefinition(0, 50, 50, 50)] : [],
                reversals: responding && !strike ? [new MoveReversal(0, 9, [ReflectBox], 0, 0, response)] : [])],
            MovementDefinition.CreateDefault());
        var roster = new FightRoster(Fighter("One", mirror ? b : a, mirror), Fighter("Two", mirror ? a : b, !mirror));
        var fighters = new[] {FighterState.Create(0, 1000, -150, Facing.Right),
            FighterState.Create(1, 1000, 50, Facing.Left) with {
                LogicState = FighterLogicState.Active, MoveId = "TwoResponse",
                MoveStartedFrame = 0, MoveElapsedFrames = 1, PhaseRemainingFrames = 7 }};
        var entity = new ProjectileState(1, 0, "OneWave", "OneCast", 45, 50, 2, 0, 120);
        if (mirror)
        {
            fighters[0] = FighterState.Create(0, 1000, -50, Facing.Right) with {
                LogicState = FighterLogicState.Active, MoveId = "OneResponse", MoveStartedFrame = 0,
                MoveElapsedFrames = 1, PhaseRemainingFrames = 7 };
            fighters[1] = FighterState.Create(1, 1000, 150, Facing.Left);
            entity = entity with { OwnerFighterId = 1, TypeId = "TwoWave", SourceMoveId = "TwoCast",
                PositionX = -45, VelocityX = -2 };
        }
        return (new BattleSimulation(roster), new BattleState(2, fighters, BattleState.CurrentStateVersion,
            projectiles: [entity], nextProjectileId: 2));
    }

    private static BattleStepResult Step(BattleSimulation sim, BattleState state) =>
        sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReflectTransfersCreditButRetainsDefinitionAndVelocityAcrossSnapshot(bool mirror)
    {
        int original = mirror ? 1 : 0;
        var (sim, state) = Setup(new(reflectable: true), response: ProjectileResponse.Reflect, mirror: mirror);
        var result = Step(sim, state);
        var p = Assert.Single(result.State.Projectiles);
        Assert.Equal(1-original, p.OwnerFighterId);
        Assert.Equal(original, p.DefinitionOwner);
        Assert.Equal(N(mirror ? 2 : -2), p.VelocityX);
        Assert.Equal(1, p.ReflectionCount);
        Assert.Equal(1000, result.State.Fighter(1-original).Health);
        Assert.Contains(result.Events, e => e.Type == BattleEventType.ProjectileReflected && e.ProjectileId == 1);
        var resumed = new BattleState(result.State.Frame, result.State.Fighters, result.State.StateVersion,
            projectiles: result.State.Projectiles, nextProjectileId: result.State.NextProjectileId);
        Assert.Equal(Step(sim, result.State).State.Projectiles, Step(sim, resumed).State.Projectiles);
        var travel = result.State;
        for (int i = 0; i < 120 && travel.Fighter(original).Health == 1000; i++) travel = Step(sim, travel).State;
        Assert.Equal(969, travel.Fighter(original).Health);
    }

    [Fact]
    public void NonReflectableProjectileHitsThroughReflectWindow()
    {
        var (sim, state) = Setup(new(reflectable: false), response: ProjectileResponse.Reflect);
        var result = Step(sim, state);
        Assert.Empty(result.State.Projectiles);
        Assert.Equal(969, result.State.Fighter(1).Health);
    }

    [Theory]
    [InlineData(true, 1000)]
    [InlineData(false, 969)]
    public void OrdinaryStrikeOnlyDestroysOptedInProjectiles(bool destructible, int health)
    {
        var (sim, state) = Setup(new(destructibleByStrikes: destructible), strike: true);
        Assert.Equal(health, Step(sim, state).State.Fighter(1).Health);
    }

    [Theory]
    [InlineData(3, 0, 1, 0, 1, 2)]
    [InlineData(3, 2, 1, 0, 1, 3)]
    [InlineData(1, 0, 1, 0, 0, 0)]
    public void ClashUsesConfiguredDurabilityAndPriority(int hitsA, int priorityA, int hitsB,
        int priorityB, int survivors, int remaining)
    {
        var (sim, state) = Setup(new(clashHits: hitsA, priority: priorityA), new(clashHits: hitsB, priority: priorityB));
        var p = state.Projectiles[0] with { PositionX = -40 };
        var other = new ProjectileState(2, 1, "TwoWave", "TwoCast", -40, 50, -2, 0, 120);
        state = new BattleState(state.Frame, state.Fighters, state.StateVersion,
            projectiles: [p, other], nextProjectileId: 3);
        var result = Step(sim, state);
        Assert.Equal(survivors, result.State.Projectiles.Count);
        if (survivors > 0) Assert.Equal(remaining, result.State.Projectiles[0].RemainingClashHits);
    }

    [Fact]
    public void OldSnapshotsRejectNewAuthoritativeFields()
    {
        var (_, state) = Setup();
        Assert.Throws<ArgumentException>(() => new BattleState(2, state.Fighters, 27,
            projectiles: [state.Projectiles[0] with { ReflectionCount = 1, DefinitionOwnerFighterId = 0 }], nextProjectileId: 2));
    }

    [Fact]
    public void ProfileRejectsInvalidValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProjectileInteractionProfile(clashHits: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProjectileInteractionProfile(priority: -1));
    }

    [Fact]
    public void ThreeHitProjectileSpendsOneDurabilityForEachOpposingProjectile()
    {
        var (sim, state) = Setup(new(clashHits: 3), new());
        var own = state.Projectiles[0] with { PositionX = -40 };
        var others = new[] { 2, 3 }.Select(id => new ProjectileState(id, 1, "TwoWave", "TwoCast", -40, 50, -2, 0, 120));
        state = new BattleState(state.Frame, state.Fighters, state.StateVersion,
            projectiles: new[] {own}.Concat(others).ToArray(), nextProjectileId: 4);
        var next = Step(sim, state);
        Assert.Equal(1, Assert.Single(next.State.Projectiles).RemainingClashHits);
        Assert.Equal(2, next.Events.Count(e => e.Type == BattleEventType.ProjectileClash));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonClashableEntitiesDoNotConsumeEitherProjectile(bool first)
    {
        var (sim, state) = Setup(new(clashesWithProjectiles: !first), new(clashesWithProjectiles: first));
        state = new BattleState(state.Frame, state.Fighters, state.StateVersion, projectiles:
            [state.Projectiles[0] with {PositionX = -40},
             new ProjectileState(2, 1, "TwoWave", "TwoCast", -40, 50, -2, 0, 120)], nextProjectileId: 3);
        Assert.Equal(2, Step(sim, state).State.Projectiles.Count);
    }

    [Fact]
    public void FrozenStrikeDoesNotEraseAProjectile()
    {
        var (sim, state) = Setup(new(destructibleByStrikes: true), strike: true);
        state = new BattleState(state.Frame, [state.Fighter(0), state.Fighter(1) with {HitstopRemainingFrames = 1}],
            state.StateVersion, projectiles: state.Projectiles, nextProjectileId: 2);
        var next = Step(sim, state);
        Assert.DoesNotContain(next.Events, e => e.Type == BattleEventType.ProjectileDestroyed);
        Assert.Equal(969, next.State.Fighter(1).Health);
    }

    [Fact]
    public void SuperPauseDefersReflectionWhileLegacyProjectileClockContinues()
    {
        var (sim, state) = Setup(new(reflectable: true), response: ProjectileResponse.Reflect);
        state = new BattleState(state.Frame, state.Fighters, state.StateVersion,
            projectiles: state.Projectiles, nextProjectileId: 2, superPause: new SuperPauseState(0, 2, 0));
        var next = Step(sim, state);
        Assert.Empty(next.State.Projectiles);
        Assert.Equal(969, next.State.Fighter(1).Health);
        Assert.DoesNotContain(next.Events, e => e.Type == BattleEventType.ProjectileReflected);
    }

    [Fact]
    public void ExplicitSuperPauseFreezePreservesEntityAndDefersAllInteractions()
    {
        var (sim, state) = Setup(new(reflectable: true, freezeDuringSuperPause: true), response: ProjectileResponse.Reflect);
        state = new BattleState(state.Frame, state.Fighters, state.StateVersion,
            projectiles: state.Projectiles, nextProjectileId: 2, superPause: new SuperPauseState(0, 2, 0));
        var next = Step(sim, state);
        Assert.Equal(state.Projectiles, next.State.Projectiles);
        Assert.Equal(1000, next.State.Fighter(1).Health);
        Assert.DoesNotContain(next.Events, e => e.Type == BattleEventType.ProjectileReflected);
    }
}

