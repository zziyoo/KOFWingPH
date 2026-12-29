using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F12ObjectSpaceTests;
namespace NewKOF.BattleCore.Tests;
public sealed class R19F15BirthPhaseTests
{
    [Theory][InlineData(false)][InlineData(true)]
    public void MovingRootGlobalCreationCapturesConditionPhaseNotLateAllocation(bool bank){
        var p=JsonNode.Parse(Plan([Def("a",14)],new {phase="GlobalTick",targetDefinitionId="a",order=2,condition=N(1),ignoreHitPause=false,
            space=new{basis="Parent",x=12,y=7},pauseClock=new{pauseMoveTime=0,superMoveTime=0}}))!;
        p["spawnRules"]!.AsArray().RemoveAt(1);if(bank)p["rootVariableSlots"]=new JsonArray("var(8)");
        var sim=Sim(p.ToJsonString());var start=BattleState.CreateDefault();var from=start.Fighter(0) with {
            LogicState=FighterLogicState.Airborne,PositionY=100,VelocityX=3,VelocityY=2,JumpKind=JumpKind.HighJump};
        start=new(start.Frame,[from,start.Fighter(1)],start.StateVersion);
        var now=Step(sim,start);Assert.NotEqual(from.PositionX,now.Fighter(0).PositionX);
        var pose=Assert.Single(now.SourceObjects!.Instances).Space!.Value;
        Assert.Equal(from.PositionX+12,pose.X);Assert.Equal(from.PositionY-7,pose.Y);
    }
    [Fact] public void CrossingAfterCommandPhaseCannotFlipEarlierGlobalBirth(){
        var p=JsonNode.Parse(Plan([Def("a",14)],new {phase="GlobalTick",targetDefinitionId="a",order=0,condition=N(1),ignoreHitPause=false,
            space=new{basis="Parent",x=11,y=0},pauseClock=new{pauseMoveTime=0,superMoveTime=0}}))!;
        p["spawnRules"]!.AsArray().RemoveAt(1);var sim=Sim(p.ToJsonString());
        var left=FighterState.Create(0,1000,0,Facing.Right);var right=FighterState.Create(1,1000,10,Facing.Left) with {
            LogicState=FighterLogicState.Airborne,PositionY=140,VelocityX=-35,JumpKind=JumpKind.HighJump};
        var now=Step(sim,new(0,[left,right],BattleState.CurrentStateVersion));
        Assert.Equal(Facing.Left,now.Fighter(0).Facing);
        var child=Assert.Single(now.SourceObjects!.Instances);Assert.Equal(Facing.Right,child.Facing);Assert.Equal(FixedPoint.FromInt(11),child.Space!.Value.X);
    }
    [Theory][InlineData("x")][InlineData("y")]
    public void PartialZeroHeaderCannotSilentlyClearUnspecifiedVelocity(string missing){
        var p=JsonNode.Parse(Plan([Def("a",31)],new {phase="RoundStart",targetDefinitionId="a",space=new{basis="Parent",x=0,y=0}}))!;
        var v=new JsonObject{{"x",0},{"y",0}};v.Remove(missing);p["definitions"]![0]!["program"]!["initialVelocity"]=v;
        Assert.Throws<ArgumentException>(()=>Sim(p.ToJsonString()));
    }
}
