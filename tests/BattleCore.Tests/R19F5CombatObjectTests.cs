using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F5CombatObjectTests
{
    static SourceControllerProgram Program(int state=80,int ttl=18)
    {
        var doc=JsonSerializer.SerializeToElement(new {
            format=1,state,animation=100,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",
            attackOwners=Array.Empty<int>(),initialVariables=new Dictionary<string,int>(),controllers=Array.Empty<object>()
        });
        return SourceControllerProgram.ParseObject(doc,ttl);
    }
    static AttackDefinition Strike(int damage=21)=>new(12,24,22,18,0,8,damage:damage,hitstunFrames:8,
        blockstunFrames:7,guardDamage:4,hitstopByOutcome:new(new(2,3),new(4,5)),contactGroup:1,getPowerHit:10);
    static SourceObjectCombatProfile FighterObject(int hp=25,int force=21,int offset=0,int posY=0,int gravity=0,int speed=14)=>new(
        hp,[new(0,80,100,[new(-12,12,0,40)],[]),new(2,81,101,[new(-12,12,0,40)],[Strike(force)])],
        spawnX:offset,spawnY:posY,velocityX:speed,gravity:gravity);

    static (BattleSimulation Sim,SourceObjectPlan Plan) Create(int owner=0,bool duplicate=false,bool child=false,
        bool both=false,int finalDamage=21,int posY=0,int gravity=0,int hp=25,int speed=14)
    {
        var rootStrike = new MoveDefinition("root-probe","root-probe",1,7,5,
            attacks:[new(42,26,16,16,damage:40,hitstopFrames:2,contactGroup:1)]);
        var root=new FighterDefinition("owned-core",[
            new("root-probe",[],InputBits.LightPunch)], [rootStrike],allowStrikeClash:false);
        var definitions = child ? new SourceObjectDefinition[] {
            new("body",711,Program(),combat:FighterObject(hp,finalDamage,posY:posY,gravity:gravity,speed:speed)),
            new("child",712,Program(82),combat:FighterObject(96,0,-180))
        } : [new("body",711,Program(),combat:FighterObject(hp,finalDamage,posY:posY,gravity:gravity,speed:speed))];
        var rules=new List<SourceObjectSpawnRule>{SourceObjectSpawnRule.OnRoundStart(owner,"body")};
        if(duplicate)rules.Add(SourceObjectSpawnRule.OnRoundStart(owner,"body"));
        if(both)rules.Add(SourceObjectSpawnRule.OnRoundStart(1-owner,"body"));
        if(child)rules.Add(SourceObjectSpawnRule.OnParentTick("body",1,"child"));
        var plan=new SourceObjectPlan(definitions,rules);
        return (new BattleSimulation(new FightRoster(root,root),new StageDefinition(-640,640,0,1),sourceObjects:plan),plan);
    }
    static BattleState Initial(int seat,int distance=48,int hp=1000)
    {
        int sign=seat==0?1:-1;
        var f=new FighterState[2];
        f[seat]=FighterState.Create(seat,1000,0,sign>0?Facing.Right:Facing.Left);
        f[1-seat]=FighterState.Create(1-seat,hp,distance*sign,sign>0?Facing.Left:Facing.Right);
        return new(0,f,BattleState.CurrentStateVersion);
    }
    static BattleStepResult Step(BattleSimulation sim,BattleState s,int seat,InputBits own=0,InputBits defender=0) =>
        sim.Step(s,new(s.Frame,seat==0?own:defender,seat==1?own:defender));
    static InputBits Back(int seat)=>seat==0?InputBits.Right:InputBits.Left;

    [Theory]
    [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void DirectObjectHitsOrGuardsWithSharedRulesAndOwnStopBothSeats(int seat,bool block)
    {
        var (sim,plan)=Create(seat);var s=Initial(seat);
        var guard=block?Back(seat):0;
        BattleStepResult? result=null;
        for(int i=0;i<12;i++) {
            result=Step(sim,s,seat,defender:guard);s=result.State;
            if(s.Fighter(1-seat).Health<1000)break;
        }
        Assert.Equal(block?996:979,s.Fighter(1-seat).Health);
        Assert.Equal(block?FighterLogicState.Blockstun:FighterLogicState.Hitstun,s.Fighter(1-seat).LogicState);
        Assert.Equal(block?5:3,s.Fighter(1-seat).HitstopRemainingFrames);
        Assert.Equal(block?7:8,s.Fighter(1-seat).StunRemainingFrames);
        Assert.Equal(0,s.Fighter(seat).HitstopRemainingFrames);
        Assert.Null(s.Fighter(seat).MoveId);
        var contact=Assert.Single(result!.ObjectContacts);
        Assert.Equal(1,contact.InstanceId);Assert.Equal(seat,contact.AttackerSeat);
        Assert.Equal(!block,contact.Damage==21);Assert.Equal(block,contact.Blocked);
        Assert.False(contact.Incoming);Assert.False(contact.Destroyed);
        var pose=Assert.Single(plan.CombatPoses(s));
        Assert.Equal(81,pose.SourceState);Assert.Equal(101,pose.Animation);Assert.Equal(block?4:2,pose.HitstopRemaining);
        Assert.NotEmpty(pose.AttackBoxes);Assert.NotEmpty(pose.HurtBoxes);
        var hit=Assert.Single(result.Events,e=>e.Type==(block?BattleEventType.Blocked:BattleEventType.Hit));
        Assert.Equal(seat,hit.SourceFighterId);
        Assert.Contains(result.EventAnchors,a=>a.EventId==hit.EventId&&a.SourceObjectId==1);
        Assert.Empty(s.Projectiles);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        var clone=Create(seat).Sim;
        for(int i=0;i<10;i++) {
            var a=Step(sim,s,seat,defender:guard);var b=Step(clone,restored,seat,defender:guard);
            Assert.Equal(a.ObjectContacts,b.ObjectContacts);
            Assert.Equal(a.EventAnchors,b.EventAnchors);
            s=a.State;restored=b.State;
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        }
        Assert.Equal(block?996:979,s.Fighter(1-seat).Health);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void RootStrikeRetiresOnlyObjectsAndCascadesToTheirChildren(int seat)
    {
        var (sim,plan)=Create(seat,child:true);var s=Initial(seat,108);
        var seen=new List<SourceObjectContact>();
        for(int i=0;i<11;i++) {
            var step=Step(sim,s,seat,defender:i==1?InputBits.LightPunch:0);s=step.State;
            seen.AddRange(step.ObjectContacts);
        }
        var impact=Assert.Single(seen);
        Assert.True(impact.Destroyed);Assert.True(impact.Incoming);
        Assert.Equal(1,impact.InstanceId);Assert.Equal(1-seat,impact.AttackerSeat);
        Assert.Equal(25,impact.Damage);
        Assert.Equal(1000,s.Fighter(seat).Health);
        Assert.Equal(1000,s.Fighter(1-seat).Health);
        Assert.Empty(plan.CombatPoses(s));Assert.Empty(s.SourceObjects!.Instances);
    }

    [Fact]
    public void SameSourceIdPerSeatAndMultipleInOneSeatHaveSeparateHitLedger()
    {
        var (sim,plan)=Create(0,duplicate:true,both:true,speed:0);
        var s=Initial(0);var hits=new List<SourceObjectContact>();
        for(int i=0;i<14;i++) {
            var step=Step(sim,s,0);s=step.State;hits.AddRange(step.ObjectContacts);
        }
        Assert.Equal(new[] {1,2,3},hits.Select(h=>h.InstanceId).Order());
        Assert.Equal(979,s.Fighter(0).Health);Assert.Equal(958,s.Fighter(1).Health);
        Assert.Equal(new[]{711,711,711},s.SourceObjects!.Instances.Select(h=>h.SourceId));
        Assert.Equal(new[]{0,0,1},plan.CombatPoses(s).Select(h=>h.OwnerSeat));
    }

    [Fact]
    public void SpawnWhiffGravityAndFloorUseRealWorldPoseWithoutEarlyContact()
    {
        var (sim,plan)=Create(0,posY:20,gravity:5);var s=Initial(0,500);
        var first=Step(sim,s,0);
        Assert.Empty(first.ObjectContacts);s=first.State;
        var pose=Assert.Single(plan.CombatPoses(s));
        Assert.Equal(FixedPoint.FromInt(20),pose.Y);
        Assert.Empty(pose.AttackBoxes);
        FixedPoint y=pose.Y;
        for(int i=0;i<10;i++) {
            var step=Step(sim,s,0);s=step.State;Assert.Empty(step.ObjectContacts);
            pose=Assert.Single(plan.CombatPoses(s));Assert.True(pose.Y<=y);y=pose.Y;
        }
        Assert.Equal(FixedPoint.Zero,y);
        Assert.Equal(1000,s.Fighter(1).Health);
        Assert.True(pose.X>FixedPoint.Zero);
        Assert.Equal(81,pose.SourceState);
    }

    [Fact]
    public void LethalObjectContactAdjudicatesBeforeRoundEndAndFreshRoundHasNoOldBodies()
    {
        var (sim,plan)=Create(0,finalDamage:60);var s=Initial(0,hp:40);
        BattleStepResult step=Step(sim,s,0);s=step.State;
        for(int i=0;i<14 && !s.Round.IsFinished;i++) {step=Step(sim,s,0);s=step.State;}
        Assert.True(s.Round.IsFinished);Assert.Empty(plan.CombatPoses(s));
        Assert.Equal(40,Assert.Single(step.ObjectContacts).Damage);
        Assert.Contains(step.Events,e=>e.Type==BattleEventType.Knockout&&e.SourceFighterId==0);
        Assert.Empty(Step(sim,s,0).ObjectContacts);
        Assert.Empty(plan.CombatPoses(Initial(0)));
        Assert.Equal(1,Assert.Single(plan.CombatPoses(Step(sim,Initial(0),0).State)).InstanceId);
    }
    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void IncomingNonlethalStrikeOnlyChangesBodyHpAndClockAndUsesItsOwnLedger(int seat)
    {
        var (sim,plan)=Create(seat,hp:100);
        var s=Initial(seat,108);
        var receipts=new List<SourceObjectContact>();
        for(int i=0;i<8;i++) {
            var step=Step(sim,s,seat,defender:i==1?InputBits.LightPunch:0);s=step.State;
            receipts.AddRange(step.ObjectContacts.Where(c=>c.Incoming));
            if(receipts.Count>0)break;
        }
        Assert.Equal(40,Assert.Single(receipts).Damage);
        var after=Assert.Single(plan.CombatPoses(s));
        Assert.Equal(60,after.Health);Assert.Equal(2,after.HitstopRemaining);
        Assert.Equal(1000,s.Fighter(seat).Health);Assert.Equal(2,s.Fighter(1-seat).HitstopRemainingFrames);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        Assert.Equal(s.SourceObjects!.Instances[0].Combat,restored.SourceObjects!.Instances[0].Combat);
        for(int i=0;i<10;i++) {
            var step=Step(sim,s,seat);s=step.State;
            receipts.AddRange(step.ObjectContacts.Where(c=>c.Incoming));
            if(i==0)Assert.Equal(after.X,Assert.Single(plan.CombatPoses(s)).X);
        }
        Assert.Single(receipts);Assert.Equal(1000,s.Fighter(seat).Health);
    }

    [Fact]
    public void NativeRootWinsSameFrameAndObjectDoesNotOverwriteItsContactIdentity()
    {
        var (sim,_)=Create(0,speed:0);
        var s=Initial(0);BattleStepResult? strike=null;SourceObjectContact? objectHit=null;
        for(int i=0;i<14;i++) {
            var step=Step(sim,s,0,own:i==2?InputBits.LightPunch:0);s=step.State;
            if(strike is null && step.Events.Any(e=>e.Type==BattleEventType.Hit)){
                Assert.Empty(step.ObjectContacts);strike=step;
            }
            if(step.ObjectContacts.FirstOrDefault(o=>!o.Incoming) is {InstanceId:>0} r)objectHit=r;
        }
        Assert.NotNull(strike);Assert.NotNull(objectHit);Assert.Equal(939,s.Fighter(1).Health);
        Assert.Equal(2,strike!.State.Fighter(1).LastHitAttackStartFrame);
        Assert.Equal(2,s.Fighter(1).LastHitAttackStartFrame);
    }
    [Fact]
    public void SimultaneousObjectKnockoutRetainsBothReceiptsAndReportsDoubleKoOnce()
    {
        var (sim,plan)=Create(0,both:true,finalDamage:100,speed:0);
        var roots=Initial(0).Fighters.Select(f=>f with {Health=100}).ToArray();
        var s=new BattleState(0,roots,BattleState.CurrentStateVersion);
        BattleStepResult result=Step(sim,s,0);
        for(int i=0;i<14&&!result.State.Round.IsFinished;i++)result=Step(sim,result.State,0);
        Assert.True(result.State.Round.IsDoubleKO);
        Assert.Equal(new[]{0,1},result.ObjectContacts.Select(c=>c.AttackerSeat).Order());
        Assert.All(result.ObjectContacts,c=>Assert.Equal(100,c.Damage));
        Assert.Single(result.Events,e=>e.Type==BattleEventType.DoubleKnockout);
        Assert.Single(result.Events,e=>e.Type==BattleEventType.RoundEnded);
        Assert.Empty(plan.CombatPoses(result.State));
    }

    [Fact]
    public void BodyCheckpointRejectsInvalidLedgerAndPreservesOlderFormats()
    {
        var (sim,_)=Create();
        var live=Step(sim,Initial(0),0).State;
        Assert.Equal(33,live.StateVersion);
        var node=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(live))!;
        Assert.Equal(4,(int)node["Format"]!);
        var body=node["SourceObjects"]!["Instances"]![0]!["Combat"]!;
        body["IncomingGroups"]=1;
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node)));
        var legacy=Initial(0);
        Assert.Equal(30,BattleCheckpoint.Read(BattleCheckpoint.Write(legacy)).StateVersion);
    }
}
