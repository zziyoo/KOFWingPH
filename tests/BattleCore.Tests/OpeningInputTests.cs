using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class OpeningInputTests
{
    [Theory]
    [InlineData(11, true)]
    [InlineData(0, false)]
    [InlineData(null, false)]
    public void PreFightAttackUsesActualMoveOptInAndStartsOnFirstCombatTick(int? bufferFrames, bool starts)
    {
        var move = new MoveDefinition("Jab", "A", 2, 3, 4, actionBufferFrames: bufferFrames);
        var fighter = new FighterDefinition("Test", [new CommandDefinition("A", [], InputBits.LightPunch)], [move],
            useStandardActionBuffer: true);
        var roster = new FightRoster(fighter, fighter);
        var session = new BattleSession(simulation: new BattleSimulation(roster));
        session.Scheduler.Pause();
        var buffer = new InputBuffer();
        var initial = session.CurrentState;
        var samples = Enumerable.Range(0, 11).Select(i => new FrameInput(i,
            i == 0 ? InputBits.LightPunch : InputBits.None, InputBits.None)).ToArray();
        session.PrimeOpeningInputs(samples, buffer);
        Assert.Equal(11, session.CurrentState.Frame);
        Assert.Equal(11, session.Scheduler.TotalSteps);
        Assert.Equal(initial.Fighter(0).PositionX, session.CurrentState.Fighter(0).PositionX);
        Assert.Equal(initial.Fighter(1).Health, session.CurrentState.Fighter(1).Health);
        Assert.Equal(initial.RoundTimerRemainingFrames, session.CurrentState.RoundTimerRemainingFrames);
        Assert.All(session.CurrentState.Fighters, f => Assert.Null(f.MoveId));
        session.StepExact(1, inputSource: buffer);
        Assert.Equal(starts ? "Jab" : null, session.CurrentState.Fighter(0).MoveId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void HeldBackSurvivesTheOpeningWithoutAnyMovementBeforeFight(int seat)
    {
        var session = new BattleSession();
        session.Scheduler.Pause();
        var buffer = new InputBuffer();
        var initial = session.CurrentState;
        var samples = Enumerable.Range(0, 11).Select(i => new FrameInput(i,
            seat == 0 ? InputBits.Left : InputBits.None, seat == 1 ? InputBits.Right : InputBits.None)).ToArray();
        session.PrimeOpeningInputs(samples, buffer);
        Assert.Equal(initial.Fighter(seat).PositionX, session.CurrentState.Fighter(seat).PositionX);
        session.StepExact(1, inputSource: buffer);
        Assert.NotEqual(initial.Fighter(seat).PositionX, session.CurrentState.Fighter(seat).PositionX);
        Assert.Throws<InvalidOperationException>(() => session.PrimeOpeningInputs(samples, buffer));
    }
}
