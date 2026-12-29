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

public class R19CNativeNeutralAfterImageTests
{
    private static (SourceObjectPlanDocument Doc,string FighterJson,string BindingJson) Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-neutral-afterimage",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_neutral_afterimage_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;
        Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        if(variant=="valid") Assert.Equal("afterimage-time-one-default-zero-draw",Assert.Single(report["rootNeutralCoverage"]!["provedPresentationNoOp"]!.AsArray())!["kind"]!.GetValue<string>());
        string fighter=Read("fighter.json");
        return(new(FighterDataLoader.Load(fighter),Read("source-object-plan.json"),variant),fighter,Read("visual/binding.json"));
    }
    [Fact]
    public void BothNativeRootsRepeatNeutralEntryAndTwoRoundCheckpointWithExactNoDrawProjection(){
        var control=Build("control");var actual=Build("valid");
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(control.FighterJson),JsonNode.Parse(actual.FighterJson)));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(control.BindingJson),JsonNode.Parse(actual.BindingJson)));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(control.Doc.Json),JsonNode.Parse(actual.Doc.Json)));
        MatchSession Match(SourceObjectPlanDocument d){
            var roster=new FightRoster(d.Fighter,d.Fighter);var plan=SourceObjectPlanLoader.Load(d,d)!.ForRoster(roster);
            var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:17);
            m.StartMatch();return m;
        }
        var baseline=Match(control.Doc);var candidate=Match(actual.Doc);
        var roster=new FightRoster(actual.Doc.Fighter,actual.Doc.Fighter);var plan=SourceObjectPlanLoader.Load(actual.Doc,actual.Doc)!.ForRoster(roster);
        int[] acted=new int[2],returned=new int[2];int restored=0;
        for(int round=1;round<=2;round++){
            if(round==2){baseline.StartNextRound();candidate.StartNextRound();}
            var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:candidate.CurrentSourceRound,sourceRandomSeed:17);
            for(int i=0;i<60;i++){
                var before=candidate.CurrentBattleState!;
                var one=i is 3 or 23 or 43?InputBits.LightPunch:InputBits.None;
                var two=i is 5 or 25 or 45?InputBits.HeavyPunch:InputBits.None;
                var input=new FrameInput(i,one,two);baseline.StepExact(1,_=>input);candidate.StepExact(1,_=>input);
                var now=candidate.CurrentBattleState!;
                Assert.Equal(BattleCheckpoint.Write(baseline.CurrentBattleState!),BattleCheckpoint.Write(now));
                if(i%5==0){var loaded=BattleCheckpoint.Read(BattleCheckpoint.Write(before));Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(loaded,input).State));restored++;}
                for(int seat=0;seat<2;seat++){
                    if(before.Fighter(seat).MoveId is null && now.Fighter(seat).MoveId is not null)acted[seat]++;
                    if(before.Fighter(seat).MoveId is not null && now.Fighter(seat).SourceNeutral is not null)returned[seat]++;
                }
            }
            Assert.Equal(MatchPhase.BetweenRounds,candidate.State.Phase);
        }
        Assert.All(acted,n=>Assert.True(n>=2));Assert.All(returned,n=>Assert.True(n>=2));Assert.Equal(24,restored);
    }
}
