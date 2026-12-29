using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PerFrameWallKnockbackTests
{
    private static FighterDefinition Terry(string mode)
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","..","..","..","..","data","characters",$"terry98-mvp-d-{mode}",$"{mode}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path),path);
    }
    private static FixedPoint F(int units)=>FixedPoint.FromInt(units);
    private static BattleSimulation Sim(FighterDefinition f,bool live=true)=>new(new FightRoster(f,f,
        useDirectionalCombatRules:true,usePerFrameWallKnockbackTransfer:live));
    private static BattleState Seed(FighterDefinition f,int attacker,int sign,string? moveId,FighterLogicState reaction,int victimOffset,
        int speed,bool airborne=false,bool landed=false,bool frozen=false,bool sourceStamp=true)
    {
        var a=FighterState.Create(attacker,1000,sign*500,sign>0?Facing.Right:Facing.Left);
        if(moveId is not null)
        {
            var move=f.FindMoveById(moveId)!;
            a=a with {LogicState=FighterLogicState.Recovery, MoveId=moveId, MoveStartedFrame=90,
                MoveElapsedFrames=move.StartupFrames+move.ActiveFrames, PhaseRemainingFrames=Math.Min(4,move.RecoveryFrames)};
        }
        if(airborne||landed)a=FighterState.Create(attacker,1000,sign*500,sign>0?Facing.Right:Facing.Left) with
        {
            LogicState=FighterLogicState.Airborne,PositionY=F(landed?1:45),VelocityX=F(0),VelocityY=F(landed?-8:-1),JumpKind=JumpKind.HighJump
        };
        var d=FighterState.Create(1-attacker,1000,sign*(640-victimOffset),sign>0?Facing.Left:Facing.Right) with
        {
            LogicState=reaction,StunRemainingFrames=10,VelocityX=F(sign*speed),KnockbackFriction=speed==0?F(0):F(1),
            LastHitAttackStartFrame=sourceStamp?90:-1,HitstopRemainingFrames=frozen?3:0
        };
        FighterState[] pair=new FighterState[2];pair[attacker]=a;pair[1-attacker]=d;
        return new(100,pair,BattleState.CurrentStateVersion);
    }
    private static BattleState Step(BattleSimulation sim,BattleState state)=>sim.Step(state,new FrameInput(state.Frame,InputBits.None,InputBits.None)).State;
    public static IEnumerable<object[]> WallMoves()
    {
        foreach(string mode in new[]{"default","mode1","mode2"})
        foreach(string move in new[]{"TerryStandLightPunch200","TerryBackKnuckle300","TerryBurnKnuckle1100",mode == "mode1" ? "TerryDunkGeyser3300" : "TerryPowerBusterWolf3200"})
        foreach((int seat,int sign) in new[]{(0,1),(1,-1)})
        foreach(FighterLogicState reaction in new[]{FighterLogicState.Hitstun,FighterLogicState.Blockstun})
            yield return new object[]{mode,move,seat,sign,reaction};
    }
    [Theory,MemberData(nameof(WallMoves))]
    public void EveryGroundMoveClassTransfersBlockedDisplacement(string mode,string move,int attacker,int sign,FighterLogicState reaction)
    {
        var f=Terry(mode); if(f.FindMoveByIdOrNull(move) is null)throw new Exception("Missing actual move "+move);
        var sim=Sim(f);var hit=Step(sim,Seed(f,attacker,sign,move,reaction,0,10));
        var control=Step(sim,Seed(f,attacker,sign,move,reaction,0,0));
        Assert.Equal(F(640*sign),hit.Fighter(1-attacker).PositionX);
        Assert.Equal(control.Fighter(attacker).PositionX-F(10*sign),hit.Fighter(attacker).PositionX);
    }
    [Theory]
    [InlineData(0,1,0,10)] [InlineData(1,-1,0,10)]
    [InlineData(0,1,5,5)] [InlineData(1,-1,5,5)]
    [InlineData(0,1,30,0)] [InlineData(1,-1,30,0)]
    public void OnlyWallLostPartTransfersEvenAfterAttackRecovery(int attacker,int sign,int offset,int expected)
    {
        var f=Terry("default");var sim=Sim(f);
        var hit=Step(sim,Seed(f,attacker,sign,null,FighterLogicState.Hitstun,offset,10));
        var control=Step(sim,Seed(f,attacker,sign,null,FighterLogicState.Hitstun,offset,0));
        Assert.Equal(F(sign*(640-Math.Max(0,offset-10))),hit.Fighter(1-attacker).PositionX);
        Assert.Equal(control.Fighter(attacker).PositionX-F(sign*expected),hit.Fighter(attacker).PositionX);
    }
    [Theory]
    [InlineData(0,1)] [InlineData(1,-1)]
    public void AirborneAttackerSkipsOnlyThatFrame(int attacker,int sign)
    {
        var f=Terry("default");var sim=Sim(f);
        var air=Step(sim,Seed(f,attacker,sign,null,FighterLogicState.Blockstun,0,10,airborne:true));
        var ctrl=Step(sim,Seed(f,attacker,sign,null,FighterLogicState.Blockstun,0,0,airborne:true));
        Assert.Equal(ctrl.Fighter(attacker).PositionX,air.Fighter(attacker).PositionX);
        var landed=Step(sim,Seed(f,attacker,sign,null,FighterLogicState.Blockstun,0,10,landed:true));
        var landedControl=Step(sim,Seed(f,attacker,sign,null,FighterLogicState.Blockstun,0,0,landed:true));
        Assert.Equal(landedControl.Fighter(attacker).PositionX-F(sign*10),landed.Fighter(attacker).PositionX);
    }
    [Theory]
    [InlineData(0,1)] [InlineData(1,-1)]
    public void ProjectileOrUnstampedGroundReactionDoesNotDependOnActiveMoveId(int attacker,int sign)
    {
        var f=Terry("default");var sim=Sim(f);
        var hit=Step(sim,Seed(f,attacker,sign,null,FighterLogicState.Blockstun,0,10,sourceStamp:false));
        var control=Step(sim,Seed(f,attacker,sign,null,FighterLogicState.Blockstun,0,0,sourceStamp:false));
        Assert.Equal(control.Fighter(attacker).PositionX-F(10*sign),hit.Fighter(attacker).PositionX);
    }
    [Fact]
    public void VictimFrozenDoesNotCreateDisplacement()
    {
        var f=Terry("default");var sim=Sim(f);
        var state=Seed(f,0,1,null,FighterLogicState.Hitstun,0,10,frozen:true);
        var result=Step(sim,state);
        Assert.Equal(state.Fighter(0).PositionX,result.Fighter(0).PositionX);
        Assert.Equal(state.Fighter(1).PositionX,result.Fighter(1).PositionX);
    }
    [Fact]
    public void HistoricalRosterKeepsNonNormalCornerContract()
    {
        var f=Terry("default");var sim=Sim(f,live:false);
        var hit=Step(sim,Seed(f,0,1,"TerryBackKnuckle300",FighterLogicState.Hitstun,0,10));
        var control=Step(sim,Seed(f,0,1,"TerryBackKnuckle300",FighterLogicState.Hitstun,0,0));
        Assert.Equal(control.Fighter(0).PositionX,hit.Fighter(0).PositionX);
    }
    private static FighterDefinition ContactProbe(string command)
    {
        return new FighterDefinition("WallProbe",
            [new CommandDefinition(command,[],InputBits.LightPunch),new CommandDefinition("P",[],InputBits.HeavyPunch)],
            [new MoveDefinition("strike",command,1,3,4,attacks:[new AttackDefinition(0,55,180,100,
                damage:20,hitstunFrames:10,blockstunFrames:10,groundKnockback:8,groundKnockbackFriction:1,blockKnockback:5)]),
             new MoveDefinition("wave","P",1,1,1,projectiles:[new ProjectileDefinition("wave-box",
                 new AttackDefinition(0,0,20,20,damage:20,hitstunFrames:10,blockstunFrames:10,
                    groundKnockback:8,groundKnockbackFriction:1,blockKnockback:5),2,maxAlive:4)])],
            movement:new MovementDefinition(3,2,3,8,12,1,4));
    }
    [Theory]
    [InlineData("5A",0,1,false)] [InlineData("6A",1,-1,false)]
    [InlineData("236A",0,1,false)] [InlineData("246A",1,-1,false)]
    [InlineData("5A",1,-1,true)] [InlineData("6A",0,1,true)]
    [InlineData("236A",1,-1,true)] [InlineData("246A",0,1,true)]
    public void RealContactStartsCornerTransferWithoutOriginalPush(string command,int seat,int sign,bool block)
    {
        var f=ContactProbe(command); var sim=Sim(f);
        var attacker=FighterState.Create(seat,1000,sign*500,sign>0?Facing.Right:Facing.Left) with {
            LogicState=FighterLogicState.Active,MoveId="strike",MoveStartedFrame=99,MoveElapsedFrames=1,PhaseRemainingFrames=3};
        var target=FighterState.Create(1-seat,1000,sign*640,sign>0?Facing.Left:Facing.Right);
        FighterState[] pair=new FighterState[2];pair[seat]=attacker;pair[1-seat]=target;
        var state=new BattleState(100,pair,BattleState.CurrentStateVersion);
        var back=block?(sign>0?InputBits.Right:InputBits.Left):InputBits.None;
        var contact=sim.Step(state,new FrameInput(state.Frame,seat==0?0:back,seat==1?0:back));
        Assert.Contains(contact.Events,e=>e.Type==(block?BattleEventType.Blocked:BattleEventType.Hit));
        Assert.Equal(F(sign*(block?5:8)),contact.State.Fighter(1-seat).VelocityX);
        var next=Step(sim,contact.State);
        Assert.Equal(F(sign*(500-(block?5:8))),next.Fighter(seat).PositionX);
        Assert.Equal(F(sign*640),next.Fighter(1-seat).PositionX);
    }
    [Theory]
    [InlineData(0,1,false)] [InlineData(1,-1,false)]
    [InlineData(0,1,true)] [InlineData(1,-1,true)]
    public void RealProjectileRecoilReachesOwnerAfterMoveHasEnded(int seat,int sign,bool block)
    {
        var f=ContactProbe("5A");var sim=Sim(f);
        var owner=FighterState.Create(seat,1000,sign*450,sign>0?Facing.Right:Facing.Left);
        var target=FighterState.Create(1-seat,1000,sign*640,sign>0?Facing.Left:Facing.Right);
        FighterState[] pair=new FighterState[2];pair[seat]=owner;pair[1-seat]=target;
        var shot=new ProjectileState(1,seat,"wave-box","wave",sign*638,30,sign*2,0,25);
        var state=new BattleState(100,pair,BattleState.CurrentStateVersion,projectiles:[shot],nextProjectileId:2);
        var back=block?(sign>0?InputBits.Right:InputBits.Left):InputBits.None;
        var contact=sim.Step(state,new FrameInput(state.Frame,seat==0?0:back,seat==1?0:back));
        Assert.Contains(contact.Events,e=>e.Type==(block?BattleEventType.ProjectileBlocked:BattleEventType.ProjectileHit));
        Assert.Equal(F(sign*(block?5:8)),contact.State.Fighter(1-seat).VelocityX);
        var next=Step(sim,contact.State);
        Assert.Equal(F(sign*(450-(block?5:8))),next.Fighter(seat).PositionX);
    }
    [Theory]
    [InlineData(0,1)] [InlineData(1,-1)]
    public void AirborneSkippedStepNeverAccumulatesForLanding(int seat,int sign)
    {
        var f=Terry("default");var sim=Sim(f);
        var state=Seed(f,seat,sign,null,FighterLogicState.Hitstun,0,10,airborne:true);
        var pair=state.Fighters.ToArray();pair[seat]=pair[seat] with {PositionY=FixedPoint.FromFraction(5,2),VelocityY=F(-1)};
        state=new BattleState(state.Frame,pair,BattleState.CurrentStateVersion);
        var first=Step(sim,state);
        Assert.True(first.Fighter(seat).PositionY>FixedPoint.Zero);
        Assert.Equal(F(sign*500),first.Fighter(seat).PositionX);
        var second=Step(sim,first);
        Assert.Equal(FixedPoint.Zero,second.Fighter(seat).PositionY);
        Assert.Equal(first.Fighter(seat).PositionX-first.Fighter(1-seat).VelocityX,second.Fighter(seat).PositionX);
    }
    [Fact]
    public void LegacyReplayRejectsLiveWallRuleButRetainsOldContract()
    {
        var f=ContactProbe("5A");
        Assert.Throws<NotSupportedException>(()=>NewKOF.O2.ReplayV29.ForRoster(new FightRoster(f,f,usePerFrameWallKnockbackTransfer:true)));
        Assert.NotNull(NewKOF.O2.ReplayV29.ForRoster(new FightRoster(f,f)));
    }
}
