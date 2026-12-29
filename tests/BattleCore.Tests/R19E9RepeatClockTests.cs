using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public sealed class R19E9RepeatClockTests
{
    private static SourceObjectPlanDocument Generate(string? mode=null){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e9",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"-B",mode is null?"tools/MugenImporter/tests/test_r19e8_repeat_creator.py":"tools/MugenImporter/tests/test_r19e9_repeat_clock.py","--emit"})
            info.ArgumentList.Add(arg);
        if(mode is not null)info.ArgumentList.Add(mode);
        info.ArgumentList.Add(path);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e9");
    }
    private static readonly Lazy<SourceObjectPlanDocument> Old=new(()=>Generate());
    private static readonly Lazy<SourceObjectPlanDocument> Finite=new(()=>Generate("finite"));
    private static readonly Lazy<SourceObjectPlanDocument> Signed=new(()=>Generate("signed"));
    private static readonly Lazy<SourceObjectPlanDocument> Ignore=new(()=>Generate("ignore"));
    private static int Slot(BattleState s,int seat,int n)=>s.SourceObjects!.RootVariables![seat][$"var({n})"];
    private static (BattleSimulation,BattleState) Start(int seat,SourceObjectPlanDocument doc,bool dual=false,FighterDefinition? customRival=null){
        var rival=dual?doc.Fighter:customRival??new FighterDefinition("PlainRival",[],[]);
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
    private static BattleState At(BattleSimulation sim,BattleState s,int frame){
        while(s.Frame<frame)s=Step(sim,s);return s;
    }
    private static BattleState Pause(BattleState s,bool ordinary=true,int super=0)=>
        new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:ordinary?new(1,0,true):default,
            superPause:super>0?new(0,super,0):default,sourceObjects:s.SourceObjects);
    private static void Check(BattleState s,int age,int pause,int super,int identity=1){
        var h=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(identity,h.InstanceId);Assert.Equal(age,h.StateTicks);
        Assert.Equal(pause,h.PauseClock!.Value.PauseRemaining);Assert.Equal(super,h.PauseClock!.Value.SuperRemaining);
    }
    [Fact]
    public void PreviousRepeatControllerCheckpointsStayByteStable(){
        var rows=new List<string>();
        foreach(var scenario in new[]{0,1,2}){
            var (sim,s)=Start(scenario==1?1:0,Old.Value,scenario==2);
            for(int t=0;t<37;t++){
                InputBits a=0,b=0;
                if(t is 4 or 24){if(scenario!=1)a=InputBits.LightPunch;if(scenario!=0)b=InputBits.LightPunch;}
                s=Step(sim,s,a,b);
                rows.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(s))).ToLowerInvariant());
            }
        }
        var bytes=System.Text.Encoding.ASCII.GetBytes(string.Join("\n",rows)+"\n");
        Assert.Equal(111,rows.Count);
        Assert.Equal("25189339c4a8e0f81208d85f252544528e521ebe6f009f06b781b6f49fd22b4f",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant());
    }
    [Fact]
    public void WireAcceptsExplicitClockScopeAndRetainsOldDefaults(){
        var old=Old.Value;var root=JsonNode.Parse(old.Json)!.AsObject();
        root["repeatOwnedRootCreatorClock"]=true;
        root["spawnRules"]![0]!["pauseClock"]!["pauseMoveTime"]=2;
        root["spawnRules"]![0]!["pauseClock"]!["superMoveTime"]=1;
        var doc=new SourceObjectPlanDocument(old.Fighter,root.ToJsonString(),"wire-clock");
        var (sim,s)=Start(0,doc);
        Check(At(sim,s,5),1,2,1);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void FiniteClockConsumesOnlyActiveBudgetAndRootCannotReplaceDuringFreeze(int seat){
        var (sim,s)=Start(seat,Finite.Value);s=At(sim,s,5);
        Check(s,1,2,1);var before=Slot(s,seat,34);var after=Slot(s,seat,35);
        s=Step(sim,Pause(s,true,2));Check(s,2,2,0);
        s=Step(sim,Pause(s,true,1));Check(s,2,2,0);
        s=Step(sim,Pause(s));Check(s,3,1,0);
        s=Step(sim,Pause(s));Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,Pause(s));Assert.Empty(s.SourceObjects!.Instances);
        Assert.Equal(before,Slot(s,seat,34));Assert.Equal(after,Slot(s,seat,35));
        Assert.Equal(2,s.SourceObjects.NextInstanceId);
        s=Step(sim,s);Check(s,1,2,1,2);
        Assert.Equal(0,Slot(s,seat,34));Assert.Equal(1,Slot(s,seat,35));
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void ActualRivalSuperRequestCommitsSameFrameBirthBeforeSpendingCredit(int seat){
        var rival=new FighterDefinition("PlainRival",[new("sup",[],InputBits.HeavyPunch)],
            [new("sup","sup",4,2,2,superPause:new(2,0))]);
        var (sim,s)=Start(seat,Finite.Value,customRival:rival);s=At(sim,s,4);
        s=Step(sim,s,seat==1?InputBits.HeavyPunch:0,seat==0?InputBits.HeavyPunch:0);
        Assert.True(s.SuperPause.IsActive);Check(s,1,2,1);
        s=Step(sim,s);Check(s,2,2,0);
        s=Step(sim,s);Check(s,2,2,0);Assert.False(s.SuperPause.IsActive);
        s=Step(sim,s);Check(s,3,2,0);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void NegativeBudgetRemainsExactAndIntMaxActuallyDebits(int seat){
        var (sim,s)=Start(seat,Signed.Value);s=At(sim,s,5);Check(s,1,-2,int.MaxValue);
        s=Step(sim,Pause(s,true,1));Check(s,2,-2,int.MaxValue-1);
        s=Step(sim,Pause(s));Check(s,3,-2,int.MaxValue-1);
        s=Step(sim,Pause(s));Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,s);Check(s,1,-2,int.MaxValue,2);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void OrdinaryRootHitstopDoesNotGrantCreatorButExplicitIgnoreDoes(int seat){
        foreach(var allowed in new[]{false,true}){
            var (sim,s)=Start(seat,allowed?Ignore.Value:Finite.Value);s=At(sim,s,8);
            Assert.Empty(s.SourceObjects!.Instances);
            var fs=s.Fighters.ToArray();fs[seat]=fs[seat] with{HitstopRemainingFrames=2};
            s=new(s.Frame,fs,s.StateVersion,sourceObjects:s.SourceObjects);
            // Global pause wins over ignorehitpause.
            s=Step(sim,Pause(s));Assert.Empty(s.SourceObjects!.Instances);
            s=Step(sim,s);
            if(allowed)Check(s,1,2,1,2);else Assert.Empty(s.SourceObjects!.Instances);
            // Ordinary surrounding root writes still do not run.
            Assert.Equal(1,Slot(s,seat,34));Assert.Equal(1,Slot(s,seat,35));
            s=Step(sim,s);
            if(allowed)Check(s,2,2,1,2);else Assert.Empty(s.SourceObjects!.Instances);
            s=Step(sim,s);
            Check(s,allowed?3:1,2,1,2);
        }
    }
    [Fact]
    public void DualIndependentBudgetsAndCheckpointRejectsForgedBalance(){
        var (sim,s)=Start(0,Signed.Value,true);s=At(sim,s,5);
        s=Step(sim,Pause(s,true,1));
        Assert.Equal(2,s.SourceObjects!.Instances.Count);
        Assert.All(s.SourceObjects.Instances,h=>{
            Assert.Equal(2,h.StateTicks);Assert.Equal(-2,h.PauseClock!.Value.PauseRemaining);
            Assert.Equal(int.MaxValue-1,h.PauseClock!.Value.SuperRemaining);
        });
        var d=s.SourceObjects;var first=d.Instances[0];
        foreach(var invalid in new[]{first.PauseClock!.Value with{PauseRemaining=-1},first.PauseClock!.Value with{SuperRemaining=-1}}){
            var forged=new SourceObjectsState(d.PlanFingerprint,d.NextInstanceId,
                 new[]{first with{PauseClock=invalid},d.Instances[1]},d.InputModel,d.CombatModel,
                 d.RootVariables,d.PauseClockModel,d.SpaceModel,d.MachineModel,d.FloatMotionModel);
            var bad=new BattleState(s.Frame,s.Fighters,s.StateVersion,sourceObjects:forged);
            Assert.Throws<ArgumentException>(()=>sim.Step(bad,FrameInput.Empty(bad.Frame)));
        }
    }
    [Theory][InlineData("missing-repeat")][InlineData("false")][InlineData("number")][InlineData("missing-clock")]
    [InlineData("legacy-clock")][InlineData("legacy-ignore")][InlineData("body-ignore")]
    public void IncompatibleMarkersAndBodyAuthorityReject(string fault){
        var doc=Old.Value;var root=JsonNode.Parse(doc.Json)!.AsObject();
        root["repeatOwnedRootCreatorClock"]=true;
        var rule=root["spawnRules"]![0]!.AsObject();
        rule["pauseClock"]!["pauseMoveTime"]=2;
        switch(fault){
            case "missing-repeat":root.Remove("repeatOwnedRootCreator");break;
            case "false":root["repeatOwnedRootCreatorClock"]=false;break;
            case "number":root["repeatOwnedRootCreatorClock"]=1;break;
            case "missing-clock":rule.Remove("pauseClock");break;
            case "legacy-clock":root.Remove("repeatOwnedRootCreatorClock");break;
            case "legacy-ignore":root.Remove("repeatOwnedRootCreatorClock");rule["pauseClock"]!["pauseMoveTime"]=0;rule["ignoreHitPause"]=true;break;
            case "body-ignore":root["definitions"]![0]!["program"]!["controllers"]![0]!["ignoreHitPause"]=true;break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(doc.Fighter,root.ToJsonString(),fault),null));
    }
}
