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

public class R19CNativeStandingTurnTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-standing-turn",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_standing_turn_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        var report=JsonNode.Parse(Read("import-report.json"))!;
        Assert.Empty(report["gaps"]!.AsArray());Assert.False(report["releaseAccepted"]!.GetValue<bool>());
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt")),TurnsOnly=new(()=>Build("turns-only")),BranchAmber=new(()=>Build("branch-amber")),BranchCobalt=new(()=>Build("branch-cobalt"));

    static BattleState FaceAway(BattleState initial,bool equalX=false){
        var f=initial.Fighters.Select((p,seat)=>p with {Facing=seat==0?Facing.Left:Facing.Right,PositionX=equalX?0:p.PositionX}).ToArray();
        return new BattleState(initial.Frame,f,initial.StateVersion,initial.Round,initial.Projectiles,initial.NextProjectileId,
            initial.RoundTimerRemainingFrames,initial.PendingThrow,initial.ScriptedPause,initial.ThrowLock,initial.SuperPause,initial.RoundOutro,initial.SourceObjects){
                SourceOpening=initial.SourceOpening,SourceGameTimeBase=initial.SourceGameTimeBase,SourceRandom=initial.SourceRandom,
                TargetAcquisitions=initial.TargetAcquisitions,SourceTargets=initial.SourceTargets,SourceTargetedBy=initial.SourceTargetedBy,
                SourceTargetRoundSerial=initial.SourceTargetRoundSerial,SourceTargetSelection=initial.SourceTargetSelection};
    }

    [Fact]
    public void ModeGuardAndEqualPositionCannotInventAnExplicitTurn(){
        var a=TurnsOnly.Value;var b=Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.BeginNativeSourceOpening(4,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        foreach(bool equal in new[]{false,true}){
            var state=FaceAway(match.CurrentBattleState!,equal);
            for(int i=0;i<6;i++){
                state=sim.Step(state,FrameInput.Empty(i)).State;
                Assert.Equal(Facing.Left,state.Fighter(0).Facing); // Turns-only guard, actual match is Single.
                Assert.Equal(equal||i==0?Facing.Right:Facing.Left,state.Fighter(1).Facing);
            }
        }
    }

    [Fact]
    public void AuthoredBranchReturnRunsItsStandingTurnOnlyAfterActuallyEnteringStateZero(){
        var a=BranchAmber.Value;var b=BranchCobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        match.StartMatch();match.BeginNativeSourceOpening(8,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:997);
        var state=FaceAway(match.CurrentBattleState!);
        for(int i=0;i<11;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(state));state=sim.Step(state,FrameInput.Empty(i)).State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            Assert.Equal(0,state.Fighter(0).SourceNeutral!.State);
            Assert.Equal(0,state.Fighter(0).SourceNeutral!.NativeOpeningBranchReceipt!.Return!.AtFrame);
            Assert.Equal(i==0?Facing.Left:Facing.Right,state.Fighter(0).Facing);
            Assert.Equal(i==0?1719:i<6?1747:0,state.Fighter(1).SourceNeutral!.State);
            Assert.Equal(i<6?Facing.Right:Facing.Left,state.Fighter(1).Facing);
            if(i>=6)Assert.Equal(6,state.Fighter(1).SourceNeutral!.NativeOpeningBranchReceipt!.Return!.AtFrame);
        }
    }

    [Fact]
    public void RootTurnDescriptorCannotBorrowTheImmediatelyPlayableLegacyHost(){
        var a=Amber.Value;var b=Cobalt.Value;
        var wireA=JsonNode.Parse(a.Json)!;var wireB=JsonNode.Parse(b.Json)!;
        wireA["nativeRoundEntry"]!.AsObject().Remove("openingHost");
        wireB["nativeRoundEntry"]!.AsObject().Remove("openingHost");
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=wireA.ToJsonString()},b with {Json=wireB.ToJsonString()}));
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void NativeStateZeroTurnUsesCommittedOwnBankAndActualFacingBeforeFight(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.BeginNativeSourceOpening(4,2);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        var state=FaceAway(match.CurrentBattleState!);var original=state;
        for(int i=0;i<7;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            state=sim.Step(state,FrameInput.Empty(i)).State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            Assert.All(state.Fighters,p=>Assert.Equal(0,p.SourceNeutral!.State));
            for(int seat=0;seat<2;seat++){
                var f=state.Fighter(seat);
                Assert.Equal(i==0?0:1,state.SourceObjects!.RootVariables![seat]["var(31)"]);
                Assert.Equal(i==0?(seat==0?Facing.Left:Facing.Right):(seat==0?Facing.Right:Facing.Left),f.Facing);
                Assert.Equal(original.Fighter(seat).PositionX,f.PositionX);
                Assert.Equal(original.Fighter(seat).PositionY,f.PositionY);
            }
            Assert.Equal(i<6?60:59,state.RoundTimerRemainingFrames);
        }
    }
}
