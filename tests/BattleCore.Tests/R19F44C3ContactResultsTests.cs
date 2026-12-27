using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F44C1ObjectHitStatesTests;
using static NewKOF.BattleCore.Tests.R19F44C2TargetRelationsTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F44C3ContactResultsTests
{
    internal static FighterDefinition Sourced(bool keep=false,bool multi=false)
    {
        var controls=new List<object>{C("hitdef",B("=",S("time"),N(0)),keep?"keepstate":null,keep?N(1):null)};
        if(multi){controls.Add(C("movehitreset",B("=",S("time"),N(6))));controls.Add(C("hitdef",B("=",S("time"),N(6))));}
        var p=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new{
            format=1,state=200,animation=200,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            attackOwners=multi?new[]{0,2}:new[]{0},initialVariables=new Dictionary<string,int>(),controllers=controls}),multi?2:1,multi?24:18);
        AttackDefinition Hit(int damage,int first,int last)=>new(28,28,26,26,first,last,damage:damage,guardDamage:0,
            hitstunFrames:multi?20:8,blockstunFrames:multi?20:8,hitstopFrames:2,contactGroup:1,sourceHitAttr:"S,NA");
        return new("f44c-source",[new("strike",[],InputBits.LightPunch)],[new("strike","strike",1,multi?11:5,12,
            attacks:multi?[Hit(11,0,4),Hit(13,6,10)]:[Hit(11,0,4)],sourceProgram:p)],allowStrikeClash:false);
    }
    internal static BattleSimulation SpecialGame(SourceObjectPlan plan,bool keep=false,bool multi=false)=>
        new(new(Sourced(keep,multi),Sourced(keep,multi)),new StageDefinition(-640,640,0,1),sourceObjects:plan);
    internal static BattleState Far(int seat)=>new(0,[FighterState.Create(0,1000,seat==0?0:-400,Facing.Right),
        FighterState.Create(1,1000,seat==0?400:0,Facing.Left)],BattleState.CurrentStateVersion);

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void KeepStateAcquiresWithoutHAndReleasesAtNextOrdinaryPhase(int seat,bool guard)
    {
        var sim=SpecialGame(Plan(1-seat,spawnX:358),keep:true);var s=Far(seat);bool saw=false;
        for(int t=0;t<20;t++){
            var a=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0,
                guard?(seat==0?InputBits.Right:InputBits.Left):0));s=a.State;BothDirections(s);
            if(a.ObjectContacts.Any(c=>c.Incoming)){
                var obj=Assert.Single(s.SourceObjects!.Instances);Assert.Equal(80,obj.StateNumber);Assert.Equal("I",obj.Execution.MoveType);
                Assert.Single(Rows(s));Assert.Equal(guard?80:69,obj.Combat!.Value.Health);saw=true;
            } else if(saw)Assert.Empty(Rows(s));
        }
        Assert.True(saw);Assert.Equal(1000,s.Fighter(1-seat).Health);
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void SelectedHitOverrideAcceptsHitAndRunsOwnHGraphWithoutAcquisition(int seat,bool guard)
    {
        var sim=SpecialGame(Plan(1-seat,spawnX:358,hitOverride:new(5000)));var s=Far(seat);bool saw=false;
        for(int t=0;t<30;t++){
            var a=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0,
                guard?(seat==0?InputBits.Right:InputBits.Left):0));s=a.State;BothDirections(s);Assert.Empty(Rows(s));
            if(a.ObjectContacts.Any(c=>c.Incoming)){
                var hit=Assert.Single(a.ObjectContacts);Assert.False(hit.Blocked);Assert.Equal(11,hit.Damage);
                Assert.Equal(5000,Assert.Single(s.SourceObjects!.Instances).StateNumber);saw=true;
            }
        }
        Assert.True(saw);var body=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(81,body.StateNumber);Assert.Equal(5000,body.Execution.Variables["var(0)"]);Assert.Equal(69,body.Combat!.Value.Health);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void MoveHitResetLetsSameGroupHitObjectAgainButDoesNotDuplicateTarget(int seat)
    {
        var sim=SpecialGame(Plan(1-seat,spawnX:358),multi:true);var s=Far(seat);int hits=0;int acquired=-1;
        for(int t=0;t<50;t++){
            var a=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0));s=a.State;
            hits+=a.ObjectContacts.Count(c=>c.Incoming);BothDirections(s);
            if(Rows(s).Length>0){var row=Assert.Single(Rows(s));int frame=V(row,"AcquiredFrame");if(acquired<0)acquired=frame;Assert.Equal(acquired,frame);}
        }
        Assert.Equal(2,hits);Assert.Equal(56,Assert.Single(s.SourceObjects!.Instances).Combat!.Value.Health);Assert.Empty(Rows(s));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void KeepStateAgainstRootIsExplicitlyRejectedAtActualContact(int seat)
    {
        var f=Sourced(keep:true);var sim=new BattleSimulation(new(f,f));var s=Start(seat);
        s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,InputBits.LightPunch)).State;
        var bytes=BattleCheckpoint.Write(s);
        Assert.Throws<NotSupportedException>(()=>sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)));
        Assert.Equal(bytes,BattleCheckpoint.Write(s));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void KeepStateAndSelectedOverrideCombinationNeverFallsBackToOrdinaryHit(int seat)
    {
        var sim=SpecialGame(Plan(1-seat,spawnX:358,hitOverride:new(5000)),keep:true);var s=Far(seat);
        for(int t=0;t<3;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0)).State;
        var bytes=BattleCheckpoint.Write(s);
        Assert.Throws<NotSupportedException>(()=>sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)));
        Assert.Equal(bytes,BattleCheckpoint.Write(s));
    }

    [Theory] [InlineData("forceair")] [InlineData("forceguard")] [InlineData("keepstate")]
    [InlineData("time")] [InlineData("slot")] [InlineData("attr")]
    public void UnprovedOverrideOptionsAreRejectedAtLink(string option)
    {
        var policy=option switch{
            "forceair"=>new SourceObjectHitOverride(5000,ForceAir:true),"forceguard"=>new(5000,ForceGuard:true),
            "keepstate"=>new(5000,KeepState:true),"time"=>new(5000,Time:5),"slot"=>new(5000,Slot:1),_=>new(5000,Postures:"S")};
        Assert.Throws<ArgumentException>(()=>Plan(1,hitOverride:policy));
    }

    [Fact]
    public void NativeReversalHasNoOrdinaryTargetFallback()
    {
        var f=new FighterDefinition("f44c-reversal",[new("counter",[],InputBits.LightPunch)],
            [new("counter","counter",2,1,10,reversals:[new(0,1,[new(0,60,0,60)],2,2)])]);
        Assert.Throws<NotSupportedException>(()=>new BattleSimulation(new(f,f),manageSourceTargets:true));
        var sim=new BattleSimulation(new(f,f));var s=sim.Step(Start(0),new(0,0,0)).State;
        Assert.Throws<NotSupportedException>(()=>SourceTargetRelations.RetainedBy(s,SourceTargetRelations.Identity(s,0)));
    }

    [Theory] [InlineData(0,"keep")] [InlineData(1,"keep")]
    [InlineData(0,"override")] [InlineData(1,"override")]
    [InlineData(0,"multi")] [InlineData(1,"multi")]
    public void EverySpecialResultCheckpointCutReplaysTheCompleteTail(int seat,string kind)
    {
        BattleSimulation Build()=>SpecialGame(Plan(1-seat,spawnX:358,hitOverride:kind=="override"?new(5000):null),keep:kind=="keep",multi:kind=="multi");
        var sim=Build();var s=Far(seat);var cuts=new List<byte[]>();var steps=new List<BattleStepResult>();
        for(int t=0;t<36;t++){
            cuts.Add(BattleCheckpoint.Write(s));var a=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0));steps.Add(a);s=a.State;
        }
        int frames=0;
        for(int cut=0;cut<36;cut++){
            var fork=BattleCheckpoint.Read(cuts[cut]);var clone=Build();
            for(int t=cut;t<36;t++){
                var a=clone.Step(fork,steps[t].Input);fork=a.State;
                Assert.Equal(BattleCheckpoint.Write(steps[t].State),BattleCheckpoint.Write(fork));BothDirections(fork);
                Assert.Equal(steps[t].Contacts.ToArray(),a.Contacts.ToArray());Assert.Equal(steps[t].ObjectContacts.ToArray(),a.ObjectContacts.ToArray());
                Assert.Equal(steps[t].Events.ToArray(),a.Events.ToArray());frames++;
            }
        }
        Assert.Equal(666,frames);Assert.Empty(Rows(s));
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void UpdateUsesFinalTransientStateBut5150IsAnExplicitExit(int seat,bool transient)
    {
        var sim=R19F44C1ObjectHitStatesTests.Game(Plan(1-seat,recoveryState:transient?81:5150,transientExit:transient));var s=Start(seat);
        for(int t=0;t<40;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0)).State;
        var obj=Assert.Single(s.SourceObjects!.Instances);Assert.Equal(transient?82:5150,obj.StateNumber);Assert.Equal("H",obj.Execution.MoveType);
        BothDirections(s);Assert.Equal(transient?1:0,Rows(s).Length);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void UnsupportedPhysicalGetHitFailsAtOverlapWithoutChangingOldState(int seat)
    {
        var f=new FighterDefinition("f44c-launch",[new("strike",[],InputBits.LightPunch)],[new("strike","strike",1,5,12,
            attacks:[new(28,28,26,26,damage:11,launchVelocityY:6,knockdownFrames:5,wakeupFrames:5)])]);
        var sim=new BattleSimulation(new(f,f),new StageDefinition(-640,640,0,1),sourceObjects:Plan(1-seat,spawnX:358));var s=Far(seat);
        for(int t=0;t<3;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0)).State;
        var before=BattleCheckpoint.Write(s);Assert.Throws<NotSupportedException>(()=>sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)));
        Assert.Equal(before,BattleCheckpoint.Write(s));
    }
}
