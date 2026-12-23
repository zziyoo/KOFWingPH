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

public class R19CNativeOpeningExitTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-opening-exit",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_opening_exit_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;
        Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt"));
    [Theory][InlineData(false)][InlineData(true)]
    public void ActualOpeningTransferRunsPriorChangeAnimThenOwnStandingInTheSameTick(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.BeginNativeSourceOpening(3,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        int amber=swap?1:0,cobalt=1-amber;
        for(int i=0;i<65;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
            match.RoundInputBuffer.Sample(InputBits.None,InputBits.None);
            Assert.Equal(1,match.Advance(FixedStepScheduler.FixedStepSeconds));var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            if(i<=5){
                var ac=now.Fighter(amber).SourceNeutral!;var bc=now.Fighter(cobalt).SourceNeutral!;
                Assert.Equal(i<2?1701:0,ac.State);Assert.Equal(i<2?0:2,ac.EntryFrame);Assert.Equal(i<2?i+1:i-1,ac.Ticks);
                Assert.Equal(i<2?9901:9902,ac.Animation);Assert.Equal(i<2?i:i-2,ac.AnimationTick);
                Assert.Equal(0,bc.State);Assert.Equal(0,bc.EntryFrame);Assert.Equal(i+1,bc.Ticks);
                if(i==0){Assert.Equal(9901,bc.Animation);Assert.Equal(0,bc.AnimationTick);}
                Assert.Equal(i<5?60:59,now.RoundTimerRemainingFrames);
            }
            if(i==2){
                var snapshot=JsonNode.Parse(BattleCheckpoint.Write(now))!;
                Assert.True(snapshot["Format"]!.GetValue<long>()>=10485760000L);
                snapshot["SourceOpening"]![swap?"P2NativeExitTick":"P1NativeExitTick"]=3;
                Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString())));
            }
        }
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();Assert.Equal(65,match.CurrentBattleState!.SourceGameTimeBase);
        match.BeginNativeSourceOpening(3,2);
        var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        for(int i=0;i<6;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(replay.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(i<2?1701:0,now.Fighter(amber).SourceNeutral!.State);
            Assert.Equal(0,now.Fighter(cobalt).SourceNeutral!.State);
            Assert.All(now.Fighters,f=>Assert.Null(f.SourceLocalPaletteFx));
        }
    }
    [Fact]
    public void ExplicitStandingAnimationAndLateSourceExitAreSeparateFromTheFightControlBoundary(){
        var a=Build("late");var b=Build("explicit");
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.BeginNativeSourceOpening(3,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        for(int i=0;i<6;i++){
            var old=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
            var input=new FrameInput(i,InputBits.None,i==4?InputBits.LightPunch:InputBits.None);
            match.StepExact(1,_=>input);var s=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(sim.Step(old,input).State));
            if(i==2){
                var f=s.Fighter(1).SourceNeutral!;
                Assert.Equal(0,f.State);Assert.Equal(2,f.EntryFrame);Assert.Equal(1,f.Ticks);
                Assert.Equal(9900,f.Animation);Assert.Equal(0,f.AnimationTick);
            }
            if(i<5)Assert.Equal(1701,s.Fighter(0).SourceNeutral!.State);
            else {
                Assert.Equal(0,s.Fighter(0).SourceNeutral!.State);Assert.Equal(5,s.Fighter(0).SourceNeutral!.EntryFrame);
                Assert.Equal(9902,s.Fighter(0).SourceNeutral!.Animation);Assert.Equal(3,s.Fighter(0).SourceNeutral!.AnimationTick);
                Assert.Equal(b.Fighter.FighterId+"State410",s.Fighter(1).MoveId);Assert.Null(s.Fighter(1).SourceNeutral);
            }
        }
    }
    [Fact]
    public void ForgedExitTimeOrOwnerCannotBeAdmitted(){
        var a=Amber.Value;var b=Cobalt.Value;
        foreach(int v in new[]{-1,3601}){
            var doc=JsonNode.Parse(a.Json)!;doc["nativeRoundEntry"]!["openingExitTick"]=v;
            Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=doc.ToJsonString()},b));
        }
        var wrong=JsonNode.Parse(a.Json)!;var entry=wrong["nativeRoundEntry"]!.AsObject();entry.Remove("openingNeutral");entry["target"]=0;
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=wrong.ToJsonString()},b));
    }
}
