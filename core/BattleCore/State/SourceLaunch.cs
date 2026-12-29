using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

public sealed record SourceLaunchPush(int Frame,SourceBodyPush Before,uint AttackerAfter,uint ReceiverAfter,
    int ReceiverAnimation,int ReceiverClock,int Width,SourceLaunchPush? Previous);

// Times are physical input or StateDef boundaries. Raised (Down up)
// and Released (Back up) remain separate on the parent receipt.
public sealed record SourceGuardExit(int Start,int Held=-1,int Walk=-1)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceGuardGap? Renewed {get;init;}
}

// An up edge followed by a new press during the same guard impact.
// Released and Raised retain the final up edges, if any.
public sealed record SourceGuardGap(int Lift,int Press);

// Final strict Back pair, and the still-live physical cursor of the owned retreat.
public sealed record SourceGuardDash(int Lift,int Press,uint Y=0,uint Vy=0,int Land=-1);

// Map flags reflect +1 before any deferred ChangeState runs its new body.
// The counts distinguish the initial and nested evaluations of the same edge.
public sealed record SourceGuardReversal(bool PreviousControl=true,bool GotHit=false,
    int Press=-1,int Return=-1,int Entry=-1,int DirectReads=0,int NestedReads=0,
    int? BodyDistance=null,uint? Origin=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? LockedDistance {get;init;}
}

// Held Back and guard eligibility diverge between actionRun and update.
// This is the first active AIR sample, including a possible miss.
public sealed record SourceGuardSample(int Frame,int State,int Previous,int Animation,int AirTime,
    bool Back,bool ActionGuard,bool UpdatedGuard);

public sealed record SourceLaunchRoute(int ActiveDamage=0,int GuardStart=-1,bool Low=false,
    int Raised=-1,int Released=-1,SourceCommonGuardFrame? Pose=null,SourceGuardClockFrame? Guard=null,
    SourceLaunchPush? Push=null,int Voice=0,int End=-1,string? Seal=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceGuardExit? Exit {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool BackStep {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool BackAfterHit {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceGuardSample? GuardSample {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceGuardGap? BackGap {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Input.SourceDoubleTapClock? BackClock {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceGuardDash? Dash {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceGuardGap? DownGap {get;init;}

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceGuardReversal? Reversal {get;init;}

    internal bool DownAt(int frame)=>Low && (Raised<0 || frame<Raised) &&
        (DownGap is not {} gap || frame<gap.Lift || frame>=gap.Press);
    internal bool BackAt(int frame)=>(Released<0 || frame<Released) &&
        (BackGap is not {} gap || frame<gap.Lift || frame>=gap.Press) &&
        (Exit?.Renewed is not {} third || frame<third.Lift || frame>=third.Press) &&
        (Dash is not {} dash || frame<dash.Lift || frame>=dash.Press);
}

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
    internal const int Limit=760,RouteLimit=940;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceLaunchRoute? Route {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Crouched {get;init;}
    internal int Press=>Crouched?Start+1:Start;
    internal int Contacts=>(First==null?0:1)+(Second==null?0:1);
    internal int DamageHits=>(First is {Damage:>0}?1:0)+(Second is {Damage:>0}?1:0);
    internal int PowerFor(int seat)=>seat==Seat?EntryGain+Paid(First,h=>h.AttackPower)+Paid(Second,h=>h.AttackPower)
        :Paid(First,h=>h.ReceivePower)+Paid(Second,h=>h.ReceivePower);

    // A local consistency check over the complete episode, including misses.
    // This is not authentication of an untrusted save.
    private string Digest()=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
        System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(this with{Route=Route! with{Seal=null}})));
    internal SourceLaunch Seal()=>this with{Route=Route! with{Seal=Digest()}};
    internal void CheckSeal()
    {
        if(Route?.Seal==null || Route.Seal!=Digest())throw new ArgumentException("Stale directional receipt.");
    }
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
                h.Paid!=(frame>b.Frame+1) || h.Damage<0 || h.Damage==0 && Route?.GuardStart is not >=0 || h.AttackPower<0 || h.ReceivePower<0 ||
                h.InitialShake<=0 || h.Freeze<0;
        }
        int elapsed=Latest?.Boundary==null?0:frame-1-Latest.Boundary.Frame;
        int Gain(SourceLaunchStrike h)=>attacker?h.AttackPower:h.ReceivePower;
        if(Route!=null)CheckSeal();
        bool answering=!attacker && Route?.Reversal is {Entry:>=0};
        bool stepping=Route?.BackStep==true && !attacker;
        bool delayed=Route?.BackAfterHit==true && !attacker;
        bool backHeld=delayed && frame==host.LastBackFrame+1 || stepping && frame==Press+1 ||
            !attacker && Route is {GuardStart:>=0,Released:<0};
        if(delayed && (First is not {Damage:>0} hit || host.LastBackFrame!=hit.Boundary.Frame+1 || frame<=host.LastBackFrame) ||
           stepping && (host.LastBackFrame!=Press || frame<=Press || Route!.GuardStart>=0) ||
           (Route?.Reversal!=null)!=(sequence.CanReverse && First is {Damage:0}) ||
           answering && (f.State!=200 || f.PreviousState!=140 || f.Time!=frame-Route!.Reversal!.Entry ||
               f.AirTime!=f.Time || f.Animation!=f.State || f.Attack?.EntryFrame!=Route.Reversal.Entry) ||
           !sequence.CanChangeGuard && (Route?.BackGap!=null || Route?.DownGap!=null) ||
           Crouched!=sequence.CanLow || Route?.Exit!=null && !sequence.CanExit ||
           sequence.CanExit && !attacker && Route is {GuardStart:>=0} low &&
              (host.LastBackFrame!=(low.Released<0?frame-1:low.Released-1) || !low.Low && !sequence.CanStandReverse) ||
           sequence.CanRoute!=(Route!=null) || Route is {End:>=0} || f.CompletedLaunch!=null ||
           !sequence.CanLaunch || sequence.Last is not {State:205,Earlier:null} last ||
           Seat!=1-last.Attacker || Start<=last.Frame || Start>=frame || Start>=SourceRecast.FrameLimit(1000) ||
           (Crouched ? Motion is not {Command:null,VelocityX:0,Time:>0} || Second!=null || EntryGain!=0 ||
               Y!=0 || Vy!=0 || Width!=0 || Route?.Push!=null || ReturnFrame!=-1
               : Motion is not {Command:"fwd_x"} || Motion.Forward!=Start-1 || Motion.Time is not (3 or 5)) ||
           attacker!=(Seat==fighter.Id) || host.LastDirection!=(backHeld?-1:0) || host.Punch is not {LastProfile:0} ||
           f.Variables is not {Count:60} || f.Signals==null || f.Time<0 || f.AirTime<0 ||
           f.Owned!=null || f.Session is not [{Paid:true}] || (f.Attack!=null)!=answering || f.Hit!=null ||
           f.Exchanges!=null || f.Block!=null || f.Time>frame ||
           (First is {Damage:>0})!=(Ground!=null) || First!=null && Invalid(First,Crouched?400:202,Press) ||
           Second!=null && (First==null && Route==null || First is {Paid:false} || Invalid(Second,203,(First?.Boundary.Frame??Start)+1)) ||
           f.ContactFreeze!=(attacker && Latest!=null?Math.Max(0,Latest.Freeze-elapsed):0) ||
           Shake!=(Latest==null?0:Math.Max(0,Latest.InitialShake-elapsed)) ||
           Hit!=(Latest==null?-1:Math.Max(-1,Latest.InitialHit-Math.Max(0,elapsed-Latest.InitialShake+1))) ||
           Ground is {} g && g.ActiveTicks!=(Second?.Boundary.Frame??frame-1)-First!.Boundary.Frame ||
           f.Power!=(attacker?AttackerPower+EntryGain:ReceiverPower)+Paid(First,Gain)+Paid(Second,Gain) ||
           (attacker?(Crouched?f.State is not (10 or 400 or 11 or 12 or 0):f.State is not (202 or 203 or 204 or 0)):
             !(stepping && frame==Press+1 && f.State==20) && !(Route?.Exit!=null && f.State is 11 or 12 or 20) &&
             !(sequence.CanGuardWalk && Route?.Dash!=null && f.State is 105 or 106) &&
             !answering && !(Crouched && f.State is 152 or 153) && !(Route!=null && f.State is 120 or 130 or 131 or 140 or 150 or 151) && f.State is not (0 or 5000 or 5001 or 5030 or 5035 or 5050 or 5100 or 5101 or 5110 or 5120)) ||
           (Recovery!=null)!=(Second is {Damage:>0} && elapsed>Second.InitialShake) ||
           Second==null && FallTime!=0 || Recovery is {} r && (r.ActiveTicks!=(ReturnFrame<0?frame-1:ReturnFrame)-
               Second!.Boundary.Frame-Second.InitialShake || FallTime<1 || FallTime>elapsed) ||
           ReturnFrame>=0 && (Recovery==null || ReturnFrame>=frame || f.State!=0) ||
           fighter!=host.Project(fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Inconsistent launch receipt at "+frame);
    }
}
