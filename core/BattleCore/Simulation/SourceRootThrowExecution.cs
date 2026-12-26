using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

// The only enabled source shape is the observed mirror. No roster or source
// compiler uses these bodies. State numbers are scoped to their owning seat.
public sealed record RootLifePayment(int Frame, int Before, int Request, float Defense, int Damage)
{
    internal static RootLifePayment Resolve(int frame, int life)
    {
        // The fixed mirror has var(5)=0 and fvar(1)=1 at the element-17 edge.
        const int bonus = 0;
        const float scale = 1;
        int request = -(int)MathF.Ceiling((32 + bonus) * scale * 1000 / 145);
        float multiplier = life switch
        {
            >= 1000 => 1f, >= 888 => .96f, >= 777 => .92f, >= 666 => .88f,
            >= 555 => .84f, >= 444 => .80f, >= 333 => .68f, >= 222 => .64f,
            >= 111 => .52f, >= 10 => .48f, > 0 => .24f,
            _ => throw new ArgumentOutOfRangeException(nameof(life))
        };
        float defense = 100f * (1f / multiplier) / 100f;
        double amount = Math.Clamp(-(double)request / defense, 1d, life);
        return new(frame, life, request, defense, (int)Math.Round(amount, MidpointRounding.AwayFromZero));
    }
}

// Contact facts, never a frozen BattleState. The ground convention for this
// source body is Y positive down. The public fighter projection is Y up.
public sealed record RootGrab(int Frame, int Issuer, int HitId, int Facing,
    FixedPoint FromX, FixedPoint ToX, int Life);

public sealed record SourceRootThrowExecution(RootGrab Grab, int IssuerState, int IssuerTime,
    int LibrarySeat, int StateNumber, int Time, bool Pending, int? BoundTo, int Pause, int NextPause,
    FixedPoint IssuerX, float X, float Y, float VelocityY, RootLifePayment? Payment)
{
    internal const int HitId = 1500;
    internal const int ClockOrigin = 125; // first round tick in the fixed pre-match schedule
    internal const int Width = 90, Bind = 85, Limit = 295;
    internal const int LifeEdge = 101, TransferEdge = 151, AnimationEnd = 185;
    internal bool Released => StateNumber is 5120 or 5150 or 0;
    internal bool Lethal => Payment is {} p && p.Before == p.Damage;
    internal int Receiver => 1 - Grab.Issuer;

    private static FixedPoint Edge(FixedPoint x,int dir) =>
        x*dir > Limit-Width ? dir*(Limit-Width) : x;
    private static float FlightX(float x,int dir) => Math.Clamp(x+dir*10.8f,-Limit,Limit);

    internal static SourceRootThrowExecution Start(RootGrab g)
    {
        if (g.Issuer is not (0 or 1) || g.HitId != HitId || g.Facing != (g.Issuer == 0 ? 1 : -1) ||
            g.Frame < 40 || g.Life is < 1 or > 1500 || g.FromX < -Limit || g.FromX > Limit ||
            g.ToX < -Limit || g.ToX > Limit || (g.ToX-g.FromX)*g.Facing < 30 || (g.ToX-g.FromX)*g.Facing > 48)
            throw new ArgumentException("Invalid standing root contact.");
        if (RootLifePayment.Resolve(g.Frame, g.Life).Damage == g.Life && ((g.Frame+ClockOrigin)&1)==0)
            throw new NotSupportedException("Shifted lethal capture is unproved.");
        // The observed own-state velocities still point into the wall. Do
        // not silently zero that momentum at a free-space SelfState.
        float endX=(float)(Edge(g.FromX,g.Facing)+g.Facing*Bind).ToDouble();
        for (int i=TransferEdge;i<AnimationEnd;i++) endX=FlightX(endX,g.Facing);
        if (endX!=g.Facing*Limit)
            throw new NotSupportedException("Own-state drift away from the wall is unproved.");
        return new(g,1501,0,g.Issuer,1502,0,true,null,0,0,g.FromX,(float)g.ToX.ToDouble(),0,0,null);
    }

    internal SourceRootThrowExecution Tick(int frame)
    {
        if (NextPause > 0)
            return this with { Pause = NextPause, NextPause = NextPause-1 };

        int a = IssuerTime;
        var n = this with { Pending=false, BoundTo=null, Pause=0, IssuerTime=a+1, Time=Time+1 };
        if (IssuerState == 1501)
        {
            if (a == 0)
            {
                // Width constrains the issuer before the one-tick default bind.
                int dir = Grab.Facing;
                FixedPoint x = Edge(IssuerX,dir);
                n = n with { IssuerX=x, X=(float)(x+dir*Bind).ToDouble(), BoundTo=Grab.Issuer };
            }
            if (a == LifeEdge)
            {
                if (Payment != null) throw new InvalidOperationException("Repeated life payment.");
                n = n with { Payment=RootLifePayment.Resolve(frame,Grab.Life) };
            }
            if (a == TransferEdge)
                n = n with { StateNumber=1406, Time=1, VelocityY=-8.4f };
            if (a == AnimationEnd)
                n = n with { IssuerState=0, IssuerTime=1 };
        }

        switch (n.StateNumber)
        {
            case 1502 when n.LibrarySeat == Grab.Issuer && n.IssuerState == 1501:
                return n;
            case 1406 when n.LibrarySeat == Grab.Issuer:
                // TargetState initializes the new body in this same tick.
                int t = n.Time-1;
                if (VelocityY > 0 && Y >= 0)
                {
                    if (n.IssuerState != 0 || X!=Grab.Facing*Limit)
                        throw new NotSupportedException("Early or unobserved free-space landing.");
                    return n with { LibrarySeat=Receiver, StateNumber=5100, Time=1, Y=0, VelocityY=0 };
                }
                if (n.IssuerState != 1501) throw new NotSupportedException("Interrupted fall.");
                float vy = n.VelocityY + (t > 4 ? .66f : 0);
                return n with {
                    X=FlightX(X,Grab.Facing), Y=Y+vy, VelocityY=vy,
                    NextPause = !Lethal && t < 12 && (ClockOrigin+frame)%2==0 ? 2 : 0
                };
            case 5100 when n.LibrarySeat == Receiver:
                return Time < 4 ? n : n with { StateNumber=5101, Time=1, Y=20, VelocityY=-4.1f };
            case 5101 when n.LibrarySeat == Receiver:
                if (VelocityY > 0 && Y >= 12)
                    return n with { StateNumber=5110, Time=1, Y=0, VelocityY=0 };
                float bounce = VelocityY + .4f;
                return n with { Y=Y+bounce, VelocityY=bounce };
            case 5110 when n.LibrarySeat == Receiver:
                return Time < (Lethal ? 3 : 30) ? n : n with { StateNumber=Lethal ? 5150 : 5120, Time=1 };
            case 5120 when n.LibrarySeat == Receiver && !Lethal:
                return Time < 27 ? n : n with { StateNumber=0, Time=1 };
            default:
                throw new NotSupportedException("Unproved interruption, state body or library.");
        }
    }

    private static FixedPoint Project(float value) =>
        FixedPoint.FromRaw((long)Math.Round((double)value*FixedPoint.Scale));

    internal FighterState ProjectReceiver(FighterState f)
    {
        var logic = StateNumber switch {
            1502 => FighterLogicState.Thrown, 1406 => FighterLogicState.AirHitstun,
            5120 => FighterLogicState.Wakeup, 0 => FighterLogicState.Standing,
            _ => FighterLogicState.Knockdown };
        return f with {
            PositionX=Project(X), PositionY=Project(Math.Max(0,-Y)),
            VelocityX=StateNumber==1406 ? Project(10.8f*Grab.Facing) : 0,
            VelocityY=StateNumber==1406 ? Project(-VelocityY) : 0,
            Health=Grab.Life-(Payment?.Damage ?? 0), LogicState=logic, LogicStateTicks=Time,
            StunRemainingFrames=logic switch {
                FighterLogicState.Knockdown => 1, FighterLogicState.Wakeup => 28-Time, _ => 0 },
            LandingWakeupFrames=0
        };
    }

    internal FighterState ProjectIssuer(FighterState f) => f with {
        PositionX=IssuerX, LogicState=IssuerState==0 ? FighterLogicState.Standing : FighterLogicState.Recovery,
        HitConfirmFrame=IssuerState==0 ? -1 : Grab.Frame, LastContactMoveTick=null,
        MoveId=IssuerState==0 ? null : "capture", MoveStartedFrame=IssuerState==0 ? -1 : Grab.Frame-40,
        PhaseRemainingFrames=IssuerState==0 ? 0 : AnimationEnd+1-IssuerTime,
        MoveElapsedFrames=IssuerState==0 ? 0 : 41+IssuerTime, LogicStateTicks=IssuerTime
    };
}
