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
public sealed class R19E16RetainedOutroTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Long=new(()=>Generate(false));
    private static readonly Lazy<SourceObjectPlanDocument> Short=new(()=>Generate(true));
    private static SourceObjectPlanDocument Generate(bool shortLife,bool verdictBirth=false,bool explicitDefaultPreserve=false){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e16",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"-B","tools/MugenImporter/tests/test_r19e16_retained_outro.py",verdictBirth?"--emit-verdict":explicitDefaultPreserve?"--emit-preserve-zero":shortLife?"--emit-short":"--emit",path})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e16");
    }
    private static BattleState Initial(int attacker,int? timer=null)=>new(0,[
        FighterState.Create(0,1000,-24,Facing.Right) with {Health=attacker==0?1000:10},
        FighterState.Create(1,1000,24,Facing.Left) with {Health=attacker==1?1000:10}],BattleState.CurrentStateVersion,roundTimerRemainingFrames:timer);
    private static (FightRoster,SourceObjectPlan) Roster(SourceObjectPlanDocument doc){
        var roster=new FightRoster(doc.Fighter,doc.Fighter);
        return(roster,SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
    }
    private static SourceObjectPlanDocument Legacy(SourceObjectPlanDocument doc){
        var r=JsonNode.Parse(doc.Json)!.AsObject();r.Remove("repeatOwnedLocalRetainedOutro");
        r["definitions"]![0]!.AsObject().Remove("runtimePhases");
        JsonNode Strip(JsonNode n){
            var arr=n["args"]!.AsArray();
            if(n["value"]!.GetValue<string>()=="&&" && arr.Count==2){
                if(IsGate(arr[0]!))return Strip(arr[1]!);
                if(IsGate(arr[1]!))return Strip(arr[0]!);
                var c=n.DeepClone();c["args"]=new JsonArray(Strip(arr[0]!),Strip(arr[1]!));return c;
            }
            return n.DeepClone();
        }
        bool IsGate(JsonNode n)=>n["kind"]!.GetValue<string>()=="binary"&&n["value"]!.GetValue<string>()=="="&&
            n["args"]![0]!["kind"]!.GetValue<string>()=="symbol"&&n["args"]![0]!["value"]!.GetValue<string>()=="roundstate";
        foreach(var w in r["globalControllers"]!.AsArray())w!["condition"]=Strip(w["condition"]!);
        var rule=r["spawnRules"]![0]!;rule["condition"]=Strip(rule["condition"]!);
        return new(doc.Fighter,r.ToJsonString(),"legacy-control");
    }
    private static BattleState Step(BattleSimulation sim,BattleState s,InputBits p1=0,InputBits p2=0){
        var input=new FrameInput(s.Frame,p1,p2);
        var next=sim.Step(s,input).State;
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));return next;
    }
    private static InputBits Punch(int seat,int intended,int tick)=>seat==intended&&tick==7?InputBits.HeavyPunch:0;

    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void ActualKORetainsBothOwnersAndDoesNotExtendTheRound(int attacker,bool shortLife){
        var doc=shortLife?Short.Value:Long.Value;var (roster,plan)=Roster(doc);
        var (_,oldPlan)=Roster(Legacy(doc));
        var stage=new StageDefinition(-640,640,0,1);
        var sim=new BattleSimulation(roster,stage,playRoundEndOutro:true,sourceObjects:plan);
        var control=new BattleSimulation(roster,stage,playRoundEndOutro:true,sourceObjects:oldPlan);
        var s=Initial(attacker);var old=Initial(attacker);
        bool ko=false,retired=false;int[] ids=[];int outroTicks=0;
        for(int t=0;t<400;t++){
            var before=s;var a=Punch(0,attacker,t);var b=Punch(1,attacker,t);
            s=Step(sim,s,a,b);old=Step(control,old,a,b);
            Assert.Equal(old.Round,s.Round);Assert.Equal(old.RoundOutro,s.RoundOutro);
            if(s.Frame==5){
                ids=s.SourceObjects!.Instances.Select(i=>i.InstanceId).ToArray();
                Assert.Equal(2,ids.Length);
            }
            if(s.RoundOutro.IsActive){
                ko=true;outroTicks++;
                Assert.Equal(0,s.Fighter(1-attacker).Health);
                Assert.Empty(old.SourceObjects!.Instances);
                var live=s.SourceObjects!.Instances;
                if(live.Count==0){retired=true;Assert.True(shortLife);}
                else{
                    Assert.Equal(ids,live.Select(i=>i.InstanceId));
                    Assert.All(live,i=>{
                        var earlier=before.SourceObjects!.Instances.Single(h=>h.InstanceId==i.InstanceId);
                        Assert.Equal(earlier.StateTicks+1,i.StateTicks);
                        Assert.Equal(i.StateTicks,i.Flow!.Value.CompletedTicks);
                        Assert.Equal(i.OwnerSeat==0?-7:13,i.Execution.Variables["var(12)"]);
                    });
                }
            }
            if(s.Round.IsFinished){
                Assert.True(ko);Assert.True(outroTicks>1);
                Assert.Equal(shortLife,retired);
                if(shortLife)Assert.Empty(s.SourceObjects!.Instances);
                else Assert.Equal(ids,s.SourceObjects!.Instances.Select(i=>i.InstanceId));
                var frozen=Step(sim,s);
                Assert.Equal(s.SourceObjects!.Instances.Select(i=>i.StateTicks),frozen.SourceObjects!.Instances.Select(i=>i.StateTicks));
                return;
            }
        }
        Assert.Fail("Round did not finish within existing bound.");
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void BirthAcceptedOnActualVerdictTickRunsEvenForLosingOwner(int attacker){
        var doc=Generate(false,verdictBirth:true);var(roster,plan)=Roster(doc);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:plan);
        var s=Initial(attacker);
        for(int t=0;t<12;t++){
            s=Step(sim,s,Punch(0,attacker,t),Punch(1,attacker,t));
            if(t<11)Assert.Empty(s.SourceObjects!.Instances);
        }
        Assert.True(s.RoundOutro.IsActive);Assert.Equal(11,s.RoundOutro.StartFrame);
        Assert.Equal(0,s.Fighter(1-attacker).Health);
        Assert.Equal(2,s.SourceObjects!.Instances.Count);
        Assert.All(s.SourceObjects.Instances,h=>{
            Assert.Equal(11,h.CreatedFrame);Assert.Equal(1,h.StateTicks);
            Assert.Equal(h.OwnerSeat==0?-7:13,h.Execution.Variables["var(12)"]);
        });
        s=Step(sim,s);Assert.All(s.SourceObjects!.Instances,h=>Assert.Equal(2,h.StateTicks));
    }
    [Fact]
    public void OutroPauseBudgetsAreIndependentAndRetainedActorsNeverBlockExit(){
        var(roster,plan)=Roster(Long.Value);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:plan);
        var s=Initial(0);
        for(int t=0;t<12;t++)s=Step(sim,s,Punch(0,0,t));
        Assert.True(s.RoundOutro.IsActive);
        int age=s.SourceObjects!.Instances[0].StateTicks;
        void Check(int expected,int pause,int super){
            Assert.All(s.SourceObjects!.Instances,h=>{
                Assert.Equal(age+expected,h.StateTicks);
                Assert.Equal(pause,h.PauseClock!.Value.PauseRemaining);
                Assert.Equal(super,h.PauseClock!.Value.SuperRemaining);
            });
        }
        BattleState Pause(int super=0)=>new(s.Frame,s.Fighters,s.StateVersion,s.Round,
            roundOutro:s.RoundOutro,scriptedPause:new(1,0,true),
            superPause:super>0?new(0,super,0):default,sourceObjects:s.SourceObjects);
        Check(0,2,1);s=Step(sim,Pause(2));Check(1,2,0);
        s=Step(sim,Pause(1));Check(1,2,0);
        s=Step(sim,Pause());Check(2,1,0);
        s=Step(sim,Pause());Check(3,0,0);
        s=Step(sim,Pause());Check(3,0,0);
        s=Step(sim,s);Check(4,0,0);
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster,sourceObjects:plan));
    }
    [Fact]
    public void StandaloneSuperPauseInActualOutroConsumesOnlyOwnBudget(){
        var(roster,plan)=Roster(Long.Value);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:plan);
        var s=Initial(1);
        for(int t=0;t<12;t++)s=Step(sim,s,0,Punch(1,1,t));
        Assert.True(s.RoundOutro.IsActive);
        int age=s.SourceObjects!.Instances[0].StateTicks;
        s=new BattleState(s.Frame,s.Fighters,s.StateVersion,s.Round,roundOutro:s.RoundOutro,
            superPause:new(0,3,0),sourceObjects:s.SourceObjects);
        for(int i=0;i<3;i++){
            s=Step(sim,s);
            Assert.Equal(2-i,s.SuperPause.RemainingFrames);
            Assert.All(s.SourceObjects!.Instances,h=>{
                Assert.Equal(age+1,h.StateTicks);
                Assert.Equal(0,h.PauseClock!.Value.SuperRemaining);
                Assert.Equal(2,h.PauseClock!.Value.PauseRemaining);
            });
        }
        s=Step(sim,s);Assert.All(s.SourceObjects!.Instances,h=>Assert.Equal(age+2,h.StateTicks));
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void ActualMatchRoundResetClearsRetainedIdentitiesAndBanks(int attacker){
        var(roster,plan)=Roster(Long.Value);
        var match=new MatchSession(new MatchRules(roundTimeSeconds:30),(_,_)=>roster,
            initialStateFactory:r=>Initial(attacker,r.RoundTimerFrames),stageFactory:_=>new StageDefinition(-640,640,0,1),
            roundEndOutro:true,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.StepExact(400,frame=>new FrameInput(frame,Punch(0,attacker,frame),Punch(1,attacker,frame)));
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        Assert.Equal(2,match.CurrentBattleState!.SourceObjects!.Instances.Count);
        match.StartNextRound();
        Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
        Assert.Equal(1,match.CurrentBattleState.SourceObjects.NextInstanceId);
        match.StepExact(5);
        Assert.Equal(new[]{1,2},match.CurrentBattleState!.SourceObjects!.Instances.Select(x=>x.InstanceId));
        Assert.All(match.CurrentBattleState.SourceObjects.Instances,h=>{
            Assert.Equal(1,h.StateTicks);
            Assert.Equal(0,h.Execution.Variables["var(13)"]);
        });
    }
    [Fact]
    public void ClockTimeoutKeepsOnlyMarkedNeutralUntilMatchReset(){
        var(roster,plan)=Roster(Long.Value);var sim=new BattleSimulation(roster,
            new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:plan);
        var s=Initial(0,12);
        for(int t=0;t<12;t++)s=Step(sim,s);
        Assert.True(s.Round.IsFinished);Assert.Equal(RoundEndReason.TimeOver,s.Round.Reason);
        Assert.Equal(2,s.SourceObjects!.Instances.Count);
        Assert.All(s.SourceObjects.Instances,h=>Assert.Equal(8,h.StateTicks));
        var frozen=Step(sim,s);Assert.All(frozen.SourceObjects!.Instances,h=>Assert.Equal(8,h.StateTicks));
        var domain=s.SourceObjects;
        SourceObjectsState Forged(SourceObjectPhases mask)=>new(domain.PlanFingerprint,domain.NextInstanceId,
            domain.Instances.Select(h=>h with {Continuation=mask}).ToArray(),domain.InputModel,domain.CombatModel,
            domain.RootVariables,domain.PauseClockModel,domain.SpaceModel,domain.MachineModel,domain.FloatMotionModel){PhaseModel=true};
        Assert.Throws<ArgumentException>(()=>new BattleState(s.Frame,s.Fighters,s.StateVersion,s.Round,
            roundTimerRemainingFrames:s.RoundTimerRemainingFrames,sourceObjects:Forged(SourceObjectPhases.Battle|SourceObjectPhases.RoundOutro)));
        Assert.Throws<ArgumentException>(()=>new BattleState(s.Frame,s.Fighters,s.StateVersion,s.Round,
            roundTimerRemainingFrames:s.RoundTimerRemainingFrames,sourceObjects:Forged(SourceObjectPhases.Battle|SourceObjectPhases.RetainUntilReset)));
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster,training:new TrainingRules(),playRoundEndOutro:true,sourceObjects:plan));
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void ExplicitDefaultPreserveHasIdenticalActualRoundResetAndReplay(int attacker){
        var doc=Generate(false,explicitDefaultPreserve:true);
        var(r,p)=Roster(doc);var(r0,p0)=Roster(Long.Value);
        MatchSession Match(FightRoster roster,SourceObjectPlan plan)=>new(new MatchRules(roundTimeSeconds:30),(_,_)=>roster,
            initialStateFactory:rules=>Initial(attacker,rules.RoundTimerFrames),stageFactory:_=>new StageDefinition(-640,640,0,1),
            roundEndOutro:true,sourceObjectsForRoster:_=>plan);
        var explicitZero=Match(r,p);var omitted=Match(r0,p0);
        explicitZero.StartMatch();omitted.StartMatch();
        for(int i=0;i<400&&explicitZero.State.Phase!=MatchPhase.BetweenRounds;i++){
            FrameInput Input(int frame)=>new(frame,Punch(0,attacker,frame),Punch(1,attacker,frame));
            explicitZero.StepExact(1,Input);omitted.StepExact(1,Input);
            Assert.Equal(omitted.State.Phase,explicitZero.State.Phase);
            Assert.Equal(BattleCheckpoint.Write(omitted.CurrentBattleState!),BattleCheckpoint.Write(explicitZero.CurrentBattleState!));
        }
        Assert.Equal(MatchPhase.BetweenRounds,explicitZero.State.Phase);
        Assert.Equal(2,explicitZero.CurrentBattleState!.SourceObjects!.Instances.Count);
        explicitZero.StartNextRound();omitted.StartNextRound();
        Assert.Empty(explicitZero.CurrentBattleState!.SourceObjects!.Instances);
        Assert.Equal(BattleCheckpoint.Write(omitted.CurrentBattleState!),BattleCheckpoint.Write(explicitZero.CurrentBattleState!));
        for(int i=0;i<37;i++){
            explicitZero.StepExact(1);omitted.StepExact(1);
            Assert.Equal(BattleCheckpoint.Write(omitted.CurrentBattleState!),BattleCheckpoint.Write(explicitZero.CurrentBattleState!));
        }
        Assert.Equal(new[]{1,2},explicitZero.CurrentBattleState!.SourceObjects!.Instances.Select(x=>x.InstanceId));
    }

    [Fact]
    public void PriorE17RetainedCheckpointCorpusRemainsExact(){
        var doc=Long.Value;var(roster,plan)=Roster(doc);
        var rows=new List<string>();
        foreach(var scenario in new[]{0,1,2}){
            var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),
                playRoundEndOutro:true,sourceObjects:plan);
            var s=Initial(scenario==1?1:0,scenario==2?32:null);
            for(int t=0;t<37;t++){
                if(t is 6 or 24 or 25 && !s.Round.IsFinished)s=new(s.Frame,s.Fighters,s.StateVersion,s.Round,
                    roundTimerRemainingFrames:s.RoundTimerRemainingFrames,roundOutro:s.RoundOutro,
                    scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
                s=Step(sim,s,scenario==0?Punch(0,0,t):0,scenario==1?Punch(1,1,t):0);
                rows.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(s))).ToLowerInvariant());
            }
        }
        Assert.Equal(111,rows.Count);
        var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Join("\n",rows)+"\n"))).ToLowerInvariant();
        Assert.Equal("40ea87c3d3a495f8af96bbd62941df0caf228be7299ba9bb236495fd95d98a82",digest);
    }

    [Fact]
    public void PriorE15CheckpointCorpusRemainsExact(){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e15-control",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"-B","tools/MugenImporter/tests/test_r19e15_parent_select.py","--emit",path})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        var doc=new SourceObjectPlanDocument(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e15-control");
        var rows=new List<string>();
        foreach(var scenario in new[]{0,1,2}){
            var rival=scenario==2?doc.Fighter:new FighterDefinition("PlainRival",[],[]);
            var roster=scenario==1?new FightRoster(rival,doc.Fighter):new FightRoster(doc.Fighter,rival);
            var plan=SourceObjectPlanLoader.Load(scenario!=1?doc:null,scenario!=0?doc:null)!;
            var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster));
            var s=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
            for(int t=0;t<37;t++){
                if(t is 6 or 24 or 25)s=new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
                InputBits a=0,b=0;if(t is 4 or 20){if(scenario!=1)a=InputBits.LightPunch;if(scenario!=0)b=InputBits.LightPunch;}
                s=Step(sim,s,a,b);
                rows.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(s))).ToLowerInvariant());
            }
        }
        Assert.Equal(111,rows.Count);
        var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Join("\n",rows)+"\n"))).ToLowerInvariant();
        Assert.Equal("327ceb2144b7c42f07333410d6e5e12dd312ba0df33b2d51fce3d51c04c45b30",digest);
    }
    [Theory][InlineData("marker")][InlineData("dependency")][InlineData("phase")][InlineData("duplicate-phase")][InlineData("winner-phase")][InlineData("creator")][InlineData("writer")][InlineData("parent")]
    public void RejectUnprovedRetainedWire(string fault){
        var doc=Long.Value;var r=JsonNode.Parse(doc.Json)!.AsObject();
        var d=r["definitions"]![0]!;var rule=r["spawnRules"]![0]!;
        JsonNode One()=>JsonNode.Parse("{\"kind\":\"number\",\"value\":\"1\",\"args\":[]}")!;
        switch(fault){
            case "marker":r.Remove("repeatOwnedLocalRetainedOutro");break;
            case "dependency":r.Remove("repeatOwnedLocalParentSelect");break;
            case "phase":d["runtimePhases"]=new JsonArray("Battle","RoundOutro");break;
            case "duplicate-phase":d["runtimePhases"]=new JsonArray("Battle","RoundOutro","RetainUntilReset","RetainUntilReset");break;
            case "winner-phase":d["runtimePhases"]=new JsonArray("Battle","RoundOutro","WinnerOutro","RetainUntilReset");break;
            case "creator":rule["condition"]=One();break;
            case "writer":r["globalControllers"]![0]!["condition"]=One();break;
            case "parent":d["program"]!["controllers"]![0]!["kind"]="parentvarset";break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(doc.Fighter,r.ToJsonString(),fault),null));
    }
}
