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

public class R19F59EntryEffectTests
{
    private static string? FirstFighterJson;
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/root-entry-effect",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/root_effect_entry_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        string fighter=Read("fighter.json");if(variant=="first")FirstFighterJson=fighter;
        return new(FighterDataLoader.Load(fighter),Read("source-object-plan.json"),variant);
    }
    private static readonly Lazy<SourceObjectPlanDocument> Late=new(()=>Build("late")), First=new(()=>Build("first"));
    [Theory][InlineData(false)][InlineData(true)]
    public void ActualRoundAndImmediateOwnedCountChooseOneCreatorThenClearAndRecreateAfterDraw(bool swap){
        var a=swap?First.Value:Late.Value;var b=swap?Late.Value:First.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:17);m.StartMatch();
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:m.CurrentSourceRound,sourceRandomSeed:997);
        for(int i=0;i<5;i++){
            var before=BattleCheckpoint.Read(BattleCheckpoint.Write(m.CurrentBattleState!));m.StepExact(1);var s=m.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(sim.Step(before,FrameInput.Empty(i)).State));
            Assert.Equal(0,s.SourceRandom!.Value.Draws);
            if(i<2){
                var e=Assert.Single(s.SourceObjects!.Explods!.Instances);
                Assert.Equal(swap?0:1,e.Owner.Seat);Assert.Null(e.Owner.HelperId);Assert.Equal(5900,e.SourceState);
                Assert.Equal(1,e.ControllerSite);Assert.Equal(i+1,e.Time);Assert.Equal(i,e.AnimationTick);
                Assert.Equal((512000,10240,320),(e.ScreenLeftTop!.ScaleX1024,e.ScreenLeftTop.ScaleY1024,e.ScreenLeftTop.SourceWidth));
                Assert.Equal(2,s.SourceObjects.Explods.NextInstanceId);
            }else Assert.Empty(s.SourceObjects!.Explods!.Instances);
        }
        m.StepExact(55);Assert.Equal(MatchPhase.BetweenRounds,m.State.Phase);Assert.Equal(RoundOutcome.Draw,m.CurrentBattleState!.Round.Outcome);
        m.StartNextRound();Assert.Equal(2,m.State.RoundNumber);Assert.Null(m.CurrentBattleState!.SourceObjects!.Explods);
        m.StepExact(1);var second=Assert.Single(m.CurrentBattleState!.SourceObjects!.Explods!.Instances);
        Assert.Equal(swap?1:0,second.Owner.Seat);Assert.Equal(1,second.InstanceId);Assert.Equal(1,second.Time);
        Assert.Equal(0,m.CurrentBattleState.SourceRandom!.Value.Draws);
    }
    [Fact] public void TwoRootsWithTheSameIdDoNotSuppressEachOthersNativeEntryCreation(){
        var a=Late.Value;var roster=new FightRoster(a.Fighter,a.Fighter);var plan=SourceObjectPlanLoader.Load(a,a)!.ForRoster(roster);
        var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);m.StartMatch();m.StepExact(60);m.StartNextRound();m.StepExact(1);
        var effects=m.CurrentBattleState!.SourceObjects!.Explods!;
        Assert.Equal(new[]{0,1},effects.Instances.Select(e=>e.Owner.Seat));Assert.Equal(3,effects.NextInstanceId);
        Assert.All(effects.Instances,e=>Assert.Equal((71329,1),(e.SourceId,e.ControllerSite)));
    }
    [Theory][InlineData("position")][InlineData("scope")][InlineData("operand")][InlineData("world")]
    public void UnprovedEffectInstructionCoordinatesAndOperandsReject(string defect){
        var a=First.Value;var x=JsonNode.Parse(a.Json)!;var e=x["nativeRoundEntry"]!["effectSteps"]![0]!;
        if(defect=="position")e["beforeInstruction"]=999;
        else if(defect=="scope")e["condition"]=JsonNode.Parse("{\"kind\":\"symbol\",\"value\":\"random\",\"args\":[]}");
        else if(defect=="world"){
            var v=e["values"]!.AsObject();
            foreach(var k in v.Select(pair=>pair.Key).Where(k=>k.StartsWith("screen",StringComparison.Ordinal)).ToArray())v.Remove(k);
            v["target"]!["value"]="0";
        } else e["values"]!["screenscalex"]!["value"]="2097153";
        Assert.ThrowsAny<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=x.ToJsonString()},null));
    }
    [Fact] public void RestoredEffectsStillRequireTheirActualNativeEntryCreationSite(){
        var a=First.Value;var roster=new FightRoster(a.Fighter,a.Fighter);var plan=SourceObjectPlanLoader.Load(a,a)!.ForRoster(roster);
        var m=new MatchSession(new(),(_,_)=>roster,sourceObjectsForRoster:_=>plan);m.StartMatch();m.StepExact(1);
        var s=m.CurrentBattleState!;var before=s.SourceObjects!.Explods!;
        var effects=new SourceExplodsState(before.NextInstanceId,before.Instances.Select(e=>e with {ControllerSite=127}).ToArray(),[]);
        var d=s.SourceObjects;
        var altered=new SourceObjectsState(d.PlanFingerprint,d.NextInstanceId,d.Instances,d.InputModel,d.CombatModel,d.RootVariables,
            d.PauseClockModel,d.SpaceModel,d.MachineModel,d.FloatMotionModel){Explods=effects};
        var invalid=new BattleState(s.Frame,s.Fighters,s.StateVersion,s.Round,roundTimerRemainingFrames:s.RoundTimerRemainingFrames,sourceObjects:altered){SourceRandom=s.SourceRandom,SourceTargetSelection=s.SourceTargetSelection,
            TargetAcquisitions=s.TargetAcquisitions,SourceTargetRoundSerial=s.SourceTargetRoundSerial,SourceTargets=s.SourceTargets,SourceTargetedBy=s.SourceTargetedBy};
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(invalid));
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:m.CurrentSourceRound);
        Assert.Contains("Unknown Explod creation site",Assert.Throws<ArgumentException>(()=>sim.Step(restored,FrameInput.Empty(restored.Frame))).Message);
    }
    [Fact] public void OrdinarySourceMovesCannotAliasTheNativeEntryEffectNamespace(){
        var a=First.Value;var fighter=JsonNode.Parse(FirstFighterJson!)!;
        var command=fighter["commands"]![0]!.DeepClone();command["commandId"]="entry-collision";command.AsObject().Remove("aliasOf");
        fighter["commands"]!.AsArray().Add(command);
        var move=fighter["moves"]![0]!.DeepClone();move["moveId"]="entry-collision";move["commandId"]="entry-collision";
        foreach(var field in new[]{"attacks","throws","projectiles","reversals"})move[field]=new JsonArray();
        move.AsObject().Remove("strikeCapture");
        var values=JsonNode.Parse(a.Json)!["nativeRoundEntry"]!["effectSteps"]![0]!["values"]!.DeepClone();
        move["sourceProgram"]=JsonNode.Parse("""
            {"format":1,"state":5900,"animation":9901,"frameStarts":[0],"initialMoveType":"A","initialStateType":"S","initialPhysics":"N","initialVelocity":{"x":0,"y":0},"rootNeutralReturn":17,"initialVariables":{},"attackOwners":[],"controllers":[
             {"kind":"null","condition":{"kind":"number","value":"1","args":[]},"persistent":1,"ignoreHitPause":false,"values":{}},
             {"kind":"explod","condition":{"kind":"number","value":"1","args":[]},"persistent":1,"ignoreHitPause":true,"values":{}}]}
            """)!;
        move["sourceProgram"]!["controllers"]![1]!["values"]=values;
        fighter["moves"]!.AsArray().Add(move);
        var modified=a with {Fighter=FighterDataLoader.Load(fighter.ToJsonString())};
        Assert.Contains("native entry effect state",Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(modified,null)).Message);
    }
    [Fact] public void ARealEntryCreationSiteCannotBeReusedForALaterFabricatedBirth(){
        var a=First.Value;var roster=new FightRoster(a.Fighter,a.Fighter);var plan=SourceObjectPlanLoader.Load(a,a)!.ForRoster(roster);
        var m=new MatchSession(new(),(_,_)=>roster,sourceObjectsForRoster:_=>plan);m.StartMatch();m.StepExact(2);
        var s=m.CurrentBattleState!;var d=s.SourceObjects!;var prior=d.Explods!;
        var effects=new SourceExplodsState(prior.NextInstanceId,prior.Instances.Select(e=>e with {CreatedFrame=1,Time=1}).ToArray(),[]);
        var changed=new SourceObjectsState(d.PlanFingerprint,d.NextInstanceId,d.Instances,d.InputModel,d.CombatModel,d.RootVariables,
            d.PauseClockModel,d.SpaceModel,d.MachineModel,d.FloatMotionModel){Explods=effects};
        var state=new BattleState(s.Frame,s.Fighters,s.StateVersion,s.Round,roundTimerRemainingFrames:s.RoundTimerRemainingFrames,sourceObjects:changed){SourceRandom=s.SourceRandom,SourceTargetSelection=s.SourceTargetSelection,
            TargetAcquisitions=s.TargetAcquisitions,SourceTargetRoundSerial=s.SourceTargetRoundSerial,SourceTargets=s.SourceTargets,SourceTargetedBy=s.SourceTargetedBy};
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:m.CurrentSourceRound);
        Assert.Contains("fresh-round birth frame",Assert.Throws<ArgumentException>(()=>sim.Step(restored,FrameInput.Empty(restored.Frame))).Message);
    }
}
