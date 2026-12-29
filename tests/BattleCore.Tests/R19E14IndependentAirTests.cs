using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Presentation;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public sealed class R19E14IndependentAirTests
{
    private static SourceObjectPlanDocument Generate(string variant="prior")=>Generate(variant,out _);
    private static SourceObjectPlanDocument Generate(string variant,out string? bindingJson){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e14",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"-B",variant=="prior"?"tools/MugenImporter/tests/test_r19e13_header_defaults.py":"tools/MugenImporter/tests/test_r19e14_independent_air.py","--emit",path})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        bindingJson=variant!="prior"?File.ReadAllText(Path.Combine(path,"binding.json")):null;
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e12");
    }
    private const string Marker="repeatOwnedLocalIndependentAir";
    private static int Slot(BattleState s,int seat,int n)=>s.SourceObjects!.RootVariables![seat][$"var({n})"];
    private static (BattleSimulation,BattleState) Start(int seat,SourceObjectPlanDocument doc,bool dual=false){
        var rival=dual?doc.Fighter:new FighterDefinition("PlainRival",[],[]);
        var roster=seat==0?new FightRoster(doc.Fighter,rival):new FightRoster(rival,doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(seat==0||dual?doc:null,seat==1||dual?doc:null)!;
        return(new(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster)),new(0,[
            FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion));
    }
    private static BattleState Step(BattleSimulation sim,BattleState s,InputBits a=0,InputBits b=0){
        var input=new FrameInput(s.Frame,a,b);
        var next=sim.Step(s,input).State;
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));return next;
    }
    private static BattleState At(BattleSimulation sim,BattleState s,int frame){while(s.Frame<frame)s=Step(sim,s);return s;}
    [Fact]
    public void PriorE13CheckpointCorpus(){
        var doc=Generate();var rows=new List<string>();
        foreach(var scenario in new[]{0,1,2}){
            var(sim,s)=Start(scenario==1?1:0,doc,scenario==2);
            for(int t=0;t<37;t++){
                if(t is 6 or 24 or 25)s=new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
                InputBits a=0,b=0;if(t is 4 or 20){if(scenario!=1)a=InputBits.LightPunch;if(scenario!=0)b=InputBits.LightPunch;}
                s=Step(sim,s,a,b);
                rows.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(s))).ToLowerInvariant());
            }
        }
        Assert.Equal(111,rows.Count);
        var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Join("\n",rows)+"\n"))).ToLowerInvariant();
        Assert.Equal("1b7c82fd3f12b8eab288f1416adc0c0e03e9f5e89b192993003c151246d65470",digest);
    }
    private static JsonObject Wire(SourceObjectPlanDocument prior){
        var root=JsonNode.Parse(prior.Json)!.AsObject();root[Marker]=true;
        var def=root["definitions"]![0]!;var program=def["program"]!;
        def["totalFrames"]=3;program["frameStarts"]=new JsonArray(0,1);program["objectLoopTick"]=0;
        program["controllers"]!.AsArray()[^1]!["condition"]!["args"]![1]!["value"]="5";
        return root;
    }
    [Fact]
    public void ExplicitWireAllowsIndependentLifetime(){
        var prior=Generate();var root=Wire(prior);
        Assert.NotNull(SourceObjectPlanLoader.Load(new(prior.Fighter,root.ToJsonString(),"independent-wire"),null));
    }
    [Theory][InlineData("marker-false")][InlineData("marker-int")][InlineData("dependency")][InlineData("nonpersistent")][InlineData("loop")][InlineData("no-loop")][InlineData("early")][InlineData("late")][InlineData("conditional")][InlineData("no-terminal")][InlineData("postterminal")]
    public void RejectMalformedIndependentLifetime(string fault){
        var prior=Generate();var root=Wire(prior);var d=root["definitions"]![0]!.AsObject();
        var program=d["program"]!.AsObject();var rows=program["controllers"]!.AsArray();var terminal=rows[^1]!;
        switch(fault){
            case "marker-false":root[Marker]=false;break;
            case "marker-int":root[Marker]=1;break;
            case "dependency":root.Remove("repeatOwnedLocalHeaderDefaults");break;
            case "nonpersistent":d.Remove("lifetime");break;
            case "loop":program["objectLoopTick"]=1;break;
            case "no-loop":program.Remove("objectLoopTick");break;
            case "early":terminal["condition"]!["args"]![1]!["value"]="2";break;
            case "late":terminal["condition"]!["args"]![1]!["value"]="3601";break;
            case "conditional":terminal["condition"]!["value"]=">=";break;
            case "no-terminal":rows.RemoveAt(rows.Count-1);break;
            case "postterminal":rows.Add(rows[0]!.DeepClone());break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(prior.Fighter,root.ToJsonString(),fault),null));
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void ActualSourceClockOutlivesAnimationAndRetiresAtAuthoredTick(int seat){
        var doc=Generate("new",out var bindingJson);var(sim,s)=Start(seat,doc);s=At(sim,s,4);
        Assert.Equal(7,Slot(s,seat,36));
        s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        Assert.Equal(5,Slot(s,seat,36));
        var rival=new FighterDefinition("PlainRival",[],[]);var roster=seat==0?new FightRoster(doc.Fighter,rival):new FightRoster(rival,doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(seat==0?doc:null,seat==1?doc:null)!.ForRoster(roster);
        var binding=SpriteBinding.Parse(bindingJson!,JsonNode.Parse(bindingJson!)!["visualId"]!.GetValue<string>());
        var clip=binding.Clips["sourceObject_2201"];Assert.True(clip.Loop);
        var timeline=new SpriteTimeline([1,2],0,clip.Loop);
        foreach(var tick in Enumerable.Range(0,5)){
            var i=Assert.Single(s.SourceObjects!.Instances);Assert.Equal(tick+1,i.StateTicks);
            Assert.Equal(1,i.InstanceId);var pose=Assert.Single(plan.VisualPoses(s));Assert.Equal(tick,pose.AnimationTick);
            Assert.Equal(tick%3==0?0:1,clip.FrameAt(timeline,pose.AnimationTick,2));
            Assert.Equal(tick==4?2:5,Slot(s,seat,36));
            Assert.Equal(tick==4?2:-3,i.Execution.Variables["var(36)"]);
            s=Step(sim,s);
        }
        Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(2,Slot(s,seat,36));
        s=Step(sim,s);Assert.Equal(2,Assert.Single(s.SourceObjects!.Instances).InstanceId);
        Assert.Equal(5,Slot(s,seat,36));
    }

    private static BattleState Pause(BattleState s,int super=0)=>
        new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),
            superPause:super>0?new(0,super,0):default,sourceObjects:s.SourceObjects);
    [Fact]
    public void DualStateAndVisualClocksFreezeAfterOwnPauseBudgetAndThenRetire(){
        var doc=Generate("new");var(sim,s)=Start(0,doc,true);s=At(sim,s,5);
        var roster=new FightRoster(doc.Fighter,doc.Fighter);var plan=SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster);
        void Ages(int age,int pause,int super){
            Assert.Equal(2,s.SourceObjects!.Instances.Count);
            Assert.All(s.SourceObjects.Instances,i=>{
                Assert.Equal(age,i.StateTicks);Assert.Equal(age,i.Flow!.Value.CompletedTicks);
                Assert.Equal(pause,i.PauseClock!.Value.PauseRemaining);Assert.Equal(super,i.PauseClock!.Value.SuperRemaining);
            });
            Assert.All(plan.VisualPoses(s),p=>Assert.Equal(age-1,p.AnimationTick));
        }
        Ages(1,2,1);
        s=Step(sim,Pause(s,2));Ages(2,2,0);
        s=Step(sim,Pause(s,1));Ages(2,2,0);
        s=Step(sim,Pause(s));Ages(3,1,0);
        s=Step(sim,Pause(s));Ages(4,0,0);
        s=Step(sim,Pause(s));Ages(4,0,0);
        s=Step(sim,Pause(s));Ages(4,0,0);
        s=Step(sim,s);Ages(5,0,0);
        Assert.Equal(2,Slot(s,0,36));Assert.Equal(2,Slot(s,1,36));
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,s);Assert.Equal(new[]{3,4},s.SourceObjects!.Instances.Select(i=>i.InstanceId));
    }
    [Theory][InlineData("age")][InlineData("flow")][InlineData("terminal")]
    public void ForgedLiveSnapshotPastIndependentRetirementIsRejected(string fault){
        var doc=Generate("new");var(sim,s)=Start(0,doc);s=At(sim,s,5);
        s=Step(sim,Pause(s,2));s=Step(sim,Pause(s,1));
        s=Step(sim,Pause(s));s=Step(sim,Pause(s));s=Step(sim,Pause(s));s=Step(sim,s);
        var domain=s.SourceObjects!;var i=Assert.Single(domain.Instances);Assert.Equal(5,i.StateTicks);
        var e=i.Execution;var fired=e.FiredTicks.ToArray();
        var forged=fault switch{
            "age"=>i with{StateTicks=6,Flow=i.Flow!.Value with{CompletedTicks=6}},
            "flow"=>i with{Flow=i.Flow!.Value with{CompletedTicks=6}},
            _=>i with{Execution=new SourceActionState(e.MoveId,e.StartedFrame,e.Variables,WithTerminalFired(fired),e.ActiveHitDef,e.MoveType,e.StateType)}
        };
        var obj=new SourceObjectsState(domain.PlanFingerprint,domain.NextInstanceId,[forged],domain.InputModel,domain.CombatModel,domain.RootVariables,domain.PauseClockModel,domain.SpaceModel,domain.MachineModel,domain.FloatMotionModel);
        var state=new BattleState(s.Frame,s.Fighters,s.StateVersion,sourceObjects:obj);
        Assert.Throws<ArgumentException>(()=>sim.Step(state,FrameInput.Empty(state.Frame)));
        static int[] WithTerminalFired(int[] ticks){ticks[^1]=1;return ticks;}
    }
}
