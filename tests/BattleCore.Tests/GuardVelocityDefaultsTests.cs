using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class GuardVelocityDefaultsTests
{
    private static AttackDefinition Strike(bool defaultsToGround, FixedPoint? blockKnockback) => new(
        45, 60, 20, 20, firstActiveFrame: 0, lastActiveFrame: 3,
        AttackHeight.Mid, damage: 10, hitstunFrames: 20, blockstunFrames: 10, hitstopFrames: 0,
        groundKnockback: FixedPoint.FromFraction(207, 20),
        groundKnockbackFriction: FixedPoint.FromFraction(17, 20),
        blockKnockback: blockKnockback,
        guardVelocityDefaultsToGround: defaultsToGround);

    private static FighterDefinition Fighter(bool defaultsToGround, FixedPoint? blockKnockback)
    {
        var move = new MoveDefinition("Strike", "Strike", 1, 4, 4, attacks: [Strike(defaultsToGround, blockKnockback)]);
        return new FighterDefinition("GuardVelocityProbe",
            [new CommandDefinition("Strike", Array.Empty<CommandDirection>(), InputBits.LightPunch)],
            [move]);
    }

    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits p1, InputBits p2) =>
        sim.Step(state, new FrameInput(state.Frame, p1, p2)).State;

    private static BattleState Block(bool defaultsToGround, FixedPoint? blockKnockback, bool mirrored = false)
    {
        var fighter = Fighter(defaultsToGround, blockKnockback);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, mirrored ? 60 : -60, mirrored ? Facing.Left : Facing.Right),
            FighterState.Create(1, 1000, 0, mirrored ? Facing.Right : Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        InputBits guard = mirrored ? InputBits.Left : InputBits.Right;
        state = Step(sim, state, InputBits.LightPunch, guard);
        for (int i = 0; i < 6 && state.Fighter(1).LogicState != FighterLogicState.Blockstun; i++)
            state = Step(sim, state, InputBits.None, guard);
        Assert.Equal(FighterLogicState.Blockstun, state.Fighter(1).LogicState);
        return state;
    }

    private static BattleSimulation ProjectileSimulation(AttackDefinition hit, bool timeline)
    {
        var projectile = timeline
            ? new ProjectileDefinition("Wave", new AttackDefinition(0, 0, 1, 1), FixedPoint.Zero,
                lifetimeFrames: 8, timeline: new ProjectileTimeline(2,
                    [new ProjectileHitSpan(1, 2, new FixedRect(0, 300, 0, 100), hit)]))
            : new ProjectileDefinition("Wave", hit, FixedPoint.Zero, lifetimeFrames: 8);
        var move = new MoveDefinition("Wave", "Cast", 1, 2, 2, projectiles: [projectile]);
        var fighter = new FighterDefinition("ProjectileGuardProbe",
            [new CommandDefinition("Cast", Array.Empty<CommandDirection>(), InputBits.LightPunch)],
            [move]);
        return new BattleSimulation(new FightRoster(fighter, fighter));
    }

    private static (BattleState State, BattleStepResult Step) ProjectileBlock(
        AttackDefinition hit, bool timeline, bool mirrored)
    {
        var sim = ProjectileSimulation(hit, timeline);
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, mirrored ? 60 : -60, mirrored ? Facing.Left : Facing.Right),
            FighterState.Create(1, 1000, 0, mirrored ? Facing.Right : Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        InputBits guard = mirrored ? InputBits.Left : InputBits.Right;
        state = Step(sim, state, InputBits.LightPunch, guard);
        for (int i = 0; i < 12; i++)
        {
            BattleStepResult step = sim.Step(state, new FrameInput(state.Frame, InputBits.None, guard));
            state = step.State;
            if (step.Events.Any(e => e.Type == BattleEventType.ProjectileBlocked))
                return (state, step);
        }
        throw new InvalidOperationException("Projectile was not blocked.");
    }

    private static AttackDefinition ProjectileHit(bool defaultsToGround, FixedPoint? blockKnockback) => new(
        0, 0, 200, 100, height: AttackHeight.Mid, damage: 10, hitstunFrames: 20, blockstunFrames: 10,
        groundKnockback: FixedPoint.FromInt(10), groundKnockbackFriction: FixedPoint.FromFraction(17, 20),
        blockKnockback: blockKnockback, guardVelocityDefaultsToGround: defaultsToGround);

    [Fact]
    public void OmittedGuardVelocityDefaultsToGroundVelocityWhileExplicitZeroStaysZero()
    {
        var defaults = Block(defaultsToGround: true, blockKnockback: null);
        Assert.Equal(10.35, defaults.Fighter(1).VelocityX.ToDouble(), 3);
        Assert.Equal(0.85, defaults.Fighter(1).KnockbackFriction.ToDouble(), 3);

        var mirrored = Block(defaultsToGround: true, blockKnockback: null, mirrored: true);
        Assert.Equal(-10.35, mirrored.Fighter(1).VelocityX.ToDouble(), 3);
        Assert.Equal(0.85, mirrored.Fighter(1).KnockbackFriction.ToDouble(), 3);

        var explicitZero = Block(defaultsToGround: false, blockKnockback: FixedPoint.Zero);
        Assert.Equal(0, explicitZero.Fighter(1).VelocityX.ToDouble(), 6);
        Assert.Equal(0, explicitZero.Fighter(1).KnockbackFriction.ToDouble(), 6);

        var legacy = Block(defaultsToGround: false, blockKnockback: FixedPoint.FromInt(7));
        Assert.Equal(7, legacy.Fighter(1).VelocityX.ToDouble(), 3);
        Assert.Equal(0.85, legacy.Fighter(1).KnockbackFriction.ToDouble(), 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProjectileBlockedUsesEffectiveGuardVelocityInBothDirections(bool timeline)
    {
        foreach (bool mirrored in new[] { false, true })
        {
            double sign = mirrored ? -1 : 1;
            var (defaults, _) = ProjectileBlock(ProjectileHit(true, null), timeline, mirrored);
            Assert.Equal(10 * sign, defaults.Fighter(1).VelocityX.ToDouble(), 3);
            Assert.Equal(0.85, defaults.Fighter(1).KnockbackFriction.ToDouble(), 3);

            var (explicitZero, _) = ProjectileBlock(ProjectileHit(false, FixedPoint.Zero), timeline, mirrored);
            Assert.Equal(0, explicitZero.Fighter(1).VelocityX.ToDouble(), 6);
            Assert.Equal(0, explicitZero.Fighter(1).KnockbackFriction.ToDouble(), 6);

            var (legacy, _) = ProjectileBlock(ProjectileHit(false, FixedPoint.FromInt(7)), timeline, mirrored);
            Assert.Equal(7 * sign, legacy.Fighter(1).VelocityX.ToDouble(), 3);
        }
    }

    [Fact]
    public void GuardVelocityDefaultValidationRejectsConflictingOrNegativeBlockKnockback()
    {
        Assert.Throws<ArgumentException>(() => Fighter(defaultsToGround: true,
            blockKnockback: FixedPoint.FromInt(1)));
        Assert.Throws<ArgumentException>(() => Fighter(defaultsToGround: true,
            blockKnockback: FixedPoint.FromFraction(1, 2)));
        Assert.Throws<ArgumentException>(() => Fighter(defaultsToGround: true,
            blockKnockback: FixedPoint.Zero));
        Assert.Throws<ArgumentException>(() => Fighter(defaultsToGround: true,
            blockKnockback: FixedPoint.FromInt(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Fighter(defaultsToGround: false,
            blockKnockback: FixedPoint.FromInt(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Strike(defaultsToGround: false,
            blockKnockback: FixedPoint.FromInt(-1)));
    }
}
