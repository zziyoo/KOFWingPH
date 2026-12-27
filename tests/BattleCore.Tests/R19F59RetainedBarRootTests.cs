using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19F59RetainedBarRootTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Retained=new(()=>R19F55OpeningInputTests.Generate("input-preintro-config-global-bars-retained-pair"));
    private static readonly Lazy<SourceObjectPlanDocument> Control=new(()=>R19F55OpeningInputTests.Generate("input-preintro-config"));
    private static BattleState Start()=>new(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion,roundTimerRemainingFrames:300);
    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void SourcePairExecutesInBothOpeningPhasesThenClearsOnTheFirstOrdinaryLiveRootTick(int seat,bool stop) {
        var a=seat==0?Retained.Value:Control.Value;var b=seat==1?Retained.Value:Control.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),
            sourceObjects:plan,
            sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var state=Start();var timeline=sim.BuildTeamOpening(state,5,3);
        for(int tick=0;tick<11;tick++){
            if(stop && tick==8){
                var fs=state.Fighters.ToArray();fs[seat]=fs[seat] with {HitstopRemainingFrames=2};
                var held=new BattleState(state.Frame,fs,state.StateVersion,state.Round,state.Projectiles,state.NextProjectileId,
                     state.RoundTimerRemainingFrames,state.PendingThrow,state.ScriptedPause,state.ThrowLock,state.SuperPause,
                     state.RoundOutro,state.SourceObjects);
                // Isolate the live -2 cursor on a real previously asserted bank.
                // An unmodified match cannot hit a fighter before its first live
                // tick, and its authoritative opening timeline rightly rejects that.
                var stopped=plan.BeginGlobals(held,FrameInput.Empty(held.Frame));
                Assert.Equal(1,stopped!.View.RootVariables![seat]["var(25)"]);
                var ordinary=plan.BeginGlobals(state,FrameInput.Empty(state.Frame));
                Assert.Equal(0,ordinary!.View.RootVariables![seat]["var(25)"]);
            }
            if(stop && tick==9){
                var fs=state.Fighters.ToArray();fs[seat]=fs[seat] with {HitstopRemainingFrames=2};
                state=new BattleState(state.Frame,fs,state.StateVersion,state.Round,state.Projectiles,state.NextProjectileId,
                     state.RoundTimerRemainingFrames,state.PendingThrow,state.ScriptedPause,state.ThrowLock,state.SuperPause,
                     state.RoundOutro,state.SourceObjects);
            }
            var input=FrameInput.Empty(state.Frame);
            BattleState Advance(BattleState s)=>tick<8?sim.SampleOpeningInput(s,input,timeline).State:sim.Step(s,input).State;
            var next=Advance(state);
            Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(Advance(BattleCheckpoint.Read(BattleCheckpoint.Write(state)))));
            bool on=tick<8;
            Assert.Equal(on?1:0,next.SourceObjects!.RootVariables![seat]["var(25)"]);
            Assert.Equal(on,next.SourceObjects.BarAssertion is not null);
            if(next.SourceObjects.BarAssertion is {} asserted)Assert.Equal(seat,next.SourceObjects.Instances.Single(o=>o.InstanceId==asserted.Emitter).OwnerSeat);
            state=next;
        }
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void OwnedNativeRoundBoundaryCarriesOnlyContinuingSeatBeforeEitherAuthoredWriteRuns(int seat) {
        var doc=Retained.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,
            sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var initial=Start();var opening=sim.BuildTeamOpening(initial,5,3);
        var actual=sim.SampleOpeningInput(initial,FrameInput.Empty(0),opening).State;
        Assert.All(actual.SourceObjects!.RootVariables!,b=>Assert.Equal(1,b["var(25)"]));
        var carry=sim.InitializeNativeRootRound(Start(),actual,plan,1<<seat);
        Assert.Equal(1,carry.SourceObjects!.RootVariables![seat]["var(25)"]);
        Assert.Equal(0,carry.SourceObjects.RootVariables![1-seat]["var(25)"]);
        Assert.Empty(carry.SourceObjects.Instances);Assert.Null(carry.SourceObjects.BarAssertion);
        var fresh=sim.InitializeNativeRootRound(Start());
        Assert.All(fresh.SourceObjects!.RootVariables!,b=>Assert.Equal(0,b["var(25)"]));
    }
    [Theory][InlineData("order")][InlineData("flag")][InlineData("bounds")][InlineData("unconditional")]
    public void TypedRetainedBranchDoesNotTrustGuessedOrderFlagsOrIntervals(string defect){
        var doc=Retained.Value;var j=JsonNode.Parse(doc.Json)!.AsObject();
        var w=j["globalControllers"]!.AsArray().Where(w=>(string?)w!["slot"]=="var(25)").Select(w=>w!).ToArray();
        if(defect=="order"){int i=(int)w[0]["order"]!;w[0]["order"]=(int)w[1]["order"]!;w[1]["order"]=i;}
        if(defect=="flag")w[1]["ignoreHitPause"]=false;
        if(defect=="bounds")w[1]["condition"]!["args"]![1]!["args"]![1]!["value"]="3";
        if(defect=="unconditional")w[1]["condition"]=w[0]["condition"]!.DeepClone();
        var bad=new SourceObjectPlanDocument(doc.Fighter,j.ToJsonString(),defect);
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(bad,Control.Value)!.ForRoster(new FightRoster(doc.Fighter,Control.Value.Fighter)));
    }
}
