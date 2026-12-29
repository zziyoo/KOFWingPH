using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F59OwnMeleeFilterTests
{
    private static object Expr(string kind,string value,params object[] args)=>new {kind,value,args};
    private static object N(int n)=>Expr("number",n.ToString());
    private static SourceObjectDefinition Body(bool filtered,int mask=1,bool staticFilter=false)
    {
        var rows=new List<object>();
        if(filtered)rows.Add(new {kind="nothitby",persistent=1,ignoreHitPause=false,
            condition=Expr("binary","<=",Expr("symbol","time"),N(3)),
            values=new {slot=N(0),duration=N(1),stateMask=N(2),classMask=N(mask)}});
        rows.Add(new {kind="varadd",persistent=1,ignoreHitPause=false,condition=N(1),
            values=new Dictionary<string,object>{{"var(0)",N(1)}}});
        var program=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new {format=1,state=701,
            animation=801,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",
            initialVariables=new Dictionary<string,int>{{"var(0)",0}},attackOwners=Array.Empty<int>(),controllers=rows}),20);
        return new("body",91,program,combat:new(24,[new(0,701,801,[new(-5,5,0,30)],[],
            sourceNotHitBy:staticFilter?new(0,1,"S",[]):null)],spawnX:170));
    }

    private static (BattleSimulation,SourceObjectPlan) Sim(int owner,bool filtered)
    {
        var sourced=R19F44C3ContactResultsTests.Sourced();
        var root=new FighterDefinition("f59-melee",[new("strike",[],InputBits.LightPunch),new("hold",[],InputBits.HeavyPunch)],
            [sourced.Moves.Single(),new("hold","hold",3,2,2,superPause:new SuperPauseDefinition(2,0))],allowStrikeClash:false);
        var plan=new SourceObjectPlan([Body(filtered)],[SourceObjectSpawnRule.OnRoundStart(owner,"body")]);
        return (new BattleSimulation(new FightRoster(root,root),new StageDefinition(-640,640,0,1),sourceObjects:plan),plan);
    }

    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void CurrentSlotPrecedesActualContactAndExpiryLetsTheSameStrikeSettleOnce(int owner,bool freeze)
    {
        var (sim,plan)=Sim(owner,true);
        var (unprotected,_)=Sim(owner,false);
        BattleState Start()=>new(0,[FighterState.Create(0,1000,-100,Facing.Right),FighterState.Create(1,1000,100,Facing.Left)],
            BattleState.CurrentStateVersion);
        var state=Start();var noFilter=Start();int firstControl=-1,hit=-1,freezes=0;
        var checkpoint=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        for(int f=0;f<16;f++) {
            var old=state.SourceObjects?.Instances.SingleOrDefault();
            var attacker=f==1?InputBits.LightPunch:InputBits.None;
            var protector=freeze&&f==3?InputBits.HeavyPunch:InputBits.None;
            var input=new FrameInput(state.Frame,owner==0?protector:attacker,owner==1?protector:attacker);
            var result=sim.Step(state,input);
            var replay=sim.Step(checkpoint,input);
            var control=unprotected.Step(noFilter,input);
            state=result.State;checkpoint=BattleCheckpoint.Read(BattleCheckpoint.Write(replay.State));noFilter=control.State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(checkpoint));
            Assert.Equal(result.ObjectContacts.ToArray(),replay.ObjectContacts.ToArray());
            var obj=Assert.Single(state.SourceObjects!.Instances);
            if(control.ObjectContacts.Any(c=>c.Incoming)&&firstControl<0)firstControl=f;
            if(old is not null && (state.SuperPause.IsActive || result.ObjectContacts.Count==0 && obj.StateTicks==old.StateTicks && f is >=3 and <=5)) {
                if(freeze && f is >=3 and <=5 && obj.StateTicks==old.StateTicks) {
                    Assert.Equal(old.Combat,obj.Combat);
                    Assert.Equal(plan.ActiveOwnHitFilter(old),plan.ActiveOwnHitFilter(obj));
                    Assert.Empty(result.ObjectContacts);
                    freezes++;
                }
            }
            Assert.Equal(obj.StateTicks,obj.Execution.Variables["var(0)"]); // one real controller pass, never twice
            if(result.ObjectContacts.Any(c=>c.Incoming)) {
                var contact=Assert.Single(result.ObjectContacts);
                Assert.Equal(-1,hit);
                Assert.Equal(1-owner,contact.AttackerSeat);
                Assert.Equal(11,contact.Damage);
                Assert.Equal(13,obj.Combat!.Value.Health);
                Assert.Null(plan.ActiveOwnHitFilter(obj));
                hit=f;
            } else if(hit<0)Assert.Equal(24,obj.Combat!.Value.Health);
        }
        Assert.True(firstControl>=1);
        Assert.True(hit>firstControl,$"protected {hit}, ordinary {firstControl}");
        Assert.Equal(freeze?3:0,freezes);
        Assert.All(state.Fighters,f=>Assert.Equal(1000,f.Health)); // body, not an accidental root overlap
    }

    [Theory][InlineData("targets")][InlineData("throw")][InlineData("projectile")]
    public void UnsupportedMixedContactRoutesAreRefusedBeforeAnyFrame(string otherRoute)
    {
        var standard=R19F44C3ContactResultsTests.Sourced();
        var command=new NewKOF.BattleCore.Commands.CommandDefinition("other",[],InputBits.LightKick);
        MoveDefinition Extra()=>otherRoute=="throw"
            ? new("other","other",2,2,3,throws:[new("grab",24,damage:2)])
            : new("other","other",2,2,3,projectiles:[new("round",new(8,12,5,5,damage:2),2)]);
        var other=otherRoute=="targets"?standard:new FighterDefinition("f59-opponent",
            [new("strike",[],InputBits.LightPunch),command],[standard.Moves.Single(),Extra()]);
        var plan=new SourceObjectPlan([Body(true)],[SourceObjectSpawnRule.OnRoundStart(0,"body")]);
        Assert.Contains("NotHitBy",Assert.Throws<ArgumentException>(()=>new BattleSimulation(
            new FightRoster(standard,other),sourceObjects:plan,manageSourceTargets:otherRoute=="targets"?true:null)).Message);
    }

    [Theory][InlineData(true)][InlineData(false)]
    public void OrdinarySourcedMovesCannotSilentlySkipLegacyDamageAdaptersOnAnOtherwiseRealBody(bool dynamic)
    {
        var standard=R19F44C3ContactResultsTests.Sourced();
        var program=standard.Moves.Single().SourceProgram;
        var contact=new AttackDefinition(28,28,26,26,0,4,damage:dynamic?0:11,contactGroup:1,sourceHitAttr:"S,NA",
            dynamicDamage:dynamic?new(11,13,false,false):null,
            retainedHitDef:dynamic?null:new("owned-legacy",[1,2]));
        var rules=dynamic?new DynamicDamageRules(DamageRatio.One,DamageRatio.One,DamageRatio.One,DamageRatio.One,0,0):null;
        var other=new FighterDefinition("f59-legacy-damage",[new("strike",[],InputBits.LightPunch)],
            [new("strike","strike",1,5,12,attacks:[contact],sourceProgram:program)],damageRules:rules);
        var plan=new SourceObjectPlan([Body(true)],[SourceObjectSpawnRule.OnRoundStart(0,"body")]);
        Assert.Contains("NotHitBy",Assert.Throws<ArgumentException>(()=>new BattleSimulation(
            new FightRoster(standard,other),sourceObjects:plan)).Message);
    }

    [Fact]
    public void OutgoingLegacyCounterOverridesCannotBypassTheProtectedRolesRosterGate()
    {
        var root=R19F44C3ContactResultsTests.Sourced();
        var roster=new FightRoster(root,root);
        var program=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new {format=1,state=702,
            animation=802,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",
            initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),controllers=Array.Empty<object>()}),20);
        var attack=new AttackDefinition(10,18,7,8,1,3,damage:4,counterDamage:7);
        var other=new SourceObjectDefinition("other",92,program,combat:new(24,[new(0,702,802,[new(-5,5,0,20)],[attack])]));
        var old=new SourceObjectPlan([other],[SourceObjectSpawnRule.OnRoundStart(1,"other")]);
        Assert.NotNull(new BattleSimulation(roster,sourceObjects:old)); // preserve the historical role
        var protectedRole=new SourceObjectPlan([Body(true),other],
            [SourceObjectSpawnRule.OnRoundStart(0,"body"),SourceObjectSpawnRule.OnRoundStart(1,"other")]);
        Assert.Contains("legacy damage adapters",Assert.Throws<ArgumentException>(()=>
            new BattleSimulation(roster,sourceObjects:protectedRole)).Message);
    }

    [Fact]
    public void DisablingTargetsDoesNotAdmitASeparateOwnedGetHitCorpus()
    {
        var root=R19F44C3ContactResultsTests.Sourced();
        var roster=new FightRoster(root,root);
        var entry=R19F44C1ObjectHitStatesTests.Program(80,"S","I");
        var states=new[]{(5000,"S"),(5010,"C"),(5020,"A"),(150,"S"),(152,"C"),(154,"A")}
            .Select(r=>new SourceObjectStateEntry(R19F44C1ObjectHitStatesTests.Program(r.Item1,r.Item2,"H"),new(r.Item2,"H","N")));
        var receiver=new SourceObjectDefinition("receiver",711,entry,combat:new(80,[new(0,80,80,[new(-10,10,0,45)],[])]),
            persistentLifetime:true, header:new("S","I","N"),states:states);
        var existing=new SourceObjectPlan([receiver],[SourceObjectSpawnRule.OnRoundStart(1,"receiver")]);
        Assert.NotNull(new BattleSimulation(roster,sourceObjects:existing,manageSourceTargets:false));
        var pure=new SourceObjectPlan([Body(true)],[SourceObjectSpawnRule.OnRoundStart(0,"body")]);
        Assert.NotNull(new BattleSimulation(roster,sourceObjects:pure));
        Assert.NotNull(new BattleSimulation(roster,sourceObjects:pure,manageSourceTargets:false));
        var mixed=new SourceObjectPlan([Body(true),receiver],
            [SourceObjectSpawnRule.OnRoundStart(0,"body"),SourceObjectSpawnRule.OnRoundStart(1,"receiver")]);
        Assert.Contains("melee-only roster without live Targets",Assert.Throws<ArgumentException>(()=>
            new BattleSimulation(roster,sourceObjects:mixed,manageSourceTargets:false)).Message);
    }

    // Typed plans may be assembled without running the raw CNS importer. A literal
    // keepstate=1 is supported by F44-C3's local receiver library, not by B2.
    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void KeepStateIsRejectedDuringB2RosterAssemblyInEitherDirection(int seat,bool outgoing)
    {
        var ordinary=R19F44C3ContactResultsTests.Sourced();
        BattleSimulation Make(int keep)
        {
            var root=ordinary;
            var definitions=new List<SourceObjectDefinition>{Body(true)};
            var sites=new List<SourceObjectSpawnRule>{SourceObjectSpawnRule.OnRoundStart(1-seat,"body")};
            if(outgoing) {
                var fields=new Dictionary<string,object>{{"damage",N(4)},{"keepstate",N(keep)}};
                var controller=new {kind="hitdef",condition=Expr("binary","=",Expr("symbol","time"),N(1)),
                    persistent=1,ignoreHitPause=false,values=fields};
                var program=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new {format=1,state=702,
                    animation=802,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",
                    initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),controllers=new[]{controller}}),20);
                definitions.Add(new("other",92,program,combat:new(24,[new(0,702,802,[new(-5,5,0,20)],
                    [new(10,18,7,8,1,3,damage:0)],sourceHitDefController:0)])));
                sites.Add(SourceObjectSpawnRule.OnRoundStart(seat,"other"));
            } else {
                var move=ordinary.Moves.Single();
                var doc=System.Text.Json.Nodes.JsonNode.Parse(move.SourceProgram!.ToJson())!;
                doc["controllers"]![0]!["values"]!["keepstate"]=JsonSerializer.SerializeToNode(N(keep));
                var program=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(doc),1,18);
                root=new("root-keep",[new("strike",[],InputBits.LightPunch)],
                    [new("strike","strike",1,5,12,attacks:move.Attacks,sourceProgram:program)]);
            }
            return new(new FightRoster(seat==0?root:ordinary,seat==1?root:ordinary),sourceObjects:new(definitions,sites));
        }
        Assert.NotNull(Make(0));
        Assert.Contains("KeepState",Assert.Throws<ArgumentException>(()=>Make(1)).Message);
    }

    [Theory][InlineData(8,false)][InlineData(1,true)]
    public void CannotQuietlyAddThrowsOrStackALegacyWindow(int mask,bool staticFilter)=>
        Assert.Throws<ArgumentException>(()=>Body(true,mask,staticFilter));
}
