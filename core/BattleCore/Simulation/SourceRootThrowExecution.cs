using System.Text.Json.Serialization;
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
    internal const int ClockOrigin = 125; // legacy F3 wire
    private const int Limit = 295;
    private static RootThrowRoute Route => RootThrowRoute.Mirror;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public float Slide {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public float? FloorEdge {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? Travel {get;init;}
    internal bool Released => StateNumber is 5120 or 5150 or 0;
    internal bool Lethal => Payment is {} p && p.Before == p.Damage;
    internal int Receiver => 1 - Grab.Issuer;

    private static FixedPoint Edge(FixedPoint x,int dir,RootThrowLedger? ledger=null)
    {
        if (ledger?.Contract.View==RootThrowView.Wide)
            return x;
        var front=ledger==null ? (FixedPoint)Limit :
            FixedPoint.FromFraction(ledger.CenterQuarters*dir,4)+145;
        return x*dir>front-Route.Width ? (front-Route.Width)*dir : x;
    }
    private static float FlightX(float x,int dir) => Math.Clamp(x+dir*Route.FlightSpeed,-Limit,Limit);

    internal static SourceRootThrowExecution Start(RootGrab g,RootThrowContract? contract)
    {
        int envelope=contract?.Envelope ?? Limit;
        if (g.Issuer is not (0 or 1) || g.HitId != Route.Hit || g.Facing != (g.Issuer == 0 ? 1 : -1) ||
            g.Frame < Route.Startup || g.Life is < 1 or > 1500 || g.FromX < -envelope || g.FromX > envelope ||
            g.ToX < -envelope || g.ToX > envelope || (g.ToX-g.FromX)*g.Facing < 30 ||
            (g.ToX-g.FromX)*g.Facing > (contract==null ? 48 : Route.Range))
            throw new ArgumentException("Invalid standing root contact.");
        if (contract==null && RootLifePayment.Resolve(g.Frame, g.Life).Damage == g.Life && ((g.Frame+ClockOrigin)&1)==0)
            throw new NotSupportedException("Shifted lethal capture is unproved.");
        if (contract==null)
        {
            float endX=(float)(Edge(g.FromX,g.Facing)+g.Facing*Route.Offset).ToDouble();
            for (int i=Route.TransferTick;i<Route.EndTick;i++) endX=FlightX(endX,g.Facing);
            if (endX!=g.Facing*Limit)
                throw new NotSupportedException("The F3 projection requires the stage wall.");
        }
        return new(g,Route.Action,0,Route.Library(Route.Borrowed,g.Issuer),Route.Borrowed,0,
            true,null,0,0,g.FromX,(float)g.ToX.ToDouble(),0,0,null);
    }

    // When the camera is stretched over both roots the reachable edge is
    // the previous midpoint (quarter-unit camera grid) plus half the 290 span.
    // Before that regime the edge cannot constrain this body's speed.
    private float AdvanceX(float speed,RootThrowContract contract)
    {
        int dir=Grab.Facing;
        float local=X*dir;
        if (contract.View==RootThrowView.Wide)
        {
            if (local+speed>contract.Envelope)
                throw new NotSupportedException("Unobserved wide stage edge.");
            return dir*(local+speed);
        }
        if (FloorEdge.HasValue) return dir*Math.Min(local+speed,FloorEdge.Value);
        float midpoint=((float)IssuerX.ToDouble()*dir+local)*.5f;
        float limit=Math.Clamp(MathF.Round(midpoint*4,MidpointRounding.AwayFromZero)*.25f+145,-5,Limit);
        return dir*Math.Min(local+speed,limit);
    }

    // Record displacement, not proposed input. A wall can consume a walk
    // without moving the issuer. Only restore validation replays this path.
    internal SourceRootThrowExecution Follow(bool moved)
    {
        int dir=Grab.Facing;
        var x=IssuerX*dir;
        var edge=Project(X)*dir-30;
        if (moved)
        {
            x+=RootThrowRoute.Walk;
            if (x>edge) x=edge;
            if (x<=IssuerX*dir) throw new ArgumentException("Unreachable issuer movement.");
        }
        float? screen=FloorEdge;
        if (screen is float prior)
        {
            // While the body rests on the floor it does not pull the camera.
            // Fixed 60 Hz, three tension adjustments, then quarter-unit rounding.
            float target=Math.Min(Limit,145+((float)x.ToDouble()+X*dir)*.5f);
            for (int i=0;i<3;i++)
                prior=Math.Min(target,prior+(target-prior)*.05f+.1f);
            screen=MathF.Round(prior*4,MidpointRounding.AwayFromZero)*.25f;
        }
        return this with {IssuerX=x*dir, FloorEdge=screen, Travel=Travel+(moved ? "1" : "0")};
    }

    internal SourceRootThrowExecution Tick(int frame,RootThrowLedger? ledger)
    {
        var contract=ledger?.Contract;
        if (NextPause > 0)
            return this with { Pause = NextPause, NextPause = NextPause-1 };

        int a = IssuerTime;
        var n = this with { Pending=false, BoundTo=null, Pause=0, IssuerTime=a+1, Time=Time+1 };
        if (IssuerState == Route.Action)
        {
            if (a == 0)
            {
                // Width constrains the issuer before the one-tick default bind.
                int dir = Grab.Facing;
                FixedPoint x = Edge(IssuerX,dir,ledger);
                n = n with { IssuerX=x, X=(float)(x+dir*Route.Offset).ToDouble(), BoundTo=Grab.Issuer };
            }
            if (a == Route.PaymentTick)
            {
                if (Payment != null) throw new InvalidOperationException("Repeated life payment.");
                n = n with { Payment=RootLifePayment.Resolve(frame,Grab.Life) };
            }
            if (a == Route.TransferTick)
                n = n with { StateNumber=Route.Transfer, Time=1, VelocityY=Route.Launch };
            if (a == Route.EndTick)
                n = n with { IssuerState=0, IssuerTime=1 };
        }

        if (n.LibrarySeat!=Route.Library(n.StateNumber,Grab.Issuer))
            throw new ArgumentException("Invalid state owner.");
        switch (n.StateNumber)
        {
            case var hold when hold==Route.Borrowed && n.IssuerState==Route.Action:
                return n;
            case var fall when fall==Route.Transfer:
                // TargetState initializes the new body in this same tick.
                int t = n.Time-1;
                if (VelocityY > 0 && Y >= 0)
                {
                    if (n.IssuerState != 0 || contract==null && X!=Grab.Facing*Limit)
                        throw new NotSupportedException("Early or unobserved free-space landing.");
                    float slide=contract==null ? 0 : Route.FlightSpeed*.75f;
                    return n with { LibrarySeat=Route.Library(Route.Own,Grab.Issuer),
                        FloorEdge=contract?.View==RootThrowView.Standard ? X*Grab.Facing : null,
                        Slide=slide,
                        StateNumber=Route.Own, Time=1, Y=0, VelocityY=0 };
                }
                if (n.IssuerState != Route.Action) throw new NotSupportedException("Interrupted fall.");
                float vy = n.VelocityY + (t > 4 ? Route.Gravity : 0);
                int gameTime=checked((contract?.FirstGameTime ?? ClockOrigin)+frame);
                return n with {
                    X=contract==null ? FlightX(X,Grab.Facing) : AdvanceX(Route.FlightSpeed,contract),
                    Y=Y+vy, VelocityY=vy,
                    NextPause = !Lethal && t<Route.PauseWindow && gameTime%2==0 ? Route.PauseLength : 0
                };
            case var own when own==Route.Own:
                return Time < 4 ? n : n with { StateNumber=5101, Time=1, Y=20, VelocityY=-4.1f };
            case 5101 when n.LibrarySeat == Receiver:
                if (VelocityY > 0 && Y >= 12)
                    return n with { StateNumber=5110, Time=1, Y=0, VelocityY=0, Slide=Slide*.85f,
                        X=contract==null ? X : AdvanceX(Slide*.85f,contract) };
                float bounce = VelocityY + .4f;
                return n with { Y=Y+bounce, VelocityY=bounce, FloorEdge=null,
                    X=contract==null ? X : AdvanceX(Slide,contract) };
            case 5110 when n.LibrarySeat == Receiver:
                if (Time >= (Lethal ? 3 : 30))
                    return n with { StateNumber=Lethal ? 5150 : 5120, Time=1, Slide=0 };
                return contract==null ? n : n with { X=AdvanceX(Slide*.85f,contract), Slide=Slide*.85f };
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
            // Ground velocity stays zero in FighterState. The own-state
            // slide belongs to this source controller, not generic movement.
            VelocityX=StateNumber==Route.Transfer ? Project(Route.FlightSpeed*Grab.Facing) : 0,
            VelocityY=StateNumber==Route.Transfer ? Project(-VelocityY) : 0,
            Health=Grab.Life-(Payment?.Damage ?? 0), LogicState=logic, LogicStateTicks=Time,
            StunRemainingFrames=logic switch {
                FighterLogicState.Knockdown => 1, FighterLogicState.Wakeup => 28-Time, _ => 0 },
            LandingWakeupFrames=0
        };
    }

    internal FighterState ProjectIssuer(FighterState f) => f with {
        PositionX=IssuerX, LogicState=IssuerState==0 ? FighterLogicState.Standing : FighterLogicState.Recovery,
        HitConfirmFrame=IssuerState==0 ? -1 : Grab.Frame, LastContactMoveTick=null,
        MoveId=IssuerState==0 ? null : "capture", MoveStartedFrame=IssuerState==0 ? -1 : Grab.Frame-Route.Startup,
        PhaseRemainingFrames=IssuerState==0 ? 0 : Route.EndTick+1-IssuerTime,
        MoveElapsedFrames=IssuerState==0 ? 0 : Route.Startup+1+IssuerTime, LogicStateTicks=IssuerTime
    };
}
