using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F59OwnHitEligibilityTests
{
    private static object Atom(string value,string kind="number")=>new {kind,value,args=Array.Empty<object>()};
    private static SourceObjectDefinition Definition(string id,bool filter,bool always=false,int duration=1,int slot=0,
        int stateMask=7,int classMask=511,bool ignorePause=false,bool twice=false)
    {
        object row=new {kind="nothitby",persistent=1,ignoreHitPause=ignorePause,
            condition=always?Atom("1"):new {kind="binary",value="=",args=new[]{Atom("time","symbol"),Atom("1")}},
            values=new {slot=Atom(slot.ToString()),duration=Atom(duration.ToString()),
                stateMask=Atom(stateMask.ToString()),classMask=Atom(classMask.ToString())}};
        var controllers=filter?(twice?new[]{row,row}:new[]{row}):Array.Empty<object>();
        var program=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new {format=1,state=702,
            animation=981,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",
            initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),controllers}),4);
        return new(id,91,program,persistentLifetime:true,header:new("S","I","N"),presentation:true);
    }

    [Theory][InlineData(0,0)][InlineData(1,0)][InlineData(0,1)][InlineData(1,1)]
    public void AuthoredSlotFiresOnItsOwnEligibleTickAndResumesWithoutChangingGeometry(int owner,int budget)
    {
        var fighter=new FighterDefinition("slot",[new("freeze",[],InputBits.HeavyPunch)],
            [new("freeze","freeze",4,2,2,superPause:new SuperPauseDefinition(2,0))]);
        var filtered=Definition("filtered",true);
        var plain=Definition("plain",false);
        var plan=new SourceObjectPlan([filtered,plain],
            [SourceObjectSpawnRule.OnRoundStart(owner,"filtered").WithPauseClock(new(0,budget)).WithSpace(new(0,0)),
             SourceObjectSpawnRule.OnRoundStart(1-owner,"plain").WithPauseClock(new(0,1)).WithSpace(new(0,0))]);
        var sim=new BattleSimulation(new FightRoster(fighter,fighter),sourceObjects:plan);
        var state=sim.Step(BattleState.CreateDefault(),FrameInput.Empty(0)).State;
        SourceObjectInstance Actor(BattleState s)=>Assert.Single(s.SourceObjects!.Instances,i=>i.OwnerSeat==owner);
        void Verify(BattleState s,int tick,bool active) {
            var actor=Actor(s);
            Assert.Equal(tick,actor.StateTicks);
            Assert.Equal(active,actor.Execution.FiredTicks[0]==tick-1);
            var activeMask=filtered.Program.ActiveOwnHitFilter(actor);
            Assert.Equal(active,activeMask.HasValue);
            if(activeMask is {} mask)Assert.True(mask.Excludes("C","A,SA"));
            Assert.Equal(2,plan.VisualPoses(s).Count);
            Assert.All(s.SourceObjects!.Instances,i=>Assert.Null(i.Combat));
            var peer=s.SourceObjects!.Instances.Single(i=>i.OwnerSeat!=owner);
            Assert.Empty(peer.Execution.FiredTicks);
            Assert.Null(plain.Program.ActiveOwnHitFilter(peer));
        }
        Verify(state,1,false);
        int snapshotVersion=state.StateVersion;
        state=sim.Step(state,new(state.Frame,owner==0?InputBits.None:InputBits.HeavyPunch,
            owner==0?InputBits.HeavyPunch:InputBits.None)).State;
        Assert.True(state.SuperPause.IsActive);
        Verify(state,2,true);
        var restore=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        int freezes=0;
        while(state.SuperPause.IsActive) {
            var input=FrameInput.Empty(state.Frame);
            state=sim.Step(state,input).State;
            restore=sim.Step(restore,input).State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(restore));
            Assert.Equal(snapshotVersion,state.StateVersion);
            Verify(state,budget==0?2:3,budget==0);
            Assert.True(++freezes<=2);
        }
        Assert.Equal(2,freezes);
        state=sim.Step(state,FrameInput.Empty(state.Frame)).State;
        Verify(state,3+budget,false);
        Assert.Equal(1,Actor(state).Execution.FiredTicks[0]);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void UnconditionalDefaultSlotRefreshesAtEveryActualLocalTick(int owner)
    {
        var plan=new SourceObjectPlan([Definition("continuous",true,always:true)],
            [SourceObjectSpawnRule.OnRoundStart(owner,"continuous").WithPauseClock(new(0,0)).WithSpace(new(0,0))]);
        var sim=new BattleSimulation(sourceObjects:plan);
        var state=BattleState.CreateDefault();
        for(int i=1;i<=5;i++){
            state=sim.Step(state,FrameInput.Empty(state.Frame)).State;
            var actor=Assert.Single(state.SourceObjects!.Instances);
            Assert.Equal((owner,i,i-1),(actor.OwnerSeat,actor.StateTicks,Assert.Single(actor.Execution.FiredTicks)));
        }
    }

    [Fact]
    public void AnUnclockedHostDoesNotSilentlyBecomeAnIndependentProtectedInstance()=>
        Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([Definition("outside",true)],
            [SourceObjectSpawnRule.OnRoundStart(0,"outside").WithSpace(new(0,0))]));

    [Theory][InlineData(2,0,7,511,false,false)][InlineData(1,1,7,511,false,false)]
    [InlineData(1,0,0,0,false,false)][InlineData(1,0,8,511,false,false)]
    [InlineData(1,0,7,512,false,false)][InlineData(1,0,7,511,true,false)]
    [InlineData(1,0,7,511,false,true)]
    public void TypedLoaderRejectsExtraSlotsDurationsMasksOrWriters(int duration,int slot,int states,int classes,bool ignore,bool twice)=>
        Assert.Throws<ArgumentException>(()=>Definition("outside",true,duration:duration,slot:slot,
            stateMask:states,classMask:classes,ignorePause:ignore,twice:twice));
}
