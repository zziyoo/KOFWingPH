using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19F8RootGlobalsTests
{
    static JsonElement N(string k,string v,params JsonElement[] a)=>JsonSerializer.SerializeToElement(new {kind=k,value=v,args=a});
    static JsonElement I(int i)=>N("number",i.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static JsonElement Bank(int id)=>N("rootvar","var",I(id),I(-100),I(100));
    static JsonElement Op(string op,JsonElement a,JsonElement b)=>N("binary",op,a,b);
    static JsonElement No(int id)=>N("unary","!",N("numhelper","",I(id)));
    static BattleState Next(BattleSimulation sim,BattleState s,InputBits l=0,InputBits r=0)=>
        sim.Step(s,new FrameInput(s.Frame,l,r)).State;
    [Fact]
    public void SourceOrderedBankIsSeatScopedAndNotAnActionLocalOrAConstant()
    {
        var a=new FighterDefinition("alpha",[new("go",[],InputBits.LightPunch)],[new("move","go",1,1,1)],useCommandPriority:true);
        var b=new FighterDefinition("beta",[new("go",[],InputBits.LightPunch)],[new("move","go",1,1,1)],useCommandPriority:true);
        var sim=new BattleSimulation(new FightRoster(a,b),sourceObjects:new(
           [new("u",7,R19F7GlobalCreationTests.Neutral(),persistentLifetime:true)],
           [SourceObjectSpawnRule.OnGlobalTick(0,"u",No(7),order:1),SourceObjectSpawnRule.OnGlobalTick(1,"u",No(7),order:1)],
           rootScopes:[
              new(0,["var(1)","var(2)"],[new(0,false,"var(1)",I(1),I(9)),new(2,false,"var(2)",I(1),N("numhelper","",I(7)))],
                  [new("go",Op("=",Bank(1),I(9)))]),
              new(1,["var(1)"],[new(0,false,"var(1)",I(1),I(6))],[new("go",Op("=",Bank(1),I(9)))])]));
        var s=Next(sim,BattleState.CreateDefault(),InputBits.LightPunch,InputBits.LightPunch);
        Assert.Equal("move",s.Fighter(0).MoveId);Assert.Null(s.Fighter(1).MoveId);
        Assert.Equal(9,s.SourceObjects!.RootVariables![0]["var(1)"]);Assert.Equal(1,s.SourceObjects.RootVariables[0]["var(2)"]);
        Assert.Equal(6,s.SourceObjects.RootVariables[1]["var(1)"]);Assert.False(s.SourceObjects.RootVariables[1].ContainsKey("var(2)"));
        Assert.Equal(34,s.StateVersion);
        var saved=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        for(int i=0;i<12;i++){saved=Next(sim,saved);s=Next(sim,s);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(saved));}
    }
    [Fact]
    public void MissingSlotDoesNotTurnIntoZeroOrAnotherSeatsInitializedValue()
    {
        var def=new SourceObjectDefinition("u",7,R19F7GlobalCreationTests.Neutral());
        var sim=new BattleSimulation(sourceObjects:new([def],[SourceObjectSpawnRule.OnGlobalTick(0,"u",No(7),order:1)],
            rootScopes:[new(0,["var(5)"],[new(0,true,"var(5)",I(1),I(1))],[])]));
        Assert.ThrowsAny<InvalidOperationException>(()=>Next(sim,BattleState.CreateDefault()));
    }
    [Fact]
    public void SourcePowerComputesRealExponentAndRejectsUnprovedRange()
    {
        JsonElement Prog(JsonElement v)=>JsonSerializer.SerializeToElement(new{format=1,state=7,animation=0,frameStarts=new[]{0},
             initialMoveType="I",initialStateType="S",initialVariables=new Dictionary<string,int>{{"var(1)",0}},attackOwners=Array.Empty<int>(),
             controllers=new[]{new{kind="varset",persistent=1,ignoreHitPause=false,condition=I(1),values=new Dictionary<string,JsonElement>{{"var(1)",v}}}}});
        var good=SourceControllerProgram.ParseObject(Prog(Op("**",I(2),I(9))),6);
        var sim=new BattleSimulation(sourceObjects:new([new("x",98,good)],[SourceObjectSpawnRule.OnRoundStart(0,"x")]));
        var s=Next(sim,Next(sim,BattleState.CreateDefault())); Assert.Equal(512,s.SourceObjects!.ReadUnique(0,98,"var(1)").Value);
        Assert.Throws<ArgumentException>(()=>SourceControllerProgram.ParseObject(Prog(Op("**",I(10),I(10))),6));
    }

    [Fact]
    public void ExactRootParentWritesAndGuardsHaveDistinctTickBoundaries()
    {
        object Row(string kind, int value)=>new{kind,persistent=0,ignoreHitPause=false,condition=Op("=",N("symbol","time"),I(0)),values=new Dictionary<string,JsonElement>{{"var(7)",I(value)}}};
        var p=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new{format=1,state=3,animation=3,frameStarts=new[]{0},
            initialMoveType="I",initialStateType="S",initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),
            controllers=new[]{Row("parentvarset",3),Row("parentvaradd",4)}}),4);
        var d=new SourceObjectDefinition("child",42,p);
        var f=new FighterDefinition("unit",[new("go",[],InputBits.LightPunch)],[new("move","go",1,1,1)],useCommandPriority:true);
        var plan=new SourceObjectPlan([d],[SourceObjectSpawnRule.OnGlobalTick(0,"child",No(42),order:0)],
            rootScopes:[new(0,["var(7)"],[],[new("go",Op("=",Bank(7),I(7)))])]);
        var sim=new BattleSimulation(new FightRoster(f,f),sourceObjects:plan);var s=Next(sim,BattleState.CreateDefault());
        s=Next(sim,s,InputBits.LightPunch); Assert.Null(s.Fighter(0).MoveId); Assert.Equal(7,s.SourceObjects!.RootVariables![0]["var(7)"]);
        s=Next(sim,s);s=Next(sim,s,InputBits.LightPunch);
        Assert.Equal("move",s.Fighter(0).MoveId);Assert.Empty(s.SourceObjects!.RootVariables![1]);
        var stop=new BattleState(s.Frame,s.Fighters,s.StateVersion,roundTimerRemainingFrames:1,sourceObjects:s.SourceObjects);
        var end=Next(sim,stop);Assert.True(end.Round.IsFinished);
        Assert.All(end.SourceObjects!.RootVariables!,bank=>Assert.Empty(bank));
    }
    [Fact]
    public void RejectUndeclaredReadAndAmbiguousControllerOrder()
    {
        var def=new SourceObjectDefinition("unit",7,R19F7GlobalCreationTests.Neutral());
        Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([def],[SourceObjectSpawnRule.OnGlobalTick(0,"unit",Bank(2))]));
        Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([def],[SourceObjectSpawnRule.OnGlobalTick(0,"unit",No(7),order:0)],
            rootScopes:[new(0,["var(0)"],[new(0,false,"var(0)",I(1),I(0))],[])]));
    }
    [Fact]
    public void PriorPopulationAndEarlierGlobalReservationsDoNotIncludeLateActionRequests()
    {
        var units=new[]{new SourceObjectDefinition("once",8,R19F7GlobalCreationTests.Neutral(),persistentLifetime:true),
            new SourceObjectDefinition("monitor",8,R19F7GlobalCreationTests.Neutral(),persistentLifetime:true)};
        var sim=new BattleSimulation(sourceObjects:new(units,[SourceObjectSpawnRule.OnRoundStart(0,"once"),
            SourceObjectSpawnRule.OnGlobalTick(0,"monitor",No(8),order:3)],
            rootScopes:[new(0,["var(4)"],[new(4,false,"var(4)",I(1),N("numhelper","",I(8)))],[])]));
        var first=Next(sim,BattleState.CreateDefault());
        Assert.Equal(new[]{"monitor","once"},first.SourceObjects!.Instances.Select(x=>x.DefinitionId));
        Assert.Equal(1,first.SourceObjects.RootVariables![0]["var(4)"]);
        var after=Next(sim,first);Assert.Equal(2,after.SourceObjects!.Instances.Count);
        Assert.Equal(2,after.SourceObjects.RootVariables![0]["var(4)"]);
    }
}
