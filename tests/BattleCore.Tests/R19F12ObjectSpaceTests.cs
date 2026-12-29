using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public sealed class R19F12ObjectSpaceTests
{
    internal static object N(int n)=>new {kind="number",value=n.ToString(System.Globalization.CultureInfo.InvariantCulture),args=Array.Empty<object>()};
    internal static object Def(string id,int sid,object[]? controllers=null)=>new {id,sourceId=sid,totalFrames=80,program=new {
        format=1,state=sid,animation=0,frameStarts=new[]{0},initialMoveType="I",initialStateType="S",
        initialVariables=new Dictionary<string,int>{{"var(0)",0}},attackOwners=Array.Empty<int>(),controllers=controllers??[]}};
    internal static string Plan(object[] defs,params object[] rules)=>JsonSerializer.Serialize(new {schemaVersion=2,fighterId="space",definitions=defs.Append(Def("idle",99)),
        spawnRules=rules.Append(new {phase="GlobalTick",targetDefinitionId="idle",condition=N(0),ignoreHitPause=false}), commandRoutes=Array.Empty<object>()});
    internal static BattleSimulation Sim(string p,bool both=false){
        var f=new FighterDefinition("space",[],[]);var roster=new FightRoster(f,f);
        return new(roster,sourceObjects:SourceObjectPlanLoader.Load(new(f,p,"space"),both?new(f,p,"space"):null)!.ForRoster(roster));}
    internal static BattleState Step(BattleSimulation sim,BattleState s)=>sim.Step(s,new(s.Frame,0,0)).State;
    [Fact] public void SignedOffscreenHelperAndChildKeepOwnWorldPoseAcrossRootRepositionAndRestore(){
        var p=Plan([Def("a",83),Def("b",37)],new {phase="RoundStart",targetDefinitionId="a",space=new {basis="Parent",x=3200,y=9999}},
            new {phase="ParentTick",targetDefinitionId="b",parentDefinitionId="a",completedParentTicks=1,space=new {basis="Parent",x=-7,y=-22}});
        var sim=Sim(p,true);var s=Step(sim,BattleState.CreateDefault());
        static long V(JsonNode entry,string field)=>(long)entry["Space"]![field]!;
        var data=JsonNode.Parse(BattleCheckpoint.Write(s))!;Assert.Equal(36,s.StateVersion);
        var initial=data["SourceObjects"]!["Instances"]!;
        var left=s.Fighter(0).PositionX+3200;var right=s.Fighter(1).PositionX-3200;
        Assert.Equal(left.RawValue,V(initial[0]!,"X"));Assert.Equal(right.RawValue,V(initial[1]!,"X"));
        Assert.Equal(FixedPoint.FromInt(-9999).RawValue,V(initial[0]!,"Y"));
        var moved=new BattleState(s.Frame,[s.Fighter(0) with {PositionX=-10},s.Fighter(1) with {PositionX=10}],s.StateVersion,sourceObjects:s.SourceObjects);
        var t=Step(sim,moved);var rows=JsonNode.Parse(BattleCheckpoint.Write(t))!["SourceObjects"]!["Instances"]!;
        Assert.Equal(left.RawValue,V(rows[0]!,"X"));Assert.Equal((left-7).RawValue,V(rows[2]!,"X"));
        Assert.Equal((right+7).RawValue,V(rows[3]!,"X"));Assert.Equal(FixedPoint.FromInt(-9977).RawValue,V(rows[2]!,"Y"));
        Assert.Equal(0,V(rows[2]!,"VelocityX"));Assert.Equal(0,V(rows[2]!,"VelocityY"));
        var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(t));for(int i=0;i<12;i++){
            t=Step(sim,t);replay=Step(sim,replay);Assert.Equal(BattleCheckpoint.Write(t),BattleCheckpoint.Write(replay));}
    }
    [Fact] public void CombatChildUsesSettledLogicalParentButKeepsItsOwnCollisionBounds(){
        var logic=new SourceObjectDefinition("logic",26,R19F7GlobalCreationTests.Neutral(26,10));
        var combat=new SourceObjectCombatProfile(5,[new(0,4,1,[new(-1,1,0,2)],[])]);
        var child=new SourceObjectDefinition("body",4,R19F7GlobalCreationTests.Neutral(4,8),combat:combat);
        var plan=new SourceObjectPlan([logic,child],[SourceObjectSpawnRule.OnRoundStart(0,"logic").WithSpace(new(5000,1200,-1)),
            SourceObjectSpawnRule.OnParentTick("logic",1,"body").WithSpace(new(11,-8))]);
        var sim=new BattleSimulation(sourceObjects:plan);var s=Step(sim,BattleState.CreateDefault());s=Step(sim,s);
        var a=s.SourceObjects!.Instances[0];var b=s.SourceObjects.Instances[1];
        Assert.True(a.WorldPose!.Value.X>4000);Assert.Equal(FixedPoint.FromInt(-1200),a.WorldPose.Value.Y);
        Assert.Equal(Facing.Left,a.Facing);Assert.Null(b.Space);
        Assert.Equal(StageDefinition.CreateDefault().ClampX(a.WorldPose.Value.X-11),b.WorldPose!.Value.X);
        Assert.Equal(FixedPoint.Zero,b.WorldPose.Value.Y);Assert.Equal(b.WorldPose,BattleCheckpoint.Read(BattleCheckpoint.Write(s)).SourceObjects!.Instances[1].WorldPose);
    }
    [Fact] public void UnknownOriginOrUnlocatedParentMustNotFallBackToRoot(){
        var bad=Plan([Def("a",83)],new {phase="RoundStart",targetDefinitionId="a",space=new {basis="Camera",x=5,y=3}});
        Assert.Throws<ArgumentException>(()=>Sim(bad));
        var orphan=Plan([Def("a",83),Def("b",37)],new {phase="RoundStart",targetDefinitionId="a"},
            new {phase="ParentTick",targetDefinitionId="b",parentDefinitionId="a",completedParentTicks=1,space=new {basis="Parent",x=3,y=0}});
        Assert.Throws<ArgumentException>(()=>Sim(orphan));
    }
}
