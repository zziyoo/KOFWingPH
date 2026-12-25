using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19THitPriorityTests
{
    static JsonObject Ratio(int n) => new() { ["numerator"] = n, ["denominator"] = 1 };

    static JsonObject Document(int? priority, bool miss=false, bool multiple=false, int version=2)
    {
        var path=Path.Combine(AppContext.BaseDirectory,"../../../../../tests/fixtures/generic-import/generated/fighter.json");
        var doc=JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        doc["schemaVersion"]=version;
        doc["allowStrikeClash"]=true;
        var command=doc["commands"]![0]!;
        command["directions"]=new JsonArray();
        var move=doc["moves"]![0]!.AsObject();
        move.Remove("hurtboxTimeline");
        move.Remove("positionSteps");
        move.Remove("powerGainOnStart");
        if(version==1){move.Remove("actionBufferFrames");move.Remove("displayName");}
        move["startupFrames"]=1;
        move["activeFrames"]=3;
        var boxes=move["attacks"]!.AsArray();
        var attack=boxes[0]!.AsObject();
        boxes.RemoveAt(1);
        attack["offsetForward"]=Ratio(miss?0:45);
        attack["offsetUp"]=Ratio(50);
        attack["halfWidth"]=Ratio(miss?2:25);
        attack["halfHeight"]=Ratio(35);
        attack["firstActiveFrame"]=0;
        attack["lastActiveFrame"]=2;
        attack["damage"]=25;
        attack["contactGroup"]=1;
        if(priority.HasValue)attack["hitPriority"]=priority.Value;
        if(multiple){
            var second=attack.DeepClone();
            second["hitPriority"]=7;
            second["contactGroup"]=2;
            second["damage"]=55;
            boxes.Add(second);
        }
        return doc;
    }
    static FighterDefinition Fighter(int? p,bool miss=false,bool multiple=false) =>
        FighterDataLoader.Load(Document(p,miss,multiple).ToJsonString());
    static BattleState Duel(bool mirrored,int distance=60) => new(0,[
        FighterState.Create(0,1000,mirrored?distance/2:-distance/2,mirrored?Facing.Left:Facing.Right),
        FighterState.Create(1,1000,mirrored?-distance/2:distance/2,mirrored?Facing.Right:Facing.Left)],
        BattleState.CurrentStateVersion);

    static BattleStepResult Contact(BattleSimulation sim,BattleState start,int? priorHitBy=null)
    {
        var initial=sim.Step(start,new FrameInput(0,InputBits.LightPunch,InputBits.LightPunch)).State;
        Assert.All(initial.Fighters,f=>Assert.True(f.IsInMove));
        if(priorHitBy is int owner){
            var actors=initial.Fighters.ToArray();
            actors[1-owner]=actors[1-owner] with{LastHitAttackStartFrame=actors[owner].MoveStartedFrame,LastHitContactGroups=1};
            initial=new BattleState(initial.Frame,actors,initial.StateVersion);
        }
        var input=new FrameInput(initial.Frame,0,0);
        var result=sim.Step(initial,input);
        var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(initial)),input);
        Assert.Equal(BattleCheckpoint.Write(result.State),BattleCheckpoint.Write(replay.State));
        Assert.Equal(result.Events,replay.Events);
        Assert.Equal(result.ContactBoxes,replay.ContactBoxes);
        return result;
    }

    [Theory]
    [InlineData(1,7,false,1)] [InlineData(7,1,false,0)]
    [InlineData(1,7,true,1)] [InlineData(7,1,true,0)]
    [InlineData(0,4,false,1)] [InlineData(4,0,true,0)]
    public void TwoEligibleExplicitStrikesHigherWinsWithoutLosingReceipt(int p0,int p1,bool mirrored,int winner)
    {
        var result=Contact(new BattleSimulation(new FightRoster(Fighter(p0),Fighter(p1))),Duel(mirrored));
        Assert.Equal(2,result.Contacts.Count); // Geometric candidates, not authoritative receipts.
        var hit=Assert.Single(result.Events,e=>e.Type==BattleEventType.Hit);
        Assert.Equal(winner,hit.SourceFighterId);
        Assert.Single(result.ContactBoxes);
        Assert.Equal(1000,result.State.Fighter(winner).Health);
        Assert.Equal(975,result.State.Fighter(1-winner).Health);
        Assert.Equal(30,result.State.Fighter(winner).Power);
        Assert.Equal(12,result.State.Fighter(1-winner).Power);
        Assert.Equal(2,result.State.Fighter(winner).HitstopRemainingFrames);
        Assert.Equal(3,result.State.Fighter(1-winner).HitstopRemainingFrames);
        Assert.Equal(-1,result.State.Fighter(winner).LastHitAttackStartFrame);
        Assert.Equal(0u,result.State.Fighter(winner).LastHitContactGroups);
        Assert.Equal(1,result.State.Fighter(winner).HitConfirmFrame);
        Assert.DoesNotContain(result.Events,e=>e.Type==BattleEventType.StrikeClash);
    }

    [Theory]
    [InlineData(4,4)] [InlineData(0,0)] [InlineData(null,7)] [InlineData(1,null)] [InlineData(null,null)]
    public void EqualOrLegacyPriorityRetainsTrade(int? p0,int? p1)
    {
        var result=Contact(new BattleSimulation(new FightRoster(Fighter(p0),Fighter(p1))),Duel(false));
        Assert.Equal(2,result.Events.Count(e=>e.Type==BattleEventType.Hit));
        Assert.Equal(2,result.ContactBoxes.Count);
        Assert.All(result.State.Fighters,f=>Assert.Equal(975,f.Health));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void HigherStrikeThatMissesCannotProtectItsOwner(bool mirrored)
    {
        var result=Contact(new BattleSimulation(new FightRoster(Fighter(1),Fighter(7,miss:true))),Duel(mirrored));
        Assert.Equal(0,Assert.Single(result.Events,e=>e.Type==BattleEventType.Hit).SourceFighterId);
        Assert.Equal(975,result.State.Fighter(1).Health);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void GeometricHighPriorityAlreadyConsumedCannotSuppressLowerStrike(bool mirrored)
    {
        var result=Contact(new BattleSimulation(new FightRoster(Fighter(1),Fighter(7))),Duel(mirrored),priorHitBy:1);
        Assert.Equal(2,result.Contacts.Count);
        Assert.Equal(0,Assert.Single(result.Events,e=>e.Type==BattleEventType.Hit).SourceFighterId);
        Assert.Equal(975,result.State.Fighter(1).Health);
    }

    [Fact]
    public void PriorityBelongsToSelectedEligibleHitNotMaximumAttackInMove()
    {
        var result=Contact(new BattleSimulation(new FightRoster(Fighter(1,multiple:true),Fighter(4))),Duel(false));
        Assert.Equal(3,result.Contacts.Count);
        Assert.Equal(1,Assert.Single(result.Events,e=>e.Type==BattleEventType.Hit).SourceFighterId);
    }

    [Fact]
    public void OrdinaryStrikeClashDoesNotTurnIntoPriorityHit()
    {
        var result=Contact(new BattleSimulation(new FightRoster(Fighter(1),Fighter(7))),Duel(false,120));
        Assert.Empty(result.Contacts);
        Assert.Single(result.Events,e=>e.Type==BattleEventType.StrikeClash);
        Assert.All(result.State.Fighters,f=>Assert.Equal(1000,f.Health));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void GeneratedSourceHitDefPriorityUsesActualControllerAndAcquisition(bool mirrored)
    {
        var path=Path.Combine(AppContext.BaseDirectory,"../../../../../tests/fixtures/r19t-hit-priority/fighter.json");
        var low=FighterDataLoader.Load(File.ReadAllText(path));
        var highDoc=JsonNode.Parse(File.ReadAllText(path))!;
        foreach(var a in highDoc["moves"]![0]!["attacks"]!.AsArray())a!["hitPriority"]=6;
        var high=FighterDataLoader.Load(highDoc.ToJsonString());
        var sim=new BattleSimulation(new FightRoster(low,high),recordTargetAcquisitions:true);
        var state=Duel(mirrored,60);
        BattleStepResult? contact=null;
        for(int i=0;i<8;i++){
            var input=new FrameInput(state.Frame,i==0?InputBits.LightPunch:0,i==0?InputBits.LightPunch:0);
            var result=sim.Step(state,input);
            var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input);
            Assert.Equal(BattleCheckpoint.Write(result.State),BattleCheckpoint.Write(replay.State));
            state=result.State;
            if(result.Events.Any(e=>e.Type==BattleEventType.Hit)){contact=result;break;}
        }
        Assert.NotNull(contact);
        Assert.Equal(1,Assert.Single(contact!.Events,e=>e.Type==BattleEventType.Hit).SourceFighterId);
        Assert.Equal(2,contact.Contacts.Count);
        Assert.Single(contact.TargetAcquisitions);
        Assert.Equal(971,state.Fighter(0).Health);
        Assert.Equal(1000,state.Fighter(1).Health);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)]
    public void TypedAuthoringViewRetainsExplicitZeroAndOmitsLegacy(int version)
    {
        foreach(int? p in new int?[]{null,0,7}){
            var loaded=FighterAuthoring.Load(Document(p,version:version).ToJsonString(),"priority.json");
            Assert.True(loaded.Ok,loaded.Diagnostic?.Reason);
            var attack=JsonNode.Parse(loaded.View!.ToJson())!["moves"]![0]!["attacks"]![0]!;
            Assert.Equal(p,attack["hitPriority"]?.GetValue<int>());
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void InvulnerableLowerPriorityStillWinsAValidOneWayContact(bool mirrored)
    {
        var doc=Document(1);
        doc["moves"]![0]!["invulnerableFrames"]=3;
        var low=FighterDataLoader.Load(doc.ToJsonString());
        var result=Contact(new BattleSimulation(new FightRoster(low,Fighter(7))),Duel(mirrored));
        Assert.Equal(0,Assert.Single(result.Events,e=>e.Type==BattleEventType.Hit).SourceFighterId);
        Assert.Equal(975,result.State.Fighter(1).Health);
    }

    [Fact]
    public void UnsupportedProjectileSpanAndOwnedActorPriorityAreRejected()
    {
        var hit=Fighter(4).Moves[0].Attacks[0];
        Assert.Throws<ArgumentException>(()=>new ProjectileDefinition("Model",hit,1));
        Assert.Throws<ArgumentException>(()=>new ProjectileHitSpan(1,2,new FixedRect(-10,10,0,20),hit));
        Assert.Throws<ArgumentException>(()=>new SourceObjectCombatPhase(0,1,1,[new(-10,10,0,20)],[hit]));
    }

    [Fact]
    public void InvalidPriorityCannotBeLoaded()
    {
        foreach(JsonNode? p in new JsonNode?[]{JsonValue.Create(-1),JsonValue.Create(8),JsonValue.Create("4"),JsonValue.Create(4.5)}){
            var doc=Document(null);
            doc["moves"]![0]!["attacks"]![0]!["hitPriority"]=p;
            Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(doc.ToJsonString()));
        }
    }
}
