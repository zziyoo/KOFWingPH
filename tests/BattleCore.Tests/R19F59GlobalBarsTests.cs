using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F59GlobalBarsTests
{
    [Fact]
    public void OldSingleStateNonMachineObjectKeepsItsVerifiedProgramWithoutBarSemantics() {
        using var json=System.Text.Json.JsonDocument.Parse("""
        {"format":1,"state":73,"animation":88,"frameStarts":[0],"initialStateType":"S","initialMoveType":"I",
         "initialVariables":{},"attackOwners":[],"controllers":[]}
        """);
        var original=SourceControllerProgram.Parse(json.RootElement,0,5);
        var ordinary=new SourceObjectDefinition("OwnedPlain",91,original);
        Assert.Same(original,ordinary.Program);Assert.Null(ordinary.Machine);
        Assert.Null(ordinary.Program.BarController);
    }
    private static readonly Lazy<SourceObjectPlanDocument> Active=new(()=>R19F55OpeningInputTests.Generate("input-preintro-config-global-bars-owned"));
    private static readonly Lazy<SourceObjectPlanDocument> Control=new(()=>R19F55OpeningInputTests.Generate("input-preintro-config"));
    private static readonly Lazy<SourceObjectPlanDocument> Zero=new(()=>R19F55OpeningInputTests.Generate("input-preintro-config-global-bars-zero-budget"));
    private static readonly Lazy<SourceObjectPlanDocument> Split=new(()=>R19F55OpeningInputTests.Generate("input-preintro-config-global-bars-split-budget"));
    private static BattleState Start()=>new(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion,roundTimerRemainingFrames:300);
    private static (BattleSimulation,BattleState) Open(bool p1,bool p2,SourceObjectPlanDocument? overrideP1=null,SourceObjectPlanDocument? overrideP2=null) {
        var a=overrideP1??(p1?Active.Value:Control.Value);var b=overrideP2??(p2?Active.Value:Control.Value);
        var roster=new FightRoster(a.Fighter,b.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),
            sourceObjects:SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster),
            sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var state=Start();var timeline=sim.BuildTeamOpening(state,5,3);
        for(int f=0;f<8;f++) {
            var sample=FrameInput.Empty(state.Frame);
            var next=sim.SampleOpeningInput(state,sample,timeline).State;
            Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.SampleOpeningInput(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),sample,timeline).State));
            Assert.Null(next.SourceObjects!.BarAssertion);state=next;
        }
        return (sim,state);
    }
    private static BattleState Tick(BattleSimulation sim,BattleState state) {
        var input=FrameInput.Empty(state.Frame);
        var after=sim.Step(state,input).State;
        Assert.Equal(BattleCheckpoint.Write(after),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State));
        return after;
    }
    [Theory][InlineData(true,false)][InlineData(false,true)][InlineData(true,true)][InlineData(false,false)]
    public void OriginalArchiveExecutesActualOwnerRootWriteAndExpiresWithoutChangingTheOtherHud(bool p1,bool p2) {
        var (sim,state)=Open(p1,p2);
        var hidden=0;var visibleAfter=false;
        for(int i=0;i<28;i++) {
            state=Tick(sim,state);
            bool a=p1 && state.SourceObjects!.RootVariables![0]["var(25)"]==1;
            bool b=p2 && state.SourceObjects!.RootVariables![1]["var(25)"]==1;
            var assertion=state.SourceObjects!.BarAssertion;
            Assert.Equal(a||b,assertion is not null);
            if(assertion is not null){
                hidden++;Assert.Equal(state.Frame-1,assertion.Frame);
                var obj=Assert.Single(state.SourceObjects.Instances,i=>i.InstanceId==assertion.Emitter);
                Assert.Equal(94,obj.SourceId);Assert.True(obj.OwnerSeat==0?a:b);
            }else if(hidden>0)visibleAfter=true;
        }
        if(p1||p2){Assert.Equal(6,hidden);Assert.True(visibleAfter);}else Assert.Equal(0,hidden);
    }
    [Theory][InlineData("ordinary",false,true)][InlineData("ordinary",true,false)]
    [InlineData("super",false,true)][InlineData("super",true,false)]
    [InlineData("overlap",false,false)][InlineData("root-hitstop",true,true)]
    public void RealControllerUsesItsOwnClockInsteadOfTheRootsOrTheLastAssertion(string freeze,bool zero,bool expected) {
        var (sim,state)=Open(true,false,freeze=="overlap"?Split.Value:zero?Zero.Value:Active.Value);
        while(state.Frame<14)state=Tick(sim,state);
        var previous=state.SourceObjects!.BarAssertion;Assert.NotNull(previous);
        var age=state.SourceObjects.Instances.Single(i=>i.InstanceId==previous.Emitter).StateTicks;
        var fighters=state.Fighters.ToArray();
        if(freeze=="root-hitstop")fighters[0]=fighters[0] with {HitstopRemainingFrames=2};
        var frozen=new BattleState(state.Frame,fighters,state.StateVersion,state.Round,state.Projectiles,state.NextProjectileId,
            state.RoundTimerRemainingFrames,state.PendingThrow,
            freeze is "ordinary" or "overlap"?new ScriptedPauseState(2,0,true):state.ScriptedPause,state.ThrowLock,
            freeze is "super" or "overlap"?new SuperPauseState(0,2,0):state.SuperPause,state.RoundOutro,state.SourceObjects);
        var after=Tick(sim,frozen);
        Assert.Equal(expected,after.SourceObjects!.BarAssertion is not null);
        Assert.Equal(age+(expected?1:0),after.SourceObjects.Instances.Single(i=>i.InstanceId==previous.Emitter).StateTicks);
        Assert.Equal(1,after.SourceObjects.RootVariables![0]["var(25)"]);
    }
    [Theory]
    [InlineData(0,"ordinary")][InlineData(1,"ordinary")][InlineData(0,"super")]
    [InlineData(1,"super")][InlineData(0,"overlap")][InlineData(1,"overlap")]
    public void ARealHeldWorldTickCannotAcquireThePriorLocalTickOrEraseItsActualEmission(int seat,string freeze) {
        var (sim,on)=Open(seat==0,seat==1,seat==0?Zero.Value:null,seat==1?Zero.Value:null);
        while(on.Frame<14)on=Tick(sim,on);
        var previous=on.SourceObjects!.BarAssertion;Assert.NotNull(previous);
        var paused=new BattleState(on.Frame,on.Fighters,on.StateVersion,on.Round,on.Projectiles,on.NextProjectileId,
            on.RoundTimerRemainingFrames,on.PendingThrow,freeze is "ordinary" or "overlap"?new ScriptedPauseState(2,0,true):on.ScriptedPause,
            on.ThrowLock,freeze is "super" or "overlap"?new SuperPauseState(0,2,0):on.SuperPause,on.RoundOutro,on.SourceObjects);
        var off=Tick(sim,paused);
        Assert.Null(off.SourceObjects!.BarAssertion);
        var actual=JsonNode.Parse(BattleCheckpoint.Write(on))!;
        int featureFormat=(int)actual["Format"]!;
        var held=JsonNode.Parse(BattleCheckpoint.Write(off))!;
        held["SourceObjects"]!["BarAssertion"]=actual["SourceObjects"]!["BarAssertion"]!.DeepClone();
        held["SourceObjects"]!["BarAssertion"]!["Frame"]=off.Frame-1;held["Format"]=featureFormat;
        Reject(held,off.Frame);
        actual["SourceObjects"]!.AsObject().Remove("BarAssertion");
        Reject(actual,on.Frame);
        actual["Format"]=featureFormat-5120000;Reject(actual,on.Frame);
        void Reject(JsonNode j,int frame)=>Assert.ThrowsAny<Exception>(()=>sim.Step(
            BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(j.ToJsonString())),FrameInput.Empty(frame)));
    }

    [Fact]
    public void AStaleOrUnattributedHudCheckpointIsNotLegal() {
        var (sim,state)=Open(true,false);
        while(state.Frame<14)state=Tick(sim,state);
        var bytes=BattleCheckpoint.Write(state);
        foreach(string attack in new[]{"wrong-frame","legacy-format","negative-id","foreign-producer"}) {
            var node=JsonNode.Parse(bytes)!;var read=node["SourceObjects"]!["BarAssertion"]!;
            if(attack=="wrong-frame")read["Frame"]=state.Frame-2;
            if(attack=="legacy-format")node["Format"]=(int)node["Format"]!-5120000;
            if(attack=="negative-id")read["Emitter"]=-1;
            if(attack=="foreign-producer")read["Emitter"]=state.SourceObjects!.Instances.First(i=>i.OwnerSeat==1).InstanceId;
            Assert.ThrowsAny<Exception>(()=>sim.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(node.ToJsonString())),FrameInput.Empty(state.Frame)));
        }
    }
    [Theory][InlineData("clock")][InlineData("spare-flag")][InlineData("wrong-root-domain")][InlineData("no-actual-provider")][InlineData("unproved-round-carry")]
    public void TypedAdmissionRefusesAnUnprovedRootWriterOrRow(string mutation) {
        var doc=Active.Value;
        var j=JsonNode.Parse(doc.Json)!.AsObject();
        var body=j["definitions"]!.AsArray().Single(d=>(int)d!["sourceId"]! ==94)!;
        var row=body["program"]!["controllers"]!.AsArray().Single(c=>c!["values"]!["nobardisplay"] is not null)!;
        if(mutation=="unproved-round-carry")j["rootNativeIntegers"]!["persistFrom"]=25;
        if(mutation=="clock")row["persistent"]=0;
        if(mutation=="spare-flag")row["values"]!["noautoturn"]=row["values"]!["nobardisplay"]!.DeepClone();
        if(mutation=="wrong-root-domain")row["condition"]!["args"]![0]!["args"]![2]!["value"]="999";
        if(mutation=="no-actual-provider")foreach(var write in j["globalControllers"]!.AsArray().Where(w=>(string?)w!["slot"]=="var(25)"))write!["value"]!["value"]="0";
        var bad=new SourceObjectPlanDocument(doc.Fighter,j.ToJsonString(),mutation);
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(bad,bad)!.ForRoster(new FightRoster(doc.Fighter,doc.Fighter)));
    }
}
