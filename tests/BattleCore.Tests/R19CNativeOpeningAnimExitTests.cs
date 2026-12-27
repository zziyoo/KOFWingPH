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

public class R19CNativeOpeningAnimExitTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-opening-anim-exit",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_opening_anim_exit_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;
        Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt"));
    [Theory][InlineData(false)][InlineData(true)]
    public void ActualAnimationEndFollowsThePreviousChangeAnimAndBothNativeClocks(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.BeginNativeSourceOpening(8,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        int amber=swap?1:0,cobalt=1-amber;
        for(int i=0;i<70;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
            match.RoundInputBuffer.Sample(InputBits.None,InputBits.None);
            Assert.Equal(1,match.Advance(FixedStepScheduler.FixedStepSeconds));var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            if(i<=10){
                var ac=now.Fighter(amber).SourceNeutral!;var bc=now.Fighter(cobalt).SourceNeutral!;
                Assert.Equal(i<6?1701:0,ac.State);Assert.Equal(i<6?0:6,ac.EntryFrame);Assert.Equal(i<6?i+1:i-5,ac.Ticks);
                Assert.Equal(i<8?1719:0,bc.State);Assert.Equal(i<8?0:8,bc.EntryFrame);Assert.Equal(i<8?i+1:i-7,bc.Ticks);
                if(i==4){Assert.Equal(9902,bc.Animation);Assert.Equal(0,bc.AnimationTick);}
                if(i==6){Assert.Equal(9902,ac.Animation);Assert.Equal(2,ac.AnimationTick);}
                if(i==8){Assert.Equal(9902,bc.Animation);Assert.Equal(2,bc.AnimationTick);}
                Assert.Equal(i<10?60:59,now.RoundTimerRemainingFrames);
            }
            if(i==6){
                var snapshot=JsonNode.Parse(BattleCheckpoint.Write(now))!;Assert.True(snapshot["Format"]!.GetValue<long>()>=20971520000L);
                var neutral=snapshot["Fighters"]![amber]!["State"]!["SourceNeutral"]!.AsObject();
                var receipt=neutral["NativeOpeningExitReceipt"]!.AsObject();
                Assert.Equal(1701,receipt["FromState"]!.GetValue<int>());Assert.Equal(6,receipt["AtFrame"]!.GetValue<int>());
                Assert.Equal(9902,receipt["Animation"]!.GetValue<int>());Assert.Equal(4,receipt["ControlTick"]!.GetValue<int>());
                receipt["ControlTick"]=3;
                var forged=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString()));
                Assert.Throws<ArgumentException>(()=>sim.Step(forged,FrameInput.Empty(forged.Frame)));
                neutral.Remove("NativeOpeningExitReceipt");
                Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString())));
            }
        }
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();Assert.Equal(70,match.CurrentBattleState!.SourceGameTimeBase);
        match.BeginNativeSourceOpening(8,2);
        var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        for(int i=0;i<11;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(replay.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(i<6?1701:0,now.Fighter(amber).SourceNeutral!.State);
            Assert.Equal(i<8?1719:0,now.Fighter(cobalt).SourceNeutral!.State);
            Assert.All(now.Fighters,f=>Assert.Null(f.SourceLocalPaletteFx));
        }
    }
    [Fact]
    public void ActualAnimationExitHonorsTheExplicitTargetHeaderAndAnEarlierFightBoundary(){
        var a=Amber.Value;var b=Build("explicit");
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        MatchSession Match(int pre,int intro){
            var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
            m.StartMatch();m.BeginNativeSourceOpening(pre,intro);return m;
        }
        var early=Match(8,2);early.StepExact(7);
        Assert.Equal(0,early.CurrentBattleState!.Fighter(1).SourceNeutral!.State);
        Assert.Equal(9900,early.CurrentBattleState.Fighter(1).SourceNeutral!.Animation);
        Assert.Equal(0,early.CurrentBattleState.Fighter(1).SourceNeutral!.AnimationTick);
        var fight=Match(3,2);fight.StepExact(6);
        Assert.All(fight.CurrentBattleState!.Fighters,f=>{Assert.Equal(0,f.SourceNeutral!.State);Assert.Equal(5,f.SourceNeutral.EntryFrame);});
        var json=JsonNode.Parse(BattleCheckpoint.Write(fight.CurrentBattleState))!;
        Assert.All(json["Fighters"]!.AsArray(),f=>Assert.Null(f!["State"]!["SourceNeutral"]!["NativeOpeningExitReceipt"]));
    }
    [Fact]
    public void ExactSourcePlanMustNotInventBothExitClocksOrAFalseOptIn(){
        var a=Amber.Value;var b=Cobalt.Value;
        var both=JsonNode.Parse(a.Json)!;both["nativeRoundEntry"]!["openingExitTick"]=2;
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=both.ToJsonString()},b));
        var no=JsonNode.Parse(a.Json)!;no["nativeRoundEntry"]!["openingExitOnAnimEnd"]=false;
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=no.ToJsonString()},b));
    }
}
