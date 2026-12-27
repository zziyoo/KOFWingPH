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

public class R19CNativeOpeningBranchesTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-opening-branches",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_opening_branches_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt")),NoMatch=new(()=>Build("no-match"));
    private static JsonObject BranchReceipt(BattleState state,int seat)=>JsonNode.Parse(BattleCheckpoint.Write(state))!["Fighters"]![seat]!["State"]!["SourceNeutral"]!["NativeOpeningBranchReceipt"]!.AsObject();
    [Theory][InlineData(false)][InlineData(true)]
    public void FirstEligibleSourceBranchRunsOnlyItsOwnActualTargetWithSameTickDraw(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        match.StartMatch();match.BeginNativeSourceOpening(8,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:997);
        int Initial(int seat)=>(seat==0)^swap?1701:1719;
        int Tick(int seat)=>Initial(seat)==1701?0:1;
        int Target(int seat,int choice)=>Initial(seat)==1701?(choice>=1?1733:1751):(choice>=1?1747:1767);
        void Check(int i,BattleState now,int[] choices){
            for(int seat=0;seat<2;seat++){
                var cursor=now.Fighter(seat).SourceNeutral!;int tick=Tick(seat),choice=choices[seat],target=Target(seat,choice);
                Assert.Equal(i<tick?Initial(seat):i<10?target:0,cursor.State);
                Assert.Equal(i<tick?0:i<10?tick:10,cursor.EntryFrame);
                if(i==tick){
                    Assert.Equal(1,cursor.Ticks);
                    var receipt=BranchReceipt(now,seat);Assert.Equal(Initial(seat),receipt["FromState"]!.GetValue<int>());
                    Assert.Equal(target,receipt["TargetState"]!.GetValue<int>());Assert.Equal(tick,receipt["AtFrame"]!.GetValue<int>());
                    Assert.Equal(choice>=1?0:1,receipt["Index"]!.GetValue<int>());Assert.Equal(choice,receipt["Bank"]!["var(17)"]!.GetValue<int>());
                    int air=target switch {1751=>9901,1767=>9902,1747=>9900,1733=>choice==2?9900:9902,_=>throw new Exception("unexpected target")};
                    Assert.Equal(air,cursor.Animation);Assert.Equal(0,cursor.AnimationTick);
                }
            }
            Assert.Equal(i<10?60:59,now.RoundTimerRemainingFrames);
        }
        for(int i=0;i<70;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(4,now.SourceRandom!.Value.Draws);Assert.Equal(984943658,now.SourceRandom.Value.Seed);
            if(i<=10)Check(i,now,[0,2]);
            if(i==Tick(1)){
                // A different observed value that still selects the first
                // branch is not the actual just-committed own-bank receipt.
                var snapshot=JsonNode.Parse(BattleCheckpoint.Write(now))!;
                snapshot["Fighters"]![1]!["State"]!["SourceNeutral"]!["NativeOpeningBranchReceipt"]!["Bank"]!["var(17)"]=1;
                Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString())));
            }
            if(i==1){
                var snapshot=JsonNode.Parse(BattleCheckpoint.Write(now))!;
                Assert.True(snapshot["Format"]!.GetValue<long>()>=83886080000L);
                var neutral=snapshot["Fighters"]![1]!["State"]!["SourceNeutral"]!.AsObject();
                var receipt=neutral["NativeOpeningBranchReceipt"]!.AsObject();receipt["Index"]=1;
                Assert.Throws<ArgumentException>(()=>sim.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString())),FrameInput.Empty(now.Frame)));
                receipt["Index"]=0;receipt["Bank"]!["var(17)"]=0;
                Assert.Throws<ArgumentException>(()=>sim.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString())),FrameInput.Empty(now.Frame)));
                receipt["Bank"]!["var(17)"]=99;
                Assert.Throws<ArgumentException>(()=>sim.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString())),FrameInput.Empty(now.Frame)));
                neutral.Remove("NativeOpeningBranchReceipt");
                Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString())));
            }
        }
        match.StartNextRound();Assert.Equal(70,match.CurrentBattleState!.SourceGameTimeBase);match.BeginNativeSourceOpening(8,2);
        var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:997);
        for(int i=0;i<11;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(replay.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(8,now.SourceRandom!.Value.Draws);Check(i,now,[1,0]);
        }
    }
    [Fact]
    public void NoMatchKeepsTheActualInitialBodyAndEarlierFightDoesNotFabricateABranch(){
        var a=NoMatch.Value;var b=Cobalt.Value;var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        match.StartMatch();match.BeginNativeSourceOpening(1,0);match.StepExact(1);
        var now=match.CurrentBattleState!;Assert.Equal(1701,now.Fighter(0).SourceNeutral!.State);
        Assert.Equal(-1,BranchReceipt(now,0)["Index"]!.GetValue<int>());
        Assert.Equal(1701,BranchReceipt(now,0)["TargetState"]!.GetValue<int>());
        Assert.Equal(1719,now.Fighter(1).SourceNeutral!.State);
        match.StepExact(1);now=match.CurrentBattleState!;
        Assert.All(now.Fighters,f=>{Assert.Equal(0,f.SourceNeutral!.State);Assert.Equal(1,f.SourceNeutral.EntryFrame);});
        Assert.DoesNotContain("NativeOpeningBranchReceipt",System.Text.Encoding.UTF8.GetString(BattleCheckpoint.Write(now)));
        var longer=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        longer.StartMatch();longer.BeginNativeSourceOpening(8,2);
        var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:longer.CurrentSourceRound,sourceRandomSeed:997);
        for(int i=0;i<11;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(longer.CurrentBattleState!));longer.StepExact(1);var frame=longer.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(frame),BattleCheckpoint.Write(replay.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(i<10?1701:0,frame.Fighter(0).SourceNeutral!.State);
            if(i<10)Assert.Equal(-1,BranchReceipt(frame,0)["Index"]!.GetValue<int>());
            if(i==2){Assert.Equal(9902,frame.Fighter(0).SourceNeutral!.Animation);Assert.Equal(0,frame.Fighter(0).SourceNeutral!.AnimationTick);}
        }
    }
    [Fact]
    public void SourceBranchesRequireTheirEntireLiteralOwnedTableAndExactClock(){
        var a=Amber.Value;var b=Cobalt.Value;
        var wire=JsonNode.Parse(a.Json)!;wire["nativeRoundEntry"]!["openingBranches"]!["rows"]![0]!["target"]=9996;
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=wire.ToJsonString()},b));
        wire=JsonNode.Parse(a.Json)!;wire["nativeRoundEntry"]!["openingBranches"]!["tick"]=1;
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=wire.ToJsonString()},b));
        wire=JsonNode.Parse(a.Json)!;wire["nativeRoundEntry"]!["openingExitTick"]=0;
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=wire.ToJsonString()},b));
    }
}
