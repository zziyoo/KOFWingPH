using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MFirstLiveHelperTests
{
    const int HelperId=741;
    static JsonElement N(string kind,string value,params JsonElement[] args)=>JsonSerializer.SerializeToElement(new{kind,value,args});
    static JsonElement I(int value)=>N("number",value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static SourceControllerProgram Program(int state,int? initial,int? destroyAt=null)
    {
        var variables=new Dictionary<string,int>();
        if(initial.HasValue)variables.Add("var(4)",initial.Value);
        var rows=new List<object>();
        if(destroyAt.HasValue)
            rows.Add(new{kind="terminal",ignoreHitPause=false,persistent=0,values=new Dictionary<string,JsonElement>(),
                condition=N("binary","=",N("symbol","time"),I(destroyAt.Value))});
        return SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new{
            format=1,state,animation=0,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",
            initialVariables=variables,attackOwners=Array.Empty<int>(),controllers=rows}),0,16);
    }
    static BattleState Step(BattleSimulation sim,BattleState state)=>sim.Step(state,new FrameInput(state.Frame,0,0)).State;
    static SourceObjectRead First(SourceObjectsState state,int seat,int id,string slot)=>state.ReadFirstLiveOwned(seat,id,slot);

    [Fact]
    public void FirstLiveOwnerLookupUsesBirthOrderNotValueOrOtherSeatAndRetires()
    {
        var sim=new BattleSimulation(sourceObjects:new(
            [new("older",HelperId,Program(701,0,1)),new("newer",HelperId,Program(702,9)),
             new("peer",HelperId,Program(703,-7))],
            [SourceObjectSpawnRule.OnRoundStart(0,"older"),SourceObjectSpawnRule.OnRoundStart(1,"peer"),
             SourceObjectSpawnRule.OnRoundStart(0,"newer")]));
        var s=Step(sim,BattleState.CreateDefault());
        Assert.Equal(new[]{1,2,3},s.SourceObjects!.Instances.Select(o=>o.InstanceId));
        Assert.Equal(SourceObjectReadKind.Ambiguous,s.SourceObjects.ReadUnique(0,HelperId,"var(4)").Kind);
        Assert.Equal(new SourceObjectRead(SourceObjectReadKind.Found,0),First(s.SourceObjects,0,HelperId,"var(4)"));
        Assert.Equal(new SourceObjectRead(SourceObjectReadKind.Found,-7),First(s.SourceObjects,1,HelperId,"var(4)"));
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        for(int i=0;i<2;i++){
            s=Step(sim,s);restored=Step(sim,restored);
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
            Assert.Equal(First(s.SourceObjects!,0,HelperId,"var(4)"),First(restored.SourceObjects!,0,HelperId,"var(4)"));
        }
        Assert.Equal(new[]{2,3},s.SourceObjects!.Instances.Select(o=>o.InstanceId));
        Assert.Equal(new SourceObjectRead(SourceObjectReadKind.Found,9),First(s.SourceObjects,0,HelperId,"var(4)"));
        Assert.Equal(new SourceObjectRead(SourceObjectReadKind.Found,-7),First(s.SourceObjects,1,HelperId,"var(4)"));
    }

    [Fact]
    public void FirstLiveHelperDoesNotSkipAnUninitializedOldestOrBorrowAForeignActor()
    {
        var sim=new BattleSimulation(sourceObjects:new(
            [new("unset",HelperId,Program(701,null)),new("set",HelperId,Program(702,9)),new("other",43,Program(703,1))],
            [SourceObjectSpawnRule.OnRoundStart(0,"unset"),SourceObjectSpawnRule.OnRoundStart(0,"set"),
             SourceObjectSpawnRule.OnRoundStart(1,"other")]));
        var s=Step(sim,BattleState.CreateDefault()).SourceObjects!;
        Assert.Equal(SourceObjectReadKind.Uninitialized,First(s,0,HelperId,"var(4)").Kind);
        Assert.Equal(SourceObjectReadKind.Foreign,First(s,1,HelperId,"var(4)").Kind);
        Assert.Equal(SourceObjectReadKind.Missing,First(s,0,999,"var(4)").Kind);
        Assert.Throws<ArgumentException>(()=>First(s,0,0,"var(4)"));
        Assert.Throws<ArgumentException>(()=>First(s,2,HelperId,"var(4)"));
    }
}
