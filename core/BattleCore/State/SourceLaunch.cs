using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

// The second hit interrupts a live reaction. Keep the first receipt and
// its final ground cursor, never publish it as a completed standing hit.
public sealed record SourceLaunchStrike(SourceActualContactBoundary Boundary,int State,int Damage,
    int AttackPower,int ReceivePower,int Freeze,int InitialShake,int InitialHit,
    uint AttackerX,uint AttackerY,uint ReceiverX,int ReceiverAirTime,bool Paid=false);

public sealed record SourceLaunch(int Start,int Seat,SourceWalkRelease Motion,uint AttackerX,
    uint ReceiverX,int IdleAirTime,int AttackerPower,int ReceiverPower,int EntryGain,
    uint Y=0,uint Vy=0,int Width=0,uint DefenceScale=0x3f800000,SourceLaunchStrike? First=null,SourceLaunchStrike? Second=null,
    SourceGroundHitClockFrame? Ground=null,int Shake=0,int Hit=-1,int FallTime=0,
    SourceLiveRecoveryFrame? Recovery=null,int ReturnFrame=-1)
{
    internal const int Limit=760;
    internal SourceLaunchStrike? Latest=>Second??First;
    internal int PaidDamage=>Paid(First,h=>h.Damage)+Paid(Second,h=>h.Damage);
    private static int Paid(SourceLaunchStrike? h,Func<SourceLaunchStrike,int> value)=>
        h is {Paid:true}?value(h):0;

    internal void Validate(SourceActualNeutralHostState host,FighterState fighter)
    {
        var f=host.Root;
        bool attacker=!host.QuietSource;
        int frame=host.Frame;
        var sequence=host.PublicRound!.Cast!.Chain!.Sequence!;
        bool Invalid(SourceLaunchStrike h,int state,int earliest)
        {
            var b=h.Boundary;
            return b==null || h.State!=state || b.Frame<=earliest || b.Frame>=frame ||
                b.Attacker!=Seat || b.Defender!=1-Seat || b.OverlapX<0 || b.OverlapY<0 ||
                h.Paid!=(frame>b.Frame+1) || h.Damage<=0 || h.AttackPower<0 || h.ReceivePower<0 ||
                h.InitialShake<=0 || h.Freeze<0;
        }
        int elapsed=Latest?.Boundary==null?0:frame-1-Latest.Boundary.Frame;
        int Gain(SourceLaunchStrike h)=>attacker?h.AttackPower:h.ReceivePower;
        if(!sequence.CanLaunch || sequence.Last is not {State:205,Earlier:null} last ||
           Seat!=1-last.Attacker || Start<=last.Frame || Start>=frame || Start>=SourceRecast.FrameLimit(1000) ||
           Motion is not {Command:"fwd_x"} || Motion.Forward!=Start-1 || Motion.Time is not (3 or 5) ||
           attacker!=(Seat==fighter.Id) || host.LastDirection!=0 || host.Punch is not {LastProfile:0} ||
           f.Variables is not {Count:60} || f.Signals==null || f.Time<0 || f.AirTime<0 ||
           f.Owned!=null || f.Session is not [{Paid:true}] || f.Attack!=null || f.Hit!=null ||
           f.Exchanges!=null || f.Block!=null || f.Time>frame ||
           (First!=null)!=(Ground!=null) || First!=null && Invalid(First,202,Start) ||
           Second!=null && (First is not {Paid:true} || Invalid(Second,203,First.Boundary.Frame+1)) ||
           f.ContactFreeze!=(attacker && Latest!=null?Math.Max(0,Latest.Freeze-elapsed):0) ||
           Shake!=(Latest==null?0:Math.Max(0,Latest.InitialShake-elapsed)) ||
           Hit!=(Latest==null?-1:Math.Max(-1,Latest.InitialHit-Math.Max(0,elapsed-Latest.InitialShake+1))) ||
           Ground is {} g && g.ActiveTicks!=(Second?.Boundary.Frame??frame-1)-First!.Boundary.Frame ||
           f.Power!=(attacker?AttackerPower+EntryGain:ReceiverPower)+Paid(First,Gain)+Paid(Second,Gain) ||
           (attacker?f.State is not (202 or 203 or 204 or 0):
             f.State is not (0 or 5000 or 5001 or 5030 or 5035 or 5050 or 5100 or 5101 or 5110 or 5120)) ||
           (Recovery!=null)!=(Second!=null && elapsed>Second.InitialShake) ||
           Second==null && FallTime!=0 || Recovery is {} r && (r.ActiveTicks!=(ReturnFrame<0?frame-1:ReturnFrame)-
               Second!.Boundary.Frame-Second.InitialShake || FallTime<1 || FallTime>elapsed) ||
           ReturnFrame>=0 && (Recovery==null || ReturnFrame>=frame || f.State!=0) ||
           fighter!=host.Project(fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Inconsistent launch receipt at "+frame);
    }
}
