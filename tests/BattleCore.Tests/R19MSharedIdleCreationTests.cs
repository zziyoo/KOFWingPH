using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MSharedIdleCreationTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object N(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Eq(object a,object b)=>E("binary","=",a,b);
    static object And(object a,object b)=>E("group","&&",a,b);
    static object Root()=>E("rootvar","var",N(59),N(-1),N(1));
    static object Count(int id)=>E("numhelper","",N(id));
    static object Not(object a)=>E("unary","!",a);
    static object Cmd()=>E("helpercommand","pulse");
    static object Local(int id)=>E("symbol",$"var({id})");
    static object Time()=>E("symbol","time");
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
        sharedIdleCreators=new[]{"first","second"},
        ignoreHitPause=false,pauseClock=new{pauseMoveTime=-1,superMoveTime=-1},
        condition=And(Not(Count(73)),Not(Root()))})!;

    static JsonObject Packet(bool dies=false,bool firstNonzero=false,bool secondNonzero=false,bool birthFault=false,bool birthInputFault=false,bool tailRetiresEarly=false)
    {
        var first=new List<object>{Write("varset",1,N(1),Count(73))};
        var second=new List<object>{Write("varset",1,N(1),Count(73)),Write("varset",2,N(1),Count(71))};
        if(firstNonzero)first.Add(Write("varset",59,Root(),N(9)));
        if(secondNonzero)second.Add(Write("varset",59,Root(),N(9)));
        if(dies)first.Add(Terminal(And(Root(),Eq(Time(),N(2)))));
        var tail=new List<object>{Write("varset",0,Cmd(),N(-1))};
        if(birthFault)tail.Add(Write("varadd",7,And(Root(),Eq(Time(),N(0))),N(1)));
        if(birthInputFault)tail.Add(Write("varadd",7,And(And(Root(),Eq(Time(),N(0))),Cmd()),N(1)));
        if(tailRetiresEarly)tail.Add(Terminal(Eq(Time(),N(1))));
        tail.Add(Terminal(And(E("symbol","ishelper"),Root())));
        return new(){
            ["schemaVersion"]=2,["fighterId"]="shared-creation",
            ["definitions"]=new JsonArray(
                Def("first",71,"I",new(){{"var(59)",0},{"var(1)",0}},first.ToArray()),
                Def("second",72,"I",new(){{"var(59)",0},{"var(1)",0},{"var(2)",0}},second.ToArray()),
                Def("tail",73,"A",new(){{"var(0)",0},{"var(7)",int.MaxValue}},tail.ToArray())),
            ["spawnRules"]=new JsonArray(Tail(),Global("second",72,4),Global("first",71,2)),
            ["rootVariableSlots"]=new JsonArray("var(59)"),
            ["rootNativeIntegers"]=JsonSerializer.SerializeToNode(new{slots=new[]{59},persistFrom=60}),
            ["globalControllers"]=new JsonArray(),
            ["commandGuards"]=new JsonArray(JsonSerializer.SerializeToNode(new{commandId="go",condition=N(0)})),
            ["commandRoutes"]=new JsonArray()
        };
    }
    static BattleSimulation Sim(JsonObject? left=null,JsonObject? right=null){
        var p=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new{
            format=1,state=210,animation=0,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),controllers=Array.Empty<object>()}),0,10);
        var f=new FighterDefinition("shared-creation",[new("go",[],InputBits.LightPunch),new("kick",[],InputBits.LightKick)],
            [new("go-move","go",3,2,5),new("kick-move","kick",3,2,5,sourceProgram:p)],useCommandPriority:true);
        var r=new FightRoster(f,f);
        var plan=SourceObjectPlanLoader.Load(new(f,(left??Packet()).ToJsonString(),"left"),
            new(f,(right??Packet()).ToJsonString(),"right"))!;
        return new(r,sourceObjects:plan.ForRoster(r));
    }
    static BattleState Tick(BattleSimulation sim,BattleState s,InputBits a=0,InputBits b=0)=>sim.Step(s,new(s.Frame,a,b)).State;
    static SourceObjectInstance[] Own(BattleState s,int seat)=>s.SourceObjects!.Instances.Where(h=>h.OwnerSeat==seat).ToArray();
    static SourceObjectInstance Actor(BattleState s,int seat,int id)=>Own(s,seat).Single(h=>h.SourceId==id);
    static int V(BattleState s,int seat,int id,int slot)=>Actor(s,seat,id).Execution.Variables[$"var({slot})"];
    static int Bank(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat]["var(59)"];
    static BattleState Primed(BattleSimulation sim,int seat){
        var s=Tick(sim,BattleState.CreateDefault());
        Assert.Equal(3,Own(s,seat).Length);Assert.Equal(0,Bank(s,seat));
        s=Tick(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        Assert.Equal(-1,Bank(s,seat));Assert.Equal(0,Bank(s,1-seat));
        Assert.Contains(Own(s,seat),h=>h.SourceId==73);
        return s;
    }

    [Theory]
    [InlineData(0,false)]
    [InlineData(1,false)]
    [InlineData(0,true)]
    [InlineData(1,true)]
    public void SharedCreatorReservesBeforeOwnBodyAndActualChildDiesEvenWithCreator(int seat,bool dies){
        var sim=Sim(seat==0?Packet(dies):null,seat==1?Packet(dies):null);
        var s=Primed(sim,seat);int next=s.SourceObjects!.NextInstanceId;
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));var replay=Sim(seat==0?Packet(dies):null,seat==1?Packet(dies):null);
        s=Tick(sim,s);restored=Tick(replay,restored);
        Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        Assert.Equal(next+1,s.SourceObjects!.NextInstanceId); // two potential creators, exactly one actual birth
        Assert.Equal(-1,Bank(s,seat));Assert.DoesNotContain(Own(s,seat),h=>h.SourceId==73);
        Assert.Equal(1,V(s,seat,72,1)); // sees earlier shared reservation before appended body
        Assert.Equal(dies?0:1,V(s,seat,72,2)); // earlier parent terminal already excluded
        Assert.Equal(dies,!Own(s,seat).Any(h=>h.SourceId==71));
        if(!dies)Assert.Equal(1,V(s,seat,71,1)); // creator's own body sees its own reservation
        Assert.Equal(0,Bank(s,1-seat));Assert.Equal(3,Own(s,1-seat).Length);
        Assert.All(s.SourceObjects.Instances,h=>Assert.Null(h.ParentInstanceId)); // no committed orphan
        next=s.SourceObjects.NextInstanceId;s=Tick(sim,s);
        Assert.Equal(next+(dies?2:1),s.SourceObjects!.NextInstanceId); // accepted root rebirth first, then shared child
        Assert.Equal(1,V(s,seat,72,1));
        Assert.Equal(1,V(s,seat,72,2));
        Assert.DoesNotContain(Own(s,seat),h=>h.SourceId==73);
        if(dies)Assert.Equal(next,Actor(s,seat,71).InstanceId);
    }

    [Fact]
    public void SimultaneousSeatsKeepTheirOwnOneChildAndAllRootBirthsPrecedeSharedChildren(){
        var sim=Sim(Packet(dies:true),Packet(dies:true));var s=Tick(sim,BattleState.CreateDefault());
        s=Tick(sim,s,InputBits.LightPunch,InputBits.LightPunch);
        Assert.Equal(-1,Bank(s,0));Assert.Equal(-1,Bank(s,1));
        int next=s.SourceObjects!.NextInstanceId;s=Tick(sim,s);
        Assert.Equal(next+2,s.SourceObjects!.NextInstanceId);
        foreach(int seat in new[]{0,1}){
            Assert.Equal(1,V(s,seat,72,1));Assert.Equal(0,V(s,seat,72,2));
            Assert.DoesNotContain(Own(s,seat),h=>h.SourceId is 71 or 73);
        }
        next=s.SourceObjects.NextInstanceId;s=Tick(sim,s);
        Assert.Equal(next+4,s.SourceObjects!.NextInstanceId);
        Assert.Equal(next,Actor(s,0,71).InstanceId);
        Assert.Equal(next+1,Actor(s,1,71).InstanceId);
        Assert.Equal(1,V(s,0,72,1));Assert.Equal(1,V(s,1,72,1));
        Assert.All(s.SourceObjects.Instances,h=>Assert.Null(h.ParentInstanceId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OwnLocalCellRatherThanRootCellDeterminesWhichCreatorCanReserve(bool secondNonzero){
        var sim=Sim(Packet(firstNonzero:true,secondNonzero:secondNonzero));
        var s=Primed(sim,0);int next=s.SourceObjects!.NextInstanceId;
        s=Tick(sim,s);
        Assert.Equal(9,V(s,0,71,59));Assert.Equal(0,V(s,0,71,1));
        Assert.Equal(secondNonzero?0:1,V(s,0,72,1));
        Assert.Equal(next+(secondNonzero?0:1),s.SourceObjects!.NextInstanceId);
        Assert.Equal(-1,Bank(s,0));Assert.DoesNotContain(Own(s,0),h=>h.SourceId==73);
    }

    [Fact]
    public void AChildExecutesItsOwnBirthBodyInsteadOfBeingSilentlyDroppedEvenIfParentDies(){
        var sim=Sim(Packet(dies:true,birthFault:true));
        var s=Primed(sim,0);
        // This deliberate local overflow is reachable ONLY at time zero of a
        // new A with a nonzero root bank. The already-existing primary does
        // not have time zero. Failure proves the actual child body ran.
        Assert.Throws<OverflowException>(()=>Tick(sim,s));
    }

    [Fact]
    public void SharedGhostStillExecutesUnderIndependentPauseAndCannotSampleHeldPulse(){
        var sim=Sim(Packet(dies:true,birthInputFault:true));
        var s=Primed(sim,0);int next=s.SourceObjects!.NextInstanceId;
        var paused=new BattleState(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(paused));var replay=Sim(Packet(dies:true,birthInputFault:true));
        s=Tick(sim,paused,InputBits.LightPunch);restored=Tick(replay,restored,InputBits.LightPunch);
        Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        Assert.Equal(-1,Bank(s,0));
        Assert.Equal(next+1,s.SourceObjects!.NextInstanceId);
        Assert.Equal(1,V(s,0,72,1));Assert.Equal(0,V(s,0,72,2));
        Assert.DoesNotContain(Own(s,0),h=>h.SourceId is 71 or 73);
        // The actual child ran its terminal body (it allocated a real ID),
        // but a held physical pulse cannot activate its time-zero fault.
        Assert.All(s.SourceObjects.Instances,h=>Assert.Null(h.ParentInstanceId));
    }

    [Fact]
    public void UnprovedNewbornIdleSharedCreationCannotBeSilentlySkipped(){
        var sim=Sim();
        Assert.Throws<NotSupportedException>(()=>Tick(sim,BattleState.CreateDefault(),InputBits.LightKick));
    }

    [Fact]
    public void AnAcceptedDirectRootBirthSuppressesSharedReservation(){
        // Primary retires at time one without setting the mode. The
        // direct root reserves replacement A before the existing I pass.
        var sim=Sim(Packet(tailRetiresEarly:true));
        var s=Tick(sim,BattleState.CreateDefault());
        Assert.Contains(Own(s,0),h=>h.SourceId==73);Assert.Equal(0,Bank(s,0));
        int next=s.SourceObjects!.NextInstanceId;
        s=Tick(sim,s);
        Assert.Equal(next+1,s.SourceObjects!.NextInstanceId);
        Assert.Equal(next,Actor(s,0,73).InstanceId);
        Assert.Null(Actor(s,0,73).ParentInstanceId);
        Assert.Equal(1,V(s,0,71,1));Assert.Equal(1,V(s,0,72,1));
        Assert.Equal(0,Bank(s,0));
    }

    [Fact]
    public void UnprovedRootZeroChildSurvivalFailsClosed(){
        var sim=Sim(Packet(tailRetiresEarly:true));var s=Tick(sim,BattleState.CreateDefault());
        Assert.Contains(Own(s,0),h=>h.SourceId==73);Assert.Equal(0,Bank(s,0));
        var paused=new BattleState(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
        Assert.Throws<NotSupportedException>(()=>Tick(sim,paused));
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("wrong-parent")]
    [InlineData("missing-local-cell")]
    [InlineData("nonzero-local-entry")]
    [InlineData("nonterminal-child")]
    [InlineData("extra-root-guard")]
    public void UnprovedSharedCreatorDomainIsRejected(string mutation){
        var p=Packet();var first=p["definitions"]![0]!["program"]!.AsObject();
        var tail=p["spawnRules"]![0]!.AsObject();
        switch(mutation){
            case "duplicate":tail["sharedIdleCreators"]=new JsonArray("first","first");break;
            case "wrong-parent":tail["sharedIdleCreators"]=new JsonArray("tail");break;
            case "missing-local-cell":first["initialVariables"]!.AsObject().Remove("var(59)");break;
            case "nonzero-local-entry":first["initialVariables"]!["var(59)"]=1;break;
            case "nonterminal-child":p["definitions"]![2]!["program"]!["controllers"]!.AsArray().RemoveAt(1);break;
            case "extra-root-guard":tail["condition"]=JsonSerializer.SerializeToNode(And(And(Not(Count(73)),Not(Root())),N(1)));break;
        }
        Assert.Throws<ArgumentException>(()=>Sim(p));
    }
}
