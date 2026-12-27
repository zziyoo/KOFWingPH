using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F34ExplodTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F35PhaseRuntimeTests
{
    private static SourceControllerProgram Program(int state,params object[] controllers)=>SourceControllerProgram.ParseObject(
        JsonSerializer.SerializeToElement(new{format=1,state,animation=state,frameStarts=new[]{0},initialMoveType="I",initialStateType="S",
            initialVariables=new Dictionary<string,int>{{"var(0)",0}},attackOwners=Array.Empty<int>(),controllers}),12);
    private static object C(string kind,Dictionary<string,JsonElement>? values=null)=>new {
        kind,condition=N(1),persistent=1,ignoreHitPause=false,values=values??new()};

    [Theory]
    [InlineData(Facing.Left,-1)]
    [InlineData(Facing.Right,1)]
    public void RootBindingUsesActualRootSpaceAndExpiresOnTheObjectClock(Facing rootFacing,int sign)
    {
        var space=new ObjectSpaceContext(new(100,50,3,2),Facing.Left,20,70,0){RootY=7,RootFacing=rootFacing};
        space.BindRoot(2,4,-8,1);space.AdvanceMotion();
        Assert.Equal(20+4*sign,space.Pose.X.ToIntTruncated());Assert.Equal(15,space.Pose.Y.ToIntTruncated());
        Assert.Equal(rootFacing,space.Facing);Assert.Equal(1,space.Binding!.Value.Remaining);
        space.AdvanceMotion();Assert.Null(space.Binding);
        space.AdvanceMotion();Assert.Equal(23+4*sign,space.Pose.X.ToIntTruncated());
    }

    [Theory]
    [InlineData(0,Facing.Left)]
    [InlineData(-1,Facing.Left)]
    [InlineData(1,Facing.Right)]
    public void BindingFacingIsIndependentOfWorldVelocity(int facing,Facing expected)
    {
        var space=new ObjectSpaceContext(new(0,0,-3,2),Facing.Left,20,70,0){RootFacing=Facing.Right};
        space.BindRoot(-1,0,0,facing);space.AdvanceMotion();
        Assert.Equal(expected,space.Facing);Assert.Equal(-3,space.Pose.VelocityX.ToIntTruncated());
        Assert.Equal(-1,space.Binding!.Value.Remaining);
    }

    [Fact]
    public void LaterHelperReadsEarlierRetirementButTheRootStillStartsFromCommittedPopulation()
    {
        var a=Program(70,C("terminal"));
        var b=Program(71,C("varset",new(){{"var(0)",E("numhelper","",N(7))}}));
        var plan=new SourceObjectPlan([new("a",7,a),new("b",8,b)],
            [SourceObjectSpawnRule.OnRoundStart(0,"a"),SourceObjectSpawnRule.OnRoundStart(0,"b")]);
        var simulation=new NewKOF.BattleCore.Simulation.BattleSimulation(sourceObjects:plan);
        var first=simulation.Step(BattleState.CreateDefault(),new(0,0,0)).State;
        Assert.Equal(1,first.SourceObjects!.CountOwned(0,7));
        var second=simulation.Step(first,new(1,0,0)).State;
        Assert.Equal(0,Assert.Single(second.SourceObjects!.Instances).Execution.Variables["var(0)"]);
    }

    [Fact]
    public void PhaseContinuationCannotTurnAnOrdinaryCombatOrInputObjectIntoAnOutroProgram()
    {
        var p=Program(70);var binding=new SourceObjectInputProfile(InputBits.LightPunch,"var(0)",false);
        Assert.Throws<ArgumentException>(()=>new SourceObjectDefinition("bad",7,p,binding,persistentLifetime:true,phases:SourceObjectPhases.Battle|SourceObjectPhases.RoundOutro));
        var d=new SourceObjectDefinition("ordinary",7,p,persistentLifetime:true,phases:SourceObjectPhases.Battle|SourceObjectPhases.RoundOutro);
        Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([d],[SourceObjectSpawnRule.OnRoundStart(0,"ordinary")]));
    }

    [Fact]
    public void SoundEventSurvivesTheEmittingObjectsActualReleaseAndCheckpoint()
    {
        var p=Program(70,C("playsnd",new(){{"group",N(9)},{"number",N(0)},{"channel",N(3)}}),C("terminal"));
        var plan=new SourceObjectPlan([new("speaker",7,p)],[SourceObjectSpawnRule.OnRoundStart(0,"speaker")]);
        var simulation=new NewKOF.BattleCore.Simulation.BattleSimulation(sourceObjects:plan);
        var first=simulation.Step(BattleState.CreateDefault(),new(0,0,0)).State;
        var second=simulation.Step(first,new(1,0,0)).State;
        Assert.Empty(second.SourceObjects!.Instances);var sound=Assert.Single(second.SourceObjects.Signals!);
        Assert.Equal((1,9,0,3),(sound.Frame,sound.Group,sound.Number,sound.Channel));
        Assert.Equal(BattleCheckpoint.Write(second),BattleCheckpoint.Write(BattleCheckpoint.Read(BattleCheckpoint.Write(second))));
        var third=simulation.Step(second,new(2,0,0)).State;Assert.Null(third.SourceObjects!.Signals);
    }
}
