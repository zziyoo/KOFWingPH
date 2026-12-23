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

public class R19CNativeOpeningRandomTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-opening-random",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_opening_random_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt"));
    [Theory][InlineData(false)][InlineData(true)]
    public void NativeOpeningDrawsUseTheSharedCursorAndTheVerySameActorBank(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        match.StartMatch();match.BeginNativeSourceOpening(8,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:997);
        Assert.Equal(0,match.CurrentBattleState!.SourceRandom!.Value.Draws);
        // Exact pinned Park-Miller/RandI observations for seed 1 in actor
        // evaluation order. The singleton range consumes the following draw.
        for(int i=0;i<70;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(4,now.SourceRandom!.Value.Draws);Assert.Equal(984943658,now.SourceRandom.Value.Seed);
            Assert.Equal(0,now.SourceObjects!.RootVariables![0]["var(17)"]);Assert.Equal(2,now.SourceObjects.RootVariables[1]["var(17)"]);
            Assert.All(now.SourceObjects.RootVariables,bank=>Assert.Equal(5,bank["var(18)"]));
            if(i==0){
                Assert.Equal(9902,now.Fighter(0).SourceNeutral!.Animation);
                Assert.Equal(9900,now.Fighter(1).SourceNeutral!.Animation);
                Assert.All(now.Fighters,f=>Assert.Equal(0,f.SourceNeutral!.AnimationTick));
            }
        }
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();Assert.Equal(70,match.CurrentBattleState!.SourceGameTimeBase);
        Assert.Equal(4,match.CurrentBattleState.SourceRandom!.Value.Draws);match.BeginNativeSourceOpening(8,2);
        var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:997);
        for(int i=0;i<11;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(replay.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(8,now.SourceRandom!.Value.Draws);Assert.Equal(1457850878,now.SourceRandom.Value.Seed);
            Assert.Equal(1,now.SourceObjects!.RootVariables![0]["var(17)"]);Assert.Equal(0,now.SourceObjects.RootVariables[1]["var(17)"]);
            if(i==0)Assert.All(now.Fighters,f=>Assert.Equal(9902,f.SourceNeutral!.Animation));
        }
    }
    [Fact]
    public void ActualOpeningControlsAreNotASeparateOrUnownedRandomProgram(){
        var a=Amber.Value;var b=Cobalt.Value;
        var stripped=JsonNode.Parse(a.Json)!;stripped["nativeRoundEntry"]!["openingNeutral"]!.AsObject().Remove("openingOwnRandom");
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=stripped.ToJsonString()},b));
        var bad=JsonNode.Parse(a.Json)!;var rows=bad["nativeRoundEntry"]!["openingNeutral"]!["program"]!["controllers"]!.AsArray();
        var values=rows[1]!["values"]!.AsObject();var draw=values["var(17)"]!.DeepClone();values.Remove("var(17)");values["var(60)"]=draw;
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=bad.ToJsonString()},b));
        var wrongOwner=JsonNode.Parse(a.Json)!;var entry=wrongOwner["nativeRoundEntry"]!.AsObject();
        var successor=entry["openingSuccessor"]!.AsObject();successor["openingOwnRandom"]=true;
        successor["program"]!["controllers"]!.AsArray().Insert(1,entry["openingNeutral"]!["program"]!["controllers"]![1]!.DeepClone());
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=wrongOwner.ToJsonString()},b));
        // No explicit replay seed is supplied in ordinary actual match
        // construction. The new native opening consumer must require the
        // same entropy-backed birth stream as existing source actions.
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var normal=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        normal.StartMatch();Assert.Equal(0,normal.CurrentBattleState!.SourceRandom!.Value.Draws);
        normal.BeginNativeSourceOpening(8,2);normal.StepExact(1);
        Assert.Equal(4,normal.CurrentBattleState!.SourceRandom!.Value.Draws);
        Assert.All(normal.CurrentBattleState.SourceObjects!.RootVariables!,bank=>Assert.InRange(bank["var(17)"],0,2));
    }
}
