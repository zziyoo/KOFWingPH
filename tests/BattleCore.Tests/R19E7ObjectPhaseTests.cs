using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public sealed class R19E7ObjectPhaseTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Fixture=new(()=>Generate("--emit"));
    private static readonly Lazy<SourceObjectPlanDocument> BeforeCopy=new(()=>Generate("--emit-before-copy"));
    private static SourceObjectPlanDocument Generate(string mode,string fixture="test_r19e7_object_phase"){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e7",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"-B",$"tools/MugenImporter/tests/{fixture}.py",mode,path})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e7");
    }
    private static int Slot(BattleState s,int seat,int n)=>s.SourceObjects!.RootVariables![seat][$"var({n})"];
    private static BattleState Init(int distance=160)=>new(0,[
        FighterState.Create(0,1000,-distance,Facing.Right),FighterState.Create(1,1000,distance,Facing.Left)],BattleState.CurrentStateVersion);
    private static (BattleSimulation,BattleState) Start(int seat,int distance=160,bool dual=false,bool beforeCopy=false){
        var doc=beforeCopy?BeforeCopy.Value:Fixture.Value;var rival=dual?doc.Fighter:new FighterDefinition("PlainRival",[],[]);
        var roster=seat==0?new FightRoster(doc.Fighter,rival):new FightRoster(rival,doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(seat==0||dual?doc:null,seat==1||dual?doc:null)!;
        return(new(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster)),Init(distance));
    }
    private static BattleState Step(BattleSimulation sim,BattleState before,FrameInput input){
        var after=sim.Step(before,input).State;
        var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(before)),input).State;
        Assert.Equal(BattleCheckpoint.Write(after),BattleCheckpoint.Write(replay));return after;
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void MinusThreeThenCopyThenRealGlobalCreatorAndCommandInSamePass(int seat){
        var (sim,s)=Start(seat);
        for(int t=0;t<4;t++){
            s=Step(sim,s,FrameInput.Empty(s.Frame));Assert.Empty(s.SourceObjects!.Instances);
        }
        s=Step(sim,s,new FrameInput(s.Frame,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0));
        Assert.EndsWith("State410",s.Fighter(seat).MoveId);
        Assert.Equal(9,Slot(s,seat,30));Assert.Equal(9,Slot(s,seat,32));Assert.Equal(9,Slot(s,seat,33));
        var helper=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(seat,helper.OwnerSeat);Assert.Equal(81,helper.SourceId);
        Assert.Equal(1,helper.InstanceId);Assert.Equal(1,helper.StateTicks);Assert.Equal(3,helper.Execution.Variables["var(30)"]);
        bool local=false,retired=false;
        for(int t=0;t<10;t++){
            s=Step(sim,s,FrameInput.Empty(s.Frame));
            Assert.Equal(9,Slot(s,seat,30));
            if(s.SourceObjects!.Instances.Count==0){retired=true;break;}
            var child=Assert.Single(s.SourceObjects.Instances);
            Assert.Equal(1,child.InstanceId);
            if(child.Execution.Variables.GetValueOrDefault("var(30)")==3)local=true;
        }
        Assert.True(local);Assert.True(retired);Assert.Equal(2,s.SourceObjects!.NextInstanceId);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void EarlierCreatorIsNotMovedPastSamePhaseCopy(int seat){
        var (sim,s)=Start(seat,beforeCopy:true);
        for(int t=0;t<5;t++)s=Step(sim,s,FrameInput.Empty(s.Frame));
        Assert.Equal(9,Slot(s,seat,32));
        Assert.Empty(s.SourceObjects!.Instances);
        Assert.Equal(1,s.SourceObjects.NextInstanceId);
    }
    [Theory][InlineData(0,"hit")][InlineData(1,"hit")][InlineData(0,"guard")][InlineData(1,"guard")]
    [InlineData(0,"whiff")][InlineData(1,"whiff")]
    public void ActualRootStrikeStillUsesTheNewBankWithAnIndependentHelper(int seat,string outcome){
        var (sim,s)=Start(seat,outcome=="whiff"?160:24);
        bool entered=false,recovered=false,born=false;
        for(int t=0;t<60;t++){
            InputBits a=0,b=0;
            if(t==4){if(seat==0)a=InputBits.LightPunch;else b=InputBits.LightPunch;}
            if(outcome=="guard" && t>=4){if(seat==0)b=InputBits.Right;else a=InputBits.Left;}
            s=Step(sim,s,new FrameInput(s.Frame,a,b));
            if(s.SourceObjects!.NextInstanceId==2)born=true;
            if(s.Fighter(seat).MoveId is not null)entered=true;
            if(entered && s.Fighter(seat).MoveId is null){recovered=true;break;}
        }
        Assert.True(born);Assert.True(entered);Assert.True(recovered);
        Assert.Equal(outcome switch {"hit"=>991,"guard"=>999,_=>1000},s.Fighter(1-seat).Health);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void LiveHelperZeroBudgetsFreezeAndResume(int seat){
        var (sim,s)=Start(seat);
        for(int t=0;t<5;t++)s=Step(sim,s,FrameInput.Empty(s.Frame));
        var born=Assert.Single(s.SourceObjects!.Instances);
        var frozen=new BattleState(s.Frame,s.Fighters,s.StateVersion,superPause:new SuperPauseState(1-seat,2,0),sourceObjects:s.SourceObjects);
        for(int t=0;t<2;t++){
            frozen=Step(sim,frozen,FrameInput.Empty(frozen.Frame));
            var h=Assert.Single(frozen.SourceObjects!.Instances);
            Assert.Equal(born.InstanceId,h.InstanceId);Assert.Equal(born.StateTicks,h.StateTicks);
        }
        frozen=Step(sim,frozen,FrameInput.Empty(frozen.Frame));
        Assert.Equal(born.StateTicks+1,Assert.Single(frozen.SourceObjects!.Instances).StateTicks);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void HitPauseAndGlobalFreezeDoNotAllowOrdinaryCreator(int seat){
        var (sim,s)=Start(seat);
        for(int t=0;t<4;t++)s=Step(sim,s,FrameInput.Empty(s.Frame));
        var fs=s.Fighters.ToArray();fs[seat]=fs[seat] with{HitstopRemainingFrames=2};
        var hit=new BattleState(s.Frame,fs,s.StateVersion,sourceObjects:s.SourceObjects);
        hit=Step(sim,hit,FrameInput.Empty(hit.Frame));
        Assert.Equal(9,Slot(hit,seat,30));Assert.Equal(9,Slot(hit,seat,32));Assert.Empty(hit.SourceObjects!.Instances);
        var frozen=new BattleState(s.Frame,s.Fighters,s.StateVersion,superPause:new SuperPauseState(1-seat,2,0),sourceObjects:s.SourceObjects);
        frozen=Step(sim,frozen,FrameInput.Empty(frozen.Frame));
        Assert.Equal(0,Slot(frozen,seat,30));Assert.Empty(frozen.SourceObjects!.Instances);
    }
    [Fact]
    public void TwoSeatsCreateIndependentIdentitiesAndLocalBanks(){
        var (sim,s)=Start(0,dual:true);
        for(int t=0;t<5;t++)s=Step(sim,s,FrameInput.Empty(s.Frame));
        Assert.Equal(2,s.SourceObjects!.Instances.Count);
        Assert.Equal(new[]{0,1},s.SourceObjects.Instances.Select(i=>i.OwnerSeat).Order().ToArray());
        Assert.Equal(2,s.SourceObjects.Instances.Select(i=>i.InstanceId).Distinct().Count());
        for(int t=0;t<6;t++)s=Step(sim,s,FrameInput.Empty(s.Frame));
        Assert.Empty(s.SourceObjects!.Instances);
        Assert.Equal(9,Slot(s,0,30));Assert.Equal(9,Slot(s,1,30));
    }
    [Fact]
    public void PreviousOwnMinusThreeRootCheckpointsRemainByteStable(){
        var d=Generate("--emit","test_r19e6_root_phase");
        var rows=new List<string>();
        for(int seat=0;seat<2;seat++){
            var rival=new FighterDefinition("PlainRival",[],[]);
            var roster=seat==0?new FightRoster(d.Fighter,rival):new FightRoster(rival,d.Fighter);
            var plan=(seat==0?SourceObjectPlanLoader.Load(d,null):SourceObjectPlanLoader.Load(null,d))!;
            var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster));
            var state=Init(24);
            for(int t=0;t<37;t++){
                InputBits a=0,b=0;
                if(t is 4 or 24){if(seat==0)a=InputBits.LightPunch;else b=InputBits.LightPunch;}
                state=sim.Step(state,new FrameInput(state.Frame,a,b)).State;
                rows.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(state))).ToLowerInvariant());
            }
        }
        var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Join("\n",rows)+"\n"))).ToLowerInvariant();
        Assert.Equal(74,rows.Count);
        Assert.Equal("98052fd6d0a3ce13b3d14af1afc1cd61d7290a2181db74d03eb38b90b24edfc2",digest);
    }
    [Theory][InlineData("no-marker")][InlineData("false-marker")][InlineData("root-only")][InlineData("nonzero-clock")]
    [InlineData("no-clock")][InlineData("wrong-phase")][InlineData("duplicate-rule")][InlineData("parent-write")][InlineData("global-foreign-read")][InlineData("broad-birth")][InlineData("creator-hitpause")][InlineData("helper-root-read")][InlineData("nonzero-local-birth")][InlineData("malformed-gate")]
    public void RejectsOutOfScopeCreatorOrBank(string fault){
        var doc=Fixture.Value;var root=JsonNode.Parse(doc.Json)!.AsObject();
        var rule=root["spawnRules"]![0]!.AsObject();
        switch(fault){
            case "no-marker":root.Remove("ownMinusThreeWithRootCreators");break;
            case "false-marker":root["ownMinusThreeWithRootCreators"]=false;break;
            case "root-only":root["rootOnly"]=true;break;
            case "nonzero-clock":rule["pauseClock"]!["pauseMoveTime"]=1;break;
            case "no-clock":rule.Remove("pauseClock");break;
            case "wrong-phase":rule["phase"]="RoundStart";break;
            case "duplicate-rule":root["spawnRules"]!.AsArray().Add(rule.DeepClone());break;
            case "parent-write":root["definitions"]![0]!["program"]!["controllers"]![0]!["kind"]="parentvarset";break;
            case "malformed-gate":rule["condition"]=new JsonObject();break;
            case "broad-birth":rule["condition"]!["value"]="||";break;
            case "creator-hitpause":rule["ignoreHitPause"]=true;break;
            case "nonzero-local-birth":root["definitions"]![0]!["program"]!["initialVariables"]!["var(30)"]=7;break;
            case "helper-root-read":root["definitions"]![0]!["program"]!["controllers"]![0]!["condition"]=new JsonObject{["kind"]="symbol",["value"]="roundstate",["args"]=new JsonArray()};break;
            case "global-foreign-read":root["globalControllers"]![0]!["condition"]=new JsonObject{["kind"]="numhelper",["value"]="",["args"]=new JsonArray(new JsonObject{["kind"]="number",["value"]="81",["args"]=new JsonArray()})};break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(doc.Fighter,root.ToJsonString(),fault),null));
    }
}
