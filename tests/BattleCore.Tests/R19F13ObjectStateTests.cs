using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public sealed class R19F13ObjectStateTests
{
    static object E(string kind,string value,params object[] args)=>new {kind,value,args};
    static object N(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object V(string s)=>E("symbol",s);
    static object Eq(object a,object b)=>E("binary","=",a,b);
    static object C(string kind,string? name,object value,object? cond=null,int persistent=1)=>new {
        kind,persistent,ignoreHitPause=false,condition=cond??N(1),
        values=name==null?new Dictionary<string,object>():new Dictionary<string,object>{{name,value}}};
    static object P(int state,string type,params object[] controls)=>new {format=1,state,animation=3,frameStarts=new[]{0},initialMoveType="I",initialStateType=type,
        initialVariables=new Dictionary<string,int>{{"var(2)",0}},attackOwners=Array.Empty<int>(),controllers=controls};
    static object H(string? type)=>new {type,moveType=(string?)null,physics=(string?)null};
    static string Plan(string transfer="selfstate",int target=0){
        var e=P(67,"C", C("varadd","var(2)",N(2),persistent:0),
            C(transfer,"target",N(target),Eq(V("time"),N(1))),C("varadd","var(2)",N(20)));
        var zero=P(0,"S",C("varadd","var(2)",N(5),Eq(V("statetype"),E("string","C")),0),
            C("changestate","target",N(41),Eq(V("time"),N(1))));
        var last=P(41,"S",C("varadd","var(2)",N(7),Eq(V("statetype"),E("string","S")),0));
        return JsonSerializer.Serialize(new {schemaVersion=2,fighterId="owner",definitions=new[]{new{id="logic",sourceId=39,lifetime="Persistent",
            headerAxes=H("C"),totalFrames=1,program=e,states=new[]{new{totalFrames=1,program=zero,headerAxes=H("U")},new{totalFrames=1,program=last,headerAxes=H(null)}}}},
            spawnRules=new object[]{new {phase="RoundStart",targetDefinitionId="logic",pauseClock=new{pauseMoveTime=1,superMoveTime=0}},
                new {phase="GlobalTick",targetDefinitionId="logic",condition=N(0),ignoreHitPause=false}},commandRoutes=Array.Empty<object>()});
    }
    static BattleSimulation Sim(string json,bool dual=false) {
        var f=new FighterDefinition("owner",[],[]);var r=new FightRoster(f,f);
        var plan=new SourceObjectPlanDocument(f,json,"original-state-test");
        return new(r,sourceObjects:SourceObjectPlanLoader.Load(plan,dual?plan:null)!.ForRoster(r));
    }
    static BattleState Step(BattleSimulation sim,BattleState state)=>sim.Step(state,new(state.Frame,0,0)).State;
    static BattleState Pause(BattleState s)=>new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
    static SourceObjectInstance Instance(BattleState s,int seat=0)=>Assert.Single(s.SourceObjects!.Instances,i=>i.OwnerSeat==seat);
    [Theory][InlineData("selfstate")][InlineData("changestate")]
    public void LiteralTransitionsUseActualStateZeroAndEnterSameTickWithoutReexecutingOldList(string op){
        var sim=Sim(Plan(op),true);var s=Step(sim,BattleState.CreateDefault());
        Assert.Equal(22,Instance(s).Execution.Variables["var(2)"]);
        s=Step(sim,Pause(s));var i=Instance(s);
        Assert.Equal(0,i.StateNumber);Assert.Equal("C",i.Execution.StateType);Assert.Equal(1,i.StateTicks);
        Assert.Equal(27,i.Execution.Variables["var(2)"]);Assert.Equal(37,s.StateVersion);
        Assert.Equal(27,Instance(s,1).Execution.Variables["var(2)"]);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));var sim2=Sim(Plan(op),true);
        for(int n=0;n<18;n++){
            if(n==0){s=Pause(s);restored=Pause(restored);}
            s=Step(sim,s);restored=Step(sim2,restored);
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
            if(n==0)Assert.Equal(0,Instance(s).StateNumber);
        }
        Assert.Equal(41,Instance(s).StateNumber);Assert.Equal("S",Instance(s).Execution.StateType);
        Assert.Equal(34,Instance(s).Execution.Variables["var(2)"]);Assert.Equal(i.InstanceId,Instance(s).InstanceId);
    }
    [Fact] public void RejectsUnlinkedLiteralDynamicOrRedirectedTransitionsAndUnprovedHeader(){
        Assert.Contains("target",Assert.Throws<ArgumentException>(()=>Sim(Plan(target:983))).Message);
        var j=JsonNode.Parse(Plan())!;var values=j["definitions"]![0]!["program"]!["controllers"]![1]!["values"]!;
        values["target"]=JsonSerializer.SerializeToNode(V("var(2)"));Assert.Throws<ArgumentException>(()=>Sim(j.ToJsonString()));
        values["target"]=JsonSerializer.SerializeToNode(N(0));values["readplayerid"]=JsonSerializer.SerializeToNode(N(1));
        Assert.Throws<ArgumentException>(()=>Sim(j.ToJsonString()));
        var h=JsonNode.Parse(Plan())!;h["definitions"]![0]!["states"]![0]!["headerAxes"]!["type"]="unknown";Assert.Throws<ArgumentException>(()=>Sim(h.ToJsonString()));
    }
    [Fact] public void SameTickCycleFailsBudgetWithoutPublishingPartialBattleState(){
        var j=JsonNode.Parse(Plan())!;var ctl=j["definitions"]![0]!["program"]!["controllers"]![1]!;
        ctl["condition"]=JsonSerializer.SerializeToNode(N(1));ctl["values"]!["target"]=JsonSerializer.SerializeToNode(N(67));
        j["definitions"]![0]!["states"]=new JsonArray();
        var sim=Sim(j.ToJsonString());var prior=BattleState.CreateDefault();
        Assert.Contains("budget",Assert.Throws<InvalidOperationException>(()=>Step(sim,prior)).Message);
        Assert.Null(prior.SourceObjects);
    }
    [Fact] public void CheckpointRejectsBorrowedScopeAndImpossibleInheritedPosture(){
        var sim=Sim(Plan());var s=Step(sim,Step(sim,BattleState.CreateDefault()));
        var wire=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        var o=wire["SourceObjects"]!["Instances"]![0]!;
        o["Flow"]!["StateOwnerSeat"]=1;
        Assert.ThrowsAny<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(wire.ToJsonString())));
        o["Flow"]!["StateOwnerSeat"]=0;o["Execution"]!["StateType"]="S";
        var forged=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(wire.ToJsonString()));
        Assert.Throws<ArgumentException>(()=>Step(sim,forged));
    }
    [Fact] public void ExplicitInheritOnInitialEntryUsesClearedHelperTypeNotRootType(){
        var j=JsonNode.Parse(Plan())!;var row=j["definitions"]![0]!;
        row["headerAxes"]!["type"]="U";row["program"]!["initialStateType"]="S";
        var sim=Sim(j.ToJsonString());
        var s=Step(sim,BattleState.CreateDefault());Assert.Equal("S",Instance(s).Execution.StateType);
        s=Step(sim,s);Assert.Equal("S",Instance(s).Execution.StateType);
        Assert.Equal(22,Instance(s).Execution.Variables["var(2)"]);
    }
}
