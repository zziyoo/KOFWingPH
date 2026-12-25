using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19F7GlobalCreationTests
{
    static object N(string k,string v,params object[] a)=>new {kind=k,value=v,args=a};
    static object I(int n)=>N("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Missing(int id)=>N("unary","!",N("numhelper","",I(id)));
    static JsonElement Gate(int id,int from=0)=>JsonSerializer.SerializeToElement(
        N("group","&&",N("group","&&",N("symbol","alive"),N("unary","!",N("symbol","ishelper"))),
        N("group","&&",N("binary",">=",N("symbol","gametime"),I(from)),Missing(id))));
    internal static SourceControllerProgram Neutral(int id=1,int total=2) => SourceControllerProgram.ParseObject(
        JsonSerializer.SerializeToElement(new {format=1,state=id,animation=id,frameStarts=new[]{0},
        initialMoveType="I",initialStateType="S",initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),
        controllers=Array.Empty<object>()}), total);
    static SourceObjectSpawnRule G(int seat,string target,int id,int from=0,bool ignore=false)=>
        SourceObjectSpawnRule.OnGlobalTick(seat,target,Gate(id,from),ignore);
    static BattleState Step(BattleSimulation sim,BattleState s,InputBits a=0)=>
        sim.Step(s,new FrameInput(s.Frame,a,InputBits.None)).State;
    [Fact]
    public void DelayedGateSpansRootActionsAndPersistentObjectDoesNotExpireAtTimelineEnd()
    {
        var sim=new BattleSimulation(sourceObjects:new([new("keep",71,Neutral(),persistentLifetime:true)],
            [G(0,"keep",71,3),G(1,"keep",71,4)]));
        var s=BattleState.CreateDefault();
        for(int i=0;i<3;i++)s=Step(sim,s,i==0?InputBits.LightPunch:0);
        Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,s);Assert.Equal(0,Assert.Single(s.SourceObjects!.Instances).StateTicks);
        s=Step(sim,s);Assert.Equal(new[]{1,0},s.SourceObjects!.Instances.Select(v=>v.StateTicks));
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        for(int i=0;i<64;i++){
            s=Step(sim,s);restored=Step(sim,restored);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        }
        Assert.Equal(new[]{1,2},s.SourceObjects!.Instances.Select(v=>v.InstanceId));
        Assert.Equal(new[]{65,64},s.SourceObjects!.Instances.Select(v=>v.StateTicks));
    }
    [Fact]
    public void SameSourceCreationUsesReservationsAndRetirementReopensNextFrame()
    {
        var plan=new SourceObjectPlan([new("first",7,Neutral()),new("second",7,Neutral(2))],
            [G(0,"first",7),G(0,"second",7),G(1,"second",7)]);
        var sim=new BattleSimulation(sourceObjects:plan);
        var a=Step(sim,BattleState.CreateDefault());
        Assert.Equal(new[]{"first","second"},a.SourceObjects!.Instances.Select(v=>v.DefinitionId));
        var b=Step(sim,a);var c=Step(sim,b);Assert.Empty(c.SourceObjects!.Instances);
        var d=Step(sim,c);Assert.Equal(new[]{3,4},d.SourceObjects!.Instances.Select(v=>v.InstanceId));
    }
    [Fact]
    public void GlobalPausePreventsRequestsAndHitstopPermissionIsSeatLocal()
    {
        var sim=new BattleSimulation(sourceObjects:new([new("unit",7,Neutral())],
            [G(0,"unit",7),G(1,"unit",7,ignore:true)]));
        var s=BattleState.CreateDefault();var fighters=s.Fighters.Select(f=>f with {HitstopRemainingFrames=2}).ToArray();
        var paused=new BattleState(0,fighters,s.StateVersion,scriptedPause:new(1,0,true));
        var after=Step(sim,paused);Assert.Null(after.SourceObjects);
        var hit=Step(sim,after);Assert.Equal(1,Assert.Single(hit.SourceObjects!.Instances).OwnerSeat);
        var end=Step(sim,new BattleState(hit.Frame,hit.Fighters,hit.StateVersion,roundTimerRemainingFrames:1,sourceObjects:hit.SourceObjects));
        Assert.True(end.Round.IsFinished);Assert.Empty(end.SourceObjects!.Instances);
    }
    [Fact]
    public void GlobalRulesAreBudgetedEvenWhenFalseAndCreationCannotOverflow()
    {
        var def=new SourceObjectDefinition("unit",7,Neutral());var s=BattleState.CreateDefault();
        var exec=new BattleSimulation(sourceObjects:new([def],[G(0,"unit",7,30),G(1,"unit",7,30)],controllerBudget:1));
        Assert.Contains("budget",Assert.Throws<InvalidOperationException>(()=>Step(exec,s)).Message);
        var spawn=new BattleSimulation(sourceObjects:new([def],[G(0,"unit",7),G(1,"unit",7)],spawnBudget:1));
        Assert.Contains("budget",Assert.Throws<InvalidOperationException>(()=>Step(spawn,s)).Message);
        Assert.Null(s.SourceObjects);
    }
}
