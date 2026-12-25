using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using Xunit.Abstractions;

namespace NewKOF.BattleCore.Tests;

public sealed class MainHopGeometryTests(ITestOutputHelper output)
{
    private static FixedPoint U(int n) => FixedPoint.FromInt(n);
    private static string Profile(string mode) => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        "../../../../../data/characters", $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
    private static FighterDefinition Load(string mode) => FighterDataLoader.Load(File.ReadAllText(Profile(mode)), Profile(mode));
    private static FighterDefinition LowCrouch(string mode)
    {
        var root = JsonNode.Parse(File.ReadAllText(Profile(mode)))!;
        var crouch = root["groundHurtboxes"]!["crouching"]!;
        foreach (var box in crouch.AsArray())
            box!["maxY"]!["numerator"] = 30;
        return FighterDataLoader.Load(root.ToJsonString(), "original-test-low-crouch");
    }
    private static BattleState Cross(FighterDefinition attacker, FighterDefinition opponent, int seat,
        int y, int vx, bool crouching, int vy = 0, int startX = -30)
    {
        int sign = seat == 0 ? 1 : -1;
        FighterState air = FighterState.Create(seat, 1000, sign * startX, seat == 0 ? Facing.Right : Facing.Left) with
        {
            LogicState = FighterLogicState.Airborne, PositionY = U(y), VelocityX = U(sign * vx),
            VelocityY = U(vy), JumpKind = JumpKind.HyperHop
        };
        FighterState ground = FighterState.Create(1-seat, 1000, 0, seat == 0 ? Facing.Left : Facing.Right) with
        { LogicState = crouching ? FighterLogicState.Crouching : FighterLogicState.Standing };
        var sim = new BattleSimulation(seat == 0 ? new FightRoster(attacker, opponent) : new FightRoster(opponent, attacker));
        var state = new BattleState(0, seat == 0 ? [air, ground] : [ground, air], BattleState.CurrentStateVersion);
        InputBits input = crouching ? InputBits.Down : InputBits.None;
        return sim.Step(state, new FrameInput(0, seat == 0 ? InputBits.None : input,
            seat == 0 ? input : InputBits.None)).State;
    }
    public static IEnumerable<object[]> Cases() => from mode in new[] {"default","mode1","mode2"}
        from seat in new[] {0,1} select new object[] {mode,seat};

    private static bool Crossed(BattleState s, int seat) => seat == 0
        ? s.Fighter(seat).PositionX > s.Fighter(1-seat).PositionX
        : s.Fighter(seat).PositionX < s.Fighter(1-seat).PositionX;

    [Theory, MemberData(nameof(Cases))]
    public void GeometricallySeparatedSizeBoxesPermitLowHopCrossover(string mode,int seat)
    {
        var f = Load(mode);
        var next = Cross(f,f,seat,62,70,false);
        Assert.True(Crossed(next,seat), $"clearance: attacker={next.Fighter(seat).PositionX}, opponent={next.Fighter(1-seat).PositionX}");
        Assert.Equal(U(0), next.Fighter(1-seat).PositionX);
    }

    [Theory, MemberData(nameof(Cases))]
    public void LowSweepStillPreventsRealTunnellingIncludingInitiallyTouching(string mode,int seat)
    {
        var f=Load(mode);
        foreach(int start in new[] {-30,-22})
        {
            var next = Cross(f,f,seat,20,70,false,startX:start);
            Assert.False(Crossed(next,seat));
            Assert.True(next.Fighter(1-seat).PositionX != U(0));
        }
    }

    [Theory, MemberData(nameof(Cases))]
    public void LandingTickDoesNotTunnelThroughAStandingOpponent(string mode,int seat)
    {
        var f=Load(mode);
        var next=Cross(f,f,seat,1,70,false,vy:-4);
        Assert.False(Crossed(next,seat));
    }

    [Theory, MemberData(nameof(Cases))]
    public void LowerCrouchingHurtboxesPermitCrossoverAtSameHeightAsBlockedStanding(string mode,int seat)
    {
        var f=Load(mode); var defender=LowCrouch(mode);
        var standing=Cross(f,defender,seat,40,70,false);
        var crouching=Cross(f,defender,seat,40,70,true);
        Assert.False(Crossed(standing,seat));
        Assert.True(Crossed(crouching,seat));
        Assert.Equal(U(0),crouching.Fighter(1-seat).PositionX);
    }

    [Theory, MemberData(nameof(Cases))]
    public void DirectionalAirIdleMatchesTheExistingSourceAuthoredNeutralBox(string mode,int seat)
    {
        var f=Load(mode);
        var air=FighterState.Create(seat,1000,0,seat==0?Facing.Right:Facing.Left) with
        {LogicState=FighterLogicState.Airborne,PositionY=U(40),VelocityX=U(seat==0?4:-4),JumpKind=JumpKind.HyperHop};
        var neutral=air with {VelocityX=FixedPoint.Zero};
        Assert.Equal(FighterBoxes.GetHurtboxes(neutral,f), FighterBoxes.GetHurtboxes(air,f));
        Assert.Equal(U(73),FighterBoxes.GetHurtboxes(air,f)[0].MinY);
    }

    [Theory, MemberData(nameof(Cases))]
    public void DisplayedOriginalPushboxUsesActualBodyHeightAndAirWidths(string mode,int seat)
    {
        var f=Load(mode);
        var standing=FighterState.Create(seat,1000,0,seat==0?Facing.Right:Facing.Left);
        var air=standing with {LogicState=FighterLogicState.Airborne,PositionY=U(40)};
        var a=FighterBoxes.GetOriginalPushbox(standing,f);
        var b=FighterBoxes.GetOriginalPushbox(air,f);
        Assert.Equal(U(60),a.MaxY-a.MinY);
        Assert.Equal(U(60),b.MaxY-b.MinY);
        Assert.Equal(U(31),a.MaxX-a.MinX);
        Assert.Equal(U(23),b.MaxX-b.MinX);
        Assert.Equal(U(40),b.MinY);
    }

    [Theory, MemberData(nameof(Cases))]
    public void TraceActualShortAndHyperHopAgainstTrainingPostures(string mode,int seat)
    {
        var f=Load(mode); int sign=seat==0?1:-1;
        var forward=seat==0?InputBits.Right:InputBits.Left;
        var sim=new BattleSimulation(new FightRoster(f,f,usePlayerRecoveryRules:true));
        int crouchCrossings=0;
        int uprightCrossings=0;
        foreach(bool hyper in new[]{false,true})
        foreach(bool crouch in new[]{false,true})
        foreach(int distance in new[]{28,32,40,48})
        {
            var a=FighterState.Create(seat,1000,-sign*distance,seat==0?Facing.Right:Facing.Left);
            var b=FighterState.Create(1-seat,1000,0,seat==0?Facing.Left:Facing.Right) with
            {LogicState=crouch?FighterLogicState.Crouching:FighterLogicState.Standing};
            var state=new BattleState(0,seat==0?[a,b]:[b,a],BattleState.CurrentStateVersion);
            FixedPoint apex=U(0); bool crossed=false; JumpKind kind=JumpKind.None;
            for(int i=0;i<55;i++)
            {
                InputBits jump=hyper?(i==0?InputBits.Down:i==1?forward:i==2?forward|InputBits.Up:InputBits.None)
                    :(i==0?forward|InputBits.Up:InputBits.None);
                var dummy=crouch?InputBits.Down:InputBits.None;
                state=sim.Step(state,new FrameInput(state.Frame,seat==0?jump:dummy,seat==1?jump:dummy)).State;
                var s=state.Fighter(seat);
                if(s.PositionY>apex) apex=s.PositionY;
                if(s.JumpKind!=JumpKind.None) kind=s.JumpKind;
                crossed |= Crossed(state,seat);
            }
            Assert.Equal(hyper?JumpKind.HyperHop:JumpKind.ShortHop,kind);
            if(crossed && crouch) crouchCrossings++;
            if(crossed && !crouch) uprightCrossings++;
            output.WriteLine($"{mode} seat={seat} {kind} crouch={crouch} distance={distance} apex={apex} crossed={crossed} attacker={state.Fighter(seat).PositionX} dummy={state.Fighter(1-seat).PositionX}");
        }
        Assert.Equal(8,crouchCrossings);
        Assert.Equal(0,uprightCrossings);
    }
}
