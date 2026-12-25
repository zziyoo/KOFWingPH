using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F59OwnProjectionTests
{
    private static object Atom(string value,string kind="number")=>new {kind,value,args=Array.Empty<object>()};

    private static SourceObjectDefinition Actor(string id,bool pair,bool effects=false)
    {
        object AtOne(string kind,object values)=>new {kind,persistent=1,ignoreHitPause=false,
            condition=new {kind="binary",value="=",args=new[]{Atom("time","symbol"),Atom("1")}},values};
        var controllers=new List<object>();
        if(pair)controllers.Add(AtOne("assertspecial",new Dictionary<string,object>{{"invisible",Atom("1")},{"noshadow",Atom("1")}}));
        if(effects) {
            controllers.Add(AtOne("playsnd",new Dictionary<string,object>{{"group",Atom("12")},{"number",Atom("8")},{"channel",Atom("0")}}));
            controllers.Add(AtOne("explod",R19F34ExplodTests.Spec(lifetime:-1,bind:0,ignore:false)
                .ToDictionary(x=>x.Key,x=>R19F34ExplodTests.N(x.Value))));
        }
        var code=new {format=1,state=680,animation=981,frameStarts=new[]{0},
            initialStateType="S",initialMoveType="I",initialVariables=new Dictionary<string,int>(),
            attackOwners=Array.Empty<int>(),controllers};
        var p=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(code),4);
        return new(id,91,p,persistentLifetime:true,header:new("S","I","N"),presentation:true);
    }

    [Theory][InlineData(0,0)][InlineData(1,0)][InlineData(0,1)][InlineData(1,1)]
    public void TimedOwnProjectionFollowsItsOwnRealSuperPauseBudgetAndCheckpoint(int hiddenSeat,int ownBudget)
    {
        var rosterFighter=new FighterDefinition("projection",[new("freeze",[],InputBits.HeavyPunch)],
            [new("freeze","freeze",4,2,2,superPause:new SuperPauseDefinition(2,0))]);
        var roster=new FightRoster(rosterFighter,rosterFighter);
        var plan=new SourceObjectPlan([Actor("suppressed",true),Actor("visible",false)],
            [SourceObjectSpawnRule.OnRoundStart(hiddenSeat,"suppressed").WithPauseClock(new(0,ownBudget)).WithSpace(new(0,0)),
             SourceObjectSpawnRule.OnRoundStart(1-hiddenSeat,"visible").WithPauseClock(new(0,1)).WithSpace(new(0,0))]);
        var sim=new BattleSimulation(roster,sourceObjects:plan);
        var state=sim.Step(BattleState.CreateDefault(),FrameInput.Empty(0)).State;
        Assert.Equal(2,plan.VisualPoses(state).Count);
        int checkpointVersion=state.StateVersion;
        state=sim.Step(state,new(state.Frame,hiddenSeat==0?InputBits.None:InputBits.HeavyPunch,
            hiddenSeat==0?InputBits.HeavyPunch:InputBits.None)).State;
        Assert.True(state.SuperPause.IsActive);
        void AssertVisibility(BattleState s,bool suspended) {
            var actor=Assert.Single(s.SourceObjects!.Instances,o=>o.OwnerSeat==hiddenSeat);
            Assert.Equal(suspended?2:3,actor.StateTicks);
            Assert.Equal(checkpointVersion,s.StateVersion);
            var visible=plan.VisualPoses(s);
            Assert.Contains(visible,p=>p.OwnerSeat==1-hiddenSeat);
            Assert.Equal(!suspended,visible.Any(p=>p.InstanceId==actor.InstanceId));
        }
        AssertVisibility(state,true);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        int count=0;
        while(state.SuperPause.IsActive) {
            var input=FrameInput.Empty(state.Frame);
            state=sim.Step(state,input).State;
            restored=sim.Step(restored,input).State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(restored));
            AssertVisibility(state,ownBudget==0);
            Assert.True(++count<=2);
        }
        Assert.Equal(2,count);
        state=sim.Step(state,FrameInput.Empty(state.Frame)).State;
        Assert.Equal(2,plan.VisualPoses(state).Count);
        Assert.Equal(3+ownBudget,state.SourceObjects!.Instances.Single(o=>o.OwnerSeat==hiddenSeat).StateTicks);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void HiddenBodyDoesNotSuppressItsActualCommittedSoundOrExplod(int owner)
    {
        var plan=new SourceObjectPlan([Actor("suppressed",true,effects:true),Actor("ordinary",false)],
            [SourceObjectSpawnRule.OnRoundStart(owner,"suppressed").WithPauseClock(new(0,0)).WithSpace(new(0,0)),
             SourceObjectSpawnRule.OnRoundStart(1-owner,"ordinary").WithPauseClock(new(0,0)).WithSpace(new(0,0))]);
        var sim=new BattleSimulation(sourceObjects:plan);
        var state=sim.Step(BattleState.CreateDefault(),FrameInput.Empty(0)).State;
        Assert.Equal(2,plan.VisualPoses(state).Count);
        state=sim.Step(state,FrameInput.Empty(state.Frame)).State;
        var actor=Assert.Single(state.SourceObjects!.Instances,o=>o.OwnerSeat==owner);
        Assert.DoesNotContain(plan.VisualPoses(state),p=>p.InstanceId==actor.InstanceId);
        Assert.Equal(1-owner,Assert.Single(plan.VisualPoses(state)).OwnerSeat);
        var sound=Assert.Single(state.SourceObjects.Signals!);
        Assert.Equal((actor.InstanceId,owner,12,8),(sound.InstanceId,sound.Seat,sound.Group,sound.Number));
        var effect=Assert.Single(state.SourceObjects.Explods!.Instances);
        Assert.Equal((actor.InstanceId,owner,7),(effect.Owner.HelperId!.Value,effect.Owner.Seat,effect.SourceId));
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(restored));
        Assert.DoesNotContain(plan.VisualPoses(restored),p=>p.InstanceId==actor.InstanceId);
    }

}
