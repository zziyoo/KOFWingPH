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
public sealed class R19E20InheritedAnimationTests
{
    const string Marker="repeatOwnedLocalInheritedAnimation";
    private static SourceObjectPlanDocument Generate(bool late=false){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e20",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var a in new[]{"-B","tools/MugenImporter/tests/test_r19e20_inherited_animation.py",late?"--emit-outro":"--emit",path})info.ArgumentList.Add(a);
        using var p=Process.Start(info)!;var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e20");
    }
    private static readonly Lazy<SourceObjectPlanDocument> New=new(()=>Generate());
    private static readonly Lazy<SourceObjectPlanDocument> Late=new(()=>Generate(true));
    private static (FightRoster,SourceObjectPlan) Roster(bool late=false){
        var d=late?Late.Value:New.Value;var r=new FightRoster(d.Fighter,d.Fighter);
        return(r,SourceObjectPlanLoader.Load(d,d)!.ForRoster(r));
    }
    private static BattleState Initial(int attacker)=>new(0,[
        FighterState.Create(0,1000,-24,Facing.Right) with {Health=attacker==0?1000:10},
        FighterState.Create(1,1000,24,Facing.Left) with {Health=attacker==1?1000:10}],BattleState.CurrentStateVersion);
    private static BattleState Step(BattleSimulation sim,BattleState s,InputBits a=0,InputBits b=0){
        var input=new FrameInput(s.Frame,a,b);var next=sim.Step(s,input).State;
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));
        return next;
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void ActualSameTickDestinationRunsOnceRetainsBankAndAnimationClock(int attacker){
        var(r,p)=Roster();var sim=new BattleSimulation(r,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:p);
        var s=Initial(attacker);
        for(int i=0;i<5;i++)s=Step(sim,s);
        Assert.Equal(2,s.SourceObjects!.Instances.Count);
        var ids=s.SourceObjects.Instances.Select(i=>i.InstanceId).ToArray();
        var created=s.SourceObjects.Instances.Select(i=>i.CreatedFrame).ToArray();
        Assert.All(s.SourceObjects.Instances,h=>{
            Assert.Equal(781,h.StateNumber);Assert.Equal(1,h.StateTicks);Assert.Equal(-3,h.Execution.Variables["var(36)"]);
            Assert.Equal(0,h.Execution.Variables["var(13)"]);
        });
        Assert.Equal(2,p.VisualPoses(s).Count);
        Assert.All(p.VisualPoses(s),v=>{Assert.Equal(2201,v.Animation);Assert.Equal(0,v.AnimationTick);});
        while(s.SourceObjects!.Instances[0].StateTicks<4)s=Step(sim,s);
        int before=s.Frame;
        s=Step(sim,s);
        Assert.Equal(ids,s.SourceObjects!.Instances.Select(i=>i.InstanceId));
        Assert.Equal(created,s.SourceObjects.Instances.Select(i=>i.CreatedFrame));
        Assert.All(s.SourceObjects.Instances,h=>{
            Assert.Equal(782,h.StateNumber);Assert.Equal(1,h.StateTicks);Assert.Equal(5,h.Flow!.Value.CompletedTicks);
            Assert.Equal(5,h.Execution.Variables["var(36)"]); // post-edge write must be skipped
            Assert.Equal(17,h.Execution.Variables["var(13)"]); // destination Time=0 same frame
            Assert.Equal(new[]{0,-1,-1},h.Execution.FiredTicks);
            Assert.Equal(before,h.Execution.StartedFrame);
        });
        Assert.Equal(2,p.VisualPoses(s).Count);
        Assert.All(p.VisualPoses(s),v=>{Assert.Equal(2201,v.Animation);Assert.Equal(4,v.AnimationTick);});
        for(int t=0;t<4;t++)s=Step(sim,s);
        Assert.All(s.SourceObjects!.Instances,h=>{
            Assert.Equal(782,h.StateNumber);Assert.Equal(5,h.StateTicks);
            Assert.Equal(11,h.Execution.Variables["var(36)"]);
            Assert.Equal(new[]{0,4,-1},h.Execution.FiredTicks);
        });
        Assert.All(p.VisualPoses(s),v=>{Assert.Equal(2201,v.Animation);Assert.Equal(8,v.AnimationTick);});
        for(int t=0;t<400&&!s.Round.IsFinished;t++)s=Step(sim,s,t==0&&attacker==0?InputBits.HeavyPunch:0,t==0&&attacker==1?InputBits.HeavyPunch:0);
        Assert.True(s.Round.IsFinished);Assert.Equal(0,s.Fighter(1-attacker).Health);
        Assert.Equal(ids,s.SourceObjects!.Instances.Select(h=>h.InstanceId));
    }
    [Fact]
    public void GateRunsOnlyOnAdmittedClockAndRejectsImpossibleTransferredSnapshots(){
        var(r,p)=Roster();var sim=new BattleSimulation(r,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:p);
        var s=Initial(0);
        while(s.SourceObjects?.Instances.Count!=2 || s.SourceObjects.Instances[0].StateTicks<3)s=Step(sim,s);
        s=new(s.Frame,s.Fighters,s.StateVersion,s.Round,superPause:new(0,3,0),sourceObjects:s.SourceObjects);
        for(int i=0;i<3;i++){
            s=Step(sim,s);
            Assert.All(s.SourceObjects!.Instances,h=>{Assert.Equal(781,h.StateNumber);Assert.Equal(4,h.StateTicks);});
        }
        s=Step(sim,s);
        Assert.All(s.SourceObjects!.Instances,h=>{Assert.Equal(782,h.StateNumber);Assert.Equal(1,h.StateTicks);});
        Assert.All(p.VisualPoses(s),v=>Assert.Equal(4,v.AnimationTick));
        for(int i=0;i<3;i++)s=Step(sim,s);
        var domain=s.SourceObjects!;var h=domain.Instances[0];
        BattleState Forge(string fault){
            var vars=h.Execution.Variables.ToDictionary();var fired=h.Execution.FiredTicks.ToArray();
            var flow=h.Flow!.Value;int started=h.Execution.StartedFrame;
            switch(fault){
                case "lost-bank":vars["var(36)"]=0;break;
                case "tail-ran":vars["var(36)"]=99;break;
                case "entry-omitted":fired[0]=-1;vars["var(13)"]=0;break;
                case "early-dest-write":fired[1]=3;vars["var(36)"]=11;break;
                case "wrong-life":flow=flow with {CompletedTicks=flow.CompletedTicks-1};break;
                case "late-entry":started=s.Frame-1;break;
            }
            var execution=new SourceActionState(null,started,vars,fired,-1,"I","S");
            var altered=new SourceObjectsState(domain.PlanFingerprint,domain.NextInstanceId,[h with{Execution=execution,Flow=flow},domain.Instances[1]],
                domain.InputModel,domain.CombatModel,domain.RootVariables,domain.PauseClockModel,domain.SpaceModel,domain.MachineModel,domain.FloatMotionModel){PhaseModel=true};
            return new(s.Frame,s.Fighters,s.StateVersion,s.Round,sourceObjects:altered);
        }
        foreach(string fault in new[]{"lost-bank","tail-ran","entry-omitted","early-dest-write","wrong-life","late-entry"})
            Assert.True(Record.Exception(()=>sim.Step(Forge(fault),FrameInput.Empty(s.Frame))) is ArgumentException,fault);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void ActualRoundResetRebuildsEntryState(int attacker){
        var(r,p)=Roster();
        var match=new MatchSession(new MatchRules(roundTimeSeconds:90),(_,_)=>r,
            initialStateFactory:_=>Initial(attacker),stageFactory:_=>new StageDefinition(-640,640,0,1),
            roundEndOutro:true,sourceObjectsForRoster:_=>p);
        match.StartMatch();match.StepExact(12);
        Assert.All(match.CurrentBattleState!.SourceObjects!.Instances,h=>Assert.Equal(782,h.StateNumber));
        match.StepExact(400,f=>new FrameInput(f,f==12&&attacker==0?InputBits.HeavyPunch:0,f==12&&attacker==1?InputBits.HeavyPunch:0));
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        Assert.All(match.CurrentBattleState!.SourceObjects!.Instances,h=>Assert.Equal(782,h.StateNumber));
        match.StartNextRound();Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);match.StepExact(5);
        Assert.All(match.CurrentBattleState!.SourceObjects!.Instances,h=>{
            Assert.Equal(781,h.StateNumber);Assert.Equal(-3,h.Execution.Variables["var(36)"]);
            Assert.Equal(0,h.Execution.Variables["var(13)"]);Assert.Equal(1,h.Flow!.Value.CompletedTicks);
        });
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void ActualKORetainedHelperCanTransferDuringOutro(int attacker){
        var(r,p)=Roster(true);var sim=new BattleSimulation(r,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:p);
        var s=Initial(attacker);
        for(int t=0;t<20 && s.Fighter(1-attacker).Health>0;t++)
            s=Step(sim,s,t==0&&attacker==0?InputBits.HeavyPunch:0,t==0&&attacker==1?InputBits.HeavyPunch:0);
        Assert.Equal(0,s.Fighter(1-attacker).Health);Assert.False(s.Round.IsFinished);
        Assert.Equal(2,s.SourceObjects!.Instances.Count);
        Assert.All(s.SourceObjects.Instances,h=>Assert.Equal(781,h.StateNumber));
        var ids=s.SourceObjects.Instances.Select(h=>h.InstanceId).ToArray();
        int koAge=s.SourceObjects.Instances[0].StateTicks;
        bool sawEntry=false;
        for(int t=0;t<400&&!s.Round.IsFinished;t++){
            s=Step(sim,s);
            Assert.Equal(ids,s.SourceObjects!.Instances.Select(h=>h.InstanceId));
            if(s.SourceObjects.Instances[0].StateNumber==782&&!sawEntry){
                Assert.All(s.SourceObjects.Instances,h=>{
                    Assert.Equal(1,h.StateTicks);Assert.Equal(9,h.Flow!.Value.CompletedTicks);
                    Assert.Equal(5,h.Execution.Variables["var(36)"]);Assert.Equal(17,h.Execution.Variables["var(13)"]);
                });
                Assert.All(p.VisualPoses(s),v=>{Assert.Equal(2201,v.Animation);Assert.Equal(8,v.AnimationTick);});
                sawEntry=true;
            }
        }
        Assert.True(sawEntry,$"KO age {koAge}, final age {s.SourceObjects!.Instances[0].StateTicks}, frame {s.Frame}, finished {s.Round.IsFinished}");Assert.True(s.Round.IsFinished);
        Assert.Equal(15,s.Frame);Assert.All(s.SourceObjects!.Instances,h=>Assert.Equal(11,h.Flow!.Value.CompletedTicks));
    }

    [Theory][InlineData("missing-marker")][InlineData("false")][InlineData("bad-edge")][InlineData("second-edge")][InlineData("destination-controller")][InlineData("always-edge")][InlineData("invalid-inherited-air")][InlineData("different-air")][InlineData("different-timeline")][InlineData("different-length")][InlineData("different-loop")][InlineData("missing-dependency")][InlineData("time-zero-edge")][InlineData("invalid-header")]
    public void RejectWireOutsideOneExactOwnedEdge(string fault){
        var r=JsonNode.Parse(New.Value.Json)!.AsObject();
        var body=r["definitions"]![0]!;var rows=body["program"]!["controllers"]!.AsArray();
        var dest=body["states"]![0]!["program"]!["controllers"]!.AsArray();
        switch(fault){
            case "missing-marker":r.Remove(Marker);break;
            case "false":r[Marker]=false;break;
            case "bad-edge":rows[2]!["values"]!["target"]!["value"]="781";break;
            case "second-edge":dest.Add(rows[2]!.DeepClone());break;
            case "destination-controller":dest[0]!["kind"]="parentvarset";break;
            case "always-edge":rows[2]!["condition"]=new JsonObject{["kind"]="number",["value"]="1",["args"]=new JsonArray()};break;
            case "invalid-inherited-air":
                body["program"]!["animation"]=-1;
                body["states"]![0]!["program"]!["animation"]=-1;
                break;
            case "different-air":body["states"]![0]!["program"]!["animation"]=2202;break;
            case "different-timeline":body["states"]![0]!["program"]!["frameStarts"]=new JsonArray(0,2);break;
            case "different-length":body["states"]![0]!["totalFrames"]=4;break;
            case "different-loop":body["states"]![0]!["program"]!["objectLoopTick"]=1;break;
            case "missing-dependency":r.Remove("repeatOwnedLocalSingleTransition");break;
            case "time-zero-edge":rows[2]!["condition"]!["args"]![1]!["value"]="0";break;
            case "invalid-header":body["states"]![0]!["headerAxes"]!["type"]="U";break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(New.Value.Fighter,r.ToJsonString(),fault),null));
    }
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void RestoredRetainedHelperCannotDisappearOrOverspendPauseTicks(int seat, bool remove)
    {
        var (r, p) = Roster();
        var sim = new BattleSimulation(r, new StageDefinition(-640,640,0,1), playRoundEndOutro:true, sourceObjects:p);
        var s = Initial(seat);
        for (int i = 0; i < (remove ? 9 : 5); i++) s = Step(sim, s);
        var domain = s.SourceObjects!;
        var h = Assert.Single(domain.Instances, x => x.OwnerSeat == seat);
        Assert.Equal(remove ? 782 : 781, h.StateNumber);
        Assert.Equal(remove ? 5 : 1, h.Flow!.Value.CompletedTicks);
        Assert.Equal(new SourceHelperClock(2, 1), h.PauseClock!.Value);

        // One local tick can spend at most one allowance, even when pauses overlap.
        // Dropping a live actor leaves an allocator gap before the next root scan.
        var actors = domain.Instances.Where(x => !remove || x.OwnerSeat != seat)
            .Select(x => x.OwnerSeat == seat ? x with { PauseClock = new(1, 0) } : x).ToArray();
        var forged = new SourceObjectsState(domain.PlanFingerprint, domain.NextInstanceId, actors,
            domain.InputModel, domain.CombatModel, domain.RootVariables, domain.PauseClockModel,
            domain.SpaceModel, domain.MachineModel, domain.FloatMotionModel) { PhaseModel = true };
        var altered = new BattleState(s.Frame, s.Fighters, s.StateVersion, s.Round, sourceObjects:forged);
        var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(altered));
        Assert.Throws<ArgumentException>(() => sim.Step(restored, FrameInput.Empty(s.Frame)));
        Assert.Throws<ArgumentException>(() => p.VisualPoses(restored));
    }

    [Fact]
    public void PriorE20CheckpointCorpusRemainsExact(){
        var(r,p)=Roster();var rows=new List<string>();
        foreach(int scenario in new[]{0,1,2}){
            var sim=new BattleSimulation(r,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:p);
            var s=Initial(scenario==1?1:0);
            for(int t=0;t<37;t++){
                if(t is 6 or 24 or 25 && !s.Round.IsFinished)s=new(s.Frame,s.Fighters,s.StateVersion,s.Round,
                    roundTimerRemainingFrames:s.RoundTimerRemainingFrames,roundOutro:s.RoundOutro,
                    scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
                s=Step(sim,s,scenario==0&&t==0?InputBits.HeavyPunch:0,scenario==1&&t==0?InputBits.HeavyPunch:0);
                rows.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(s))).ToLowerInvariant());
            }
        }
        Assert.Equal(111,rows.Count);
        var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Join("\n",rows)+"\n"))).ToLowerInvariant();
        Assert.Equal("93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd",digest);
    }
}
