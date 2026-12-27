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

public class R19CNativeOpeningBranchIdentityTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-opening-branch-identity",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_opening_branch_identity_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt")),Mismatch=new(()=>Build("mismatch"));
    private static JsonObject Receipt(BattleState state,int seat)=>JsonNode.Parse(BattleCheckpoint.Write(state))!["Fighters"]![seat]!["State"]!["SourceNeutral"]!["NativeOpeningBranchReceipt"]!.AsObject();
    [Theory][InlineData(false)][InlineData(true)]
    public void CaseFoldedActualPeerIdentityAndIntegerChoiceRemainDistinctAndReplayable(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        match.StartMatch();match.BeginNativeSourceOpening(8,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:997);
        void Check(int i,BattleState state,int[] choices){
            for(int seat=0;seat<2;seat++){
                bool amber=(seat==0)^swap;int tick=amber?0:1;int choice=choices[seat];
                int target=amber?(choice>=1?1733:1751):(choice>=1?1747:1767);
                var cursor=state.Fighter(seat).SourceNeutral!;
                Assert.Equal(i<tick?(amber?1701:1719):i<10?target:0,cursor.State);
                if(i==tick){
                    var receipt=Receipt(state,seat);
                    Assert.Equal(choice>=1?0:1,receipt["Index"]!.GetValue<int>());
                    Assert.Equal(choice,receipt["Bank"]!["var(17)"]!.GetValue<int>());
                    Assert.Equal(target,receipt["TargetState"]!.GetValue<int>());
                }
            }
        }
        for(int i=0;i<70;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(4,now.SourceRandom!.Value.Draws);if(i<=10)Check(i,now,[0,2]);
        }
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);match.StartNextRound();Assert.Equal(70,match.CurrentBattleState!.SourceGameTimeBase);
        match.BeginNativeSourceOpening(8,2);var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:997);
        for(int i=0;i<11;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(replay.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(8,now.SourceRandom!.Value.Draws);Check(i,now,[1,0]);
        }
    }
    [Fact]
    public void ATrueIntegerConditionAloneCannotOverrideAnActualUnmatchedPeerName(){
        var a=Cobalt.Value;var b=Mismatch.Value;var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        match.StartMatch();match.BeginNativeSourceOpening(8,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        for(int i=0;i<11;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(2,now.SourceObjects!.RootVariables![1]["var(17)"]);Assert.Equal(i<10?1751:0,now.Fighter(1).SourceNeutral!.State);
            if(i==0)Assert.Equal(1,Receipt(now,1)["Index"]!.GetValue<int>());
        }
    }
    [Fact]
    public void BranchIdentityNeedsItsOwnExactPairedNativeProvidersAndSelectors(){
        var a=Amber.Value;var b=Cobalt.Value;
        var absent=JsonNode.Parse(a.Json)!;absent["nativeRoundEntry"]!["openingBranches"]!.AsObject().Remove("identity");
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=absent.ToJsonString()},b));
        var wrong=JsonNode.Parse(a.Json)!;
        JsonObject Find(JsonNode n){
            if(n["kind"]?.GetValue<string>()=="identityeq")return n.AsObject();
            foreach(var x in n["args"]!.AsArray()){
                var found=Find(x!);if(found.Count!=0)return found;
            }
            return new JsonObject();
        }
        var expression=wrong["nativeRoundEntry"]!["openingBranches"]!["rows"]![0]!["condition"]!;
        Find(expression)["value"]="enemynear.name";
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=wrong.ToJsonString()},b));
        var noA=JsonNode.Parse(a.Json)!.AsObject();var noB=JsonNode.Parse(b.Json)!.AsObject();
        // Remove other source identity consumers so this fails for the new
        // branch proof rather than an earlier root PalFX's identity guard.
        noA.Remove("rootPaletteControllers");noB.Remove("rootPaletteControllers");noB.Remove("rootIdentity");
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=noA.ToJsonString()},b with {Json=noB.ToJsonString()}));
    }
}
