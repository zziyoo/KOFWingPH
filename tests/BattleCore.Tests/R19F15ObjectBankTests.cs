using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F12ObjectSpaceTests;

namespace NewKOF.BattleCore.Tests;
public sealed class R19F15ObjectBankTests
{
    static object Bank(string kind,int slot,int lo=0,int hi=30)=>new {kind,value="var",args=new[]{N(slot),N(lo),N(hi)}};
    static object C(string kind,string slot,object val)=>new {kind,condition=N(1),ignoreHitPause=false,persistent=1,values=new Dictionary<string,object>{{slot,val}}};
    static object Init(string owner,int id,int n)=>Def(owner,id,[C("varset","var(0)",N(n))]);
    static string Wire(bool twinRoot,bool declareRoot=true,int limit=30){
        var anchor=Def("a",2,[C("parentvarset","var(2)",N(17)),C("varset","var(0)",Bank("rootvar",2)),
            C("parentvaradd","var(2)",N(2)),C("varset","var(0)",Bank("parentvar",2))]);
        var sibling=Init("other",2,8);
        var child=Def("child",1,[C("parentvaradd","var(0)",N(1)),C("varset","var(0)",Bank("parentvar",0,0,limit))]);
        object Start(string id)=>new {phase="RoundStart",targetDefinitionId=id,pauseClock=new{pauseMoveTime=1,superMoveTime=0}};
        object Spawn(string parent)=>new {phase="ParentTick",parentDefinitionId=parent,targetDefinitionId="child",completedParentTicks=1,pauseClock=new{pauseMoveTime=1,superMoveTime=0}};
        var p=JsonNode.Parse(Plan([anchor,sibling,child],Start("a"),Start("other"),Spawn("a"),Spawn("other")))!;
        p["rootVariableSlots"]=new JsonArray(declareRoot?"var(2)":"var(3)");
        if(twinRoot)p["spawnRules"]![0]!["space"]=new JsonObject{{"basis","Parent"},{"x",3},{"y",10}};
        return p.ToJsonString();
    }
    [Fact] public void SameFrameParentWritesAndReadsUseExactRootOrParentInstanceNeverSharedSourceId(){
        var sim=Sim(Wire(true),true);var s=Step(sim,BattleState.CreateDefault());
        foreach(int seat in new[]{0,1}){
            var own=s.SourceObjects!.Instances.Where(o=>o.OwnerSeat==seat).ToArray();
            var objects=own.ToDictionary(o=>o.InstanceId);var children=own.Where(o=>o.SourceId==1).ToArray();
            Assert.Equal(2,children.Length);Assert.All(children,c=>Assert.Equal(objects[c.ParentInstanceId!.Value].Execution.Variables["var(0)"],c.Execution.Variables["var(0)"]));
            Assert.Equal(new[]{9,20},children.Select(c=>c.Execution.Variables["var(0)"]).Order().ToArray());
            Assert.Equal(19,s.SourceObjects.RootVariables![seat]["var(2)"]);Assert.Equal(SourceObjectReadKind.Ambiguous,s.SourceObjects.ReadUnique(seat,2,"var(0)").Kind);
        }
        var r=BattleCheckpoint.Read(BattleCheckpoint.Write(s));for(int i=0;i<6;i++){
            s=Step(sim,s);r=Step(sim,r);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(r));}
    }
    [Fact] public void DeclaredBoundsAndParentDomainsAreEnforced(){
        Assert.Throws<ArgumentException>(()=>Sim(Wire(false,false)));
        var sim=Sim(Wire(false,limit:8));Assert.Throws<SourceObjectReadException>(()=>Step(sim,BattleState.CreateDefault()));
    }
}
