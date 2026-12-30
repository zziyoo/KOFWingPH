using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>Lifetime of a reusable object slot in a single, two-root world.
/// The actor ID advances on allocation, independently of the declared Helper ID.
/// The previous receipt survives both reuse and a miss by the next activation.</summary>
public sealed partial record SourceRecast(int LastId=57,int Born=-1,SourceHelperEpoch? Earlier=null,
    int Forward=-1,int PeerForward=-1,int Ready=-1,int GuardReturn=-1,
    SourceLiveRecoveryFrame? PreviousCursor=null,bool InGuardDistance=false,int Frozen=0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceCommandRetry? Attempt {get;init;}
    internal static bool SupportsStock(int initialPower)=>initialPower is 1000 or 1999 or 2000;
    internal static int FrameLimit(int? initialPower,bool funded=false)=>initialPower==2000 || funded?920:700;
    internal int Serial=>Earlier==null?1:2;

    internal SourceHelperEpoch Ledger(SourcePublicCast cast)
    {
        if(cast.Contact is not {} hit)return Earlier??throw new ArgumentException("Missing helper receipt.");
        var recovery=cast.Recovery!;
        return new(hit,hit.Boundary.Frame+1,recovery.RetiredFrame,
            hit.Guarded?GuardReturn:recovery.ReturnFrame,recovery.FallTime)
            {Earlier=Earlier,ActorId=LastId,Born=Born,Frozen=Frozen,FundingHit=Funding?.Receipt,
                OwnerPower=Funding==null?Attempt?.Meter??0:cast.StartPower-Serial*1000+(Funding.Receipt?.AttackPower??0)};
    }

    internal void Validate(SourcePublicCast cast,SourceActualNeutralHostState h,FighterState fighter)
    {
        var root=h.Root;
        var r=cast.Recovery!;
        var hit=cast.Contact;
        bool subject=h.QuietSource;
        int owner=subject?fighter.Id:1-fighter.Id;
        if(h.Frame>(Sequence?.CanRoute==true?SourceLaunch.RouteLimit:Sequence?.Launch==null?cast.RecastLimit:SourceLaunch.Limit) || !cast.Continuous || !cast.ContinueSession ||
           Frozen<0 || Frozen>h.Frame || Frozen!=0 && hit is not {Guarded:false,Paid:true} ||
           Born < -1 || Born>=h.Frame || Ready < -1 || Ready>=h.Frame || GuardReturn < -1 ||
           GuardReturn>=h.Frame || LastId!=57+Serial-(Born<0?1:0) ||
           (Born>=0)!=(cast.Helper!=null || r.RetiredFrame>=0) ||
           Born>=0 && (cast.Press<0 || Born<=cast.Press || !cast.Released) ||
           r.RetiredFrame>=0 && (cast.Helper!=null || r.RetiredFrame<=Born || r.RetiredFrame>=h.Frame) ||
           cast.Helper is {} child && (child.Time!=h.Frame-Born-Frozen || child.Time<1) ||
           Forward < -1 || PeerForward < -1 || Forward>=h.Frame || PeerForward>=h.Frame ||
           cast.Turn>=0 && cast.Turn-cast.FirstForward!=(Interlude!=null && Earlier!=null?2:13) ||
           cast.Press>=0 && !cast.Released && h.Frame!=cast.Press+1)
            throw new ArgumentException("Invalid cast serial or allocation.");
        void Receipt(SourceCastReceipt pay,int id,int born,int retired)
        {
            var c=pay.Boundary;
            if(born<0 || c.Frame<=born || c.Frame>=h.Frame || c.Attacker!=owner ||
               c.Defender!=1-owner || c.SourceOwner!=SourceMixedOpening.FirstRoot ||
               c.ReceiverOwner!=SourceMixedOpening.SecondRoot || c.SourceSite!=257 ||
               pay.Origin==null || !float.IsFinite(c.OverlapX) || !float.IsFinite(c.OverlapY) || c.OverlapX<0 || c.OverlapY<0 || c.AttackBox<0 || c.HurtBox<0 ||
               pay.ActorId!=id || retired>=0 && retired<=c.Frame+1 ||
               pay.Paid!=(h.Frame>c.Frame+1) || pay.Shake!=10 || pay.VelocityX!=-5 ||
               pay.Damage!=(pay.Guarded?25:250) || pay.GivePower!=(pay.Guarded?75:150) ||
               pay.VelocityY!=(pay.Guarded?0:-5.5f))
                throw new ArgumentException("Invalid helper payment owner.");
        }
        if((Earlier==null)!=(PreviousCursor==null) ||
           PreviousCursor is {} last && (last.AllImmune!=0 || last.ThrowImmune!=0 ||
               last.PositionY!=0 || last.VelocityY!=0 || last.FallCount!=0 || last.GroundSpeed!=3 || last.DownTime!=30 ||
               last.Facing!=(owner==0?-1:1)))
            throw new ArgumentException("Invalid previous recovery.");
        if(Earlier is {} prior)
        {
            if(prior.Earlier!=null || prior.FundingHit!=null || prior.OwnerPower!=(Funding==null?0:cast.StartPower-1000) || prior.ActorId!=58 || prior.Born<0 || prior.Frozen<=0 ||
               prior.Payment is not {Paid:true,Guarded:false,HitTime:-1} ||
               prior.PaidFrame!=prior.Payment.Boundary.Frame+1 || prior.PaidFrame>=prior.RetiredFrame ||
               prior.ReturnFrame<=prior.RetiredFrame || prior.FallTime<=prior.Payment.Shake ||
               prior.ReturnFrame-prior.Payment.Boundary.Frame!=prior.Payment.Shake+prior.Frozen+PreviousCursor!.ActiveTicks ||
               cast.FirstForward<=prior.ReturnFrame || Forward!=cast.FirstForward)
                throw new ArgumentException("Invalid preceding helper.");
            Receipt(prior.Payment,prior.ActorId,prior.Born,prior.RetiredFrame);
        }
        if(hit!=null)
        {
            Receipt(hit,LastId,Born,r.RetiredFrame);
            if(!hit.Guarded)
            {
                int active=(r.ReturnFrame>=0?r.ReturnFrame:h.Frame-1)-hit.Boundary.Frame-Frozen;
                if(active<0 || active!=(r.Cursor==null?r.FallTime:hit.Shake+r.Cursor.ActiveTicks))
                    throw new ArgumentException("Incorrect active shake or fall time.");
            }
        }
        if(hit is {Guarded:true})
        {
            if(Earlier==null || r.Cursor!=null || r.FallTime!=0 || r.ReturnFrame!=-1 ||
               hit.HitTime!=22 || GuardReturn>=0 && (GuardReturn<=r.RetiredFrame || r.RetiredFrame<0) ||
               !subject && GuardReturn<0 && root.Block?.Contact!=hit.Boundary)
                throw new ArgumentException("Invalid guarded helper.");
        }
        else
        {
            if(GuardReturn!=-1 || hit!=null && hit.HitTime!=(r.Cursor is {} cursor?
                    Math.Max(-1,12-cursor.ActiveTicks):13-(r.FallTime==hit.Shake?1:0)))
                throw new ArgumentException("Wrong helper reaction clock.");
            r.Validate(cast,h);
        }
        ValidateRetry(cast,h);
        bool whiff=subject && Interlude is {Miss:>=0,Return:<0} && root.State==200 &&
            root.Attack?.EntryFrame==Interlude.Miss && root.Time==h.Frame-Interlude.Miss;
        if(Interlude!=null && Funding==null && (Sequence!=null || Close!=null ||
            (cast.StartPower==2000?Interlude.Approach!=null:Earlier!=null || Interlude.Push!=null) ||
            hit?.Guarded==true || (subject && Interlude.Miss>=0 && Interlude.Return<0)!=whiff))
            throw new ArgumentException("Foreign interlude or attack.");
        if(Ready>=0)
        {
            if(Earlier==null && Attempt==null && !FundingActive || r.RetiredFrame<0 || Ready<=r.RetiredFrame ||
               cast.Helper!=null || cast.Effects!=null || !cast.Released || cast.Pause!=0 ||
               cast.MoveTime!=0 || cast.Tint!=0 || cast.Flash!=0 ||
               Attempt==null && !FundingActive && hit is {Guarded:false} && Ready!=r.ReturnFrame ||
               hit is {Guarded:true} && (GuardReturn<0 || Ready<=GuardReturn) ||
               root.PrecedingHelper!=Ledger(cast) || root.Signals==null ||
               root.Session?.Any(x=>x.Boundary.Frame<=Ready || !x.Paid)==true ||
               root.Hit?.Boundary.Frame<=Ready || root.Attack?.EntryFrame<Ready ||
               root.Attack?.EntryFrame==Ready && (Attempt==null && !FundingActive || !subject))
                throw new ArgumentException("Incomplete return to ordinary combat.");
            return;
        }
        if(FundingSuspended)
        {
            if(Ready!=-1 || cast.Press<0 || cast.Contact!=null || cast.Helper!=null || r!=new SourceCastRecovery() ||
               root.PrecedingHelper!=Earlier || root.Signals==null || root.Session!=null || root.Exchanges!=null ||
               root.Attack!=null || root.Block!=null || root.Owned!=null || root.ContactFreeze!=0 ||
               root.Variables.Count!=60 || root.Variables.Where((v,i)=>v!=(subject&&i==22?1000:0)).Any() ||
               (subject ? root.Hit!=null || root.State!=2000 || root.Animation!=root.State ||
                   root.Time!=h.Frame-cast.Press || root.AirTime!=root.Time || root.VelocityX!=0
                : root.State!=5001 || root.Hit is not {Paid:true,Clock.Reaction.TerminalRequested:false}) ||
               h.Punch!=new SourceActualPunchHistory() || h.LastDirection!=0 ||
               h.LastForwardFrame!=-1 || h.LastBackFrame!=-1 || fighter!=h.Project(fighter.Id,fighter.MaxHealth))
                throw new ArgumentException("Invalid simultaneous cast and ground reaction.");
            return;
        }
        int spent=Serial-1+(cast.Press<0?0:1);
        if(root.Power!=(subject?cast.StartPower-spent*1000+(Funding?.Receipt?.AttackPower??0):
               (Funding?.Receipt?.ReceivePower??0)+
               (Earlier?.Payment.GivePower??0)+(hit is {Paid:true}?hit.GivePower:0)) ||
           root.PrecedingHelper!=null || root.Signals!=null || root.Session!=null ||
           root.Hit!=null || root.Attack!=null && !whiff || root.Exchanges!=null || root.Owned!=null ||
           root.ContactFreeze!=0 || root.Time<0 || root.Time>h.Frame || root.AirTime<0 ||
           root.Variables.Count!=60 || root.Variables.Where((v,i)=>v!=(subject&&i==22?1000:0)).Any() ||
           !SourceFloat32.Finite(root.PositionX) || !SourceFloat32.Finite(root.VelocityX) ||
           subject && (!whiff && root.State is not(0 or 20 or 2000 or 2010) || root.Block!=null ||
               cast.Helper!=null && root.State!=2010 ||
               root.State is 2000 or 2010 && (root.Animation!=root.State || root.Time!=root.AirTime)) ||
           !subject && r.Cursor==null && root.State is not(0 or 120 or 130 or 140 or 150 or 151 or 5000) ||
           !subject && (root.State is 120 or 130 or 140 or 150 or 151)!=(root.Block!=null) ||
           !subject && (root.State==5000)!=(hit is {Guarded:false} && r.Cursor==null) ||
           h.Punch!=new SourceActualPunchHistory() || h.LastDirection!=0 ||
           h.LastForwardFrame!=-1 || h.LastBackFrame!=-1 || fighter!=h.Project(fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Invalid two-cast projection.");
    }
}
