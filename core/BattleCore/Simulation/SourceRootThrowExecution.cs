using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

// The only enabled source shape is the observed mirror. No roster or source
// compiler uses these bodies. State numbers are scoped to their owning seat.
public sealed record RootLifePayment(int Frame, int Before, int Request, float Defense, int Damage)
{
    internal static RootLifePayment Resolve(int frame, int life, Combat.FightRoster? roster = null, int issuer = 0)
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
        return Settle(frame,life,request,defense,roster,issuer);
    }

    // Resolve the defense band before scaling. Historical validation uses unit multipliers.
    internal static RootLifePayment Settle(int frame,int life,int request,float defense, Combat.FightRoster? roster = null, int issuer = 0)
    {
        double amount = Math.Clamp(-(double)request / defense, 1d, int.MaxValue);
        int native = (int)Math.Round(amount, MidpointRounding.AwayFromZero);
        int applied = roster == null ? Math.Min(life, native) :
            roster.SettleAttackDamage(issuer, 1 - issuer, life, native).AppliedDamage;
        return new(frame, life, request, defense, applied);
    }
}

// Contact facts, never a frozen BattleState. The ground convention for this
// source body is Y positive down. The public fighter projection is Y up.
public sealed record RootGrab(int Frame, int Issuer, int HitId, int Facing,
    FixedPoint FromX, FixedPoint ToX, int Life)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int ActiveOffset { get; init; }
}

public sealed record SourceRootThrowExecution(RootGrab Grab, int IssuerState, int IssuerTime,
    int LibrarySeat, int StateNumber, int Time, bool Pending, int? BoundTo, int Pause, int NextPause,
    FixedPoint IssuerX, float X, float Y, float VelocityY, RootLifePayment? Payment)
{
    internal const int ClockOrigin = 125; // legacy F3 wire
    private const int Limit = 295;
    internal RootThrowRoute Route { get; init; } = RootThrowRoute.Mirror;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public float Slide {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public float? FloorEdge {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? Travel {get;init;}
    internal bool Released => Route.IsReleased(StateNumber);
    internal bool Lethal => Payment is {} p && p.Before == p.Damage;
    internal int Receiver => 1 - Grab.Issuer;

    private static FixedPoint Edge(FixedPoint x,int dir,RootThrowRoute route,RootThrowLedger? ledger=null)
    {
        if (ledger?.Contract.View==RootThrowView.Wide)
            return x;
        var front=ledger==null ? (FixedPoint)Limit :
            FixedPoint.FromFraction(ledger.CenterQuarters*dir,4)+145;
        return x*dir>front-route.Width ? (front-route.Width)*dir : x;
    }
    private static float FlightX(float x,int dir,RootThrowRoute route) => Math.Clamp(x+dir*route.FlightSpeed,-Limit,Limit);

    internal static SourceRootThrowExecution Start(RootGrab g,RootThrowContract? contract)
    {
        var route=contract?.Route ?? RootThrowRoute.Mirror;
        int envelope=contract?.Envelope ?? Limit;
        if (g.ActiveOffset<0 || g.ActiveOffset>=route.Active || g.ActiveOffset!=0 && contract?.DashIssuer!=g.Issuer ||
            g.Issuer is not (0 or 1) || g.HitId != route.Hit || g.Facing != (g.Issuer == 0 ? 1 : -1) ||
            g.Frame < route.Startup || g.Life<1 || g.Life>(route.Source?.Health ?? 1500) || g.FromX < -envelope || g.FromX > envelope ||
            g.ToX < -envelope || g.ToX > envelope || (g.ToX-g.FromX)*g.Facing < (route.Source?.Separation ?? 30) ||
            (g.ToX-g.FromX)*g.Facing > (contract==null ? 48 : route.Range))
            throw new ArgumentException("Invalid standing root contact.");
        if (contract!=null) route.CheckContact(g,contract);
        if (contract==null && RootLifePayment.Resolve(g.Frame, g.Life).Damage == g.Life && ((g.Frame+ClockOrigin)&1)==0)
            throw new NotSupportedException("Shifted lethal capture is unproved.");
        if (contract==null)
        {
            float endX=(float)(Edge(g.FromX,g.Facing,route)+g.Facing*route.Offset).ToDouble();
            for (int i=route.TransferTick;i<route.EndTick;i++) endX=FlightX(endX,g.Facing,route);
            if (endX!=g.Facing*Limit)
                throw new NotSupportedException("The F3 projection requires the stage wall.");
        }
        return new(g,route.Action,0,route.Library(route.Borrowed,g.Issuer),route.Borrowed,0,
            true,null,0,0,g.FromX,(float)g.ToX.ToDouble(),0,0,null) { Route=route };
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
        float limit=Math.Clamp(RootThrowRoute.CameraGrid(midpoint*dir)*dir*.25f+145,-5,Limit);
        return dir*Math.Min(local+speed,limit);
    }

    // Record displacement, not proposed input. A wall can consume a walk
    // without moving the issuer. Only restore validation replays this path.
    internal SourceRootThrowExecution Follow(bool moved,bool running=false)
    {
        int dir=Grab.Facing;
        var x=IssuerX*dir;
        var edge=Project(X)*dir-(Route.Source?.Separation ?? 30);
        if (moved)
        {
            x+=running ? RootDash.RunSpeed : Route.WalkStep;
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
            screen=RootThrowRoute.CameraGrid(prior*dir)*dir*.25f;
        }
        return this with {IssuerX=x*dir, FloorEdge=screen, Travel=Travel+(moved ? "1" : "0")};
    }

    internal SourceRootThrowExecution Tick(int frame,RootThrowLedger? ledger, Combat.FightRoster? roster = null)
    {
        var contract=ledger?.Contract;
        if (NextPause > 0)
            return this with { Pause = NextPause, NextPause = NextPause-1 };

        int a = IssuerTime;
        var n = this with { Pending=false, BoundTo=null, Pause=0, IssuerTime=a+1, Time=Time+1 };
        if (IssuerState == Route.Action)
        {
            var binding=Route.Source is {} program
                ? program.BindSchedule.At(IssuerState,n.StateNumber,a)
                : a==0 ? new RootBindWindow(0,0,1,Route.Offset,0) : null;
            if (binding is not null)
            {
                // Width constrains the issuer before the one-tick default bind.
                int dir = Grab.Facing;
                FixedPoint x = Edge(IssuerX,dir,Route,ledger);
                var position=RootBindSchedule.Position(binding,x,FixedPoint.Zero,dir);
                n = n with { IssuerX=x,X=(float)position.X.ToDouble(),Y=(float)position.Y.ToDouble(),BoundTo=Grab.Issuer };
            }
            if (a == Route.PaymentTick)
            {
                if (Payment != null) throw new InvalidOperationException("Repeated life payment.");
                n = n with { Payment=Route.Pay(frame,Grab.Life,roster,Grab.Issuer) };
            }
            if (a == Route.TransferTick)
                n = n with { StateNumber=Route.Transfer, Time=1, VelocityY=Route.Launch };
            if (a == Route.EndTick)
                n = n with { IssuerState=Route.Idle, IssuerTime=1 };
        }

        if (n.LibrarySeat!=Route.Library(n.StateNumber,Grab.Issuer))
            throw new ArgumentException("Invalid state owner.");
        var body=Route.RecoveryBody;
        switch (n.StateNumber)
        {
            case var hold when hold==Route.Borrowed && n.IssuerState==Route.Action:
                return n;
            case var fall when fall==Route.Transfer:
                // TargetState initializes the new body in this same tick.
                int t = n.Time-1;
                if (VelocityY > 0 && Y >= 0)
                {
                    if (n.IssuerState != Route.Idle || contract==null && X!=Grab.Facing*Limit)
                        throw new NotSupportedException("Early or unobserved free-space landing.");
                    float slide=contract==null ? 0 : Route.FlightSpeed*body.SlideScale;
                    return n with { LibrarySeat=Route.Library(Route.Own,Grab.Issuer),
                        FloorEdge=contract?.View==RootThrowView.Standard ? X*Grab.Facing : null,
                        Slide=slide,
                        StateNumber=Route.Own, Time=1, Y=0, VelocityY=0 };
                }
                if (n.IssuerState != Route.Action) throw new NotSupportedException("Interrupted fall.");
                float vy = n.VelocityY + (t > Route.GravityAfter ? Route.Gravity : 0);
                int gameTime=checked((contract?.FirstGameTime ?? ClockOrigin)+frame);
                return n with {
                    X=contract==null ? FlightX(X,Grab.Facing,Route) : AdvanceX(Route.FlightSpeed,contract),
                    Y=Y+vy, VelocityY=vy,
                    NextPause = !Lethal && t<Route.PauseWindow && gameTime%Route.PausePeriod==0 ? Route.PauseLength : 0
                };
            case var own when own==Route.Own:
                return Time<body.FloorTicks ? n : n with {
                    StateNumber=body.Bounce, Time=1, Y=body.BounceY, VelocityY=body.BounceSpeed };
            case var rebound when rebound==body.Bounce:
                if (VelocityY>0 && Y>=body.BounceEnd)
                {
                    if (Time!=body.BounceTicks) throw new NotSupportedException("Unverified bounce duration.");
                    return n with { StateNumber=body.Knockdown, Time=1, Y=0, VelocityY=0, Slide=Slide*body.Friction,
                        X=contract==null ? X : AdvanceX(Slide*body.Friction,contract) };
                }
                float bounce = VelocityY + body.BounceGravity;
                return n with { Y=Y+bounce, VelocityY=bounce, FloorEdge=null,
                    X=contract==null ? X : AdvanceX(Slide,contract) };
            case var down when down==body.Knockdown:
                if (Time >= (Lethal ? body.DeadTicks : body.DownTicks))
                    return n with { StateNumber=Lethal ? body.Knockout : body.Rise, Time=1, Slide=0 };
                return contract==null ? n : n with {
                    X=AdvanceX(Slide*body.Friction,contract), Slide=Slide*body.Friction };
            case var rise when rise==body.Rise && !Lethal:
                return Time<body.RiseTicks ? n : n with { StateNumber=Route.Idle, Time=1 };
            default:
                throw new NotSupportedException("Unproved interruption, state body or library.");
        }
    }

    private static FixedPoint Project(float value) =>
        FixedPoint.FromRaw((long)Math.Round((double)value*FixedPoint.Scale));

    internal FighterState ProjectReceiver(FighterState f)
    {
        var logic = StateNumber switch {
            var hold when hold==Route.Borrowed => FighterLogicState.Thrown,
            var fall when fall==Route.Transfer => FighterLogicState.AirHitstun,
            var rise when rise==Route.RecoveryBody.Rise => FighterLogicState.Wakeup,
            var idle when idle==Route.Idle => FighterLogicState.Standing,
            _ => FighterLogicState.Knockdown };
        return f with {
            PositionX=Project(X), PositionY=Project(Math.Max(0,-Y)),
            // Ground velocity stays zero in FighterState. The own-state
            // slide belongs to this source controller, not generic movement.
            VelocityX=StateNumber==Route.Transfer ? Project(Route.FlightSpeed*Grab.Facing) : 0,
            VelocityY=StateNumber==Route.Transfer ? Project(-VelocityY) : 0,
            Health=Grab.Life-(Payment?.Damage ?? 0), LogicState=logic, LogicStateTicks=Time,
            StunRemainingFrames=logic switch {
                FighterLogicState.Knockdown => 1, FighterLogicState.Wakeup => Route.RecoveryBody.RiseTicks+1-Time, _ => 0 },
            LandingWakeupFrames=0
        };
    }

    internal FighterState ProjectIssuer(FighterState f) => f with {
        PositionX=IssuerX, LogicState=IssuerState==Route.Idle ? FighterLogicState.Standing : FighterLogicState.Recovery,
        HitConfirmFrame=IssuerState==Route.Idle ? -1 : Grab.Frame, LastContactMoveTick=null,
        MoveId=IssuerState==Route.Idle ? null : "capture",
        MoveStartedFrame=IssuerState==Route.Idle ? -1 : Grab.Frame-Route.Startup-Grab.ActiveOffset,
        PhaseRemainingFrames=IssuerState==Route.Idle ? 0 : Route.EndTick+1-IssuerTime,
        MoveElapsedFrames=IssuerState==Route.Idle ? 0 : Route.Startup+Grab.ActiveOffset+1+IssuerTime, LogicStateTicks=IssuerTime
    };
}
