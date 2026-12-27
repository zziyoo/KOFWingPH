using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F12ObjectSpaceTests;

namespace NewKOF.BattleCore.Tests;
public sealed class R19F14ObjectControlTests {
    static object Sym(string name)=>new {kind="symbol",value=name,args=Array.Empty<object>()};
    static object CopyRoot()=>new {kind="rootpos",value="x",args=Array.Empty<object>()};
    static object C(string kind,object[] args,object? condition=null,bool ignore=false){
        var values=new Dictionary<string,object>();
        for(int i=0;i<args.Length;i+=2)values[(string)args[i]]=args[i+1];
        return new {kind,condition=condition??N(1),ignoreHitPause=ignore,persistent=1,values};}
    static object Site(int x=0)=>new {phase="RoundStart",targetDefinitionId="a",space=new {basis="Parent",x,y=0},
        pauseClock=new {pauseMoveTime=0,superMoveTime=0}};
    [Fact] public void PositionOrderUsesOwnPoseAndFacing_SeatedMirror_NoReplayOnThaw(){
        var p=Plan([Def("a",48,[
            C("posset",["x",CopyRoot(),"y",N(9)],ignore:true),C("posadd",["x",N(900),"y",N(-2)]),
            C("turn",[],Sym("p2behind"),true),C("posadd",["x",N(1)]),C("varset",["var(0)",Sym("posy")])
        ])],Site());
        var sim=Sim(p,true);var t=Step(sim,BattleState.CreateDefault());
        for(int seat=0;seat<2;seat++){
            var item=t.SourceObjects!.Instances[seat];Assert.Equal(seat==0?Facing.Left:Facing.Right,item.Facing);
            Assert.Equal(t.Fighter(seat).PositionX+(seat==0?899:-899),item.Space!.Value.X);
            Assert.Equal(FixedPoint.FromInt(-7),item.Space.Value.Y);Assert.Equal(7,item.Execution.Variables["var(0)"]);}
        var checkpoint=BattleCheckpoint.Write(t);var r=BattleCheckpoint.Read(checkpoint);
        BattleState Pause(BattleState s)=>new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
        for(int i=0;i<6;i++){var old=t.SourceObjects!.Instances[0];t=Step(sim,i<3?Pause(t):t);r=Step(sim,i<3?Pause(r):r);
            Assert.Equal(BattleCheckpoint.Write(t),BattleCheckpoint.Write(r));
            if(i<3)Assert.Equal(old,t.SourceObjects!.Instances[0]);}
        Assert.Equal(4,t.SourceObjects!.Instances[0].StateTicks);
    }
    [Fact] public void FacingRelativeVelocityHasOneWorldIntegrationPerEligibleTickAndSurvivesSnapshot(){
        var zero=new {kind="binary",value="=",args=new object[]{Sym("time"),N(0)}};
        var p=Plan([Def("a",48,[C("velset",["x",N(2),"y",N(-3)],zero),C("turn",[],zero)])],Site());
        var sim=Sim(p,true);var s=Step(sim,BattleState.CreateDefault());
        for(int seat=0;seat<2;seat++){
            var o=s.SourceObjects!.Instances[seat];Assert.Equal(FixedPoint.FromInt(seat==0?2:-2),o.Space!.Value.VelocityX);
            Assert.Equal(FixedPoint.FromInt(3),o.Space.Value.VelocityY);Assert.Equal(o.Space.Value.VelocityX+s.Fighter(seat).PositionX,o.Space.Value.X);
        }
        var r=BattleCheckpoint.Read(BattleCheckpoint.Write(s));var x=s.SourceObjects!.Instances[0].Space!.Value.X;
        for(int i=0;i<5;i++){BattleState Pause(BattleState q)=>new(q.Frame,q.Fighters,q.StateVersion,scriptedPause:new(1,0,true),sourceObjects:q.SourceObjects);
            s=Step(sim,i<2?Pause(s):s);r=Step(sim,i<2?Pause(r):r);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(r));
            Assert.Equal(x+2*Math.Max(0,i-1),s.SourceObjects!.Instances[0].Space!.Value.X);}
    }
    [Theory][InlineData(true)][InlineData(false)]
    public void TransitionPreservesIntermediatePositionAndInheritsOrExplicitlyZerosVelocity(bool zero){
        var start=Def("a",22,[C("posset",["y",N(20)]),C("velset",["x",N(2)]),
            C("selfstate",["target",N(0)])]);
        var target=JsonSerializer.SerializeToNode(Def("b",0,[C("varset",["var(0)",Sym("posy")]),C("posadd",["y",N(-3)])]))!["program"]!.DeepClone();
        if(zero)target["initialVelocity"]=new JsonObject{{"x",0},{"y",0}};
        var hdr=new JsonObject{{"type",null},{"moveType",null},{"physics",null}};
        var json=JsonNode.Parse(Plan([start],Site()))!;var a=json["definitions"]![0]!;
        a["headerAxes"]=hdr.DeepClone();a["lifetime"]="Persistent";a["states"]=new JsonArray(new JsonObject{{"totalFrames",1},{"program",target},{"headerAxes",hdr}});
        var sim=Sim(json.ToJsonString());var t=Step(sim,BattleState.CreateDefault());var item=t.SourceObjects!.Instances[0];
        Assert.Equal(0,item.StateNumber);Assert.Equal(20,item.Execution.Variables["var(0)"]);Assert.Equal(FixedPoint.FromInt(-17),item.Space!.Value.Y);
        Assert.Equal(t.Fighter(0).PositionX+(zero?0:2),item.Space.Value.X);Assert.Equal(FixedPoint.FromInt(zero?0:2),item.Space.Value.VelocityX);
        var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(t));for(int i=0;i<8;i++){t=Step(sim,t);replay=Step(sim,replay);Assert.Equal(BattleCheckpoint.Write(t),BattleCheckpoint.Write(replay));}
    }
    [Fact] public void ExplicitAndProjectedFacingReadPhysicalInputOnNextSample(){
        var profile=new SourceObjectInputProfile(InputBits.LightPunch,"var(0)",faceOpponent:true);
        var plan=new SourceObjectPlan([new("latch",91,R19F3ObjectInputTests.Latch(),profile)],
            [SourceObjectSpawnRule.OnRoundStart(0,"latch").WithSpace(new(450,0))]);
        var sim=new BattleSimulation(sourceObjects:plan);var s=Step(sim,BattleState.CreateDefault());
        s=Step(sim,s);Assert.Equal(Facing.Left,s.SourceObjects!.Instances[0].Facing);Assert.Equal(Facing.Right,s.Fighter(0).Facing);
        s=sim.Step(s,new(s.Frame,InputBits.LightPunch|InputBits.Left,0)).State;
        Assert.Equal(3,s.SourceObjects!.ReadUnique(0,91,"var(0)").Value);
    }
    [Theory][InlineData(6,false,false)][InlineData(7,true,false)][InlineData(65535,true,false)][InlineData(65536,true,true)]
    public void FloatingDistanceAndLegacyIntegerDistanceDifferAtCrossing(int raw,bool modern,bool old){
        foreach(var face in new[]{Facing.Left,Facing.Right}){
            var ctx=new ObjectSpaceContext(new(0,0,0,0),face,0,FixedPoint.FromRaw(face==Facing.Right?-raw:raw),0);
            Assert.Equal(modern,ctx.OpponentBehind(false));Assert.Equal(old,ctx.OpponentBehind(true));}
    }
    [Fact] public void LiteralPosSetXAndNonspatialOrCombatOperationAreRejected(){
        var p=Plan([Def("a",48,[C("posset",["x",N(0)])])],Site());Assert.Throws<ArgumentException>(()=>Sim(p));
        var nonspatial=Plan([Def("a",48,[C("turn",[])])],new {phase="RoundStart",targetDefinitionId="a"});Assert.Throws<ArgumentException>(()=>Sim(nonspatial));
    }
}
