using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeMixedPriorityTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object N(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Eq(object a,object b)=>E("binary","=",a,b);
    static object Root()=>E("rootvar","var",N(59),N(-1),N(1));
    static object Count(int id)=>E("numhelper","",N(id));
    static object Not(object a)=>E("unary","!",a);
    static object Cmd()=>E("helpercommand","pulse");
    static object Local(int id)=>E("symbol",$"var({id})");
    static object Write(string type,int slot,object condition,object value)=>new{kind=type,persistent=1,ignoreHitPause=false,condition,
        values=new Dictionary<string,object>{{ $"var({slot})",value}}};
    static object Terminal(object condition)=>new{kind="terminal",persistent=1,ignoreHitPause=false,condition,values=new Dictionary<string,object>()};
    static JsonNode Def(string id,int sourceId,string type,Dictionary<string,int> vars,params object[] controllers)=>JsonSerializer.SerializeToNode(new{
        id,sourceId,totalFrames=120,input=new{nativeCommands=new[]{
            new{id="pulse",press=1,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true}},
            allowSameNameVariants=false,faceOpponent=false},
        program=new{format=1,state=sourceId,animation=0,frameStarts=new[]{0},initialMoveType=type,initialStateType="S",
            initialVariables=vars,attackOwners=Array.Empty<int>(),controllers}})!;
    static JsonNode Global(string target,int id,int order)=>JsonSerializer.SerializeToNode(new{
        phase="GlobalTick",targetDefinitionId=target,order,ignoreHitPause=false,
        pauseClock=new{pauseMoveTime=-1,superMoveTime=-1},condition=Not(Count(id))})!;
    static JsonNode Tail()=>JsonSerializer.SerializeToNode(new{
        phase="RootMinusOneTail",targetDefinitionId="tail",order=10,earlierCommandIds=new[]{"kick","go"},
        sync=new{order=11,helperSlot="var(0)",rootSlot="var(59)",ignoreHitPause=true},
        ignoreHitPause=false,pauseClock=new{pauseMoveTime=-1,superMoveTime=-1},
        condition=E("group","&&",Not(Count(73)),Not(Root()))})!;
    static JsonObject Packet(bool terminalOnBirth=false)=>new(){
        ["schemaVersion"]=2,["fighterId"]="mixed-priority",
        ["definitions"]=new JsonArray(
            Def("first",71,"I",new(){{"var(0)",0}},Write("varadd",0,Cmd(),N(1)),Terminal(terminalOnBirth?N(1):Cmd())),
            Def("second",72,"I",new(){{"var(0)",0},{"var(1)",0},{"var(2)",0},{"var(3)",0}},
                Write("varset",0,N(1),Root()),Write("varset",1,N(1),Count(71)),
                Write("varset",2,N(1),Count(73)),Write("varadd",3,Cmd(),N(1))),
            Def("tail",73,"A",new(){{"var(0)",0}},Write("varset",0,Cmd(),N(-1)),
                Terminal(E("group","&&",E("symbol","ishelper"),Root())))),
        ["spawnRules"]=new JsonArray(Tail(),Global("second",72,4),Global("first",71,2)),
        ["rootVariableSlots"]=new JsonArray("var(59)"),
        ["rootNativeIntegers"]=JsonSerializer.SerializeToNode(new{slots=new[]{59},persistFrom=60}),
        ["globalControllers"]=new JsonArray(),
        ["commandGuards"]=new JsonArray(JsonSerializer.SerializeToNode(new{commandId="go",condition=N(0)})),
        ["commandRoutes"]=new JsonArray()
    };
    static BattleSimulation Sim(JsonObject? left=null,JsonObject? right=null){
        var p=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new{
            format=1,state=210,animation=0,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),controllers=Array.Empty<object>()}),0,10);
        var f=new FighterDefinition("mixed-priority",[new("go",[],InputBits.LightPunch),new("kick",[],InputBits.LightKick)],
            [new("go-move","go",3,2,5),new("kick-move","kick",3,2,5,sourceProgram:p)],useCommandPriority:true);
        var r=new FightRoster(f,f);var plan=SourceObjectPlanLoader.Load(new(f,(left??Packet()).ToJsonString(),"left"),
            new(f,(right??Packet()).ToJsonString(),"right"))!;
        return new(r,sourceObjects:plan.ForRoster(r));
    }
    static BattleState Tick(BattleSimulation sim,BattleState s,InputBits a=0,InputBits b=0)=>sim.Step(s,new(s.Frame,a,b)).State;
    static SourceObjectInstance[] Own(BattleState s,int seat)=>s.SourceObjects!.Instances.Where(h=>h.OwnerSeat==seat).ToArray();
    static SourceObjectInstance Actor(BattleState s,int seat,int id)=>Own(s,seat).Single(h=>h.SourceId==id);
    static int V(BattleState s,int seat,int id,int slot)=>Actor(s,seat,id).Execution.Variables[$"var({slot})"];
    static int Bank(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat]["var(59)"];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void IdleRootSyncPrecedesLateIdleObserversAndTheySeeEarlierRetirement(int seat){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault());
        foreach(int i in new[]{0,1}){
            Assert.Equal(new[]{71,72,73},Own(s,i).Select(h=>h.SourceId));
            Assert.Equal(new[]{"I","I","A"},Own(s,i).Select(h=>h.Execution.MoveType));
            Assert.Equal(0,V(s,i,72,0));Assert.Equal(1,V(s,i,72,1));Assert.Equal(1,V(s,i,72,2));Assert.Equal(0,V(s,i,72,3));
            Assert.All(Own(s,i),h=>Assert.Equal(1,h.StateTicks));
        }
        s=Tick(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        Assert.Equal(-1,Bank(s,seat));Assert.Equal(-1,V(s,seat,72,0));
        Assert.DoesNotContain(Own(s,seat),h=>h.SourceId==71);Assert.Equal(0,V(s,seat,72,1));
        Assert.Equal(1,V(s,seat,72,2));Assert.Equal(1,V(s,seat,72,3));
        Assert.Equal(0,Bank(s,1-seat));Assert.Equal(1,V(s,1-seat,72,1));
        int nextId=s.SourceObjects!.NextInstanceId;
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));var replay=Sim();
        s=Tick(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        restored=Tick(replay,restored,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        Assert.DoesNotContain(Own(s,seat),h=>h.SourceId==73);
        Assert.Equal(0,V(s,seat,72,2));Assert.Equal(1,V(s,seat,72,1)); // accepted -2 rebirth visible before body
        Assert.True(Actor(s,seat,71).InstanceId>=nextId);
        Assert.Equal(0,V(s,seat,71,0));Assert.Equal(1,Actor(s,seat,71).StateTicks); // held pulse is not sampled on birth
        Assert.Equal(1,V(s,seat,72,3)); // no repeated held pulse in the late clock
    }

    [Fact]
    public void AttackingRootRunsBeforeAAndAStillRunsBeforeI(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault());
        s=Tick(sim,s,InputBits.LightKick);
        Assert.Equal("kick-move",s.Fighter(0).MoveId);Assert.Equal("A",s.Fighter(0).SourceAction!.MoveType);
        s=Tick(sim,s,InputBits.LightPunch);
        Assert.Equal(-1,V(s,0,73,0));Assert.Equal(0,Bank(s,0));Assert.Equal(0,V(s,0,72,0));
        s=Tick(sim,s);
        Assert.Equal(-1,Bank(s,0));Assert.DoesNotContain(Own(s,0),h=>h.SourceId==73);
        Assert.Equal(-1,V(s,0,72,0));Assert.Equal(0,V(s,0,72,2)); // A was gone before I's action
        Assert.Equal(1,V(s,0,72,1)); // I1's new reservation, no body yet
        Assert.Equal(0,V(s,1,72,0));Assert.Equal(1,V(s,1,72,2));
    }

    [Fact]
    public void NewbornBodiesKeepAppendOrderAndExcludeEarlierBirthTerminal(){
        var sim=Sim(Packet(terminalOnBirth:true));var s=Tick(sim,BattleState.CreateDefault());
        Assert.Equal(new[]{72,73},Own(s,0).Select(h=>h.SourceId));
        Assert.Equal(0,V(s,0,72,1));Assert.Equal(1,V(s,0,72,2));
        Assert.Equal(0,V(s,0,72,3));Assert.Equal(1,V(s,1,72,1));
        // Same tick accepted rebirth is visible to an already-existing I, then destroyed
        // in its own appended body. No survivor or sampled command clock is invented.
        int next=s.SourceObjects!.NextInstanceId;s=Tick(sim,s);
        Assert.Equal(1,V(s,0,72,1));Assert.DoesNotContain(Own(s,0),h=>h.SourceId==71);
        Assert.True(s.SourceObjects!.NextInstanceId>next);
    }

    [Fact]
    public void ScriptedPauseKeepsBothIndependentClocksButDoesNotPrematurelySyncRoot(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault());
        var paused=new BattleState(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
        s=Tick(sim,paused,InputBits.LightPunch);
        Assert.Equal(0,Bank(s,0));Assert.Equal(-1,V(s,0,73,0));
        Assert.Equal(0,V(s,0,72,0));Assert.Equal(1,V(s,0,72,3));
        Assert.Equal(0,V(s,0,72,1));Assert.DoesNotContain(Own(s,0),h=>h.SourceId==71);
        Assert.Equal(0,V(s,1,72,3));
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));var replay=Sim();
        s=Tick(sim,s);restored=Tick(replay,restored);
        Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        Assert.Equal(-1,Bank(s,0));Assert.Equal(-1,V(s,0,72,0));
        Assert.Equal(1,V(s,0,72,1));Assert.Equal(0,V(s,0,71,0));
    }

    [Theory]
    [InlineData("untyped")]
    [InlineData("idle-tail")]
    [InlineData("parent-write")]
    [InlineData("unknown-count")]
    [InlineData("random")]
    [InlineData("facing")]
    [InlineData("persistent")]
    [InlineData("idle-roundstart")]
    public void UnprovedIdleDomainsRemainRejected(string mutation){
        var p=Packet();var first=p["definitions"]![0]!.AsObject();var second=p["definitions"]![1]!["program"]!.AsObject();
        switch(mutation){
            case "untyped":p.Remove("rootNativeIntegers");break;
            case "idle-tail":p["definitions"]![2]!["program"]!["initialMoveType"]="I";break;
            case "parent-write":first["program"]!["controllers"]![0]=JsonSerializer.SerializeToNode(Write("parentvarset",59,N(1),N(1)));break;
            case "unknown-count":second["controllers"]![1]=JsonSerializer.SerializeToNode(Write("varset",1,N(1),Count(999)));break;
            case "random":second["controllers"]![1]=JsonSerializer.SerializeToNode(Write("varset",1,N(1),E("symbol","random")));break;
            case "facing":first["input"]!["faceOpponent"]=true;break;
            case "persistent":first["persistentLifetime"]=true;break;
            case "idle-roundstart":p["spawnRules"]![2]!["phase"]="RoundStart";p["spawnRules"]![2]!.AsObject().Remove("condition");p["spawnRules"]![2]!.AsObject().Remove("order");break;
        }
        Assert.Throws<ArgumentException>(()=>Sim(p));
    }
}
