using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19CNativeOpeningHostTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-opening-host",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_opening_host_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;
        Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt"));
    [Fact]
    public void ActualAuthoredStateZeroRoundEntryCanExecuteInTheAuthoritativeOpeningBeforeGameplay(){
        var a=Amber.Value;var b=Cobalt.Value;var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);var presented=new List<BattleState>();
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,
            framePresented:f=>presented.Add(f.StateAfter));
        match.StartMatch();match.CurrentRound!.Scheduler.Pause();
        Assert.All(match.CurrentBattleState!.Fighters,f=>Assert.NotNull(f.PendingNativeRoundAir));
        match.PrimeSourceOpeningInputs([FrameInput.Empty(0),FrameInput.Empty(1),FrameInput.Empty(2)],
            [FrameInput.Empty(3),FrameInput.Empty(4)]);
        var ready=match.CurrentBattleState!;
        Assert.Equal(5,ready.Frame);Assert.Equal(60,ready.RoundTimerRemainingFrames);
        Assert.Equal(5,presented.Count);
        Assert.All(ready.Fighters,f=>{Assert.Null(f.PendingNativeRoundAir);Assert.Equal(0,f.SourceNeutral!.State);Assert.Equal(5,f.SourceNeutral.Ticks);Assert.Null(f.MoveId);});
        Assert.NotNull(presented[0].Fighter(0).SourceLocalPaletteFx);
        Assert.NotNull(presented[0].Fighter(1).SourceLocalPaletteFx);
        Assert.Single(presented[0].SourceObjects!.Explods!.Instances);
        Assert.All(ready.Fighters,f=>Assert.Null(f.SourceLocalPaletteFx));
        Assert.Empty(ready.SourceObjects!.Explods!.Instances);
        match.StepExact(1);Assert.Equal(59,match.CurrentBattleState!.RoundTimerRemainingFrames);
        Assert.All(match.CurrentBattleState.Fighters,f=>Assert.Equal(6,f.SourceNeutral!.Ticks));
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void SchedulerCheckpointsInputBufferAndSecondRoundShareTheActualHostClock(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var presented=new List<BattleState>();
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,
            framePresented:f=>presented.Add(f.StateAfter));
        match.StartMatch();
        match.BeginNativeSourceOpening(14,4);
        match.CurrentRound!.Scheduler.Pause();
        var initial=BattleCheckpoint.Write(match.CurrentBattleState!);
        Assert.Equal(0,match.Advance(1));
        Assert.Equal(initial,BattleCheckpoint.Write(match.CurrentBattleState!));
        Assert.Empty(presented);
        Assert.Throws<ArgumentException>(()=>match.BeginNativeSourceOpening(14,4));
        var ctx=match.CurrentSourceRound;
        var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:ctx);
        var wrong=ctx with {NativeOpeningPlan=ctx.NativeOpeningPlan! with {IntroTicks=5}};
        var rejected=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:wrong);
        Assert.Throws<ArgumentException>(()=>rejected.Step(BattleCheckpoint.Read(initial),FrameInput.Empty(0)));
        var unbound=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:ctx with {NativeOpeningPlan=null});
        Assert.Throws<ArgumentException>(()=>unbound.Step(BattleCheckpoint.Read(initial),FrameInput.Empty(0)));
        int restored=0;
        for(int i=0;i<78;i++){
            var prior=match.CurrentBattleState!;
            var input=new FrameInput(i,i==17?InputBits.LightPunch:InputBits.None,i==1?InputBits.HeavyPunch:InputBits.None);
            match.StepExact(1,_=>input);var now=match.CurrentBattleState!;
            if(i%3==0 || i is 17 or 18){
                var read=BattleCheckpoint.Read(BattleCheckpoint.Write(prior));
                Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(replay.Step(read,input).State));restored++;
                Assert.Throws<ArgumentException>(()=>replay.Step(read with {SourceOpening=null},input));
            }
            Assert.True(now.SourceOpening!.NativeRootExecution);
            if(i<18){
                Assert.Equal(60,now.RoundTimerRemainingFrames);
                Assert.All(now.Fighters,f=>{Assert.Equal(i+1,f.SourceNeutral!.Ticks);Assert.Null(f.MoveId);});
            }
            if(i==18){
                Assert.Equal(59,now.RoundTimerRemainingFrames);
                Assert.Equal(a.Fighter.FighterId+"State410",now.Fighter(0).MoveId);
                Assert.Null(now.Fighter(1).MoveId);
                Assert.Equal(19,now.Fighter(1).SourceNeutral!.Ticks);
            }
        }
        Assert.Equal(78,presented.Count);Assert.Equal(27,restored);
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();Assert.Equal(78,match.CurrentBattleState!.SourceGameTimeBase);
        Assert.Null(match.CurrentSourceRound.NativeOpeningPlan);
        match.BeginNativeSourceOpening(3,2);
        var nextReplay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        for(int i=0;i<6;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
            match.StepExact(1);var next=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(nextReplay.Step(prior,FrameInput.Empty(i)).State));
            Assert.All(next.Fighters,f=>Assert.Null(f.SourceLocalPaletteFx));
            if(i<5)Assert.Equal(60,next.RoundTimerRemainingFrames);
            if(i==0)Assert.Single(next.SourceObjects!.Explods!.Instances);
        }
        Assert.Equal(59,match.CurrentBattleState!.RoundTimerRemainingFrames);
    }
    [Fact]
    public void MissingOrInvalidHostCannotSilentlyRunAndLegacyCtrlOneRemainsUnchanged(){
        var a=Amber.Value;var b=Cobalt.Value;
        MatchSession Match(SourceObjectPlanDocument one,SourceObjectPlanDocument two){
            var roster=new FightRoster(one.Fighter,two.Fighter);var plan=SourceObjectPlanLoader.Load(one,two)!.ForRoster(roster);
            var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
            m.StartMatch();return m;
        }
        var invalid=Match(a,b);var before=BattleCheckpoint.Write(invalid.CurrentBattleState!);
        Assert.Throws<ArgumentException>(()=>invalid.BeginNativeSourceOpening(0,4));
        Assert.Equal(before,BattleCheckpoint.Write(invalid.CurrentBattleState!));
        invalid.BeginNativeSourceOpening(1,0);invalid.StepExact(1);
        Assert.Equal(60,invalid.CurrentBattleState!.RoundTimerRemainingFrames);
        var noHost=Match(a,b);var ex=Record.Exception(()=>noHost.StepExact(1));
        Assert.NotNull(ex);Assert.Contains("host schedule",ex.ToString());Assert.Equal(0,noHost.CurrentBattleState!.Frame);
        foreach(string marker in new[]{"false","1","null"}){
            var wire=JsonNode.Parse(a.Json)!;wire["nativeRoundEntry"]!["openingHost"]=JsonNode.Parse(marker);
            Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=wire.ToJsonString()},b));
        }
        var oldA=Build("legacy-amber");var oldB=Build("legacy-cobalt");
        var old=Match(oldA,oldB);Assert.Throws<ArgumentException>(()=>old.BeginNativeSourceOpening(3,2));
        old.StepExact(1);Assert.Equal(59,old.CurrentBattleState!.RoundTimerRemainingFrames);
        Assert.Null(old.CurrentBattleState.SourceOpening);
        Assert.All(old.CurrentBattleState.Fighters,f=>Assert.Equal(1,f.SourceNeutral!.Ticks));
        var mixed=Match(a,oldB);Assert.Throws<ArgumentException>(()=>mixed.BeginNativeSourceOpening(3,2));
        Assert.Equal(0,mixed.CurrentBattleState!.Frame);
    }
}
