using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19E2SourcePhysicsTests
{
    private static FixedPoint F(int n) => FixedPoint.FromInt(n);
    private static FighterDefinition Load() => FighterDataLoader.LoadDocument(File.ReadAllText(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../tests/fixtures/r19-e2/fighter.json"))),
        "owned E2 pilot").Definition;

    private static FighterState Air(int seat, int x, int height, int dx, int dy, Facing facing) =>
        FighterState.Create(seat,1000,x,facing) with { LogicState=FighterLogicState.Airborne,
            PositionY=F(height),VelocityX=F(dx),VelocityY=F(dy),JumpKind=JumpKind.HighJump };
    private static BattleState Start(params FighterState[] fighters) => new(0,fighters,BattleState.CurrentStateVersion);
    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits p1=0,InputBits p2=0) =>
        sim.Step(state,new FrameInput(state.Frame,p1,p2)).State;

    [Theory] [InlineData(0,1)] [InlineData(1,-1)]
    public void AirEntryInheritsWorldVelocityAndExplicitZeroDoesNotInherit(int seat,int sign)
    {
        var def=Load();var sim=new BattleSimulation(new FightRoster(def,def));
        var sides=new FighterState[2];
        sides[seat]=Air(seat,-120*sign,30,3*sign,2,sign==1?Facing.Right:Facing.Left);
        sides[1-seat]=FighterState.Create(1-seat,1000,120*sign,sign==1?Facing.Left:Facing.Right);
        var first=Start(sides);
        BattleState Move(InputBits button)=>Step(sim,first,seat==0?button:0,seat==1?button:0);
        var inherited=Move(InputBits.LightPunch).Fighter(seat);
        Assert.Equal(F(-117*sign),inherited.PositionX);
        Assert.Equal(F(32),inherited.PositionY);
        Assert.Equal(F(3*sign),inherited.VelocityX);
        Assert.Equal(FixedPoint.FromFraction(3,2),inherited.VelocityY);

        BattleState stopped=Move(InputBits.HeavyPunch);
        Assert.Equal(F(-120*sign),stopped.Fighter(seat).PositionX);
        Assert.Equal(F(30),stopped.Fighter(seat).PositionY);
        Assert.Equal(FixedPoint.FromFraction(-1,2),stopped.Fighter(seat).VelocityY);
        stopped=Step(sim,stopped);
        // Absolute y=-24, then relative y=-2, then the current velocity.
        Assert.Equal(FixedPoint.FromFraction(51,2),stopped.Fighter(seat).PositionY);
    }

    [Theory] [InlineData(0,"hit")] [InlineData(1,"hit")] [InlineData(0,"block")]
    [InlineData(1,"block")] [InlineData(0,"whiff")] [InlineData(1,"whiff")]
    public void SourceAirAttackSettlesThroughSharedContactsAndLanding(int seat,string outcome)
    {
        var def=Load();var sim=new BattleSimulation(new FightRoster(def,def));
        var sides=new FighterState[2];
        int sign=seat==0?1:-1;
        sides[seat]=Air(seat,-24*sign,20,0,0,sign==1?Facing.Right:Facing.Left);
        sides[1-seat]=FighterState.Create(1-seat,1000,(outcome=="whiff"?180:24)*sign,sign==1?Facing.Left:Facing.Right);
        var state=Start(sides);
        InputBits guard=outcome=="block"?(seat==0?InputBits.Right:InputBits.Left):0;
        bool landing=false, paused=false, movingAfterFreeze=false;
        var fork=state;
        for(int i=0;i<50;i++) {
            if(i==3)fork=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            InputBits attack=i==0?InputBits.LightPunch:0;
            var prior=state.Fighter(seat);
            state=Step(sim,state,seat==0?attack:guard,seat==1?attack:guard);
            if(i>=3) {
                fork=Step(new BattleSimulation(new FightRoster(def,def)),fork,seat==0?attack:guard,seat==1?attack:guard);
                Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(fork));
            }
            var actor=state.Fighter(seat);
            if(prior.HitstopRemainingFrames>0) {paused=true; Assert.Equal(prior.PositionY,actor.PositionY);}
            else if(paused && actor.LogicState==FighterLogicState.AirAttack && actor.PositionY!=prior.PositionY)
                movingAfterFreeze=true;
            if(actor.LogicState==FighterLogicState.Landing) {
                Assert.Null(actor.MoveId);
                Assert.Equal(FixedPoint.Zero,actor.PositionY);
                Assert.Equal(FixedPoint.Zero,actor.VelocityY);
                Assert.False(actor.SourceVelocitySet);
                Assert.Null(actor.SourceAction!.MoveId);
                landing=true;
            }
        }
        Assert.Equal(outcome=="hit"?983:outcome=="block"?998:1000,state.Fighter(1-seat).Health);
        Assert.Equal(outcome!="whiff",paused && movingAfterFreeze);
        Assert.True(landing);
        Assert.Equal(FighterLogicState.Standing,state.Fighter(seat).LogicState);
    }

    [Fact]
    public void AbsoluteFloorPosSetRoutesToNativeLandingExactlyOnce()
    {
        var doc=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,"../../../../../tests/fixtures/r19-e2/fighter.json"))))!;
        var move=doc["moves"]!.AsArray().Single(m=>m!["moveId"]!.GetValue<string>()=="FlightPilotState827")!;
        var controllers=move["sourceProgram"]!["controllers"]!.AsArray();
        controllers[0]!["values"]!["y"]!["value"]="0";
        controllers[1]!["values"]!["y"]!["value"]="0";
        var def=FighterDataLoader.LoadDocument(doc.ToJsonString(),"owned floor snap").Definition;
        var sim=new BattleSimulation(new FightRoster(def,def));
        var state=Step(sim,Start(Air(0,-100,30,0,0,Facing.Right),
            FighterState.Create(1,1000,100,Facing.Left)),InputBits.HeavyPunch);
        Assert.Equal(F(30),state.Fighter(0).PositionY);
        state=Step(sim,state);
        Assert.Equal(FighterLogicState.Landing,state.Fighter(0).LogicState);
        Assert.Equal(F(0),state.Fighter(0).PositionY);
        Assert.Null(state.Fighter(0).MoveId);
        for(int remaining=4;remaining>0;remaining--) {
            state=Step(sim,state);
            Assert.Equal(remaining,state.Fighter(0).StunRemainingFrames);
        }
        Assert.Equal(FighterLogicState.Standing,Step(sim,state).Fighter(0).LogicState);
    }

    [Fact]
    public void NativeAirAttackCanEndItsAuthoredGeometryOnTheFinalAnimationTick()
    {
        var doc=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,"../../../../../tests/fixtures/r19-e2/fighter.json"))))!;
        var moves=doc["moves"]!.AsArray();
        var move=moves.Single(m=>m!["moveId"]!.GetValue<string>()=="FlightPilotState813")!;
        move["activeFrames"]=5; move["recoveryFrames"]=0;
        move["attacks"]![1]!["lastActiveFrame"]=4;
        var def=FighterDataLoader.LoadDocument(doc.ToJsonString(),"owned final air").Definition;
        var sim=new BattleSimulation(new FightRoster(def,def));
        var state=Start(Air(0,-25,35,0,0,Facing.Right),FighterState.Create(1,1000,200,Facing.Left));
        for(int i=0;i<7;i++)state=Step(sim,state,i==0?InputBits.LightPunch:0);
        Assert.Equal(6,state.Fighter(0).MoveElapsedFrames);
        Assert.Single(FighterBoxes.GetActiveHitboxes(state.Fighter(0),def));
        state=Step(sim,state);
        Assert.Equal(FighterLogicState.AirAttack,state.Fighter(0).LogicState);
        Assert.Empty(FighterBoxes.GetActiveHitboxes(state.Fighter(0),def));
        Assert.Null(def.FindMoveById("FlightPilotState813")!.ControlReturnsAt);
    }

    [Fact]
    public void AerialInterruptionUsesNativeReactionAndClearsSourceOwnership()
    {
        var def=Load();var sim=new BattleSimulation(new FightRoster(def,def));
        var state=Start(Air(0,-25,25,0,0,Facing.Right),Air(1,25,25,0,0,Facing.Left));
        state=Step(sim,state,InputBits.LightPunch);
        state=Step(sim,state,0,InputBits.HeavyPunch);
        var outgoing=state.Fighter(1);
        Assert.Equal("FlightPilotState827",outgoing.MoveId);
        state=Step(sim,state);
        var hit=state.Fighter(1);
        Assert.Equal(983,hit.Health);
        Assert.Equal(FighterLogicState.AirHitstun,hit.LogicState);
        Assert.Null(hit.MoveId);
        Assert.Null(hit.SourceAction!.MoveId);
        Assert.False(hit.SourceVelocitySet);
        for(int i=0;i<70;i++) state=Step(sim,state);
        Assert.Equal(FighterLogicState.Standing,state.Fighter(1).LogicState);
    }

    [Theory] [InlineData(true)] [InlineData(false)]
    public void NativeAerialCancelSwitchesOwnershipBeforeMotionAndBlocksGroundTargets(bool priority)
    {
        // Only the native adapter is rehearsed here. Importing CMD cancel chains is R19-E3.
        var doc=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,"../../../../../tests/fixtures/r19-e2/fighter.json"))))!;
        doc["useCommandPriority"]=priority;
        var move=doc["moves"]!.AsArray().Single(m=>m!["moveId"]!.GetValue<string>()=="FlightPilotState813")!;
        move["cancels"]=System.Text.Json.Nodes.JsonNode.Parse("""
           [{"targetMoveId":"FlightPilotState73","windowFirstFrame":2,"windowLastFrame":3,"phases":"Active",
             "requiresHitConfirm":false,"requiresBlockConfirm":false,"allowWhiff":true},
            {"targetMoveId":"FlightPilotState827","windowFirstFrame":2,"windowLastFrame":3,"phases":"Active",
             "requiresHitConfirm":false,"requiresBlockConfirm":false,"allowWhiff":true}]
           """);
        var def=FighterDataLoader.LoadDocument(doc.ToJsonString(),"owned native cancel rehearsal").Definition;
        var sim=new BattleSimulation(new FightRoster(def,def));
        var state=Start(Air(0,-115,25,3,0,Facing.Right),FighterState.Create(1,1000,150,Facing.Left));
        state=Step(sim,state,InputBits.LightPunch);
        state=Step(sim,state);
        state=Step(sim,state,InputBits.LightKick); // a grounded target cannot be entered from air
        var prior=state.Fighter(0);
        Assert.Equal("FlightPilotState813",prior.MoveId);
        Assert.True(FighterStateMachine.IsInCancelWindow(prior,def));
        state=Step(sim,state,InputBits.HeavyPunch);
        var actor=state.Fighter(0);
        Assert.Equal("FlightPilotState827",actor.MoveId);
        Assert.Equal(FighterLogicState.AirAttack,actor.LogicState);
        Assert.Equal(0,actor.MoveElapsedFrames);
        Assert.Equal(prior.PositionX,actor.PositionX);
        Assert.Equal(prior.PositionY,actor.PositionY);
        Assert.Equal(FixedPoint.Zero,actor.VelocityX);
        Assert.Equal(-1,actor.SourceAction!.ActiveHitDef);
        Assert.Equal(actor.MoveId,actor.SourceAction.MoveId);
    }

    [Fact]
    public void GroundFrictionAndSourceFlagAreOrderedAndDoNotLeak()
    {
        var def=Load();var sim=new BattleSimulation(new FightRoster(def,def));
        var state=Start(FighterState.Create(0,1000,-100,Facing.Right),FighterState.Create(1,1000,100,Facing.Left));
        FixedPoint[] positions=[F(-94),F(-91),FixedPoint.FromFraction(-179,2),FixedPoint.FromFraction(-179,2)];
        for(int i=0;i<positions.Length;i++) {
            state=Step(sim,state,i==0?InputBits.LightKick:0);
            Assert.Equal(positions[i],state.Fighter(0).PositionX);
        }
        // Mimic a target crossing over during the source move before its native exit.
        state=new BattleState(state.Frame,[state.Fighter(0),state.Fighter(1) with {PositionX=F(-210)}],
            state.StateVersion,state.Round);
        state=Step(sim,state);
        Assert.Equal(FighterLogicState.Standing,state.Fighter(0).LogicState);
        Assert.Equal(Facing.Right,state.Fighter(0).Facing);
        state=Step(sim,state);
        Assert.Equal(Facing.Left,state.Fighter(0).Facing);
        Assert.False(state.Fighter(0).SourceVelocitySet);
    }

    [Fact]
    public void AirDisplacementIsClampedAtEitherPhysicalWall()
    {
        var def=Load();var sim=new BattleSimulation(new FightRoster(def,def));
        var stage=StageDefinition.CreateDefault();
        foreach(int sign in new[]{-1,1}) {
            var wall=(sign>0?stage.MaxX:stage.MinX);
            var actor=Air(0,0,17,20*sign,0,sign>0?Facing.Right:Facing.Left) with {PositionX=wall-F(sign)};
            var state=Step(sim,Start(actor,FighterState.Create(1,1000,0,Facing.Right)),InputBits.LightPunch);
            Assert.Equal(wall,state.Fighter(0).PositionX);
            Assert.Equal(FighterLogicState.AirAttack,state.Fighter(0).LogicState);
        }
    }
}
