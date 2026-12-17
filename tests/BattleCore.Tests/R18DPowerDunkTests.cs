using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R18DPowerDunkTests
{
    [Theory]
    [InlineData("default",0,1400,6,43,60,3,9)]
    [InlineData("default",1,1400,6,43,60,3,9)]
    [InlineData("default",0,1410,9,52,71,3.75,10.5)]
    [InlineData("default",1,1410,9,52,71,3.75,10.5)]
    [InlineData("mode2",0,1450,10,47,64,3,9)]
    [InlineData("mode2",1,1450,10,47,64,3,9)]
    [InlineData("mode2",0,1460,11,54,73,3.75,10.5)]
    [InlineData("mode2",1,1460,11,54,73,3.75,10.5)]
    public void Real623InputsAndExactUnblockedFlight(string mode,int seat,int source,int first,int landing,int total,double vx,double vy)
    {
        var h=new Duel(mode,seat,source>1450||source==1410,320);
        h.Launch(source);
        var move=h.All.FindMoveById(h.Actor.MoveId!)!;
        var stanceRow=MoveListBuilder.BuildRows(h.Roster,seat).Single(r=>r.Move.MoveId==h.Actor.MoveId);
        Assert.Equal(5,stanceRow.ActionBufferFrames);
        Assert.Equal(total,move.TotalFrames);
        Assert.Equal((first,landing),(move.AirMotion!.TakeoffFrame,move.AirMotion.LandingFrame));
        double y=0;
        for (int t=1;t<total;t++)
        {
            h.Step(); Assert.Equal(t,h.Actor.MoveElapsedFrames);
            if(t>=first&&t<landing) y+=vy-.5*(t-first);
            else y=0;
            Assert.Equal(y,h.Actor.PositionY.ToDouble(),4);
            Assert.Equal(t>=first&&t<landing,h.Actor.AuthoredAirMotion);
            if(t>=first&&t<landing)Assert.Equal(vx,Math.Abs(h.Actor.VelocityX.ToDouble()),4);
        }
        h.Step(); Assert.Null(h.Actor.MoveId);
        Assert.DoesNotContain(h.Events,e=>e.Type is BattleEventType.Hit or BattleEventType.Blocked);
    }

    [Theory]
    [InlineData("mode2",false,6,true)]
    [InlineData("mode2",false,9,true)]
    [InlineData("mode2",false,5,false)]
    [InlineData("mode2",false,10,false)]
    [InlineData("mode2",true,7,false)]
    [InlineData("default",false,6,false)]
    public void BrakeOnlyOnWeakMode2AndInsideCaptureWindow(string mode,bool strong,int tick,bool yes)
    {
        var h=new Duel(mode,0,strong,320);
        h.Launch(mode=="default"?1400:(strong?1460:1450));
        for (int t=1;t<tick;t++)h.Step();
        h.Step(InputBits.LightPunch|InputBits.LightKick);
        for(int i=0;i<8;i++)h.Step();
        Assert.Equal(yes,h.States.Contains("TerryPowerDunk1455"));
        if(yes)
        {
            Assert.Equal(FixedPoint.Zero,h.Actor.PositionY);
            var row=MoveListBuilder.BuildRows(h.Roster,0).Single(r=>r.Move.MoveId=="TerryPowerDunk1455");
            Assert.Equal((0,0,25),(row.StartupFrames,row.ActiveFrames,row.RecoveryFrames));
            Assert.Empty(row.Move.Attacks);
        }
    }

    [Theory]
    [InlineData("default",1400,29,43)] [InlineData("default",1410,34,52)]
    [InlineData("mode2",1450,33,47)] [InlineData("mode2",1460,36,54)]
    public void SameDropHitboxUsesSlamOnlyAgainstAir(string mode,int source,int drop,int land)
    {
        bool strong=source is 1410 or 1460;
        var airborne=new Duel(mode,0,strong,320);
        airborne.Launch(source);
        for(int i=1;i<drop;i++) airborne.Step();
        // Move and opponent are still simulated by the real entry point; this fixture
        // isolates target posture from input travel, damage randomness, and board edges.
        airborne.PlaceTarget(airborne.Actor.PositionX+FixedPoint.FromInt(47),
            airborne.Actor.PositionY-FixedPoint.FromInt(20),true);
        airborne.Step();
        var hit=Assert.Single(airborne.Events,e=>e.Type==BattleEventType.Hit);
        Assert.Equal("TerryPowerDunk"+source,hit.MoveId);
        Assert.Equal(LaunchReactionPhase.Shake,airborne.Target.LaunchReaction?.Phase);
        Assert.Equal(-12,airborne.Target.VelocityY.ToDouble());
        Assert.Equal(6,Math.Abs(airborne.Target.VelocityX.ToDouble()));
        var history=new List<FighterState>();
        for(int i=0;i<100;i++){ airborne.Step();history.Add(airborne.Target); }
        var fall=history.First(f=>f.LaunchReaction?.Phase==LaunchReactionPhase.Fall);
        var impact=history.Single(f=>f.LaunchReaction is {Phase:LaunchReactionPhase.Impact,Ticks:1});
        var bounce=history.Single(f=>f.LaunchReaction is {Phase:LaunchReactionPhase.Bounce,Ticks:1});
        Assert.Equal(-12,fall.VelocityY.ToDouble());
        Assert.True(BattleSimulation.IsMoveInvulnerable(airborne.All,fall,HitImmunity.All));
        Assert.True(BattleSimulation.IsMoveInvulnerable(airborne.All,impact,HitImmunity.All));
        Assert.False(BattleSimulation.IsMoveInvulnerable(airborne.All,bounce,HitImmunity.Throw));
        Assert.Equal(4.5,bounce.VelocityY.ToDouble());Assert.Equal(2,Math.Abs(bounce.VelocityX.ToDouble()));
        Assert.Null(history[^1].LaunchReaction);

        var ground=new Duel(mode,1,strong,320);
        ground.Launch(source);
        for(int i=1;i<land-1;i++)ground.Step();
        ground.PlaceTarget(ground.Actor.PositionX-FixedPoint.FromInt(47),FixedPoint.Zero,false);
        ground.Step();
        Assert.Contains(ground.Events,e=>e.Type==BattleEventType.Hit);
        Assert.Equal(FighterLogicState.Hitstun,ground.Target.LogicState);
        Assert.Null(ground.Target.LaunchReaction);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void Mode2WeakBrakeCanLatchDuringHitstopWithoutDiving(int seat)
    {
        var h=new Duel("mode2",seat,false,32,wall:true);
        h.Launch(1450);
        for (int j=0;j<11 && h.Actor.HitstopRemainingFrames==0;j++)h.Step();
        Assert.InRange(h.Actor.MoveElapsedFrames,6,9);
        Assert.True(h.Actor.HitstopRemainingFrames>1);
        int t=h.Actor.MoveElapsedFrames;
        h.Step(InputBits.LightPunch|InputBits.LightKick);
        Assert.Equal(t,h.Actor.MoveElapsedFrames);
        Assert.Equal("TerryPowerDunk1450",h.Actor.MoveId);
        while(h.Actor.HitstopRemainingFrames>0)h.Step();
        h.Step();
        Assert.Equal("TerryPowerDunk1455",h.Actor.MoveId);
        Assert.False(h.Actor.AuthoredAirMotion);
        Assert.Equal(FixedPoint.Zero,h.Actor.PositionY);
    }

    [Fact]
    public void PlantedEffectBindsForExactlyNineFramesNotItsEntireLifetime()
    {
        const string mode="mode2",move="TerryPowerDunk1450";
        var d=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../data/characters",$"terry98-mvp-d-{mode}"));
        var binding=SpriteBinding.Parse(File.ReadAllText(Path.Combine(d,"binding.json")),$"terry98-mvp-d-{mode}");
        var effect=Assert.Single(binding.EffectsFor(move));
        Assert.True(effect.FollowOwner); Assert.Equal(9,effect.BindTicks); Assert.True(effect.Duration>9);
        var owner=FighterState.Create(0,1000,10,Facing.Right) with
        {
            MoveId=move,LogicState=FighterLogicState.Active,MoveStartedFrame=3,MoveElapsedFrames=effect.Tick+8,
        };
        Assert.Equal(8,effect.SampleOwner(owner,move,3)?.Tick);
        Assert.Null(effect.SampleOwner(owner with{MoveElapsedFrames=effect.Tick+9},move,3));
    }

    [Theory]
    [InlineData("default",0)] [InlineData("mode2",1)]
    public void SimultaneousBDIsNotAWeakOrStrongDunk(string mode,int seat)
    {
        var h=new Duel(mode,seat,false,320);
        h.Step(h.Forward); h.Step(InputBits.Down);
        h.Step(InputBits.Down|h.Forward|InputBits.LightKick|InputBits.HeavyKick);
        for(int i=0;i<7;i++)h.Step();
        Assert.DoesNotContain(h.States,s=>s.StartsWith("TerryPowerDunk"));
        Assert.Equal(0,h.Actor.Power);
    }

    private sealed class Duel
    {
        public readonly FighterDefinition All;
        public readonly FightRoster Roster;
        public readonly int Seat;
        public readonly InputBits Forward,Down=InputBits.Down,Button;
        public readonly List<BattleEvent> Events=[];
        public readonly HashSet<string> States=[];
        private readonly BattleSimulation _sim;
        public BattleState State;
        public FighterState Actor=>State.Fighter(Seat);
        public FighterState Target=>State.Fighter(1-Seat);
        public Duel(string mode,int seat,bool strong,int gap,bool wall=false)
        {
            Seat=seat;Forward=seat==0?InputBits.Right:InputBits.Left;
            Button=strong?InputBits.HeavyKick:InputBits.LightKick;
            var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../data/characters",$"terry98-mvp-d-{mode}",$"{mode}.fighter.json"));
            All=FighterDataLoader.Load(File.ReadAllText(path),path);
            Roster=new FightRoster(All,All,usePlayerRecoveryRules:true);
            _sim=new BattleSimulation(Roster,new StageDefinition(-2000,2000,0,32));
            int offset=wall?(seat==0?1999-gap:-1999+gap):0;
            State=new BattleState(0,[FighterState.Create(0,1000,offset-gap,Facing.Right),FighterState.Create(1,1000,offset+gap,Facing.Left)],BattleState.CurrentStateVersion);
        }
        public void Step(InputBits a=InputBits.None,InputBits b=InputBits.None)
        {
            var r=_sim.Step(State,new FrameInput(State.Frame,Seat==0?a:b,Seat==0?b:a));
            State=r.State;Events.AddRange(r.Events);
            if(Actor.MoveId is { } id)States.Add(id);
        }
        public void PlaceTarget(FixedPoint x, FixedPoint y, bool air)
        {
            var fighters=State.Fighters.ToArray();
            fighters[1-Seat]=Target with {PositionX=x,PositionY=y,
                LogicState=air?FighterLogicState.Airborne:FighterLogicState.Standing,
                JumpKind=air?JumpKind.HighJump:JumpKind.None};
            State=new BattleState(State.Frame,fighters,State.StateVersion,State.Round,State.Projectiles,
                State.NextProjectileId,State.RoundTimerRemainingFrames);
        }
        public void Launch(int source)
        {
            Step(Forward);Step(Down);Step(Down|Forward|Button);
            Assert.Equal("TerryPowerDunk"+source,Actor.MoveId);
        }
    }
}
