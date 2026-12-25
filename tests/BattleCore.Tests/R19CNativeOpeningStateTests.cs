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

public class R19CNativeOpeningStateTests
{
    private static SourceObjectPlanDocument Build(string variant,bool direct=false){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-opening-state",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B",direct?"tools/R19F/native_opening_host_acceptance.py":"tools/R19F/native_opening_state_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;
        Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt"));
    [Theory][InlineData(false)][InlineData(true)]
    public void ActualDifferentOpeningStatesAdvanceTheirOwnedAirAndEnterRealStandingAtFight(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.BeginNativeSourceOpening(3,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        int[] authored=swap?[1719,1701]:[1701,1719];
        for(int i=0;i<65;i++){
            var old=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
            match.RoundInputBuffer.Sample(InputBits.None,InputBits.None);
            Assert.Equal(1,match.Advance(FixedStepScheduler.FixedStepSeconds));var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(old,FrameInput.Empty(i)).State));
            for(int seat=0;seat<2;seat++){
                var f=now.Fighter(seat);var cursor=f.SourceNeutral!;
                if(i<5){
                    Assert.Equal(authored[seat],cursor.State);Assert.Equal(i+1,cursor.Ticks);
                    Assert.Equal(0,cursor.EntryFrame);Assert.Equal(60,now.RoundTimerRemainingFrames);
                    Assert.Equal(i<2?9901:9902,cursor.Animation);Assert.Equal(i<2?i:i-2,cursor.AnimationTick);
                    Assert.Empty(now.Projectiles);
                }else if(i==5){
                    Assert.Equal(0,cursor.State);Assert.Equal(1,cursor.Ticks);Assert.Equal(5,cursor.EntryFrame);
                    Assert.Equal(9902,cursor.Animation);Assert.Equal(3,cursor.AnimationTick);
                    Assert.Equal(59,now.RoundTimerRemainingFrames);
                }
            }
        }
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();Assert.Equal(65,match.CurrentBattleState!.SourceGameTimeBase);
        match.BeginNativeSourceOpening(3,2);
        var second=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        for(int i=0;i<6;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);
            var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(second.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(i<5?authored[0]:0,now.Fighter(0).SourceNeutral!.State);
            Assert.All(now.Fighters,f=>Assert.Null(f.SourceLocalPaletteFx));
        }
    }
    [Fact]
    public void SeparateOpeningWireCannotOmitItsProgramSubstituteAirOrBindItToAnotherState(){
        var a=Amber.Value;var b=Cobalt.Value;
        foreach(string defect in new[]{"program-missing","state-mismatch","geometry-mismatch","clock-missing"}){
            var doc=JsonNode.Parse(a.Json)!;var entry=doc["nativeRoundEntry"]!.AsObject();
            if(defect=="program-missing")entry.Remove("openingNeutral");
            else if(defect=="state-mismatch")entry["target"]=1799;
            else if(defect=="geometry-mismatch")entry["openingNeutral"]!["animations"]!.AsArray().First(x=>x!["animation"]!.GetValue<int>()==9901)!["total"]=5;
            else entry["openingNeutral"]!.AsObject().Remove("sourceAirClock");
            Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=doc.ToJsonString()},b));
        }
    }

    [Fact]
    public void FightBoundaryRespectsExplicitStandingAnimationAndInputArbitration(){
        var a=Amber.Value;var b=Build("explicit-standing");
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.BeginNativeSourceOpening(3,2);
        for(int i=0;i<5;i++)match.StepExact(1,_=>new FrameInput(i,i==4?InputBits.LightPunch:InputBits.None,InputBits.None));
        var prior=match.CurrentBattleState!;
        Assert.All(prior.Fighters,f=>Assert.Equal(9902,f.SourceNeutral!.Animation));
        var ctx=match.CurrentSourceRound;
        var wrong=ctx with {NativeOpeningPlan=ctx.NativeOpeningPlan! with {P1NativeOpeningState=1719}};
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster,sourceObjects:plan,sourceMatch:wrong).Step(prior,FrameInput.Empty(5)));
        var snapshot=JsonNode.Parse(BattleCheckpoint.Write(prior))!;
        Assert.True(snapshot["Format"]!.GetValue<long>()>=5242880000L);
        snapshot["SourceOpening"]!["P1NativeOpeningState"]=1719;
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString())));
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:ctx);
        match.StepExact(1);var now=match.CurrentBattleState!;
        Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(prior)),FrameInput.Empty(5)).State));
        Assert.Equal(a.Fighter.FighterId+"State410",now.Fighter(0).MoveId);
        Assert.Null(now.Fighter(0).SourceNeutral);
        var zero=now.Fighter(1).SourceNeutral!;
        Assert.Equal(0,zero.State);Assert.Equal(5,zero.EntryFrame);Assert.Equal(1,zero.Ticks);
        Assert.Equal(9900,zero.Animation);Assert.Equal(0,zero.AnimationTick);
    }
    [Fact]
    public void DirectStateZeroPeerIsNotRestartedWhenTheOtherRootFinishesItsDistinctIntro(){
        var a=Build("amber",direct:true);var b=Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.BeginNativeSourceOpening(3,2);
        var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        for(int i=0;i<6;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
            match.StepExact(1);var s=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(replay.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(0,s.Fighter(0).SourceNeutral!.State);Assert.Equal(0,s.Fighter(0).SourceNeutral!.EntryFrame);
            Assert.Equal(i+1,s.Fighter(0).SourceNeutral!.Ticks);
            Assert.Equal(i<5?1719:0,s.Fighter(1).SourceNeutral!.State);
            Assert.Equal(i<5?0:5,s.Fighter(1).SourceNeutral!.EntryFrame);
        }
    }
}
