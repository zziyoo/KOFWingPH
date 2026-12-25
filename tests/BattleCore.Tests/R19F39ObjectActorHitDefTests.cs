using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F39ObjectActorHitDefTests
{
    static object Expr(string kind,string value,params object[] args)=>new {kind,value,args};
    static object N(int n)=>Expr("number",n.ToString());
    static object V()=>Expr("symbol","var(0)");
    static object At(int tick)=>Expr("binary","=",Expr("symbol","time"),N(tick));
    static object Row(string kind,int t,string key,object value)=>new {kind,condition=At(t),persistent=0,ignoreHitPause=false,values=new Dictionary<string,object>{{key,value}}};
    static SourceObjectDefinition Body(string id,int amount,object? read=null) {
        var vars=new Dictionary<string,int>{{"var(0)",0}};
        object[] ctrl=[Row("varset",1,"var(0)",N(amount)),Row("hitdef",1,"damage",read??V()),Row("varset",1,"var(0)",N(99))];
        var program=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new{format=1,state=42,animation=50,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",initialVariables=vars,attackOwners=Array.Empty<int>(),controllers=ctrl}),20);
        var attack=new AttackDefinition(9,28,11,14,1,10,damage:887,hitstunFrames:1,hitstopFrames:0,contactGroup:1);
        return new(id,712,program,combat:new(24,[new(0,42,50,[new(-5,5,0,50)],[attack],1)],velocityX:7));
    }
    static (BattleSimulation sim,SourceObjectPlan plan) Game(SourceObjectDefinition[] defs,SourceObjectSpawnRule[] rules,SourceRootScope[]? scopes=null) {
        var root=new FighterDefinition("f39",[new("probe",[],InputBits.LightPunch)], [new("probe","probe",1,1,2,attacks:[new(10,12,5,5,damage:4)])]);
        var plan=new SourceObjectPlan(defs,rules,rootScopes:scopes);
        return(new(new FightRoster(root,root),new StageDefinition(-600,600,0,1),sourceObjects:plan),plan);
    }
    static BattleState Start()=>new(0,[FighterState.Create(0,1000,0,Facing.Right),FighterState.Create(1,1000,72,Facing.Left)],BattleState.CurrentStateVersion);
    static BattleStepResult Step(BattleSimulation sim,BattleState state)=>sim.Step(state,new(state.Frame,0,0));

    [Fact] public void ThreeInstancesWithSameSourceIdKeepOrderedCapturesAcrossDelayedContactAndRestore() {
        var (sim,_)=Game([Body("twelve",12),Body("seven",7)],
            [SourceObjectSpawnRule.OnRoundStart(0,"twelve"),SourceObjectSpawnRule.OnRoundStart(0,"seven"),SourceObjectSpawnRule.OnRoundStart(1,"seven")]);
        var state=Start();for(int i=0;i<3;i++)state=Step(sim,state).State;
        Assert.Equal(new int?[]{12,7,7},state.SourceObjects!.Instances.Select(i=>i.Execution.EvaluatedHitDef!.Value.Damage));
        Assert.All(state.SourceObjects.Instances,i=>Assert.Equal(99,i.Execution.Variables["var(0)"]));
        Assert.Equal(1000,state.Fighter(0).Health);Assert.Equal(1000,state.Fighter(1).Health);
        var resumed=BattleCheckpoint.Read(BattleCheckpoint.Write(state));var hits=new List<SourceObjectContact>();
        for(int i=0;i<20;i++){var a=Step(sim,state);var b=Step(sim,resumed);state=a.State;resumed=b.State;hits.AddRange(a.ObjectContacts);Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(resumed));}
        Assert.Equal(new[]{(1,12),(2,7),(3,7)},hits.OrderBy(h=>h.InstanceId).Select(h=>(h.InstanceId,h.Damage)));
    }

    [Fact] public void CheckpointCannotClaimAnActorHitDefFiredBeforeItsActivationTick() {
        var (sim,_)=Game([Body("actor",12)],[SourceObjectSpawnRule.OnRoundStart(0,"actor")]);
        var live=Step(sim,Step(sim,Start()).State).State;var old=live.SourceObjects!;var item=Assert.Single(old.Instances);
        var executed=item.Execution;
        var stale=new SourceActionState(null,executed.StartedFrame,executed.Variables,[-1,0,-1],-1,"I","S");
        var bad=new SourceObjectsState(old.PlanFingerprint,old.NextInstanceId,[item with {Execution=stale}],combatModel:true);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(new BattleState(live.Frame,live.Fighters,live.StateVersion,live.Round,sourceObjects:bad)));
        Assert.Contains("activation",Assert.Throws<ArgumentException>(()=>Step(sim,restored)).Message);
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void UninitializedRootAndOutOfRangeOwnSlotSuppressAttackNotStaticPlaceholder(bool outOfRange) {
        var read=outOfRange?Expr("bounded","",V(),N(0),N(1)):Expr("rootvar","var",N(3),N(0),N(20));
        var (sim,plan)=Game([Body("body",12,read)],[SourceObjectSpawnRule.OnRoundStart(0,"body")],[new(0,["var(3)"],[],[])]);
        var state=Start();int observations=0;
        for(int i=0;i<16;i++) {
            var step=Step(sim,state);state=step.State;Assert.Empty(step.ObjectContacts);
            if(state.SourceObjects!.Instances.SingleOrDefault()?.Execution.EvaluatedHitDef is {} capture) {
                Assert.Equal(outOfRange?SourceHitDefFault.OutOfBounds:SourceHitDefFault.UninitializedSlot,capture.Fault);
                Assert.Null(capture.Damage);Assert.Empty(Assert.Single(plan.CombatPoses(state)).AttackBoxes);observations++;
            }
        }
        Assert.True(observations>5);Assert.Equal(1000,state.Fighter(1).Health);
    }
}
