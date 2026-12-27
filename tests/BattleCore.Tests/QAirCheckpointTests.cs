using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class QAirCheckpointTests
{
    [Theory]
    [InlineData(true,0)]
    [InlineData(false,0)]
    [InlineData(true,3)]
    [InlineData(false,3)]
    public void RestoredBufferNeedsTheSameAirPermission(bool locked, int tolerance)
    {
        var command = new CommandDefinition("air", [], InputBits.HeavyPunch,
            buttonToleranceFrames:tolerance, bufferLifetimeFrames:0);
        var move = new MoveDefinition("air","air",1,2,2,MoveAllowedStates.Airborne,
            excludeFromActionBuffer:true);
        var fighter = new FighterDefinition("air-test",[command],[move],
            useCommandPriority:true, useStandardActionBuffer:true);
        var pressed = RecognitionState.Empty.Advance(InputBits.HeavyPunch, Facing.Right, 0, 0,
            fighter.Commands, useCommandPriority:true, actionBufferFrames:11,
            actionInputLocked:locked, airActionInputLocked:locked);
        RecognitionState Advance(RecognitionState r) => r.Advance(InputBits.None, Facing.Right, 1, 0,
            fighter.Commands, useCommandPriority:true, actionBufferFrames:11);
        static RecognitionState RoundTrip(RecognitionState rec)
        {
            var s = new BattleState(rec.LastObservedFrame + 1, [
                FighterState.Create(0,1000,-30,Facing.Right) with { Recognition=rec },
                FighterState.Create(1,1000,30,Facing.Left)], BattleState.CurrentStateVersion);
            var bytes = BattleCheckpoint.Write(s);
            var restored = BattleCheckpoint.Read(bytes);
            Assert.Equal(bytes,BattleCheckpoint.Write(restored));
            Assert.Equal(rec,restored.Fighter(0).Recognition);
            return restored.Fighter(0).Recognition!;
        }

        var live = Advance(pressed);
        var fork = RoundTrip(Advance(RoundTrip(pressed)));
        Assert.Equal(live,fork);
        Assert.Equal(tolerance == 0, fork.Presses.Count == 0);
        var result = Assert.Single(fork.Buffer, r => !r.Consumed);
        // v29 preserves a sampled denial, including after its button is gone.
        Assert.Equal(!locked, result.Match.AirInputUnlocked);
        Assert.Equal(!locked, fork.Last!.AirInputUnlocked);
        Assert.Equal(locked, fork.IsDelayedAction(result.Match,1,air:true));
        var tick = FighterStateMachine.Tick(FighterLogicState.Airborne,null,0,
            DirectionResolver.Resolve(InputBits.None,Facing.Right),fork,fighter,1,actionBufferFrames:11);
        Assert.Equal(locked ? FighterLogicState.Airborne : FighterLogicState.AirAttack,tick.State);
    }
}
