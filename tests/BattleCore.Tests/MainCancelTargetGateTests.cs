using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class MainCancelTargetGateTests
{
    [Theory]
    [InlineData(0,10,false)]
    [InlineData(1000,100,false)]
    [InlineData(1000,10,true)]
    public void ReservedLoadedCancelCannotBypassResourceOrDistance(int power,int distance,bool accepted)
    {
        var source=new MoveDefinition("source","start",2,6,2,reservedCancels:[
            new ReservedCancelDefinition("reserved",0,9,MoveCancelPhases.Startup|MoveCancelPhases.Active|MoveCancelPhases.Recovery)]);
        var target=new MoveDefinition("target","reserved",2,3,2,powerCost:1000,maximumStartBodyDistance:FixedPoint.FromInt(20));
        var command=new CommandDefinition("reserved",[CommandDirection.Forward],InputBits.LightPunch,
            maxSequenceFrames:1,buttonToleranceFrames:0,priority:4,bufferLifetimeFrames:0,
            bufferPolicy:new CommandBufferPolicy(true,4,1,1),reserveGroundInput:true,reserveOnEdgeDirection:true);
        var f=new FighterDefinition("gate",[new("start",[],InputBits.LightKick),command],[source,target],groundBodyWidths:new GroundBodyWidths(15,16),useCommandPriority:true);
        var press=InputBits.Right|InputBits.LightPunch;
        var rec=RecognitionState.Empty.Advance(press,Facing.Right,10,0,f.Commands,useCommandPriority:true);
        var tick=FighterStateMachine.Tick(FighterLogicState.Active,"source",3,DirectionResolver.Resolve(press,Facing.Right),
            rec,f,10,moveStartedFrame:5,moveElapsedFrames:5,power:power,
            opponentDistance:FixedPoint.FromInt(distance),opponentBodyDistance:FixedPoint.FromInt(distance));
        Assert.Equal(accepted?"target":"source",tick.MoveId);
    }

    [Fact]
    public void PaidSystemGuardCancelIsNotClassifiedAsAnOrdinarySuper()
    {
        var command=new CommandDefinition("gc",[],InputBits.HeavyPunch|InputBits.HeavyKick);
        var move=new MoveDefinition("gc","gc",2,2,2,guardCancel:new GuardCancelDefinition("gc",1000),powerCost:1000);
        Assert.Equal(MoveCancelTier.None,MoveCancelTiers.Classify(move,command));
    }

    [Fact]
    public void UnboundReservedPlaceholderIsNotDisplayedAsPlayableCancel()
    {
        var source=new MoveDefinition("source","start",2,3,5,reservedCancels:[
            new ReservedCancelDefinition("unbound",0,9,MoveCancelPhases.Startup|MoveCancelPhases.Active|MoveCancelPhases.Recovery)]);
        var command=new CommandDefinition("unbound",[CommandDirection.Forward],InputBits.LightPunch,
            maxSequenceFrames:1,buttonToleranceFrames:0,priority:4,bufferLifetimeFrames:0,
            bufferPolicy:new CommandBufferPolicy(true,4,1,1),reserveGroundInput:true,reserveOnEdgeDirection:true);
        var f=new FighterDefinition("gate",[new("start",[],InputBits.LightKick),command],[source],useCommandPriority:true);
        var row=MoveListBuilder.BuildRows(new FightRoster(f,f),0).Single(r=>r.Move.MoveId=="source");
        Assert.Empty(row.CancelWindows);
        Assert.False(row.CancelCoversWholeMove);
    }
}
