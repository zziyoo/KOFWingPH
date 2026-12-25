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

public class R19CNativeOpeningSuccessorTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-opening-successor",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_opening_successor_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;
        Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt"));
    [Theory][InlineData(false)][InlineData(true)]
    public void ActualPositiveSuccessorsExecuteBothActorsTimeZeroBeforeOneDraw(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.BeginNativeSourceOpening(8,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        int amber=swap?1:0,cobalt=1-amber;
        void Examine(int i,BattleState now){
            var ac=now.Fighter(amber).SourceNeutral!;var bc=now.Fighter(cobalt).SourceNeutral!;
            Assert.Equal(i<2?1701:i<10?1733:0,ac.State);Assert.Equal(i<2?0:i<10?2:10,ac.EntryFrame);
            Assert.Equal(i<6?1719:i<10?1747:0,bc.State);Assert.Equal(i<6?0:i<10?6:10,bc.EntryFrame);
            if(i==2){Assert.Equal(1,ac.Ticks);Assert.Equal(9902,ac.Animation);Assert.Equal(0,ac.AnimationTick);}
            if(i==3){Assert.Equal(2,ac.Ticks);Assert.Equal(9901,ac.Animation);Assert.Equal(0,ac.AnimationTick);}
            if(i==6){Assert.Equal(1,bc.Ticks);Assert.Equal(9900,bc.Animation);Assert.Equal(0,bc.AnimationTick);}
            if(i==7){Assert.Equal(2,bc.Ticks);Assert.Equal(9901,bc.Animation);Assert.Equal(0,bc.AnimationTick);}
            Assert.Equal(i<10?60:59,now.RoundTimerRemainingFrames);
        }
        for(int i=0;i<70;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            if(i<=10)Examine(i,now);
            if(i==6){
                var snapshot=JsonNode.Parse(BattleCheckpoint.Write(now))!;Assert.True(snapshot["Format"]!.GetValue<long>()>=41943040000L);
                var neutral=snapshot["Fighters"]![cobalt]!["State"]!["SourceNeutral"]!.AsObject();
                var receipt=neutral["NativeOpeningExitReceipt"]!.AsObject();
                Assert.Equal(1719,receipt["FromState"]!.GetValue<int>());Assert.Equal(6,receipt["AtFrame"]!.GetValue<int>());
                Assert.Equal(9902,receipt["Animation"]!.GetValue<int>());Assert.Equal(4,receipt["ControlTick"]!.GetValue<int>());
                receipt["ControlTick"]=3;
                var forged=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString()));
                Assert.Throws<ArgumentException>(()=>sim.Step(forged,FrameInput.Empty(forged.Frame)));
                neutral.Remove("NativeOpeningExitReceipt");
                Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString())));
            }
        }
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();Assert.Equal(70,match.CurrentBattleState!.SourceGameTimeBase);match.BeginNativeSourceOpening(8,2);
        var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        for(int i=0;i<11;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(replay.Step(prior,FrameInput.Empty(i)).State));Examine(i,now);
        }
    }
    [Fact]
    public void SourceSuccessorRequiresTheActualExitAndItsOwnDistinctState(){
        var a=Amber.Value;var b=Cobalt.Value;
        var missing=JsonNode.Parse(a.Json)!;missing["nativeRoundEntry"]!.AsObject().Remove("openingExitTick");
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=missing.ToJsonString()},b));
        var repeated=JsonNode.Parse(a.Json)!;var doc=repeated["nativeRoundEntry"]!.AsObject();doc["openingSuccessor"]=doc["openingNeutral"]!.DeepClone();
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=repeated.ToJsonString()},b));
        var roster=new FightRoster(a.Fighter,b.Fighter);var earlier=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>earlier);
        match.StartMatch();match.BeginNativeSourceOpening(1,1);match.StepExact(3);
        Assert.All(match.CurrentBattleState!.Fighters,f=>{Assert.Equal(0,f.SourceNeutral!.State);Assert.Equal(2,f.SourceNeutral.EntryFrame);});
    }
}
