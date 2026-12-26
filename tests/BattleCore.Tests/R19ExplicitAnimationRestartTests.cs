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

public sealed class R19ExplicitAnimationRestartTests
{
    const string Marker = "repeatOwnedLocalExplicitAnimationRestart";
    const string Inherited = "repeatOwnedLocalInheritedAnimation";
    static readonly Lazy<SourceObjectPlanDocument> Restart = new(() => Generate());
    static readonly Lazy<SourceObjectPlanDocument> Outro = new(() => Generate(late:true));
    static readonly Lazy<SourceObjectPlanDocument> E19 = new(() => Generate("test_r19e19_single_transition"));
    static readonly Lazy<SourceObjectPlanDocument> E20 = new(() => Generate("test_r19e20_inherited_animation"));

    static SourceObjectPlanDocument Generate(string script="test_r19_explicit_animation_restart", bool late=false)
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path = Path.Combine(root,"build/validation/restart",Guid.NewGuid().ToString("N"));
        var info = new ProcessStartInfo("python"){WorkingDirectory=root};
        foreach(var arg in new[]{"-B",$"tools/MugenImporter/tests/{script}.py",late?"--emit-outro":"--emit",path})
            info.ArgumentList.Add(arg);
        using var process = Process.Start(info)!;
        Assert.True(process.WaitForExit(90000));
        Assert.Equal(0,process.ExitCode);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),
            File.ReadAllText(Path.Combine(path,"source-object-plan.json")),script);
    }

    static (FightRoster,SourceObjectPlan,BattleSimulation) Setup(SourceObjectPlanDocument a,SourceObjectPlanDocument b)
    {
        var roster = new FightRoster(a.Fighter,b.Fighter);
        var plan = SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        return (roster,plan,new BattleSimulation(roster,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:plan));
    }

    static BattleState Initial(int attacker) => new(0,[
        FighterState.Create(0,1000,-24,Facing.Right) with {Health=attacker==0?1000:10},
        FighterState.Create(1,1000,24,Facing.Left) with {Health=attacker==1?1000:10}],BattleState.CurrentStateVersion);

    static BattleState Advance(BattleSimulation sim,BattleState state,int count)
    {
        for(int i=0;i<count;i++) state=sim.Step(state,FrameInput.Empty(state.Frame)).State;
        return state;
    }

    static void CheckPose(SourceObjectPlan plan,BattleState s,int seat,int state,int anim,int tick)
    {
        var pose=Assert.Single(plan.VisualPoses(s),v=>v.OwnerSeat==seat);
        Assert.Equal((state,anim,tick),(pose.SourceState,pose.Animation,pose.AnimationTick));
    }

    [Theory]
    [InlineData(0,true)][InlineData(1,true)][InlineData(0,false)][InlineData(1,false)]
    public void SameActionRestartsBesideInheritedOrDistinctAir(int seat,bool inherit)
    {
        var other=inherit?E20.Value:E19.Value;
        var (_,plan,sim)=Setup(seat==0?Restart.Value:other,seat==1?Restart.Value:other);
        var s=Advance(sim,Initial(seat),8);
        CheckPose(plan,s,seat,781,2201,3);
        var ids=s.SourceObjects!.Instances.Select(h=>(h.InstanceId,h.CreatedFrame)).ToArray();
        var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        for(int t=0;t<9;t++)
        {
            s=Advance(sim,s,1);
            replay=Advance(sim,replay,1);
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(replay));
            CheckPose(plan,replay,seat,782,2201,t);
            CheckPose(plan,replay,1-seat,782,inherit?2201:2202,inherit?t+4:t);
            Assert.Equal(ids,s.SourceObjects!.Instances.Select(h=>(h.InstanceId,h.CreatedFrame)));
            Assert.All(s.SourceObjects.Instances,h=>{
                Assert.Equal(t+1,h.StateTicks);
                Assert.Equal(t+5,h.Flow!.Value.CompletedTicks);
                Assert.Equal(8,h.Execution.StartedFrame);
                Assert.Equal(t<4?5:11,h.Execution.Variables["var(36)"]);
                Assert.Equal(17,h.Execution.Variables["var(13)"]);
                Assert.Equal(new[]{0,t>=4?4:-1,t>=5?5:-1},h.Execution.FiredTicks);
            });
            if(t==2) replay=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        }
    }

    [Theory]
    [InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void PauseBudgetStopsAtPendingEdgeAndReplayRestartsOnce(int seat,bool super)
    {
        var (_,plan,sim)=Setup(Restart.Value,Restart.Value);
        int budget=super?1:2;
        var s=Advance(sim,Initial(seat),8-budget);
        // Ordinary Pause queues one frame per request. SuperPause counts down itself.
        BattleState Pause(BattleState b) => new(b.Frame,b.Fighters,b.StateVersion,b.Round,
            scriptedPause:new(seat==0?1:0,seat==1?1:0,true),sourceObjects:b.SourceObjects);
        if(super) s=new(s.Frame,s.Fighters,s.StateVersion,s.Round,
            superPause:new(seat,budget+2,0),sourceObjects:s.SourceObjects);
        for(int i=0;i<budget;i++) s=Advance(sim,super?s:Pause(s),1);
        if(!super) s=Pause(s);
        Assert.All(s.SourceObjects!.Instances,h=>{
            Assert.Equal(4,h.StateTicks);
            Assert.Equal(super?0:1,h.PauseClock!.Value.SuperRemaining);
            Assert.Equal(super?2:0,h.PauseClock.Value.PauseRemaining);
        });
        var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        for(int t=0;t<5;t++)
        {
            if(!super && t==1){s=Pause(s);replay=Pause(replay);}
            s=Advance(sim,s,1);
            replay=Advance(sim,replay,1);
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(replay));
            foreach(int owner in new[]{0,1})
                CheckPose(plan,replay,owner,t<2?781:782,2201,t<2?3:t-2);
        }
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void RootHitPauseDoesNotFreezeIndependentNeutralHelper(int seat)
    {
        var (_,plan,sim)=Setup(Restart.Value,Restart.Value);
        var s=Advance(sim,Initial(seat),8);
        var roots=s.Fighters.ToArray();
        roots[seat]=roots[seat] with {HitstopRemainingFrames=3};
        s=new(s.Frame,roots,s.StateVersion,s.Round,sourceObjects:s.SourceObjects);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        var next=Advance(sim,s,1);
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(Advance(sim,restored,1)));
        Assert.Equal(2,next.Fighter(seat).HitstopRemainingFrames);
        Assert.All(next.SourceObjects!.Instances,h=>Assert.Null(h.Combat));
        CheckPose(plan,next,seat,782,2201,0);
        CheckPose(plan,next,1-seat,782,2201,0);
        CheckPose(plan,Advance(sim,next,1),seat,782,2201,1);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void KoRetainsLateEdgeAndNewRoundStartsClean(int seat)
    {
        var (roster,plan,_)=Setup(Outro.Value,Outro.Value);
        var match=new MatchSession(new MatchRules(roundTimeSeconds:90),(_,_)=>roster,
            initialStateFactory:_=>Initial(seat),stageFactory:_=>new StageDefinition(-640,640,0,1),
            roundEndOutro:true,sourceObjectsForRoster:_=>plan);
        match.StartMatch();
        match.StepExact(12,f=>new FrameInput(f,f==0&&seat==0?InputBits.HeavyPunch:0,
                                              f==0&&seat==1?InputBits.HeavyPunch:0));
        var ko=match.CurrentBattleState!;
        Assert.Equal(0,ko.Fighter(1-seat).Health);
        Assert.False(ko.Round.IsFinished);
        CheckPose(plan,ko,seat,781,2201,7);
        match.StepExact(1);
        var atEdge=match.CurrentBattleState!;
        Assert.Equal(ko.SourceObjects!.Instances.Select(h=>h.InstanceId),atEdge.SourceObjects!.Instances.Select(h=>h.InstanceId));
        Assert.All(atEdge.SourceObjects.Instances,h=>{
            Assert.Equal(9,h.Flow!.Value.CompletedTicks);
            Assert.Equal(1,h.StateTicks);
            Assert.Equal(17,h.Execution.Variables["var(13)"]);
            CheckPose(plan,atEdge,h.OwnerSeat,782,2201,0);
        });
        match.StepExact(20);
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        Assert.Equal(15,match.CurrentBattleState!.Frame);
        CheckPose(plan,match.CurrentBattleState,seat,782,2201,2);
        match.StartNextRound();
        Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
        match.StepExact(5);
        var fresh=match.CurrentBattleState!;
        Assert.Equal(2,fresh.SourceObjects!.Instances.Count);
        Assert.All(fresh.SourceObjects.Instances,h=>{
            Assert.Equal(1,h.Flow!.Value.CompletedTicks);
            Assert.Equal(-3,h.Execution.Variables["var(36)"]);
            Assert.Equal(0,h.Execution.Variables["var(13)"]);
            CheckPose(plan,fresh,h.OwnerSeat,781,2201,0);
        });
    }

    [Fact]
    public void InheritedCheckpointsCannotSupplyTheRestartClock()
    {
        var (_,_,sim)=Setup(Restart.Value,Restart.Value);
        var (_,_,old)=Setup(E20.Value,E20.Value);
        var prior=Advance(old,Initial(0),10);
        var s=Advance(sim,Initial(0),10);
        var d=s.SourceObjects!;
        Assert.NotEqual(d.PlanFingerprint,prior.SourceObjects!.PlanFingerprint);
        Assert.Throws<ArgumentException>(()=>Advance(sim,BattleCheckpoint.Read(BattleCheckpoint.Write(prior)),1));
        var h=d.Instances[0];
        void Reject(SourceObjectInstance changed)
        {
            var bad=new SourceObjectsState(d.PlanFingerprint,d.NextInstanceId,[changed,d.Instances[1]],
                d.InputModel,d.CombatModel,d.RootVariables,d.PauseClockModel,d.SpaceModel,d.MachineModel,d.FloatMotionModel){PhaseModel=true};
            Advance(sim,new(s.Frame,s.Fighters,s.StateVersion,s.Round,sourceObjects:bad),1);
        }
        Assert.Throws<ArgumentException>(()=>Reject(h with {StateTicks=h.Flow!.Value.CompletedTicks}));
        Assert.Throws<ArgumentException>(()=>Reject(h with {Flow=h.Flow!.Value with {CompletedTicks=h.StateTicks}}));
        // A neutral Helper has no combat body from which to derive its own HitPause.
        Assert.Throws<ArgumentException>(()=>Reject(h with {Combat=new(default,default,default,default,100,0,2)}));
    }

    [Theory]
    [InlineData("missing")][InlineData("false")][InlineData("number")][InlineData("dependency")]
    [InlineData("both")][InlineData("swapped")][InlineData("absent-anim")][InlineData("wrong-anim")]
    [InlineData("source")][InlineData("destination")][InlineData("zero")][InlineData("negative")]
    [InlineData("dynamic")][InlineData("timeline")][InlineData("length")][InlineData("loop")]
    [InlineData("root-entry")][InlineData("root-dest")][InlineData("self")][InlineData("unknown")]
    [InlineData("entry-axis")][InlineData("dest-axis")][InlineData("extra")][InlineData("edge-animation")]
    [InlineData("extra-edge")][InlineData("ignore")][InlineData("variable-clock")]
    public void RejectUnprovenRestart(string fault)
    {
        var doc=fault=="swapped"?E20.Value:Restart.Value;
        var r=JsonNode.Parse(doc.Json)!.AsObject();
        var body=r["definitions"]![0]!;
        var next=body["states"]![0]!.AsObject();
        var a=body["program"]!;
        var b=next["program"]!;
        var edge=a["controllers"]![2]!;
        var target=edge["values"]!["target"]!;
        switch(fault)
        {
            case "missing": r.Remove(Marker); break;
            case "false": r[Marker]=false; break;
            case "number": r[Marker]=1; break;
            case "dependency": r.Remove("repeatOwnedLocalSingleTransition"); break;
            case "both": r[Inherited]=true; break;
            case "swapped": r.Remove(Inherited); r[Marker]=true; break;
            case "absent-anim": next.Remove("explicitAnimation"); break;
            case "wrong-anim": next["explicitAnimation"]=2202; break;
            case "source": a["animation"]=2202; break;
            case "destination": b["animation"]=2202; break;
            case "zero": case "negative":
                int action=fault=="zero"?0:-1;
                a["animation"]=action; b["animation"]=action; next["explicitAnimation"]=action; break;
            case "dynamic": next["explicitAnimation"]="var(13)"; break;
            case "timeline": b["frameStarts"]=new JsonArray(0,2); break;
            case "length": next["totalFrames"]=4; break;
            case "loop": b["objectLoopTick"]=1; break;
            case "root-entry": a["state"]=17; break;
            case "root-dest": b["state"]=410; target["value"]="410"; break;
            case "self": target["value"]="781"; break;
            case "unknown": target["value"]="783"; break;
            case "entry-axis": body["headerAxes"]!["type"]="U"; break;
            case "dest-axis": next["headerAxes"]!["physics"]="U"; break;
            case "extra": b["controllers"]![0]!["kind"]="parentvarset"; break;
            case "edge-animation": edge["values"]!["anim"]=target.DeepClone(); break;
            case "extra-edge": b["controllers"]!.AsArray().Add(edge.DeepClone()); break;
            case "ignore": edge["ignoreHitPause"]=true; break;
            case "variable-clock": edge["condition"]!["args"]![0]!["value"]="var(36)"; break;
            default: throw new ArgumentOutOfRangeException(nameof(fault));
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(doc.Fighter,r.ToJsonString(),fault),null));
    }
}
