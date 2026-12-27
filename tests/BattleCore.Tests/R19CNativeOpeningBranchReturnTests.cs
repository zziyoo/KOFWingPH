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

public class R19CNativeOpeningBranchReturnTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-opening-branch-return",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_opening_branch_return_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt"));
    private static JsonObject Receipt(BattleState state,int seat)=>JsonNode.Parse(BattleCheckpoint.Write(state))!["Fighters"]![seat]!["State"]!["SourceNeutral"]!["NativeOpeningBranchReceipt"]!.AsObject();
    [Theory][InlineData(false)][InlineData(true)]
    public void ActualDestinationReturnsBeforeFightIncludingSameTickAndPostChangeAnimEnd(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        match.StartMatch();match.BeginNativeSourceOpening(8,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:997);
        void Check(int i,BattleState state,int[] choices,bool firstTeamRound){
            for(int seat=0;seat<2;seat++){
                bool amber=(seat==0)^swap;int tick=amber?0:1;int choice=choices[seat];
                int target=amber?(choice>=1?1733:1751):(choice>=1?1747:1767);
                int returned=target switch{1733=>3,1751=>0,1747=>6,1767=>3,_=>throw new Exception()};
                var cursor=state.Fighter(seat).SourceNeutral!;
                Assert.Equal(i<tick?(amber?1701:1719):i<returned?target:0,cursor.State);
                Assert.Equal(i<tick?0:i<returned?tick:returned,cursor.EntryFrame);
                Assert.Equal(i+1-cursor.EntryFrame,cursor.Ticks);
                if(i>=tick){
                    var receipt=Receipt(state,seat);
                    Assert.Equal(choice>=1?0:1,receipt["Index"]!.GetValue<int>());
                    Assert.Equal(choice,receipt["Bank"]!["var(17)"]!.GetValue<int>());
                    Assert.Equal(target,receipt["TargetState"]!.GetValue<int>());
                    var terminal=receipt["Return"];
                    if(i<returned)Assert.Null(terminal);
                    else{
                        Assert.NotNull(terminal);Assert.Equal(returned,terminal!["AtFrame"]!.GetValue<int>());
                        if(target==1747){Assert.Equal(9901,terminal["Animation"]!.GetValue<int>());Assert.Equal(4,terminal["ControlTick"]!.GetValue<int>());}
                        else{Assert.Null(terminal["Animation"]);Assert.Null(terminal["ControlTick"]);}
                        if(i==returned&&target==1751){
                            // -2 sets var(31) before 5900: firstTeamRound clears it.
                            // The unchanged standing controller needs var(31)=1 as well as AnimTime=-4.
                            Assert.Equal(firstTeamRound?0:1,state.SourceObjects!.RootVariables![seat]["var(31)"]);
                            Assert.Equal(firstTeamRound?9901:9902,cursor.Animation);Assert.Equal(0,cursor.AnimationTick);Assert.Equal(1,cursor.AirControlTick);
                        }
                        if(i==returned&&target==1747){
                            Assert.Equal(9901,cursor.Animation);Assert.Equal(2,cursor.AnimationTick);Assert.Equal(3,cursor.AirControlTick);
                        }
                    }
                }
            }
        }
        for(int i=0;i<70;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(4,now.SourceRandom!.Value.Draws);if(i<=10)Check(i,now,[0,2],true);
        }
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);match.StartNextRound();Assert.Equal(70,match.CurrentBattleState!.SourceGameTimeBase);
        match.BeginNativeSourceOpening(8,2);var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:997);
        for(int i=0;i<11;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(replay.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(8,now.SourceRandom!.Value.Draws);Check(i,now,[1,0],false);
        }
    }
    [Fact]
    public void FightBeforeAuthoredReturnDoesNotManufactureAnAnimationEndReceipt(){
        var a=Amber.Value;var b=Cobalt.Value;var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        match.StartMatch();match.BeginNativeSourceOpening(2,1);
        var replay=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:1);
        for(int frame=0;frame<6;frame++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
            match.StepExact(1);var now=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(now),BattleCheckpoint.Write(replay.Step(prior,FrameInput.Empty(frame)).State));
            var amber=now.Fighter(0).SourceNeutral!;var cobalt=now.Fighter(1).SourceNeutral!;
            Assert.Equal(0,amber.State);Assert.Equal(0,amber.EntryFrame);
            Assert.Equal(0,amber.NativeOpeningBranchReceipt!.Return!.AtFrame);
            if(frame<3){
                Assert.Equal(frame==0?1719:1747,cobalt.State);
                Assert.Null(cobalt.NativeOpeningBranchReceipt?.Return);
            }else{
                Assert.Equal(0,cobalt.State);Assert.Equal(3,cobalt.EntryFrame);
                Assert.Equal(frame-2,cobalt.Ticks);Assert.Null(cobalt.NativeOpeningBranchReceipt);
            }
        }
    }
    [Fact]
    public void ActualReturnTableIsClosedAndRestoredAnimationEndIsValidated(){
        var a=Amber.Value;var b=Cobalt.Value;
        var partial=JsonNode.Parse(a.Json)!;partial["nativeRoundEntry"]!["openingBranches"]!["returns"]!.AsArray().RemoveAt(0);
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with{Json=partial.ToJsonString()},b));
        var extra=JsonNode.Parse(b.Json)!;extra["nativeRoundEntry"]!["openingBranches"]!["returns"]![0]!["tick"]=0;
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,b with{Json=extra.ToJsonString()}));
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        match.StartMatch();match.BeginNativeSourceOpening(8,2);match.StepExact(7);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        var state=match.CurrentBattleState!;
        var wire=JsonNode.Parse(BattleCheckpoint.Write(state))!;
        wire["Fighters"]![1]!["State"]!["SourceNeutral"]!["NativeOpeningBranchReceipt"]!["Return"]!["ControlTick"]=3;
        Assert.Throws<ArgumentException>(()=>sim.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(wire.ToJsonString())),FrameInput.Empty(7)));
        var noReturn=JsonNode.Parse(BattleCheckpoint.Write(state))!;
        noReturn["Fighters"]![0]!["State"]!["SourceNeutral"]!["NativeOpeningBranchReceipt"]!.AsObject().Remove("Return");
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(noReturn.ToJsonString())));
    }
}
