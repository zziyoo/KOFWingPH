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
public sealed class R19E18NonretiringNeutralTests
{
    const string Marker="repeatOwnedLocalNonretiringNeutral";
    private static SourceObjectPlanDocument Generate(bool old=false){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e18",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var a in new[]{"-B",old?"tools/MugenImporter/tests/test_r19e16_retained_outro.py":"tools/MugenImporter/tests/test_r19e18_nonretiring_neutral.py","--emit",path})info.ArgumentList.Add(a);
        using var p=Process.Start(info)!;var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e18");
    }
    private static readonly Lazy<SourceObjectPlanDocument> New=new(()=>Generate());
    private static readonly Lazy<SourceObjectPlanDocument> Old=new(()=>Generate(true));
    private static JsonNode Number(int n)=>new JsonObject{["kind"]="number",["value"]=n.ToString(System.Globalization.CultureInfo.InvariantCulture),["args"]=new JsonArray()};
    private static JsonNode Clock(int n)=>new JsonObject{["kind"]="binary",["value"]="=",["args"]=new JsonArray(new JsonObject{["kind"]="symbol",["value"]="time",["args"]=new JsonArray()},Number(n))};
    private static JsonNode Write(int t,int n)=>new JsonObject{["kind"]="varset",["condition"]=Clock(t),["persistent"]=1,["ignoreHitPause"]=false,["values"]=new JsonObject{["var(36)"]=Number(n)}};
    [Fact]
    public void DirectWireNonretiringIsAdmittedOnlyUnderOwnMarker(){
        var r=JsonNode.Parse(Old.Value.Json)!.AsObject();r[Marker]=true;
        var body=r["definitions"]![0]!["program"]!;
        body["initialVariables"]=new JsonObject{["var(36)"]=0};
        body["controllers"]=new JsonArray(Write(0,-3),Write(3600,17));
        Assert.NotNull(SourceObjectPlanLoader.Load(new(Old.Value.Fighter,r.ToJsonString(),"exact"),null));
        r.Remove(Marker);
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(Old.Value.Fighter,r.ToJsonString(),"unmarked"),null));
    }
    private static (FightRoster,SourceObjectPlan) Roster(SourceObjectPlanDocument doc){
        var r=new FightRoster(doc.Fighter,doc.Fighter);
        return(r,SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(r));
    }
    private static BattleState Initial(int attacker,int? timer=null)=>new(0,[
        FighterState.Create(0,1000,-24,Facing.Right) with {Health=attacker==0?1000:10},
        FighterState.Create(1,1000,24,Facing.Left) with {Health=attacker==1?1000:10}],BattleState.CurrentStateVersion,roundTimerRemainingFrames:timer);
    private static BattleState Step(BattleSimulation sim,BattleState s,InputBits a=0,InputBits b=0,bool replay=false){
        var input=new FrameInput(s.Frame,a,b);var next=sim.Step(s,input).State;
        if(replay)Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));
        return next;
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void LateLocalWritesAndActualKOAfterAge3600RetainThenRebuild(int attacker){
        var(r,p)=Roster(New.Value);
        var sim=new BattleSimulation(r,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:p);
        var s=Initial(attacker);
        var(r0,p0)=Roster(Old.Value);
        var control=new BattleSimulation(r0,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:p0);
        var old=Initial(attacker);
        for(int t=0;t<3610;t++){
            if(t is 8 or 9 or 10){
                s=new(s.Frame,s.Fighters,s.StateVersion,s.Round,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
                old=new(old.Frame,old.Fighters,old.StateVersion,old.Round,scriptedPause:new(1,0,true),sourceObjects:old.SourceObjects);
            }
            s=Step(sim,s,replay:t is 5 or 8 or 10 or 3599 or 3608 or 3609);
            old=Step(control,old);
            Assert.Equal(old.Round,s.Round);
        }
        Assert.Equal(2,s.SourceObjects!.Instances.Count);
        Assert.All(s.SourceObjects.Instances,h=>{
            Assert.True(h.StateTicks>3600);Assert.Equal(h.StateTicks,h.Flow!.Value.CompletedTicks);
            Assert.Equal(5,h.Execution.Variables["var(36)"]);Assert.Equal(17,h.Execution.Variables["var(13)"]);
            Assert.Equal(new[]{0,4,4,5,3600},h.Execution.FiredTicks);
        });
        var ids=s.SourceObjects.Instances.Select(i=>i.InstanceId).ToArray();var age=s.SourceObjects.Instances[0].StateTicks;
        s=new(s.Frame,s.Fighters,s.StateVersion,s.Round,superPause:new(attacker,3,0),sourceObjects:s.SourceObjects);
        old=new(old.Frame,old.Fighters,old.StateVersion,old.Round,superPause:new(attacker,3,0),sourceObjects:old.SourceObjects);
        for(int t=0;t<3;t++){
            s=Step(sim,s,replay:true);old=Step(control,old);
            Assert.All(s.SourceObjects!.Instances,h=>{
                Assert.Equal(age+1,h.StateTicks);
                Assert.Equal(0,h.PauseClock!.Value.SuperRemaining);
            });
        }
        age=s.SourceObjects!.Instances[0].StateTicks;
        for(int t=0;t<400&&!s.Round.IsFinished;t++){
            var a=t==0&&attacker==0?InputBits.HeavyPunch:0;
            var b=t==0&&attacker==1?InputBits.HeavyPunch:0;
            s=Step(sim,s,a,b,replay:true);old=Step(control,old,a,b);
            Assert.Equal(old.Round,s.Round);Assert.Equal(old.RoundOutro,s.RoundOutro);
            Assert.Equal(ids,s.SourceObjects!.Instances.Select(h=>h.InstanceId));
        }
        Assert.True(s.Round.IsFinished);Assert.Equal(0,s.Fighter(1-attacker).Health);
        Assert.True(s.SourceObjects!.Instances[0].StateTicks>age);
        var finished=Step(sim,s,replay:true);
        Assert.Equal(s.SourceObjects.Instances[0].StateTicks,finished.SourceObjects!.Instances[0].StateTicks);

        var match=new MatchSession(new MatchRules(roundTimeSeconds:90),(_,_)=>r,
            initialStateFactory:rules=>Initial(attacker,rules.RoundTimerFrames),stageFactory:_=>new StageDefinition(-640,640,0,1),
            roundEndOutro:true,sourceObjectsForRoster:_=>p);
        match.StartMatch();match.StepExact(3610);
        Assert.All(match.CurrentBattleState!.SourceObjects!.Instances,h=>Assert.True(h.StateTicks>3600));
        match.StepExact(400,frame=>new FrameInput(frame,frame==3610&&attacker==0?InputBits.HeavyPunch:0,frame==3610&&attacker==1?InputBits.HeavyPunch:0));
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);Assert.Equal(2,match.CurrentBattleState!.SourceObjects!.Instances.Count);
        match.StartNextRound();Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
        match.StepExact(5);Assert.All(match.CurrentBattleState!.SourceObjects!.Instances,h=>{
            Assert.Equal(1,h.StateTicks);Assert.Equal(0,h.Execution.Variables["var(13)"]);
        });
    }

    [Fact]
    public void TimeoutAndForgedLateFiringAreChecked(){
        var(r,p)=Roster(New.Value);
        var sim=new BattleSimulation(r,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:p);
        var s=Initial(0,3615);
        for(int i=0;i<3610;i++)s=Step(sim,s,replay:s.Frame is 4 or 3605 or 3609);
        Assert.False(s.Round.IsFinished);
        Assert.Equal(2,s.SourceObjects!.Instances.Count);
        var h=s.SourceObjects.Instances[0];Assert.True(h.StateTicks>3600);
        Assert.Equal(17,h.Execution.Variables["var(13)"]);
        var domain=s.SourceObjects;
        BattleState Forge(int tick,bool wrongValue=false,int site=4,bool wrongFlow=false){
            var fired=h.Execution.FiredTicks.ToArray();fired[site]=tick;
            var vars=h.Execution.Variables.ToDictionary();if(wrongValue)vars["var(13)"]=0;
            var execution=new SourceActionState(null,h.Execution.StartedFrame,vars,fired,-1,"I","S");
            var altered=new SourceObjectsState(domain.PlanFingerprint,domain.NextInstanceId,[h with{Execution=execution,Flow=wrongFlow?h.Flow!.Value with{CompletedTicks=h.StateTicks+1}:h.Flow},domain.Instances[1]],
                domain.InputModel,domain.CombatModel,domain.RootVariables,domain.PauseClockModel,domain.SpaceModel,domain.MachineModel,domain.FloatMotionModel){PhaseModel=true};
            return new(s.Frame,s.Fighters,s.StateVersion,s.Round,roundTimerRemainingFrames:s.RoundTimerRemainingFrames,sourceObjects:altered);
        }
        Assert.Throws<ArgumentException>(()=>sim.Step(Forge(3599),FrameInput.Empty(s.Frame)));
        Assert.Throws<ArgumentException>(()=>sim.Step(Forge(-1,true),FrameInput.Empty(s.Frame)));
        Assert.Throws<ArgumentException>(()=>sim.Step(Forge(-1,site:3),FrameInput.Empty(s.Frame)));
        Assert.Throws<ArgumentException>(()=>sim.Step(Forge(3600,wrongFlow:true),FrameInput.Empty(s.Frame)));
        for(int i=0;i<5;i++)s=Step(sim,s,replay:true);
        Assert.True(s.Round.IsFinished);Assert.Equal(RoundEndReason.TimeOver,s.Round.Reason);
    }
    [Theory][InlineData("missing-marker")][InlineData("false")][InlineData("dependency")][InlineData("terminal")][InlineData("nonliteral")][InlineData("unbounded-clock")][InlineData("always")][InlineData("parent")]
    public void RejectUnprovedWire(string fault){
        var r=JsonNode.Parse(New.Value.Json)!.AsObject();var rows=r["definitions"]![0]!["program"]!["controllers"]!.AsArray();
        switch(fault){
            case "missing-marker":r.Remove(Marker);break;
            case "false":r[Marker]=false;break;
            case "dependency":r.Remove("repeatOwnedLocalRetainedOutro");break;
            case "terminal":rows.Add(new JsonObject{["kind"]="terminal",["condition"]=Clock(3600),["persistent"]=1,["ignoreHitPause"]=false,["values"]=new JsonObject()});break;
            case "nonliteral":rows[0]!["values"]!["var(36)"]=new JsonObject{["kind"]="symbol",["value"]="time",["args"]=new JsonArray()};break;
            case "unbounded-clock":rows[4]!["condition"]=Clock(3601);break;
            case "always":rows[0]!["condition"]=Number(1);break;
            case "parent":rows[0]!["kind"]="parentvarset";break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(New.Value.Fighter,r.ToJsonString(),fault),null));
    }

    [Fact]
    public void PriorE18CheckpointCorpusRemainsExact(){
        var(r,p)=Roster(New.Value);var rows=new List<string>();
        foreach(int scenario in new[]{0,1,2}){
            var sim=new BattleSimulation(r,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:p);
            var s=Initial(scenario==1?1:0,scenario==2?32:null);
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
        Assert.Equal("88928c271993322a786153cd7b2bf43671ae64308ce8b3c98756ffd98ab3b01b",digest);
    }
}
