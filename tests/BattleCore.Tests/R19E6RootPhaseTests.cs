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

public sealed class R19E6RootPhaseTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Owned=new(()=>Generate("e6_root_phase"));
    private static readonly Lazy<SourceObjectPlanDocument> ObjectSidecar=new(()=>Generate("e4_root_copy"));

    private static SourceObjectPlanDocument Generate(string fixture)
    {
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e6",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B",$"tools/MugenImporter/tests/test_r19{fixture}.py","--emit",path})info.ArgumentList.Add(arg);
        using var process=Process.Start(info)!;
        string output=process.StandardOutput.ReadToEnd(),error=process.StandardError.ReadToEnd();
        Assert.True(process.WaitForExit(90000));
        Assert.True(process.ExitCode==0,output+error);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),
            File.ReadAllText(Path.Combine(path,"source-object-plan.json")),fixture);
    }

    private static BattleState Init(int? timer=null,int halfDistance=160)=>new(0,[
        FighterState.Create(0,1000,-halfDistance,Facing.Right),FighterState.Create(1,1000,halfDistance,Facing.Left)],
        BattleState.CurrentStateVersion,roundTimerRemainingFrames:timer);
    private static int Slot(BattleState s,int seat,int n)=>s.SourceObjects!.RootVariables![seat][$"var({n})"];
    private static void EmptyObjects(BattleState s){
        Assert.Empty(s.SourceObjects!.Instances);
        Assert.Equal(1,s.SourceObjects.NextInstanceId);
    }
    private static BattleState Step(BattleSimulation sim,BattleState s,FrameInput input){
        var n=sim.Step(s,input).State;
        var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State;
        Assert.Equal(BattleCheckpoint.Write(n),BattleCheckpoint.Write(replay));
        EmptyObjects(n);return n;
    }
    private static (BattleSimulation Sim,BattleState State) Start(int seat,int halfDistance=160){
        var owned=Owned.Value;var rival=new FighterDefinition("PlainRival",[],[]);
        var roster=seat==0?new FightRoster(owned.Fighter,rival):new FightRoster(rival,owned.Fighter);
        var plan=(seat==0?SourceObjectPlanLoader.Load(owned,null):SourceObjectPlanLoader.Load(null,owned))!;
        return(new(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster)),Init(halfDistance:halfDistance));
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void RealRootBankRoutesAndChangesNeutralWithoutAnyObject(int seat){
        var (sim,s)=Start(seat);
        for(int t=1;t<=8;t++){
            s=Step(sim,s,FrameInput.Empty(s.Frame));
            Assert.Equal(t>=5?9:0,Slot(s,seat,30));
            Assert.Equal(t>=5?9:0,Slot(s,seat,32));
            Assert.Equal(t>=5?9:0,Slot(s,seat,33));
            Assert.Equal(t>=6?1:0,Slot(s,seat,31));
            Assert.Equal(t<8?9900:9902,s.Fighter(seat).SourceNeutral!.Animation);
            Assert.Empty(s.SourceObjects!.RootVariables![1-seat]);
        }
        var (cmd,early)=Start(seat);
        early=Step(cmd,early,new FrameInput(0,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0));
        Assert.Null(early.Fighter(seat).MoveId);
        for(int t=1;t<4;t++)early=Step(cmd,early,FrameInput.Empty(early.Frame));
        var entered=Step(cmd,early,new FrameInput(early.Frame,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0));
        Assert.Equal(9,Slot(entered,seat,33));
        Assert.EndsWith("State410",entered.Fighter(seat).MoveId);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void HitPauseWriterTimingAndFullSuperPauseRemainAuthoritative(int seat){
        var (sim,s)=Start(seat);
        for(int t=0;t<4;t++)s=Step(sim,s,FrameInput.Empty(s.Frame));
        var fs=s.Fighters.ToArray();fs[seat]=fs[seat] with{HitstopRemainingFrames=2};
        var hit=new BattleState(s.Frame,fs,s.StateVersion,sourceObjects:s.SourceObjects);
        hit=Step(sim,hit,FrameInput.Empty(hit.Frame));
        Assert.Equal(9,Slot(hit,seat,30));Assert.Equal(9,Slot(hit,seat,32));Assert.Equal(0,Slot(hit,seat,33));
        Assert.Equal(0,Slot(hit,seat,31));
        hit=Step(sim,hit,FrameInput.Empty(hit.Frame));
        Assert.Equal(9,Slot(hit,seat,32));Assert.Equal(0,Slot(hit,seat,33));
        Assert.Equal(0,Slot(hit,seat,31));
        hit=Step(sim,hit,FrameInput.Empty(hit.Frame));Assert.Equal(9,Slot(hit,seat,33));
        Assert.Equal(1,Slot(hit,seat,31));
        var frozen=new BattleState(s.Frame,s.Fighters,s.StateVersion,superPause:new SuperPauseState(1-seat,2,0),sourceObjects:s.SourceObjects);
        for(int t=0;t<2;t++){
            frozen=Step(sim,frozen,FrameInput.Empty(frozen.Frame));
            Assert.Equal(0,Slot(frozen,seat,30));Assert.Equal(0,Slot(frozen,seat,33));
        }
        frozen=Step(sim,frozen,FrameInput.Empty(frozen.Frame));Assert.Equal(9,Slot(frozen,seat,33));
    }

    [Theory][InlineData(0,"hit")][InlineData(1,"hit")][InlineData(0,"guard")][InlineData(1,"guard")]
    [InlineData(0,"whiff")][InlineData(1,"whiff")]
    public void ActualRootAttackConsumesLiveCopyAtHitDefAndRecovers(int seat,string outcome){
        var (sim,s)=Start(seat,outcome=="whiff"?160:24);
        bool entered=false,recovered=false;
        for(int t=0;t<60;t++){
            InputBits p1=0,p2=0;
            if(t==4){if(seat==0)p1=InputBits.LightPunch;else p2=InputBits.LightPunch;}
            if(outcome=="guard" && t>=4){if(seat==0)p2=InputBits.Right;else p1=InputBits.Left;}
            s=Step(sim,s,new FrameInput(s.Frame,p1,p2));
            if(s.Fighter(seat).MoveId is not null)entered=true;
            if(entered && s.Fighter(seat).MoveId is null){recovered=true;break;}
        }
        Assert.True(entered);Assert.True(recovered);
        Assert.Equal(9,Slot(s,seat,33));
        Assert.Equal(outcome switch {"hit"=>991,"guard"=>999,_=>1000},s.Fighter(1-seat).Health);
    }

    [Fact]
    public void TwoIndependentRootOnlySeatsRetainNativeRoundCellsAndRematchResets(){
        var doc=Owned.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var side=SourceObjectPlanLoader.Load(doc,doc)!;
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,
            initialStateFactory:r=>Init(r.RoundTimerFrames),sourceObjectsForRoster:side.ForRoster);
        match.StartMatch();
        for(int seat=0;seat<2;seat++)for(int n=20;n<=33;n++)if(n is 20 or >=30)
            Assert.Equal(0,Slot(match.CurrentBattleState!,seat,n));
        match.StepExact(60);
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        EmptyObjects(match.CurrentBattleState!);
        match.StartNextRound();
        EmptyObjects(match.CurrentBattleState!);
        for(int seat=0;seat<2;seat++){
            Assert.Equal(0,Slot(match.CurrentBattleState!,seat,20));Assert.Equal(0,Slot(match.CurrentBattleState!,seat,30));
            Assert.Equal(1,Slot(match.CurrentBattleState!,seat,31));Assert.Equal(9,Slot(match.CurrentBattleState!,seat,32));Assert.Equal(9,Slot(match.CurrentBattleState!,seat,33));
        }
        match.RestartMatch();
        for(int seat=0;seat<2;seat++)Assert.Equal(0,Slot(match.CurrentBattleState!,seat,33));
    }

    [Theory][InlineData("absent")][InlineData("false")][InlineData("objects")][InlineData("empty-writes")]
    [InlineData("unowned-read")][InlineData("helper-read")][InlineData("remote-input")][InlineData("unknown-fields")]
    public void LoaderRejectsForgedRootOnlyDomains(string fault){
        var d=Owned.Value;var root=JsonNode.Parse(d.Json)!.AsObject();
        switch(fault){
            case "absent":root.Remove("rootOnly");break;
            case "false":root["rootOnly"]=false;break;
            case "objects":root["definitions"]!.AsArray().Add(new JsonObject{["id"]="forged"});break;
            case "empty-writes":root["globalControllers"]=new JsonArray();break;
            case "unowned-read": root["globalControllers"]![0]!["value"]=Node("rootvar","var",Node("number","59"),Node("number","0"),Node("number","1"));break;
            case "helper-read":root["globalControllers"]![0]!["condition"]=Node("numhelper","",Node("number","0"));break;
            case "remote-input":root["globalControllers"]![0]!["condition"]=Node("rootheld","A");break;
            case "unknown-fields":root["winnerWaitFor"]=new JsonObject{["sourceId"]=1};break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(d.Fighter,root.ToJsonString(),fault),null));
    }

    [Fact]
    public void MixedSourceObjectAndRootOnlyRosterRemainsExplicitlyUnsupported(){
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(Owned.Value,ObjectSidecar.Value));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(ObjectSidecar.Value,Owned.Value));
    }

    [Fact]
    public void DirectPlanCannotForgeAnEmptyObjectDomainOrMissingNeutralHost(){
        Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([],[]));
        var number=System.Text.Json.JsonSerializer.SerializeToElement(Node("number","1"));
        var bank=new SourceRootIntegerBank([31],31,"original-control");
        var scope=new SourceRootScope(0,["var(31)"],[new(0,false,"var(31)",number,number)],[],bank,rootOnly:true);
        Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([],[],rootScopes:[scope]));
    }

    [Fact]
    public void ExplicitPhaseWireExecutesBeforeLegacyMinusTwoEvenWithSameOrdinal()
    {
        var doc=Generate("e5_root_only");
        var root=JsonNode.Parse(doc.Json)!.AsObject();
        root["ownMinusThree"]=true;
        var writes=root["globalControllers"]!.AsArray();
        var provider=writes.Single(w=>(string?)w!["slot"]=="var(30)")!;
        provider["phase"]=-3;provider["order"]=0;
        var roster=new FightRoster(doc.Fighter,new FighterDefinition("PlainRival",[],[]));
        var plan=SourceObjectPlanLoader.Load(new(doc.Fighter,root.ToJsonString(),"phase-wire"),null)!;
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster));
        var state=Init();
        for(int t=0;t<5;t++)state=Step(sim,state,FrameInput.Empty(state.Frame));
        Assert.Equal(9,Slot(state,0,32));
        Assert.Equal(9,Slot(state,0,33));
    }

    [Theory][InlineData("no-marker")][InlineData("false-marker")][InlineData("zero")][InlineData("minus-two")][InlineData("fraction")][InlineData("boolean")]
    [InlineData("empty-minus-three")][InlineData("duplicate-minus-two")][InlineData("duplicate-minus-three")]
    public void PhaseWireRejectsAmbiguousOrUnsupportedDomains(string fault)
    {
        var d=Owned.Value;var root=JsonNode.Parse(d.Json)!.AsObject();
        var writes=root["globalControllers"]!.AsArray();
        var first=writes.First(w=>(int?)w!["phase"]==-3)!;
        switch(fault){
            case "no-marker":root.Remove("ownMinusThree");break;
            case "false-marker":root["ownMinusThree"]=false;break;
            case "zero":first["phase"]=0;break;
            case "minus-two":first["phase"]=-2;break;
            case "fraction":first["phase"]=-3.5;break;
            case "boolean":first["phase"]=true;break;
            case "empty-minus-three":int idx=90;foreach(var w in writes.Where(w=>w!["phase"] is not null)){w!.AsObject().Remove("phase");w["order"]=idx++;}break;
            case "duplicate-minus-two":var second=writes.First(w=>w!["phase"] is null)!;writes.Add(second.DeepClone());break;
            case "duplicate-minus-three":writes.Add(first.DeepClone());break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(d.Fighter,root.ToJsonString(),fault),null));
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void OwnPhaseContinuesDuringOrdinaryIncomingHitInTwoOwnedSeats(int attacker)
    {
        var d=Owned.Value;var roster=new FightRoster(d.Fighter,d.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),
            sourceObjects:SourceObjectPlanLoader.Load(d,d)!.ForRoster(roster));
        var s=Init(halfDistance:24);
        bool hit=false;
        for(int t=0;t<36;t++){
            var a=t==4&&attacker==0?InputBits.LightPunch:0;
            var b=t==4&&attacker==1?InputBits.LightPunch:0;
            s=Step(sim,s,new FrameInput(s.Frame,a,b));
            if(s.Fighter(1-attacker).Health<1000){
                hit=true;
                Assert.Equal(9,Slot(s,1-attacker,30));
                Assert.Equal(9,Slot(s,1-attacker,32));
            }
        }
        Assert.True(hit);
        Assert.Equal(991,s.Fighter(1-attacker).Health);
    }

    [Fact]
    public void DirectScopeCannotAttachPhaseWithoutExplicitOwnedDomain()
    {
        var n=System.Text.Json.JsonSerializer.SerializeToElement(Node("number","1"));
        var bank=new SourceRootIntegerBank([31],31,"original-control");
        var old=new SourceRootWrite(0,false,"var(31)",n,n);
        var own=old with {Phase=-3};
        Assert.Throws<ArgumentException>(()=>new SourceRootScope(0,["var(31)"],[old,own],[],bank,rootOnly:true));
        Assert.Throws<ArgumentException>(()=>new SourceRootScope(0,["var(31)"],[old,own],[],bank,ownMinusThree:true));
        Assert.Throws<ArgumentException>(()=>new SourceRootScope(0,["var(31)"],[own],[],bank,rootOnly:true,ownMinusThree:true));
        Assert.Throws<ArgumentException>(()=>new SourceRootScope(0,["var(31)"],[old,own with {Phase=-4}],[],bank,rootOnly:true,ownMinusThree:true));
    }

    [Fact]
    public void LegacyCheckpointTraceIsByteStableAcrossCompilerPhases()
    {
        var rows=new List<string>();
        foreach(string fixture in new[]{"e5_root_only","e4_root_copy"}){
            var d=Generate(fixture);
            for(int seat=0;seat<2;seat++){
                var rival=new FighterDefinition("PlainRival",[],[]);
                var roster=seat==0?new FightRoster(d.Fighter,rival):new FightRoster(rival,d.Fighter);
                var plan=(seat==0?SourceObjectPlanLoader.Load(d,null):SourceObjectPlanLoader.Load(null,d))!;
                var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster));
                var state=Init(halfDistance:24);
                for(int t=0;t<37;t++){
                    InputBits a=0,b=0;
                    if(t is 4 or 24){if(seat==0)a=InputBits.LightPunch;else b=InputBits.LightPunch;}
                    state=sim.Step(state,new FrameInput(state.Frame,a,b)).State;
                    rows.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(state))).ToLowerInvariant());
                }
            }
        }
        string digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Join("\n",rows)+"\n"))).ToLowerInvariant();
        Assert.Equal(148,rows.Count);
        Assert.Equal("fb0b363fb3149feb0d55b7e05917d2910a3a2762b6074cc3136c2ac81a96d837",digest);
    }

    private static JsonObject Node(string kind,string value,params JsonNode[] args)=>new(){
        ["kind"]=kind,["value"]=value,["args"]=new JsonArray(args)};
}
