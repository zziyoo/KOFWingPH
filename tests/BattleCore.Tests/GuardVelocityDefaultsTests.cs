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
    private static FighterDefinition Fighter(bool defaultsToGround, FixedPoint blockKnockback)
    {
        var hit = new AttackDefinition(45, 60, 20, 20, firstActiveFrame: 0, lastActiveFrame: 3,
            AttackHeight.Mid, damage: 10, hitstunFrames: 20, blockstunFrames: 10, hitstopFrames: 0,
            groundKnockback: FixedPoint.FromFraction(207, 20),
            groundKnockbackFriction: FixedPoint.FromFraction(17, 20),
            blockKnockback: blockKnockback,
            guardVelocityDefaultsToGround: defaultsToGround);
        var move = new MoveDefinition("Strike", "Strike", 1, 4, 4, attacks: [hit]);
        return new FighterDefinition("GuardVelocityProbe",
            [new CommandDefinition("Strike", Array.Empty<CommandDirection>(), InputBits.LightPunch)],
            [move]);
    }

    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits p1, InputBits p2) =>
        sim.Step(state, new FrameInput(state.Frame, p1, p2)).State;

    private static BattleState Block(bool defaultsToGround, FixedPoint blockKnockback)
    {
        var fighter = Fighter(defaultsToGround, blockKnockback);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, -60, Facing.Right),
            FighterState.Create(1, 1000, 0, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        state = Step(sim, state, InputBits.LightPunch, InputBits.Right);
        for (int i = 0; i < 6 && state.Fighter(1).LogicState != FighterLogicState.Blockstun; i++)
            state = Step(sim, state, InputBits.None, InputBits.Right);
        Assert.Equal(FighterLogicState.Blockstun, state.Fighter(1).LogicState);
        return state;
    }

    [Fact]
    public void OmittedGuardVelocityDefaultsToGroundVelocityWhileExplicitZeroStaysZero()
    {
        var defaults = Block(defaultsToGround: true, blockKnockback: FixedPoint.Zero);
        Assert.Equal(10.35, defaults.Fighter(1).VelocityX.ToDouble(), 3);
        Assert.Equal(0.85, defaults.Fighter(1).KnockbackFriction.ToDouble(), 3);

        var explicitZero = Block(defaultsToGround: false, blockKnockback: FixedPoint.Zero);
        Assert.Equal(0, explicitZero.Fighter(1).VelocityX.ToDouble(), 6);
        Assert.Equal(0, explicitZero.Fighter(1).KnockbackFriction.ToDouble(), 6);
    }

    [Fact]
    public void GuardVelocityDefaultValidationRejectsConflictingBlockKnockback()
    {
        Assert.Throws<ArgumentException>(() => Fighter(defaultsToGround: true,
            blockKnockback: FixedPoint.FromInt(1)));
        Assert.Throws<ArgumentException>(() => Fighter(defaultsToGround: true,
            blockKnockback: FixedPoint.FromFraction(1, 2)));
    }
}
