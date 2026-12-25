using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19TOnHitDefenseTests
{
    static JsonObject Ratio(int n,int d=1)=>new(){["numerator"]=n,["denominator"]=d};
    static JsonObject DefenderDoc(bool enabled=true,int version=2)
    {
        var d=new JsonObject {
            ["schemaVersion"]=version,["fighterId"]="Target",["displayName"]="Target",
            ["movement"]=new JsonObject{
                ["walkForwardSpeed"]=Ratio(2),["walkBackwardSpeed"]=Ratio(2),
                ["preJumpFrames"]=Ratio(3),["shortHopInitialVelocity"]=Ratio(4),
                ["highJumpInitialVelocity"]=Ratio(6),["jumpGravity"]=Ratio(1,2),
                ["horizontalJumpSpeed"]=Ratio(2)},
            ["continueGroundGuardWhileHeld"]=true,
            ["commands"]=new JsonArray(),["moves"]=new JsonArray()};
        if(enabled)d["hitDefOnHitDefenseMultiplier"]=Ratio(1,2);
        return d;
    }
    static FighterDefinition Defender(bool enabled=true)=>FighterDataLoader.Load(DefenderDoc(enabled).ToJsonString());

    static AttackDefinition Hit(bool dynamic=false,bool guard=false)=>new(30,50,40,50,0,4,
        damage:dynamic?0:25,hitstunFrames:8,blockstunFrames:6,
        guardDamage:guard&&!dynamic?25:0,
        dynamicDamage:dynamic?new DynamicAttackDamage(5,5,false,false):null,
        dynamicGuardDamage:dynamic&&guard?new DynamicAttackDamage(5,5,false,false):null);

    static DynamicDamageRules Rules()=>new(DamageRatio.One,new(1,2),DamageRatio.One,DamageRatio.One,0,0);

    static FighterDefinition Attacker(string source, bool dynamic=false,bool guard=false)
    {
        var melee=source is "melee" or "both";
        var entity=source is "span" or "dynamicSpan";
        var hit=Hit(dynamic&&melee,guard);
        var moves=new MoveDefinition("Strike","Strike",1,5,4,
            attacks:melee?[hit]:[],
            projectiles:source=="melee"?[]:[
                new ProjectileDefinition("Wave",entity?Hit():Hit(guard:guard),1,lifetimeFrames:20,
                    timeline:entity?new ProjectileTimeline(12,
                        [new ProjectileHitSpan(1,10,new FixedRect(-40,40,-40,40),
                            source=="dynamicSpan"?new AttackDefinition(30,50,40,50,damage:0,hitstunFrames:8,blockstunFrames:6):Hit(),
                            guardDamage:guard?25:0,dynamicDamage:source=="dynamicSpan"?new DynamicAttackDamage(5,5,false,false):null)]):null)]);
        return new FighterDefinition("Attacker",[new CommandDefinition("Strike",[],InputBits.LightPunch)],[moves],
            damageRules:dynamic||source=="dynamicSpan"?Rules():null);
    }
    static BattleState Duel(int owner,FighterLogicState targetState,bool root,bool projectile,bool span=false)
    {
        int sign=owner==0?1:-1;
        var f=new FighterState[2];
        f[owner]=FighterState.Create(owner,1000,0,sign>0?Facing.Right:Facing.Left);
        if(root)f[owner]=f[owner] with{LogicState=FighterLogicState.Active,
            MoveId="Strike",MoveStartedFrame=0,MoveElapsedFrames=1,PhaseRemainingFrames=5};
        f[1-owner]=FighterState.Create(1-owner,1000,sign*48,sign>0?Facing.Left:Facing.Right);
        if(targetState is FighterLogicState.Blockstun or FighterLogicState.Hitstun)
            f[1-owner]=f[1-owner] with{LogicState=targetState,StunRemainingFrames=20};
        if(targetState==FighterLogicState.AirBlockstun)
            f[1-owner]=f[1-owner] with{LogicState=targetState,PositionY=20,VelocityY=1,
                JumpKind=JumpKind.HighJump,StunRemainingFrames=20};
        return new BattleState(0,f,BattleState.CurrentStateVersion,projectiles:projectile?
            [new ProjectileState(1,owner,"Wave","Strike",sign*48,30,sign,0,15,
                SpawnFacing:span?f[owner].Facing:null)]:[],nextProjectileId:projectile?2:1);
    }
    static FightRoster Roster(int owner,FighterDefinition a,FighterDefinition d)=>owner==0?new(a,d):new(d,a);
    static FrameInput Input(BattleState state,int owner,bool guard=false)=>
        new(state.Frame,guard&&owner==1?InputBits.Left:0,guard&&owner==0?InputBits.Right:0);
    static BattleStepResult Step(BattleSimulation sim,BattleState s,int owner,bool guard=false)
    {
        var i=Input(s,owner,guard);var r=sim.Step(s,i);
        var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i);
        Assert.Equal(BattleCheckpoint.Write(r.State),BattleCheckpoint.Write(replay.State));
        Assert.Equal(r.Events,replay.Events); Assert.Equal(r.ObjectContacts,replay.ObjectContacts);
        return r;
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void SourceRegistryConstantDefenseFixtureReachesRealRootContact(int owner)
    {
        var path=Path.Combine(AppContext.BaseDirectory,"../../../../../tests/fixtures/r19t-constant-defense/fighter.json");
        var imported=FighterDataLoader.Load(File.ReadAllText(path));
        Assert.NotEmpty(imported.Moves);
        foreach(var posture in new[]{FighterLogicState.Standing,FighterLogicState.Hitstun,FighterLogicState.Blockstun}){
            // This source fixture uses the default guard policy. Receive a real
            // hit in each posture; separate tests exercise continued guard chip.
            var sim=new BattleSimulation(Roster(owner,Attacker("melee"),imported));
            var result=Step(sim,Duel(owner,posture,true,false),owner);
            Assert.Single(result.Events,e=>e.Type==BattleEventType.Hit);
            Assert.Equal(posture==FighterLogicState.Standing?975:987,result.State.Fighter(1-owner).Health);
        }
        Assert.Equal(new DamageRatio(1,2),imported.HitDefOnHitDefenseMultiplier);
    }

    [Theory]
    [InlineData(0,"melee")] [InlineData(1,"melee")]
    [InlineData(0,"ordinary")] [InlineData(1,"ordinary")]
    [InlineData(0,"span")] [InlineData(1,"span")]
    public void FixedHitDefDamageUsesOnlyOptedInTargetAlreadyInHitReaction(int owner,string source)
    {
        foreach(bool enabled in new[]{false,true})
        foreach(var posture in new[]{FighterLogicState.Standing,FighterLogicState.Hitstun}){
            var sim=new BattleSimulation(Roster(owner,Attacker(source),Defender(enabled)));
            var r=Step(sim,Duel(owner,posture,source=="melee",source!="melee",source=="span"),owner);
            Assert.Single(r.Events,e=>e.Type==(source=="melee"?BattleEventType.Hit:BattleEventType.ProjectileHit));
            Assert.Equal(enabled&&posture==FighterLogicState.Hitstun?987:975,r.State.Fighter(1-owner).Health);
        }
    }
    [Theory]
    [InlineData(0,"melee")] [InlineData(1,"melee")]
    [InlineData(0,"span")] [InlineData(1,"span")]
    public void GuardChipUsesPreexistingBlockstunNotTheNewBlockReaction(int owner,string source)
    {
        foreach(var posture in new[]{FighterLogicState.Standing,FighterLogicState.Blockstun}){
            var sim=new BattleSimulation(Roster(owner,Attacker(source,guard:true),Defender()));
            var r=Step(sim,Duel(owner,posture,source=="melee",source!="melee",source=="span"),owner,true);
            Assert.Single(r.Events,e=>e.Type==(source=="melee"?BattleEventType.Blocked:BattleEventType.ProjectileBlocked));
            Assert.Equal(posture==FighterLogicState.Blockstun?987:975,r.State.Fighter(1-owner).Health);
        }
    }
    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void SameFrameMeleeAndProjectileSampleBeforeEitherContact(int owner)
    {
        foreach(var posture in new[]{FighterLogicState.Standing,FighterLogicState.Hitstun}){
            var sim=new BattleSimulation(Roster(owner,Attacker("both"),Defender()));
            var r=Step(sim,Duel(owner,posture,true,true),owner);
            Assert.Single(r.Events,e=>e.Type==BattleEventType.Hit);
            Assert.Single(r.Events,e=>e.Type==BattleEventType.ProjectileHit);
            Assert.Equal(posture==FighterLogicState.Standing?950:974,r.State.Fighter(1-owner).Health);
        }
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,true)]
    public void DynamicMeleeCombinesFractionsBeforeNearestRounding(int owner,bool guard)
    {
        var sim=new BattleSimulation(Roster(owner,Attacker("melee",true,guard),Defender()));
        var s=Duel(owner,guard?FighterLogicState.Blockstun:FighterLogicState.Hitstun,true,false);
        var r=Step(sim,s,owner,guard);
        Assert.Single(r.Events,e=>e.Type==(guard?BattleEventType.Blocked:BattleEventType.Hit));
        // 5 * 1/2 * 1/2 = 1.25 -> 1, not round(2.5) * 1/2 -> 2.
        Assert.Equal(999,r.State.Fighter(1-owner).Health);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void SourceOwnedStrikeAgainstRootUsesTheSameDefense(int owner)
    {
        var program=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new{
            format=1,state=80,animation=100,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",
            attackOwners=Array.Empty<int>(),initialVariables=new Dictionary<string,int>(),controllers=Array.Empty<object>()
        }),18);
        var body=new SourceObjectCombatProfile(40,[new(0,80,100,[new(-12,12,0,40)],[Hit()])]);
        var plan=new SourceObjectPlan([new("body",711,program,combat:body)],[SourceObjectSpawnRule.OnRoundStart(owner,"body")]);
        var sim=new BattleSimulation(Roster(owner,new FighterDefinition("Source",[],[]),Defender()),
            new StageDefinition(-640,640,0,1),sourceObjects:plan);
        var state=Duel(owner,FighterLogicState.Hitstun,false,false);
        BattleStepResult? result=null;
        for(int i=0;i<8;i++){result=Step(sim,state,owner);state=result.State;if(result.ObjectContacts.Count!=0)break;}
        Assert.NotNull(result);Assert.Single(result!.ObjectContacts);
        Assert.Equal(987,state.Fighter(1-owner).Health);
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,true)]
    public void DynamicTimelineHitConsumesTheSameTargetMultiplier(int owner,bool latched)
    {
        var s=Duel(owner,FighterLogicState.Hitstun,false,true,true);
        if(latched)s=new BattleState(s.Frame,s.Fighters,s.StateVersion,
            projectiles:[s.Projectiles[0] with {DynamicDamagePayload=5}],nextProjectileId:2);
        var sim=new BattleSimulation(Roster(owner,Attacker("dynamicSpan"),Defender()));
        var result=Step(sim,s,owner);
        Assert.Single(result.Events,e=>e.Type==BattleEventType.ProjectileHit);
        Assert.Equal(999,result.State.Fighter(1-owner).Health);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void EvaluatedSourceHitDefIsScaledInsteadOfItsPlaceholder(int owner)
    {
        object N(int n)=>new{kind="number",value=n.ToString(),args=Array.Empty<object>()};
        var program=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new{
            format=1,state=80,animation=100,frameStarts=new[]{0},initialStateType="S",initialMoveType="A",
            initialVariables=new Dictionary<string,int>(),attackOwners=new[]{0},
            controllers=new[]{new{kind="hitdef",condition=N(1),persistent=0,ignoreHitPause=false,
                values=new Dictionary<string,object>{{"damage",N(25)}}}}
        }),1,10);
        // The static placeholder differs from the actual source payload.
        var a=new FighterDefinition("SourceStrike",[new("Strike",[],InputBits.LightPunch)],
            [new("Strike","Strike",1,5,4,attacks:[new(30,50,40,50,0,4,damage:900)],sourceProgram:program)]);
        var s=Duel(owner,FighterLogicState.Hitstun,false,false);
        var sim=new BattleSimulation(Roster(owner,a,Defender()));
        s=sim.Step(s,new FrameInput(0,owner==0?InputBits.LightPunch:0,owner==1?InputBits.LightPunch:0)).State;
        BattleStepResult? hit=null;
        for(int i=0;i<5;i++){var r=Step(sim,s,owner);s=r.State;if(r.Events.Any(e=>e.Type==BattleEventType.Hit)){hit=r;break;}}
        Assert.NotNull(hit);
        Assert.Equal(13,Assert.Single(hit!.Events,e=>e.Type==BattleEventType.Hit).Amount);
        Assert.Equal(987,s.Fighter(1-owner).Health);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void EndsHitReactionBeforeCollisionAndDoesNotKeepTheFactor(int owner)
    {
        var s=Duel(owner,FighterLogicState.Hitstun,true,false);
        var f=s.Fighters.ToArray();f[1-owner]=f[1-owner] with{StunRemainingFrames=1};
        s=new BattleState(s.Frame,f,s.StateVersion);
        var sim=new BattleSimulation(Roster(owner,Attacker("melee"),Defender()));
        var result=Step(sim,s,owner);
        Assert.Equal(25,Assert.Single(result.Events,e=>e.Type==BattleEventType.Hit).Amount);
        Assert.Equal(975,result.State.Fighter(1-owner).Health);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void HitstopDoesNotDiscardAConstantActiveDefense(int owner)
    {
        var s=Duel(owner,FighterLogicState.Hitstun,true,false);
        var f=s.Fighters.ToArray();f[1-owner]=f[1-owner] with{HitstopRemainingFrames=2};
        s=new BattleState(s.Frame,f,s.StateVersion);
        var sim=new BattleSimulation(Roster(owner,Attacker("melee"),Defender()));
        var result=Step(sim,s,owner);
        Assert.Equal(13,Assert.Single(result.Events,e=>e.Type==BattleEventType.Hit).Amount);
        Assert.Equal(987,result.State.Fighter(1-owner).Health);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void ThrowDamageRemainsOutsideTheHitDefAdapter(int owner)
    {
        var a=new FighterDefinition("Thrower",[new("Strike",[],InputBits.LightPunch)],
            [new("Strike","Strike",1,5,4,throws:[new ThrowDefinition("Throw",70,
                damage:25,knockdownFrames:12,wakeupFrames:8,pushDistance:20,techable:false)])]);
        var sim=new BattleSimulation(Roster(owner,a,Defender()));
        var result=Step(sim,Duel(owner,FighterLogicState.Hitstun,true,false),owner);
        Assert.Equal(975,result.State.Fighter(1-owner).Health);
        Assert.Contains(result.Events,e=>e.Type==BattleEventType.ThrowHit);
    }

    [Theory]
    [InlineData(1,1000000,1,1)]
    [InlineData(1,1000000,0,0)]
    [InlineData(3,2,25,38)]
    [InlineData(1000000,1,25,1000)]
    public void PositiveMinimumZeroAndKoClampAtActualContact(int n,int d,int raw,int expected)
    {
        var document=DefenderDoc();
        document["hitDefOnHitDefenseMultiplier"]=Ratio(n,d);
        var a=new FighterDefinition("Attack",[new("Strike",[],InputBits.LightPunch)],
            [new("Strike","Strike",1,5,4,attacks:[new(30,50,40,50,0,4,damage:raw,hitstunFrames:8)])]);
        var result=Step(new BattleSimulation(Roster(0,a,FighterDataLoader.Load(document.ToJsonString()))),
            Duel(0,FighterLogicState.Hitstun,true,false),0);
        Assert.Equal(expected,Assert.Single(result.Events,e=>e.Type==BattleEventType.Hit).Amount);
        Assert.Equal(1000-expected,result.State.Fighter(1).Health);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)]
    public void AuthoringPreservesExactRatioAndLegacyOmission(int version)
    {
        foreach(bool flag in new[]{false,true}){
            var result=FighterAuthoring.Load(DefenderDoc(flag,version).ToJsonString(),"defense.json");
            Assert.True(result.Ok,result.Diagnostic?.Reason);
            var data=JsonNode.Parse(result.View!.ToJson())!;
            var factor=data["hitDefOnHitDefenseMultiplier"];
            if(flag){Assert.Equal(1,factor!["numerator"]!.GetValue<int>());Assert.Equal(2,factor["denominator"]!.GetValue<int>());}
            else Assert.Null(factor);
        }
    }
    [Fact]
    public void RejectsZeroOrMalformedAndDoubleConfiguredLegacyDefense()
    {
        foreach(JsonNode value in new JsonNode[]{Ratio(0),Ratio(-1),Ratio(1,0),JsonValue.Create("0.5")!}){
            var doc=DefenderDoc();doc["hitDefOnHitDefenseMultiplier"]=value;
            Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(doc.ToJsonString()));
        }
        var d=DefenderDoc();
        d["damageRules"]=new JsonObject{
            ["baseScale"]=Ratio(1),["attackMultiplier"]=Ratio(1),["defenseMultiplier"]=Ratio(1),
            ["hitstunDefenseMultiplier"]=Ratio(1,2),["varianceMaximum"]=0,["counterGraceTicks"]=0};
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(d.ToJsonString()));
    }
}
