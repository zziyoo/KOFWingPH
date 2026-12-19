using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F10PauseClockTests
{
    static object Number(int n)=>new {kind="number",value=n.ToString(System.Globalization.CultureInfo.InvariantCulture),args=Array.Empty<object>()};
    static object Def(string id,int sourceId,int life=20)=>new {id,sourceId,totalFrames=life,program=new {
        format=1,state=sourceId,animation=0,frameStarts=new[]{0},initialMoveType="I",initialStateType="S",
        initialVariables=new Dictionary<string,int>{{"var(0)",0}},attackOwners=Array.Empty<int>(),
        controllers=new[]{new {kind="varadd",persistent=1,ignoreHitPause=false,condition=Number(1),
            values=new Dictionary<string,object>{{"var(0)",Number(1)}}}}}};
    static object Start(string target,int norm,int sup)=>new {phase="RoundStart",targetDefinitionId=target,pauseClock=new {pauseMoveTime=norm,superMoveTime=sup}};
    static string Plan(IEnumerable<object> defs,params object[] rules)=>JsonSerializer.Serialize(new {
        schemaVersion=2,fighterId="timer",definitions=defs,spawnRules=rules.Append(new {
            phase="GlobalTick",targetDefinitionId="timer",condition=Number(0),ignoreHitPause=false}),commandRoutes=Array.Empty<object>()});
    static BattleSimulation Sim(string plan,string? other=null)
    {
        var f=new FighterDefinition("timer",[],[]);var roster=new FightRoster(f,f);
        var compiled=SourceObjectPlanLoader.Load(new(f,plan,"f10a"),other is null?null:new(f,other,"f10b"))!;
        return new(roster,sourceObjects:compiled.ForRoster(roster));
    }
    static BattleState Step(BattleSimulation sim,BattleState s,InputBits key=0)=>sim.Step(s,new(s.Frame,key,0)).State;
    static BattleState Pause(BattleState s,bool norm,bool sup,int rootStop=0)=>new(s.Frame,
        [s.Fighter(0) with {HitstopRemainingFrames=rootStop},s.Fighter(1)],s.StateVersion,
        scriptedPause:norm?new(1,0,true):default,superPause:sup?new(0,1,0):default,sourceObjects:s.SourceObjects);
    static int[] Timers(BattleState s)=>s.SourceObjects!.Instances.Select(i=>i.Execution.Variables["var(0)"]).ToArray();

    [Theory]
    [InlineData(0,0)][InlineData(1,1)][InlineData(2,2)][InlineData(-1,4)][InlineData(int.MinValue,4)][InlineData(int.MaxValue,4)]
    public void IndependentNonInputClockHasNoPerPauseRecharge(int credit,int expected)
    {
        var sim=Sim(Plan([Def("timer",85)],Start("timer",credit,0)));
        var s=Step(sim,BattleState.CreateDefault());
        for(int n=0;n<4;n++)s=Step(sim,Pause(s,true,false));
        Assert.Equal(1+expected,Assert.Single(Timers(s)));Assert.Equal(35,s.StateVersion);
        s=Step(sim,s);s=Step(sim,Pause(s,true,false));
        Assert.Equal(expected+2+(credit<0||credit==int.MaxValue?1:0),Assert.Single(Timers(s)));
    }

    [Fact]
    public void SameIdDistinctSitesSeatsAndClocksSurviveRepeatedOverlappingPauses()
    {
        var left=Plan([Def("timer",85)],Start("timer",2,1),Start("timer",0,-1));
        var right=Plan([Def("timer",85)],Start("timer",1,0));var sim=Sim(left,right);
        var s=Step(sim,BattleState.CreateDefault());
        s=Step(sim,Pause(s,true,true,3));Assert.Equal(new[]{2,2,1},Timers(s));
        s=Step(sim,Pause(s,true,true));Assert.Equal(new[]{2,3,1},Timers(s));
        var restore=BattleCheckpoint.Read(BattleCheckpoint.Write(s));var sim2=Sim(left,right);
        foreach(var (a,b) in new[]{(true,false),(true,false),(true,false),(false,true),(false,false)}){
            s=Step(sim,Pause(s,a,b));restore=Step(sim2,Pause(restore,a,b));Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restore));
        }
        Assert.Equal(new[]{5,5,3},Timers(s));
    }

    [Theory]
    [InlineData(0)][InlineData(1)][InlineData(2)][InlineData(-2)]
    public void ParentSpawnsDuringPauseWithNativeInitializationAndIndependentCredit(int childBudget)
    {
        var child=new {phase="ParentTick",targetDefinitionId="leaf",parentDefinitionId="timer",completedParentTicks=2,
            pauseClock=new {pauseMoveTime=childBudget,superMoveTime=1}};
        var sim=Sim(Plan([Def("timer",85),Def("leaf",77,5)],Start("timer",1,0),child));
        var s=Step(sim,BattleState.CreateDefault());Assert.Equal(new[]{1},Timers(s));
        s=Step(sim,Pause(s,true,false));Assert.Equal(new[]{2,1},Timers(s));
        Assert.Equal(childBudget>0?childBudget-1:childBudget,s.SourceObjects!.Instances[1].PauseClock!.Value.PauseRemaining);
        int expected=1+(childBudget>1||childBudget<0?1:0);
        s=Step(sim,Pause(s,true,false));Assert.Equal(new[]{2,expected},Timers(s));
        s=Step(sim,Pause(s,false,true));Assert.Equal(new[]{2,expected+1},Timers(s));
        s=Step(sim,Pause(s,false,true));Assert.Equal(new[]{2,expected+1},Timers(s));
        Assert.Equal(3,s.SourceObjects!.NextInstanceId);
    }
    [Fact]
    public void ActualSuperRequestDoesNotSpendBudgetUntilFirstActiveFrame()
    {
        var f=new FighterDefinition("timer",[new("sup",[],InputBits.HeavyPunch)],[new("sup","sup",4,2,2,superPause:new(2,0))]);
        var roster=new FightRoster(f,f);
        var plan=Plan([Def("timer",85)],Start("timer",0,1));
        var sim=new BattleSimulation(roster,sourceObjects:SourceObjectPlanLoader.Load(new(f,plan,"authored"),null)!.ForRoster(roster));
        var s=Step(sim,BattleState.CreateDefault(),InputBits.HeavyPunch);
        Assert.True(s.SuperPause.IsActive);Assert.Equal(new[]{1},Timers(s));
        Assert.Equal(1,s.SourceObjects!.Instances[0].PauseClock!.Value.SuperRemaining);
        s=Step(sim,s);Assert.Equal(new[]{2},Timers(s));Assert.True(s.SuperPause.IsActive);
        s=Step(sim,s);Assert.Equal(new[]{2},Timers(s));Assert.False(s.SuperPause.IsActive);
        s=Step(sim,s);Assert.Equal(new[]{3},Timers(s));
    }
    [Fact]
    public void PhysicalEdgesAreConsumedOnlyOnAdmittedTicksNeverSynthesizedOnThaw()
    {
        var plan=new SourceObjectPlan([new("latch",3,R19F3ObjectInputTests.Latch(),new(InputBits.LightPunch,"var(0)"))],
            [SourceObjectSpawnRule.OnRoundStart(0,"latch").WithPauseClock(new(1,0))]);
        var sim=new BattleSimulation(sourceObjects:plan);var press=InputBits.LightPunch|InputBits.Right;
        var s=Step(sim,BattleState.CreateDefault(),press);Assert.Equal(0,Assert.Single(Timers(s)));
        s=Step(sim,Pause(s,true,false),press);Assert.Equal(0,Assert.Single(Timers(s)));
        s=Step(sim,Pause(s,true,false));s=Step(sim,Pause(s,true,false),press);
        s=Step(sim,s,press);Assert.Equal(0,Assert.Single(Timers(s)));
        s=Step(sim,s);s=Step(sim,Pause(s,false,false,3),press);Assert.Equal(3,Assert.Single(Timers(s)));
        Assert.Equal(s.Frame-1,s.SourceObjects!.Instances[0].Input!.Value.LastLatchFrame);
        s=Step(sim,Pause(s,false,true),press);Assert.Equal(3,Assert.Single(Timers(s)));
    }
    [Fact]
    public void NewKofMaxNeverSpendsSourceAllowanceEvenWithAnotherFreeze()
    {
        var f=R19F3ObjectInputTests.Fighter();var roster=new FightRoster(f,f);
        var plan=new SourceObjectPlan([new("timer",3,R19F7GlobalCreationTests.Neutral(3,30))],
            [SourceObjectSpawnRule.OnRoundStart(0,"timer").WithPauseClock(new(-1,5))]);
        var sim=new BattleSimulation(roster,sourceObjects:plan);var root=BattleState.CreateDefault();
        var s=Step(sim,new(0,root.Fighters.Select(f=>f with {Power=2000}).ToArray(),root.StateVersion));
        s=Step(sim,s,InputBits.LightKick|InputBits.HeavyKick);Assert.Equal("burst",s.Fighter(0).MoveId);
        var before=s.SourceObjects!.Instances[0];Assert.Equal(1,before.StateTicks);
        s=Step(sim,Pause(s,true,true));var after=s.SourceObjects!.Instances[0];
        Assert.Equal(1,after.StateTicks);Assert.Equal(before.PauseClock,after.PauseClock);
    }
    [Fact]
    public void MixedSitesRejectMissingForgedAndForeignSnapshotBudgets()
    {
        var legacy=new {phase="RoundStart",targetDefinitionId="timer"};
        var sim=Sim(Plan([Def("timer",85)],legacy,Start("timer",2,1)));
        var s=Step(sim,BattleState.CreateDefault());Assert.Equal(new[]{0,1},Timers(s));var bytes=BattleCheckpoint.Write(s);
        Assert.Equal(6,(int)JsonNode.Parse(bytes)!["Format"]!);
        foreach(var mutate in new Action<JsonNode>[]{
            n=>n["SourceObjects"]!["Instances"]![1]!.AsObject().Remove("PauseClock"),
            n=>n["SourceObjects"]!["Instances"]![1]!["PauseClock"]!["PauseRemaining"]=3,
            n=>n["SourceObjects"]!["Instances"]![1]!["PauseClock"]!["SuperRemaining"]=-1,
            n=>n["SourceObjects"]!["Instances"]![1]!["SpawnSite"]=127,
        }){
            var doc=JsonNode.Parse(bytes)!;mutate(doc);
            Assert.ThrowsAny<ArgumentException>(()=>Step(sim,BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(doc))));
        }
    }
    [Fact]
    public void UnprovenCombatClockIsRejectedRatherThanAllowingRepeatedHits()
    {
        var body=new SourceObjectCombatProfile(1,[new(0,3,1,[new(-1,1,0,2)],[])]);
        var def=new SourceObjectDefinition("body",3,R19F7GlobalCreationTests.Neutral(3,10),combat:body);
        Assert.Contains("combat",Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([def],
            [SourceObjectSpawnRule.OnRoundStart(0,"body").WithPauseClock(new(3,7))])).Message);
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public void MixedClockDoesNotAdvanceFrozenBodyAnimationPhysicsHitstopOrContacts(bool block)
    {
        var body=new SourceObjectCombatProfile(20,[new(0,3,1,[new(-2,2,0,4)],[
            new(30,18,30,18,damage:13,hitstunFrames:6,blockstunFrames:4,guardDamage:2,
                hitstopByOutcome:new(new(2,3),new(3,4)),contactGroup:1)])],velocityX:2);
        var plan=new SourceObjectPlan([
            new("timer",3,R19F7GlobalCreationTests.Neutral(3,50)),
            new("body",4,R19F7GlobalCreationTests.Neutral(4,50),combat:body)],
            [SourceObjectSpawnRule.OnRoundStart(0,"timer").WithPauseClock(new(2,1)),
             SourceObjectSpawnRule.OnRoundStart(0,"body")]);
        var sim=new BattleSimulation(sourceObjects:plan);
        var s=new BattleState(0,[FighterState.Create(0,1000,-20,Facing.Right),FighterState.Create(1,1000,20,Facing.Left)],
            BattleState.CurrentStateVersion);
        var guard=block?InputBits.Right:InputBits.None;
        s=sim.Step(s,new(s.Frame,0,guard)).State;
        var contact=sim.Step(s,new(s.Frame,0,guard));
        Assert.Equal(block,Assert.Single(contact.ObjectContacts).Blocked);s=contact.State;
        int hp=s.Fighter(1).Health;
        var old=s.SourceObjects!.Instances.Single(i=>i.Combat.HasValue).Combat!.Value;
        Assert.True(old.HitstopRemaining>0);
        var timer=s.SourceObjects.Instances.Single(i=>i.PauseClock.HasValue);
        for(int i=0;i<2;i++) {
            s=Pause(s,true,false);
            var step=sim.Step(s,new(s.Frame,0,guard));s=step.State;Assert.Empty(step.ObjectContacts);
            Assert.Equal(hp,s.Fighter(1).Health);
            Assert.Equal(old,s.SourceObjects!.Instances.Single(i=>i.Combat.HasValue).Combat!.Value);
        }
        Assert.Equal(timer.StateTicks+2,s.SourceObjects!.Instances.Single(i=>i.PauseClock.HasValue).StateTicks);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        for(int i=0;i<8;i++) {
            var step=sim.Step(s,new(s.Frame,0,guard));s=step.State;Assert.Empty(step.ObjectContacts);
            restored=sim.Step(restored,new(restored.Frame,0,guard)).State;
            Assert.Equal(hp,s.Fighter(1).Health);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        }
    }
}
