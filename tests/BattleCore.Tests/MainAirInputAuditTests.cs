using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class MainAirInputAuditTests
{
    [Theory]
    [InlineData(true,0,false)] // ground-locked press was pruned; no proof it was a jump input
    [InlineData(true,3,false)] // ground-locked press is still observable
    [InlineData(false,0,true)] // unlocked origin remains known even after edge pruning
    [InlineData(false,3,true)] // actual unlocked PreJump/Airborne press is still observable
    public void DelayedAirInputNeedsEvidenceOfUnlockedJumpGesture(bool locked,int tolerance,bool allowed)
    {
        var command=new CommandDefinition("air",[],InputBits.HeavyPunch,
            buttonToleranceFrames:tolerance,bufferLifetimeFrames:0);
        var move=new MoveDefinition("air","air",1,2,2,MoveAllowedStates.Airborne,
            excludeFromActionBuffer:true);
        var f=new FighterDefinition("air-test",[command],[move],useCommandPriority:true,useStandardActionBuffer:true);
        var rec=RecognitionState.Empty.Advance(InputBits.HeavyPunch,Facing.Right,0,0,f.Commands,
            useCommandPriority:true,actionBufferFrames:11,actionInputLocked:locked,airActionInputLocked:locked);
        rec=rec.Advance(InputBits.None,Facing.Right,1,0,f.Commands,useCommandPriority:true,actionBufferFrames:11);
        if(tolerance==0)Assert.Empty(rec.Presses);
        Assert.Contains(rec.Buffer,r=>!r.Consumed);
        var tick=FighterStateMachine.Tick(FighterLogicState.Airborne,null,0,
            DirectionResolver.Resolve(InputBits.None,Facing.Right),rec,f,1,actionBufferFrames:11);
        Assert.Equal(allowed?FighterLogicState.AirAttack:FighterLogicState.Airborne,tick.State);
        Assert.Equal(allowed?"air":null,tick.MoveId);
    }
}
