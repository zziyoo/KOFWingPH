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

    static readonly Lazy<SourceObjectPlanDocument> E18 = new(() => Generate("test_r19e18_nonretiring_neutral"));
    static readonly Lazy<SourceObjectPlanDocument> Retiring = new(() => Generate("test_r19e16_retained_outro", shortLife:true));

    static SourceObjectPlanDocument Generate(string script="test_r19_explicit_animation_restart", bool late=false, bool shortLife=false)
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path = Path.Combine(root,"build/validation/restart",Guid.NewGuid().ToString("N"));
        var info = new ProcessStartInfo("python"){WorkingDirectory=root};
        foreach(var arg in new[]{"-B",$"tools/MugenImporter/tests/{script}.py",shortLife?"--emit-short":late?"--emit-outro":"--emit",path})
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

    [Theory]
    [InlineData(0)][InlineData(1)]
    public void MixedPauseReentrySpendsOnlyTheWinningClock(int seat)
    {
        var (_,plan,sim)=Setup(seat==0?Restart.Value:E20.Value,seat==1?Restart.Value:E20.Value);
        var s=Advance(sim,Initial(seat),7);
        var ids=s.SourceObjects!.Instances.Select(h=>h.InstanceId).ToArray();
        void Step(bool super, int life, int balance)
        {
            var paused=new BattleState(s.Frame,s.Fighters,s.StateVersion,s.Round,
                scriptedPause:new(seat==0?1:0,seat==1?1:0,true),
                superPause:super?new(seat,1,0):default,sourceObjects:s.SourceObjects);
            var replay=Advance(sim,BattleCheckpoint.Read(BattleCheckpoint.Write(paused)),1);
            s=Advance(sim,paused,1);
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(replay));
            Assert.Equal(ids,replay.SourceObjects!.Instances.Select(h=>h.InstanceId));
            Assert.All(replay.SourceObjects.Instances,h=>{
                Assert.Equal(new SourceHelperClock(balance,0),h.PauseClock!.Value);
                Assert.Equal(life,h.Flow!.Value.CompletedTicks);
                Assert.Equal(life<5?life:life-4,h.StateTicks);
                CheckPose(plan,replay,h.OwnerSeat,life<5?781:782,2201,
                    h.OwnerSeat==seat && life>=5?life-5:life-1);
            });
        }
        Step(true,4,2);
        Step(true,4,2);  // Exhausted SuperPause still masks ordinary Pause.
        Step(false,5,1);
        Step(true,5,1);  // Re-enter immediately after the edge.
        Step(false,6,0);
        Step(false,6,0);
    }

    [Theory]
    [InlineData(0,"lost-e18-pair")][InlineData(1,"lost-e18-pair")]
    [InlineData(0,"lost-before-retirement")][InlineData(1,"lost-before-retirement")]
    [InlineData(0,"lost-after-retirement")][InlineData(1,"lost-after-retirement")]
    [InlineData(0,"lost-e20-pair")][InlineData(1,"lost-e20-pair")]
    [InlineData(0,"spent")][InlineData(1,"spent")]
    [InlineData(0,"unstarted")][InlineData(1,"unstarted")]
    [InlineData(0,"motion")][InlineData(1,"motion")]
    public void MixedRestartRejectsImpossibleRestores(int seat,string fault)
    {
        var other=fault switch {
            "lost-e18-pair"=>E18.Value,
            "lost-before-retirement" or "lost-after-retirement"=>Retiring.Value,
            _=>E20.Value
        };
        var (_,plan,sim)=Setup(seat==0?Restart.Value:other,seat==1?Restart.Value:other);
        int frames=fault switch { "spent" or "unstarted"=>5, "lost-after-retirement"=>22, _=>9 };
        var s=Advance(sim,Initial(seat),frames);
        var d=s.SourceObjects!;
        var h=Assert.Single(d.Instances,x=>x.OwnerSeat==seat);
        Assert.Equal(frames-4,h.Flow!.Value.CompletedTicks);
        Assert.Equal(2,d.Instances.Count);
        var actors=d.Instances.Where(x=>x.OwnerSeat!=seat || !fault.StartsWith("lost-"))
            .Select(x=>x.OwnerSeat!=seat?x:fault switch {
                "spent"=>x with {PauseClock=new(1,0)},
                "unstarted"=>x with {
                    StateTicks=0,Flow=x.Flow!.Value with {CompletedTicks=0},
                    Execution=new SourceActionState(null,x.CreatedFrame,
                        x.Execution.Variables.ToDictionary(kv=>kv.Key,_=>0),
                        x.Execution.FiredTicks.Select(_=>-1).ToArray(),-1,"I","S")
                },
                "motion"=>x with {Space=x.Space!.Value with {VelocityX=1,VelocityY=-1}},
                _=>x
            }).ToArray();
        var bad=new SourceObjectsState(d.PlanFingerprint,d.NextInstanceId,actors,
            d.InputModel,d.CombatModel,d.RootVariables,d.PauseClockModel,d.SpaceModel,d.MachineModel,d.FloatMotionModel){PhaseModel=true};
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(new BattleState(s.Frame,s.Fighters,s.StateVersion,s.Round,sourceObjects:bad)));
        Assert.Throws<ArgumentException>(()=>Advance(sim,restored,1));
        Assert.Throws<ArgumentException>(()=>plan.VisualPoses(restored));
    }

    [Theory]
    [InlineData(0)][InlineData(1)]
    public void LegitimateRetirementAndRebirthKeepTheRestartActor(int seat)
    {
        var (_,plan,sim)=Setup(seat==0?Restart.Value:Retiring.Value,seat==1?Restart.Value:Retiring.Value);
        var s=Advance(sim,Initial(seat),20);
        var retained=Assert.Single(s.SourceObjects!.Instances,x=>x.OwnerSeat==seat);
        Assert.Equal(16,Assert.Single(s.SourceObjects.Instances,x=>x.OwnerSeat!=seat).StateTicks);
        var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        for(int i=0;i<36;i++)
        {
            s=Advance(sim,s,1);
            replay=Advance(sim,BattleCheckpoint.Read(BattleCheckpoint.Write(replay)),1);
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(replay));
            var d=replay.SourceObjects!;
            Assert.Equal(retained.InstanceId,Assert.Single(d.Instances,x=>x.OwnerSeat==seat).InstanceId);
            CheckPose(plan,replay,seat,782,2201,12+i);
            if(i%17==0) Assert.Single(d.Instances);
            if(i%17==1)
            {
                var fresh=Assert.Single(d.Instances,x=>x.OwnerSeat!=seat);
                Assert.Equal(d.NextInstanceId-1,fresh.InstanceId);
                Assert.Equal(1,fresh.StateTicks);
            }
        }
    }

    [Theory]
    [InlineData(0,false)][InlineData(1,true)]
    public void DistinctAirCannotUseNegativeActionBesideRestart(int seat,bool destination)
    {
        var r=JsonNode.Parse(E19.Value.Json)!.AsObject();
        var body=r["definitions"]![0]!;
        var row=destination?body["states"]![0]!:body;
        row["program"]!["animation"]=-1;
        var forged=new SourceObjectPlanDocument(E19.Value.Fighter,r.ToJsonString(),"negative");
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(
            seat==0?Restart.Value:forged,seat==1?Restart.Value:forged));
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
    [InlineData("zero-entry")][InlineData("zero-dest")]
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
            case "zero-entry": a["state"]=0; break;
            case "zero-dest": b["state"]=0; target["value"]="0"; break;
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
