using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F44C1ObjectHitStatesTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F44C2TargetRelationsTests
{
    internal static JsonElement[] Rows(BattleState s,string key="SourceTargets") {
        using var d=JsonDocument.Parse(BattleCheckpoint.Write(s));
        Assert.True(d.RootElement.TryGetProperty(key,out var rows),"Missing independent live target relation domain: "+key);
        return rows.EnumerateArray().Select(x=>x.Clone()).ToArray();
    }
    internal static int V(JsonElement e,string key)=>e.GetProperty(key).GetInt32();
    internal static void BothDirections(BattleState s) {
        var outgoing=Rows(s);var incoming=Rows(s,"SourceTargetedBy");
        Assert.Equal(outgoing.Select(r=>r.GetRawText()).Order(),incoming.Select(r=>r.GetRawText()).Order());
        Assert.Equal(outgoing.Length,outgoing.Select(r=>(V(r,"AttackerSeat"),V(r,"AttackerInstanceId"),V(r,"TargetSeat"),V(r,"TargetInstanceId"))).Distinct().Count());
    }
    internal static SourceObjectPlan Attackers(int seat,bool child=false,bool both=false,bool single=false)
    {
        SourceObjectDefinition Def(string id,int n)=>new(id,711,Program(n,"S","I"),combat:
            new SourceObjectCombatProfile(40,[new(0,n,n,[new(-10,10,0,45)],[
                new(28,28,26,26,1,5,damage:7,guardDamage:0,hitstunFrames:10,blockstunFrames:10,contactGroup:1)])]));
        var rules=new List<SourceObjectSpawnRule>{SourceObjectSpawnRule.OnRoundStart(seat,"body")};
        if(both)rules.Add(SourceObjectSpawnRule.OnRoundStart(1-seat,"body"));
        else if(child)rules.Add(SourceObjectSpawnRule.OnParentTick("body",1,"child"));
        else if(!single)rules.Add(SourceObjectSpawnRule.OnRoundStart(seat,"body"));
        return new(child?[Def("body",80),Def("child",81)]:[Def("body",80)],rules);
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void MultipleRealObjectAttackersRetainIndependentRelationsToOneRoot(int seat,bool child)
    {
        var sim=new BattleSimulation(new(Fighter(),Fighter()),new StageDefinition(-640,640,0,1),sourceObjects:Attackers(seat,child),manageSourceTargets:true);
        var s=Start(seat);bool saw=false;
        for(int t=0;t<35;t++){
            s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;BothDirections(s);
            if(Rows(s).Length==2){
                Assert.Equal(new[]{1,2},Rows(s).Select(r=>V(r,"AttackerInstanceId")).ToArray());
                Assert.All(Rows(s),r=>{Assert.Equal(seat,V(r,"AttackerSeat"));Assert.Equal(0,V(r,"TargetInstanceId"));});
                var target=SourceTargetRelations.Identity(s,1-seat);Assert.Equal(2,SourceTargetRelations.TargetedBy(s,target).Count);
                if(child){var id=SourceTargetRelations.Identity(s,seat,2);Assert.Equal(1,id.ParentInstanceId);}
                saw=true;
            }
        }
        Assert.True(saw);Assert.Empty(Rows(s));Assert.Equal(986,s.Fighter(1-seat).Health);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void BothSeatsOwnOnlyTheirObjectRelationsInSameFight(int seat)
    {
        var sim=new BattleSimulation(new(Fighter(),Fighter()),new StageDefinition(-640,640,0,1),sourceObjects:Attackers(seat,both:true),manageSourceTargets:true);
        var s=Start(seat);
        for(int t=0;t<4;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;
        Assert.Equal(2,Rows(s).Length);BothDirections(s);
        for(int owner=0;owner<2;owner++){
            var body=s.SourceObjects!.Instances.Single(i=>i.OwnerSeat==owner);
            var targets=SourceTargetRelations.ResolvedTargets(s,SourceTargetRelations.Identity(s,owner,body.InstanceId));
            Assert.Equal(1-owner,Assert.Single(targets).Fighter!.Value.Id);
            Assert.Empty(SourceTargetRelations.RetainedBy(s,SourceTargetRelations.Identity(s,owner)));
        }
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void SavedIdentityDoesNotResolveAfterActualDestruction(int seat)
    {
        var sim=R19F44C1ObjectHitStatesTests.Game(Plan(1-seat,exit:false,terminal:true,hp:5));var s=Start(seat);
        for(int t=0;t<4;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0)).State;
        var id=SourceTargetRelations.Identity(s,1-seat,1);Assert.NotNull(SourceTargetRelations.Resolve(s,id));
        Assert.Equal(2,SourceTargetRelations.ResolvedTargets(s,SourceTargetRelations.Identity(s,seat)).Count);
        for(int t=0;t<25;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;
        Assert.Null(SourceTargetRelations.Resolve(s,id));Assert.Empty(SourceTargetRelations.TargetedBy(s,id));
        Assert.Empty(SourceTargetRelations.ResolvedTargets(s,SourceTargetRelations.Identity(s,seat)));
    }

    [Theory] [InlineData("reverse")] [InlineData("duplicate")] [InlineData("missing")] [InlineData("future")]
    public void CheckpointRejectsInconsistentRelationDomains(string kind)
    {
        var sim=R19F44C1ObjectHitStatesTests.Game(Plan(1));var s=Start(0);
        for(int t=0;t<4;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0,t==2?InputBits.LightPunch:0)).State;
        var tree=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        switch(kind){
            case "reverse":tree["SourceTargetedBy"]!.AsArray().Clear();break;
            case "duplicate":tree["SourceTargets"]!.AsArray().Add(tree["SourceTargets"]![0]!.DeepClone());break;
            case "missing":tree.AsObject().Remove("SourceTargets");tree.AsObject().Remove("SourceTargetedBy");break;
            case "future":tree["SourceTargets"]![0]!["AcquiredFrame"]=1000;break;
        }
        Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
    }

    [Fact]
    public void MissingEntityInAdversarialCheckpointNeverResolvesAsRoot()
    {
        var sim=R19F44C1ObjectHitStatesTests.Game(Plan(1));var s=Start(0);
        for(int t=0;t<4;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0,t==2?InputBits.LightPunch:0)).State;
        var id=SourceTargetRelations.Identity(s,1,1);
        var tree=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        // Negative snapshot test only: keep genuinely obtained relations but remove their entity.
        tree["SourceObjects"]!["Instances"]!.AsArray().Clear();
        var missing=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree));
        Assert.Null(SourceTargetRelations.Resolve(missing,id));
        Assert.Equal(2,SourceTargetRelations.RetainedBy(missing,SourceTargetRelations.Identity(missing,0)).Count);
        var resolved=Assert.Single(SourceTargetRelations.ResolvedTargets(missing,SourceTargetRelations.Identity(missing,0)));
        Assert.NotNull(resolved.Fighter);Assert.Null(resolved.Object);
        Assert.Empty(SourceTargetRelations.ResolvedTargets(missing,id));
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void RootOwnsDistinctLiveRootAndSameSourceIdBodiesThenReleasesBothWays(int seat,bool guard)
    {
        var sim=R19F44C1ObjectHitStatesTests.Game(Plan(1-seat,copies:2));var s=Start(seat);bool saw=false;int hits=0;
        for(int t=0;t<45;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0,guard?(seat==0?InputBits.Right:InputBits.Left):0);
            var a=sim.Step(s,input);var b=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);
            Assert.Equal(BattleCheckpoint.Write(a.State),BattleCheckpoint.Write(b.State));
            Assert.Equal(a.Events.ToArray(),b.Events.ToArray());Assert.Equal(a.ObjectContacts.ToArray(),b.ObjectContacts.ToArray());
            s=a.State;BothDirections(s);hits+=a.ObjectContacts.Count(c=>c.Incoming);
            if(a.ObjectContacts.Count(c=>c.Incoming)>0){
                Assert.Equal(3,Rows(s).Length);Assert.Equal(new[]{0,1,2},Rows(s).Select(r=>V(r,"TargetInstanceId")).Order().ToArray());
                Assert.All(Rows(s),r=>{Assert.Equal(seat,V(r,"AttackerSeat"));Assert.Equal(0,V(r,"AttackerInstanceId"));Assert.Equal(1-seat,V(r,"TargetSeat"));});
                saw=true;
            }
        }
        Assert.True(saw);Assert.Equal(2,hits);Assert.Empty(Rows(s));Assert.Empty(Rows(s,"SourceTargetedBy"));
        Assert.Equal(2,s.SourceObjects!.Instances.Count); // recovery is not destruction
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void TargetRemainsWhileActualReceiverGraphStaysHAfterHitTimeExpires(int seat)
    {
        var sim=R19F44C1ObjectHitStatesTests.Game(Plan(1-seat,exit:false));var s=Start(seat);
        for(int t=0;t<60;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0)).State;
        var relation=Assert.Single(Rows(s));Assert.Equal(1,V(relation,"TargetInstanceId"));BothDirections(s);
        Assert.Equal(FighterLogicState.Standing,s.Fighter(seat).LogicState);Assert.Equal("H",Assert.Single(s.SourceObjects!.Instances).Execution.MoveType);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void AuthoredDestructionRemovesBothDirectionsWithoutRewritingAcquisitionHistory(int seat)
    {
        var plan=Plan(1-seat,exit:false,terminal:true,hp:5);
        var sim=new BattleSimulation(new(Fighter(),Fighter()),new StageDefinition(-640,640,0,1),sourceObjects:plan,recordTargetAcquisitions:true);
        var s=Start(seat);bool liveDeadBody=false;
        for(int t=0;t<30;t++){
            s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0)).State;BothDirections(s);
            if(s.SourceObjects!.Instances.SingleOrDefault() is {Combat:{Health:0}}){liveDeadBody=true;Assert.Contains(Rows(s),r=>V(r,"TargetInstanceId")==1);}
        }
        Assert.True(liveDeadBody);Assert.Empty(Rows(s));Assert.Empty(s.SourceObjects!.Instances);
        Assert.Equal(2,s.TargetAcquisitions!.Records.Count);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void AllCheckpointCutsReplayEntryRecoveryAndBidirectionalRelease(int seat)
    {
        var sim=R19F44C1ObjectHitStatesTests.Game(Plan(1-seat));var s=Start(seat);var cuts=new List<byte[]>();var steps=new List<BattleStepResult>();
        for(int t=0;t<36;t++){cuts.Add(BattleCheckpoint.Write(s));var a=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0));steps.Add(a);s=a.State;}
        int frames=0;
        for(int cut=0;cut<36;cut++){
            var restored=BattleCheckpoint.Read(cuts[cut]);var clone=R19F44C1ObjectHitStatesTests.Game(Plan(1-seat));
            for(int t=cut;t<36;t++){
                var a=clone.Step(restored,steps[t].Input);restored=a.State;
                Assert.Equal(BattleCheckpoint.Write(steps[t].State),BattleCheckpoint.Write(restored));BothDirections(restored);
                Assert.Equal(steps[t].Contacts.ToArray(),a.Contacts.ToArray());Assert.Equal(steps[t].ObjectContacts.ToArray(),a.ObjectContacts.ToArray());
                Assert.Equal(steps[t].Events.ToArray(),a.Events.ToArray());frames++;
            }
        }
        Assert.Equal(666,frames);Assert.Empty(Rows(s));
    }
}
