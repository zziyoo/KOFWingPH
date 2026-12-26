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
    float FlightSpeed, float Launch, float Gravity, int PauseWindow, int PauseLength)
{
    internal static readonly FixedPoint Walk=FixedPoint.FromFraction(789,256);
    // Ties on the 1/4 grid go toward negative world X, even for seat 1.
    internal static int CameraGrid(float world) => (int)MathF.Ceiling(world*4-.5f);
    // Largest observed stationary mirror gap. No change to D97 or to the legacy F3 move.
    internal static readonly RootThrowRoute Mirror = new(1500,40,140-Walk*12,1501,1502,37,1406,5100,
        90,85,101,151,185,10.8f,-8.4f,.66f,12,2);

    internal int Library(int state, int issuer) =>
        state==Borrowed || state==Transfer ? issuer :
        state==Own || state is 5101 or 5110 or 5120 or 5150 or 0 ? 1-issuer :
        throw new ArgumentException("Unknown throw state library.");
}

public sealed record RootThrowLedger(RootThrowContract Contract, int LeftReceived=0, int RightReceived=0,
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

    private static void ValidateAction(FighterState f,int frame)
    {
        if (!f.IsInMove) return;
        var route=RootThrowRoute.Mirror;
        int age=frame-1-f.MoveStartedFrame;
        var phase=age<route.Startup ? FighterLogicState.Startup :
            age==route.Startup ? FighterLogicState.Active : FighterLogicState.Recovery;
        int remaining=age<route.Startup ? route.Startup-age :
            age==route.Startup ? 1 : route.Startup+1+route.Recovery-age;
        if (f.MoveId!="capture" || f.MoveStartedFrame<0 || age<0 || remaining<=0 ||
            f.MoveElapsedFrames!=age || f.LogicState!=phase || f.PhaseRemainingFrames!=remaining)
            throw new ArgumentException("Unreachable root action phase.");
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
                ValidateAction(f,s.Frame);
            bool current=round.Execution!=null && round.Issuer==1-seat;
            int startup=RootThrowRoute.Mirror.Startup;
            if (received==0 ? last!=-1 || f.LastThrowStartFrame!=-1 :
                last<startup || last>=s.Frame || f.LastThrowStartFrame!=last-startup ||
                !current && s.Frame-last<279)
                throw new ArgumentException("Invalid contact history.");
            for (int i=0;i<received-(current ? 1 : 0);i++)
            {
                life-=RootLifePayment.Resolve(0,life).Damage;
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
