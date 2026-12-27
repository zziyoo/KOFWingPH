using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeOrderedRootBirthTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object N(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Count(int id)=>E("numhelper","",N(id));
    static object Absent(int id)=>E("unary","!",Count(id));
    static JsonNode Definition(string id,int sourceId,int lifetime=120)=>JsonSerializer.SerializeToNode(new{
        id,sourceId,totalFrames=lifetime,input=new{
            nativeCommands=new[]{new{id="pulse",press=1,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true}},
            allowSameNameVariants=false,faceOpponent=false},
        program=new{format=1,state=sourceId,animation=0,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=new Dictionary<string,int>{{"var(0)",0}},attackOwners=Array.Empty<int>(),
            controllers=new[]{new{kind="varadd",persistent=1,ignoreHitPause=false,condition=E("helpercommand","pulse"),
                values=new Dictionary<string,object>{{"var(0)",N(1)}}}}}})!;
    static JsonNode Global(string def,int id,int order)=>JsonSerializer.SerializeToNode(new{
        phase="GlobalTick",targetDefinitionId=def,order,ignoreHitPause=false,
        pauseClock=new{pauseMoveTime=-1,superMoveTime=-1},condition=Absent(id)})!;
    static JsonNode Tail(string def,int id)=>JsonSerializer.SerializeToNode(new{
        phase="RootMinusOneTail",targetDefinitionId=def,order=10,earlierCommandIds=new[]{"go","kick"},
        ignoreHitPause=false,pauseClock=new{pauseMoveTime=-1,superMoveTime=-1},condition=Absent(id)})!;
    static JsonObject Packet(bool same=false,bool guard=false,int lifetime=120)=>new(){
        ["schemaVersion"]=2,["fighterId"]="ordered-birth",
        ["definitions"]=same?new JsonArray(Definition("first",71,lifetime)):new JsonArray(Definition("first",71,lifetime),Definition("second",72),Definition("tail",73)),
        // Deliberately reverse the declared global site list. Source order is authoritative.
        ["spawnRules"]=same?new JsonArray(Tail("first",71),Global("first",71,2)):
            new JsonArray(Tail("tail",73),Global("second",72,4),Global("first",71,2)),
        ["rootVariableSlots"]=new JsonArray(),
        ["globalControllers"]=new JsonArray(),
        ["commandGuards"]=guard?new JsonArray(JsonSerializer.SerializeToNode(new{commandId="go",condition=Count(71)})):new JsonArray(JsonSerializer.SerializeToNode(new{commandId="go",condition=N(0)})),
        ["commandRoutes"]=new JsonArray()
    };
    static BattleSimulation Sim(JsonObject? packet=null){
        var f=new FighterDefinition("ordered-birth",[new("go",[],InputBits.LightPunch),new("kick",[],InputBits.LightKick)],
            [new("go-move","go",3,2,5),new("kick-move","kick",3,2,5)],useCommandPriority:true);
        var roster=new FightRoster(f,f);
        var plan=SourceObjectPlanLoader.Load(new(f,(packet??Packet()).ToJsonString(),"left"),new(f,Packet().ToJsonString(),"right"))!;
        return new(roster,sourceObjects:plan.ForRoster(roster));
    }
    static BattleState Tick(BattleSimulation sim,BattleState state,InputBits a=0,InputBits b=0)=>sim.Step(state,new(state.Frame,a,b)).State;
    static SourceObjectInstance[] Own(BattleState s,int seat)=>s.SourceObjects!.Instances.Where(i=>i.OwnerSeat==seat).OrderBy(i=>i.InstanceId).ToArray();

    [Fact]
    public void OwnTailSeesEarlierReservationAndNeverCreatesDuplicate(){
        var sim=Sim(Packet(same:true,lifetime:3));var s=Tick(sim,BattleState.CreateDefault(),InputBits.LightPunch,0);
        var h=Assert.Single(Own(s,0));Assert.Equal(71,h.SourceId);Assert.Equal(1,h.StateTicks);
        Assert.Equal(0,h.Execution.Variables["var(0)"]);
        s=Tick(sim,s,InputBits.LightPunch,0);Assert.Equal(1,Assert.Single(Own(s,0)).Execution.Variables["var(0)"]);
        s=Tick(sim,s,InputBits.LightPunch,0);var next=Assert.Single(Own(s,0));
        Assert.True(next.InstanceId>h.InstanceId);Assert.Equal(1,next.StateTicks);Assert.Equal(0,next.Execution.Variables["var(0)"]);
        Assert.Equal(new[]{71,72,73},Own(s,1).Select(x=>x.SourceId));
    }

    [Fact]
    public void OrderedGlobalsSurviveEarlierRootTransitionThatPreemptsTail(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault(),InputBits.LightKick,0);
        Assert.Equal("kick-move",s.Fighter(0).MoveId);
        Assert.Equal(new[]{71,72},Own(s,0).Select(x=>x.SourceId));
        Assert.Equal(new[]{71,72,73},Own(s,1).Select(x=>x.SourceId));
        Assert.All(s.SourceObjects!.Instances,h=>{Assert.Equal(1,h.StateTicks);Assert.Equal(0,h.Execution.Variables["var(0)"]);});
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));var replay=Sim();
        for(int i=0;i<5;i++){s=Tick(sim,s);restored=Tick(replay,restored);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));}
        Assert.Equal(new[]{71,72,73},Own(s,0).Select(x=>x.SourceId));
    }

    [Fact]
    public void EarlierCommandCanObserveOwnGlobalReservationButNotForeignSeat(){
        var sim=Sim(Packet(guard:true));var s=Tick(sim,BattleState.CreateDefault(),InputBits.LightPunch,InputBits.LightPunch);
        Assert.Equal("go-move",s.Fighter(0).MoveId);Assert.Null(s.Fighter(1).MoveId);
        Assert.Equal(new[]{71,72},Own(s,0).Select(x=>x.SourceId));
        Assert.Equal(new[]{71,72,73},Own(s,1).Select(x=>x.SourceId));
    }

    [Fact]
    public void TailIsNotVisibleToEarlierCommandsAndHitstopDoesNotLeakForeignBirths(){
        var packet=Packet();
        packet["commandGuards"]![0]!["condition"]=JsonSerializer.SerializeToNode(Count(73));
        var sim=Sim(packet);var initial=BattleState.CreateDefault();
        var frozen=new BattleState(0,[initial.Fighter(0) with{HitstopRemainingFrames=2},initial.Fighter(1)],initial.StateVersion);
        var s=Tick(sim,frozen,InputBits.LightPunch,0);
        Assert.Empty(Own(s,0));Assert.Equal(new[]{71,72,73},Own(s,1).Select(x=>x.SourceId));
        s=Tick(sim,s);Assert.Empty(Own(s,0));
        s=Tick(sim,s,InputBits.LightPunch,0);
        // No -1 body existed when the earlier command was evaluated, even
        // though the other seat had a tail actor and this seat reserved -2 births.
        Assert.Null(s.Fighter(0).MoveId);
        Assert.Equal(new[]{71,72,73},Own(s,0).Select(x=>x.SourceId));
        Assert.All(Own(s,0),h=>Assert.Equal(0,h.Execution.Variables["var(0)"]));
    }

    [Fact]
    public void NativeSyncCellRemainsDistinctFromGlobalsAndUsesOnlyTailActor(){
        var packet=Packet();
        packet["rootVariableSlots"]=new JsonArray("var(59)");
        packet["rootNativeIntegers"]=JsonSerializer.SerializeToNode(new{slots=new[]{59},persistFrom=60});
        var tail=packet["spawnRules"]![0]!.AsObject();
        tail["sync"]=JsonSerializer.SerializeToNode(new{order=11,helperSlot="var(0)",rootSlot="var(59)",ignoreHitPause=true});
        tail["condition"]=JsonSerializer.SerializeToNode(E("group","&&",Absent(73),E("unary","!",E("rootvar","var",N(59),N(-1),N(1)))));
        var sim=Sim(packet);
        var s=Tick(sim,BattleState.CreateDefault(),InputBits.LightKick,0);
        Assert.Equal(0,s.SourceObjects!.RootVariables![0]["var(59)"]);
        Assert.Equal(new[]{71,72},Own(s,0).Select(x=>x.SourceId));
        // While tail is absent, actual earlier helpers may latch input; none is the sync source.
        s=Tick(sim,s,InputBits.LightPunch,0);
        Assert.Equal(0,s.SourceObjects!.RootVariables![0]["var(59)"]);
        var t=Own(s,0).Single(h=>h.SourceId==73);
        Assert.Equal(0,t.Execution.Variables["var(0)"]);
        Assert.All(Own(s,0).Where(h=>h.SourceId!=73),h=>Assert.Equal(1,h.Execution.Variables["var(0)"]));
        for(int i=0;i<11;i++)s=Tick(sim,s);
        s=Tick(sim,s,InputBits.LightPunch,0);
        Assert.Equal(1,s.SourceObjects!.RootVariables![0]["var(59)"]);
    }

    [Theory]
    [InlineData("unordered")]
    [InlineData("unconditional")]
    [InlineData("foreign-id")]
    [InlineData("hitpause")]
    [InlineData("roundstart")]
    [InlineData("duplicate-source-id")]
    [InlineData("duplicate-order")]
    [InlineData("unbound-count")]
    [InlineData("sync-overlap")]
    public void UnprovedMixedDomainsRemainRejected(string mutation){
        var packet=Packet();var site=packet["spawnRules"]![1]!.AsObject();
        switch(mutation){
            case "unordered":site.Remove("order");break;
            case "unconditional":site["condition"]=JsonSerializer.SerializeToNode(N(1));break;
            case "foreign-id":site["condition"]=JsonSerializer.SerializeToNode(Absent(71));break;
            case "hitpause":site["ignoreHitPause"]=true;break;
            case "roundstart":site["phase"]="RoundStart";site.Remove("order");site.Remove("condition");break;
            case "duplicate-source-id":packet["definitions"]![1]!["sourceId"]=71;break;
            case "duplicate-order":site["order"]=2;break;
            case "unbound-count":packet["commandGuards"]![0]!["condition"]=JsonSerializer.SerializeToNode(Count(999));break;
            case "sync-overlap":
                packet=Packet(same:true);
                packet["rootVariableSlots"]=new JsonArray("var(59)");
                packet["rootNativeIntegers"]=JsonSerializer.SerializeToNode(new{slots=new[]{59},persistFrom=60});
                packet["spawnRules"]![0]!["sync"]=JsonSerializer.SerializeToNode(new{order=11,helperSlot="var(0)",rootSlot="var(59)",ignoreHitPause=true});
                packet["spawnRules"]![0]!["condition"]=JsonSerializer.SerializeToNode(E("group","&&",Absent(71),E("unary","!",E("rootvar","var",N(59),N(-1),N(1)))));
                break;
        }
        Assert.Throws<ArgumentException>(()=>Sim(packet));
    }
}
