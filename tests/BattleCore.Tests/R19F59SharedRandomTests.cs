using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F59SharedRandomTests
{
    static object E(string kind,string value,params object[] args)=>new {kind,value,args};
    static object N(int n)=>E("number",n.ToString());
    static object S(string n)=>E("symbol",n);
    static object R(int lo,int hi)=>E("randomrange","",N(lo),N(hi));
    static object At(int n)=>E("binary","=",S("time"),N(n));
    static object Row(string slot,object value,object? condition=null,bool ignore=false)=>new {
        kind="varset",condition=condition??N(1),persistent=1,ignoreHitPause=ignore,values=new Dictionary<string,object>{{slot,value}}};
    static object Document(object[] rows,bool helper=false,int state=678)=>new {format=1,state,animation=22,
        frameStarts=new[]{0},initialMoveType=helper?"I":"A",initialStateType="S",
        initialVariables=new Dictionary<string,int>{{"var(3)",-17},{"var(8)",0},{"var(9)",0}},
        attackOwners=Array.Empty<int>(),controllers=rows};
    static object[] Rows()=>[
        Row("var(3)",S("random"),E("group","&&",N(0),S("random"))),
        Row("var(8)",S("random")),Row("var(9)",S("random"),ignore:true)];
    static FighterDefinition Fighter(object[]? rows=null){
        var p=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(Document(rows??Rows())),0,9);
        return new("shared-source",[new("draw",[],InputBits.LightPunch)],
            [new("draw","draw",1,1,7,sourceProgram:p)]);
    }
    static BattleState Start()=>new(0,[FighterState.Create(0,1000,-100,Facing.Right),
        FighterState.Create(1,1000,100,Facing.Left)],30);
    static BattleState Step(BattleSimulation sim,BattleState s,InputBits p1=0,InputBits p2=0)=>sim.Step(s,new(s.Frame,p1,p2)).State;

    [Fact] public void PinnedSourceSequenceUsesRandDivisionAndZeroSeedTransition(){
        // Pinned public Random/Rand, not modulo-1000 and not actor/frame hashing.
        var stream=new SourceRandomFrame(SourceRandomState.Begin(1));
        Assert.Equal(new[]{0,131,755,458,532,218,47,678},Enumerable.Range(0,8).Select(_=>stream.Next()));
        Assert.Equal(8,stream.State.Draws);Assert.Equal(1457850878,stream.State.Seed);
        var zero=new SourceRandomFrame(SourceRandomState.Begin(0));
        Assert.Equal(999,zero.Next());Assert.Equal(2147483646,zero.State.Seed);
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void BothRootsConsumeOneStreamInActualControllerOrderAndRetainUntouchedValues(bool swapped){
        var f=Fighter();var sim=new BattleSimulation(new FightRoster(f,f),sourceRandomSeed:1);
        var initial=Start();
        if(swapped)initial=new(0,[initial.Fighter(0) with {PositionX=100,Facing=Facing.Left},
            initial.Fighter(1) with {PositionX=-100,Facing=Facing.Right}],30);
        var state=Step(sim,initial,InputBits.LightPunch,InputBits.LightPunch);
        Assert.Null(initial.SourceRandom);
        Assert.Equal(4,state.SourceRandom!.Value.Draws);
        Assert.Equal(new[]{0,131},new[]{state.Fighter(0).SourceAction!.Variables["var(8)"],state.Fighter(0).SourceAction!.Variables["var(9)"]});
        Assert.Equal(new[]{755,458},new[]{state.Fighter(1).SourceAction!.Variables["var(8)"],state.Fighter(1).SourceAction!.Variables["var(9)"]});
        Assert.All(state.Fighters,x=>Assert.Equal(-17,x.SourceAction!.Variables["var(3)"]));
        Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(Step(sim,initial,InputBits.LightPunch,InputBits.LightPunch)));
        state=Step(sim,state);
        Assert.Equal(8,state.SourceRandom!.Value.Draws);
        Assert.Equal(532,state.Fighter(0).SourceAction!.Variables["var(8)"]);
        Assert.Equal(47,state.Fighter(1).SourceAction!.Variables["var(8)"]);
    }

    [Theory][InlineData(0)][InlineData(-1)][InlineData(int.MinValue)][InlineData(int.MaxValue)][InlineData(997)]
    public void CheckpointsResumeInNewSimulationWithoutReseedingAndFrozenRootsDrawOnlyEligibleRows(int seed){
        var f=Fighter();var roster=new FightRoster(f,f);var sim=new BattleSimulation(roster,sourceRandomSeed:seed);
        var state=Step(sim,Start(),InputBits.LightPunch,InputBits.LightPunch);
        state=new(state.Frame,[state.Fighter(0) with {HitstopRemainingFrames=3},state.Fighter(1) with {HitstopRemainingFrames=3}],
            state.StateVersion,sourceObjects:state.SourceObjects){SourceRandom=state.SourceRandom};
        var before=state.SourceRandom!.Value;
        var paused=Step(sim,state);Assert.Equal(before.Draws+2,paused.SourceRandom!.Value.Draws);
        Assert.Equal(state.Fighter(0).SourceAction!.Variables["var(8)"],paused.Fighter(0).SourceAction!.Variables["var(8)"]);
        for(int cut=0;cut<12;cut++){
            var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            var other=new BattleSimulation(roster,sourceRandomSeed:seed==1?2:1);
            var expected=Step(sim,state);var actual=Step(other,restored);
            Assert.Equal(BattleCheckpoint.Write(expected),BattleCheckpoint.Write(actual));state=expected;
        }
        var stripped=state with {SourceRandom=null};
        Assert.Throws<ArgumentException>(()=>Step(new BattleSimulation(roster,sourceRandomSeed:seed),stripped));
    }

    [Fact] public void GroupedConditionsAndEagerIfElseVersusCondConsumeOnlyTheirActualOperands(){
        object[] rows=[
            Row("var(8)",N(23),E("group","||",N(1),S("random"))),
            Row("var(9)",E("call","ifelse",N(0),S("random"),S("random")),At(0)),
            Row("var(3)",E("call","cond",N(1),S("random"),S("random")),At(0))];
        var f=Fighter(rows);var state=Step(new(new FightRoster(f,f),sourceRandomSeed:1),Start(),InputBits.LightPunch);
        Assert.Equal(3,state.SourceRandom!.Value.Draws);
        Assert.Equal(23,state.Fighter(0).SourceAction!.Variables["var(8)"]);
        Assert.Equal(131,state.Fighter(0).SourceAction!.Variables["var(9)"]);
        Assert.Equal(755,state.Fighter(0).SourceAction!.Variables["var(3)"]);
    }

    [Fact] public void VarRandomSharesTriggerDrawsAndOrderedOverwritesAndSingletonConsumesDuringHitPause(){
        var f=Fighter([
            Row("var(3)",R(int.MinValue,int.MaxValue),E("group","&&",N(0),S("random"))),
            Row("var(8)",R(0,1000),At(0)),Row("var(9)",R(7,7),ignore:true),
            Row("var(8)",S("random"),At(0))]);
        var sim=new BattleSimulation(new FightRoster(f,f),sourceRandomSeed:1);
        var state=Step(sim,Start(),InputBits.LightPunch);
        Assert.Equal(3,state.SourceRandom!.Value.Draws);
        Assert.Equal(-17,state.Fighter(0).SourceAction!.Variables["var(3)"]);
        Assert.Equal(755,state.Fighter(0).SourceAction!.Variables["var(8)"]);
        Assert.Equal(7,state.Fighter(0).SourceAction!.Variables["var(9)"]);
        state=new(state.Frame,[state.Fighter(0) with {HitstopRemainingFrames=3},state.Fighter(1)],
            state.StateVersion,sourceObjects:state.SourceObjects){SourceRandom=state.SourceRandom};
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        var replay=new BattleSimulation(new FightRoster(f,f),sourceRandomSeed:997);
        var after=Step(sim,state);
        Assert.Equal(4,after.SourceRandom!.Value.Draws);Assert.Equal(984943658,after.SourceRandom.Value.Seed);
        Assert.Equal(755,after.Fighter(0).SourceAction!.Variables["var(8)"]);
        Assert.Equal(7,after.Fighter(0).SourceAction!.Variables["var(9)"]);
        Assert.Equal(BattleCheckpoint.Write(after),BattleCheckpoint.Write(Step(replay,restored)));
    }

    [Fact] public void VarRandomRejectsNonliteralEndpointsBeforeAnySimulationDraw(){
        foreach(var value in new[]{E("randomrange","",N(0),S("random")),E("randomrange","",N(0)),E("randomrange","other",N(0),N(1))})
            Assert.Throws<ArgumentException>(()=>Fighter([Row("var(8)",value)]));
    }

    [Fact] public void ExistingNeutralObjectsConsumeTheSameStreamAfterRoots(){
        var f=Fighter();var objectProgram=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(Document(
            [Row("var(8)",S("random"))],true)),9);
        var plan=new SourceObjectPlan([new("sampler",91,objectProgram)],
            [SourceObjectSpawnRule.OnRoundStart(0,"sampler"),SourceObjectSpawnRule.OnRoundStart(1,"sampler")]);
        var sim=new BattleSimulation(new FightRoster(f,f),sourceObjects:plan,sourceRandomSeed:1);
        var born=Step(sim,Start());Assert.Equal(0,born.SourceRandom!.Value.Draws);
        var state=Step(sim,born,InputBits.LightPunch,InputBits.LightPunch);
        Assert.Equal(6,state.SourceRandom!.Value.Draws);
        Assert.Equal(new[]{532,218},state.SourceObjects!.Instances.Select(i=>i.Execution.Variables["var(8)"]));
        Assert.Equal(new[]{0,755},state.Fighters.Select(i=>i.SourceAction!.Variables["var(8)"]));
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void PreContactActivationConsumesItsOrderedDrawsOnceWhenTheCommitReusesIt(bool useVarRandom){
        var hit=new {kind="hitdef",condition=At(1),persistent=0,ignoreHitPause=false,
            values=new Dictionary<string,object>{{"damage",useVarRandom?R(1,20):E("binary","+",E("binary","%",S("random"),N(20)),N(1))}}};
        var p=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(Document([
            Row("var(8)",S("random"),At(1)),hit,Row("var(9)",S("random"),At(1))],true)),9);
        var actor=new SourceObjectDefinition("activation",91,p,combat:new(24,
            [new(0,678,22,[new(-5,5,0,50)],[new(9,28,11,14,1,3,damage:887,hitstopFrames:0)],1)]));
        var f=Fighter();var plan=new SourceObjectPlan([actor],[SourceObjectSpawnRule.OnRoundStart(0,"activation")]);
        var sim=new BattleSimulation(new FightRoster(f,f),sourceObjects:plan,sourceRandomSeed:1);
        var state=Start();
        for(int i=0;i<3;i++)state=Step(sim,state);
        var item=Assert.Single(state.SourceObjects!.Instances);
        Assert.Equal(3,state.SourceRandom!.Value.Draws);
        Assert.Equal(0,item.Execution.Variables["var(8)"]);Assert.Equal(755,item.Execution.Variables["var(9)"]);
        Assert.Equal(useVarRandom?3:12,item.Execution.EvaluatedHitDef!.Value.Damage);
        var resumed=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        var other=new BattleSimulation(new FightRoster(f,f),sourceObjects:plan,sourceRandomSeed:997);
        for(int i=0;i<4;i++){
            state=Step(sim,state);resumed=Step(other,resumed);
            Assert.Equal(3,state.SourceRandom!.Value.Draws);
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(resumed));
        }
    }

    [Fact] public void StateTransferKeepsTheIncomingBankAndCursorAndCutsOffTheOldSuffix(){
        var change=new {kind="changestate",condition=At(0),persistent=1,ignoreHitPause=false,
            values=new Dictionary<string,object>{{"target",N(679)}}};
        var first=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(Document([
            Row("var(8)",S("random")),change,Row("var(9)",S("random"))],true)),9);
        var next=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(Document([
            Row("var(9)",S("random"),At(0)),Row("var(3)",S("random"),At(0))],true,679)),9);
        var actor=new SourceObjectDefinition("transfer",91,first,persistentLifetime:true,
            header:new("S","I","N"),states:[new(next,new("S","I","N"))]);
        var f=Fighter();var plan=new SourceObjectPlan([actor],[SourceObjectSpawnRule.OnRoundStart(0,"transfer")]);
        var sim=new BattleSimulation(new FightRoster(f,f),sourceObjects:plan,sourceRandomSeed:1);
        var state=Step(sim,Step(sim,Start()));var item=Assert.Single(state.SourceObjects!.Instances);
        Assert.Equal(679,item.StateNumber);Assert.Equal(1,item.StateTicks);Assert.Equal(3,state.SourceRandom!.Value.Draws);
        Assert.Equal(new[]{0,131,755},new[]{item.Execution.Variables["var(8)"],item.Execution.Variables["var(9)"],item.Execution.Variables["var(3)"]});
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        var replay=new BattleSimulation(new FightRoster(f,f),sourceObjects:plan,sourceRandomSeed:997);
        Assert.Equal(BattleCheckpoint.Write(Step(sim,state)),BattleCheckpoint.Write(Step(replay,restored)));
    }

    [Fact] public void MatchRoundBoundaryCarriesTheCommittedStreamAndRestartUsesANewBirth(){
        var f=Fighter();var roster=new FightRoster(f,f);
        var match=new MatchSession(new(roundsToWin:2,maxRounds:3,roundTimeSeconds:1),(_,_)=>roster,sourceRandomSeed:1);
        match.StartMatch();Assert.Equal(SourceRandomState.Begin(1),match.CurrentBattleState!.SourceRandom);
        match.StepExact(1,inputProvider:frame=>new(frame,InputBits.LightPunch,InputBits.LightPunch));
        match.StepExact(80);var last=match.CurrentBattleState!.SourceRandom;
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);Assert.True(last!.Value.Draws>0);
        match.StartNextRound();Assert.Equal(last,match.CurrentBattleState!.SourceRandom);
        match.RestartMatch();Assert.Equal(SourceRandomState.Begin(1),match.CurrentBattleState!.SourceRandom);
    }

    [Fact] public void LegacyCheckpointsKeepTheirBytesAndRandomEnvelopesRejectMissingData(){
        var s=Start();var old=BattleCheckpoint.Write(s);Assert.DoesNotContain("SourceRandom",Encoding.UTF8.GetString(old));
        Assert.Equal(old,BattleCheckpoint.Write(BattleCheckpoint.Read(old)));
        var active=JsonNode.Parse(BattleCheckpoint.Write(s with {SourceRandom=SourceRandomState.Begin(7)}))!;
        active.AsObject().Remove("SourceRandom");
        Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(Encoding.UTF8.GetBytes(active.ToJsonString())));
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(s with {SourceRandom=new(7,8,0)}));
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(s with {SourceRandom=new(1,1457850879,8)}));
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(s with {SourceRandom=new(1,1457850878,7)}));
    }
}
