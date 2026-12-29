using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

// The screenpack selects a schedule at session creation. It cannot inject
// GameTime, a pause sequence, a landing tick or an animation cursor.
public enum RootThrowOpening { Short, ExtraControlTick }
public enum RootThrowView { Standard, Wide }

/// <summary>Local aliases for two instances of the same hidden fixture.
/// Names never resolve a character, a file, or a state library.</summary>
public sealed record RootThrowContract(string Left, string Right, int LeftLife=1500, int RightLife=1500,
    RootThrowOpening Opening=RootThrowOpening.Short,RootThrowView View=RootThrowView.Standard)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ProgramId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? DashIssuer { get; init; }
    internal RootThrowRoute Route { get; init; } = RootThrowRoute.Mirror;
    internal int Envelope => View==RootThrowView.Wide ? 385 : 295;
    internal int FirstGameTime => Opening switch {
        RootThrowOpening.Short => 125,
        RootThrowOpening.ExtraControlTick => 126,
        _ => throw new ArgumentException("Unknown root throw opening.")
    };

    internal void Validate()
    {
        static bool Alias(string name) => name is {Length:>=1 and <=32} && name.All(char.IsAsciiLetterOrDigit);
        static bool Measured(int life) => life is 1 or 115 or 116 or 200 or 1500;
        if (ProgramId!=(Route.Source==null ? null : RealThrowProgram.ImageSha256))
            throw new ArgumentException("Supply the exact source program to read a linked session.");
        if (DashIssuer!=null && (DashIssuer is not (0 or 1) || Route.Source==null ||
            Opening!=RootThrowOpening.Short || View!=RootThrowView.Standard || LeftLife!=1500 || RightLife!=1500))
            throw new ArgumentException("Dash pursuit requires the measured linked opening.");
        if (!Alias(Left) || !Alias(Right) || !Measured(LeftLife) || !Measured(RightLife) ||
            LeftLife!=1500 && RightLife!=1500 || !Enum.IsDefined(Opening) || !Enum.IsDefined(View) ||
            View==RootThrowView.Wide && (LeftLife!=1500 || RightLife!=1500 || Opening!=RootThrowOpening.Short))
            throw new ArgumentException("Unmeasured fixture, opening or starting life.");
    }
}

// One immutable source shape, shared by both seats. Other shapes cannot be
// supplied by a replay. The two edges belong to the issuer's animation, not
// the receiver's clock or the number of real frames since contact.
internal sealed record RootThrowRoute(int Hit, int Startup, FixedPoint Range, int Action, int Borrowed,
    int Recovery, int Transfer, int Own, int Width, int Offset, int PaymentTick, int TransferTick, int EndTick,
    float FlightSpeed, float Launch, float Gravity, int PauseWindow, int PauseLength, RootRecovery RecoveryBody)
{
    internal static readonly FixedPoint Walk=FixedPoint.FromFraction(789,256);
    internal RealThrowProgram? Source { get; init; }
    internal int Active { get; init; } = 1;
    internal FixedPoint WalkStep { get; init; } = Walk;
    internal int GravityAfter { get; init; } = 4;
    internal int PausePeriod { get; init; } = 2;
    internal int Idle { get; init; }
    internal RootLifePayment Pay(int frame, int life, FightRoster? roster = null, int issuer = 0) =>
        Source?.Pay(frame, life, roster, issuer) ?? RootLifePayment.Resolve(frame, life, roster, issuer);

    // Ties on the 1/4 grid go toward negative world X, even for seat 1.
    internal static int CameraGrid(float world) => (int)MathF.Ceiling(world*4-.5f);
    // Largest observed stationary mirror gap. No change to D97 or to the legacy F3 move.
    internal static readonly RootThrowRoute Mirror = new(
        Hit:1500, Startup:40, Range:140-Walk*12, Action:1501, Borrowed:1502, Recovery:37,
        Transfer:1406, Own:5100, Width:90, Offset:85, PaymentTick:101, TransferTick:151,
        EndTick:185, FlightSpeed:10.8f, Launch:-8.4f, Gravity:.66f, PauseWindow:12, PauseLength:2,
        RecoveryBody:new(FloorTicks:4, Bounce:5101, BounceTicks:19, BounceY:20, BounceSpeed:-4.1f,
            BounceGravity:.4f, BounceEnd:12, Knockdown:5110, SlideScale:.75f, Friction:.85f,
            DownTicks:30, DeadTicks:3, Rise:5120, RiseTicks:27, Knockout:5150));

    internal int MaxFrames => 2+EndTick+PauseWindow/PausePeriod*PauseLength+RecoveryBody.FloorTicks+
        RecoveryBody.BounceTicks+RecoveryBody.DownTicks+RecoveryBody.RiseTicks;

    internal bool IsReleased(int state) => state==Idle || state==RecoveryBody.Rise || state==RecoveryBody.Knockout;

    internal int Library(int state, int issuer) =>
        state==Borrowed || state==Transfer ? issuer :
        state==Own || state==RecoveryBody.Bounce || state==RecoveryBody.Knockdown || IsReleased(state) ? 1-issuer :
        throw new ArgumentException("Unknown throw state library.");

    internal void CheckContact(RootGrab grab,RootThrowContract contract)
    {
        if ((grab.Issuer==0 ? contract.LeftLife : contract.RightLife)!=1500)
            throw new NotSupportedException("The reduced-life probes only established a receiver.");
        if (contract.View!=RootThrowView.Wide) return;

        // The wide probe never constrained the receiver. Reject an unsupported
        // boundary before publishing the first contact, including later drift.
        var body=RecoveryBody;
        float x=(float)grab.FromX.ToDouble()*grab.Facing+Offset;
        for (int i=TransferTick;i<EndTick;i++) x+=FlightSpeed;
        float slide=FlightSpeed*body.SlideScale;
        for (int i=1;i<body.BounceTicks;i++) x+=slide;
        for (int i=0;i<body.DownTicks;i++)
        {
            slide*=body.Friction;
            x+=slide;
        }
        if (x>contract.Envelope)
            throw new NotSupportedException("The wide view proves free motion only.");
    }
}

internal sealed record RootRecovery(int FloorTicks,int Bounce,int BounceTicks,float BounceY,
    float BounceSpeed,float BounceGravity,float BounceEnd,int Knockdown,float SlideScale,float Friction,
    int DownTicks,int DeadTicks,int Rise,int RiseTicks,int Knockout);

public sealed partial record RootThrowLedger(RootThrowContract Contract, int LeftReceived=0, int RightReceived=0,
    int LastLeft=-1, int LastRight=-1, int CenterQuarters=0)
{
    // Effective camera after free movement. Once a throw settles, retain its
    // contact viewport until the body ends so bank/width validation is local.
    internal RootThrowLedger FrameCamera(BattleState state)
    {
        float left=(float)state.Fighter(0).PositionX.ToDouble();
        float right=(float)state.Fighter(1).PositionX.ToDouble();
        return this with { CenterQuarters=Constrain(left,right) };
    }

    private int Constrain(float left,float right)
    {
        if (Contract.View==RootThrowView.Wide) return 0;
        float center=right-left>=200 ? (left+right)*.5f :
            Math.Clamp(CenterQuarters*.25f,right-100,left+100);
        return Math.Clamp(RootThrowRoute.CameraGrid(center),-600,600);
    }

    private bool CameraMatches(BattleState state,RootGrab? grab)
    {
        if (grab==null) return FrameCamera(state).CenterQuarters==CenterQuarters;
        float a=(float)grab.FromX.ToDouble(), b=(float)grab.ToX.ToDouble();
        return Constrain(Math.Min(a,b),Math.Max(a,b))==CenterQuarters;
    }

    private void ValidateAction(FighterState f,BattleState state,SourceRootThrowExecution? execution)
    {
        int frame=state.Frame;
        if (!f.IsInMove) return;
        var route=Contract.Route;
        if (route.Source!=null)
        {
            int prior=f.Id==0 ? LastRight : LastLeft;
            var receiver=state.Fighter(1-f.Id);
            if (UnprovedOverlap(prior,f,execution?.Travel) ||
                execution==null && SpansWakeup(f) && (receiver.LogicState!=FighterLogicState.Standing ||
                    receiver.PositionX*(int)f.Facing!=Contract.Envelope))
                throw new ArgumentException("Cannot resume an unproved wake-up overlap.");
        }
        int age=frame-1-f.MoveStartedFrame;
        var phase=age<route.Startup ? FighterLogicState.Startup :
            age<route.Startup+route.Active ? FighterLogicState.Active : FighterLogicState.Recovery;
        int remaining=age<route.Startup ? route.Startup-age :
            age<route.Startup+route.Active ? route.Startup+route.Active-age : route.Startup+route.Active+route.Recovery-age;
        if (f.MoveId!="capture" || f.MoveStartedFrame<0 || age<0 || remaining<=0 ||
            f.MoveElapsedFrames!=age || f.LogicState!=phase || f.PhaseRemainingFrames!=remaining)
            throw new ArgumentException("Unreachable root action phase.");
    }

    internal bool SpansWakeup(FighterState actor)
    {
        int contact=actor.Id==0 ? LastRight : LastLeft;
        var route=Contract.Route;
        int stand=contact+route.MaxFrames-1;
        return contact>=0 && actor.IsInMove && actor.MoveStartedFrame>contact &&
            actor.MoveStartedFrame<=stand && actor.MoveStartedFrame+route.Startup+route.Active>stand;
    }

    // Preserve the previous refusal outside the measured straight walk.
    // The same test runs at cast time and on resume, including after
    // Execution has been released. A double tap can run instead of walking.
    internal bool UnprovedOverlap(int contact,FighterState actor,string? travel)
    {
        var route=Contract.Route;
        int stand=contact+route.MaxFrames-1;
        int start=actor.MoveStartedFrame, active=start+route.Startup;
        if (!SpansWakeup(actor)) return false;
        if (Contract.DashIssuer is int seat)
            return seat!=actor.Id || Dash is not { Stop:>=0 } dash || start!=dash.Cast ||
                actor.PositionX*(int)actor.Facing!=dash.CastX(route);
        if (Contract is not { Opening:RootThrowOpening.Short, View:RootThrowView.Standard,
                LeftLife:1500, RightLife:1500 } || LeftReceived+RightReceived!=1 ||
            contact!=94 || active>stand+16 || route.Source is not {} source) return true;

        // The opening uses 40 forward samples with symmetric push at the
        // separation limit. On SelfState the issuer walks again, stopping
        // three direction samples before the command button.
        var origin=(route.WalkStep*40-source.Separation)/2;
        int own=stand-route.RecoveryBody.RiseTicks-route.RecoveryBody.DownTicks-
            route.RecoveryBody.BounceTicks-route.RecoveryBody.FloorTicks;
        int walked=start-3-own;
        if (travel!=null && (travel.Length<walked || travel.AsSpan(0,walked).ContainsAnyExcept('1') ||
            travel.AsSpan(walked).ContainsAnyExcept('0'))) return true;
        return actor.PositionX*(int)actor.Facing!=origin+route.WalkStep*walked;
    }

    internal RootThrowLedger Acquire(RootGrab g) => g.Issuer==0 ?
        this with { RightReceived=RightReceived+1, LastRight=g.Frame } :
        this with { LeftReceived=LeftReceived+1, LastLeft=g.Frame };

    // Counts include a pending acquisition. Rebuild paid life independently
    // per receiver, without trusting a restored debit or the last issuer.
    internal int Validate(BattleState s, RootThrowRound round)
    {
        if (Contract==null) throw new ArgumentException("Missing contract.");
        Contract.Validate();
        ValidateDash(s,round);
        if (CenterQuarters is < -600 or > 600 || s.Frame==0 && CenterQuarters!=0 ||
            Contract.View==RootThrowView.Standard && round.Execution==null &&
                s.Fighter(1).PositionX-s.Fighter(0).PositionX>290 ||
            !CameraMatches(s,round.Execution?.Grab) ||
            Contract.LeftLife!=round.LeftLife || Contract.RightLife!=round.RightLife ||
            Contract.FirstGameTime!=s.SourceGameTimeBase || LeftReceived<0 || RightReceived<0 ||
            (long)LeftReceived+RightReceived!=round.Captures || round.Captures>s.Frame ||
            LastLeft==LastRight && round.Captures>0 ||
            round.Captures>0 && round.Issuer!=(LastLeft>LastRight ? 1 : 0) ||
            round.Execution is {} e && (e.Grab==null || e.Grab.Frame!=Math.Max(LastLeft,LastRight)))
            throw new ArgumentException("Inconsistent throw receipts or match clock.");

        int Check(int seat,int life,int received,int last)
        {
            var f=s.Fighter(seat);
            if (round.Execution==null || round.Execution.Travel!=null && seat==round.Issuer)
                ValidateAction(f,s,round.Execution);
            bool current=round.Execution!=null && round.Issuer==1-seat;
            int startup=Contract.Route.Startup;
            if (received==0 ? last!=-1 || f.LastThrowStartFrame!=-1 :
                last<startup || last>=s.Frame || f.LastThrowStartFrame!=last-startup-LateFor(seat,received,last) ||
                !current && s.Frame-last<Contract.Route.MaxFrames)
                throw new ArgumentException("Invalid contact history.");
            for (int i=0;i<received-(current ? 1 : 0);i++)
            {
                life-=Contract.Route.Pay(0,life).Damage;
                if (life==0) throw new ArgumentException("KO cannot resume.");
            }
            if (f.Health!=life-(current ? round.Execution!.Payment?.Damage ?? 0 : 0))
                throw new ArgumentException("Invalid life balance.");
            return life;
        }
        int left=Check(0,Contract.LeftLife,LeftReceived,LastLeft);
        int right=Check(1,Contract.RightLife,RightReceived,LastRight);
        return round.Issuer==1 ? left : right;
    }
}
