using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F44C1ObjectHitStatesTests;
using static NewKOF.BattleCore.Tests.R19F44C2TargetRelationsTests;
using static NewKOF.BattleCore.Tests.R19F44C3ContactResultsTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F44DLifecycleMatrixTests
{
    [Fact]
    public void StaticOutgoingPhaseCannotMasqueradeAsAClosedAttackingHitStateGraph()=>
        Assert.Throws<ArgumentException>(()=>Plan(1,outgoing:true));

    [Fact]
    public void UnmappedRootKnockdownTargetPathIsExplicitlyRejected()
    {
        var f=new FighterDefinition("f44d-launch",[new("strike",[],InputBits.LightPunch)],[new("strike","strike",1,5,12,
            attacks:[new(28,28,26,26,damage:11,launchVelocityY:6,knockdownFrames:5,wakeupFrames:5)])]);
        Assert.Throws<NotSupportedException>(()=>new BattleSimulation(new(f,f),manageSourceTargets:true));
    }
    static void Same(BattleStepResult a,BattleStepResult b){
        Assert.Equal(BattleCheckpoint.Write(a.State),BattleCheckpoint.Write(b.State));
        Assert.Equal(a.Contacts.ToArray(),b.Contacts.ToArray());Assert.Equal(a.ObjectContacts.ToArray(),b.ObjectContacts.ToArray());
        Assert.Equal(a.Events.ToArray(),b.Events.ToArray());BothDirections(a.State);BothDirections(b.State);
    }

    [Theory] [InlineData(0,"hit")] [InlineData(1,"hit")]
    [InlineData(0,"guard")] [InlineData(1,"guard")]
    [InlineData(0,"whiff")] [InlineData(1,"whiff")]
    [InlineData(0,"immune")] [InlineData(1,"immune")]
    public void ActualObjectToRootLifecycleMatrix(int seat,string kind)
    {
        var basic=Fighter();var f=new FighterDefinition("f44d-owned",[
            new("strike",[],InputBits.LightPunch),new("immune",[],InputBits.HeavyPunch)],
            [..basic.Moves,new("immune","immune",1,15,2,invulnerableFrames:16)],allowStrikeClash:false);
        var plan=Attackers(seat,single:true);var sim=new BattleSimulation(new(f,f),new StageDefinition(-640,640,0,1),sourceObjects:plan,manageSourceTargets:true);
        var s=kind=="whiff"?Far(seat):Start(seat);int accepted=0;bool observed=false;
        for(int t=0;t<40;t++){
            InputBits other=kind=="guard"?(seat==0?InputBits.Right:InputBits.Left):kind=="immune"&&t==0?InputBits.HeavyPunch:0;
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,other:other);
            var a=sim.Step(s,input);var b=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);Same(a,b);s=a.State;
            accepted+=a.ObjectContacts.Count(c=>!c.Incoming);
            if(a.ObjectContacts.Any(c=>!c.Incoming)){
                var row=Assert.Single(Rows(s));Assert.Equal(1,V(row,"AttackerInstanceId"));Assert.Equal(0,V(row,"TargetInstanceId"));
                Assert.Equal(seat,V(row,"AttackerSeat"));Assert.Equal(1-seat,V(row,"TargetSeat"));observed=true;
                Assert.Equal(kind=="guard"?FighterLogicState.Blockstun:FighterLogicState.Hitstun,s.Fighter(1-seat).LogicState);
            }
        }
        bool valid=kind is "hit" or "guard";Assert.Equal(valid?1:0,accepted);Assert.Equal(valid,observed);
        Assert.Equal(kind=="hit"?993:1000,s.Fighter(1-seat).Health);Assert.Empty(Rows(s));
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void CrouchingLocalHitAndGuardEntriesExecuteAndRecover(int seat,bool guard)
    {
        var sim=SpecialGame(Plan(1-seat,spawnX:358,crouch:true));var s=Far(seat);bool entered=false;
        for(int t=0;t<40;t++){
            var held=guard?(seat==0?InputBits.Right:InputBits.Left)|InputBits.Down:0;
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0,held);
            var a=sim.Step(s,input);var b=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);Same(a,b);s=a.State;
            if(a.ObjectContacts.Any(c=>c.Incoming)){
                var obj=Assert.Single(s.SourceObjects!.Instances);Assert.Equal(guard?152:5010,obj.StateNumber);Assert.Equal("C",obj.Execution.StateType);
                Assert.Single(Rows(s));entered=true;
            }
        }
        Assert.True(entered);var final=Assert.Single(s.SourceObjects!.Instances);Assert.Equal(81,final.StateNumber);
        Assert.Equal(guard?80:69,final.Combat!.Value.Health);Assert.Empty(Rows(s));
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void WhiffAndActualProtectionRejectBeforeTargetAcquisition(int seat,bool protection)
    {
        SourceObjectPlan plan;
        if(protection){
            var body=new SourceObjectDefinition("protected",711,Program(80,"S","I"),combat:new SourceObjectCombatProfile(40,
                [new(0,80,80,[new(-10,10,0,45)],[],sourceNotHitBy:new(0,20,"S",["NA"]))],spawnX:358));
            plan=new([body],[SourceObjectSpawnRule.OnRoundStart(1-seat,"protected")]);
        }else plan=Plan(1-seat);
        var f=Sourced();var sim=new BattleSimulation(new(f,f),new StageDefinition(-640,640,0,1),sourceObjects:plan,manageSourceTargets:true);
        var s=Far(seat);int receipts=0;bool overlap=false;
        for(int t=0;t<8;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0);
            var a=sim.Step(s,input);var b=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);Same(a,b);s=a.State;
            receipts+=a.ObjectContacts.Count;Assert.Empty(Rows(s));
            var pose=Assert.Single(plan.CombatPoses(s));
            overlap|=FighterBoxes.GetActiveHitboxesWithIndex(s.Fighter(seat),f).Any(box=>pose.HurtBoxes.Any(h=>box.Box.Overlaps(h)));
        }
        Assert.Equal(protection,overlap);Assert.Equal(0,receipts);Assert.Equal(protection?40:80,Assert.Single(s.SourceObjects!.Instances).Combat!.Value.Health);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void EveryCutReplaysActualDestroyRebirthAndNewIdentity(int seat)
    {
        BattleSimulation Build()=>SpecialGame(Plan(1-seat,spawnX:358,exit:false,terminal:true,hp:5,rebirth:true));
        var sim=Build();var s=Far(seat) with {SourceTargetRoundSerial=11};var cuts=new List<byte[]>();var steps=new List<BattleStepResult>();
        SourceTargetIdentity? first=null,second=null;int contacts=0;
        for(int t=0;t<40;t++){
            cuts.Add(BattleCheckpoint.Write(s));var a=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t is 2 or 24?InputBits.LightPunch:0));s=a.State;steps.Add(a);
            if(a.ObjectContacts.Any(c=>c.Incoming)){
                contacts++;var obj=Assert.Single(s.SourceObjects!.Instances);var id=SourceTargetRelations.Identity(s,1-seat,obj.InstanceId);
                if(first is null)first=id;else second=id;
                Assert.Equal(obj.InstanceId,V(Assert.Single(Rows(s)),"TargetInstanceId"));
            }
            if(first is not null && s.SourceObjects!.Instances.All(i=>i.InstanceId!=first.InstanceId))Assert.Null(SourceTargetRelations.Resolve(s,first));
        }
        Assert.Equal(2,contacts);Assert.NotNull(first);Assert.NotNull(second);Assert.NotEqual(first,second);Assert.True(second.CreatedFrame>first.CreatedFrame);
        Assert.Equal(711,first.SourceId);Assert.Equal(first.SourceId,second.SourceId);Assert.Equal(3,Assert.Single(s.SourceObjects!.Instances).InstanceId);
        Assert.Null(SourceTargetRelations.Resolve(s,first));Assert.Null(SourceTargetRelations.Resolve(s,second));Assert.Empty(Rows(s));
        int frames=0;
        for(int cut=0;cut<40;cut++){
            var fork=BattleCheckpoint.Read(cuts[cut]);var clone=Build();
            for(int t=cut;t<40;t++){var a=clone.Step(fork,steps[t].Input);fork=a.State;Same(steps[t],a);frames++;}
        }
        Assert.Equal(820,frames);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void AttackerActionEndAndNewAttackDoNotReleaseHeldRootTarget(int seat)
    {
        var f=new FighterDefinition("f44d-long",[new("strike",[],InputBits.LightPunch)],[new("strike","strike",1,1,2,
            attacks:[new(28,28,26,26,damage:11,hitstunFrames:30,contactGroup:1)])],allowStrikeClash:false);
        var sim=new BattleSimulation(new(f,f),new StageDefinition(-640,640,0,1));var s=Start(seat);int acquired=-1,hits=0;bool idle=false;
        for(int t=0;t<50;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t is 0 or 8?InputBits.LightPunch:0);
            var a=sim.Step(s,input);var b=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);Same(a,b);s=a.State;
            hits+=a.Events.Count(e=>e.Type==BattleEventType.Hit);
            if(Rows(s).Length>0){int frame=V(Assert.Single(Rows(s)),"AcquiredFrame");if(acquired<0)acquired=frame;Assert.Equal(acquired,frame);
                idle|=s.Fighter(seat).LogicState==FighterLogicState.Standing;}
        }
        Assert.True(idle);Assert.Equal(2,hits);Assert.Equal(978,s.Fighter(1-seat).Health);Assert.Empty(Rows(s));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void RealKoKeepsFrozenRootRelationButNextRoundAndRestartHaveFreshScope(int seat)
    {
        var f=Fighter();BattleState? terminal=null;var plan=Plan(1-seat);
        var match=new MatchSession(new(enableTimeout:false),(_,_)=>new(f,f),initialStateFactory:_=>Start(seat,5),
            stageFactory:_=>new(-640,640,0,1),sourceObjectsForRoster:_=>plan,framePresented:frame=>terminal=frame.StateAfter);
        match.StartMatch();match.StepExact(8,t=>new(t,seat==0&&t==2?InputBits.LightPunch:0,seat==1&&t==2?InputBits.LightPunch:0));
        Assert.NotNull(terminal);Assert.True(terminal.Round.IsFinished);Assert.Equal(0,terminal.Fighter(1-seat).Health);
        Assert.Empty(terminal.SourceObjects!.Instances);Assert.Equal(0,V(Assert.Single(Rows(terminal)),"TargetInstanceId"));BothDirections(terminal);
        var old=SourceTargetRelations.Identity(terminal,1-seat);var sim=R19F44C1ObjectHitStatesTests.Game(plan);var frozen=terminal;
        for(int t=0;t<20;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(frozen,seat);var a=sim.Step(frozen,input);var b=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(frozen)),input);Same(a,b);frozen=a.State;
            Assert.Single(Rows(frozen));
        }
        match.StartNextRound();match.StepExact(1,t=>new(t,0,0));var next=match.CurrentBattleState!;
        Assert.Empty(Rows(next));Assert.Equal(2,next.SourceTargetRoundSerial);Assert.Null(SourceTargetRelations.Resolve(next,old));
        match.RestartMatch();match.StepExact(1,t=>new(t,0,0));Assert.Equal(3,match.CurrentBattleState!.SourceTargetRoundSerial);Assert.Empty(Rows(match.CurrentBattleState));
    }
}
