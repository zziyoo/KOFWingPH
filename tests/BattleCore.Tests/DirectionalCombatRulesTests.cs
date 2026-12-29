using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class DirectionalCombatRulesTests
{
    private static FighterDefinition Definition(bool launch=false,bool manual=false)
    {
        var advanced=new AdvancedMovementDefinition(6,1,4,10,10,10,4,1,
            FixedPoint.FromFraction(9,10),1,4,12,FixedPoint.FromFraction(3,2),8);
        var movement=new MovementDefinition(3,2,3,8,12,1,4,advancedMovement:advanced);
        var profile=manual?new LaunchReactionProfile(4,FixedPoint.FromFraction(3,4),3,
            FixedPoint.FromFraction(1,2),13,25,8,3,2,
            airTech:new AirTechProfile(InputBits.HeavyPunch|InputBits.HeavyKick,1,1,10,3,3,5,1)):null;
        return new FighterDefinition("DirectionProbe",
            [new CommandDefinition("A",[],InputBits.LightPunch), new CommandDefinition("AB",[],InputBits.LightPunch|InputBits.LightKick,priority:10,exactButtons:true),
                new CommandDefinition("ABF",[CommandDirection.Forward],InputBits.LightPunch|InputBits.LightKick,priority:12,exactButtons:true,matchHeldDirection:true),
                new CommandDefinition("ABB",[CommandDirection.Back],InputBits.LightPunch|InputBits.LightKick,priority:12,exactButtons:true,matchHeldDirection:true),
                new CommandDefinition("P",[],InputBits.HeavyPunch)],
            [new MoveDefinition("hit","A",1,3,4,attacks:[new AttackDefinition(0,55,180,100,
                damage:20,hitstunFrames:7,groundKnockback:8,groundKnockbackFriction:1,blockKnockback:5,
                launchVelocityX:launch?6:0,launchVelocityY:launch?8:0,knockdownFrames:launch?7:0,
                launchGravity:manual?1:null,launchReaction:profile)]), new MoveDefinition("roll","AB",1,3,4,positionSteps:[new MovePositionStep(0,6)],actionBufferFrames:11),
                new MoveDefinition("roll-forward","ABF",1,3,4,positionSteps:[new MovePositionStep(0,6)]),
                new MoveDefinition("roll-back","ABB",1,3,4,positionSteps:[new MovePositionStep(0,-6)]),
                new MoveDefinition("wave","P",1,1,1,projectiles:[new ProjectileDefinition("wave-box",
                    new AttackDefinition(0,0,20,20,damage:25,launchVelocityY:7,knockdownFrames:7),2,maxAlive:4)])],
            movement:movement,useCommandPriority:true,useStandardActionBuffer:true);
    }
    private static BattleSimulation Sim(bool enabled,bool launch=false,bool manual=false,bool disableAirGuard=false)
    {
        var f=Definition(launch,manual);
        return new(new FightRoster(f,f,usePlayerRecoveryRules:true,useDirectionalCombatRules:enabled,disableAirGuard:disableAirGuard));
    }
    private static BattleStepResult Step(BattleSimulation sim,BattleState state,InputBits a=0,InputBits b=0)
        =>sim.Step(state,new FrameInput(state.Frame,a,b));
    private static BattleState Attack(int sign,bool air)
    {
        var attacker=FighterState.Create(0,1000,0,sign>0?Facing.Right:Facing.Left) with{
            LogicState=FighterLogicState.Active,MoveId="hit",MoveStartedFrame=99,MoveElapsedFrames=1,PhaseRemainingFrames=3
        };
        var victim=FighterState.Create(1,1000,-65*sign,sign>0?Facing.Left:Facing.Right);
        if(air)victim=victim with{LogicState=FighterLogicState.Airborne,PositionY=40,VelocityX=-3*sign,VelocityY=-2,JumpKind=JumpKind.HighJump};
        return new(100,[attacker,victim],BattleState.CurrentStateVersion);
    }
    [Theory]
    [InlineData(1,false)]
    [InlineData(-1,false)]
    [InlineData(1,true)]
    [InlineData(-1,true)]
    public void RearOverlapUsesWorldAttackFacingNotCenterGap(int sign,bool launch)
    {
        var start=Attack(sign,false);
        var step=Step(Sim(true,launch),start);
        Assert.Contains(step.Events,e=>e.Type==BattleEventType.Hit);
        Assert.Equal(sign*(launch?6:8),step.State.Fighter(1).VelocityX);
        var old=Step(Sim(false,launch),start);
        Assert.Equal(-sign*(launch?6:8),old.State.Fighter(1).VelocityX);
    }
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void AutoAirTechReplacesOldOpposingVelocityAndBeginsBallisticArc(int sign)
    {
        var sim=Sim(true);
        var hit=Step(sim,Attack(sign,true));
        var a=hit.State.Fighter(1);
        Assert.True(a.IsInAirTech);
        Assert.Equal(sign*4,a.VelocityX);
        Assert.True(a.VelocityY>FixedPoint.Zero);
        var b=Step(sim,hit.State).State.Fighter(1);
        Assert.Equal(a.PositionX+sign*4,b.PositionX);
        Assert.Equal(a.PositionY+a.VelocityY-1,b.PositionY);
        Assert.Equal(a.VelocityY-1,b.VelocityY);
    }
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void TurnTickUsesSamePhysicalDoubleTapAgainstNewFacing(int sign)
    {
        var sim=Sim(true);
        var facing=sign>0?Facing.Right:Facing.Left;
        var root=FighterState.Create(0,1000,80*sign,facing) with{
            MovementInput=new MovementInputState(-1,97,-1,false,false,false)
        };
        var target=FighterState.Create(1,1000,-80*sign,facing);
        var state=new BattleState(100,[root,target],BattleState.CurrentStateVersion);
        var after=Step(sim,state,sign>0?InputBits.Left:InputBits.Right).State.Fighter(0);
        Assert.Equal(sign>0?Facing.Left:Facing.Right,after.Facing);
        Assert.Equal(FighterLogicState.Running,after.LogicState);
    }
    private static BattleState Recovery(int sign,RecoveryBufferedInput? pending=null,MovementInputState? movement=null)
    {
        Facing stale=sign>0?Facing.Right:Facing.Left;
        var root=FighterState.Create(0,1000,100*sign,stale) with{
            LogicState=FighterLogicState.Recovery,MoveId="hit",MoveStartedFrame=94,
            MoveElapsedFrames=6,PhaseRemainingFrames=1,RecoveryInput=pending,MovementInput=movement
        };
        return new(100,[root,FighterState.Create(1,1000,-100*sign,stale)],BattleState.CurrentStateVersion);
    }
    [Theory]
    [InlineData(1,true)]
    [InlineData(-1,true)]
    [InlineData(1,false)]
    [InlineData(-1,false)]
    public void BufferedDoubleTapIsReclassifiedFromTheSamePhysicalSide(int sign,bool oldForward)
    {
        var sim=Sim(true);
        Facing old=sign>0?Facing.Right:Facing.Left;
        var kind=oldForward?RecoveryInputKind.Run:RecoveryInputKind.BackDash;
        var p=new RecoveryBufferedInput(kind,98,ForwardFacing:oldForward?old:null);
        var m=new MovementInputState(oldForward?98:-1,oldForward?-1:98,-1,oldForward,!oldForward,false);
        var state=Recovery(sign,p,m);
        var input=(oldForward?sign:-sign)>0?InputBits.Right:InputBits.Left;
        var after=Step(sim,state,input).State.Fighter(0);
        Assert.Equal(oldForward?FighterLogicState.BackDash:FighterLogicState.Running,after.LogicState);
        Assert.Equal(sign>0?Facing.Left:Facing.Right,after.Facing);
    }
    [Theory]
    [InlineData(1,false)]
    [InlineData(-1,false)]
    [InlineData(1,true)]
    [InlineData(-1,true)]
    public void BufferedJumpUsesLiveDirectionWhileShadowHopRetainsPhysicalLaunchIntent(int sign,bool hyper)
    {
        var sim=Sim(true);
        var p=new RecoveryBufferedInput(hyper?RecoveryInputKind.ForwardHyperJump:RecoveryInputKind.Jump,98,Horizontal:hyper?0:1);
        var state=Recovery(sign,p);
        InputBits toward=sign>0?InputBits.Left:InputBits.Right;
        state=Step(sim,state,toward).State;
        Assert.Equal(FighterLogicState.PreJump,state.Fighter(0).LogicState);
        for(int n=0;n<3;n++)state=Step(sim,state,toward|InputBits.Up).State;
        var f=state.Fighter(0);
        Assert.Equal(FighterLogicState.Airborne,f.LogicState);
        Assert.Equal(hyper?JumpKind.SuperJump:JumpKind.HighJump,f.JumpKind);
        Assert.Equal(hyper?sign*6:-sign*4,f.VelocityX);
    }
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void HeldPhysicalDirectionDoesNotCreateADoubleTapAcrossTurn(int sign)
    {
        var sim=Sim(true);
        var old=sign>0?Facing.Right:Facing.Left;
        var root=FighterState.Create(0,1000,80*sign,old) with{
            MovementInput=new MovementInputState(97,96,-1,true,false,false)
        };
        var state=new BattleState(100,[root,FighterState.Create(1,1000,-80*sign,old)],BattleState.CurrentStateVersion);
        var after=Step(sim,state,sign>0?InputBits.Right:InputBits.Left).State.Fighter(0);
        Assert.Equal(FighterLogicState.Standing,after.LogicState);
        Assert.Equal(96,after.Movement.ForwardPressFrame);
        Assert.Equal(97,after.Movement.BackPressFrame);
        Assert.False(after.Movement.ForwardHeld);
        Assert.True(after.Movement.BackHeld);
    }
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void FreshABOnTurnTickUsesNewFacingForAuthoredMovement(int sign)
    {
        var sim=Sim(true);
        var old=sign>0?Facing.Right:Facing.Left;
        var state=new BattleState(100,[FighterState.Create(0,1000,80*sign,old),
            FighterState.Create(1,1000,-80*sign,old)],BattleState.CurrentStateVersion);
        var tick=Step(sim,state,InputBits.LightPunch|InputBits.LightKick).State.Fighter(0);
        Assert.Equal("roll",tick.MoveId);
        Assert.Equal(sign>0?Facing.Left:Facing.Right,tick.Facing);
        Assert.Equal(80*sign-6*sign,tick.PositionX);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void BufferedABSurvivesActualAirCrossAndRollsTowardNewFront(int sign)
    {
        var sim=Sim(true);
        Facing old=sign>0?Facing.Right:Facing.Left;
        var state=new BattleState(100,[FighterState.Create(0,1000,0,old) with{
            LogicState=FighterLogicState.Recovery,MoveId="hit",MoveStartedFrame=96,
            MoveElapsedFrames=4,PhaseRemainingFrames=3
        },FighterState.Create(1,1000,70*sign,sign>0?Facing.Left:Facing.Right) with{
            LogicState=FighterLogicState.Airborne,PositionY=200,JumpKind=JumpKind.HighJump,VelocityX=-45*sign
        }],BattleState.CurrentStateVersion);
        state=Step(sim,state,InputBits.LightPunch|InputBits.LightKick).State;
        Assert.Equal(RecoveryInputKind.Command,state.Fighter(0).RecoveryInput?.Kind);
        state=Step(sim,state).State;
        Assert.True(state.Fighter(1).PositionX*sign<state.Fighter(0).PositionX*sign);
        Assert.Equal(old,state.Fighter(0).Facing);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        var a=Step(sim,state).State;
        var b=Step(Sim(true),restored).State;
        Assert.Equal(BattleCheckpoint.Write(a),BattleCheckpoint.Write(b));
        var f=a.Fighter(0);
        Assert.Equal("roll",f.MoveId);
        Assert.Equal(sign>0?Facing.Left:Facing.Right,f.Facing);
        Assert.Equal(-sign*6,f.PositionX);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void DirectedAirTechCheckpointReplaysFullFlightWithoutRelockingWhenOwnerTurns(int sign)
    {
        var sim=Sim(true);
        var state=Step(sim,Attack(sign,true)).State;
        var first=state.Fighter(1);
        Assert.True(first.IsInAirTech);
        bool fell=false;
        for(int i=0;i<40 && state.Fighter(1).PositionY>0;i++)
        {
            var prev=state.Fighter(1);
            var replay=Step(Sim(true),BattleCheckpoint.Read(BattleCheckpoint.Write(state))).State;
            state=Step(sim,state).State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(replay));
            var next=state.Fighter(1);
            if(next.PositionY>0)
            {
                Assert.Equal(prev.VelocityY-1,next.VelocityY);
                Assert.Equal(prev.PositionY+next.VelocityY,next.PositionY);
                Assert.Equal(sign*4,next.VelocityX);
                fell|=next.VelocityY<0;
            }
        }
        Assert.True(fell);
        Assert.Equal(FixedPoint.Zero,state.Fighter(1).PositionY);
        Assert.False(state.Fighter(1).IsInAirTech);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ScriptedAirTechUsesSavedAttackDirectionNotCurrentOppositeInput(int sign)
    {
        var sim=Sim(true,launch:true,manual:true);
        var state=Step(sim,Attack(sign,false)).State;
        Assert.Equal(sign,state.Fighter(1).LaunchReaction?.AttackDirection);
        // The historical wire still has exactly its pinned layout; nonzero
        // live extensions must be rejected, not silently stripped.
        Assert.Throws<NotSupportedException>(()=>NewKOF.O2.ReplayV29.ForRoster(sim.Roster));
        foreach(var options in new[]{NewKOF.O2.ReplayV29.Trace,NewKOF.O2.ReplayV29.Fields})
            Assert.Throws<NotSupportedException>(()=>System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
                state.Fighter(1).LaunchReaction!.Value,options));
        for(int i=0;i<8 && state.Fighter(1).PositionY<1;i++)
            state=Step(sim,state).State;
        Assert.True(state.Fighter(1).PositionY>=1);
        state=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        var opposite=sign>0?InputBits.Left:InputBits.Right;
        state=Step(sim,state,0,opposite|InputBits.HeavyPunch|InputBits.HeavyKick).State;
        var f=state.Fighter(1);
        Assert.Equal(LaunchReactionPhase.AirTech,f.LaunchReaction?.Phase);
        Assert.Equal(sign*3,f.VelocityX);
        Assert.Equal((FixedPoint)5,f.VelocityY);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void FrontHitsAndExistingBlockPushRemainUnchanged(int sign)
    {
        var start=Attack(sign,false);
        var front=new BattleState(start.Frame,[start.Fighter(0),start.Fighter(1) with{
            PositionX=65*sign, Facing=sign>0?Facing.Left:Facing.Right
        }],start.StateVersion);
        Assert.Equal(sign*8,Step(Sim(true),front).State.Fighter(1).VelocityX);
        Assert.Equal(sign*8,Step(Sim(false),front).State.Fighter(1).VelocityX);
        var guarding=new BattleState(start.Frame,[start.Fighter(0),start.Fighter(1) with{
            Facing=sign>0?Facing.Right:Facing.Left
        }],start.StateVersion);
        var back=sign>0?InputBits.Left:InputBits.Right;
        var current=Step(Sim(true),guarding,0,back);
        var legacy=Step(Sim(false),guarding,0,back);
        Assert.Contains(current.Events,x=>x.Type==BattleEventType.Blocked);
        Assert.Contains(legacy.Events,x=>x.Type==BattleEventType.Blocked);
        Assert.Equal(-sign*5,current.State.Fighter(1).VelocityX);
        Assert.Equal(-sign*5,legacy.State.Fighter(1).VelocityX);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void DirectionalABPreinputAcrossActualCrossSelectsBackRollNotMirroredForwardRoll(int sign)
    {
        var sim=Sim(true);
        Facing old=sign>0?Facing.Right:Facing.Left;
        var state=new BattleState(100,[FighterState.Create(0,1000,0,old) with{
            LogicState=FighterLogicState.Recovery,MoveId="hit",MoveStartedFrame=96,
            MoveElapsedFrames=4,PhaseRemainingFrames=3
        },FighterState.Create(1,1000,70*sign,sign>0?Facing.Left:Facing.Right) with{
            LogicState=FighterLogicState.Airborne,PositionY=200,JumpKind=JumpKind.HighJump,VelocityX=-45*sign
        }],BattleState.CurrentStateVersion);
        var direction=sign>0?InputBits.Right:InputBits.Left;
        state=Step(sim,state,direction|InputBits.LightPunch|InputBits.LightKick).State;
        Assert.NotNull(state.Fighter(0).RecoveryInput);
        Assert.Equal("ABF",state.Fighter(0).RecoveryInput?.Command?.Match.CommandId);
        state=Step(sim,state,direction).State;
        state=Step(sim,state,direction).State;
        Assert.Equal("roll-back",state.Fighter(0).MoveId);
        Assert.Equal(sign>0?Facing.Left:Facing.Right,state.Fighter(0).Facing);
        Assert.Equal(sign*6,state.Fighter(0).PositionX);
    }
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void LiveAirGuardDisabledButGroundGuardAndLegacyAirGuardRemain(int sign)
    {
        var start=Attack(sign,true);
        var front=new BattleState(start.Frame,[start.Fighter(0),start.Fighter(1) with{
            PositionX=65*sign,Facing=sign>0?Facing.Left:Facing.Right
        }],start.StateVersion);
        var back=sign>0?InputBits.Right:InputBits.Left;
        Assert.Contains(Step(Sim(true),front,0,back).Events,x=>x.Type==BattleEventType.Blocked);
        var hit=Step(Sim(true,disableAirGuard:true),front,0,back);
        Assert.Contains(hit.Events,x=>x.Type==BattleEventType.Hit);
        Assert.DoesNotContain(hit.Events,x=>x.Type==BattleEventType.Blocked);
        var ground=new BattleState(front.Frame,[front.Fighter(0),front.Fighter(1) with{
            LogicState=FighterLogicState.Standing,PositionY=0,VelocityX=0,VelocityY=0,JumpKind=JumpKind.None
        }],front.StateVersion);
        Assert.Contains(Step(Sim(true,disableAirGuard:true),ground,0,back).Events,x=>x.Type==BattleEventType.Blocked);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ProjectileCannotBeAirGuardedWhenLiveAirGuardIsDisabled(int sign)
    {
        var start=Attack(sign,true);
        var owner=FighterState.Create(0,1000,-100*sign,sign>0?Facing.Left:Facing.Right);
        var target=start.Fighter(1) with {PositionX=40*sign,Facing=sign>0?Facing.Left:Facing.Right,
            PositionY=50,VelocityX=0,VelocityY=0};
        var shot=new ProjectileState(1,0,"wave-box","wave",target.PositionX,target.PositionY+30,sign*2,0,25);
        var state=new BattleState(100,[owner,target],BattleState.CurrentStateVersion,projectiles:[shot],nextProjectileId:2);
        var back=sign>0?InputBits.Right:InputBits.Left;
        Assert.Contains(Step(Sim(true),state,0,back).Events,e=>e.Type==BattleEventType.ProjectileBlocked);
        var actual=Step(Sim(true,disableAirGuard:true),state,0,back);
        Assert.Contains(actual.Events,e=>e.Type==BattleEventType.ProjectileHit);
        Assert.DoesNotContain(actual.Events,e=>e.Type==BattleEventType.ProjectileBlocked);
    }
    private static FighterDefinition Terry(string mode)
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string p=Path.Combine(root,"data","characters","terry98-mvp-d-"+mode,mode+".fighter.json");
        return FighterDataLoader.Load(File.ReadAllText(p),p);
    }
    [Theory]
    [InlineData("default",0,1)]
    [InlineData("default",1,-1)]
    [InlineData("mode1",0,-1)]
    [InlineData("mode1",1,1)]
    [InlineData("mode2",0,1)]
    [InlineData("mode2",1,-1)]
    public void AuthoredTerryDirectionalABChangesVariantOnRealCrossAtRecovery(string mode,int seat,int sign)
    {
        var f=Terry(mode);
        var sim=new BattleSimulation(new FightRoster(f,f,usePlayerRecoveryRules:true,useDirectionalCombatRules:true,disableAirGuard:true));
        var old=sign>0?Facing.Right:Facing.Left;
        var move=f.FindMoveById("TerryStandHeavyKick245")!;
        FighterState[] states=new FighterState[2];
        states[seat]=FighterState.Create(seat,1000,0,old) with{
            LogicState=FighterLogicState.Recovery,MoveId=move.MoveId,MoveStartedFrame=100-move.TotalFrames+3,
            MoveElapsedFrames=move.TotalFrames-3,PhaseRemainingFrames=3};
        states[1-seat]=FighterState.Create(1-seat,1000,90*sign,sign>0?Facing.Left:Facing.Right) with{
            LogicState=FighterLogicState.Airborne,PositionY=250,JumpKind=JumpKind.HighJump,VelocityX=-60*sign};
        var state=new BattleState(100,states,BattleState.CurrentStateVersion);
        var forward=sign>0?InputBits.Right:InputBits.Left;
        BattleState Take(BattleState previous,InputBits bits)=>
            Step(sim,previous,seat==0?bits:0,seat==1?bits:0).State;
        state=Take(state,forward|InputBits.LightPunch|InputBits.LightKick);
        Assert.NotNull(state.Fighter(seat).RecoveryInput);
        Assert.Equal("DodgeForward",state.Fighter(seat).RecoveryInput?.Command?.Match.CommandId);
        state=Take(state,forward);
        Assert.True(state.Fighter(1-seat).PositionX*sign<state.Fighter(seat).PositionX*sign);
        state=Take(state,forward);
        Assert.Equal("TerryDodgeBack710",state.Fighter(seat).MoveId);
        Assert.Equal(sign>0?Facing.Left:Facing.Right,state.Fighter(seat).Facing);
        var initial=state.Fighter(seat).PositionX;
        for(int i2=0;i2<10;i2++)state=Take(state,0);
        Assert.True((state.Fighter(seat).PositionX-initial)*sign>FixedPoint.Zero);
    }

}
