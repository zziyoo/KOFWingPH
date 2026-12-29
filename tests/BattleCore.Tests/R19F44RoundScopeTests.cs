using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using System.Text.Json;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F44C1ObjectHitStatesTests;
using static NewKOF.BattleCore.Tests.R19F44C2TargetRelationsTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F44RoundScopeTests
{
    [Theory] [InlineData(0)] [InlineData(1)]
    public void SourceCommandSamplingCannotDropHeldTargetsOrRoundGeneration(int seat)
    {
        var scope=new SourceRootScope(seat,["var(0)"],[new(0,false,"var(0)",JsonSerializer.SerializeToElement(E("rootedge","A",N(3))),JsonSerializer.SerializeToElement(N(1)))],[]);
        var sim=R19F44C1ObjectHitStatesTests.Game(Plan(1-seat,exit:false,scopes:[scope]));var s=Start(seat) with {SourceTargetRoundSerial=7};
        for(int t=0;t<60;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0)).State;
        var obj=Assert.Single(s.SourceObjects!.Instances);Assert.Equal(69,obj.Combat!.Value.Health);Assert.Equal("H",obj.Execution.MoveType);
        Assert.Single(Rows(s));Assert.Equal(7,s.SourceTargetRoundSerial);Assert.Equal(7,SourceTargetRelations.Identity(s,1-seat,1).RoundSerial);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void OpeningSamplesKeepCompleteEmptyDomainBeforeRealFight(int seat)
    {
        var sim=R19F44C1ObjectHitStatesTests.Game();var initial=Start(seat) with {SourceTargetRoundSerial=9};
        var battle=new BattleSession(initialState:initial,simulation:sim);var input=new InputBuffer();
        battle.Scheduler.Pause();battle.PrimeOpeningInputs([new(0,0,0),new(1,0,0)],input);
        battle.StepExact(4,inputProvider:t=>new(t,seat==0&&t==2?InputBits.LightPunch:0,seat==1&&t==2?InputBits.LightPunch:0));
        var after=battle.CurrentState;Assert.Equal(989,after.Fighter(1-seat).Health);Assert.Single(Rows(after));Assert.Equal(9,after.SourceTargetRoundSerial);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void RealMatchRestartMustNotRebindSavedObjectIdentity(int seat)
    {
        var f=Fighter();var match=new MatchSession(new(enableTimeout:false),(_,_)=>new(f,f),
            initialStateFactory:_=>Start(seat),stageFactory:_=>new(-640,640,0,1),sourceObjectsForRoster:_=>Plan(1-seat));
        match.StartMatch();
        match.StepExact(4,t=>new(t,seat==0&&t==2?InputBits.LightPunch:0,seat==1&&t==2?InputBits.LightPunch:0));
        var before=match.CurrentBattleState!;Assert.Equal(2,Rows(before).Length);
        var old=SourceTargetRelations.Identity(before,1-seat,1);
        match.RestartMatch();match.StepExact(1,t=>new(t,0,0));var after=match.CurrentBattleState!;
        Assert.Equal(1,Assert.Single(after.SourceObjects!.Instances).InstanceId);Assert.Empty(Rows(after));
        Assert.Null(SourceTargetRelations.Resolve(after,old));
    }
}

