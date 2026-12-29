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
public sealed class R19E8RepeatCreatorTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Fixture=new(()=>Generate("test_r19e8_repeat_creator"));
    private static SourceObjectPlanDocument Generate(string fixture,string mode="--emit"){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e8",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"-B",$"tools/MugenImporter/tests/{fixture}.py",mode,path})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e8");
    }
    private static int Slot(BattleState s,int seat,int n)=>s.SourceObjects!.RootVariables![seat][$"var({n})"];
    private static BattleState Init(int distance=160)=>new(0,[
        FighterState.Create(0,1000,-distance,Facing.Right),FighterState.Create(1,1000,distance,Facing.Left)],BattleState.CurrentStateVersion);
    private static (BattleSimulation,BattleState) Start(int seat,bool dual=false,SourceObjectPlanDocument? source=null){
        var doc=source??Fixture.Value;var rival=dual?doc.Fighter:new FighterDefinition("PlainRival",[],[]);
        var roster=seat==0?new FightRoster(doc.Fighter,rival):new FightRoster(rival,doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(seat==0||dual?doc:null,seat==1||dual?doc:null)!;
        return(new(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster)),Init());
    }
    private static BattleState Step(BattleSimulation sim,BattleState before,InputBits p1=0,InputBits p2=0){
        var input=new FrameInput(before.Frame,p1,p2);
        var after=sim.Step(before,input).State;
        var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(before)),input).State;
        Assert.Equal(BattleCheckpoint.Write(after),BattleCheckpoint.Write(replay));return after;
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void CountObservesBirthBeforeCmdAndRetirementOnlyNextTick(int seat){
        var (sim,s)=Start(seat);
        for(int t=0;t<16;t++){
            var prior=s;
            s=Step(sim,s,t==4&&seat==0?InputBits.LightPunch:0,t==4&&seat==1?InputBits.LightPunch:0);
            if(t<4){Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(0,Slot(s,seat,34));Assert.Equal(0,Slot(s,seat,35));continue;}
            var age=(t-4)%4;
            Assert.Equal(age==0?0:1,Slot(s,seat,34));Assert.Equal(1,Slot(s,seat,35));
            Assert.Equal(9,Slot(s,seat,30));
            if(age==3)Assert.Empty(s.SourceObjects!.Instances);
            else {
                var h=Assert.Single(s.SourceObjects!.Instances);
                Assert.Equal(seat,h.OwnerSeat);Assert.Equal(81,h.SourceId);Assert.Equal(1+(t-4)/4,h.InstanceId);
                Assert.Equal(age+1,h.StateTicks);Assert.Equal(3,h.Execution.Variables["var(30)"]);
                if(age==0)Assert.Equal(prior.Fighter(seat).PositionX,h.WorldPose!.Value.X);
            }
            if(t==4)Assert.EndsWith("State410",s.Fighter(seat).MoveId);
        }
        Assert.Equal(4,s.SourceObjects!.NextInstanceId);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void BirthUsesPreCmdRootPoseNotRootPosAddLaterInPass(int seat){
        var doc=Generate("test_r19e8_repeat_creator","--emit-moving");
        var (sim,s)=Start(seat,source:doc);
        for(int t=0;t<4;t++)s=Step(sim,s);
        var root=s.Fighter(seat);
        s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        Assert.EndsWith("State410",s.Fighter(seat).MoveId);
        Assert.NotEqual(root.PositionX,s.Fighter(seat).PositionX);
        var h=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(root.PositionX,h.WorldPose!.Value.X);
        Assert.Equal(root.Facing,h.Facing);
    }
    [Fact]
    public void PreviousSingleTickCreatorCheckpointsRemainByteStable(){
        var source=Generate("test_r19e7_object_phase");
        var rows=new List<string>();
        foreach(var scenario in new[]{0,1,2}){
            var (sim,state)=Start(scenario==1?1:0,scenario==2,source);
            for(int t=0;t<37;t++){
                InputBits a=0,b=0;
                if(t is 4 or 24){if(scenario!=1)a=InputBits.LightPunch;if(scenario!=0)b=InputBits.LightPunch;}
                state=sim.Step(state,new FrameInput(state.Frame,a,b)).State;
                rows.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(state))).ToLowerInvariant());
            }
        }
        var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Join("\n",rows)+"\n"))).ToLowerInvariant();
        Assert.Equal(111,rows.Count);
        Assert.Equal("dc3841bfc5252fcef41e02c7b156ba3961d020b7043e81a938b4812273b56ca2",digest);
    }
    [Fact]
    public void DualSeatRepeatSameSourceIdWithIndependentPopulation(){
        var (sim,s)=Start(0,true);
        for(int t=0;t<16;t++){
            s=Step(sim,s);
            if(t<4||(t-4)%4==3)Assert.Empty(s.SourceObjects!.Instances);
            else {
                Assert.Equal(2,s.SourceObjects!.Instances.Count);
                Assert.Equal(new[]{0,1},s.SourceObjects.Instances.Select(h=>h.OwnerSeat).Order().ToArray());
                Assert.Equal(2,s.SourceObjects.Instances.Select(h=>h.InstanceId).Distinct().Count());
            }
        }
        Assert.Equal(7,s.SourceObjects!.NextInstanceId);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void PausedAndHitstopRootDoNotReplaceAbsentHelper(int seat){
        var (sim,s)=Start(seat);
        for(int t=0;t<8;t++)s=Step(sim,s);
        Assert.Empty(s.SourceObjects!.Instances);
        var fs=s.Fighters.ToArray();fs[seat]=fs[seat] with{HitstopRemainingFrames=2};
        var hit=new BattleState(s.Frame,fs,s.StateVersion,sourceObjects:s.SourceObjects);
        for(int t=0;t<2;t++){hit=Step(sim,hit);Assert.Empty(hit.SourceObjects!.Instances);}
        hit=Step(sim,hit);Assert.Equal(2,Assert.Single(hit.SourceObjects!.Instances).InstanceId);
        var pause=new BattleState(s.Frame,s.Fighters,s.StateVersion,superPause:new SuperPauseState(1-seat,2,0),sourceObjects:s.SourceObjects);
        for(int t=0;t<2;t++){pause=Step(sim,pause);Assert.Empty(pause.SourceObjects!.Instances);}
        pause=Step(sim,pause);Assert.Equal(2,Assert.Single(pause.SourceObjects!.Instances).InstanceId);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void RootHitstopDoesNotFreezeIndependentIdleHelperOrSpawnEarly(int seat){
        var (sim,s)=Start(seat);
        for(int t=0;t<5;t++)s=Step(sim,s);
        var fs=s.Fighters.ToArray();fs[seat]=fs[seat] with{HitstopRemainingFrames=4};
        s=new BattleState(s.Frame,fs,s.StateVersion,sourceObjects:s.SourceObjects);
        for(int t=0;t<4;t++){
            s=Step(sim,s);
            if(t<2)Assert.Equal(t+2,Assert.Single(s.SourceObjects!.Instances).StateTicks);
            else Assert.Empty(s.SourceObjects!.Instances);
            Assert.Equal(2,s.SourceObjects!.NextInstanceId);
        }
        s=Step(sim,s);
        Assert.Equal(2,Assert.Single(s.SourceObjects!.Instances).InstanceId);
    }
    [Fact]
    public void NewRoundStartsWithNoOldHelperOrAllocatorIdentity(){
        var doc=Fixture.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var side=SourceObjectPlanLoader.Load(doc,doc)!;
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,
            initialStateFactory:r=>new BattleState(0,Init().Fighters,BattleState.CurrentStateVersion,roundTimerRemainingFrames:r.RoundTimerFrames),
            sourceObjectsForRoster:side.ForRoster);
        match.StartMatch();match.StepExact(5);
        Assert.Equal(2,match.CurrentBattleState!.SourceObjects!.Instances.Count);
        match.StepExact(55);Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
        match.StartNextRound();
        Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
        Assert.Equal(1,match.CurrentBattleState!.SourceObjects!.NextInstanceId);
        match.StepExact(5);
        Assert.Equal(new[]{1,2},match.CurrentBattleState!.SourceObjects!.Instances.Select(i=>i.InstanceId).ToArray());
        match.RestartMatch();
        Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
        Assert.Equal(1,match.CurrentBattleState!.SourceObjects!.NextInstanceId);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void ActualRootStrikeCanEndRoundWithoutRetainingOrRespawningHelper(int seat){
        var (sim,s)=Start(seat);
        var fs=Init(24).Fighters.ToArray();fs[1-seat]=fs[1-seat] with{Health=9};
        s=new BattleState(0,fs,BattleState.CurrentStateVersion);
        for(int t=0;t<50&&!s.Round.IsFinished;t++)s=Step(sim,s,t==4&&seat==0?InputBits.LightPunch:0,t==4&&seat==1?InputBits.LightPunch:0);
        Assert.True(s.Round.IsFinished);Assert.Equal(0,s.Fighter(1-seat).Health);
        Assert.Empty(s.SourceObjects!.Instances);
        var next=s.SourceObjects!.NextInstanceId;
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(next,s.SourceObjects!.NextInstanceId);
    }
    [Fact]
    public void ForgedDuplicateOwnedPopulationRejectedBeforeAdvance(){
        var (sim,s)=Start(0);
        for(int t=0;t<5;t++)s=Step(sim,s);
        var domain=s.SourceObjects!;var h=Assert.Single(domain.Instances);
        var fake=new SourceObjectsState(domain.PlanFingerprint,domain.NextInstanceId+1,
            new[]{h,h with{InstanceId=domain.NextInstanceId}},domain.InputModel,domain.CombatModel,
            domain.RootVariables,domain.PauseClockModel,domain.SpaceModel,domain.MachineModel,domain.FloatMotionModel);
        var bad=new BattleState(s.Frame,s.Fighters,s.StateVersion,sourceObjects:fake);
        Assert.Throws<ArgumentException>(()=>sim.Step(bad,FrameInput.Empty(bad.Frame)));
    }
    [Theory][InlineData("no-repeat")][InlineData("false-repeat")][InlineData("no-own-marker")][InlineData("or")]
    [InlineData("wrong-id")][InlineData("generic-id")][InlineData("not-zero")][InlineData("foreign-writer")]
    [InlineData("foreign-cmd")][InlineData("value-count")][InlineData("second-clock")]
    public void RejectsUnsupportedWirePredicates(string fault){
        var doc=Fixture.Value;var root=JsonNode.Parse(doc.Json)!.AsObject();
        var rule=root["spawnRules"]![0]!.AsObject();
        var count=rule["condition"]!["args"]![1]!["args"]![0]!;
        switch(fault){
            case "no-repeat":root.Remove("repeatOwnedRootCreator");break;
            case "false-repeat":root["repeatOwnedRootCreator"]=false;break;
            case "no-own-marker":root.Remove("ownMinusThreeWithRootCreators");break;
            case "or":rule["condition"]!["value"]="||";break;
            case "wrong-id":count["args"]![0]!["value"]="82";break;
            case "generic-id":count["args"]![0]!["value"]="0";break;
            case "not-zero":rule["condition"]!["args"]![1]!["args"]![1]!["value"]="1";break;
            case "foreign-writer":var w=root["globalControllers"]!.AsArray().First(w=>w!["slot"]!.GetValue<string>()=="var(34)"&&w["condition"]!["kind"]!.GetValue<string>()=="binary");w!["condition"]!["args"]![0]!["args"]![0]!["value"]="82";break;
            case "foreign-cmd":root["commandGuards"]![0]!["condition"]!["args"]![1]!["args"]![1]!["args"]![0]!["args"]![0]!["value"]="82";break;
            case "value-count":root["globalControllers"]![0]!["value"]=count.DeepClone();break;
            case "second-clock":rule["pauseClock"]!["pauseMoveTime"]=1;break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(doc.Fighter,root.ToJsonString(),fault),null));
    }
}
