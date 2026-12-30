using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

public sealed record SourceCastEffect(int Animation,int Id,int Age,bool SuperMove,SourceCastEffect? Next);
public sealed record SourceParentHelper(int Id,int State,int Time,uint X,int BindWrites=0,int HitSite=0,int Override=0);
public sealed record SourceCastOrigin(uint HelperX,uint ReceiverX,int HurtAir);
public sealed record SourceCastReceipt(SourceActualContactBoundary Boundary,int Damage,int GivePower,int Shake,
    float VelocityX,float VelocityY,int HitTime,bool Paid=false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ActorId {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Guarded {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceCastOrigin? Origin {get;init;}
}

/// <summary>One input recognizer, parent-owned object slot and pending settlement, shared
/// by the two linked first-round owners. All clocks count source actions unless paused.</summary>
public sealed record SourcePublicCast(int StartPower,int FirstForward=-1,int Turn=-1,int Press=-1,bool Released=false,
    int Pause=0,int Buffer=0,int MoveTime=0,int Flash=0,int Protected=0,int Tint=0,
    SourceParentHelper? Helper=null, SourceCastEffect? Effects=null, SourceCastReceipt? Contact=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceCastRecovery? Recovery {get;init;}

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ContinueSession {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Continuous {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceRecast? Chain {get;init;}
    internal int RecastLimit=>SourceRecast.FrameLimit(StartPower,Chain?.Funding!=null);
    internal bool AfterRise=>ContinueSession && (Chain==null?Recovery is {ReturnFrame:>=0}:Chain.Ready>=0);

    internal void Check(SourceActualNeutralHostState h,FighterState fighter)
    {
        var r=h.Root;
        bool subject=h.QuietSource;
        var hit=Contact;
        bool launched=Recovery?.Cursor!=null;
        bool validStock=Chain==null?StartPower==1000:SourceRecast.SupportsStock(StartPower);
        if(Continuous && !ContinueSession || ContinueSession && (!validStock || Recovery==null) ||
           h.PublicRound?.Birth?.Slot!=1 || Chain==null && StartPower is not(0 or 1000) || Chain!=null && !Continuous ||
           FirstForward < -1 || Turn < -1 || Press < -1 || FirstForward>=h.Frame || Turn>=h.Frame || Press>=h.Frame ||
           Turn>=0 && (FirstForward<0 || (Chain is {Interlude:not null,Earlier:not null}?Turn-FirstForward!=2:Turn-FirstForward is not(13 or 15))) ||
           Press>=0 && (Turn<0 || Press!=Turn+1) || Released && Press<0 ||
           Pause is <0 or >32 || MoveTime is <0 or >32 || Flash is <0 or >1 || Protected is <0 or >30 ||
           Tint is <0 or >27 || Buffer is not(0 or -33 or 32 or -2 or 1) ||
           Helper is {} o && (o.State!=2020 || o.Id!=2000 || o.Time is <1 or >34 ||
              o.HitSite!=257 || o.Override!=2025 || !SourceFloat32.Finite(o.X) || o.BindWrites!=Math.Min(o.Time,21)) ||
           Chain==null && hit!=null && (hit.Guarded || hit.ActorId!=0 || hit.Origin!=null || Helper==null && (!launched || Recovery!.RetiredFrame<0) || hit.Boundary.Frame>=h.Frame || hit.Boundary.Attacker!=(subject?fighter.Id:1-fighter.Id) ||
              hit.Boundary.Defender!=1-hit.Boundary.Attacker || hit.Damage!=250 || hit.GivePower!=150 ||
              hit.Shake!=10 || hit.VelocityX!=-5 || hit.VelocityY!=-5.5f || (launched?hit.HitTime!=Math.Max(-1,12-Recovery!.Cursor!.ActiveTicks):hit.HitTime is not(12 or 13)) ||
              hit.Boundary.SourceOwner!=SourceMixedOpening.FirstRoot || hit.Boundary.ReceiverOwner!=SourceMixedOpening.SecondRoot ||
              hit.Boundary.SourceSite!=(Helper?.HitSite??257) || hit.Boundary.OverlapX<0 || hit.Boundary.OverlapY<0 ||
              hit.Paid!=(h.Frame>hit.Boundary.Frame+1)) ||
           h.PublicRound.Countdown>0 && this!=new SourcePublicCast(StartPower){Recovery=Recovery==null?null:new(),ContinueSession=ContinueSession,Continuous=Continuous,Chain=Chain==null?null:new(){Funding=Chain.Funding==null?null:new(){Window=Chain.Funding.Window==null?null:new(){ContinueSlots=Chain.Funding.Window.ContinueSlots}},Interlude=Chain.Interlude==null?null:new(),Close=Chain.Close==null?null:new(),Sequence=Chain.Sequence==null?null:new(){Release=Chain.Sequence.Release,CanLaunch=Chain.Sequence.CanLaunch,CanRoute=Chain.Sequence.CanRoute,CanExit=Chain.Sequence.CanExit,CanLow=Chain.Sequence.CanLow,CanChangeGuard=Chain.Sequence.CanChangeGuard,CanReverse=Chain.Sequence.CanReverse,CanStandReverse=Chain.Sequence.CanStandReverse,CanContactRelease=Chain.Sequence.CanContactRelease,CanGuardStart=Chain.Sequence.CanGuardStart,CanGuardRetake=Chain.Sequence.CanGuardRetake,CanGuardWalk=Chain.Sequence.CanGuardWalk,CanGuardMotion=Chain.Sequence.CanGuardMotion,CanNeutralRetreat=Chain.Sequence.CanNeutralRetreat,CanPursue=Chain.Sequence.CanPursue,CanChoosePursuit=Chain.Sequence.CanChoosePursuit,CanReplyInAir=Chain.Sequence.CanReplyInAir,CanIntercept=Chain.Sequence.CanIntercept,CanAirPush=Chain.Sequence.CanAirPush,CanAirBrake=Chain.Sequence.CanAirBrake,CanRunWhiff=Chain.Sequence.CanRunWhiff,CanWalkIntercept=Chain.Sequence.CanWalkIntercept,CanThirdScan=Chain.Sequence.CanThirdScan,CanActiveIntercept=Chain.Sequence.CanActiveIntercept,CanRunBrake=Chain.Sequence.CanRunBrake,CanPushRecheck=Chain.Sequence.CanPushRecheck,CanGroundSeparation=Chain.Sequence.CanGroundSeparation,CanWallWalk=Chain.Sequence.CanWallWalk,CanPartialWall=Chain.Sequence.CanPartialWall,CanLateWall=Chain.Sequence.CanLateWall,CanRecoveryOverlap=Chain.Sequence.CanRecoveryOverlap,CanInterruptReaction=Chain.Sequence.CanInterruptReaction,CanReactionWhiff=Chain.Sequence.CanReactionWhiff,CanAfterWhiff=Chain.Sequence.CanAfterWhiff,CanBufferRestart=Chain.Sequence.CanBufferRestart,CanReenter=Chain.Sequence.CanReenter}}})
            throw new ArgumentException("Invalid parent command, helper or target clock.");
        if(h.PublicRound.Countdown>0)return;
        if(Chain!=null){Chain.Validate(this,h,fighter);return;}
        Recovery?.Validate(this,h);
        if(AfterRise)
        {
            var epoch=r.PrecedingHelper;
            if(hit is not {Paid:true} || epoch is not {Earlier:null,ActorId:0,Born:0,Frozen:0,OwnerPower:0} || epoch.Payment!=hit ||
               epoch.PaidFrame!=hit.Boundary.Frame+1 || epoch.RetiredFrame!=Recovery!.RetiredFrame ||
               epoch.ReturnFrame!=Recovery.ReturnFrame || epoch.RetiredFrame<=epoch.PaidFrame ||
               epoch.FallTime!=Recovery.FallTime || epoch.FallTime<=hit.Shake || Recovery.Cursor==null ||
               epoch.ReturnFrame-hit.Boundary.Frame<hit.Shake+Recovery.Cursor.ActiveTicks ||
               epoch.ReturnFrame<=epoch.RetiredFrame || Helper!=null || Effects!=null ||
               Pause!=0 || MoveTime!=0 || Tint!=0 || Flash!=0 || Protected!=0 || !Released ||
               Press<0 || Press>=hit.Boundary.Frame || r.Session is {Count:>3} ||
               r.Hit!=null && (r.Session?.Count??0)>=3 ||
               r.Attack?.EntryFrame<=epoch.ReturnFrame || r.Hit?.Boundary.Frame<=epoch.ReturnFrame ||
               r.Session?.Any(x=>x.Boundary.Frame<=epoch.ReturnFrame || !x.Paid)==true)
                throw new ArgumentException("Invalid post-recovery chronology.");
            return;
        }
        if(subject && r.State is not(0 or 20 or 200 or 2000 or 2010) ||
           !subject && !launched && r.State!=(hit==null?0:5000) ||
           (r.State==200)!=(r.Attack!=null) || subject && r.State==200 && StartPower!=0 ||
           subject && Helper!=null && r.State!=2010 ||
           r.State is 2000 or 2010 && (StartPower==0 || Press<0 || r.Animation!=r.State || r.AirTime!=r.Time) ||
           r.State==5000 && (hit==null || r.Time>hit.Shake || hit.HitTime!=(r.Time==hit.Shake?12:13) ||
               r.Animation!=(hit.Paid?5030:0) || hit.Paid && r.AirTime!=1) ||
           r.Power!=(subject?(Press<0?StartPower:0):(hit is {Paid:true}?hit.GivePower:0)) ||
           r.Time<0 || r.Time>h.Frame || r.AirTime<0 || r.Variables.Count!=60 ||
           r.Variables.Where((v,i)=>v!=(subject&&i==22?1000:0)).Any() ||
           !SourceFloat32.Finite(r.PositionX) || !SourceFloat32.Finite(r.VelocityX) ||
           r.ContactFreeze!=0 || r.Hit!=null || r.Session!=null || r.Owned!=null ||
           h.Punch!=new SourceActualPunchHistory() || h.LastDirection!=0 || h.LastForwardFrame!=-1 ||
           h.LastBackFrame!=-1 || fighter!=h.Project(fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Invalid parent attack projection.");
    }
}
