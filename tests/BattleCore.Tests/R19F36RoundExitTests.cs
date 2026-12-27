using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19F31WinnerRootTests
{
    private static (FightRoster,SourceObjectPlan) ExitPlan(int duration=12)=>Load(j=> {
        j["roundExit"]=JsonSerializer.SerializeToNode(new {nominalTicks=20,maximumTicks=380,fadeTicks=4,skipAfterTicks=12});
        foreach(var rule in j["spawnRules"]!.AsArray())if(rule!["phase"]!.GetValue<string>()=="WinnerOutro")rule["winnerDuration"]=duration;
    });

    [Theory]
    [InlineData("ko",false)]
    [InlineData("ko",true)]
    [InlineData("timeout",false)]
    [InlineData("timeout",true)]
    [InlineData("draw",false)]
    [InlineData("double-ko",true)]
    [InlineData("long",false)]
    [InlineData("skip",false)]
    public void F36ActualAdjudicationFadeSkipAndFinalRoundRemainSingleCommit(string mode,bool final)
    {
        var (roster,plan)=ExitPlan(mode=="long"?300:12);
        var rules=new MatchRules(roundsToWin:final?1:2,maxRounds:final?1:5);
        bool timed=mode is "timeout" or "draw";bool doubleKo=mode=="double-ko";
        var events=new List<BattleEventType>();
        var match=new MatchSession(rules,(_,_)=>roster,_=>new BattleState(0,[
            FighterState.Create(0,100,-24,Facing.Right) with{Health=doubleKo?10:100},
            FighterState.Create(1,100,24,Facing.Left) with{Health=mode=="draw"?100:timed?50:10}],30,
            roundTimerRemainingFrames:timed?4:null),roundEndOutro:true,sourceObjectsForRoster:_=>plan,
            eventsCommitted:e=>events.Add(e.RoundEvent.Type));
        match.StartMatch();var replay=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan,sourceMatch:new(1,0,0,rules.RoundsToWin,rules.MaxRounds));
        BattleState? restored=null;bool projected=false,sawFade=false;int start=-1;
        for(int t=0;match.State.IsRoundLive && t<450;t++) {
            var before=match.CurrentBattleState!;
            bool skip=mode=="skip" && before.RoundOutro.SourceExit?.ActiveTicks==13;
            var input=new FrameInput(t,skip?InputBits.Taunt:!timed && t==5?InputBits.LightPunch:0,doubleKo && t==5?InputBits.LightPunch:0);
            match.StepExact(1,_=>input);var after=match.CurrentBattleState!;
            if(restored is not null){restored=replay.Step(restored,input).State;Assert.Equal(BattleCheckpoint.Write(after),BattleCheckpoint.Write(restored));}
            if(after.RoundOutro.SourceExit is {} clock) {
                if(start<0){start=after.RoundOutro.StartFrame;restored=BattleCheckpoint.Read(BattleCheckpoint.Write(after));}
                projected|=clock.MatchOver;sawFade|=clock.FadeTick.HasValue;
                Assert.Equal(0,events.Count(e=>e==BattleEventType.RoundEnded));
            }
        }
        var ended=match.CurrentBattleState!;
        Assert.True(ended.Round.IsFinished);Assert.True(sawFade);Assert.Equal(1,events.Count(e=>e==BattleEventType.RoundEnded));
        Assert.Equal(final,projected);Assert.Empty(ended.SourceObjects!.Instances);
        if(mode=="long")Assert.True(ended.Frame-start>300);
        if(mode=="skip")Assert.True(ended.Frame-start<30);
        if(timed)Assert.Equal(1,events.Count(e=>e==BattleEventType.TimeOver));
        var frozen=replay.Step(ended,FrameInput.Empty(ended.Frame)).State;Assert.Equal(ended.Round,frozen.Round);
        if(!final){match.StartNextRound();Assert.Null(match.CurrentBattleState!.SourceObjects);}
        match.RestartMatch();Assert.Null(match.CurrentBattleState!.SourceObjects);Assert.Equal(0,match.State.P1Wins);
    }

    [Fact]
    public void F36TrainingDoesNotAcquireTheOptionalRoundExitClock()
    {
        var (roster,plan)=ExitPlan();
        var simulation=new BattleSimulation(roster,training:new TrainingRules(),playRoundEndOutro:true,sourceObjects:plan);
        var state=new BattleState(0,[FighterState.Create(0,100,-24,Facing.Right),FighterState.Create(1,100,24,Facing.Left) with{Health=0}],30);
        for(int t=0;t<60;t++){state=simulation.Step(state,FrameInput.Empty(state.Frame)).State;Assert.Null(state.RoundOutro.SourceExit);}
    }
}

public sealed class R19F36ExitClockTests
{
    [Fact]
    public void ExtendedPositiveAirPreservesItsActualTimelineOnlyWithExplicitPhaseAdmission()
    {
        Assert.Throws<ArgumentException>(()=>new SourceWinnerRootBranch(0,"long",700,900,201,[0,200],true));
        var root=new SourceWinnerRootBranch(0,"long",700,900,201,[0,200],true,extended:true);
        Assert.Equal(1,root.ElementAt(199));Assert.Equal(2,root.ElementAt(200));
        Assert.Equal(200,root.ElementStart(2));Assert.Equal(201,root.TotalFrames);
    }
    [Fact]
    public void PerTickRoundNotOverAndRoundNotSkipHaveIndependentEffects()
    {
        var policy=new SourceRoundExitPolicy(0,80,3,0);var clock=SourceRoundExitClock.Begin(0,false);
        var held=clock.Advance(1,true,true,new(1,true,true),true,policy).Clock;
        Assert.Null(held.FadeTick);
        // A stale flag does not reassert itself; release before a new skip edge.
        var release=held.Advance(2,true,false,new(2,true,false),false,policy).Clock;
        var skipped=release.Advance(3,true,false,new(3,true,false),true,policy).Clock;
        Assert.Equal(SourceRoundExitCause.ButtonSkip,skipped.Cause);Assert.Equal(0,skipped.FadeTick);
        var after=skipped.Advance(4,true,false,new(4,true,true),true,policy).Clock;
        Assert.Equal(1,after.FadeTick);
        var ordinary=clock.Advance(1,true,true,new(0,true,true),false,policy).Clock;
        Assert.Equal(SourceRoundExitCause.ContentComplete,ordinary.Cause);
    }

    [Fact]
    public void PermanentAssertionAndPermanentFreezeHaveSeparateFiniteProtection()
    {
        var policy=new SourceRoundExitPolicy(0,20,3,-1);var clock=SourceRoundExitClock.Begin(0,false);
        bool finished=false;
        for(int t=1;t<23 && !finished;t++) {
            var step=clock.Advance(t,true,true,new(t,true,true),false,policy);clock=step.Clock;finished=step.Finished;
        }
        Assert.True(finished);Assert.Null(clock.FadeTick);
        clock=SourceRoundExitClock.Begin(0,false);
        Assert.False(clock.Advance(239,false,false,null,false,policy).Finished);
        Assert.True(clock.Advance(240,false,false,null,false,policy).Finished);
        Assert.Equal(0,clock.ActiveTicks);
    }

    [Theory]
    [InlineData(0,0,2,5,RoundOutcome.P1Win,false)]
    [InlineData(1,0,2,5,RoundOutcome.P1Win,true)]
    [InlineData(0,0,1,1,RoundOutcome.Draw,true)]
    public void MatchOverProjectsTheCommittedResultWithoutRecordingAWinner(int p1,int p2,int needed,int max,RoundOutcome result,bool expected)
    {
        var context=new SourceMatchContext(p1+p2+1,p1,p2,needed,max);
        Assert.Equal(expected,context.WillEnd(result));Assert.Equal(p1,context.P1Wins);
    }
}
