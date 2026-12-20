using System.Text.Json.Nodes;
using System.Diagnostics;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F54PaletteBootstrapTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Warm=new(()=>Generate("one"));
    private static readonly Lazy<SourceObjectPlanDocument> Cool=new(()=>Generate("two"));
    private static readonly Lazy<SourceObjectPlanDocument> ResetCool=new(()=>Generate("reset-two"));

    private static SourceObjectPlanDocument Generate(string variant)
    {
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/f54",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/root_palette_bootstrap_acceptance.py","--out",path,"--case",variant})info.ArgumentList.Add(arg);
        using var process=Process.Start(info)!;
        string output=process.StandardOutput.ReadToEnd(),error=process.StandardError.ReadToEnd();
        Assert.True(process.WaitForExit(90000));
        Assert.True(process.ExitCode==0,output+error);
        string result=Path.Combine(path,"generated");
        var fighter=FighterDataLoader.Load(File.ReadAllText(Path.Combine(result,"fighter.json")));
        return new(fighter,File.ReadAllText(Path.Combine(result,"source-object-plan.json")),variant);
    }
    private static BattleState Start(int? limit=null)=>new(0,[FighterState.Create(0,1000,-160,Facing.Right),
        FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion,roundTimerRemainingFrames:limit);
    private static int Mode(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat]["var(31)"];
    private static BattleState Replay(BattleSimulation sim,BattleState state,InputBits p1=0,InputBits p2=0)
    {
        var input=new FrameInput(state.Frame,p1,p2);
        var next=sim.Step(state,input).State;
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State));
        return next;
    }

    [Theory][InlineData(false,false)][InlineData(true,false)][InlineData(false,true)][InlineData(true,true)]
    public void RealOpeningHelpersWriteActualSeatPalettesThenDisappearBeforeActiveSourceMode(bool swap,bool same)
    {
        var first=swap?Cool.Value:Warm.Value;
        var second=same?first:swap?Warm.Value:Cool.Value;
        int p1=swap?7:4,p2=same?p1:swap?4:7;
        var roster=new FightRoster(first.Fighter,second.Fighter);
        var plan=SourceObjectPlanLoader.Load(first,second)!;
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster));
        var rules=new MatchRules(roundTimeSeconds:1);
        var match=new MatchSession(rules,(_,_)=>roster,initialStateFactory:r=>Start(r.RoundTimerFrames),sourceObjectsForRoster:plan.ForRoster);
        match.StartMatch();
        var initial=match.CurrentBattleState!;
        Assert.Equal(0,Mode(initial,0));Assert.Equal(0,Mode(initial,1));
        Assert.Equal(1,initial.SourceObjects!.NextInstanceId);
        Assert.Contains("opening",Assert.Throws<ArgumentException>(()=>sim.Step(initial,FrameInput.Empty(0))).Message);
        var battle=match.CurrentRound!;
        battle.Scheduler.Pause();
        battle.PrimeOpeningInputs(Enumerable.Range(0,3).Select(FrameInput.Empty).ToArray(),match.RoundInputBuffer);
        var opened=battle.CurrentState;
        Assert.Equal(60,opened.RoundTimerRemainingFrames);
        Assert.Equal(3,opened.SourceObjects!.NextInstanceId);
        Assert.Empty(opened.SourceObjects.Instances);
        Assert.All(opened.Fighters,f=>{Assert.Null(f.SourceNeutral);Assert.Equal(1000,f.Health);});
        Assert.Equal(p1,Mode(opened,0));Assert.Equal(p2,Mode(opened,1));
        var active=Replay(sim,opened);
        Assert.Equal(p1==4?9901:9902,active.Fighter(0).SourceNeutral!.Animation);
        Assert.Equal(p2==4?9901:9902,active.Fighter(1).SourceNeutral!.Animation);
        Assert.Equal(3,active.SourceObjects!.NextInstanceId);
        Assert.Equal(59,active.RoundTimerRemainingFrames);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void OpponentRealSuperPauseNeverReopensOrRewritesSelectedPaletteProvider(int seat)
    {
        var owned=Cool.Value;var rival=new FighterDefinition("Flash", [
            new CommandDefinition("Pause",[],InputBits.HeavyPunch)],
            [new MoveDefinition("Pause","Pause",4,1,2,MoveAllowedStates.GroundIdle,
                superPause:new SuperPauseDefinition(3,0))]);
        var roster=seat==0?new FightRoster(owned.Fighter,rival):new FightRoster(rival,owned.Fighter);
        var plan=(seat==0?SourceObjectPlanLoader.Load(owned,null):SourceObjectPlanLoader.Load(null,owned))!;
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster));
        var battle=new BattleSession(initialState:Start(),simulation:sim);
        battle.Scheduler.Pause();
        battle.PrimeOpeningInputs([FrameInput.Empty(0)],new InputBuffer());
        var state=battle.CurrentState;
        Assert.Equal(7,Mode(state,seat));Assert.Empty(state.SourceObjects!.RootVariables![1-seat]);
        var frozen=Replay(sim,state,seat==1?InputBits.HeavyPunch:0,seat==0?InputBits.HeavyPunch:0);
        Assert.True(frozen.SuperPause.IsActive);
        for(int t=0;t<5;t++){
            Assert.Equal(7,Mode(frozen,seat));
            Assert.Equal(2,frozen.SourceObjects!.NextInstanceId);
            frozen=Replay(sim,frozen);
        }
        Assert.Equal(9902,frozen.Fighter(seat).SourceNeutral!.Animation);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void OnlyTheResettableSeatCreatesAnotherPaletteHelperInTheNextRealOpening(int retainedSeat)
    {
        var first=retainedSeat==0?Warm.Value:ResetCool.Value;
        var second=retainedSeat==1?Warm.Value:ResetCool.Value;
        var roster=new FightRoster(first.Fighter,second.Fighter);
        var plan=SourceObjectPlanLoader.Load(first,second)!;
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,
            initialStateFactory:r=>Start(r.RoundTimerFrames),sourceObjectsForRoster:plan.ForRoster);
        match.StartMatch();
        var firstRound=match.CurrentRound!;
        firstRound.Scheduler.Pause();
        firstRound.PrimeOpeningInputs([FrameInput.Empty(0)],match.RoundInputBuffer);
        Assert.Equal(3,firstRound.CurrentState.SourceObjects!.NextInstanceId);
        firstRound.Scheduler.Resume();
        match.StepExact(60);
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();
        var next=match.CurrentRound!;
        Assert.Equal(4,Mode(next.CurrentState,retainedSeat));
        Assert.Equal(0,Mode(next.CurrentState,1-retainedSeat));
        Assert.Equal(1,next.CurrentState.SourceObjects!.NextInstanceId);
        next.Scheduler.Pause();
        next.PrimeOpeningInputs([FrameInput.Empty(0)],match.RoundInputBuffer);
        Assert.Equal(2,next.CurrentState.SourceObjects!.NextInstanceId); // only the reset owner allocated a helper
        Assert.Equal(4,Mode(next.CurrentState,retainedSeat));
        Assert.Equal(7,Mode(next.CurrentState,1-retainedSeat));
        Assert.Equal(60,next.CurrentState.RoundTimerRemainingFrames);
    }

    [Fact]
    public void TypedSidecarCannotSubstituteAnotherActOrSuppressOtherOpeningControllers()
    {
        var owned=Warm.Value;
        var changed=JsonNode.Parse(owned.Json)!;
        changed["rootPaletteBootstrap"]!["selectedAct"]=2;
        Assert.Contains("differs between",Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(
            owned with {Json=changed.ToJsonString()},null)).Message);
        changed=JsonNode.Parse(owned.Json)!;
        changed["rootPaletteBootstrap"]!["actSha256"]=new string('0',64);
        Assert.Contains("differs between",Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(
            owned with {Json=changed.ToJsonString()},null)).Message);
        changed=JsonNode.Parse(owned.Json)!;
        var ordinary=changed["globalControllers"]!.AsArray().Single(w=>w!["slot"]!.GetValue<string>()=="var(20)")!;
        ordinary["condition"]!["args"]![1]!["value"]="1";
        Assert.Contains("live-only",Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(
            owned with {Json=changed.ToJsonString()},null)).Message);
        changed=JsonNode.Parse(owned.Json)!;
        JsonNode? FindRootSlot(JsonNode n) {
            if(n["kind"]!.GetValue<string>()=="rootvar")return n;
            foreach(var a in n["args"]!.AsArray())if(FindRootSlot(a!) is {} found)return found;
            return null;
        }
        var creator=changed["spawnRules"]!.AsArray().Single(s=>s!["phase"]!.GetValue<string>()=="GlobalTick")!;
        FindRootSlot(creator["condition"]!)!["args"]![2]!["value"]="1";
        Assert.Contains("authored parent value range",Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(
            owned with {Json=changed.ToJsonString()},null)).Message);
    }
}
