using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F44C1ObjectHitStatesTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F45ATargetSelectionTests
{
    internal static FighterDefinition Attacker(int id=27,params object[] after)
    {
        var controls=new List<object>{C("hitdef",B("=",S("time"),N(0)),"id",N(id))};
        controls.AddRange(after);
        var p=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new{
            format=1,state=123,animation=123,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=new Dictionary<string,int>{{"var(0)",0},{"var(1)",0},{"var(2)",0},{"var(3)",0}},
            attackOwners=new[]{0},controllers=controls}),1,35);
        return new("f45-owner",[new("strike",[],InputBits.LightPunch)],[new("strike","strike",1,29,5,
            attacks:[new(28,28,26,26,damage:11,guardDamage:0,hitstunFrames:15,blockstunFrames:15,hitstopFrames:0,contactGroup:1)],sourceProgram:p)],allowStrikeClash:false);
    }
    internal static BattleSimulation Sim(int id=27,SourceObjectPlan? plan=null,params object[] after)=>
        new(new(Attacker(id,after),Attacker(id,after)),new StageDefinition(-640,640,0,1),sourceObjects:plan,manageSourceTargets:true,manageSourceTargetSelection:true);
    internal static int Field(SourceTargetRelation r,string name)=>JsonSerializer.SerializeToElement(r).GetProperty(name).GetInt32();

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void ActualHitAndZeroGuardSaveHitDefIdInsteadOfObjectSourceId(int seat,bool guard)
    {
        var sim=Sim(plan:Plan(1-seat,exit:false,copies:2));var s=Start(seat);bool acquired=false;
        for(int t=0;t<8;t++){
            var result=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0,guard?(seat==0?InputBits.Right:InputBits.Left):0));s=result.State;
            if(result.ObjectContacts.Any(c=>c.Incoming)){
                Assert.All(result.ObjectContacts.Where(c=>c.Incoming),c=>{Assert.Equal(guard,c.Blocked);Assert.Equal(guard?0:11,c.Damage);});
                Assert.Equal(3,s.SourceTargets!.Count);
                Assert.All(s.SourceTargets,r=>Assert.Equal(27,Field(r,"HitId")));
                Assert.Equal(new[]{0,1,2},s.SourceTargets.Select(r=>Field(r,"SelectionOrder")).Order());
                Assert.All(s.SourceTargets.Where(r=>r.TargetInstanceId>0),r=>Assert.Equal(711,r.Target.SourceId));
                var owner=SourceTargetRelations.Identity(s,seat);
                Assert.Equal(3,SourceTargetRelations.Count(s,owner));Assert.Equal(3,SourceTargetRelations.Count(s,owner,27));
                Assert.Equal(0,SourceTargetRelations.Count(s,owner,711));
                Assert.NotNull(SourceTargetRelations.Select(s,owner)!.Fighter);
                Assert.Equal(1,SourceTargetRelations.Select(s,owner,27,1)!.Object!.InstanceId);
                R19F44C2TargetRelationsTests.BothDirections(s);acquired=true;
            }
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(BattleCheckpoint.Read(BattleCheckpoint.Write(s))));
        }
        Assert.True(acquired);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void RepeatedRealContactChangesReceiverIdAndDoesNotAppendAgain(int seat)
    {
        // Distinct payloads contact on separate groups while the receiver remains H.
        var source=JsonSerializer.SerializeToNode(JsonSerializer.SerializeToElement(new{
            format=1,state=123,animation=123,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=new Dictionary<string,int>(),attackOwners=new[]{0,2},controllers=new[]{
                C("hitdef",B("=",S("time"),N(0)),"id",N(18)),C("movehitreset",B("=",S("time"),N(4))),C("hitdef",B("=",S("time"),N(4)),"id",N(19))}}))!;
        var p=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(source),2,35);
        var f=new FighterDefinition("repeat",[new("strike",[],InputBits.LightPunch)],[new("strike","strike",1,29,5,
            attacks:[new(28,28,26,26,1,3,damage:1,hitstunFrames:15,hitstopFrames:0,groundKnockback:0,contactGroup:1),new(28,28,26,26,4,8,damage:2,hitstunFrames:15,hitstopFrames:0,groundKnockback:0,contactGroup:2)],sourceProgram:p)],allowStrikeClash:false);
        var sim=new BattleSimulation(new(f,f),new StageDefinition(-640,640,0,1),manageSourceTargetSelection:true);var s=Start(seat);int hits=0;int? acquired=null;var trace=new List<string>();
        for(int t=0;t<12;t++){
            var result=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0));s=result.State;
            trace.Add($"{t}: hp={s.Fighter(1-seat).Health} pos={s.Fighter(1-seat).PositionX} tick={s.Fighter(seat).MoveElapsedFrames} active={s.Fighter(seat).SourceAction?.ActiveHitDef} phase={s.Fighter(seat).LogicState}");
            if(result.Events.Any(e=>e.Type is BattleEventType.Hit or BattleEventType.Blocked)){
                hits++;var r=Assert.Single(s.SourceTargets!);acquired??=r.AcquiredFrame;
                Assert.Equal(acquired,r.AcquiredFrame);Assert.Equal(hits==1?18:19,Field(r,"HitId"));Assert.Equal(0,Field(r,"SelectionOrder"));
            }
        }
        Assert.True(hits==2,string.Join(";",trace));
    }

    [Fact]
    public void RawRetainedCountAndResolvableSelectionRemainDifferent()
    {
        var sim=Sim(plan:Plan(1,exit:false,copies:2));var s=Start(0);
        for(int t=0;t<5;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0,t==2?InputBits.LightPunch:0)).State;
        var owner=SourceTargetRelations.Identity(s,0);Assert.Equal(3,SourceTargetRelations.Count(s,owner));
        var tree=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        // Negative restore only: remove entities after real battle acquisition.
        tree["SourceObjects"]!["Instances"]!.AsArray().Clear();
        var missing=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree));
        Assert.Equal(3,SourceTargetRelations.Count(missing,owner,-7));
        Assert.Equal(1,SourceTargetRelations.Count(missing,owner,27));
        Assert.Null(SourceTargetRelations.Select(missing,owner,27,1));
        Assert.Throws<NotSupportedException>(()=>SourceTargetRelations.Count(Start(0),owner));
    }

    [Theory] [InlineData("order")] [InlineData("hitid")] [InlineData("domain")]
    public void RejectsCorruptedSelectionCheckpoints(string field)
    {
        var sim=Sim(plan:Plan(1,exit:false));var s=Start(0);
        for(int t=0;t<5;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0,t==2?InputBits.LightPunch:0)).State;
        var tree=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        if(field=="domain")tree.AsObject().Remove("SourceTargetSelection");
        else foreach(string direction in new[]{"SourceTargets","SourceTargetedBy"})
            tree[direction]![0]!.AsObject().Remove(field=="order"?"SelectionOrder":"HitId");
        Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
    }
}
