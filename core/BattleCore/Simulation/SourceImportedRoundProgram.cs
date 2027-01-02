using NewKOF.BattleCore.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public readonly record struct SourceImportedRoundInput(int Frame,SourceCommandKeys Left,SourceCommandKeys Right);
public enum SourceImportedRoundStatus { Advanced, SourceRefused, ContactPending, PhysicalBoundary, RoundComplete }
public enum SourceImportedContactLayer { Body, Guard, Throw, GuardPoint }
public sealed record SourceImportedGuardPointSite(int Animation,int Clock,int Element);

/// <summary>Geometric overlap of two live source-owned poses, not an admitted hit or guard.</summary>
public sealed record SourceImportedContact(int Frame,int AttackerSeat,int ReceiverSeat,string AttackerOwner,
    string ReceiverOwner,int AttackerState,int AttackerElement,int ReceiverElement,int AttackIndex,int HurtIndex,
    SourceActionLocalBox Attack,SourceActionLocalBox Hurt,SourceActionEffect Activation,SourceActionReceiverState? Proposal,
    IReadOnlyList<SourceCandidateHitBySlot>? ReceiverHitBy)
{
    public SourceImportedProjectile? Projectile {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedGuardPointSite? GuardPointSite {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedContactLayer? Layer {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceRootHelperBirth? Helper {get;init;}
}
public sealed record SourceImportedCornerPush(float Initial,float Remaining,float Multiplier)
{
    internal bool Valid=>float.IsFinite(Initial)&&float.IsFinite(Remaining)&&float.IsFinite(Multiplier)&&
        Math.Abs(Initial)<=65536&&Math.Abs(Remaining)<=Math.Abs(Initial)&&
        (Remaining==0||Math.Sign(Initial)==Math.Sign(Remaining))&&Multiplier<=1;
}
/// <summary>The latest admitted ordinary grounded exchange. The continuous host retains the paid history separately.</summary>
public sealed record SourceImportedGroundExchange(SourceImportedContactReceipt Receipt,SourceActionReactionFacts Reaction,
    int AttackerFreeze,int ContactAge,int ActivationState,int ActivationSite,int ActivationTime,int ActivationStarted,
    bool Paid,bool Recovered,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool ComboHit=false)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedCornerPush? CornerPush {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int ScriptedFreezeTicks {get;init;}
    [JsonIgnore] public int ReceiverLife=>Paid?Receipt.ReceiverLifeAfter:Receipt.ReceiverLifeBefore;
    internal static bool IsBorrowedAirReaction(SourceImportedContactReceipt r)=>!r.Guarded&&r.Helper==null&&r.ProjectileInstance==null&&
        r.ReceiverState>=0&&r.ReceiverStateOwnerSeat==r.AttackerSeat&&r.ReceiverStateOwner==r.AttackerOwner&&
        r.ReceiverAnimationOwnerSeat==r.ReceiverSeat&&r.ReceiverAnimationOwner==r.ReceiverOwner&&
        r.ReceiverY<=0&&r.AirType is 1 or 2&&r.Fall&&r.FallFacts is {Valid:true}&&r.Juggle is {Valid:true};
    internal static bool IsBorrowedGroundFall(SourceImportedContactReceipt r)=>!r.Guarded&&r.Helper==null&&r.ProjectileInstance==null&&
        r.ReceiverState>=0&&r.ReceiverStateOwnerSeat==r.AttackerSeat&&r.ReceiverStateOwner==r.AttackerOwner&&
        r.ReceiverAnimationOwnerSeat==r.ReceiverSeat&&r.ReceiverAnimationOwner==r.ReceiverOwner&&
        r.ReceiverY==0&&r.AirType==0&&r.GroundType is 1 or 2&&r.Fall&&r.YVelocity<0&&
        r.FallFacts is {Valid:true}&&r.Juggle is {Valid:true,Falling:true};
    internal static bool IsBorrowedFallingReaction(SourceImportedContactReceipt r)=>IsBorrowedAirReaction(r)||IsBorrowedGroundFall(r);
    internal static bool IsBorrowedGroundTrip(SourceImportedContactReceipt r)=>!r.Guarded&&r.Helper==null&&r.ProjectileInstance==null&&
        r.ReceiverState>=0&&r.ReceiverStateOwnerSeat==r.AttackerSeat&&r.ReceiverStateOwner==r.AttackerOwner&&
        r.ReceiverAnimationOwnerSeat==r.ReceiverSeat&&r.ReceiverAnimationOwner==r.ReceiverOwner&&r.ReceiverY==0&&r.GroundType==3&&
        !r.Fall&&r.AirType==0&&r.YVelocity<0&&r.FallFacts is {Valid:true}&&r.Juggle is {Valid:true,Falling:false};
    internal static bool IsNonFallingLaunch(SourceImportedContactReceipt r)=>!r.Guarded&&!r.Fall&&r.Helper==null&&r.ProjectileInstance==null&&
        r.ReceiverState is 5000 or 5010&&r.ReceiverStateOwnerSeat==r.ReceiverSeat&&r.ReceiverStateOwner==r.ReceiverOwner&&
        r.ReceiverY==0&&r.AirType==0&&r.GroundType is 1 or 2&&r.YVelocity<0&&r.FallFacts is {Valid:true,Elapsed:0};
    internal static bool IsBorrowedNeutralHold(SourceImportedContactReceipt r)=>r.NeutralHoldNext is >=0&&
        !r.Guarded&&!r.GuardPoint&&r.Helper==null&&r.ProjectileInstance==null&&r.ReceiverState>=0&&
        r.ReceiverStateOwnerSeat==r.AttackerSeat&&r.ReceiverStateOwner==r.AttackerOwner&&
        r.ReceiverAnimationOwnerSeat==r.ReceiverSeat&&r.ReceiverAnimationOwner==r.ReceiverOwner&&
        r.ReceiverY==0&&!r.Fall&&r.FallFacts==null&&r.XVelocity==0&&r.YVelocity==0&&r.XAcceleration==0&&
        (r.NeutralHoldEntryFrame is int entry?entry>=0&&entry<r.Frame&&r.AttackerState==r.NeutralHoldNext&&
            r.AirType is 1 or 2&&r.GroundType is 1 or 2&&r.Damage>0&&r.ReceiverLifeAfter>0&&r.ReceiverLifeBefore-r.Damage==r.ReceiverLifeAfter:
            r.AirType==0&&r.GroundType is 1 or 2&&r.Damage==0&&r.ReceiverLifeBefore==r.ReceiverLifeAfter)&&
        r.Juggle is {Valid:true,Falling:false}&&r.ReceiverShake>0;
    internal static bool ContinuesNeutralHold(SourceImportedContactReceipt r,SourceImportedContactReceipt? prior)
        =>prior!=null&&r.NeutralHoldEntryFrame is int entry&&IsBorrowedNeutralHold(r)&&IsBorrowedNeutralHold(prior)&&
          entry==(prior.NeutralHoldEntryFrame??prior.Frame)&&r.NeutralHoldNext==prior.NeutralHoldNext&&
          r.AttackerSeat==prior.AttackerSeat&&r.ReceiverSeat==prior.ReceiverSeat&&r.AttackerOwner==prior.AttackerOwner&&
          r.ReceiverOwner==prior.ReceiverOwner&&r.Frame>prior.Frame;
    internal static bool IsNeutralHoldRelease(SourceImportedContactReceipt r)=>r.NeutralHoldReleaseFrame is int entry&&entry>=0&&entry<r.Frame&&
        !r.NeutralHoldNext.HasValue&&!r.NeutralHoldEntryFrame.HasValue&&!r.Guarded&&!r.GuardPoint&&r.Helper==null&&r.ProjectileInstance==null&&
        r.ReceiverState==5020&&r.ReceiverStateOwnerSeat==r.ReceiverSeat&&r.ReceiverStateOwner==r.ReceiverOwner&&
        r.ReceiverAnimationOwnerSeat==r.ReceiverSeat&&r.ReceiverAnimationOwner==r.ReceiverOwner&&r.ReceiverY==0&&r.AirType is 1 or 2&&
        r.Fall&&r.FallFacts is {Valid:true}&&r.Juggle is {Valid:true,Falling:true}&&r.YVelocity<0&&r.XAcceleration==0&&r.Damage>0;
    internal static bool ReleasesNeutralHold(SourceImportedContactReceipt r,SourceImportedContactReceipt? prior)
        =>prior!=null&&IsNeutralHoldRelease(r)&&IsBorrowedNeutralHold(prior)&&
          r.NeutralHoldReleaseFrame==(prior.NeutralHoldEntryFrame??prior.Frame)&&r.AttackerState==prior.NeutralHoldNext&&
          r.AttackerSeat==prior.AttackerSeat&&r.ReceiverSeat==prior.ReceiverSeat&&r.AttackerOwner==prior.AttackerOwner&&r.ReceiverOwner==prior.ReceiverOwner&&r.Frame>prior.Frame;
    internal static bool IsConditionalHelperHold(SourceImportedContactReceipt r)=>r.ConditionalHelperHold&&!r.NeutralHoldNext.HasValue&&!r.NeutralHoldEntryFrame.HasValue&&!r.NeutralHoldReleaseFrame.HasValue&&
        r.Helper is {Valid:true,Phase:0}&&r.ProjectileInstance==null&&!r.Guarded&&!r.GuardPoint&&r.ReceiverState>=0&&
        r.ReceiverStateOwnerSeat==r.AttackerSeat&&r.ReceiverStateOwner==r.AttackerOwner&&r.ReceiverAnimationOwnerSeat==r.ReceiverSeat&&
        r.ReceiverAnimationOwner==r.ReceiverOwner&&r.ReceiverY==0&&r.AirType==0&&r.GroundType is 1 or 2&&
        !r.Fall&&r.FallFacts is {Valid:true,Elapsed:0}&&r.XVelocity==0&&r.YVelocity==0&&r.XAcceleration==0&&r.AttackerFreeze==0&&
        r.ReceiverShake>0&&r.Damage>0&&r.ReceiverLifeAfter>0&&r.Juggle is {Valid:true,Falling:false};
    internal static bool RepeatsConditionalHelperHold(SourceImportedContactReceipt r,SourceImportedContactReceipt? prior)=>
        prior!=null&&r.ConditionalHelperRepeat&&IsConditionalHelperHold(r)&&IsConditionalHelperHold(prior)&&
        r.Helper==prior.Helper&&r.ReceiverSeat==prior.ReceiverSeat&&r.AttackerSeat==prior.AttackerSeat&&
        r.ReceiverOwner==prior.ReceiverOwner&&r.AttackerOwner==prior.AttackerOwner&&r.ReceiverState==prior.ReceiverState&&r.Frame>prior.Frame;
    internal static bool OwnReceiptDomains(SourceImportedContactReceipt r)=>r.ConditionalHelperHold||r.ConditionalHelperRepeat?IsConditionalHelperHold(r):r.NeutralHoldReleaseFrame.HasValue?IsNeutralHoldRelease(r):
        r.NeutralHoldNext.HasValue||r.NeutralHoldEntryFrame.HasValue?IsBorrowedNeutralHold(r):
        r.ReceiverAnimationOwnerSeat==r.ReceiverSeat&&r.ReceiverAnimationOwner==r.ReceiverOwner&&
        (r.ReceiverStateOwnerSeat==r.ReceiverSeat&&r.ReceiverStateOwner==r.ReceiverOwner||IsBorrowedFallingReaction(r)||IsBorrowedGroundTrip(r));
    internal static bool IsAirReaction(SourceImportedContactReceipt r)=>IsConditionalHelperHold(r)||IsBorrowedNeutralHold(r)||IsBorrowedFallingReaction(r)||IsBorrowedGroundTrip(r)||!r.Guarded&&(!r.Fall||r.FallFacts is {Valid:true})&&(r.ReceiverState==5020&&r.AirType is 1 or 2&&r.ReceiverY<=0||r.ReceiverState is 5000 or 5010&&r.ReceiverY==0&&(r.Fall||r.YVelocity!=0)||r.ReceiverState==5070&&r.ReceiverY==0&&r.GroundType==3&&r.Fall&&r.YVelocity<0);
    internal bool Complete(SourceActionCursor receiver)=>receiver.Execution.MoveType=="I"&&(Receipt.Guarded||receiver.Control)&&
        (!IsAirReaction(Receipt)||receiver.Execution.StateType=="S"&&receiver.Y==0&&receiver.BorrowedStateOwner==null&&receiver.BorrowedAnimation==null);
    internal bool SameActivation(int seat,SourceActionCursor actor,SourceActionEffect effect)=>Receipt.ProjectileInstance==null&&Receipt.Helper==null&&seat==Receipt.AttackerSeat&&
        actor.Execution.StartedFrame==ActivationStarted&&effect.State==ActivationState&&effect.Site==ActivationSite&&effect.Time==ActivationTime;
}
/// <summary>Native guard flags from the previous action and collision boundary.</summary>
public sealed record SourceImportedGuardSeat(bool InGuardDistance,bool Guarding,bool BackHeld);
public sealed record SourceImportedGuardPair(SourceImportedGuardSeat Left,SourceImportedGuardSeat Right)
{
    internal SourceImportedGuardSeat At(int seat)=>seat==0?Left:Right;
    internal static bool Near(SourceActionCursor attacker,SourceActionCursor receiver,bool airMode=false)
    {
        if(attacker.Execution.MoveType!="A"||airMode&&receiver.Execution.StateType is "A" or "L")return false;
        float dy=receiver.Y-attacker.Y;
        if(dy!=0&&(!airMode||attacker.GuardHeight is not {} height||dy<=-height.Front||dy>=height.Back))return false;
        float dx=(receiver.X-attacker.X)*attacker.Facing;
        return dx<attacker.AttackDistance.Front&&dx>-attacker.AttackDistance.Back;
    }
    internal static bool HelperNear(SourceUnifiedRootPairCursor pair,int receiverSeat,SourceActionCursor receiver,bool airMode)
        =>airMode&&pair.Helpers?.Instances.Any(h=>h.Birth.Seat!=receiverSeat&&h.Birth.Phase==0&&h.Cursor.Execution.MoveType=="A"&&
            receiver.Execution.StateType is "S" or "C"&&receiver.Y==0&&
            (receiver.Y==h.Cursor.Y||h.Cursor.GuardHeight is {} height&&receiver.Y-h.Cursor.Y>-height.Front&&receiver.Y-h.Cursor.Y<height.Back)&&
            (receiver.X-h.Cursor.X)*h.Cursor.Facing<h.Cursor.AttackDistance.Front&&
            (receiver.X-h.Cursor.X)*h.Cursor.Facing>-h.Cursor.AttackDistance.Back)==true;
    internal void Validate(SourceUnifiedRootPairCursor pair,bool airMode=false,SourceImportedProjectileState? projectiles=null)
    {
        if(Left==null||Right==null||Left.InGuardDistance!=(Near(pair.Right.Action,pair.Left.Action,airMode)||projectiles?.Near(0,pair.Left.Action)==true||HelperNear(pair,0,pair.Left.Action,airMode))||
           Right.InGuardDistance!=(Near(pair.Left.Action,pair.Right.Action,airMode)||projectiles?.Near(1,pair.Right.Action)==true||HelperNear(pair,1,pair.Right.Action,airMode))||
           Left.Guarding&&!Left.BackHeld&&!SourceActionBank.NativeGuardState(pair.Left.Action.State)||
           Right.Guarding&&!Right.BackHeld&&!SourceActionBank.NativeGuardState(pair.Right.Action.State))
            throw new ArgumentException("Unproved imported guard boundary.");
    }
}
public sealed record SourceImportedSuperPause(int RequestedFrame,int OwnerSeat,SourcePositiveScriptPause Request,int Remaining)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceRootHelperBirth? Helper {get;init;}
    internal bool Valid(int frame)=>OwnerSeat is 0 or 1&&RequestedFrame>=1&&RequestedFrame<frame&&Request is {} r&&r.Frame==RequestedFrame&&
        r.ActionOwner is {Length:64}&&(Helper==null?SourceImportedSuperOperands.TryDuration(r.Effect,out int duration):
        Helper.Valid&&Helper.Seat==OwnerSeat&&Helper.ActionOwner==r.ActionOwner&&SourceImportedSuperOperands.TryHelperStop(r.Effect,out duration))&&Remaining>0&&
        Remaining==duration-(frame-RequestedFrame-1);
}
public sealed record SourceImportedScriptPause(int RequestedFrame,int OwnerSeat,SourceScriptPauseRequest Request,int Remaining)
{
    internal bool Valid(int frame)=>Request!=null&&Request.Valid&&OwnerSeat is 0 or 1&&RequestedFrame>=1&&
        RequestedFrame<frame&&Remaining is >0&&Remaining==Request.Duration-(frame-RequestedFrame-1);
}
/// <summary>Native zero-hit-count normal-throw state capture, before either destination
/// runs its deferred header. It is not a damage receipt or a borrowed air hit.</summary>
public sealed record SourceImportedThrowTimeline(byte[] EntryCheckpoint,IReadOnlyList<SourceImportedRoundInput> Inputs,SourceActionEffect? LastBind)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Released {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int DownTicks {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int ScriptedFreezeTicks {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceActionEffect? LastTargetState {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedPaidContact? Strike {get;init;}
    [JsonIgnore] internal int StartFrame=>Inputs[0].Frame-1;
    [JsonIgnore] internal int EndFrame=>Inputs[^1].Frame;
    internal const int CaptureInputLimit=256;
    internal const int ReleasedRecoveryInputLimit=384;
    internal bool Valid(int captureFrame,int frame)=>EntryCheckpoint is {Length:>0 and <=4000000}&&Inputs is {Count:>0 and <=ReleasedRecoveryInputLimit}&&
        (Inputs.Count<=CaptureInputLimit||Released)&&ScriptedFreezeTicks>=0&&ScriptedFreezeTicks<=Inputs.Count&&(ScriptedFreezeTicks==0||Released)&&DownTicks>=0&&DownTicks<=Inputs.Count-ScriptedFreezeTicks&&
        frame==captureFrame+1+Inputs.Count&&Inputs.Select(x=>x.Frame).SequenceEqual(Enumerable.Range(captureFrame+1,Inputs.Count));
}
public sealed record SourceImportedDelayedCarry(SourceDelayedCarryPlan Plan,SourceImportedGroundExchange Initial);
public sealed record SourceImportedCountedStrike(SourceCountedStrikeCapturePlan Plan,SourceImportedGroundExchange Initial);
public sealed record SourceImportedThrowCapture(int Frame,int AttackerSeat,SourceActionCursor AttackerBefore,
    SourceActionCursor ReceiverBefore,int AttackClock,int AttackElement,int HurtClock,int HurtElement,
    int AttackIndex,int HurtIndex,SourceActionLocalBox Attack,SourceActionLocalBox Hurt)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int ReceiverInitialFreeze {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int AttackerInitialFreeze {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedThrowTimeline? Timeline {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedDelayedCarry? Delayed {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedCountedStrike? Counted {get;init;}
    internal int AttackerFreeze(int frame)=>Math.Max(0,AttackerInitialFreeze-(frame-Frame-1));
    internal int ReceiverFreeze(int frame)=>Math.Max(0,ReceiverInitialFreeze-(frame-Frame-1));
    [JsonIgnore] public SourceActionEffect Hit=>AttackerBefore.ActiveHit??throw new ArgumentException("Missing throw activation.");
    [JsonIgnore] public int AttackerState=>Counted?.Plan.Finish??Delayed?.Plan.Carry??Hit.Values["p1stateno"].AsInt;
    [JsonIgnore] public int ReceiverState=>Counted?.Plan.Hold??Delayed?.Plan.ReceiverEntry??Hit.Values["p2stateno"].AsInt;
    internal bool Valid=>Counted is {} counted?CountedValid(counted):ReceiverInitialFreeze is >=0 and <=60&&AttackerInitialFreeze is >=0 and <=60&&Frame>0&&AttackerSeat is 0 or 1&&AttackerBefore!=null&&ReceiverBefore!=null&&
        AttackerBefore.Frame==Frame+1&&ReceiverBefore.Frame==Frame+1&&
        AttackerBefore.ActiveHit is {Kind:"hitdef"}&&AttackerBefore.Execution.MoveType=="A"&&ReceiverBefore.Execution.MoveType is "I" or "A"&&
        (ReceiverBefore.Execution.MoveType=="A"||ReceiverBefore.ActiveHit==null)&&ReceiverBefore.InheritedHit==null&&ReceiverBefore.ActiveReversal==null&&AttackerBefore.Facing==-ReceiverBefore.Facing&&
        AttackerBefore.Y==0&&ReceiverBefore.Y==0&&AttackClock>=0&&HurtClock>=0&&AttackElement>0&&HurtElement>0&&AttackIndex>=0&&HurtIndex>=0&&
        (Delayed is {} delayed?DelayedValid(delayed):Hit.Values.ContainsKey("p1stateno")&&Hit.Values.ContainsKey("p2stateno")&&
        (Hit.Values.GetValueOrDefault("attr").Text=="S,NT"||(Hit.Values.GetValueOrDefault("attr").Text=="S,ST"||SourceActionBank.IsGroundStrikingCapture(Hit)||SourceActionBank.GroundGuardableStateTransferOperands(Hit))&&
         ReceiverBefore.Execution.StateType=="S"&&ReceiverBefore.Execution.MoveType=="I"&&ReceiverBefore.ActiveHit==null));
    private bool CountedValid(SourceImportedCountedStrike d)
    {
        var g=d.Initial;var r=g.Receipt;
        return Delayed==null&&Frame>r.Frame&&AttackerSeat is 0 or 1&&AttackerBefore!=null&&ReceiverBefore!=null&&
            AttackerBefore.Frame==Frame+1&&ReceiverBefore.Frame==Frame+1&&ReceiverInitialFreeze==0&&AttackerInitialFreeze==0&&
            AttackClock==0&&AttackElement==0&&HurtClock==0&&HurtElement==0&&AttackIndex==0&&HurtIndex==0&&Attack==default&&Hurt==default&&
            AttackerBefore.ActiveHit is {Kind:"hitdef"}&&AttackerBefore.Execution.MoveType=="A"&&AttackerBefore.State==d.Plan.Initial&&
            ReceiverBefore.Execution.MoveType=="H"&&ReceiverBefore.Execution.StateType is "S" or "C"&&ReceiverBefore.State==r.ReceiverState&&
            ReceiverBefore.BorrowedStateOwner==null&&ReceiverBefore.BorrowedAnimation==null&&ReceiverBefore.ActiveHit==null&&
            !ReceiverBefore.ReactionEntryPending&&!ReceiverBefore.Control&&AttackerBefore.Y==0&&ReceiverBefore.Y==0&&
            r.AttackerSeat==AttackerSeat&&r.ReceiverSeat==1-AttackerSeat&&r.AttackerOwner==AttackerBefore.Identity&&r.ReceiverOwner==ReceiverBefore.Identity&&
            r.AttackerState==d.Plan.Initial&&r.HitDefId==d.Plan.HitId&&r.ReceiverState is 5000 or 5010&&
            r.ReceiverStateOwner==r.ReceiverOwner&&r.Damage>0&&r.ReceiverLifeAfter>0&&!r.Guarded&&!r.GuardPoint&&!r.Fall&&
            r.Helper==null&&r.ProjectileInstance==null&&r.ReceiverY==0&&r.YVelocity==0&&g is {Paid:true,Recovered:false,AttackerFreeze:0,ContactAge:1}&&
            g.ActivationSite==d.Plan.HitSite&&g.SameActivation(AttackerSeat,AttackerBefore,Hit)&&g.Reaction.Valid;
    }

    private bool DelayedValid(SourceImportedDelayedCarry d)
    {
        var g=d.Initial;var r=g.Receipt;
        return ReceiverInitialFreeze==0&&AttackerInitialFreeze==0&&ReceiverBefore.Execution.StateType=="S"&&
            ReceiverBefore.Execution.MoveType=="I"&&ReceiverBefore.ActiveHit==null&&d.Plan.Initial==AttackerBefore.State&&
            r.Frame==Frame&&r.AttackerSeat==AttackerSeat&&r.ReceiverSeat==1-AttackerSeat&&r.AttackerOwner==AttackerBefore.Identity&&
            r.ReceiverOwner==ReceiverBefore.Identity&&r.ReceiverState==5000&&r.HitDefId==d.Plan.HitId&&r.AttackerState==d.Plan.Initial&&
            r.Damage==0&&r.ReceiverLifeBefore==r.ReceiverLifeAfter&&r.ReceiverY==0&&!r.Guarded&&r.Fall&&r.FallFacts is {Valid:true}&&
            g is {Paid:false,Recovered:false,AttackerFreeze:0,ComboHit:false,ContactAge:1}&&g.Reaction.Valid&&
            g.ActivationState==Hit.State&&g.ActivationSite==Hit.Site&&g.ActivationTime==Hit.Time&&g.ActivationStarted==AttackerBefore.Execution.StartedFrame&&
            !Hit.Values.ContainsKey("p1stateno")&&!Hit.Values.ContainsKey("p2stateno");
    }
}

public sealed record SourceImportedRoundCursor(SourceUnifiedRootPairCursor Pair,SourceLiveStageBounds Stage,
    IReadOnlyList<SourceCandidateHitBySlot>? LeftHitBy=null,IReadOnlyList<SourceCandidateHitBySlot>? RightHitBy=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedGroundExchange? Ground=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedGuardPair? Guard=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedRoundContinuity? Continuity=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool Directional=false,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool Pushing=false,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool CornerPushing=false,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool AirborneMovement=false)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedProjectileState? Projectiles {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedRoundMeters? Meters {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedScriptPause? Pause {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedSuperPause? SuperPause {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedThrowCapture? ThrowCapture {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceImportedTrade? Trade {get;init;}
    [JsonIgnore] public int? WinnerSeat=>Continuity?.WinnerSeat;
    [JsonIgnore] public SourceUnifiedRootCursor Left=>Pair.Left;
    [JsonIgnore] public SourceUnifiedRootCursor Right=>Pair.Right;
    internal void Validate()
    {
        if(Left.Action.BorrowedStateOwner is {} lo&&lo!=Right.Action.Identity||Right.Action.BorrowedStateOwner is {} ro&&ro!=Left.Action.Identity||
           Left.Action.BorrowedAnimation is {} la&&la.Owner!=Right.Action.Identity||Right.Action.BorrowedAnimation is {} ra&&ra.Owner!=Left.Action.Identity||Left.Action.GuardEntryPending||Right.Action.GuardEntryPending||Left.Action.DirectionEntryPending||Right.Action.DirectionEntryPending||
           (Left.Action.ReversalEntryPending||Right.Action.ReversalEntryPending)&&Continuity==null||AirborneMovement&&!CornerPushing||CornerPushing&&!Pushing||Pushing&&!Directional||Directional&&(Continuity==null||Guard==null)||!Stage.Valid||Stage.XMin!=-Stage.XMax||!SourceCandidateHitBySlot.ValidSlots(LeftHitBy)||!SourceCandidateHitBySlot.ValidSlots(RightHitBy))
            throw new ArgumentException("Unproved imported round checkpoint.");
        if(Projectiles is {} ps&&(!AirborneMovement||!ps.Valid||ps.Instances.Any(p=>p.Owner!=(p.Seat==0?Left.Action.Identity:Right.Action.Identity)||p.DefinitionOwner!=(p.DefinitionSeat==0?Left.Action.Identity:Right.Action.Identity)||p.Birth.ProjectileOrigin!.Frame>=Left.Action.Frame)))throw new ArgumentException("Unproved imported projectile checkpoint.");
        foreach(var h in Pair.Helpers?.Instances??[])
            if(h.PendingOverrideInstance is int instance&&!(Projectiles?.HelperCatches?.Any(c=>c.Wave.Instance==instance&&c.Catcher==h.Birth&&
                c.Frame+1==Left.Action.Frame&&h.HitOverride is {} o&&o.Time==c.Override.Time&&
                o.Source.State==c.Override.Source.State&&o.Source.Site==c.Override.Source.Site&&o.Source.Line==c.Override.Source.Line&&
                o.Source.Time==c.Override.Source.Time&&o.Source.Values.OrderBy(x=>x.Key).SequenceEqual(c.Override.Source.Values.OrderBy(x=>x.Key))&&
                h.Cursor.X==c.X&&h.Cursor.Y==c.Y&&h.Cursor.Facing==c.Facing&&h.Cursor.Animation==c.Animation)==true))
                throw new ArgumentException("Unbound pending helper projectile catch.");
        if(Projectiles?.HelperCatches is {} catches&&catches.Any(c=>c.Frame>=Left.Action.Frame||
            c.Wave.Owner!=(c.Wave.Seat==0?Left.Action.Identity:Right.Action.Identity)||
            c.Catcher.ActionOwner!=(c.Catcher.Seat==0?Left.Action.Identity:Right.Action.Identity)||
            (c.Frame+1==Left.Action.Frame&&(Pause!=null||Trade!=null||ThrowCapture!=null||Ground!=null||
                !(Pair.Helpers?.Instances.Any(h=>h.Birth==c.Catcher&&h.PendingOverrideInstance==c.Wave.Instance)==true)))||
            (c.Frame+2==Left.Action.Frame&&!(Projectiles?.Instances.Any(w=>w.HelperCatchInstance==c.Wave.Instance)==true))))
            throw new ArgumentException("Unbound helper catch history.");
        if(Projectiles?.Reflections is {} reflects&&reflects.Any(x=>x.Frame>=Left.Action.Frame||
            x.SourceOwner!=(x.SourceSeat==0?Left.Action.Identity:Right.Action.Identity)||x.ReflectorOwner!=(x.SourceSeat==0?Right.Action.Identity:Left.Action.Identity)))
            throw new ArgumentException("Unbound reflection owner or frame.");
        bool ReflectReceipt(SourceImportedContactReceipt r)
        {
            if(r.AttackerSeat is not (0 or 1))return false;
            var proof=r.ProjectileInstance is int id?Projectiles?.Reflections?.SingleOrDefault(x=>x.Instance==id):null;
            return proof==null?r.ProjectileDefinitionSeat==null:
                r.ProjectileDefinitionSeat==proof.SourceSeat&&r.AttackerSeat==1-proof.SourceSeat&&r.AttackerOwner==proof.ReflectorOwner&&r.Frame>proof.Frame;
        }
        if(Ground is {} grounded&&!ReflectReceipt(grounded.Receipt)||Continuity?.Paid.Any(p=>!ReflectReceipt(p.Receipt))==true)
            throw new ArgumentException("Unbound reflected contact ownership.");
        if(Meters is {} m&&(!AirborneMovement||Continuity==null||!m.Valid||m.Frame!=Left.Action.Frame||m.Left.Active&&(Left.Action.Control||Left.Action.State is not(0 or 11)||Left.Action.Animation!=m.Left.Animation(Left.Action.Execution.StateType))||m.Right.Active&&(Right.Action.Control||Right.Action.State is not(0 or 11)||Right.Action.Animation!=m.Right.Animation(Right.Action.Execution.StateType))))throw new ArgumentException("Unproved imported meters.");
        if(Meters!=null)
        {
            static bool PaidMeter(SourceImportedContactReceipt r)=>r.MeterDamage is {} debit&&debit.Dizzy>=0&&debit.Guard>=0&&(r.Guarded?debit.Dizzy==0:debit.Guard==0);
            if(Continuity!.Paid.Any(p=>!PaidMeter(p.Receipt))||Ground is {} mg&&!PaidMeter(mg.Receipt)||Trade is {} trade&&(!PaidMeter(trade.LeftAttack.Receipt)||!PaidMeter(trade.RightAttack.Receipt)))
                throw new ArgumentException("Unproved meter contact receipt.");
        }
        if(Projectiles?.RootCancels is {} cancels&&cancels.Any(c=>c.Frame>=Left.Action.Frame||c.Owner!=(c.Seat==0?Left.Action.Identity:Right.Action.Identity)))throw new ArgumentException("Unbound root projectile cancellation.");
        Guard?.Validate(Pair,AirborneMovement,Projectiles);
        if(ThrowCapture is {} captured)
        {
            if(captured.Counted is {} counted)
            {
                var a=captured.AttackerSeat==0?Left.Action:Right.Action;
                var b=captured.AttackerSeat==0?Right.Action:Left.Action;
                var initial=SourceImportedPaidContact.From(counted.Initial,captured.AttackerSeat==0?64:17);
                if(!captured.Valid||!AirborneMovement||Ground!=null||Pause!=null||Continuity==null||
                    Continuity.Paid.LastOrDefault()!=initial||a.Identity!=captured.AttackerBefore.Identity||b.Identity!=captured.ReceiverBefore.Identity||
                    a.BorrowedStateOwner!=null||b.ActiveHit!=null||
                    (captured.Timeline==null?Left.Action.Frame!=captured.Frame+1||a.State!=counted.Plan.Initial||b.State!=initial.Receipt.ReceiverState||
                        b.BorrowedStateOwner!=null:
                        !captured.Timeline.Valid(captured.Frame,Left.Action.Frame)||a.ActiveHit!=null||
                        !captured.Timeline.Released&&(a.State!=counted.Plan.Finish||b.State!=counted.Plan.Hold||
                            b.BorrowedStateOwner!=a.Identity)||captured.Timeline.Released&&
                            (a.State!=counted.Plan.Finish&&a.State!=0||b.BorrowedStateOwner!=null&&b.State!=counted.Plan.Release)))
                    throw new ArgumentException("Unproved counted strike capture checkpoint.");
            }
            else if(captured.Delayed is {} delayed)
            {
                var a=captured.AttackerSeat==0?Left.Action:Right.Action;
                var b=captured.AttackerSeat==0?Right.Action:Left.Action;
                var initial=SourceImportedPaidContact.From(delayed.Initial,captured.AttackerSeat==0?64:17);
                if(!captured.Valid||!AirborneMovement||Ground!=null||Pause!=null||Continuity==null||
                    a.Identity!=captured.AttackerBefore.Identity||b.Identity!=captured.ReceiverBefore.Identity||
                    a.BorrowedStateOwner!=null||b.ActiveHit!=null||
                    (captured.Timeline==null?Left.Action.Frame!=captured.Frame+1||a.State!=delayed.Plan.Initial||
                        a.ActiveHit==null||b.State!=5000||!b.ReactionEntryPending||b.BorrowedStateOwner!=null||
                        Continuity.Paid.Any(p=>p.Receipt.Frame>=captured.Frame):
                        !captured.Timeline.Valid(captured.Frame,Left.Action.Frame)||  // exact initial payment, no other normal contact
                        !Continuity.Paid.Where(p=>p.Receipt.Frame>=captured.Frame).SequenceEqual(new[]{initial})||
                        a.ActiveHit!=null||a.State!=delayed.Plan.Carry&&a.State!=delayed.Plan.Finish&&a.State!=delayed.Plan.Recover&&a.State!=0||
                        !captured.Timeline.Released&&b.BorrowedStateOwner!=a.Identity))
                    throw new ArgumentException("Unproved delayed carry capture checkpoint.");
            }
            else
            {
            if(!captured.Valid||!AirborneMovement||Ground!=null||Pause!=null&&(captured.Timeline?.Released!=true||captured.Hit.Values.GetValueOrDefault("attr").Text!="S,ST"||Pause.OwnerSeat!=1-captured.AttackerSeat)||Continuity==null||Continuity.Paid.Any(p=>p.Receipt.Frame>=captured.Frame)||
                (captured.Timeline==null?captured.Frame+1!=Left.Action.Frame||!Left.Action.ThrowEntryPending||!Right.Action.ThrowEntryPending:
                    !captured.Timeline.Valid(captured.Frame,Left.Action.Frame)))
                throw new ArgumentException("Unproved paired throw capture checkpoint.");
            var a=captured.AttackerSeat==0?Left.Action:Right.Action;
            var b=captured.AttackerSeat==0?Right.Action:Left.Action;
            if(a.Identity!=captured.AttackerBefore.Identity||b.Identity!=captured.ReceiverBefore.Identity||
                a.BorrowedStateOwner!=null||a.ActiveHit!=null&&(captured.Timeline==null||captured.Timeline.Released||a.ActiveHit.Values.GetValueOrDefault("attr").Text!="S,NA"||a.State!=captured.AttackerState)||b.ActiveHit!=null||
                (captured.Timeline?.Released!=true&&(a.State!=captured.AttackerState||b.State!=captured.ReceiverState||b.BorrowedStateOwner!=a.Identity||
                    a.Execution.MoveType!="A"||b.Execution.MoveType!="H"||a.Control||b.Control))||
                captured.Timeline==null&&(a.Time!=0||b.Time!=0||a.Facing!=captured.AttackerBefore.Facing||b.Facing!=captured.ReceiverBefore.Facing)||
                captured.Timeline is {} entry&&(a.ThrowEntryPending!=(entry.Inputs.Count<=captured.AttackerInitialFreeze)||b.ThrowEntryPending!=(entry.Inputs.Count<=captured.ReceiverInitialFreeze))||
                captured.Timeline is {Released:false} t&&(a.Time!=Math.Max(0,t.Inputs.Count-captured.AttackerInitialFreeze)||b.Time!=Math.Max(0,t.Inputs.Count-captured.ReceiverInitialFreeze)||
                    (!b.ThrowEntryPending&&b.BorrowedAnimation?.Owner!=a.Identity))||
                captured.Timeline is {Released:true}&&(a.Execution.MoveType is not ("A" or "I")||
                    b.BorrowedStateOwner!=null&&(b.BorrowedStateOwner!=a.Identity||b.Execution.MoveType!="H"||b.Control)||
                    b.BorrowedStateOwner==null&&b.State is not (5100 or 5101 or 5110 or 5120 or 0)))
                throw new ArgumentException("Unproved paired throw state ownership.");
            }
        }
        else if(Left.Action.ThrowEntryPending||Right.Action.ThrowEntryPending)
            throw new ArgumentException("Unbound deferred throw entry.");
        if(Pause is {} pause&&(!AirborneMovement||!pause.Valid(Left.Action.Frame)||
            pause.Request.NativeActorId!=(pause.OwnerSeat==0?Left.NativeActorId:Right.NativeActorId)||
            pause.Request.Positive is {} origin&&(origin.Frame!=pause.RequestedFrame||origin.ActionOwner!=(ThrowCapture is {} throwPause?throwPause.AttackerBefore.Identity:pause.OwnerSeat==0?Left.Action.Identity:Right.Action.Identity))))
            throw new ArgumentException("Unproved scripted Pause checkpoint.");
        if(SuperPause is {} super)
        {
            if(!AirborneMovement||!super.Valid(Left.Action.Frame)||super.Request.ActionOwner!=(super.OwnerSeat==0?Left.Action.Identity:Right.Action.Identity)||
                Pause!=null||Trade!=null||ThrowCapture!=null||Projectiles?.Instances.Count>0||Pair.Helpers==null)
                throw new ArgumentException("Unproved SuperPause checkpoint.");
            if(super.Helper is {} helper)
            {
                if(Ground is not {Paid:true,Recovered:false,Receipt:{Guarded:false}} helperGround||helperGround.Receipt.Helper!=helper||
                    !Pair.Helpers.Instances.Any(h=>h.Birth==helper&&h.SuperBudget==0&&h.Contact.Hit>0&&h.Cursor.ActiveHit!=null)||
                    Pair.Helpers.Instances.Any(h=>h.Birth!=helper&&(h.Cursor.Execution.MoveType!="I"||h.Cursor.ActiveHit!=null)))
                    throw new ArgumentException("Unproved consumed helper SuperPause checkpoint.");
            }
            else if(Ground!=null||Pair.Helpers.Instances.Any(h=>h.Cursor.Execution.MoveType!="I"||h.Cursor.ActiveHit!=null)||
                (super.OwnerSeat==0?Right.Action:Left.Action) is not {Execution.MoveType:"I",Y:0,ActiveHit:null,ActiveReversal:null,BorrowedStateOwner:null})
                throw new ArgumentException("Unproved neutral moving-owner SuperPause checkpoint.");
        }
        foreach(var root in new[]{Left.Action,Right.Action})
            if(root.BorrowedStateOwner!=null&&root.Execution.MoveType=="I"&&
                (Ground is not {Paid:true,Recovered:false} recovery||!SourceImportedGroundExchange.IsBorrowedFallingReaction(recovery.Receipt)||
                    recovery.Receipt.ReceiverSeat!=(ReferenceEquals(root,Left.Action)?0:1)||recovery.Receipt.AttackerOwner!=root.BorrowedStateOwner||
                    root.Execution.StateType!="L"||root.Physics!="N"||root.Y!=0||root.Control||root.BorrowedAnimation!=null))
                throw new ArgumentException("Unproved foreign get-up checkpoint.");
        if(Ground is {} g)
        {
            var receipt=g.Receipt??throw new ArgumentException("Missing ground exchange receipt.");
            if(receipt.Guarded&&!g.Paid&&!receipt.GuardPoint&&Guard?.At(receipt.ReceiverSeat).Guarding!=true)
                throw new ArgumentException("Unproved pending normal guard.");
            if(receipt.ProjectileInstance is int projectileId&&(!AirborneMovement||Projectiles==null||projectileId<1||projectileId>=Projectiles.NextId||g.ContactAge!=0||receipt.AttackerFreeze!=0)||receipt.Helper is {} helper&&(!AirborneMovement||receipt.ProjectileInstance!=null||helper.Seat!=receipt.AttackerSeat||helper.Archive!=receipt.AttackerArchive||helper.ActionOwner!=receipt.AttackerOwner||!helper.Valid||helper.Phase!=0||Pair.Helpers==null||helper.InstanceId>=Pair.Helpers.NextInstanceId||helper.NativeId>=Pair.Helpers.NextNativeId||g.ContactAge!=0||receipt.AttackerFreeze!=0)||CornerPushing!=(g.CornerPush!=null)||g.CornerPush is {Valid:false}||g.CornerPush is {} cp&&!g.Paid&&cp.Initial!=cp.Remaining||g.Reaction==null||receipt.Frame<0||receipt.AttackerFreeze<0||receipt.ReceiverShake<0||receipt.HitTime<0)
                throw new ArgumentException("Invalid ground exchange clocks.");
            var receiver=receipt.ReceiverSeat==0?Left.Action:Right.Action;
            var attacker=receipt.AttackerSeat==0?Left.Action:Right.Action;
            if(receipt.Helper is {} birth&&!g.Paid)
            {
                var pendingHelper=Pair.Helpers!.Instances.SingleOrDefault(h=>h.Birth==birth);
                var expectedContact=receipt.Guarded?new SourceActionContact(0,1,0):new SourceActionContact(1,0,0);
                var target=receipt.ReceiverSeat==0?Left.NativeActorId:Right.NativeActorId;
                if(pendingHelper==null||pendingHelper.Contact!=expectedContact||pendingHelper.TargetNativeId!=target||pendingHelper.TargetHitId!=receipt.HitDefId||
                   pendingHelper.Cursor.ActiveHit is not {} hit||hit.Site!=g.ActivationSite||hit.State!=g.ActivationState||hit.Time!=g.ActivationTime||
                   pendingHelper.Cursor.Execution.StartedFrame!=g.ActivationStarted)
                    throw new ArgumentException("Unproved pending helper activation or native target.");
            }
            int worldElapsed=receiver.Frame-receipt.Frame-1;
            if(g.ScriptedFreezeTicks<0||g.ScriptedFreezeTicks>worldElapsed||g.ScriptedFreezeTicks!=0&&(!AirborneMovement||!g.Paid))
                throw new ArgumentException("Invalid scripted reaction freeze history.");
            int elapsed=worldElapsed-g.ScriptedFreezeTicks;
            int expectedShake=Math.Max(0,receipt.ReceiverShake-elapsed);
            int expectedHit=Math.Max(-1,receipt.HitTime-Math.Max(0,elapsed-Math.Max(0,receipt.ReceiverShake-1)));
            if(receipt.AttackerSeat is not (0 or 1)||receipt.ReceiverSeat!=1-receipt.AttackerSeat||
               receipt.AttackerOwner!=attacker.Identity||receipt.ReceiverOwner!=receiver.Identity||
               !SourceImportedGroundExchange.OwnReceiptDomains(receipt)||g.Reaction.NonFallingTrip!=SourceImportedGroundExchange.IsBorrowedGroundTrip(receipt)||g.Reaction.NonFallingLaunch!=SourceImportedGroundExchange.IsNonFallingLaunch(receipt)||g.Reaction.ConditionalHelperLatentFall!=SourceImportedGroundExchange.IsConditionalHelperHold(receipt)||
               SourceImportedGroundExchange.IsConditionalHelperHold(receipt)&&(!AirborneMovement||g.ComboHit!=receipt.ConditionalHelperRepeat||!g.Paid&&
                    (receiver.BorrowedStateOwner!=attacker.Identity||receiver.State!=receipt.ReceiverState||!receipt.ConditionalHelperRepeat&&receiver.BorrowedAnimation!=null))||
               SourceImportedGroundExchange.IsBorrowedNeutralHold(receipt)&&(!AirborneMovement||g.ComboHit!=receipt.NeutralHoldEntryFrame.HasValue||
                    !g.Recovered&&(receiver.BorrowedStateOwner!=attacker.Identity||receiver.State!=receipt.ReceiverState||
                        receiver.Y!=0||receiver.VelocityY!=0||!g.Paid&&!receipt.NeutralHoldEntryFrame.HasValue&&receiver.BorrowedAnimation!=null))||
               SourceImportedGroundExchange.IsBorrowedGroundTrip(receipt)&&(!AirborneMovement||g.ComboHit||!g.Paid&&(receiver.BorrowedStateOwner!=attacker.Identity||receiver.State!=receipt.ReceiverState||receiver.BorrowedAnimation!=null))||
               SourceImportedGroundExchange.IsBorrowedFallingReaction(receipt)&&(!AirborneMovement||g.ComboHit!=SourceImportedGroundExchange.IsBorrowedAirReaction(receipt)||!g.Paid&&(receiver.BorrowedStateOwner!=attacker.Identity||receiver.State!=receipt.ReceiverState||receiver.BorrowedAnimation!=null))||
               receipt.Frame>=receiver.Frame||!AirborneMovement&&SourceImportedGroundExchange.IsAirReaction(receipt)||(receipt.Guarded?Guard==null||receipt.ReceiverState is not (150 or 152):receipt.ReceiverState is not (5000 or 5010)&&!(AirborneMovement&&SourceImportedGroundExchange.IsAirReaction(receipt)))||receipt.Fall&&!SourceImportedGroundExchange.IsAirReaction(receipt)||!SourceImportedGroundExchange.IsAirReaction(receipt)&&receipt.YVelocity!=0||receipt.XAcceleration!=0||
               !g.Reaction.Valid||elapsed<0||g.AttackerFreeze!=Math.Max(0,receipt.AttackerFreeze-elapsed)||g.ContactAge<0||g.ContactAge>elapsed+1||
               g.Paid!=(elapsed>0)||g.Reaction.ShakeTime!=expectedShake||g.Reaction.HitTime!=expectedHit||
               g.Recovered!=g.Complete(receiver)||g.ActivationState!=receipt.AttackerState||g.ActivationSite<0||g.ActivationTime<0||
               g.ActivationStarted<0||g.ActivationStarted>receipt.Frame||
               g.Reaction.Damage!=(g.Paid?0:receipt.Damage)||g.Reaction.ShakeTime>receipt.ReceiverShake||g.Reaction.HitTime>receipt.HitTime||
               g.Reaction.XVelocity!=receipt.XVelocity||g.Reaction.YVelocity!=receipt.YVelocity||g.Reaction.Fall!=receipt.Fall||
               (receipt.FallFacts is {} initialFall ? g.Reaction.FallFacts is not {} currentFall||currentFall with{Elapsed=0,DownTime=initialFall.DownTime}!=initialFall||
                    currentFall.Elapsed>elapsed||currentFall.DownTime>initialFall.DownTime : g.Reaction.FallFacts!=null)||
               g.Reaction.AnimType!=receipt.AnimType||g.Reaction.GroundType!=receipt.GroundType||g.Reaction.AirType!=receipt.AirType||g.Reaction.Guarded!=receipt.Guarded||
               g.Reaction.XAcceleration!=receipt.XAcceleration||g.Reaction.YAcceleration!=receipt.YAcceleration||
               g.Reaction.SlideTime!=receipt.SlideTime||g.Reaction.ControlTime!=receipt.ControlTime||g.Recovered&&!g.Paid||g.ComboHit&&Continuity==null||
               !g.Paid&&(!receiver.ReactionEntryPending||receiver.Frame!=receipt.Frame+1)||
               g.Paid&&receiver.ReactionEntryPending||!g.Recovered&&receiver.Execution.MoveType!="H"&&!(SourceImportedGroundExchange.IsAirReaction(receipt)&&receiver.State is 5040 or 52 or 53 or 5120 or 5201 or 5210)&&
               !(SourceImportedGroundExchange.IsBorrowedFallingReaction(receipt)&&receiver.BorrowedStateOwner==attacker.Identity&&receiver.Execution.MoveType=="I"&&receiver.Execution.StateType=="L"&&!receiver.Control&&receiver.Y==0)||
               receipt.ReceiverLifeAfter<0||receipt.ReceiverLifeAfter==0&&!AirborneMovement||receipt.GuardKo&&(receipt.Guarded||receipt.ReceiverLifeAfter!=0)||receipt.Juggle is {Valid:false}||receipt.ReceiverLifeBefore<receipt.ReceiverLifeAfter||receipt.ReceiverLifeBefore-receipt.ReceiverLifeAfter!=receipt.Damage)
                throw new ArgumentException("Unproved ground exchange checkpoint.");
        }
        Trade?.Validate(this);
        Continuity?.Validate(this);
        if(WinnerSeat!=null&&(!AirborneMovement||Ground is not {Paid:true}||Ground.Receipt.ReceiverLifeAfter!=0))throw new ArgumentException("Unproved completed imported round.");
    }
}
public static class SourceImportedRoundCheckpoint
{
    private sealed record Wire(int Format,byte[] Pair,SourceLiveStageBounds Stage,
        IReadOnlyList<SourceCandidateHitBySlot>? LeftHitBy,IReadOnlyList<SourceCandidateHitBySlot>? RightHitBy,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedGroundExchange? Ground=null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedGuardPair? Guard=null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedRoundContinuity? Continuity=null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool Directional=false,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool Pushing=false,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool CornerPushing=false,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool AirborneMovement=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedProjectileState? Projectiles=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedRoundMeters? Meters=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedScriptPause? Pause=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedThrowCapture? ThrowCapture=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedTrade? Trade=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceImportedSuperPause? SuperPause=null);
    private static readonly JsonSerializerOptions Options=new(){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    public static byte[] Capture(SourceImportedRoundCursor state)
    {
        state.Validate();
        return Encode(state,1);
    }
    private static byte[] Encode(SourceImportedRoundCursor state,int format)
        =>JsonSerializer.SerializeToUtf8Bytes(new Wire(format,SourceUnifiedRootPairCheckpoint.Capture(state.Pair),state.Stage,state.LeftHitBy,state.RightHitBy,state.Ground,state.Guard,state.Continuity,state.Directional,state.Pushing,state.CornerPushing,state.AirborneMovement,state.Projectiles,state.Meters,state.Pause,state.ThrowCapture,state.Trade,state.SuperPause),Options);

    // Omit every validated prior proof, keeping formats 1-5 for the old shapes.
    // Format 6 is the joint throw and GP/trade history shape.
    internal static byte[] CaptureProofEntry(SourceImportedRoundCursor state)
    {
        state.Validate();
        var ledger=state.Continuity;
        if(ledger==null||ledger.AllProofCount==0)return Encode(state,1);
        int format=ProofFormat(ledger.GuardPointHistory.Count,ledger.TradeHistory.Count,ledger.CompletedThrows.Count);
        return Encode(state with{Continuity=ledger with{GuardPointProof=null,PreviousGuardPointProofs=null,TradeProof=null,PreviousTradeProofs=null,
            CompletedThrowTimeline=null,PreviousCompletedThrowTimelines=null}},format);
    }
    private static int ProofFormat(int guards,int trades,int throws)
        =>throws>0?guards>0||trades>0?6:5:guards>0?trades>0?4:2:trades>0?3:1;
    internal static SourceImportedRoundCursor RestoreProofEntry(byte[] bytes,IReadOnlyList<SourceImportedGuardPointProof> guardPoints,IReadOnlyList<SourceImportedTradeProof> trades,IReadOnlyList<SourceImportedThrowTimeline> throws)
        =>RestoreCore(bytes,guardPoints,trades,throws);
    public static SourceImportedRoundCursor Restore(byte[] bytes)=>RestoreCore(bytes,[],[],[]);
    private static SourceImportedRoundCursor RestoreCore(byte[] bytes,IReadOnlyList<SourceImportedGuardPointProof> prefix,IReadOnlyList<SourceImportedTradeProof> trades,IReadOnlyList<SourceImportedThrowTimeline> throws)
    {
        if(bytes.Length is <1 or >48*1024*1024)throw new ArgumentException("Invalid imported round checkpoint length.");
        try
        {
            var w=JsonSerializer.Deserialize<Wire>(bytes,Options)??throw new ArgumentException("Missing imported round checkpoint.");
            if(w.Format!=ProofFormat(prefix.Count,trades.Count,throws.Count)||w.Pair==null)throw new ArgumentException("Wrong imported round checkpoint version.");
            if(prefix.Count>0)
            {
                if(w.Continuity==null||w.Continuity.GuardPointProof!=null||w.Continuity.PreviousGuardPointProofs!=null||
                    prefix.Count>=SourceImportedRoundContinuity.GuardPointProofLimit)
                    throw new ArgumentException("Unproved guard point checkpoint prefix.");
                w=w with{Continuity=w.Continuity with{PreviousGuardPointProofs=prefix.Count==1?null:prefix.Take(prefix.Count-1).ToArray(),GuardPointProof=prefix[^1]}};
            }
            if(trades.Count>0)
            {
                if(w.Continuity==null||w.Continuity.TradeProof!=null||w.Continuity.PreviousTradeProofs!=null||
                    trades.Count>=SourceImportedRoundContinuity.TradeProofLimit)
                    throw new ArgumentException("Unproved trade checkpoint prefix.");
                w=w with{Continuity=w.Continuity with{PreviousTradeProofs=trades.Count==1?null:trades.Take(trades.Count-1).ToArray(),TradeProof=trades[^1]}};
            }
            if(throws.Count>0)
            {
                if(w.Continuity==null||w.Continuity.CompletedThrowTimeline!=null||w.Continuity.PreviousCompletedThrowTimelines!=null||
                    throws.Count>=SourceImportedRoundContinuity.ThrowProofLimit)
                    throw new ArgumentException("Unproved throw checkpoint prefix.");
                w=w with{Continuity=w.Continuity with{PreviousCompletedThrowTimelines=throws.Count==1?null:throws.Take(throws.Count-1).ToArray(),CompletedThrowTimeline=throws[^1]}};
            }
            var result=new SourceImportedRoundCursor(SourceUnifiedRootPairCheckpoint.Restore(w.Pair),w.Stage,w.LeftHitBy,w.RightHitBy,w.Ground,w.Guard,w.Continuity,w.Directional,w.Pushing,w.CornerPushing,w.AirborneMovement){Projectiles=w.Projectiles,Meters=w.Meters,Pause=w.Pause,ThrowCapture=w.ThrowCapture,Trade=w.Trade,SuperPause=w.SuperPause};
            result.Validate();return result;
        }
        catch(JsonException e){throw new ArgumentException("Invalid imported round checkpoint.",e);}
    }
}
public sealed record SourceImportedReactionVisual(int Seat,SourceActionEffect Effect)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? SourceOwner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? HelperInstanceId {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? HelperNativeActorId {get;init;}
}
public sealed record SourceImportedRootSound(int Seat,int NativeActorId,string ActionOwner,SourceActionEffect Effect);
public sealed record SourceImportedHelperSound(int Seat,int NativeActorId,int InstanceId,string ActionOwner,SourceActionEffect Effect);
public sealed record SourceImportedRoundStep(SourceImportedRoundStatus Status,SourceImportedRoundCursor After,
    IReadOnlyList<SourceImportedContact> Contacts,string? Reason=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedContactDecision>? Decisions {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedReactionVisual>? ReactionVisuals {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedHelperSound>? HelperSounds {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedRootSound>? RootSounds {get;init;}
}

/// <summary>Candidate round boundary for two independently imported roots. The host owns
/// input, stage, life-before-contact and both root identities; no caller-supplied trigger facts.
/// Unsupported contact, push, wall and helper interaction stop the complete transaction.
/// The continuous mode admits only linked ordinary ground contacts; not a full BattleSession or native collision parity.</summary>
public sealed partial class SourceImportedRoundProgram
{
    private readonly SourceUnifiedRootProgram[] _programs;
    private readonly SourceUnifiedRootPairProgram _pair;
    private readonly SourceLiveStageBounds _bounds;
    private readonly List<byte[]> _verifiedMixedProofs=[];
    private readonly List<byte[]> _verifiedThrowFrames=[];
    private const int LeftId=17,RightId=64;
    private static int ActorId(int seat)=>seat==0?LeftId:RightId;
    private static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    private static void Need(bool ok,string reason){if(!ok)throw new ArgumentException(reason);}

    public SourceImportedRoundProgram(SourceUnifiedRootProgram left,SourceUnifiedRootProgram right,SourceLiveStageBounds bounds)
    {
        ArgumentNullException.ThrowIfNull(left);ArgumentNullException.ThrowIfNull(right);
        Need(bounds.Valid&&bounds.XMin==-bounds.XMax,"Unproved imported stage bounds.");
        Need(new[]{left,right}.All(r=>r.Actions.Profile.ScaleX==1f&&r.Actions.Profile.ScaleY==1f),
            "Unproved imported coordinate scale.");
        _programs=[left,right];_pair=new(left,right);_bounds=bounds;
    }

    private SourceActionFacts Facts(int seat,SourceActionCursor? self,SourceActionOpponent? opponent)
    {
        var b=_programs[seat].Actions;
        return new(0,default,opponent,[],b.Profile.Life,b.Profile.Life,2,1,self?.Frame??0,
            AutoTurn:false,CameraX:0,Alive:true,HitCounts:self?.HitCounts??new(0,0,0),NativeActorId:ActorId(seat))
        {ScriptedPauseTime=0,TeamSide=seat+1,TeamMode=SourceRouteTeamMode.Single,NumEnemy=1,NumPartner=0,Win=false,WinKo=false,
            Lose=false,MatchOver=false,DrawGame=false,HitOver=true};
    }

    public SourceImportedRoundCursor Begin(float leftX,float rightX,int seed)=>Begin(leftX,rightX,seed,0,0);

    /// <summary>Start a training/scenario round with independently bounded native power.
    /// No source state, variables, command selection or contact is injected.</summary>
    public SourceImportedRoundCursor Begin(float leftX,float rightX,int seed,int leftPower,int rightPower)
        =>BeginWithPalettes(leftX,rightX,seed,leftPower,rightPower,null,null);

    private SourceImportedRoundCursor BeginWithPalettes(float leftX,float rightX,int seed,int leftPower,int rightPower,int? leftPalette,int? rightPalette)
    {
        Need(float.IsFinite(leftX)&&float.IsFinite(rightX)&&leftX<rightX,"Invalid imported starting positions.");
        Need(leftPower>=0&&leftPower<=_programs[0].Actions.Profile.PowerMax&&rightPower>=0&&rightPower<=_programs[1].Actions.Profile.PowerMax,
            "Invalid imported starting power.");
        var random=SourceRandomState.Begin(seed);
        var cursors=new SourceUnifiedRootCursor[2];
        var masks=new IReadOnlyList<SourceCandidateHitBySlot>?[2];
        var coords=new[]{leftX,rightX};var power=new[]{leftPower,rightPower};var palettes=new[]{leftPalette,rightPalette};
        for(int seat=0;seat<2;seat++)
        {
            var p=_programs[seat];var b=p.Actions;var enemy=_programs[1-seat].Actions;int face=seat==0?1:-1;
            var otherBox=enemy.PlayerBox("S");
            var enemyFact=new SourceActionOpponent(coords[1-seat],0,-face,0,"S","I",enemy.Profile.Life,otherBox.Right,-otherBox.Left,_programs[1-seat].Labels?.Name);
            var origin=new SourceActionOrigin(0,0,"S","I","N",true,face,coords[seat],0,0,0,power[seat],b.Profile.PowerMax,
                Enumerable.Range(0,60).ToDictionary(i=>i,_=>0),Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f),0,0,random);
            var entry=b.BeginSelected(new(b.Archive,b.CommandSource,0,Definition:b.Definition,DefinitionSource:b.DefinitionSource),
                origin,Facts(seat,null,enemyFact) with{SharedRandom=random,PalNo=palettes[seat]??1});
            Need(!entry.Destroyed&&entry.After.State==0&&entry.After.CurrentHit==null&&entry.After.Frame==1&&entry.After.Y==0&&
                entry.After.Execution.MoveType=="I"&&entry.Effects.All(e=>e.Kind is "afterimage" or "playsnd" or "hitby" or "nothitby"),
                "Unproved imported standing entry.");
            masks[seat]=SourceCandidateHitBySlot.Advance(null,entry.Effects);
            random=entry.After.Random??random;
            cursors[seat]=p.Adopt(entry.After,p.Commands.Begin(),ActorId(seat)) with{Palette=palettes[seat]};
        }
        var a=World(_programs[0].Actions.PlayerBox("S",cursors[0].Action.Width),cursors[0].Action);
        var d=World(_programs[1].Actions.PlayerBox("S",cursors[1].Action.Width),cursors[1].Action);
        Need(InStage(a)&&InStage(d)&&!Penetrates(a,d),"Imported start requires separated in-stage bodies.");
        return new(new(cursors[0],cursors[1],new SourceExplodsState(1,[],[]),random)
            {Helpers=new SourceRootHelpersState(1,RightId+1,128,[])},_bounds,masks[0],masks[1]);
    }

    private int Life(int seat,SourceImportedGroundExchange? ground,SourceImportedRoundContinuity? continuity=null)
        =>continuity?.Life(seat)??(ground is {} g&&g.Receipt.ReceiverSeat==seat?g.ReceiverLife:_programs[seat].Actions.Profile.Life);
    private static int Freeze(int seat,SourceImportedGroundExchange? ground,SourceImportedRoundContinuity? continuity=null,int frame=0)
        =>Math.Max(ground is {} g&&g.Receipt.AttackerSeat==seat?g.AttackerFreeze:0,continuity?.Freeze(seat,frame)??0);
    private static SourceActionContact Contact(int seat,SourceImportedGroundExchange? ground,SourceImportedRoundContinuity? continuity=null)
        =>continuity?.Contact(seat)??(ground is {} g&&g.Receipt.Helper==null&&g.Receipt.AttackerSeat==seat?g.Receipt.Guarded?new(0,g.ContactAge,0):new(g.ContactAge,0,0):default);
    private static SourceActionReactionFacts? Reaction(int seat,SourceImportedGroundExchange? ground)
        =>ground is {Recovered:false} g&&g.Receipt.ReceiverSeat==seat?g.Reaction:null;

    private SourceLiveRouteActor Actor(int seat,SourceUnifiedRootCursor cursor,SourceExplodsState effects,SourceImportedGroundExchange? ground=null,SourceImportedGuardSeat? guard=null,SourceImportedRoundContinuity? continuity=null,SourceImportedProjectileState? projectiles=null)
    {
        var p=_programs[seat];var b=p.Actions;var c=cursor.Action;
        var box=b.PlayerBox(c.Execution.StateType,c.Width);var air=b.ReadCursorAir(c,_programs[1-seat].Actions);
        var reaction=Reaction(seat,ground);var contact=Contact(seat,ground,continuity);
        var variables=Enumerable.Range(0,60).Select(i=>c.Execution.Variables[$"var({i})"]).ToArray();
        return SourceLiveRouteActor.FromHost(seat,b.Archive,
            new(new(c.Identity,c.State,c.PreviousState,c.Time,c.Animation,c.AirTime,c.Facing,Bits(c.X),Bits(c.VelocityX),c.Power,variables){ContactFreeze=Freeze(seat,ground,continuity,c.Frame)},c.Frame)
                {OwnedRound=new(Control:c.Control,Damage:b.Profile.Life-Life(seat,ground,continuity),MoveContact:contact.Hit+contact.Guarded,Guarded:contact.Guarded>0,InGuardDistance:guard?.InGuardDistance??false)},
            new(c.Execution.StateType,c.Execution.MoveType,box.Right,box.Left,c.Y,c.VelocityY,1f,b.Profile.PowerMax,b.Profile.Life,cursor.Palette??1,c.BorrowedStateOwner==null,true)
            {Unbound=true,FlatGround=true,P2RootAuthority=true,CameraX=0,MoveReversed=contact.Reversed,RoundsExisted=0,RoundNo=1,TeamMode=SourceRouteTeamMode.Single,
                TeamSide=seat+1,Alive=true,HitPauseLastControllerIndex=Freeze(seat,ground,continuity,c.Frame)>0?-1:null,GetHitDamage=reaction?.Damage??0,GetHitTime=reaction?.HitTime??-1,
                GetHitVariables=reaction is {} hit?new(continuity?.ReceivedHitCount(seat,ground)??(hit.Guarded?0:1),hit.ShakeTime,hit.AnimType,hit.SlideTime,hit.Guarded,hit.YAcceleration,hit.XVelocity):new(continuity?.ReceivedHitCount(seat)??0,0,0,0,false,.35f,0),
                HitShakeOver=reaction is {} clock?(clock.ShakeTime<=0?1:0):null,
                ScreenLeft=_bounds.XMin,WinKo=false,MatchOver=false,Win=false,Lose=false,HitOver=reaction==null||reaction.HitTime<0,
                EdgeBack=c.Width.EdgeBack,EdgeFront=c.Width.EdgeFront,LegacyEdgeBodyOffsets=true,
                GameWidth=_bounds.XMax-_bounds.XMin,GameHeight=240,RootDrawOffsetX=0,RootDrawOffsetY=0},
            new(b.OwnActions,air.Durations,c.AirTime,air.TotalTime){CurrentElement=air.Pose.Element},[],projectiles?.Ids(seat)??[],Enumerable.Range(0,60).ToArray(),
            c.Floats.ToDictionary(x=>x.Key,x=>Bits(x.Value)),ActorId(seat)) with
            {Labels=p.Labels,StageBounds=_bounds,TargetHitIds=ground is {} g&&g.Receipt.ProjectileInstance==null&&g.Receipt.Helper==null&&g.Receipt.AttackerSeat==seat&&!g.Recovered?[g.Receipt.HitDefId]:[],SingleTargetNativeId=ground is {} target&&target.Receipt.ProjectileInstance==null&&target.Receipt.Helper==null&&target.Receipt.AttackerSeat==seat&&!target.Recovered?ActorId(target.Receipt.ReceiverSeat):null,Explods=effects,ProjectileHistory=projectiles?.History(seat)??new(null,null,null)};
    }
    private SourceActionOpponent Opponent(int seat,SourceActionCursor c,SourceImportedGroundExchange? ground=null,SourceImportedRoundContinuity? continuity=null)
    {
        var b=_programs[seat].Actions;var box=b.PlayerBox(c.Execution.StateType,c.Width);
        return new(c.X,c.Y,c.Facing,c.State,c.Execution.StateType,c.Execution.MoveType,Life(seat,ground,continuity),box.Right,-box.Left,_programs[seat].Labels?.Name);
    }
    private static SourceActionLocalBox World(SourceActionLocalBox box,SourceActionCursor actor)
        =>new(actor.X+(actor.Facing==1?box.Left:-box.Right),actor.Y+box.Top,
            actor.X+(actor.Facing==1?box.Right:-box.Left),actor.Y+box.Bottom);
    private static bool Touches(SourceActionLocalBox a,SourceActionLocalBox b)
        =>a.Left<=b.Right&&b.Left<=a.Right&&a.Top<=b.Bottom&&b.Top<=a.Bottom;
    private static bool Penetrates(SourceActionLocalBox a,SourceActionLocalBox b)
        =>a.Left<b.Right&&b.Left<a.Right&&a.Top<b.Bottom&&b.Top<a.Bottom;
    private bool InStage(SourceActionLocalBox a)=>a.Left>=_bounds.XMin&&a.Right<=_bounds.XMax;

    public SourceImportedRoundStep Step(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,false);

    /// <summary>Classify first source collision and prepare native payment/reaction receipts.
    /// Known misses may advance. A hit/guard with an unlinked receiver clock is not committed.</summary>
    public SourceImportedRoundStep StepCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,true);

    /// <summary>Run the real source pair through one admitted grounded ordinary exchange.
    /// Further hits, unsupported physics, KO and foreign states still refuse atomically.</summary>
    public SourceImportedRoundStep StepGroundCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,true,true);

    /// <summary>One real sourced standing/crouching guard or ground hit; unsupported movement and further contacts stop atomically.</summary>
    public SourceImportedRoundStep StepGuardCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,true,true,true);

    public SourceImportedRoundStep StepContinuousCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,true,true,false,true);

    public SourceImportedRoundStep StepContinuousGuardCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,true,true,true,true);

    /// <summary>Opt-in directional ground host, with native preparation before negative and command scans.</summary>
    public SourceImportedRoundStep StepDirectionalCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,true,true,true,true,true);

    /// <summary>Opt-in native default ground push and bounded stage with independent checkpoint mode.</summary>
    public SourceImportedRoundStep StepPushingCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,true,true,true,true,true,true);

    /// <summary>Opt-in sourced ground hit and guard corner recoil, distinct from body displacement.</summary>
    public SourceImportedRoundStep StepCornerCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,true,true,true,true,true,true,true);

    /// <summary>Opt-in source jump, native landing, body push and neutral crossover; unsupported contact routes refuse.</summary>
    public SourceImportedRoundStep StepAirCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,true,true,true,true,true,true,true,true);

    /// <summary>Air-combat host with source-bound dizzy/guard points and deterministic
    /// input lock, cooldown, recovery and mash. Existing unmetered routes remain unchanged.</summary>
    public SourceImportedRoundStep StepMeteredCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
    {
        var meters=before.Meters??SourceImportedRoundMeters.Begin(before.Left.Action.Frame,_programs[0].Actions.Profile,_programs[1].Actions.Profile);
        Need(before.Meters!=null||before.Continuity==null&&before.Left.Action.Frame==1,"Cannot enable meters mid-round.");
        Need(meters.Left.Bound(_programs[0].Actions.Profile)&&meters.Right.Bound(_programs[1].Actions.Profile),"Unbound meter profile.");
        var effective=input with{Left=meters.Left.InputLocked?SourceCommandKeys.None:input.Left,Right=meters.Right.InputLocked?SourceCommandKeys.None:input.Right};
        var result=StepCore(before,effective,true,true,true,true,true,true,true,true,true);
        return FinishMeteredStep(before,input,meters,result);
    }

    private SourceImportedRoundStep FinishMeteredStep(SourceImportedRoundCursor before,SourceImportedRoundInput input,SourceImportedRoundMeters meters,SourceImportedRoundStep result)
    {
        if(result.Status!=SourceImportedRoundStatus.Advanced)return result;
        var after=result.After;
        var paid=after.Continuity!.Paid.Skip(before.Continuity?.Paid.Count??0).Select(p=>p.Receipt).ToArray();
        if(paid.Any(r=>r.MeterDamage==null)||paid.GroupBy(r=>r.ReceiverSeat).Any(g=>g.Count()>1))return new(SourceImportedRoundStatus.ContactPending,before,[],"Unproved paid meter damage.");
        SourceImportedMeterSeat Tick(int seat,SourceCommandKeys raw)
        {
            var actor=seat==0?after.Left.Action:after.Right.Action;
            var prior=meters.At(seat);
            // An active common lock can receive hits but cannot initiate source actions.
            if(prior.Phase is SourceImportedMeterPhase.Dizzy or SourceImportedMeterPhase.GuardBreak&&
                actor.Execution.MoveType=="A")throw new ArgumentException("Unlinked action during common status lock.");
            var reaction=after.Trade?.Incoming(seat)??(after.Ground?.Receipt.ReceiverSeat==seat?after.Ground:null);
            bool retainedFreeze=after.Continuity.GuardPointProof is {Payment.Receipt.RetainedGuardPoint:true} gp&&gp.Payment.Receipt.ReceiverSeat==seat&&gp.Freeze(seat,after.Left.Action.Frame)>0;
            return prior.Advance(actor,reaction,paid.SingleOrDefault(r=>r.ReceiverSeat==seat),raw,after.WinnerSeat!=null,
                allowLock:after.Trade==null&&after.ThrowCapture==null&&!retainedFreeze);
        }
        try
        {
            if(before.SuperPause is {} activeSuper)
            {
                if(paid.Length!=0||after.Meters!=meters with{Frame=after.Left.Action.Frame})
                    throw new ArgumentException("Unlinked metered SuperPause transaction.");
                var updatedSuper=new SourceImportedRoundMeters(after.Left.Action.Frame,
                    activeSuper.Helper==null&&activeSuper.OwnerSeat==0?Tick(0,input.Left):meters.Left with{LastRawHeld=input.Left},
                    activeSuper.Helper==null&&activeSuper.OwnerSeat==1?Tick(1,input.Right):meters.Right with{LastRawHeld=input.Right});
                after=after with{Meters=updatedSuper};after.Validate();
                return result with{After=after};
            }
            if(before.Pause!=null)
            {
                // Both common status clocks are frozen, including cooldown,
                // recovery and remaining lock. Observe raw held keys without
                // spending mash or replaying a press on the first resumed tick.
                if(paid.Length!=0||after.Meters!=meters with{Frame=after.Left.Action.Frame})
                    throw new ArgumentException("Unlinked metered scripted Pause transaction.");
                after=after with{Meters=new(after.Left.Action.Frame,
                    meters.Left with{LastRawHeld=input.Left},meters.Right with{LastRawHeld=input.Right})};
                after.Validate();
                if(after.ThrowCapture!=null)RememberThrowFrame(after);
                return result with{After=after};
            }
            var updated=new SourceImportedRoundMeters(after.Left.Action.Frame,Tick(0,input.Left),Tick(1,input.Right));
            SourceUnifiedRootCursor Apply(int seat,SourceUnifiedRootCursor root)
            {
                var actor=root.Action;var state=updated.At(seat);var old=meters.At(seat);
                int? animation=state.Animation(actor.Execution.StateType);
                bool unlock=old.Active&&!state.Active&&actor.Execution.MoveType=="I";
                if(animation==null&&!unlock)return root;
                int target=animation??(actor.Execution.StateType=="C"?11:0);
                if(actor.State is not(0 or 11)||actor.Y!=0||actor.Execution.MoveType!="I")throw new ArgumentException("Unproved common pose boundary.");
                if(actor.Animation!=target||actor.BorrowedAnimation!=null)
                {
                    var air=_programs[seat].Actions.ReadAir(target,0).Pose;
                    actor=actor with{Animation=target,AirTime=0,AirElement=air.Element,BorrowedAnimation=null};
                }
                return root with{Action=actor with{Control=unlock,VelocityX=0,VelocityY=0}};
            }
            var pair=after.Pair with{Left=Apply(0,after.Left),Right=Apply(1,after.Right)};
            after=after with{Pair=pair,Meters=updated,Ground=after.Ground is {Recovered:true} g&&updated.At(g.Receipt.ReceiverSeat).Active?null:after.Ground};
            after.Validate();
            if(after.ThrowCapture!=null)RememberThrowFrame(after);
            if(after.Continuity.AllProofCount>(before.Continuity?.AllProofCount??0))RememberMixedHistory(after.Continuity);
            return result with{After=after};
        }
        catch(ArgumentException e){return new(SourceImportedRoundStatus.PhysicalBoundary,before,[],e.Message);}
    }

    private SourceImportedCornerPush NewCornerPush(SourceImportedContact contact,SourceActionCursor attacker,bool guarded,bool airborneReceiver=false)
    {
        var profile=_programs[contact.AttackerSeat].Actions.Profile;
        bool legacy=profile.LegacyCornerPush??throw new InvalidOperationException("Unknown native cornerpush default.");
        var values=contact.Activation.Values;
        float Read(string key,float fallback)=>values.TryGetValue(key,out var val)?val.AsFloat:fallback;
        string attr=values["attr"].Text!.Split(',')[0];
        float ground=Read("ground.velocity",0),guard=Read("guard.velocity",ground);
        float initial=Read("ground.cornerpush.veloff",legacy?(attr.Contains('A')?0:guard*1.3f):ground);
        float multiplier=Read("ground.cornerpush.velmul",legacy ? .7f : -1f);
        if(guarded){initial=Read("guard.cornerpush.veloff",initial);multiplier=Read("guard.cornerpush.velmul",multiplier);}
        else if(airborneReceiver){initial=Read("air.cornerpush.veloff",initial);multiplier=Read("air.cornerpush.velmul",multiplier);}
        initial*=attacker.Facing;
        var corner=new SourceImportedCornerPush(initial,initial,multiplier);
        if(!corner.Valid)throw new InvalidOperationException("Unlinked native cornerpush operands.");
        return corner;
    }

    private (float Offset,SourceImportedCornerPush? Next) PrepareCornerPush(SourceImportedRoundCursor round)
    {
        if(round.Ground is not {} g||g.CornerPush is not {} corner)return (0,null);
        if(corner.Remaining==0||g.AttackerFreeze!=0)return (0,corner);
        var receiver=g.Receipt.ReceiverSeat==0?round.Left.Action:round.Right.Action;
        if(g.Recovered||receiver.Execution.MoveType!="H")return (0,corner with{Remaining=0});
        if((receiver.Execution.StateType is not ("S" or "C")||receiver.Y!=0)&&!SourceImportedGroundExchange.IsAirReaction(g.Receipt))
            throw new InvalidOperationException("Unlinked cornerpush receiver posture.");
        // Native attacking/idle root runs before the sole receiving H root.
        // The prediction uses that receiver's preceding position/velocity, not its post-action cursor.
        float multiplier=corner.Multiplier<0?_programs[g.Receipt.ReceiverSeat].Actions.GroundFriction(receiver.Execution.StateType is "L"?"C":receiver.Execution.StateType):corner.Multiplier;
        float predicted=receiver.X+receiver.VelocityX*receiver.Facing;
        float displacement=0;
        if(predicted<=_bounds.XMin||predicted>=_bounds.XMax)
        {
            float targetMove=Math.Clamp(predicted,_bounds.XMin,_bounds.XMax)-receiver.X;
            if(Math.Abs(targetMove)<Math.Abs(corner.Remaining))
                displacement=corner.Remaining-Math.Sign(corner.Remaining)*Math.Abs(targetMove);
        }
        float next=corner.Remaining*multiplier;
        return (displacement,corner with{Remaining=Math.Abs(next)<1?0:next});
    }

    private float ClampGround(SourceActionCursor actor,float x)
    {
        var min=actor.Facing==1?actor.Width.EdgeBack:actor.Width.EdgeFront;
        var max=actor.Facing==1?actor.Width.EdgeFront:actor.Width.EdgeBack;
        float left=_bounds.XMin+min,right=_bounds.XMax-max;
        if(left>right)throw new InvalidOperationException("Unlinked native screen edge width.");
        return Math.Clamp(Math.Clamp(x,left,right),_bounds.XMin,_bounds.XMax);
    }

    private float[] PushGround(SourceActionStep[] poses,bool allowCross=false)
    {
        var l=poses[0].After;var r=poses[1].After;
        l=l with{X=ClampGround(l,l.X)};r=r with{X=ClampGround(r,r.X)};
        var a=World(poses[0].Local.Player,l);var b=World(poses[1].Local.Player,r);
        float overlap=Math.Min(a.Right,b.Right)-Math.Max(a.Left,b.Left);
        if(!allowCross&&(l.X>=r.X||r.X-l.X<.0001f))throw new InvalidOperationException("Unlinked native ground crossover or axis tie.");
        if(l.PushDisabled||r.PushDisabled||overlap<=0||a.Top>b.Bottom||b.Top>a.Bottom)return [l.X,r.X];
        if(poses.Any(p=>p.Display.Frame.Appearance.Angle!=0||p.Display.Frame.Appearance.ScaleX!=1||p.Display.Frame.Appearance.ScaleY!=1))
            throw new InvalidOperationException("Unlinked transformed native push boxes.");
        if(!poses[0].Local.Hurt.Any(h=>poses[1].Local.Hurt.Any(k=>Touches(World(h,l),World(k,r)))))
            return [l.X,r.X];
        var lp=_programs[0].Actions.Profile.BodyPush!;var rp=_programs[1].Actions.Profile.BodyPush!;
        float average=(lp.Factor+rp.Factor)/2,total=lp.Weight+rp.Weight;
        float lMove=overlap*(average*rp.Weight/total),rMove=overlap*(average*lp.Weight/total);
        int sign=l.X<r.X?-1:l.X>r.X?1:
            l.Execution.MoveType=="H"&&r.Execution.MoveType!="H"?-l.Facing:
            l.Execution.MoveType!="H"&&r.Execution.MoveType=="H"?r.Facing:
            l.Execution.MoveType=="A"&&r.Execution.MoveType!="A"?r.Facing:
            l.Execution.MoveType!="A"&&r.Execution.MoveType=="A"?-l.Facing:
            l.Y<r.Y?r.Facing:-l.Facing;
        float lx=ClampGround(l,l.X+sign*lMove),rx=ClampGround(r,r.X-sign*rMove);
        float lActual=Math.Abs(lx-l.X),rActual=Math.Abs(rx-r.X);
        bool lc=lActual+.0001f<lMove,rc=rActual+.0001f<rMove;
        if(lc&&!rc&&rx!=r.X)rx=ClampGround(r,rx-sign*Math.Max(0,overlap*rp.Factor-rActual));
        else if(rc&&!lc&&lx!=l.X)lx=ClampGround(l,lx+sign*Math.Max(0,overlap*lp.Factor-lActual));
        return [lx,rx];
    }

    internal static bool AuthoredAirMotion(SourceActionCursor actor,SourceActionBank bank)
        =>actor.Execution.StateType=="A"&&actor.Execution.MoveType=="A"&&actor.Y<=bank.Profile.Height&&(actor.Physics=="N"||actor.Physics=="S"&&actor.VelocityY>0&&actor.Y<=actor.VelocityY&&bank.HasAuthoredFloorExit(actor.State));

    // Native attacks may enter MoveType=I before their authored landing.
    // Admit only one descending overshoot with a proved same-owner floor reset.
    internal static bool AuthoredAirRecovery(SourceActionCursor actor,SourceActionBank bank)
        =>actor.BorrowedStateOwner==null&&actor.Execution.StateType=="A"&&actor.Execution.MoveType=="I"&&!actor.Control&&
          actor.Physics is "N" or "S"&&actor.Y>0&&actor.VelocityY>0&&actor.Y<=actor.VelocityY&&
          actor.Y<=bank.Profile.Height&&bank.HasAuthoredFloorExit(actor.State);

    // A source HitDef may be installed before the super flash. It is
    // dormant as long as the authoritative displayed AIR has no contact box.
    internal static bool DormantSuperHit(SourceActionCursor actor,SourceActionBank bank,SourceActionPose? display=null)
    {
        if(actor.ActiveHit==null)return true;
        if(actor.BorrowedStateOwner!=null||actor.BorrowedAnimation!=null||actor.ActiveReversal!=null||
            actor.ActiveHit.State!=actor.State||!bank.OwnsRootHit(actor.ActiveHit))return false;
        var pose=display??bank.ReadAir(actor.Animation,actor.AirTime,actor.AirElement).Pose;
        var cell=pose.Frame;
        return cell.Attack.Count==0&&cell.ThrowAttack is not {Count:>0}&&cell.Reversal is not {Count:>0}&&
            cell.ProjectileCancel is not {Count:>0}&&cell.ProjectileClash is not {Count:>0}&&!cell.ProjectileReflect;
    }

    private static bool Back(SourceCommandKeys keys,int facing)=>keys.HasFlag(facing==1?SourceCommandKeys.Left:SourceCommandKeys.Right)&&
        !keys.HasFlag(facing==1?SourceCommandKeys.Right:SourceCommandKeys.Left);

    private SourceActionFacts LiveFacts(int seat,SourceImportedRoundCursor cursor,SourceActionGuardFacts? guard=null)
    {
        var self=seat==0?cursor.Left.Action:cursor.Right.Action;
        var peer=seat==0?cursor.Right.Action:cursor.Left.Action;
        var ground=cursor.Ground;var reaction=Reaction(seat,ground);var continuity=cursor.Continuity;
        var subject=new SourceActionSubject(0,peer.State,peer.Time,peer.Animation,peer.Execution.MoveType,peer.Execution.StateType,peer.Control,peer.Facing,
            Life(1-seat,ground,continuity),peer.Execution.Variables.Where(x=>x.Key.StartsWith("var(",StringComparison.Ordinal)).ToDictionary(x=>int.Parse(x.Key[4..^1]),x=>x.Value),peer.Floats)
            {Power=peer.Power,NativeId=ActorId(1-seat),PositionX=peer.X,PositionY=peer.Y,VelocityX=peer.VelocityX,VelocityY=peer.VelocityY,Alive=Life(1-seat,ground,continuity)>0,LifeMax=_programs[1-seat].Actions.Profile.Life};
        SourceBorrowedHitAuthority? authority=null;
        if(self.ActiveHit is {} hit)
        {
            var entry=ground is {} active&&active.SameActivation(seat,self,hit)&&(SourceImportedGroundExchange.IsBorrowedFallingReaction(active.Receipt)||SourceImportedGroundExchange.IsBorrowedGroundTrip(active.Receipt)||SourceImportedGroundExchange.IsBorrowedNeutralHold(active.Receipt))?
                SourceImportedPaidContact.From(active,ActorId(1-seat)):
                continuity?.Paid.LastOrDefault(p=>p.SameActivation(seat,ActorId(1-seat),self,hit)&&(SourceImportedGroundExchange.IsBorrowedFallingReaction(p.Receipt)||SourceImportedGroundExchange.IsBorrowedGroundTrip(p.Receipt)||SourceImportedGroundExchange.IsBorrowedNeutralHold(p.Receipt)));
            if(entry!=null)
                authority=new(self.Identity,entry.Receipt.AttackerState,entry.ActivationSite,entry.ActivationTime,entry.ActivationStarted,entry.Receipt.ReceiverState,entry.Receipt.NeutralHoldNext,entry.Receipt.NeutralHoldEntryFrame.HasValue);
        }
        SourceConditionalHelperContactAuthority? conditionalHelper=null;int? conditionalReceiver=null;
        if(ground is {Recovered:false} helperExchange&&SourceImportedGroundExchange.IsConditionalHelperHold(helperExchange.Receipt)&&
            helperExchange.Receipt.Helper is {} helperBirth)
        {
            if(helperExchange.Receipt.AttackerSeat==seat)
                conditionalHelper=new(helperBirth.NativeId,new(self.Identity,helperExchange.ActivationState,helperExchange.ActivationSite,
                    helperExchange.ActivationTime,helperExchange.ActivationStarted,helperExchange.Receipt.ReceiverState,ConditionalHelper:true));
            if(helperExchange.Receipt.ReceiverSeat==seat&&self.BorrowedStateOwner==peer.Identity&&self.State==helperExchange.Receipt.ReceiverState)
                conditionalReceiver=self.State;
        }
        SourceNeutralHoldAuthority? holdAuthority=null;
        if(ground is {Paid:true,Recovered:false} held&&SourceImportedGroundExchange.IsBorrowedNeutralHold(held.Receipt))
        {
            var issuer=held.Receipt.AttackerSeat==seat?self:peer;var receiver=held.Receipt.ReceiverSeat==seat?self:peer;
            var original=held.Receipt.NeutralHoldEntryFrame is int entryFrame?
                continuity?.Paid.SingleOrDefault(p=>p.Receipt.Frame==entryFrame&&p.Receipt.NeutralHoldNext==held.Receipt.NeutralHoldNext&&
                    !p.Receipt.NeutralHoldEntryFrame.HasValue&&p.Receipt.AttackerOwner==issuer.Identity&&p.Receipt.ReceiverOwner==receiver.Identity):
                SourceImportedPaidContact.From(held,ActorId(held.Receipt.ReceiverSeat));
            if(original!=null&&held.Receipt.NeutralHoldNext is int next&&issuer.Identity==held.Receipt.AttackerOwner&&
                receiver.Identity==held.Receipt.ReceiverOwner&&receiver.BorrowedStateOwner==issuer.Identity&&
                receiver.BorrowedAnimation?.Owner==issuer.Identity&&receiver.State==held.Receipt.ReceiverState&&
                (issuer.State==original.Receipt.AttackerState||issuer.State==next))
                holdAuthority=new(issuer.Identity,receiver.Identity,original.Receipt.AttackerState,original.ActivationSite,held.Receipt.ReceiverState,next,held.Receipt.ReceiverSeat==seat){EntryTarget=original.Receipt.ReceiverState};
        }
        return Facts(seat,self,Opponent(1-seat,peer,ground,continuity)) with{NeutralHoldAuthority=holdAuthority,ConditionalHelperContact=conditionalHelper,ConditionalHelperReceiverState=conditionalReceiver,PalNo=(seat==0?cursor.Left:cursor.Right).Palette??1,Life=Life(seat,ground,continuity),HitPause=Freeze(seat,ground,continuity,self.Frame),Contact=Contact(seat,ground,continuity),Reaction=reaction,
            HitOver=reaction==null||reaction.HitTime<0,BorrowedHitAuthority=authority,
            ReversalTransferAuthority=self.ReversalEntryPending&&continuity?.Reversals?.LastOrDefault() is {} rev&&rev.CounterSeat==seat?rev.Counter:null,OwnState=self.BorrowedStateOwner==null,GroundGuard=guard,PreparedGroundDirection=self.DirectionEntryPending?self.State:null,Subjects=new(Enemies:[subject],NearestEnemies:[subject],ProjectileIds:cursor.Projectiles?.Ids(seat)??[]){Targets=ground is {} g&&g.Receipt.Helper==null&&g.Receipt.ProjectileInstance==null&&g.Receipt.AttackerSeat==seat&&!g.Recovered?[new(g.Receipt.HitDefId,subject)]:[]}};
    }

    private SourceCommandSample Sample(int seat,SourceCommandKeys keys,int facing,SourceImportedGroundExchange? ground,SourceImportedRoundContinuity? continuity,int frame)
    {
        var bank=_programs[seat].Actions;bool paused=Freeze(seat,ground,continuity,frame)>0;
        bool hpbuf=paused&&(bank.Profile.HitPauseInput??throw new InvalidOperationException("Unproved native hitpause command input."));
        return new(keys,facing,hpbuf,false,hpbuf?(bank.UsesMugen1HitPause?1:2):0);
    }

    private static bool NormalThrowOperands(SourceActionEffect hit,bool allowSpecial=false)
    {
        var v=hit.Values;
        int Int(string key,int fallback=0)=>v.TryGetValue(key,out var n)?n.AsInt:fallback;
        string? Text(string key)=>v.GetValueOrDefault(key).Text;
        if(allowSpecial&&(SourceActionBank.IsGroundStrikingCapture(hit)||SourceActionBank.GroundGuardableStateTransferOperands(hit)))return true;
        return (Text("attr")=="S,NT"||allowSpecial&&Text("attr")=="S,ST"&&Text("hitflag")=="M"&&Int("guard.dist",int.MinValue)==0&&Int("hitpausedefender")==0)&&Text("priority.type")=="MISS"&&Int("p1stateno",-1)>=0&&Int("p2stateno",-1)>=0&&
            Int("p2getp1state",1)==1&&Int("numhits",1)==0&&Int("damage")==0&&Int("guarddamage")==0&&
            Int("getpower")==0&&Int("givepower")==0&&Int("hitpauseattacker")==0&&Int("hitpausedefender") is >=0 and <=60&&
            Int("fall")==1&&(Int("fall.recover",1) is 0 or 1)&&(Text("guardflag") is null or "")&&
            (Int("p1facing") is 0 or 1)&&Int("p1getp2facing")==0&&Int("p2facing")==1&&Int("keepstate")==0&&Int("chainid",-1)==-1&&
            !v.Keys.Any(k=>k.StartsWith("snap",StringComparison.Ordinal)||k.StartsWith("mindist",StringComparison.Ordinal)||k.StartsWith("maxdist",StringComparison.Ordinal));
    }
    private static bool ThrowEligible(SourceImportedThrowCapture x,IReadOnlyList<SourceCandidateHitBySlot>? mask)
    {
        var flag=x.Hit.Values.GetValueOrDefault("hitflag").Text??"HLAF";
        string posture=x.ReceiverBefore.Execution.StateType;
        return !flag.Contains('+')&&(posture=="S"&&(flag.Contains('H')||flag.Contains('M'))||posture=="C"&&(flag.Contains('L')||flag.Contains('M')))&&
            mask?.Any(m=>!m.Allows("S",x.Hit.Values["attr"].Text!.Split(',')[1]))!=true;
    }
    private static int NativeThrowFreeze(SourceActionEffect hit,SourceActionBank bank)
        =>Math.Max(1,hit.Values.GetValueOrDefault("hitpausedefender").AsInt+(bank.UsesMugen1HitPause?1:0))-1;
    private static int NativeThrowIssuerFreeze(SourceActionEffect hit,SourceActionBank bank)
        =>SourceActionBank.GroundGuardableStateTransferOperands(hit)?Math.Max(1,hit.Values.GetValueOrDefault("hitpauseattacker").AsInt+(bank.UsesMugen1HitPause?1:0))-1:0;
    private static bool SimpleThrowCounter(SourceActionCursor a,SourceActionBank bank,SourceActionEffect hit)
        =>a.Execution.MoveType=="A"&&a.Execution.StateType is "S" or "C"&&a.Y==0&&a.InheritedHit==null&&a.ActiveReversal==null&&
            a.HitCounts is {Hits:0,Guards:0,UniqueHits:0}&&a.CurrentHit is {Fault:SourceHitDefFault.None}&&bank.OwnsRootHit(hit)&&
            SourceActionBank.RoundStrikeAttribute(hit.Values.GetValueOrDefault("attr").Text,true)&&
            hit.Values.GetValueOrDefault("priority.type").Text is null or "HIT"&&
            !hit.Values.Keys.Any(k=>k is "p1stateno" or "p2stateno" or "unhittabletime" or "unhittabletime.2");
    private bool BoundThrow(SourceImportedThrowCapture x,SourceActionCursor left,SourceActionCursor right,
        IReadOnlyList<SourceCandidateHitBySlot>? leftMask,IReadOnlyList<SourceCandidateHitBySlot>? rightMask)
    {
        if(x.Counted is {} counted)
        {
            if(!x.Valid)return false;
            var issuer=_programs[x.AttackerSeat].Actions;var victim=_programs[1-x.AttackerSeat].Actions;
            var strikeOwner=x.AttackerBefore;var strikeVictim=x.ReceiverBefore;var receipt=counted.Initial.Receipt;
            if(issuer.Identity!=strikeOwner.Identity||victim.Identity!=strikeVictim.Identity||receipt.AttackerArchive!=issuer.Archive||receipt.ReceiverArchive!=victim.Archive||
                issuer.CountedStrikeCapturePlan(strikeOwner.State,counted.Initial.ActivationSite,receipt.HitDefId)!=counted.Plan||
                !issuer.OwnsRootHit(x.Hit)||!issuer.OwnsHistoricalGroundHitDef(strikeOwner.State,counted.Initial.ActivationSite,counted.Initial.ActivationTime,receipt.AttackerTime,true))return false;
            try{issuer.ValidateCursor(strikeOwner);victim.ValidateCursor(strikeVictim);}catch(ArgumentException){return false;}
            return JsonSerializer.SerializeToUtf8Bytes(strikeOwner).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(x.AttackerSeat==0?left:right))&&
                JsonSerializer.SerializeToUtf8Bytes(strikeVictim).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(x.AttackerSeat==0?right:left));
        }
        if(!x.Valid||x.Delayed==null&&!NormalThrowOperands(x.Hit,allowSpecial:true)||!ThrowEligible(x,x.AttackerSeat==0?rightMask:leftMask))return false;
        var ab=_programs[x.AttackerSeat].Actions;var db=_programs[1-x.AttackerSeat].Actions;
        if(x.ReceiverInitialFreeze!=NativeThrowFreeze(x.Hit,ab)||x.AttackerInitialFreeze!=NativeThrowIssuerFreeze(x.Hit,ab))return false;
        var a=x.AttackerBefore;var b=x.ReceiverBefore;
        if(a.Identity!=ab.Identity||b.Identity!=db.Identity||!ab.OwnsRootHit(x.Hit))return false;
        try
        {
            ab.ValidateCursor(a);db.ValidateCursor(b);
            if(ab.AdvanceProjectileAir(a.Animation,x.AttackClock)!=a.AirTime||
                db.AdvanceProjectileAir(b.Animation,x.HurtClock)!=b.AirTime)return false;
            var ap=ab.ReadAir(a.Animation,x.AttackClock,x.AttackElement).Pose;
            var bp=db.ReadAir(b.Animation,x.HurtClock,x.HurtElement).Pose;
            var attacks=ab.CollisionLayers(ap.Frame,ab.PlayerBox("S")).HitAttackBoxes(x.Hit);
            var hurts=db.CollisionLayers(bp.Frame,db.PlayerBox(b.Execution.StateType)).HitHurtBoxes(x.Hit);
            if(x.AttackIndex>=attacks.Count||x.HurtIndex>=hurts.Count||World(attacks[x.AttackIndex],a)!=x.Attack||
                World(hurts[x.HurtIndex],b)!=x.Hurt||!Touches(x.Attack,x.Hurt))return false;
            if(b.Execution.MoveType=="A"&&b.ActiveHit is {} counter)
            {
                if(!SimpleThrowCounter(b,db,counter))return false;
                int priority=counter.Values.TryGetValue("priority",out var p)?p.AsInt:4;
                int throwPriority=x.Hit.Values.TryGetValue("priority",out var tp)?tp.AsInt:4;
                string attr=counter.Values["attr"].Text!.Split(',')[1];
                string flag=counter.Values.GetValueOrDefault("hitflag").Text??"HLAF";
                bool eligible=(flag.Contains('H')||flag.Contains('M'))&&!flag.Contains('+')&&
                    (x.AttackerSeat==0?leftMask:rightMask)?.Any(m=>!m.Allows(b.Execution.StateType,attr))!=true;
                var counters=db.CollisionLayers(bp.Frame,db.PlayerBox(b.Execution.StateType)).HitAttackBoxes(counter);
                var targetHurt=ab.CollisionLayers(ap.Frame,ab.PlayerBox("S")).HitHurtBoxes(counter);
                // A MISS throw loses to a qualified equal/higher priority ordinary HIT.
                if(eligible&&priority>=throwPriority&&counters.Any(box=>targetHurt.Any(h=>Touches(World(box,b),World(h,a)))))return false;
            }
            SourceActionCursor pa,pb;
            if(x.Delayed is {} delayed)
            {
                var g=delayed.Initial;var r=g.Receipt;
                if(ab.DelayedCarryPlan(a.State,r.HitDefId)!=delayed.Plan||r.AttackerArchive!=ab.Archive||r.ReceiverArchive!=db.Archive||
                    r.ReceiverX!=b.X||r.ReceiverY!=b.Y||r.ReceiverFacing!=b.Facing||r.AttackerPowerBefore!=a.Power||r.ReceiverPowerBefore!=b.Power||
                    r.Damage!=0||r.ReceiverLifeAfter<=0||r.ReceiverLifeBefore>db.Profile.Life||g.Reaction.FallFacts!=r.FallFacts||
                    (r.ReceiverLifeAfter!=r.ReceiverLifeBefore)||a.HitCounts is not {} counts)return false;
                pa=a with{HitCounts=counts with{Hits=checked(counts.Hits+1),UniqueHits=checked(counts.UniqueHits+1)},Juggle=r.Juggle?.Falling==true?0:a.Juggle};
                pb=db.PrepareGroundReception(b,5000);
            }
            else {pa=ab.PrepareThrowEntry(a,ab,x.Hit,false);pb=db.PrepareThrowEntry(b,ab,x.Hit,true);}
            return JsonSerializer.SerializeToUtf8Bytes(pa).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(x.AttackerSeat==0?left:right))&&
                JsonSerializer.SerializeToUtf8Bytes(pb).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(x.AttackerSeat==0?right:left));
        }
        catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return false;}
    }
    private bool CanExtendNativeReleasedThrowRecovery(SourceImportedRoundCursor cursor,SourceImportedThrowCapture capture)
    {
        if(capture.Timeline is not {Released:true} timeline||timeline.Inputs.Count>=SourceImportedThrowTimeline.ReleasedRecoveryInputLimit||
            cursor.Pause!=null||cursor.SuperPause!=null||cursor.WinnerSeat!=null)return false;
        int issuer=capture.AttackerSeat,receiver=1-issuer;
        var a=issuer==0?cursor.Left.Action:cursor.Right.Action;var b=receiver==0?cursor.Left.Action:cursor.Right.Action;
        if(a.State!=0||!a.Control||a.Execution.MoveType!="I"||a.ActiveHit!=null||a.BorrowedStateOwner!=null||
            b.BorrowedStateOwner!=null||b.BorrowedAnimation!=null||b.Control||b.ActiveHit!=null||b.Y!=0||b.VelocityY!=0||
            b.Execution.StateType!="L"||_programs[receiver].Actions.Profile.LieDownTime is not int authoredDown||authoredDown is <1 or >128)
            return false;
        // Extend only the already-released, native own lying/get-up tail. The
        // capture and payment proof remains bounded by the original limit.
        return timeline.Inputs.Count<Math.Min(SourceImportedThrowTimeline.ReleasedRecoveryInputLimit,
                    SourceImportedThrowTimeline.CaptureInputLimit+authoredDown+48)&&
            (b.State==5110&&b.Execution.MoveType=="H"&&b.Time<=authoredDown+16&&timeline.DownTicks<=authoredDown+16||
             b.State==5120&&b.Execution.MoveType=="I"&&b.Time<=64);
    }

    private SourceImportedRoundStep AdvanceThrowFrame(SourceImportedRoundCursor before,SourceImportedRoundInput input)
    {
        SourceImportedRoundStep Stop(string why,SourceImportedRoundStatus status=SourceImportedRoundStatus.ContactPending)=>new(status,before,[],why);
        var capture=before.ThrowCapture!;
        if(capture.Counted!=null)return AdvanceCountedStrikeFrame(before,input);
        if(capture.Delayed!=null)return AdvanceDelayedCarryFrame(before,input);
        if(capture.Timeline?.Inputs.Count>=SourceImportedThrowTimeline.CaptureInputLimit&&!CanExtendNativeReleasedThrowRecovery(before,capture))
            return Stop("Bounded throw timeline budget reached.");
        int issuer=capture.AttackerSeat,receiver=1-issuer;
        var roots=new[]{before.Left,before.Right};
        var c=before.Continuity!;
        int hitId=capture.Hit.Values.GetValueOrDefault("id").AsInt;
        var hit=capture.Hit.Values;
        int Int(string key,int fallback=0)=>hit.TryGetValue(key,out var v)?v.AsInt:fallback;
        float Real(string key,float fallback)=>hit.TryGetValue(key,out var v)?v.AsFloat:fallback;
        bool asymmetric=SourceActionBank.GroundGuardableStateTransferOperands(capture.Hit);
        bool striking=SourceActionBank.IsGroundStrikingCapture(capture.Hit)||asymmetric;
        if(Int("fall")!=(striking?0:1)||Int("fall.damage")!=0||_programs[receiver].Actions.Profile.LieDownTime is not int downTime)
            return Stop("Unlinked native throw fall operands.");
        var fall=new SourceActionFallFacts(Int("fall.recover",1)!=0,Int("fall.recovertime",4),(capture.Timeline?.Inputs.Count??0)-(capture.Timeline?.ScriptedFreezeTicks??0),
            Math.Max(0,downTime-(capture.Timeline?.DownTicks??0)),hit.ContainsKey("fall.xvelocity")?Real("fall.xvelocity",0):null,Real("fall.yvelocity",-4.5f));
        int receiverFreeze=capture.ReceiverFreeze(input.Frame);
        int attackerFreeze=capture.AttackerFreeze(input.Frame);
        int activeElapsed=Math.Max(0,(capture.Timeline?.Inputs.Count??0)-(capture.Timeline?.ScriptedFreezeTicks??0)-capture.ReceiverInitialFreeze);
        int nativeHitTime=striking?Math.Max(-1,Int("ground.hittime")+1-activeElapsed):-1;
        var reaction=striking?
            new SourceActionReactionFacts(receiverFreeze,nativeHitTime,Int("ground.slidetime"),Int("ground.hittime"),0,0,1,
                Real("ground.velocity",0)*-capture.AttackerBefore.Facing,Real("ground.velocity.2",0),0,Real("yaccel",.35f),false,false)
                {AirType=0,FallFacts=fall,NonFallingCapture=true}:
            new SourceActionReactionFacts(receiverFreeze,-1,0,0,0,4,1,0,0,0,.35f,false,true){AirType=1,FallFacts=fall};
        SourceLiveRouteActor Root(int seat)
        {
            var a=Actor(seat,roots[seat],before.Pair.Explods,null,before.Guard?.At(seat),c,before.Projectiles);
            return seat==issuer?a with{Root=a.Root with{ContactFreeze=attackerFreeze},Body=a.Body with{HitPauseLastControllerIndex=attackerFreeze>0?-1:null},TargetHitIds=[hitId],SingleTargetNativeId=ActorId(receiver)}:
                a with{Root=a.Root with{ContactFreeze=receiverFreeze},Body=a.Body with{GetHitTime=nativeHitTime,HitShakeOver=receiverFreeze==0?1:0,HitOver=nativeHitTime<0,
                    HitPauseLastControllerIndex=receiverFreeze>0?-1:null,GetHitVariables=a.Body.GetHitVariables! with{HitShakeTime=receiverFreeze,
                        HitCount=striking?1:a.Body.GetHitVariables!.HitCount,AnimType=striking?reaction.AnimType:a.Body.GetHitVariables!.AnimType,
                        SlideTime=striking?reaction.SlideTime:a.Body.GetHitVariables!.SlideTime}}};
        }
        SourceActionFacts Host(int seat)
        {
            var own=roots[seat].Action;
            var f=LiveFacts(seat,before,new(before.Guard!.At(seat).InGuardDistance,Back(seat==0?input.Left:input.Right,own.Facing))) with{
                AirAwareGroundGuard=true,ThrowAuthority=new(capture.AttackerBefore.Identity,capture.ReceiverBefore.Identity,input.Frame,own.State,seat==receiver){AsymmetricIssuer=asymmetric&&seat==issuer}};
            if(seat==receiver)f=f with{Reaction=reaction,HitOver=nativeHitTime<0,HitPause=receiverFreeze};
            else if(asymmetric)f=f with{HitPause=attackerFreeze,Contact=c.Contact(seat)};
            if(seat==issuer&&f.Subjects is {} subjects&&subjects.Enemies is {Count:1} enemies)
                f=f with{Subjects=subjects with{Targets=[new(hitId,enemies[0])] }};
            return f;
        }
        SourceCommandSample ThrowSample(int seat,SourceCommandKeys keys)
        {
            var bank=_programs[seat].Actions;
            bool hpbuf=(seat==receiver?receiverFreeze:attackerFreeze)>0&&(bank.Profile.HitPauseInput??throw new InvalidOperationException("Unproved throw hitpause command input."));
            return new(keys,roots[seat].Action.Facing,hpbuf,false,hpbuf?(bank.UsesMugen1HitPause?1:2):0);
        }
        bool PauseDomain(SourceUnifiedRootPairCursor pair,SourceImportedThrowTimeline timeline)
        {
            var attacker=issuer==0?pair.Left.Action:pair.Right.Action;
            var victim=receiver==0?pair.Left.Action:pair.Right.Action;
            return capture.Hit.Values.GetValueOrDefault("attr").Text=="S,ST"&&timeline.Released&&receiverFreeze==0&&
                victim.BorrowedStateOwner==attacker.Identity&&victim.Execution.MoveType=="H"&&victim.Execution.StateType=="A"&&
                !victim.Control&&victim.Time>0&&!victim.ThrowEntryPending&&attacker.ActiveHit==null&&victim.ActiveHit==null&&
                attacker.ActiveReversal==null&&victim.ActiveReversal==null&&pair.Helpers is {} helpers&&
                helpers.Instances.All(h=>h.Cursor.Time>0&&h.PendingOverrideInstance==null&&h.Cursor.ActiveHit==null&&h.Cursor.ActiveReversal==null&&h.Cursor.BorrowedStateOwner==null)&&
                before.Projectiles?.Instances.Count is null or 0&&pair.Explods.ExternalFightFx is null or {Count:0};
        }
        bool BoundPause(SourceImportedScriptPause active,SourceUnifiedRootPairCursor pair,SourceImportedThrowTimeline timeline)
        {
            var victim=receiver==0?pair.Left.Action:pair.Right.Action;
            return PauseDomain(pair,timeline)&&active.OwnerSeat==receiver&&active.Request.NativeActorId==ActorId(receiver)&&
                active.Request.Duration==2&&active.Request.Positive is {} origin&&origin.Effect.State==victim.State&&
                origin.Effect.Time==victim.Time-1&&_programs[issuer].OwnsPause(active.Request);
        }
        if(before.Pause is {} activePause)
        {
            if(capture.Timeline is not {} previousTimeline||!BoundPause(activePause,before.Pair,previousTimeline))
                return Stop("Unbound captured recipient scripted Pause.");
            try
            {
                SourceUnifiedRootCursor Frozen(int seat)
                {
                    var root=roots[seat];
                    var command=_programs[seat].Commands.Step(root.Commands,ThrowSample(seat,seat==0?input.Left:input.Right));
                    var action=root.Action with{Frame=checked(root.Action.Frame+1)};
                    _programs[seat].Actions.ValidateCursor(action,seat==receiver?_programs[issuer].Actions:null);
                    return root with{Commands=command,Action=action};
                }
                var fl=Frozen(0);var fr=Frozen(1);
                var leftActor=Root(0);var rightActor=Root(1);
                var helperTransaction=new SourceRootHelperTransaction(before.Pair.Helpers!,leftActor,rightActor,_programs[0],_programs[1],
                    ThrowSample(0,input.Left),ThrowSample(1,input.Right),true);
                helperTransaction.BindRootCommands(_programs[0].Commands.ActiveNames(fl.Commands).ToArray(),_programs[1].Commands.ActiveNames(fr.Commands).ToArray());
                var (left,right,helpers,rng,steps,staged)=helperTransaction.Advance(fl,fr,Host(0),Host(1),before.Pair.Random,
                    before.Pair.Explods,false,scriptedPause:true);
                if(helpers==null||helpers.NextInstanceId!=before.Pair.Helpers!.NextInstanceId||staged.NextInstanceId!=before.Pair.Explods.NextInstanceId||
                    staged.ExternalFightFx is {Count:>0}||steps.Any(h=>h.Action.After.ActiveHit!=null||h.Action.After.ActiveReversal!=null))
                    return Stop("Unlinked captured Pause helper birth, effect or contact.");
                var visuals=SourceRootExplodClock.Advance(staged,input.Frame,leftActor,rightActor,left.Action,right.Action,
                    SourceObjectPause.Scripted,true,helpers);
                var frozen=before with{Pair=before.Pair with{Left=left,Right=right,Explods=visuals,Helpers=helpers,Random=rng,
                    HelperNoBarDisplay=helpers.Instances.Any(h=>h.Presentation.HasFlag(SourceCandidateHelperPresentation.NoBarDisplay))},
                    ThrowCapture=capture with{Timeline=previousTimeline with{Inputs=previousTimeline.Inputs.Append(input).ToArray(),ScriptedFreezeTicks=checked(previousTimeline.ScriptedFreezeTicks+1)}},
                    Guard=before.Guard is {} guard?new(guard.Left with{InGuardDistance=SourceImportedGuardPair.Near(right.Action,left.Action,true)||SourceImportedGuardPair.HelperNear(before.Pair with{Left=left,Right=right,Helpers=helpers},0,left.Action,true)},
                        guard.Right with{InGuardDistance=SourceImportedGuardPair.Near(left.Action,right.Action,true)||SourceImportedGuardPair.HelperNear(before.Pair with{Left=left,Right=right,Helpers=helpers},1,right.Action,true)}):null,
                    Meters=before.Meters is {} meters?meters with{Frame=left.Action.Frame}:null,
                    Pause=activePause.Remaining==1?null:activePause with{Remaining=activePause.Remaining-1}};
                frozen.Validate();
                if(frozen.Meters==null)RememberThrowFrame(frozen);
                return new(SourceImportedRoundStatus.Advanced,frozen,[]);
            }
            catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return Stop(e.Message);}
        }
        SourceUnifiedRootPairStep step;
        try
        {
            step=_pair.Step(before.Pair,Root(0),Root(1),ThrowSample(0,input.Left),ThrowSample(1,input.Right),Host(0),Host(1),admitGroundReaction:true,admitScriptedPause:true);
        }
        catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return Stop(e.Message);}
        if(step.Status!=SourceUnifiedRootStatus.Advanced)
            return Stop($"throw seat {step.RefusedSeat}, {step.RefusedPhase}:{step.RefusedLine}: {step.Reason}",SourceImportedRoundStatus.SourceRefused);
        var a=issuer==0?step.After.Left.Action:step.After.Right.Action;
        var b=issuer==0?step.After.Right.Action:step.After.Left.Action;
        var attack=issuer==0?step.Left!.Positive!:step.Right!.Positive!;
        var defense=issuer==0?step.Right!.Positive!:step.Left!.Positive!;
        var effects=attack.Effects.Where(e=>e.Kind=="targetbind").ToArray();
        var bindTo=attack.Effects.Where(e=>e.Kind=="bindtotarget").ToArray();
        // This source's neutral attack ends one tick before the borrowed
        // recipient's longer AIR reaches its own SelfState. Keep that real
        // borrowed recovery, without inventing another hit or a forced exit.
        bool neutralIssuerRelease=asymmetric&&effects.Length==0&&bindTo.Length==0&&
            a.State==0&&a.Control&&a.Execution.MoveType=="I"&&a.ActiveHit==null&&
            b.State==capture.ReceiverState&&b.BorrowedStateOwner==a.Identity&&b.Execution.MoveType=="H"&&!b.Control&&b.Y==0&&
            attack.Transfers.Any(t=>t.From==capture.AttackerState&&t.To==0);
        bool released=capture.Timeline?.Released==true||neutralIssuerRelease||effects.Length==0&&(b.VelocityY!=0||
            b.State!=capture.ReceiverState&&defense.Transfers.Any(t=>t.To==b.State));
        if((!released&&(a.State!=capture.AttackerState||b.State!=capture.ReceiverState||a.Execution.MoveType!="A"||b.Execution.MoveType!="H"||
            b.BorrowedStateOwner!=a.Identity||(!b.ThrowEntryPending&&b.BorrowedAnimation?.Owner!=a.Identity)||a.Control||b.Control))||
            released&&(a.Execution.MoveType is not ("A" or "I")||b.BorrowedStateOwner==null&&b.State is not (5100 or 5101 or 5110 or 5120 or 0))||
            a.ActiveHit!=null&&(released||a.ActiveHit.Values.GetValueOrDefault("attr").Text!="S,NA"||!_programs[issuer].Actions.OwnsRootHit(a.ActiveHit)||
                (a.ActiveHit.Values.TryGetValue("p1stateno",out var p1Target)&&p1Target.AsInt>=0)||
                (a.ActiveHit.Values.TryGetValue("p2stateno",out var p2Target)&&p2Target.AsInt>=0))||b.ActiveHit!=null||attack.Destroyed||defense.Destroyed||
            effects.Length+bindTo.Length>1||step.HelperSteps?.Any(h=>h.Action.After.ActiveHit!=null||h.Action.After.ActiveReversal!=null)==true||
            attack.Effects.Any(e=>e.Kind is "projectile" or "pause")||defense.Effects.Any(e=>e.Kind is "projectile")||step.Left!.Negative?.Pause!=null||step.Right!.Negative?.Pause!=null)
            return Stop($"Unlinked throw release, secondary activation or scripted pause: issuer={a.State}/{a.Time}/{a.Execution.MoveType}/{a.Control}, receiver={b.State}/{b.Time}/{b.Execution.MoveType}/{b.Control}, borrowed={b.BorrowedStateOwner!=null}, released={released}, binds={effects.Length}/{bindTo.Length}, hits={a.ActiveHit!=null}/{b.ActiveHit!=null}, transfers={string.Join(',',defense.Transfers.Select(t=>t.To))}.");
        if(bindTo.Length==1)
        {
            var oldTarget=roots[receiver].Action;var v=bindTo[0].Values;
            if(!asymmetric||a.X!=oldTarget.X+oldTarget.Facing*v["x"].AsFloat||a.Y!=oldTarget.Y+v["y"].AsFloat||
                b.X!=oldTarget.X||b.Y!=oldTarget.Y||a.VelocityX!=0||a.VelocityY!=0||b.VelocityX!=0||b.VelocityY!=0)
                return Stop("Unproved ordered native BindToTarget result.");
        }
        if(effects.Length==1)
        {
            var v=effects[0].Values;
            if(b.X!=a.X+a.Facing*v["x"].AsFloat||b.Y!=a.Y+v["y"].AsFloat||
                b.VelocityX!=a.VelocityX*a.Facing*b.Facing||b.VelocityY!=a.VelocityY)
                return Stop("Unproved ordered native TargetBind result.");
        }

        if(!InStage(World(_programs[issuer].Actions.PlayerBox(a.Execution.StateType,a.Width),a))||
            b.Y>0&&(!released||(b.State!=5101&&b.VelocityY<=0)||b.Y>Math.Abs(b.VelocityY)+(b.State==5101?Math.Max(_programs[receiver].Actions.DownBounceOffsetY,_programs[receiver].Actions.DownBounceGroundLevel):0)||b.Execution.MoveType!="H"))
            return Stop($"Unlinked captured throw stage or floor: issuer {a.State}@{a.X},{a.Y}; receiver {b.State}@{b.X},{b.Y},vy={b.VelocityY}.");
        var timeline=new SourceImportedThrowTimeline(capture.Timeline?.EntryCheckpoint??SourceImportedRoundCheckpoint.CaptureProofEntry(before),
            (capture.Timeline?.Inputs??[]).Append(input).ToArray(),effects.SingleOrDefault()??bindTo.SingleOrDefault()){LastTargetState=attack.Effects.SingleOrDefault(e=>e.Kind=="targetstate"),Released=released,DownTicks=(capture.Timeline?.DownTicks??0)+(b.State==5110?1:0),ScriptedFreezeTicks=capture.Timeline?.ScriptedFreezeTicks??0};
        var next=step.After;
        SourceImportedScriptPause? requestedPause=null;
        var pauses=defense.Effects.Where(e=>e.Kind=="pause").ToArray();
        if(pauses.Length!=0)
        {
            if(pauses.Length!=1||!SourceScriptPauseRequest.TryPositiveDuration(pauses[0],out int duration)||step.ThrowPayment!=null)
                return Stop("Unlinked captured recipient scripted Pause operands.");
            var request=new SourceScriptPauseRequest(0,pauses[0].Line,ActorId(receiver),duration)
                {Positive=new(input.Frame,_programs[issuer].Actions.Identity,pauses[0])};
            requestedPause=new(input.Frame,receiver,request,duration);
            if(!BoundPause(requestedPause,next,timeline))return Stop($"Unbound captured recipient scripted Pause request: released={timeline.Released}, freeze={receiverFreeze}, receiver={b.State}/{b.Time}/{b.Execution.StateType}/{b.Execution.MoveType}, borrowed={b.BorrowedStateOwner==a.Identity}, ctrl={b.Control}, pending={b.ThrowEntryPending}, hit={a.ActiveHit!=null}/{b.ActiveHit!=null}, reversal={a.ActiveReversal!=null}/{b.ActiveReversal!=null}, helpers={next.Helpers?.Instances.Count}, projectiles={before.Projectiles?.Instances.Count}, fx={next.Explods.ExternalFightFx?.Count}, duration={duration}, effect={pauses[0].State}/{pauses[0].Time}, source={_programs[issuer].OwnsPause(request)}.");
        }
        SourceImportedGuardSeat Guard(int seat)
        {
            var own=seat==0?next.Left.Action:next.Right.Action;var peer=seat==0?next.Right.Action:next.Left.Action;
            return new(SourceImportedGuardPair.Near(peer,own,true)||before.Projectiles?.Near(seat,own)==true||
                SourceImportedGuardPair.HelperNear(next,seat,own,true),false,Back(seat==0?input.Left:input.Right,own.Facing));
        }
        IReadOnlyList<SourceCandidateHitBySlot>? Mask(int seat)
        {
            var root=seat==0?step.Left!:step.Right!;
            var effects=(root.Negative?.HitByWrites??[]).Concat(root.Selection?.HitByWrites??[]).Concat(root.Positive!.Effects);
            return SourceCandidateHitBySlot.Advance(seat==0?before.LeftHitBy:before.RightHitBy,effects,(seat==receiver?receiverFreeze:attackerFreeze)>0);
        }
        if(a.ActiveHit is {} strike)
        {
            try
            {
                var attacks=attack.Local.HitAttackBoxes(strike);
                var hurts=defense.Local.HitHurtBoxes(strike);
                for(int i=0;i<attacks.Count;i++)for(int j=0;j<hurts.Count;j++)
                {
                    var ab=World(attacks[i],a);var db=World(hurts[j],b);
                    if(!Touches(ab,db))continue;
                    var contact=new SourceImportedContact(input.Frame,issuer,receiver,a.Identity,b.Identity,a.State,
                        attack.Display.Element,defense.Display.Element,i,j,ab,db,strike,a.HitState.ReceiverState,Mask(receiver));
                    var ar=issuer==0?next.Left:next.Right;var dr=receiver==0?next.Left:next.Right;
                    var decision=SourceImportedContactResolver.Resolve(contact,ar,dr,_programs[issuer].Actions,_programs[receiver].Actions,
                        receiver==0?input.Left:input.Right,false,c.Life(receiver),true,false,true,metered:before.Meters!=null,captured:capture);
                    if(decision.Kind==SourceImportedContactKind.Miss)continue;
                    if(decision is not {Kind:SourceImportedContactKind.Hit,Receipt:{} receipt}||receipt.ReceiverState!=5020||
                        receipt.ReceiverStateOwnerSeat!=receiver||receipt.ReceiverFacing!=b.Facing||!receipt.Fall||receipt.Juggle==null||
                        receipt.XAcceleration!=0||step.ThrowPayment!=null)
                        return Stop(decision.Reason??"Unlinked captured strike receipt.");
                    var hitCounts=a.HitCounts??throw new InvalidOperationException("Missing captured attacker hit counts.");
                    var prepared=_programs[receiver].Actions.PrepareGroundReception(b,5020,true,capturedIssuer:_programs[issuer].Actions);
                    ar=ar with{Action=a with{HitCounts=hitCounts with{Hits=checked(hitCounts.Hits+1),UniqueHits=checked(hitCounts.UniqueHits+1)},Juggle=receipt.Juggle.Falling?0:a.Juggle}};
                    dr=dr with{Action=prepared};
                    next=next with{Left=issuer==0?ar:dr,Right=issuer==0?dr:ar};
                    var ground=new SourceImportedGroundExchange(receipt,new(receipt.ReceiverShake,receipt.HitTime,receipt.SlideTime,receipt.ControlTime,
                        receipt.Damage,receipt.AnimType,receipt.GroundType,receipt.XVelocity,receipt.YVelocity,receipt.XAcceleration,receipt.YAcceleration,
                        false,receipt.Fall){AirType=receipt.AirType,FallFacts=receipt.FallFacts},receipt.AttackerFreeze,1,strike.State,strike.Site,strike.Time,a.Execution.StartedFrame,false,false)
                        {CornerPush=NewCornerPush(contact,a,false,true)};
                    timeline=timeline with{Released=true,Strike=SourceImportedPaidContact.From(ground,ActorId(receiver))};
                    var history=c.WithContact(issuer,new(1,0,0)).WithCompletedThrow(timeline);
                    var transferred=before with{Pair=next,Guard=new(Guard(0),Guard(1)),LeftHitBy=Mask(0),RightHitBy=Mask(1),
                        Ground=ground,ThrowCapture=null,Continuity=history,Meters=null};
                    try{transferred.Validate();}catch(ArgumentException e){return Stop(e.Message);}
                    if(before.Meters==null)RememberMixedHistory(history);
                    return new(SourceImportedRoundStatus.Advanced,transferred,[contact]){Decisions=[decision],ReactionVisuals=Visuals()};
                }
            }
            catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException)
            {return Stop(e.Message);}
        }
        if(released)
        {
            b=b with{X=ClampGround(b,b.X)};
            next=receiver==0?next with{Left=next.Left with{Action=b}}:next with{Right=next.Right with{Action=b}};
        }
        bool complete=released&&a.State==0&&b.State==0&&a.Control&&b.Control&&b.BorrowedStateOwner==null&&b.BorrowedAnimation==null;
        var ledger=step.ThrowPayment is {} payment?c.PayThrow(payment):c;
        if(asymmetric&&released)ledger=ledger.WithContact(issuer,attack.Contact);
        if(complete){try{ledger=ledger.WithCompletedThrow(timeline);}catch(ArgumentException e){return Stop(e.Message);}}
        var after=before with{Pair=next,Guard=new(Guard(0),Guard(1)),LeftHitBy=Mask(0),RightHitBy=Mask(1),
            ThrowCapture=complete?null:capture with{Timeline=timeline},Continuity=ledger,Meters=null,Pause=requestedPause};
        try{after.Validate();}
        catch(ArgumentException e){return Stop(e.Message);}
        if(complete&&before.Meters==null)RememberMixedHistory(ledger);
        if(after.ThrowCapture!=null&&before.Meters==null)RememberThrowFrame(after);
        return new(SourceImportedRoundStatus.Advanced,after,[]){ReactionVisuals=Visuals()};
        IReadOnlyList<SourceImportedReactionVisual>? Visuals()
        {
            var visuals=new[]{step.Left!.Positive!,step.Right!.Positive!}.SelectMany((act,seat)=>act.Effects
                .Where(e=>e.Kind is "envcolor" or "envshake" or "fallenvshake" or "groundimpactfx" or "gamemakeanim" or "palfx" or "recoveryimpactfx" or "fightfxexplod")
                .Select(e=>new SourceImportedReactionVisual(seat,e){SourceOwner=seat==issuer?a.Identity:roots[receiver].Action.BorrowedStateOwner is {} sourceOwner&&e.State==roots[receiver].Action.State?sourceOwner:b.BorrowedStateOwner??b.Identity})).ToArray();
            return visuals.Length==0?null:visuals;
        }
    }
    private void RememberThrowFrame(SourceImportedRoundCursor cursor)
    {
        lock(_verifiedThrowFrames)
        {
            var bytes=SourceImportedRoundCheckpoint.Capture(cursor);
            if(!_verifiedThrowFrames.Any(x=>x.AsSpan().SequenceEqual(bytes)))_verifiedThrowFrames.Add(bytes);
            if(_verifiedThrowFrames.Count>4)_verifiedThrowFrames.RemoveAt(0);
        }
    }
    private SourceImportedRoundStep ReplayThrowFrame(SourceImportedRoundCursor before,SourceImportedRoundInput input)
    {
        // The paired throw timeline starts with no common status lock; raw and effective
        // keys are identical until the captured source transaction is complete.
        if(before.Meters is {} meters&&(meters.Left.InputLocked||meters.Right.InputLocked||
            !meters.Left.Bound(_programs[0].Actions.Profile)||!meters.Right.Bound(_programs[1].Actions.Profile)))
            return new(SourceImportedRoundStatus.ContactPending,before,[],"Unlinked metered capture timeline.");
        var result=AdvanceThrowFrame(before,input);
        return before.Meters is {} m?FinishMeteredStep(before,input,m,result):result;
    }
    private static bool BoundCountedEntry(SourceImportedRoundCursor cursor)
    {
        if(cursor.ThrowCapture is not {Counted:{} counted,Timeline:null})return true;
        try
        {
            // Revalidate the exact pre-adoption paid ground cursor, including
            // reaction clocks, actor ownership, meter and ledger consistency.
            (cursor with{Ground=counted.Initial,ThrowCapture=null}).Validate();
            return true;
        }
        catch(ArgumentException){return false;}
    }

    private bool BoundThrowTimeline(SourceImportedRoundCursor cursor)
    {
        var capture=cursor.ThrowCapture!;
        var wire=SourceImportedRoundCheckpoint.Capture(cursor);
        lock(_verifiedThrowFrames)if(_verifiedThrowFrames.Any(x=>x.AsSpan().SequenceEqual(wire)))return true;
        var ledger=cursor.Continuity!;
        if(capture.Timeline is not {} timeline)
            return BoundCountedEntry(cursor)&&BoundThrow(capture,cursor.Left.Action,cursor.Right.Action,cursor.LeftHitBy,cursor.RightHitBy);
        try
        {
            var replay=SourceImportedRoundCheckpoint.RestoreProofEntry(timeline.EntryCheckpoint,ledger.GuardPointHistory,ledger.TradeHistory,ledger.CompletedThrows);
            if(replay.ThrowCapture is not {Timeline:null} start||start.Frame!=capture.Frame||!BoundCountedEntry(replay)||
                !BoundThrow(start,replay.Left.Action,replay.Right.Action,replay.LeftHitBy,replay.RightHitBy)||
                !ThrowEntryBound(replay,ledger,ledger.AllProofCount,start.Frame))return false;
            foreach(var input in timeline.Inputs)
            {
                var step=ReplayThrowFrame(replay,input);
                if(step.Status!=SourceImportedRoundStatus.Advanced)return false;
                replay=step.After;
            }
            return SourceImportedRoundCheckpoint.Capture(replay).SequenceEqual(wire);
        }
        catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return false;}
    }
    private static bool ThrowEntryBound(SourceImportedRoundCursor entry,SourceImportedRoundContinuity ledger,int count,int frame)
        =>entry.Continuity is {} c&&c.AllProofCount==count&&c.Reversals==null&&
            c.Paid.SequenceEqual(ledger.Paid.Where(p=>p.Receipt.Frame<frame))&&
            SameThrowPayments(c.ThrowPayments??[],(ledger.ThrowPayments??[]).Where(p=>p.Frame<frame));
    private static bool SameThrowPayments(IEnumerable<SourceThrowLifePayment> left,IEnumerable<SourceThrowLifePayment> right)
        =>JsonSerializer.SerializeToUtf8Bytes(left.ToArray()).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(right.ToArray()));
    private bool ReplayCompletedThrow(SourceImportedRoundCursor replay,SourceImportedRoundContinuity ledger,SourceImportedThrowTimeline timeline,int count)
    {
        if(replay.ThrowCapture is not {Timeline:null} start||!timeline.Valid(start.Frame,timeline.EndFrame+1)||!BoundCountedEntry(replay)||
            !BoundThrow(start,replay.Left.Action,replay.Right.Action,replay.LeftHitBy,replay.RightHitBy)||
            !ThrowEntryBound(replay,ledger,count,start.Frame))return false;
        foreach(var input in timeline.Inputs)
        {
            if(replay.ThrowCapture==null)return false;
            var step=ReplayThrowFrame(replay,input);
            if(step.Status!=SourceImportedRoundStatus.Advanced)return false;
            replay=step.After;
        }
        return replay.ThrowCapture==null&&replay.Continuity is {} after&&after.AllProofCount==count+1&&
            JsonSerializer.SerializeToUtf8Bytes(after.CompletedThrowTimeline).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(timeline))&&
            SameThrowPayments(after.ThrowPayments??[],(ledger.ThrowPayments??[]).Where(p=>p.Frame<=timeline.EndFrame));
    }
    private SourceImportedRoundStep StepCore(SourceImportedRoundCursor before,SourceImportedRoundInput input,bool resolve,bool live=false,bool guardMode=false,bool continuousMode=false,bool directionalMode=false,bool pushingMode=false,bool cornerMode=false,bool airMode=false,bool metered=false)
    {
        before.Validate();
        Need(metered||before.Meters==null,"Metered checkpoint requires its host.");
        Need(airMode||!before.AirborneMovement,"Airborne checkpoint requires its native host.");
        Need(!airMode||before.AirborneMovement||before.Continuity==null&&before.Left.Action.Frame==1,"Cannot replace a live airborne host.");
        Need(cornerMode||!before.CornerPushing,"Cornerpush checkpoint requires its native host.");
        Need(!cornerMode||before.CornerPushing||before.Continuity==null&&before.Left.Action.Frame==1,"Cannot replace a live cornerpush host.");
        Need(!cornerMode||_programs.All(p=>p.Actions.Profile.LegacyCornerPush!=null),"Unbound native cornerpush defaults.");
        Need(pushingMode||!before.Pushing,"Pushing checkpoint requires its native host.");
        Need(!pushingMode||before.Pushing||before.Continuity==null&&before.Left.Action.Frame==1,"Cannot replace a live pushing host.");
        Need(!pushingMode||_programs.All(p=>p.Actions.Profile.BodyPush!=null),"Unproved native body push profile.");
        Need(directionalMode||!before.Directional,"Directional checkpoint requires its native host.");
        Need(!directionalMode||before.Directional||before.Continuity==null&&before.Left.Action.Frame==1,"Cannot replace a live directional host.");
        Need(continuousMode||before.Continuity==null,"Continuous checkpoint requires its host.");
        Need(!continuousMode||before.Continuity!=null||before.Ground==null&&before.Left.Action.Frame==1,"Cannot replace a live exchange host.");
        Need(live||before.Ground==null,"Ground exchange requires its native host.");
        Need(guardMode||before.Guard==null,"Guard checkpoint requires its native host.");
        Need(!guardMode||before.Guard!=null||before.Ground==null&&before.Left.Action.Frame==1,"Cannot replace a live reaction host.");
        Need(before.Stage==_bounds&&before.Left.Action.Frame==input.Frame&&before.Right.Action.Frame==input.Frame&&input.Frame>0&&
            before.Left.NativeActorId==LeftId&&before.Right.NativeActorId==RightId&&before.Pair.Helpers!=null&&before.Pair.Random!=null,
            "Stale or incomplete imported frame.");
        // The two ACT/CMD banks and native actor IDs are subsequently validated
        // by the pair program before any staged controller mutation.
        var l=before.Left.Action;var r=before.Right.Action;
        if(before.Ground is {} bound)
            Need(bound.Receipt.AttackerArchive==_programs[bound.Receipt.AttackerSeat].Actions.Archive&&
                bound.Receipt.ReceiverArchive==_programs[bound.Receipt.ReceiverSeat].Actions.Archive&&
                (continuousMode||bound.Receipt.ReceiverLifeBefore==_programs[bound.Receipt.ReceiverSeat].Actions.Profile.Life)&&
                (bound.AttackerFreeze==0||_programs[bound.Receipt.AttackerSeat].Actions.Profile.HitPauseInput!=null),
                "Unbound ground exchange source profile.");
        if(live&&!continuousMode&&before.Ground?.Recovered==true)return new(SourceImportedRoundStatus.PhysicalBoundary,before,[],"Ground exchange complete; further contacts require the next host stage.");
        SourceImportedRoundStep Stop(SourceImportedRoundStatus kind,string reason,IReadOnlyList<SourceImportedContact>? contacts=null)
            =>new(kind,before,contacts??[],reason);
        if(before.Continuity is {} proofHistory)Need(BoundMixedHistory(proofHistory),"Unbound mixed contact proof history.");
        if(before.Trade!=null)
        {
            Need(airMode&&live&&continuousMode&&metered==(before.Trade.LeftAttack.Receipt.MeterDamage!=null),"Simultaneous trade requires its host.");
            return AdvanceTradeFrame(before,input);
        }
        if(before.ThrowCapture is {} priorThrow)
        {
            Need(BoundThrowTimeline(before),"Unbound throw capture source, geometry or timeline.");
            Need(before.Meters is not {} capturedMeters||!capturedMeters.Left.InputLocked&&!capturedMeters.Right.InputLocked,"Unlinked common lock during capture.");
            return AdvanceThrowFrame(before,input);
        }
        foreach(var fx in before.Pair.Explods.ExternalFightFx??[])
            if(fx.AuthoredExplod is {} source)
            {
                var definition=_programs[fx.DefinitionOwner==null?fx.Seat:1-fx.Seat].Actions;
                Need(_programs[fx.Seat].Actions.Archive==fx.Archive&&
                    (fx.DefinitionOwner==null||fx.DefinitionOwner==definition.Identity&&fx.DefinitionArchive==definition.Archive&&
                        before.Continuity?.CompletedThrows.Any(t=>fx.Frame>t.StartFrame&&fx.Frame<=t.EndFrame&&
                            t.Strike is {} strike&&strike.Receipt.AttackerSeat==1-fx.Seat&&strike.Receipt.ReceiverSeat==fx.Seat&&
                            strike.Receipt.AttackerOwner==definition.Identity&&
                            definition.CountedStrikeCapturePlan(strike.Receipt.AttackerState,strike.ActivationSite,strike.Receipt.HitDefId)?.Release==source.State)==true)&&
                    definition.OwnsThrowFightFx(source),"Unbound throw shared fightfx request.");
            }
        if(before.Continuity is {} history)Need((history.CompletedThrowTimeline?.Strike is not {} strikeProof||history.Paid.Contains(strikeProof)||
                before.Ground is {Paid:false} pendingStrike&&SourceImportedPaidContact.From(pendingStrike,ActorId(pendingStrike.Receipt.ReceiverSeat))==strikeProof),
                "Unbound completed throw payment history.");
        if(before.Projectiles?.HelperCatches is {} priorCatches)
            foreach(var x in priorCatches)
                Need(BoundHelperCatch(x),"Unbound native helper projectile catch.");
        bool BoundHelperCatch(SourceImportedHelperCatch x)
        {
            if(!x.Valid)return false;
            var waveBank=_programs[x.Wave.Seat].Actions;var catcherBank=_programs[x.Catcher.Seat].Actions;
            if(waveBank.Identity!=x.Wave.Owner||catcherBank.Identity!=x.Catcher.ActionOwner||
               !waveBank.OwnsProjectileSite(x.Wave.Birth)||!catcherBank.OwnsPositiveHelperBirth(x.Catcher)||
               !catcherBank.OwnsHelperOverride(x.Override.Source)||x.Wave.Animation!=x.Wave.Birth.Values["projanim"].AsInt||
               x.Wave.Y!=x.Wave.Birth.ProjectileOrigin!.Y+x.Wave.Birth.Values.GetValueOrDefault("offset.2").AsFloat||
               x.Wave.Facing!=x.Wave.Birth.ProjectileOrigin.Facing||x.Catcher.CreatedFrame>x.Frame)return false;
            // Bounded catch uses an ordinary unpaused, unreflected source wave.
            // Replay the exact movement and AIR clock from its authored birth.
            int age=x.Frame-x.Wave.Birth.ProjectileOrigin.Frame;
            if(age is <0 or >4096)return false;
            var initial=SourceImportedProjectile.Spawn(x.Wave.Instance,x.Wave.Seat,waveBank,x.Wave.Birth,x.Wave.AttackMultiplier);
            for(int i=0;i<=age;i++)
            {
                var moved=initial.Move(waveBank,_bounds);
                if(moved is not {Phase:SourceImportedProjectilePhase.Active})return false;
                initial=i==age?moved:moved.Tick(waveBank);
            }
            if(initial.X!=x.Wave.X||initial.Y!=x.Wave.Y||initial.Clock!=x.Wave.Clock||initial.Remaining!=x.Wave.Remaining||
               initial.Priority!=x.Wave.Priority||initial.Animation!=x.Wave.Animation||initial.Vx!=x.Wave.Vx||initial.Vy!=x.Wave.Vy)return false;
            var pose=catcherBank.ReadAir(x.Animation,x.Clock,x.Element).Pose;
            if(pose.Frame.Appearance.Angle!=0||pose.Frame.Appearance.ScaleX!=1||pose.Frame.Appearance.ScaleY!=1)return false;
            SourceActionLocalBox At(SourceActionLocalBox b)=>new(x.X+(x.Facing==1?b.Left:-b.Right),x.Y+b.Top,x.X+(x.Facing==1?b.Right:-b.Left),x.Y+b.Bottom);
            return catcherBank.CollisionLayers(pose.Frame,default).Hurt.Any(b=>x.Wave.Boxes(waveBank,true).Any(a=>Touches(a,At(b))));
        }
        if(before.Projectiles?.Reflections is {} priorReflections)
            foreach(var x in priorReflections)
                Need(BoundReflection(x),"Unbound authored projectile reflection.");
        bool BoundReflection(SourceImportedProjectileReflection x)
        {
            if(!x.Valid)return false;
            var source=_programs[x.SourceSeat].Actions;var reflector=_programs[1-x.SourceSeat].Actions;
            if(source.Identity!=x.SourceOwner||reflector.Identity!=x.ReflectorOwner||!source.OwnsProjectileSite(x.Birth)||!reflector.OwnsRootHit(x.Hit)||
               x.Hit.Values.GetValueOrDefault("hitflag").Text?.Contains('P')!=true)return false;
            var wave=source.ReadAir(x.WaveAnimation,x.WaveClock).Pose.Frame;
            var root=reflector.ReadAir(x.ReflectorAnimation,x.ReflectorClock,x.ReflectorElement).Pose.Frame;
            if(!wave.ProjectileReflectable||!root.ProjectileReflect||x.Birth.Values.GetValueOrDefault("projanim").AsInt!=x.WaveAnimation||
                x.Birth.ProjectileOrigin!.Facing!=x.WaveFacing||x.WaveY!=x.Birth.ProjectileOrigin.Y+x.Birth.Values.GetValueOrDefault("offset.2").AsFloat)return false;
            SourceActionLocalBox At(SourceActionLocalBox box,float ox,float oy,int facing)=>new(ox+(facing==1?box.Left:-box.Right),oy+box.Top,ox+(facing==1?box.Right:-box.Left),oy+box.Bottom);
            return reflector.ProjectileCancelAirBoxes(x.ReflectorAnimation,x.ReflectorClock,true,x.ReflectorElement).Any(a=>
                source.ProjectileCancelAirBoxes(x.WaveAnimation,x.WaveClock,false).Any(b=>Touches(At(a,x.ReflectorX,x.ReflectorY,x.ReflectorFacing),At(b,x.WaveX,x.WaveY,x.WaveFacing))));
        }
        bool BoundCancel(SourceImportedRootProjectileCancel cancel)
        {
            if(!cancel.Valid||cancel.Geometry is not {} g)return false;
            try
            {
                var wave=_programs[g.DefinitionSeat].Actions;var root=_programs[cancel.Seat].Actions;
                if(wave.Identity!=g.DefinitionOwner||root.Identity!=cancel.Owner||!wave.OwnsProjectileSite(g.Birth)||!root.OwnsRootHit(cancel.Hit)||
                    g.Birth.Values.GetValueOrDefault("projanim").AsInt!=g.WaveAnimation||
                    g.WaveY!=g.Birth.ProjectileOrigin!.Y+g.Birth.Values.GetValueOrDefault("offset.2").AsFloat)return false;
                if(g.DefinitionSeat==cancel.ProjectileSeat)
                {
                    if(g.Birth.ProjectileOrigin.Facing!=g.WaveFacing)return false;
                }
                else
                {
                    var prior=before.Projectiles?.Reflections?.SingleOrDefault(x=>x.Instance==cancel.ProjectileInstance);
                    if(prior==null||prior.Frame>=cancel.Frame||prior.SourceSeat!=g.DefinitionSeat||prior.SourceOwner!=g.DefinitionOwner||
                        prior.ReflectorOwner!=_programs[cancel.ProjectileSeat].Actions.Identity||prior.Birth.State!=g.Birth.State||
                        prior.Birth.Site!=g.Birth.Site||prior.Birth.Time!=g.Birth.Time||prior.Birth.ProjectileOrigin!=g.Birth.ProjectileOrigin||
                        !prior.Birth.Values.OrderBy(x=>x.Key).SequenceEqual(g.Birth.Values.OrderBy(x=>x.Key))||g.WaveFacing!=-prior.WaveFacing)return false;
                }
                SourceActionLocalBox At(SourceActionLocalBox box,float x,float y,int face)=>new(x+(face==1?box.Left:-box.Right),y+box.Top,x+(face==1?box.Right:-box.Left),y+box.Bottom);
                return root.ProjectileCancelAirBoxes(g.RootAnimation,g.RootClock,true,g.RootElement).Any(a=>
                    wave.ProjectileCancelAirBoxes(g.WaveAnimation,g.WaveClock,false).Any(b=>Touches(At(a,g.RootX,g.RootY,g.RootFacing),At(b,g.WaveX,g.WaveY,g.WaveFacing))));
            }
            catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return false;}
        }
        bool BoundProjectileReceipt(SourceImportedContactReceipt receipt,int state,int site,int time)
        {
            if(receipt.ProjectileInstance is not int id)return receipt.ProjectileDefinitionSeat==null;
            var reflection=before.Projectiles?.Reflections?.SingleOrDefault(x=>x.Instance==id);
            if(reflection!=null)
            {
                if(receipt.ProjectileDefinitionSeat!=reflection.SourceSeat||receipt.AttackerSeat!=1-reflection.SourceSeat||
                   receipt.Frame<=reflection.Frame||receipt.AttackerOwner!=reflection.ReflectorOwner||reflection.Birth.State!=state||
                   reflection.Birth.Site!=site||reflection.Birth.Time!=time)return false;
            }
            else if(receipt.ProjectileDefinitionSeat!=null)return false;
            return _programs[receipt.ProjectileDefinitionSeat??receipt.AttackerSeat].Actions.OwnsHistoricalProjectile(state,site,time,receipt.AttackerTime);
        }
        var scan=before;
        var continuity=before.Continuity;
        if(continuousMode)
        {
            continuity??=new(_programs[0].Actions.Profile.Life,_programs[1].Actions.Profile.Life,[],default,default);
            Need(continuity.InitialLeftLife==_programs[0].Actions.Profile.Life&&continuity.InitialRightLife==_programs[1].Actions.Profile.Life,"Unbound continuous life profile.");
            bool BoundMeter(SourceImportedContactReceipt receipt)=>metered?receipt.MeterDamage is {} m&&m.Dizzy>=0&&m.Guard>=0&&(receipt.Guarded?m.Dizzy==0:m.Guard==0):receipt.MeterDamage==null;
            bool BoundJuggle(SourceImportedContactReceipt receipt)
            {
                var limit=_programs[receipt.ProjectileDefinitionSeat??receipt.AttackerSeat].Actions.Profile.DataAirJuggle;
                return airMode&&limit!=null?receipt.Juggle is {} charge&&charge.Limit==limit:receipt.Juggle==null;
            }
            foreach(var rev in continuity.Reversals??[])
            {
                var counterBank=_programs[rev.CounterSeat].Actions;var targetBank=_programs[1-rev.CounterSeat].Actions;
                int Pause(string key)=>Math.Max(1,rev.Counter.Values.GetValueOrDefault(key).AsInt+(counterBank.UsesMugen1HitPause?1:0))-1;
                Need(counterBank.OwnsReversal(rev.Counter)&&(!rev.Counter.Values.ContainsKey("p1stateno")||counterBank.OwnsReversalTransfer(rev.Counter))&&targetBank.OwnsRootHit(rev.Target)&&
                    rev.CounterFreeze==Pause("hitpauseattacker")&&rev.TargetFreeze==Pause("hitpausedefender"),"Unbound reversal receipt.");
            }
            foreach(var cancel in before.Projectiles?.RootCancels??[])
                Need(BoundCancel(cancel),"Unbound root anti-projectile receipt.");
            bool RootReceipt(SourceImportedContactReceipt receipt,int site,int activationTime)
            {
                var bank=_programs[receipt.AttackerSeat].Actions;
                return SourceImportedGroundExchange.IsNeutralHoldRelease(receipt)?
                    airMode&&activationTime>=0&&receipt.AttackerTime>activationTime&&
                    continuity.Paid.Any(p=>p.Receipt.Frame==receipt.NeutralHoldReleaseFrame&&!p.Receipt.NeutralHoldEntryFrame.HasValue&&
                        SourceImportedGroundExchange.ReleasesNeutralHold(receipt,p.Receipt)&&
                        bank.BorrowedAirNeutralHoldContinuation(p.Receipt.AttackerState,p.ActivationSite,p.Receipt.ReceiverState)==receipt.AttackerState)&&
                    bank.OwnsBorrowedAirNeutralHoldRelease(receipt.AttackerState,site):
                    SourceImportedGroundExchange.IsBorrowedNeutralHold(receipt)?
                    airMode&&activationTime>=0&&receipt.AttackerTime>activationTime&&
                    (receipt.NeutralHoldEntryFrame is int initialFrame?
                        continuity.Paid.Any(p=>p.Receipt.Frame==initialFrame&&!p.Receipt.NeutralHoldEntryFrame.HasValue&&
                            SourceImportedGroundExchange.ContinuesNeutralHold(receipt,p.Receipt)&&
                            bank.BorrowedAirNeutralHoldContinuation(p.Receipt.AttackerState,p.ActivationSite,p.Receipt.ReceiverState)==receipt.NeutralHoldNext)&&
                        bank.OwnsBorrowedAirNeutralHoldRepeat(receipt.AttackerState,site,receipt.ReceiverState):
                        bank.BorrowedAirNeutralHoldContinuation(receipt.AttackerState,site,receipt.ReceiverState)==receipt.NeutralHoldNext):
                    SourceImportedGroundExchange.IsNonFallingLaunch(receipt)?
                    airMode&&bank.OwnsHistoricalNonFallingLaunch(receipt.AttackerState,site,activationTime,receipt.AttackerTime,receipt.HitDefId):
                    SourceImportedGroundExchange.IsBorrowedGroundTrip(receipt)?
                    airMode&&bank.OwnsHistoricalGroundTripHitDef(receipt.AttackerState,site,activationTime,receipt.AttackerTime,receipt.ReceiverState,_programs[receipt.ReceiverSeat].Actions):
                    SourceImportedGroundExchange.IsBorrowedGroundFall(receipt)?
                    airMode&&bank.OwnsHistoricalDirectGroundFallHitDef(receipt.AttackerState,site,activationTime,receipt.AttackerTime,receipt.ReceiverState):
                    SourceImportedGroundExchange.IsBorrowedAirReaction(receipt)?
                    airMode&&bank.OwnsHistoricalBorrowedHitDef(receipt.AttackerState,site,activationTime,receipt.AttackerTime,receipt.ReceiverState):
                    bank.OwnsHistoricalGroundHitDef(receipt.AttackerState,site,activationTime,receipt.AttackerTime,airMode);
            }
            bool HelperReceipt(SourceImportedContactReceipt receipt,SourceRootHelperBirth birth,int site,int time)
            {
                var bank=_programs[receipt.AttackerSeat].Actions;
                return SourceImportedGroundExchange.IsConditionalHelperHold(receipt)?
                    airMode&&bank.OwnsHistoricalConditionalHelperHold(birth,receipt.AttackerState,site,time,receipt.AttackerTime,receipt.ReceiverState):
                    bank.OwnsHistoricalHelperHitDef(birth,receipt.AttackerState,site,time,receipt.AttackerTime);
            }
            foreach(var entry in continuity.Paid)
                Need(entry.Receipt.AttackerArchive==_programs[entry.Receipt.AttackerSeat].Actions.Archive&&
                     entry.Receipt.ReceiverArchive==_programs[entry.Receipt.ReceiverSeat].Actions.Archive&&BoundJuggle(entry.Receipt)&&BoundMeter(entry.Receipt)&&
                     (entry.Receipt.Helper is {} eh?HelperReceipt(entry.Receipt,eh,entry.ActivationSite,entry.ActivationTime):entry.Receipt.ProjectileInstance!=null?BoundProjectileReceipt(entry.Receipt,entry.Receipt.AttackerState,entry.ActivationSite,entry.ActivationTime):RootReceipt(entry.Receipt,entry.ActivationSite,entry.ActivationTime)),
                     "Unbound continuous history owner or HitDef site.");
            if(before.Ground is {} active)
                Need(BoundJuggle(active.Receipt)&&BoundMeter(active.Receipt)&&(active.Receipt.Helper is {} ah?HelperReceipt(active.Receipt,ah,active.ActivationSite,active.ActivationTime):active.Receipt.ProjectileInstance!=null?BoundProjectileReceipt(active.Receipt,active.ActivationState,active.ActivationSite,active.ActivationTime):RootReceipt(active.Receipt,active.ActivationSite,active.ActivationTime)),
                    "Unbound continuous active HitDef site.");
            if(before.WinnerSeat!=null)return new(SourceImportedRoundStatus.RoundComplete,before,[],"Imported round KO paid.");
            if(airMode&&live&&before.Ground is {Paid:true,Recovered:false,AttackerFreeze:0,ContactAge:1} strikeGround&&
                TryBeginCountedStrike(before,strikeGround,input) is {} countedStep)return countedStep;
            if(before.Ground is {Recovered:true,AttackerFreeze:>0} frozen&&(!frozen.Receipt.Guarded||frozen.Receipt.GuardPoint||
                frozen.Receipt.Damage!=0||frozen.Receipt.Helper!=null||frozen.Receipt.ProjectileInstance!=null))
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked freeze after recovery.");
            // A zero-chip ordinary guard may recover before the attacker's
            // independent hitpause expires. Preserve that clock, not reaction.
            scan=before with{Continuity=continuity,Ground=before.Ground is {Recovered:true,AttackerFreeze:0}?null:before.Ground};
        }
        // A native Pause is queued by its controller this frame and activates
        // at the start of the next world tick, before input-triggered state
        // changes, negative phases or physical action. Paid ordinary reactions
        // use their own active elapsed clock; global pause cannot spend hitstop,
        // hitshake, slide, fall or contact age and cannot pay a receipt twice.
        bool PauseDomain(SourceImportedRoundCursor state)
        {
            if(!airMode||state.Pair.Helpers==null||
                state.Pair.Explods.Instances.Count!=0&&state.Ground is {AttackerFreeze:>0}||
                state.Pair.Explods.ExternalFightFx is {Count:>0}||
                state.Projectiles?.Instances.Any(p=>!_programs[p.DefinitionSeat].Actions.OwnsProjectileSite(p.Birth))==true||
                state.Continuity?.Freeze(0,input.Frame)>0||state.Continuity?.Freeze(1,input.Frame)>0||
                state.Ground is {} exchange&&(!exchange.Paid||exchange.Recovered||exchange.Receipt.ProjectileInstance!=null))
                return false;
            bool Actor(int seat,SourceActionCursor a)
            {
                if(a.Time<=0||a.BorrowedStateOwner!=null||a.BorrowedAnimation!=null||a.ActiveReversal!=null||a.ReactionEntryPending||a.GuardEntryPending||a.DirectionEntryPending)
                    return false;
                if(a.Execution.MoveType=="H"&&state.Ground?.Receipt.ReceiverSeat!=seat)return false;
                return a.ActiveHit is not {} hit||state.Continuity?.Consumed(seat,ActorId(1-seat),a,hit,state.Ground)==true;
            }
            bool Helper(SourceRootHelper h)=>h.Cursor.Time>0&&h.Cursor.BorrowedStateOwner==null&&h.Cursor.ActiveReversal==null&&
                (h.Cursor.Execution.MoveType!="A"||h.Cursor.ActiveHit is not {} hit||
                 state.Continuity?.ConsumedHelper(h.Birth,h.Cursor,hit,state.Ground)==true);
            return Actor(0,state.Left.Action)&&Actor(1,state.Right.Action)&&state.Pair.Helpers.Instances.All(Helper);
        }
        if(before.SuperPause is {Helper:not null} stoppedHelper)
        {
            var issuer=stoppedHelper.Helper!;int seat=issuer.Seat;
            if(!airMode||!_programs[seat].Actions.OwnsHelperSuperPause(stoppedHelper.Request.Effect)||before.Ground is not {Paid:true,Recovered:false} exchange||
                exchange.Receipt.Helper!=issuer||before.Pair.Helpers==null||before.Projectiles?.Instances.Count>0||
                before.Pair.Explods.ExternalFightFx is {Count:>0}||before.Pair.Helpers.Instances.SingleOrDefault(h=>h.Birth==issuer) is not {} liveIssuer||
                liveIssuer.Cursor.ActiveHit is not {} consumed||before.Continuity?.ConsumedHelper(issuer,liveIssuer.Cursor,consumed,before.Ground)!=true)
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked actual helper super-stop domain.");
            try
            {
                SourceUnifiedRootCursor FrozenRoot(int s,SourceUnifiedRootCursor root,SourceCommandKeys keys)
                {
                    var cmd=_programs[s].Commands.Step(root.Commands,Sample(s,keys,root.Action.Facing,before.Ground,before.Continuity,input.Frame));
                    var action=root.Action with{Frame=checked(root.Action.Frame+1)};
                    _programs[s].Actions.ValidateCursor(action);
                    return root with{Commands=cmd,Action=action};
                }
                var fl=FrozenRoot(0,before.Left,input.Left);var fr=FrozenRoot(1,before.Right,input.Right);
                var la=Actor(0,before.Left,before.Pair.Explods,before.Ground,before.Guard?.Left,before.Continuity,before.Projectiles);
                var ra=Actor(1,before.Right,before.Pair.Explods,before.Ground,before.Guard?.Right,before.Continuity,before.Projectiles);
                var tx=new SourceRootHelperTransaction(before.Pair.Helpers,la,ra,_programs[0],_programs[1],
                    Sample(0,input.Left,before.Left.Action.Facing,before.Ground,before.Continuity,input.Frame),
                    Sample(1,input.Right,before.Right.Action.Facing,before.Ground,before.Continuity,input.Frame),true);
                tx.BindRootCommands(_programs[0].Commands.ActiveNames(fl.Commands).ToArray(),_programs[1].Commands.ActiveNames(fr.Commands).ToArray());
                var (hl,hr,hs,rng,steps,staged)=tx.Advance(fl,fr,LiveFacts(0,before),LiveFacts(1,before),before.Pair.Random,before.Pair.Explods,false,
                    superPause:true,superOwnerSeat:seat,frozenAttackHelper:issuer.InstanceId);
                if(hs==null||hs.NextInstanceId!=before.Pair.Helpers.NextInstanceId||steps.Any(h=>h.Action.After.ActiveHit!=null||
                    h.Action.Effects.Any(e=>e.Kind is "helper" or "projectile" or "superpause" or "pause")))
                    return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked helper contact/birth during one-tick super-stop.");
                var pair=before.Pair with{Left=hl,Right=hr,Helpers=hs,Random=rng,
                    Explods=SourceRootExplodClock.Advance(staged,input.Frame,la,ra,hl.Action,hr.Action,SourceObjectPause.Super,true,hs),
                    HelperNoBarDisplay=hs.Instances.Any(h=>h.Presentation.HasFlag(SourceCandidateHelperPresentation.NoBarDisplay))};
                var guard=before.Guard;
                if(guard!=null)guard=new(guard.Left with{InGuardDistance=SourceImportedGuardPair.Near(hr.Action,hl.Action,airMode)||SourceImportedGuardPair.HelperNear(pair,0,hl.Action,airMode)},
                    guard.Right with{InGuardDistance=SourceImportedGuardPair.Near(hl.Action,hr.Action,airMode)||SourceImportedGuardPair.HelperNear(pair,1,hr.Action,airMode)});
                var frozen=before with{Pair=pair,Guard=guard,Ground=exchange with{ScriptedFreezeTicks=checked(exchange.ScriptedFreezeTicks+1)},
                    Meters=before.Meters is {} m?m with{Frame=hl.Action.Frame}:null,SuperPause=null};
                frozen.Validate();
                var frozenVisuals=HelperVisuals(steps).ToArray();
                var sounds=steps.SelectMany(h=>h.Action.Effects.Where(e=>e.Kind=="playsnd").Select(e=>new SourceImportedHelperSound(h.Birth.Seat,h.Birth.NativeId,h.Birth.InstanceId,h.Birth.ActionOwner,e))).ToArray();
                return new(SourceImportedRoundStatus.Advanced,frozen,[]){ReactionVisuals=frozenVisuals.Length==0?null:frozenVisuals,HelperSounds=sounds.Length==0?null:sounds};
            }
            catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException)
            {return Stop(SourceImportedRoundStatus.PhysicalBoundary,e.Message);}
        }
        if(before.SuperPause is {} activeSuper)
        {
            int seat=activeSuper.OwnerSeat,peer=1-seat;var bank=_programs[seat].Actions;
            if(!airMode||!bank.OwnsPositiveSuperPause(activeSuper.Request)||!DormantSuperHit((seat==0?before.Left:before.Right).Action,bank)||before.Pair.Helpers==null||
                before.Pair.Helpers.Instances.Any(h=>h.Cursor.Execution.MoveType!="I"||h.Cursor.ActiveHit!=null)||before.Pair.Explods.ExternalFightFx is {Count:>0}||
                before.Continuity?.Freeze(0,input.Frame)>0||before.Continuity?.Freeze(1,input.Frame)>0)
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked moving-owner SuperPause domain.");
            try
            {
                var roots=new[]{before.Left,before.Right};
                var actors=new[]{Actor(0,before.Left,before.Pair.Explods,before.Ground,before.Guard?.Left,before.Continuity,before.Projectiles),
                    Actor(1,before.Right,before.Pair.Explods,before.Ground,before.Guard?.Right,before.Continuity,before.Projectiles)};
                var samples=new[]{Sample(0,input.Left,l.Facing,before.Ground,before.Continuity,input.Frame),Sample(1,input.Right,r.Facing,before.Ground,before.Continuity,input.Frame)};
                var facts=new[]{LiveFacts(0,before),LiveFacts(1,before)};
                _programs[0].Validate(roots[0],samples[0],actors[0],actors[1],facts[0],_programs[1].Actions);
                _programs[1].Validate(roots[1],samples[1],actors[1],actors[0],facts[1],_programs[0].Actions);
                var helperTxn=new SourceRootHelperTransaction(before.Pair.Helpers,actors[0],actors[1],_programs[0],_programs[1],samples[0],samples[1]);
                helperTxn.BindRootCommands(_programs[0].Commands.ActiveNames(_programs[0].Commands.Step(roots[0].Commands,samples[0])).ToArray(),
                    _programs[1].Commands.ActiveNames(_programs[1].Commands.Step(roots[1].Commands,samples[1])).ToArray());
                var moving=_programs[seat].StepOrdered(roots[seat],samples[seat],actors[seat],actors[peer],
                    facts[seat] with{AirAwareGroundGuard=true,SuperPauseOwner=true,SharedRandom=before.Pair.Random},
                    false,helperTxn,peerBank:_programs[peer].Actions,peerAction:roots[peer].Action);
                if(moving.Status!=SourceUnifiedRootStatus.Advanced||moving.Positive==null)
                    return Stop(SourceImportedRoundStatus.SourceRefused,moving.Reason??"Unlinked source SuperPause moving owner.");
                var action=moving.After.Action;
                if(!DormantSuperHit(action,bank,moving.Positive.Display)||action.ActiveReversal!=null||action.BorrowedStateOwner!=null||action.Y!=0||
                    moving.Negative?.Pause!=null||moving.Positive.Effects.Any(e=>e.Kind is "pause" or "superpause" or "projectile" or "helper"))
                    return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked moving-owner collision or nested SuperPause.");
                var frozen=roots[peer] with{Action=roots[peer].Action with{Frame=checked(roots[peer].Action.Frame+1)},
                    Commands=_programs[peer].Commands.Step(roots[peer].Commands,samples[peer])};
                roots[seat]=moving.After;roots[peer]=frozen;
                _programs[peer].Actions.ValidateCursor(frozen.Action);
                var bounds0=World(_programs[0].Actions.PlayerBox(roots[0].Action.Execution.StateType,roots[0].Action.Width),roots[0].Action);
                var bounds1=World(_programs[1].Actions.PlayerBox(roots[1].Action.Execution.StateType,roots[1].Action.Width),roots[1].Action);
                if(!InStage(bounds0)||!InStage(bounds1)||Penetrates(bounds0,bounds1))return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked moving-owner SuperPause push or stage boundary.");
                var (hl,hr,hs,rng,steps,staged)=helperTxn.Advance(roots[0],roots[1],facts[0],facts[1],action.Random??before.Pair.Random,
                    moving.ExplodsAfterControllers??before.Pair.Explods,moving.ExplodsAfterControllers!=null,superPause:true,superOwnerSeat:seat);
                if(hs==null||steps.Any(h=>h.Action.After.ActiveHit!=null||h.Action.Effects.Any(e=>e.Kind is "helper" or "projectile"))||
                    (seat==0?hl:hr).Action.ActiveHit!=action.ActiveHit||(seat==0?hr:hl).Action.ActiveHit!=null)
                    return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked helper contact or birth during SuperPause.");
                roots[0]=hl;roots[1]=hr;
                var effects=SourceRootExplodClock.Advance(staged,input.Frame,actors[0],actors[1],
                    roots[0].Action,roots[1].Action,SourceObjectPause.Super,true,hs);
                var pair=before.Pair with{Left=roots[0],Right=roots[1],Helpers=hs,Random=rng,Explods=effects,
                    HelperNoBarDisplay=hs.Instances.Any(h=>h.Presentation.HasFlag(SourceCandidateHelperPresentation.NoBarDisplay))};
                var guard=before.Guard;
                if(guard!=null)guard=new(guard.Left with{InGuardDistance=SourceImportedGuardPair.Near(roots[1].Action,roots[0].Action,airMode)||SourceImportedGuardPair.HelperNear(pair,0,roots[0].Action,airMode)},
                    guard.Right with{InGuardDistance=SourceImportedGuardPair.Near(roots[0].Action,roots[1].Action,airMode)||SourceImportedGuardPair.HelperNear(pair,1,roots[1].Action,airMode)});
                var mask=SourceCandidateHitBySlot.Advance(seat==0?before.LeftHitBy:before.RightHitBy,moving.Positive.Effects);
                var nextSuper=before with{Pair=pair,Guard=guard,LeftHitBy=seat==0?mask:before.LeftHitBy,RightHitBy=seat==1?mask:before.RightHitBy,
                    Meters=before.Meters is {} m?m with{Frame=roots[0].Action.Frame}:null,
                    SuperPause=activeSuper.Remaining==1?null:activeSuper with{Remaining=activeSuper.Remaining-1}};
                nextSuper.Validate();
                var visual=moving.Positive.Effects.Where(e=>e.Kind=="envcolor"||e.Kind=="assertspecial"&&e.Values.Values.Any(v=>v.Text is "NOFG" or "NOBG" or "GLOBALNOSHADOW"))
                    .Select(e=>new SourceImportedReactionVisual(seat,e){SourceOwner=bank.Identity}).Concat(HelperVisuals(steps)).ToArray();
                var sounds=steps.SelectMany(h=>h.Action.Effects.Where(e=>e.Kind=="playsnd").Select(e=>new SourceImportedHelperSound(h.Birth.Seat,h.Birth.NativeId,h.Birth.InstanceId,h.Birth.ActionOwner,e))).ToArray();
                return new(SourceImportedRoundStatus.Advanced,nextSuper,[]){ReactionVisuals=visual.Length==0?null:visual,HelperSounds=sounds.Length==0?null:sounds};
            }
            catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException)
            {return Stop(SourceImportedRoundStatus.PhysicalBoundary,e.Message);}
        }
        if(before.Pause is {} activePause)
        {
            if(!_programs[activePause.OwnerSeat].OwnsPause(activePause.Request)||!PauseDomain(before))
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked scripted Pause actor, effect or reaction budget.");
            SourceUnifiedRootCursor Frozen(int seat,SourceUnifiedRootCursor root,SourceCommandKeys keys)
            {
                var command=_programs[seat].Commands.Step(root.Commands,Sample(seat,keys,root.Action.Facing,before.Ground,before.Continuity,input.Frame));
                var action=root.Action with{Frame=checked(root.Action.Frame+1)};
                _programs[seat].Actions.ValidateCursor(action);
                return root with{Commands=command,Action=action};
            }
            try
            {
                var frozenPair=before.Pair with{Left=Frozen(0,before.Left,input.Left),Right=Frozen(1,before.Right,input.Right)};
                var pauseLeft=Actor(0,before.Left,before.Pair.Explods,before.Ground,before.Guard?.Left,before.Continuity,before.Projectiles);
                var pauseRight=Actor(1,before.Right,before.Pair.Explods,before.Ground,before.Guard?.Right,before.Continuity,before.Projectiles);
                var li=Sample(0,input.Left,before.Left.Action.Facing,before.Ground,before.Continuity,input.Frame);
                var ri=Sample(1,input.Right,before.Right.Action.Facing,before.Ground,before.Continuity,input.Frame);
                var lf=LiveFacts(0,before);var rf=LiveFacts(1,before);
                var helperTransaction=new SourceRootHelperTransaction(before.Pair.Helpers!,pauseLeft,pauseRight,_programs[0],_programs[1],li,ri,before.Ground!=null);
                helperTransaction.BindRootCommands(_programs[0].Commands.ActiveNames(frozenPair.Left.Commands).ToArray(),_programs[1].Commands.ActiveNames(frozenPair.Right.Commands).ToArray());
                var (fl,fr,hs,rng,steps,staged)=helperTransaction.Advance(frozenPair.Left,frozenPair.Right,lf,rf,frozenPair.Random,before.Pair.Explods,false,scriptedPause:true);
                // A moving pre-existing helper may create ordinary owned visuals.
                // Every new allocator ID must remain attributable to a real executed
                // positive controller. Same-tick retired births stay outside this gate.
                int firstNewEffect=before.Pair.Explods.NextInstanceId;
                var newEffects=staged.Instances.Where(e=>e.InstanceId>=firstNewEffect).ToArray();
                bool BoundBirth(SourceExplodInstance e)
                {
                    if(hs==null||e.CreatedFrame!=input.Frame||e.Time!=0||
                        e.Owner.HelperId is not int helperId||e.RootVisual is not {Phase:0,Helper:{RetiredFrame:null}} v||
                        v.Screen||v.PeerAnchor)return false;
                    return steps.Any(h=>h.Birth.InstanceId==helperId&&h.Birth.NativeId==v.NativeActorId&&
                        h.Birth.Seat==e.Owner.Seat&&h.Birth.CreatedFrame<input.Frame&&
                        hs.Instances.Any(live=>live.Birth==h.Birth)&&
                        h.Action.Effects.Any(effect=>effect.Kind=="explod"&&effect.State==e.SourceState&&
                            effect.Site==e.ControllerSite&&effect.Line==v.SourceLine));
                }
                int firstNewHelper=before.Pair.Helpers!.NextInstanceId;
                var newHelpers=steps.Where(h=>h.Birth.InstanceId>=firstNewHelper).ToArray();
                bool BoundHelperBirth(SourceRootHelperStep h)
                {
                    var b=h.Birth;
                    return b.Phase==-1&&b.KeyControl&&b.CreatedFrame==input.Frame&&b.PauseMoveTime>0&&
                        b.ParentNativeId is int parent&&before.Pair.Helpers.Instances.Any(p=>p.Birth.NativeId==parent&&
                            p.Birth.Seat==b.Seat&&p.Birth.KeyControl&&p.PauseBudget>0)&&
                        steps.Any(p=>p.Birth.NativeId==parent&&p.Birth.CreatedFrame<input.Frame)&&
                        h.Action.After.ActiveHit==null&&h.Action.After.ActiveReversal==null&&
                        (h.Action.Destroyed||hs!.Instances.Any(live=>live.Birth==b&&live.PauseBudget==b.PauseMoveTime-1));
                }
                if(hs==null||newHelpers.Length!=hs.NextInstanceId-firstNewHelper||newHelpers.Any(h=>!BoundHelperBirth(h))||
                    newEffects.Length!=staged.NextInstanceId-firstNewEffect||newEffects.Any(e=>!BoundBirth(e))||staged.ExternalFightFx is {Count:>0}||
                    steps.Any(h=>h.Action.After.Execution.MoveType=="A"&&h.Action.After.ActiveHit is {} hit&&
                        before.Continuity?.ConsumedHelper(h.Birth,h.Action.After,hit,before.Ground)!=true))
                    return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked helper collision, birth or effect during scripted Pause.");
                var effects=SourceRootExplodClock.Advance(staged,input.Frame,pauseLeft,pauseRight,fl.Action,fr.Action,SourceObjectPause.Scripted,true,hs);
                frozenPair=frozenPair with{Left=fl,Right=fr,Helpers=hs,Random=rng,Explods=effects,
                    HelperNoBarDisplay=hs.Instances.Any(h=>h.Presentation.HasFlag(SourceCandidateHelperPresentation.NoBarDisplay))};
                var pausedProjectiles=before.Projectiles;
                if(pausedProjectiles!=null)
                {
                    // The root contact history belongs to the frozen root; no
                    // ordinary history tick or payment is issued in this domain.
                    var moved=pausedProjectiles.Instances.Select(p=>p.MovesDuringScriptedPause?
                        p.Move(_programs[p.DefinitionSeat].Actions,_bounds):p).OfType<SourceImportedProjectile>().ToArray();
                    var actors=new[]{(Seat:0,Action:fl.Action,Root:true),(Seat:1,Action:fr.Action,Root:true)}
                        .Concat(before.Pair.Helpers!.Instances.Select(h=>(Seat:h.Birth.Seat,Action:h.Cursor,Root:false)))
                        .Concat(hs.Instances.Select(h=>(Seat:h.Birth.Seat,Action:h.Cursor,Root:false))).ToArray();
                    foreach(var wave in moved.Where(p=>p.Phase==SourceImportedProjectilePhase.Active))
                    {
                        var waveBank=_programs[wave.DefinitionSeat].Actions;
                        var attacks=wave.Boxes(waveBank,true);var hurts=wave.Boxes(waveBank,false);var cancelHurt=wave.RootCancelHurtBoxes(waveBank);
                        bool actorContact=actors.Any(actor=>{
                            if(actor.Seat==wave.Seat)return false;
                            var bank=_programs[actor.Seat].Actions;
                            var layer=bank.CollisionLayers(bank.ReadAir(actor.Action.Animation,actor.Action.AirTime).Pose.Frame,default);
                            bool Contact(IReadOnlyList<SourceActionLocalBox>? boxes)=>boxes?.Any(hurt=>attacks.Any(attack=>Touches(attack,World(hurt,actor.Action))))==true;
                            bool grounded=actor.Action.Y==0&&actor.Action.Execution.StateType is "S" or "C";
                            bool guarded=actor.Root?before.Guard?.At(actor.Seat).Guarding==true:SourceActionBank.NativeGuardState(actor.Action.State);
                            return Contact(layer.Hurt)||grounded&&(Contact(layer.GuardPoint)||guarded&&Contact(layer.Guard))||
                                actor.Action.ActiveHit is {} active&&(actor.Root&&active.Values.GetValueOrDefault("hitflag").Text?.Contains('P')==true?
                                layer.RootProjectileCancelBoxes.Any(attack=>cancelHurt.Any(hurt=>Touches(hurt,World(attack,actor.Action)))):
                                layer.Attack.Any(attack=>hurts.Any(hurt=>Touches(hurt,World(attack,actor.Action)))));
                        });
                        if(actorContact||moved.Any(other=>other.Seat!=wave.Seat&&other.Phase==SourceImportedProjectilePhase.Active&&
                            other.ClashBoxes(_programs[other.DefinitionSeat].Actions).Any(o=>wave.ClashBoxes(waveBank).Any(box=>Touches(box,o)))))
                            return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked projectile contact during scripted Pause.");
                    }
                    pausedProjectiles=pausedProjectiles with{Instances=moved.Select(p=>p.MovesDuringScriptedPause?
                        p.Tick(_programs[p.DefinitionSeat].Actions):p).ToArray()};
                }
                var guard=before.Guard;
                if(guard!=null)guard=new(guard.Left with{InGuardDistance=SourceImportedGuardPair.Near(fr.Action,fl.Action,airMode)||pausedProjectiles?.Near(0,fl.Action)==true||SourceImportedGuardPair.HelperNear(frozenPair,0,fl.Action,airMode)},
                    guard.Right with{InGuardDistance=SourceImportedGuardPair.Near(fl.Action,fr.Action,airMode)||pausedProjectiles?.Near(1,fr.Action)==true||SourceImportedGuardPair.HelperNear(frozenPair,1,fr.Action,airMode)});
                var frozen=before with{Pair=frozenPair,Guard=guard,Projectiles=pausedProjectiles,
                    Meters=before.Meters is {} pausedMeters?pausedMeters with{Frame=fl.Action.Frame}:null,
                    Ground=before.Ground is {} frozenGround?frozenGround with{ScriptedFreezeTicks=checked(frozenGround.ScriptedFreezeTicks+1)}:null,
                    Pause=activePause.Remaining==1?null:activePause with{Remaining=activePause.Remaining-1}};
                frozen.Validate();
                return new(SourceImportedRoundStatus.Advanced,frozen,[]);
            }
            catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException)
            {return Stop(SourceImportedRoundStatus.PhysicalBoundary,e.Message);}
        }
        if(airMode)
        {
            SourceUnifiedRootCursor TurnAtInput(int seat,SourceUnifiedRootCursor root,SourceActionCursor enemy)
            {
                var a=root.Action;
                if(!a.Control||a.Execution.StateType is not ("S" or "C")||a.Y!=0||
                    (enemy.X-a.X)*a.Facing>=0||a.BorrowedStateOwner!=null||Freeze(seat,scan.Ground,continuity,input.Frame)>0)return root;
                if(a.State is not (0 or 11 or 20)&&!(a.State==52&&_programs[seat].Actions.ReadCursorAir(a,_programs[1-seat].Actions).Pose.AnimTime==0))return root;
                int anim=a.Execution.StateType=="S"?5:6;
                if(a.Animation!=anim||a.BorrowedAnimation!=null)
                {
                    var pose=_programs[seat].Actions.ReadAir(anim,0).Pose;
                    a=a with{Animation=anim,AirTime=0,AirElement=pose.Element,BorrowedAnimation=null};
                }
                return root with{Action=a with{Facing=-a.Facing,VelocityX=-a.VelocityX}};
            }
            try
            {
                var turnedLeft=TurnAtInput(0,scan.Left,r);
                var turnedRight=TurnAtInput(1,scan.Right,l);
                scan=scan with{Pair=scan.Pair with{Left=turnedLeft,Right=turnedRight}};
                l=turnedLeft.Action;r=turnedRight.Action;
            }
            catch(ArgumentException e){return Stop(SourceImportedRoundStatus.PhysicalBoundary,e.Message);}
        }
        SourceImportedGuardPair? previousGuard=before.Guard;
        bool[] backs=[Back(input.Left,l.Facing),Back(input.Right,r.Facing)];
        if(guardMode)
        {
            previousGuard??=new(new(false,false,false),new(false,false,false));
            try
            {
                var roots=new[]{scan.Left,scan.Right};
                var keys=new[]{input.Left,input.Right};
                for(int seat=0;seat<2;seat++)
                {
                    var actor=roots[seat].Action;var prev=previousGuard.At(seat);
                    if(actor.Execution.StateType is not ("S" or "C")||actor.Y!=0)
                    {
                        if(airMode&&(actor.Execution.StateType=="A"&&(actor.Y<=0||AuthoredAirMotion(actor,_programs[seat].Actions)||AuthoredAirRecovery(actor,_programs[seat].Actions))||actor.Execution.StateType is "A" or "L"&&scan.Ground is {} ar&&ar.Receipt.ReceiverSeat==seat&&SourceImportedGroundExchange.IsAirReaction(ar.Receipt)))continue;
                        return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked airborne guard preparation.");
                    }
                    if(keys[seat].HasFlag(SourceCommandKeys.Left)&&keys[seat].HasFlag(SourceCommandKeys.Right))
                        return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked opposed physical guard directions.");
                    if(directionalMode)
                    {
                        bool down=keys[seat].HasFlag(SourceCommandKeys.Down),up=keys[seat].HasFlag(SourceCommandKeys.Up);
                        bool forward=keys[seat].HasFlag(actor.Facing==1?SourceCommandKeys.Right:SourceCommandKeys.Left);
                        bool back=backs[seat];
                        if(down&&up)return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked opposed vertical directions.");
                        int? destination=null;
                        if(actor.Control)
                        {
                            if(prev.Guarding&&prev.InGuardDistance&&back&&!SourceActionBank.NativeGuardState(actor.State))
                                destination=120;
                            else if(up)
                            {
                                if(!airMode)return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked native jump preparation.");
                                if(actor.Execution.StateType=="S"&&actor.State!=40)destination=40;
                            }
                            else if(down&&actor.Execution.StateType=="S")
                            {
                                if(actor.State!=10)destination=10;
                            }
                            else if(!down&&actor.Execution.StateType=="C")
                            {
                                if(actor.State!=12)destination=12;
                            }
                            else if(actor.Execution.StateType=="S"&&(forward!=(!prev.InGuardDistance&&back)))
                            {
                                if(actor.State!=20)destination=20;
                            }
                        }
                        if(destination==null&&actor.State==20&&back==forward)destination=0;
                        if(destination is int target)
                        {
                            if(Freeze(seat,scan.Ground,continuity,input.Frame)>0)return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked native preparation during hitpause.");
                            var bank=_programs[seat].Actions;
                            roots[seat]=roots[seat] with{Action=target==120?bank.PrepareGuardEntry(actor):bank.PrepareGroundDirection(actor,target)};
                        }
                        continue;
                    }
                    if(!actor.Control||SourceActionBank.NativeGuardState(actor.State)||Freeze(seat,scan.Ground,continuity,input.Frame)>0)continue;
                    bool directional=(keys[seat]&(SourceCommandKeys.Left|SourceCommandKeys.Right|SourceCommandKeys.Up|SourceCommandKeys.Down))!=0;
                    if(!directional)continue;
                    if(actor.Execution.MoveType!="I"||!backs[seat]||!prev.InGuardDistance||keys[seat].HasFlag(SourceCommandKeys.Up))
                        return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked native walk, retreat or jump before guard.");
                    if(prev.Guarding)
                        roots[seat]=roots[seat] with{Action=_programs[seat].Actions.PrepareGuardEntry(actor)};
                    else if(keys[seat].HasFlag(SourceCommandKeys.Down)||actor.Execution.StateType!="S")
                        return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked native crouch/stand before initial guard.");
                    // With prior proximity and only back, native actionPrepare does
                    // not walk. actionRun can enter 120 after current controllers.
                }
                scan=scan with{Pair=scan.Pair with{Left=roots[0],Right=roots[1]}};
            }
            catch(Exception e)when(e is InvalidOperationException or ArgumentException)
            {return Stop(SourceImportedRoundStatus.PhysicalBoundary,e.Message);}
        }
        var left=Actor(0,scan.Left,scan.Pair.Explods,scan.Ground,previousGuard?.Left,continuity,scan.Projectiles);
        var right=Actor(1,scan.Right,scan.Pair.Explods,scan.Ground,previousGuard?.Right,continuity,scan.Projectiles);
        SourceActionGuardFacts? GuardFacts(int seat)=>guardMode?new(previousGuard!.At(seat).InGuardDistance,backs[seat]):null;
        float cornerOffset=0;SourceImportedCornerPush? nextCorner=null;
        if(cornerMode)
        {
            try{(cornerOffset,nextCorner)=PrepareCornerPush(scan);}
            catch(InvalidOperationException e){return Stop(SourceImportedRoundStatus.PhysicalBoundary,e.Message);}
        }
        SourceActionFacts Live(int seat)=>LiveFacts(seat,scan,GuardFacts(seat)) with{CornerPushOffset=scan.Ground?.Receipt.AttackerSeat==seat?cornerOffset:0,AirAwareGroundGuard=airMode,CommonLockAnimation=before.Meters?.At(seat).Animation((seat==0?scan.Left:scan.Right).Action.Execution.StateType)};
        (int Target,int Site,int Line)? BorrowedFloor(int seat,SourceActionCursor actor)
        {
            var owner=_programs[1-seat].Actions;
            return airMode&&scan.Ground is {Paid:true,Recovered:false} exchange&&exchange.Receipt.ReceiverSeat==seat&&
                SourceImportedGroundExchange.IsBorrowedFallingReaction(exchange.Receipt)&&exchange.Receipt.AttackerOwner==owner.Identity&&
                actor.BorrowedStateOwner==owner.Identity&&actor.Execution.MoveType=="H"&&actor.Execution.StateType is "A" or "L"&&
                actor.Physics=="N"&&actor.VelocityY>0&&actor.Y<=actor.VelocityY?owner.BorrowedFloorExit(actor.State):null;
        }
        (int Target,int Site,int Line,int Threshold)? BorrowedSelfFloor(int seat,SourceActionCursor actor)
        {
            var owner=_programs[1-seat].Actions;
            if(!airMode||scan.Ground is not {Paid:true,Recovered:false} exchange||exchange.Receipt.ReceiverSeat!=seat||
                exchange.Receipt.AttackerOwner!=owner.Identity||exchange.Receipt.Guarded||
                exchange.Receipt.Helper!=null&&!(SourceImportedGroundExchange.IsConditionalHelperHold(exchange.Receipt)&&owner.OwnsConditionalHelperReleaseState(exchange.Receipt.ReceiverState,actor.State))||
                exchange.Receipt.ProjectileInstance!=null||
                !SourceImportedGroundExchange.IsAirReaction(exchange.Receipt)||actor.BorrowedStateOwner!=owner.Identity||
                actor.Execution.MoveType!="H"||actor.Execution.StateType!="A"||actor.Physics!="N"||actor.VelocityY<=0)return null;
            var exit=owner.BorrowedSelfFloorExit(actor.State,actor.Animation,_programs[seat].Actions,actor.BorrowedAnimation?.Owner==owner.Identity?actor.AirTime:null,actor.Time);
            return exit is {} e&&actor.Y<=e.Threshold+actor.VelocityY?exit:null;
        }
        var preActions=new[]{scan.Left.Action,scan.Right.Action};
        for(int seat=0;seat<2;seat++)
            if(preActions[seat].BorrowedStateOwner!=null&&preActions[seat].Y>0&&BorrowedFloor(seat,preActions[seat])==null&&BorrowedSelfFloor(seat,preActions[seat])==null)
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unproved borrowed floor checkpoint.");
        var result=_pair.Step(scan.Pair,left,right,Sample(0,input.Left,l.Facing,scan.Ground,continuity,input.Frame),Sample(1,input.Right,r.Facing,scan.Ground,continuity,input.Frame),
            live?Live(0):Facts(0,l,Opponent(1,r)),live?Live(1):Facts(1,r,Opponent(0,l)),admitGroundReaction:scan.Ground!=null||continuity?.Freeze(0,input.Frame)>0||continuity?.Freeze(1,input.Frame)>0,admitScriptedPause:airMode);
        if(result.Status!=SourceUnifiedRootStatus.Advanced)
            return Stop(SourceImportedRoundStatus.SourceRefused,$"seat {result.RefusedSeat}, {result.RefusedPhase}:{result.RefusedLine}: {result.Reason}");
        var next=result.After;var acts=new[]{result.Left!.Positive!,result.Right!.Positive!};
        for(int seat=0;seat<2;seat++)
        {
            var bank=_programs[seat].Actions;var beforeAir=preActions[seat];var afterAir=acts[seat].After;
            if(AuthoredAirRecovery(beforeAir,bank)&&
                (afterAir.Y!=0||afterAir.Execution.StateType!="S"||
                 !acts[seat].Transfers.Any(t=>t.Kind==SourceActionTransferKind.ChangeState&&t.From==beforeAir.State&&bank.HasAuthoredFloorExit(t.From,t.To))))
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Authored airborne recovery did not execute its source floor reset.");
        }
        for(int seat=0;seat<2;seat++)
            if(preActions[seat].BorrowedStateOwner!=null&&preActions[seat].Y>0&&BorrowedFloor(seat,preActions[seat]) is {} exit&&
                (acts[seat].After.Y>0||!acts[seat].Transfers.Any(t=>t.Kind==SourceActionTransferKind.ChangeState&&t.From==preActions[seat].State&&
                    t.To==exit.Target&&t.ControllerIndex==exit.Site&&t.SourceLine==exit.Line)))
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Borrowed floor exit did not execute its authored reset.");
        for(int seat=0;seat<2;seat++)
            if(preActions[seat].BorrowedStateOwner!=null&&preActions[seat].Y>0&&BorrowedSelfFloor(seat,preActions[seat]) is {} ownExit&&
                preActions[seat].Y>=ownExit.Threshold&&
                (acts[seat].After.Y>0||acts[seat].After.BorrowedStateOwner!=null||!acts[seat].Transfers.Any(t=>t.Kind==SourceActionTransferKind.SelfState&&
                    t.From==preActions[seat].State&&t.To==ownExit.Target&&t.ControllerIndex==ownExit.Site&&t.SourceLine==ownExit.Line)))
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Borrowed self-state floor exit did not execute its authored reset.");
        if(acts.Any(x=>x.Destroyed||x.After.Execution.StateType is not ("S" or "C" or "A" or "L")||x.After.Execution.MoveType is not ("I" or "A" or "H"))||acts.Any(x=>x.After.Execution.MoveType=="H")&&scan.Ground==null)
            return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked source root removal or reaction state.");
        SourceImportedGroundExchange? ground=scan.Ground;
        if(continuity!=null)
        {
            for(int seat=0;seat<2;seat++)
            {
                var contact=acts[seat].Contact;
                int Increment(int age)=>age>0&&Freeze(seat,scan.Ground,continuity,input.Frame)==0?checked(age+1):age;
                continuity=continuity.WithContact(seat,new(Increment(contact.Hit),Increment(contact.Guarded),Increment(contact.Reversed)));
            }
        }
        if(ground is {} prior)
        {
            int attackerSeat=prior.Receipt.AttackerSeat,receiverSeat=1-attackerSeat;
            var attack=attackerSeat==0?next.Left:next.Right;
            var defense=receiverSeat==0?next.Left:next.Right;
            if(!prior.Paid)
            {
                if(continuity!=null)continuity=continuity.Pay(prior,ActorId(receiverSeat));
                if(defense.Action.Execution.MoveType!="H")
                    return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Reaction exited before native pending damage payment.");
                int Power(int seat,SourceActionCursor a)=>Math.Min(a.PowerMax,checked(a.Power+(seat==attackerSeat?
                    prior.Receipt.AttackerPowerAfter-prior.Receipt.AttackerPowerBefore:prior.Receipt.ReceiverPowerAfter-prior.Receipt.ReceiverPowerBefore)));
                attack=attack with{Action=attack.Action with{Power=Power(attackerSeat,attack.Action)}};
                defense=defense with{Action=defense.Action with{Power=Power(receiverSeat,defense.Action)}};
                next=attackerSeat==0?next with{Left=attack,Right=defense}:next with{Left=defense,Right=attack};
            }
            var react=prior.Reaction;
            int shake=defense.Action.Execution.MoveType=="H"?Math.Max(0,react.ShakeTime-1):0;
            int hit=shake<=0?Math.Max(-1,react.HitTime-1):react.HitTime;
            var contact=acts[attackerSeat].Contact;
            int age=prior.Receipt.ProjectileInstance!=null||prior.Receipt.Helper!=null?0:prior.Receipt.Guarded?contact.Guarded:contact.Hit;
            if(age>0&&prior.AttackerFreeze==0)age++;
            var fall=react.FallFacts;
            if(fall!=null)fall=fall with{Elapsed=fall.Elapsed+(defense.Action.Execution.MoveType=="H"&&!react.NonFallingLaunch&&
                (!SourceImportedGroundExchange.IsConditionalHelperHold(prior.Receipt)||react.Fall)?1:0),DownTime=Math.Max(0,fall.DownTime-(defense.Action.State==5110?1:0))};
            ground=prior with{CornerPush=nextCorner,Paid=true,Reaction=react with{Damage=0,ShakeTime=shake,HitTime=hit,FallFacts=fall},
                AttackerFreeze=Math.Max(0,prior.AttackerFreeze-1),ContactAge=age,Recovered=prior.Recovered||prior.Complete(defense.Action)};
        }
        var bufferedCatch=scan.Projectiles?.HelperCatches?.SingleOrDefault(c=>c.Frame+1==input.Frame);
        if(bufferedCatch is {} paidCatch)
        {
            if(ground!=null||scan.Pause!=null||result.HelperSteps?.Count(h=>h.OverrideProjectileFrom==paidCatch.Wave.Instance)!=1)
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked native helper catch launch/payment phase.");
            var recipient=paidCatch.Wave.Seat==0?next.Left:next.Right;
            recipient=recipient with{Action=recipient.Action with{Power=(int)Math.Min(recipient.Action.PowerMax,(long)recipient.Action.Power+paidCatch.PowerAward)}};
            next=paidCatch.Wave.Seat==0?next with{Left=recipient}:next with{Right=recipient};
        }
        if(pushingMode)
        {
            bool airborne=acts.Any(a=>a.After.Execution.StateType is not ("S" or "C")||a.After.Y!=0);
            if(airborne&&!airMode)return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked airborne push.");
            try
            {
                float[] positions;
                var holdBind=scan.Ground is {Paid:true,Recovered:false} held&&SourceImportedGroundExchange.IsBorrowedNeutralHold(held.Receipt)?
                    acts[held.Receipt.AttackerSeat].Effects.LastOrDefault(e=>e.Kind=="targetbind"):null;
                if(holdBind!=null)
                {
                    var g=scan.Ground!;var holder=acts[g.Receipt.AttackerSeat].After;var heldRoot=acts[g.Receipt.ReceiverSeat].After;
                    var v=holdBind.Values;
                    if(holder.State!=g.Receipt.NeutralHoldNext||heldRoot.BorrowedStateOwner!=holder.Identity||heldRoot.State!=g.Receipt.ReceiverState||
                        holder.Y!=0||heldRoot.Y!=0||holder.VelocityX!=0||holder.VelocityY!=0||heldRoot.VelocityX!=0||heldRoot.VelocityY!=0||
                        heldRoot.X!=holder.X+holder.Facing*v["x"].AsFloat||!InStage(World(_programs[g.Receipt.AttackerSeat].Actions.PlayerBox(holder.Execution.StateType,holder.Width),holder)))
                        throw new InvalidOperationException("Unproved stationary neutral hold binding at push boundary.");
                    // A bound recipient does not receive independent body push.
                    positions=[acts[0].After.X,acts[1].After.X];
                }
                else if(!airborne)positions=PushGround(acts,airMode);
                else
                {
                    var lp=acts[0].After;var rp=acts[1].After;
                    bool FloorAllowed(int seat,SourceActionCursor actor)=>actor.Y<=0||(actor.BorrowedStateOwner!=null?preActions[seat].BorrowedStateOwner==actor.BorrowedStateOwner&&(preActions[seat].Y<=0&&BorrowedFloor(seat,actor)!=null||BorrowedSelfFloor(seat,actor)!=null):AuthoredAirMotion(actor,_programs[seat].Actions)||AuthoredAirRecovery(actor,_programs[seat].Actions)||ground is {} ar&&ar.Receipt.ReceiverSeat==seat&&SourceImportedGroundExchange.IsAirReaction(ar.Receipt)&&actor.State is 5030 or 5035 or 5040 or 5050 or 5071 or 5101 or 5200 or 5210 or 291 or 292 or 293&& (actor.State==5101||actor.VelocityY>0)&&actor.Y<=Math.Abs(actor.VelocityY)+(actor.State==5101?Math.Max(_programs[seat].Actions.DownBounceOffsetY,_programs[seat].Actions.DownBounceGroundLevel):actor.State==5200?Math.Max(0,_programs[seat].Actions.GroundRecoverLevel):actor.State==5071?Math.Max(0,_programs[seat].Actions.TripGroundLevel):Math.Max(0,_programs[seat].Actions.AirGetHitGroundLevel)));
                    if(!FloorAllowed(0,lp)||!FloorAllowed(1,rp))throw new InvalidOperationException("Unlinked native floor penetration.");
                    positions=PushGround(acts,true);
                }
                for(int seat=0;seat<2;seat++)acts[seat]=acts[seat] with{After=acts[seat].After with{X=positions[seat]}};
                next=next with{Left=next.Left with{Action=next.Left.Action with{X=positions[0]}},
                    Right=next.Right with{Action=next.Right.Action with{X=positions[1]}}};
            }
            catch(InvalidOperationException e){return Stop(SourceImportedRoundStatus.PhysicalBoundary,e.Message);}
        }
        // Native rebindIfPushed reapplies a helper's current one-tick root bind
        // after root body movement/push and before collision. No additional scan.
        if(result.HelperSteps is {Count:>0} bindingSteps&&next.Helpers is {} bindingHelpers)
        {
            var adjusted=new Dictionary<int,SourceActionCursor>();
            var corrected=new List<SourceRootHelperStep>();
            foreach(var h in bindingSteps)
            {
                var binding=h.Action.Effects.LastOrDefault(e=>e.Kind is "bindtoroot" or "bindtoparent");
                float dx=(h.Birth.Seat==0?next.Left.Action.X-result.After.Left.Action.X:next.Right.Action.X-result.After.Right.Action.X);
                if(binding!=null&&dx!=0&&!h.Action.Destroyed&&h.Birth.ParentNativeId==null)
                {
                    if(next.Explods.Instances.Any(e=>e.Owner.HelperId==h.Birth.InstanceId&&e.RootVisual is {Screen:false,PeerAnchor:false}&&e.BindTime!=0))
                        return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked helper effect rebinding after push.");
                    var root=h.Birth.Seat==0?next.Left.Action:next.Right.Action;
                    var cursor=h.Action.After with{X=root.X+root.Facing*binding.Values["x"].AsFloat,Y=root.Y+binding.Values["y"].AsFloat};
                    adjusted.Add(h.Birth.InstanceId,cursor);
                    corrected.Add(h with{Action=h.Action with{After=cursor}});
                }
                else corrected.Add(h);
            }
            if(adjusted.Count!=0)
            {
                next=next with{Helpers=new SourceRootHelpersState(bindingHelpers.NextInstanceId,bindingHelpers.NextNativeId,bindingHelpers.MaxPerSeat,
                    bindingHelpers.Instances.Select(h=>adjusted.TryGetValue(h.Birth.InstanceId,out var cursor)?h with{Cursor=cursor}:h).ToArray())};
                result=result with{HelperSteps=corrected.ToArray()};
            }
        }
        var projectiles=scan.Projectiles;
        try
        {
            var births=acts.SelectMany((act,seat)=>act.Effects.Where(e=>e.Kind=="projectile").Select(e=>(Seat:seat,Effect:e,HelperCatch:(int?)null)))
                .Concat((result.HelperSteps??[]).SelectMany(h=>h.Action.Effects.Where(e=>e.Kind=="projectile")
                    .Select(e=>(Seat:h.Birth.Seat,Effect:e,HelperCatch:(int?)(h.OverrideProjectileFrom??throw new InvalidOperationException("Unbound helper projectile birth."))))))
                .ToArray();
            if(births.Length!=0||projectiles!=null)
            {
                if(!airMode)throw new InvalidOperationException("Unlinked projectile host.");
                projectiles=(projectiles??SourceImportedProjectileState.Empty).AdvanceHistory();
                var items=new List<SourceImportedProjectile>(projectiles.Instances);
                int nextId=projectiles.NextId;
                foreach(var birth in births)
                {
                    var root=birth.Seat==0?next.Left:next.Right;
                    if(birth.HelperCatch is int id&&(bufferedCatch?.Wave.Instance!=id||bufferedCatch.Catcher.Seat!=birth.Seat||
                        birth.Effect.State!=bufferedCatch.Target||birth.Effect.Time!=0))
                        throw new InvalidOperationException("Unbound buffered helper launch source.");
                    // Native spawnProjectile captures the creator's multiplier;
                    // idle admitted helper has its own unmodified default 1.
                    items.Add(SourceImportedProjectile.Spawn(nextId++,birth.Seat,_programs[birth.Seat].Actions,birth.Effect,
                        birth.HelperCatch!=null?1f:root.Attack?.Value??1f) with{HelperCatchInstance=birth.HelperCatch});
                }
                if(items.Count>128||items.Any(p=>!p.Valid||!_programs[p.DefinitionSeat].Actions.OwnsProjectileSite(p.Birth)))throw new InvalidOperationException("Unbound projectile state.");
                items=items.Select(p=>p.Move(_programs[p.DefinitionSeat].Actions,_bounds)).Where(p=>p!=null).Select(p=>p!).ToList();
                for(int i=0;i<items.Count;i++)for(int j=i+1;j<items.Count;j++)
                {
                    var pp=items[i];var qq=items[j];
                    if(pp.Seat==qq.Seat||pp.Phase!=SourceImportedProjectilePhase.Active||qq.Phase!=SourceImportedProjectilePhase.Active||
                        !pp.ClashBoxes(_programs[pp.DefinitionSeat].Actions).Any(x=>qq.ClashBoxes(_programs[qq.DefinitionSeat].Actions).Any(y=>Touches(x,y))))continue;
                    SourceImportedProjectile Lose(SourceImportedProjectile p,SourceImportedProjectile other)
                    {
                        if(p.Priority>other.Priority)return p with{Priority=p.Priority-1};
                        projectiles=projectiles.Contact(p.Seat,p.Id,SourceProjectileContactKind.Cancelled);
                        return p with{Hits=0,Phase=SourceImportedProjectilePhase.Cancel};
                    }
                    items[i]=Lose(pp,qq);items[j]=Lose(qq,pp);
                }
                projectiles=projectiles with{NextId=nextId,Instances=items};
            }
        }
        catch(Exception e)when(e is InvalidOperationException or ArgumentException or ArithmeticException){return Stop(SourceImportedRoundStatus.PhysicalBoundary,e.Message);}
        SourceImportedGuardPair? nextGuard=null;
        if(guardMode)
        {
            if(acts.Any(x=>x.Guarding==null))
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Missing native guard flag.");
            nextGuard=new(new(SourceImportedGuardPair.Near(acts[1].After,acts[0].After,airMode)||projectiles?.Near(0,acts[0].After)==true||SourceImportedGuardPair.HelperNear(next,0,acts[0].After,airMode),acts[0].Guarding!.Value,backs[0]),
                new(SourceImportedGuardPair.Near(acts[0].After,acts[1].After,airMode)||projectiles?.Near(1,acts[1].After)==true||SourceImportedGuardPair.HelperNear(next,1,acts[1].After,airMode),acts[1].Guarding!.Value,backs[1]));
        }
        var contacts=new List<SourceImportedContact>();
        IReadOnlyList<SourceCandidateHitBySlot>?[] masks;
        static IEnumerable<SourceActionEffect> MaskEffects(SourceUnifiedRootStep step)=>
            (step.Negative?.HitByWrites??[]).Concat(step.Selection?.HitByWrites??[]).Concat(step.Positive!.Effects);
        try{masks=[SourceCandidateHitBySlot.Advance(before.LeftHitBy,MaskEffects(result.Left!),Freeze(0,scan.Ground,continuity,input.Frame)>0),
                   SourceCandidateHitBySlot.Advance(before.RightHitBy,MaskEffects(result.Right!),Freeze(1,scan.Ground,continuity,input.Frame)>0)];}
        catch(InvalidOperationException e){return Stop(SourceImportedRoundStatus.SourceRefused,e.Message);}
        bool Transformed(SourceActionStep pose)=>pose.Display.Frame.Appearance.Angle!=0f||
            pose.Display.Frame.Appearance.ScaleX!=1f||pose.Display.Frame.Appearance.ScaleY!=1f;
        if((acts.Any(a=>a.After.ActiveHit!=null||a.After.ActiveReversal!=null))&&acts.Any(Transformed))
            return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked transformed source boxes.");
        void Collect(SourceActionEffect hit,SourceActionLocalBox attack,int receiverSeat,SourceActionStep defender,
            Func<int,SourceActionLocalBox,SourceImportedContact> create)
        {
            if(metered&&before.Meters?.At(receiverSeat).Phase==SourceImportedMeterPhase.DizzyPending)return;
            void Scan(IReadOnlyList<SourceActionLocalBox>? boxes,SourceImportedContactLayer? layer)
            {
                if(boxes==null)return;
                for(int j=0;j<boxes.Count;j++)
                {
                    var hurt=World(boxes[j],defender.After);
                    if(Touches(attack,hurt))contacts.Add(create(j,hurt) with{Layer=layer,
                        GuardPointSite=layer==SourceImportedContactLayer.GuardPoint&&defender.Display.Frame.GuardPointRule!=null?
                            new(defender.Display.Animation,defender.Display.AirTime,defender.Display.Element):null});
                }
            }
            if(SourceActionCollision.IsThrow(hit)){Scan(defender.Local.HitHurtBoxes(hit),SourceImportedContactLayer.Throw);return;}
            bool grounded=defender.After.Y==0&&defender.After.Execution.StateType is "S" or "C";
            if(grounded)Scan(defender.Local.GuardPoint,SourceImportedContactLayer.GuardPoint);
            if(grounded&&guardMode&&nextGuard!.At(receiverSeat).Guarding)Scan(defender.Local.Guard,SourceImportedContactLayer.Guard);
            Scan(defender.Local.Hurt,defender.Local.Guard!=null?SourceImportedContactLayer.Body:null);
        }
        SourceImportedHelperCatch? caughtWave=null;
        // A native projectile catcher has an independent vulnerable body,
        // even while idle. Never silently skip its matching projectile contact.
        foreach(var h in result.HelperSteps??[])
        {
            if(h.Action.Destroyed)continue;
            var catcher=next.Helpers?.Instances.SingleOrDefault(x=>x.Birth==h.Birth);
            if(catcher?.HitOverride==null)continue;
            int seat=h.Birth.Seat;
            if(Transformed(h.Action))return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked transformed helper HitOverride boxes.");
            bool TouchesHelper(SourceActionLocalBox box)=>h.Action.Local.Hurt.Any(b=>Touches(box,World(b,h.Action.After)));
            var touching=projectiles?.Instances.Where(p=>p.Seat!=seat&&p.Phase==SourceImportedProjectilePhase.Active&&
                p.Boxes(_programs[p.DefinitionSeat].Actions,true).Any(TouchesHelper)).ToArray()??[];
            // NotHitBy may replace the original positive slot after transfer.
            // A known absolute projectile exclusion is not a new catch.
            var eligible=touching.Where(p=>
            {
                var attr=p.Birth.Values.GetValueOrDefault("attr").Text?.Split(',');
                return attr is not {Length:2}||attr[0].Length!=1||attr[1].Length!=2||
                    catcher.HitBy?.All(m=>m.Allows(attr[0],attr[1]))!=false;
            }).ToArray();
            if(eligible.Length!=0)
            {
                if(catcher.HitOverride is not {ProjectileOnly:true}||next.Explods.Instances.Any(e=>e.Owner.HelperId==catcher.Birth.InstanceId&&e.RootVisual?.RemoveOnGetHit==true)||eligible.Length!=1||caughtWave!=null||!airMode||!continuousMode||ground!=null||bufferedCatch!=null||
                    projectiles?.Instances.Count(p=>p.Phase==SourceImportedProjectilePhase.Active)!=1||
                    catcher.Cursor.Execution.MoveType!="I"||catcher.Cursor.State!=catcher.Birth.EntryState||
                    catcher.HitBy is not {Count:1}||catcher.HitBy[0] is not {Slot:0,Postures:7,Attacks:292,Exclusion:false}||
                    catcher.PendingOverrideInstance!=null||projectiles==null||(projectiles.HelperCatches?.Count??0)>=1024)
                    return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked competing helper projectile catch.");
                var w=eligible[0];var defender=acts[seat];var waveBoxes=w.Boxes(_programs[w.DefinitionSeat].Actions,true);
                if((result.HelperSteps??[]).Any(otherHelper=>otherHelper.Birth!=h.Birth&&otherHelper.Birth.Seat==seat&&!otherHelper.Action.Destroyed&&
                    otherHelper.Action.Local.Hurt.Any(b=>waveBoxes.Any(a=>Touches(a,World(b,otherHelper.Action.After))))))
                    return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked competing helper bodies at projectile catch.");
                // The native root is tested before the helper. Do not spend a
                // projectile on the helper if the root has a competing contact.
                if(defender.Local.Hurt.Concat(defender.Local.Guard??[]).Concat(defender.Local.GuardPoint??[])
                    .Any(b=>waveBoxes.Any(a=>Touches(a,World(b,defender.After))))||
                    defender.After.ActiveHit is {} anti&&anti.Values.GetValueOrDefault("hitflag").Text?.Contains('P')==true&&
                    defender.Local.RootProjectileCancelBoxes.Any(b=>w.RootCancelHurtBoxes(_programs[w.DefinitionSeat].Actions).Any(a=>Touches(a,World(b,defender.After)))))
                    return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked root versus helper projectile priority.");
                var proof=new SourceImportedHelperCatch(input.Frame,w,catcher.Birth,catcher.HitOverride,
                    h.Action.Display.Animation,h.Action.Display.AirTime,h.Action.Display.Element,h.Action.After.X,h.Action.After.Y,h.Action.After.Facing);
                if(!BoundHelperCatch(proof))
                    return Stop(SourceImportedRoundStatus.ContactPending,"Unbound native helper projectile catch geometry or operands.");
                caughtWave=proof;
                var hs=next.Helpers!;
                next=next with{Helpers=new SourceRootHelpersState(hs.NextInstanceId,hs.NextNativeId,hs.MaxPerSeat,
                    hs.Instances.Select(x=>x.Birth==catcher.Birth?x with{PendingOverrideInstance=w.Instance}:x).ToArray())};
                projectiles=projectiles.Contact(w.Seat,w.Id,SourceProjectileContactKind.Hit) with{
                    Instances=projectiles.Instances.Select(p=>p.Instance==w.Instance?p with{Hits=0,Phase=SourceImportedProjectilePhase.Hit}:p).ToArray(),
                    HelperCatches=(projectiles.HelperCatches??[]).Append(proof).ToArray()};
            }
            var root=acts[1-seat];
            if(root.After.ActiveHit is {} incoming&&incoming.Values.TryGetValue("attr",out var incomingAttr)&&
                incomingAttr.Text is {Length:4} attrText&&attrText[3]=='P'&&root.Local.HitAttackBoxes(incoming).Any(b=>TouchesHelper(World(b,root.After))))
                return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked root projectile-attribute contact with helper HitOverride.");
        }
        // A live helper owns its independent activation and AIR. Do not
        // alias it to the root HitDef or a projectile instance. Until its
        // contact settlement host is linked, report genuine contact atomically.
        foreach(var h in result.HelperSteps??[])
        {
            if(h.Action.Destroyed||h.Action.After.Execution.MoveType!="A"||h.Action.After.ActiveHit is not {} hit||h.Action.After.CurrentHit==null)continue;
            int seat=h.Birth.Seat;
            if(continuity?.ConsumedHelper(h.Birth,h.Action.After,hit,ground)==true)continue;
            if(Transformed(h.Action)||acts.Any(Transformed))return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked transformed helper boxes.");
            var defender=acts[1-seat];
            var attackBoxes=h.Action.Local.HitAttackBoxes(hit);
            for(int i=0;i<attackBoxes.Count;i++)
            {
                var box=World(attackBoxes[i],h.Action.After);
                Collect(hit,box,1-seat,defender,(j,hurt)=>new(input.Frame,seat,1-seat,h.Action.After.Identity,defender.After.Identity,
                    h.Action.After.State,h.Action.Display.Element,defender.Display.Element,i,j,box,hurt,hit,h.Action.After.HitState.ReceiverState,masks[1-seat]){Helper=h.Birth});
                if((result.HelperSteps??[]).Any(o=>o.Birth.Seat!=seat&&!o.Action.Destroyed&&o.Action.Local.Hurt.Any(b=>Touches(box,World(b,o.Action.After))))||
                   projectiles?.Instances.Any(p=>p.Seat!=seat&&p.Phase==SourceImportedProjectilePhase.Active&&p.Boxes(_programs[p.DefinitionSeat].Actions,false).Any(b=>Touches(box,b)))==true)
                    return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked helper/object contact.",contacts.AsReadOnly());
            }
        }
        if(contacts.Count!=0&&(!airMode||continuity==null))return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked independent helper-hit settlement.",contacts.AsReadOnly());
        // Native ReversalDef is checked before ordinary HitDefs. Match attack
        // boxes against attack boxes; a hurt-box touch alone is not a counter.
        bool reversedNow=false;
        for(int seat=0;seat<2;seat++)
        {
            var counter=acts[seat];var target=acts[1-seat];
            if(counter.After.ActiveReversal is not {} reversal||target.After.ActiveHit is not {} victim||
                target.After.CurrentHit==null||!SourceImportedReversalReceipt.Matches(reversal,victim)||
                !(counter.Local.Reversal??counter.Local.Attack).Any(x=>target.Local.HitAttackBoxes(victim).Any(y=>Touches(World(x,counter.After),World(y,target.After)))))continue;
            if(!airMode||continuity==null||ground is {Recovered:false}||reversedNow||continuity.Freeze(0,input.Frame)>0||continuity.Freeze(1,input.Frame)>0||
                counter.After.Execution.MoveType!="A"||target.After.Execution.MoveType!="A"||counter.After.Y!=0||target.After.Y!=0||
                target.After.InheritedHit!=null||projectiles?.Instances.Any(p=>p.Phase==SourceImportedProjectilePhase.Active)==true)
                return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked overlapping root reversal.");
            var bank=_programs[seat].Actions;
            if(!bank.OwnsReversal(reversal)||continuity.Consumed(1-seat,ActorId(seat),target.After,victim,ground))continue;
            int Pause(string key)=>Math.Max(1,reversal.Values.GetValueOrDefault(key).AsInt+(bank.UsesMugen1HitPause?1:0))-1;
            int cf=Pause("hitpauseattacker"),tf=Pause("hitpausedefender");
            if(cf>3600||tf>3600||_programs.Any(p=>p.Actions.Profile.HitPauseInput==null)||
                (continuity.Reversals?.Count??0)>=1024)
                return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked reversal clocks.");
            var receipt=new SourceImportedReversalReceipt(input.Frame,seat,counter.After.Identity,target.After.Identity,
                counter.After.Execution.StartedFrame,reversal,target.After.Execution.StartedFrame,victim,cf,tf);
            var counts=counter.After.HitCounts??throw new InvalidOperationException("Unknown reversal hit counts.");
            SourceActionCursor ca;
            if(reversal.Values.ContainsKey("p1stateno"))
            {
                if(!bank.OwnsReversalTransfer(reversal)||counter.After.Execution.StateType!="S")
                    return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked root reversal destination.");
                try{ca=bank.PrepareReversalEntry(counter.After,reversal);}
                catch(ArgumentException e){return Stop(SourceImportedRoundStatus.ContactPending,e.Message);}
            }
            else ca=counter.After with{ActiveReversal=null,HitCounts=counts with{UniqueHits=checked(counts.UniqueHits+1)}};
            SourceActionCursor ta=target.After with{ActiveHit=null,InheritedHit=null,Execution=target.After.Execution with{ActiveHitDef=-1,EvaluatedHitDef=null}};
            acts[seat]=counter with{After=ca};acts[1-seat]=target with{After=ta};
            var cr=seat==0?next.Left:next.Right;var tr=seat==0?next.Right:next.Left;
            cr=cr with{Action=ca};tr=tr with{Action=ta};next=seat==0?next with{Left=cr,Right=tr}:next with{Left=tr,Right=cr};
            continuity=continuity.WithContact(seat,new(1,0,0)).WithContact(1-seat,new(0,0,1)) with{Reversals=(continuity.Reversals??[]).Append(receipt).ToArray()};
            ground=null;
            reversedNow=true;
        }
        for(int seat=0;seat<2;seat++)
        {
            var attacker=acts[seat];var defender=acts[1-seat];
            if(attacker.After.ActiveHit is not {} hit||attacker.After.CurrentHit==null)continue;
            bool consumed=continuity?.Consumed(seat,ActorId(1-seat),attacker.After,hit,ground)??(ground?.SameActivation(seat,attacker.After,hit)==true);
            var attackBoxes=attacker.Local.HitAttackBoxes(hit);
            for(int i=0;i<attackBoxes.Count;i++)
            {
                var attack=World(attackBoxes[i],attacker.After);
                if(!consumed)Collect(hit,attack,1-seat,defender,(j,hurt)=>new(input.Frame,seat,1-seat,attacker.After.Identity,defender.After.Identity,
                    attacker.After.State,attacker.Display.Element,defender.Display.Element,i,j,attack,hurt,hit,attacker.After.HitState.ReceiverState,masks[1-seat]));
                if(result.HelperSteps?.Any(h=>h.Birth.Seat!=seat&&
                    h.Action.Local.HitHurtBoxes(hit).Any(box=>Touches(attack,World(box,h.Action.After))))==true)
                    return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked helper contact.",contacts.AsReadOnly());
            }
        }
        foreach(var projectile in projectiles?.Instances??[])
        {
            var other=acts[1-projectile.Seat];
            if(projectile.Phase==SourceImportedProjectilePhase.Active&&other.After.ActiveHit is {} anti&&anti.Values.TryGetValue("hitflag",out var flag)&&flag.Text?.Contains('P')==true&&
                other.Local.RootProjectileCancelBoxes.Any(x=>projectile.RootCancelHurtBoxes(_programs[projectile.DefinitionSeat].Actions).Any(y=>Touches(World(x,other.After),y))))
            {
                if(!airMode||projectiles==null||other.After.Execution.MoveType!="A"||other.After.InheritedHit!=null||
                    anti.Values.ContainsKey("p1stateno")||(projectiles.RootCancels?.Count??0)>=1024)
                    return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked root anti-projectile operands.",contacts.AsReadOnly());
                var sourceBank=_programs[projectile.DefinitionSeat].Actions;
                if(other.Display.Frame.ProjectileReflect&&sourceBank.ReadAir(projectile.Animation,projectile.Clock).Pose.Frame.ProjectileReflectable)
                {
                    if(projectile.ReflectedFrame!=null||projectile.Facing!=-other.After.Facing||projectile.Vx<=0||
                        (projectiles.Reflections?.Count??0)>=1024||other.After.BorrowedAnimation!=null||other.After.BorrowedStateOwner!=null||
                        other.Display.Frame.Appearance.ScaleX!=1||other.Display.Frame.Appearance.ScaleY!=1||other.Display.Frame.Appearance.Angle!=0)
                        return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked repeated or transformed authored reflection.",contacts.AsReadOnly());
                    var proof=new SourceImportedProjectileReflection(projectile.Instance,input.Frame,projectile.Seat,projectile.Owner,other.After.Identity,
                        projectile.Birth,anti,projectile.Animation,projectile.Clock,projectile.X,projectile.Y,projectile.Facing,
                        other.Display.Animation,other.Display.AirTime,other.Display.Element,other.After.X,other.After.Y,other.After.Facing,other.After.Execution.StartedFrame);
                    if(!BoundReflection(proof))return Stop(SourceImportedRoundStatus.ContactPending,"Unbound authored reflection geometry.",contacts.AsReadOnly());
                    var reflected=projectile with{Seat=1-projectile.Seat,Owner=other.After.Identity,Facing=-projectile.Facing,
                        ReflectedFrame=input.Frame,OriginalOwner=projectile.Owner};
                    projectiles=projectiles with{Instances=projectiles.Instances.Select(p=>p.Instance==projectile.Instance?reflected:p).ToArray(),
                        Reflections=(projectiles.Reflections??[]).Append(proof).ToArray()};
                    continue;
                }
                var cancel=new SourceImportedRootProjectileCancel(input.Frame,1-projectile.Seat,other.After.Identity,
                    projectile.Instance,projectile.Seat,anti,other.After.Execution.StartedFrame)
                    {Geometry=new(projectile.DefinitionSeat,projectile.DefinitionOwner,projectile.Birth,projectile.Animation,projectile.Clock,
                        projectile.X,projectile.Y,projectile.Facing,other.Display.Animation,other.Display.AirTime,other.Display.Element,
                        other.After.X,other.After.Y,other.After.Facing)};
                if(!BoundCancel(cancel))return Stop(SourceImportedRoundStatus.ContactPending,"Unbound authored cancellation geometry.",contacts.AsReadOnly());
                projectiles=projectiles.Contact(projectile.Seat,projectile.Id,SourceProjectileContactKind.Cancelled) with{
                    Instances=projectiles.Instances.Select(p=>p.Instance==projectile.Instance?p with{Hits=0,Phase=SourceImportedProjectilePhase.Cancel}:p).ToArray(),
                    RootCancels=(projectiles.RootCancels??[]).Append(cancel).ToArray()};
                continue;
            }

            if(projectile.Phase!=SourceImportedProjectilePhase.Active)continue;
            var defender=acts[1-projectile.Seat];
            var boxes=projectile.Boxes(_programs[projectile.DefinitionSeat].Actions,true);
            for(int i=0;i<boxes.Count;i++)
                Collect(projectile.Birth,boxes[i],1-projectile.Seat,defender,(j,hurt)=>new(input.Frame,projectile.Seat,1-projectile.Seat,projectile.Owner,defender.After.Identity,
                    projectile.Birth.State,_programs[projectile.DefinitionSeat].Actions.ReadAir(projectile.Animation,projectile.Clock).Pose.Element,defender.Display.Element,i,j,boxes[i],hurt,projectile.Birth,null,masks[1-projectile.Seat]){Projectile=projectile});
        }
        if(caughtWave!=null&&(contacts.Count!=0||ground!=null||reversedNow))
            return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked simultaneous helper catch and other reception.");
        IReadOnlyList<SourceImportedContactDecision>? decisions=null;
        SourceImportedThrowCapture? throwCapture=null;
        var throwContacts=contacts.Where(x=>x.Layer==SourceImportedContactLayer.Throw).ToArray();
        // An authored zero-damage ordinary strike can capture on hit, but is
        // guardable and is not a throw attribute. Only uncontested body hits
        // against an idle standing victim enter this separate captured route.
        if(throwContacts.Length==0&&contacts.Count!=0&&contacts.All(x=>x.Layer is null or SourceImportedContactLayer.Body&&
            x.AttackerSeat==contacts[0].AttackerSeat&&x.Activation==contacts[0].Activation&&x.Projectile==null&&x.Helper==null)&&
            (SourceActionBank.IsGroundStrikingCapture(contacts[0].Activation)||_programs[contacts[0].AttackerSeat].Actions.OwnsGroundGuardableStateTransfer(contacts[0].Activation))&&
            acts[contacts[0].ReceiverSeat].After.Execution is {MoveType:"I",StateType:"S"}&&
            !backs[contacts[0].ReceiverSeat]&&nextGuard?.At(contacts[0].ReceiverSeat).Guarding!=true)
            throwContacts=contacts.ToArray();
        bool mixedThrowWins=false;
        bool throwMeterReady=before.Meters is not {} throwMeters||!throwMeters.Left.InputLocked&&!throwMeters.Right.InputLocked;
        if(throwContacts.Length!=0&&throwContacts.Length!=contacts.Count&&airMode&&throwMeterReady&&continuity!=null&&continuity.Reversals==null&&continuity.AllProofCount<SourceImportedRoundContinuity.ThrowProofLimit&&continuity.Freeze(0,input.Frame)==0&&continuity.Freeze(1,input.Frame)==0&&ground==null)
        {
            var candidate=throwContacts[0];var thrower=acts[candidate.AttackerSeat];var victim=acts[candidate.ReceiverSeat];
            if(contacts.All(x=>x.Projectile==null&&x.Helper==null&&
                (x.AttackerSeat==candidate.AttackerSeat?x.Layer==SourceImportedContactLayer.Throw&&x.Activation==candidate.Activation:
                    x.Layer is null or SourceImportedContactLayer.Body&&x.Activation==victim.After.ActiveHit&&x.Proposal==null))&&
                victim.After.ActiveHit is {} counter&&SimpleThrowCounter(victim.After,_programs[candidate.ReceiverSeat].Actions,counter)&&
                NormalThrowOperands(candidate.Activation)&&thrower.After.ActiveHit==candidate.Activation)
            {
                try
                {
                    var ab=_programs[candidate.AttackerSeat].Actions;var db=_programs[candidate.ReceiverSeat].Actions;
                    var proof=new SourceImportedThrowCapture(input.Frame,candidate.AttackerSeat,thrower.After,victim.After,
                        thrower.Display.AirTime,thrower.Display.Element,victim.Display.AirTime,victim.Display.Element,candidate.AttackIndex,candidate.HurtIndex,candidate.Attack,candidate.Hurt)
                        {ReceiverInitialFreeze=NativeThrowFreeze(candidate.Activation,ab)};
                    var pa=ab.PrepareThrowEntry(thrower.After,ab,candidate.Activation,false);var pb=db.PrepareThrowEntry(victim.After,ab,candidate.Activation,true);
                    mixedThrowWins=BoundThrow(proof,candidate.AttackerSeat==0?pa:pb,candidate.AttackerSeat==0?pb:pa,masks[0],masks[1]);
                }
                catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return Stop(SourceImportedRoundStatus.ContactPending,e.Message,contacts.AsReadOnly());}
            }
        }
        if(throwContacts.Length!=0&&(throwContacts.Length==contacts.Count||mixedThrowWins))
        {
            var c=throwContacts[0];var thrower=acts[c.AttackerSeat];var victim=acts[c.ReceiverSeat];
            if(!live||!resolve||!airMode||!throwMeterReady||ground!=null||continuity==null||continuity.Reversals!=null||continuity.AllProofCount>=SourceImportedRoundContinuity.ThrowProofLimit||continuity.Freeze(0,input.Frame)>0||continuity.Freeze(1,input.Frame)>0||reversedNow||
                throwContacts.Any(x=>x.AttackerSeat!=c.AttackerSeat||x.Activation!=c.Activation||x.Projectile!=null||x.Helper!=null)||
                projectiles?.Instances.Count>0||next.Helpers?.Instances.Any(h=>h.Cursor.ActiveHit!=null||h.Cursor.ActiveReversal!=null)==true||
                !NormalThrowOperands(c.Activation,allowSpecial:throwContacts.Length==contacts.Count&&victim.After.Execution.MoveType=="I"&&victim.After.Execution.StateType=="S")||thrower.After.InheritedHit!=null||thrower.After.ActiveReversal!=null||victim.After.ActiveReversal!=null||
                thrower.After.ActiveHit!=c.Activation||victim.After.Execution.MoveType is not ("I" or "A")||victim.After.Execution.MoveType=="A"&&victim.After.ActiveHit is {} counter&&!SimpleThrowCounter(victim.After,_programs[c.ReceiverSeat].Actions,counter))
                return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked normal throw capture operands.",contacts.AsReadOnly());
            var proof=new SourceImportedThrowCapture(input.Frame,c.AttackerSeat,thrower.After,victim.After,
                thrower.Display.AirTime,thrower.Display.Element,victim.Display.AirTime,victim.Display.Element,c.AttackIndex,c.HurtIndex,c.Attack,c.Hurt){ReceiverInitialFreeze=NativeThrowFreeze(c.Activation,_programs[c.AttackerSeat].Actions),AttackerInitialFreeze=NativeThrowIssuerFreeze(c.Activation,_programs[c.AttackerSeat].Actions)};
            if(!proof.Valid)return Stop(SourceImportedRoundStatus.ContactPending,"Unproved normal throw capture pose.",contacts.AsReadOnly());
            if(!ThrowEligible(proof,masks[c.ReceiverSeat]))decisions=[new(SourceImportedContactKind.Miss,"Native throw hitflag or HitBy excludes capture.")];
            else
            {
                try
                {
                    var ab=_programs[c.AttackerSeat].Actions;var db=_programs[c.ReceiverSeat].Actions;
                    var pa=ab.PrepareThrowEntry(thrower.After,ab,c.Activation,false);var pb=db.PrepareThrowEntry(victim.After,ab,c.Activation,true);
                    var capturedLeft=c.AttackerSeat==0?pa:pb;var capturedRight=c.AttackerSeat==0?pb:pa;
                    if(!BoundThrow(proof,capturedLeft,capturedRight,masks[0],masks[1]))
                        return Stop(SourceImportedRoundStatus.ContactPending,"Unbound normal throw capture source.",contacts.AsReadOnly());
                    next=next with{Left=next.Left with{Action=capturedLeft},Right=next.Right with{Action=capturedRight}};
                    throwCapture=proof;
                    if(SourceActionBank.GroundGuardableStateTransferOperands(proof.Hit))continuity=continuity.WithContact(c.AttackerSeat,new(1,0,0));
                    if(mixedThrowWins)decisions=[new(SourceImportedContactKind.Miss,"Native normal counterattack excluded or defeated by throw priority.")];
                }
                catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException)
                {return Stop(SourceImportedRoundStatus.ContactPending,e.Message,contacts.AsReadOnly());}
            }
        }
        else if(contacts.Count!=0&&continuity?.WinnerSeat==null)
        {
            if(scan.Ground is {Recovered:true,AttackerFreeze:>0})return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked new contact during residual attacker hitpause.",contacts.AsReadOnly());
            if(continuity?.GuardPointProof is {Payment.Receipt.RetainedGuardPoint:true} pendingGp&&(pendingGp.Freeze(0,input.Frame)>0||pendingGp.Freeze(1,input.Frame)>0))
                return Stop(SourceImportedRoundStatus.ContactPending,"Competing contact during independent GP freeze.",contacts.AsReadOnly());
            if(ground!=null&&!continuousMode)return Stop(SourceImportedRoundStatus.ContactPending,"Further contacts require native target history and continuation.",contacts.AsReadOnly());
            if(!resolve)return Stop(SourceImportedRoundStatus.ContactPending,"Source box overlap requires hit/guard and receiver settlement.",contacts.AsReadOnly());
            var candidates=contacts.GroupBy(c=>(c.AttackerSeat,c.Projectile?.Instance,c.Helper?.InstanceId,c.Activation.State,c.Activation.Site,c.Activation.Time)).ToArray();
            var roots=new[]{next.Left,next.Right};
            bool continued=continuousMode&&ground is {Recovered:false};
            SourceActionEffect? priorityDefeated=null;
            SourceImportedContactDecision? priorityWinner=null,priorityMiss=null;
            int selected=0;
            bool soloGuardPoint=false;
            if(airMode&&!continued&&continuity!=null&&candidates.Length==1&&
                candidates[0].FirstOrDefault(x=>x.Layer==SourceImportedContactLayer.GuardPoint&&x.GuardPointSite!=null&&x.Helper==null&&x.Projectile==null) is {} gp&&
                roots[gp.ReceiverSeat].Action.ActiveHit is {} counter&&SimpleThrowCounter(roots[gp.ReceiverSeat].Action,_programs[gp.ReceiverSeat].Actions,counter))
            {
                var from=acts[gp.ReceiverSeat];var to=acts[gp.AttackerSeat];
                bool reverse=from.Local.HitAttackBoxes(counter).Any(x=>to.Local.HitHurtBoxes(counter).Any(y=>Touches(World(x,from.After),World(y,to.After))));
                if(!reverse)
                {
                    var check=SourceImportedContactResolver.Resolve(gp,roots[gp.AttackerSeat],roots[gp.ReceiverSeat],_programs[gp.AttackerSeat].Actions,
                        _programs[gp.ReceiverSeat].Actions,gp.ReceiverSeat==0?input.Left:input.Right,false,continuity.Life(gp.ReceiverSeat),airToGround:true,metered:metered);
                    soloGuardPoint=check.Receipt is {GuardPoint:true,Guarded:true};
                }
            }
            bool contested=candidates.Length==2||candidates.Length==1&&!soloGuardPoint&&
                candidates[0].Any(c=>c.Projectile==null&&c.Helper==null&&roots[c.ReceiverSeat].Action.ActiveHit!=null&&roots[c.ReceiverSeat].Action.Execution.MoveType=="A");
            if(contested||candidates.Length!=1)
            {
                SourceImportedRoundStep PendingPriority()=>Stop(SourceImportedRoundStatus.ContactPending,"Unlinked simultaneous hit priority.",contacts.AsReadOnly())
                    with{Decisions=[new(SourceImportedContactKind.Unlinked,"Competing root attacks.")]};
                // A new, unconsumed activation is independent of an already
                // recovered exchange; a pending or frozen exchange is not.
                bool historyReady=continuity!=null&&ground==null&&
                    (before.Ground is null or {Paid:true,Recovered:true,AttackerFreeze:0})&&
                    (continuity.Paid.LastOrDefault() is not {} lastPaid||roots.All(r=>r.Action.Execution.StartedFrame>lastPaid.Receipt.Frame));
                if(candidates.Length>2||!live||!airMode||continued||!historyReady||continuity==null||reversedNow||
                    candidates.Any(g=>g.Any(x=>x.Projectile!=null||x.Helper!=null||x.Layer is not (null or SourceImportedContactLayer.Body or SourceImportedContactLayer.Throw)||x.Proposal!=null&&x.Layer!=SourceImportedContactLayer.Throw))||
                    roots.Any(r=>r.Action.InheritedHit!=null||r.Action.ActiveReversal!=null||r.Action.BorrowedStateOwner!=null||r.Action.BorrowedAnimation!=null||
                        r.Action.Y!=0||r.Action.Execution.StateType is not ("S" or "C")||r.Action.Execution.MoveType!="A"||
                        r.Action.HitCounts is not {Hits:0,Guards:0,UniqueHits:0})||
                    Enumerable.Range(0,2).Any(seat=>Freeze(seat,scan.Ground,continuity,input.Frame)>0||
                        guardMode&&nextGuard!.At(seat).Guarding||metered&&before.Meters?.At(seat).Phase==SourceImportedMeterPhase.DizzyPending))
                    return PendingPriority();
                bool SimpleRoot(int seat)
                {
                    var a=roots[seat].Action;var bank=_programs[seat].Actions;
                    if(a.ActiveHit is not {} hit||a.CurrentHit is not {Fault:SourceHitDefFault.None}||
                        !bank.OwnsRootHit(hit)||continuity.Consumed(seat,ActorId(1-seat),a,hit,ground))return false;
                    var v=hit.Values;
                    return NormalThrowOperands(hit)||SimpleThrowCounter(a,bank,hit);
                }
                if(!SimpleRoot(0)||!SimpleRoot(1))return PendingPriority();
                var pair=candidates.Select(g=>g.First()).ToArray();
                if(pair.Length==2&&pair[0].AttackerSeat==pair[1].AttackerSeat)return PendingPriority();
                SourceImportedContactDecision Probe(SourceImportedContact candidate)
                {
                    var a=roots[candidate.AttackerSeat];var d=roots[candidate.ReceiverSeat];
                    var bank=_programs[candidate.AttackerSeat].Actions;
                    if(a.Action.ActiveHit!=candidate.Activation)
                        return new(SourceImportedContactKind.Unlinked,"Unproved simple grounded countercheck.");
                    return SourceImportedContactResolver.Resolve(candidate,a,d,bank,_programs[candidate.ReceiverSeat].Actions,
                        candidate.ReceiverSeat==0?input.Left:input.Right,guardMode?nextGuard!.At(candidate.ReceiverSeat).Guarding:null,
                        continuity.Life(candidate.ReceiverSeat),airToGround:airMode,metered:metered,
                        suppressDizzy:before.Meters?.At(candidate.ReceiverSeat) is {Phase:SourceImportedMeterPhase.Dizzy} or {DizzyRearm:true},
                        priorityDefeated:d.Action.ActiveHit);
                }
                bool Qualified(SourceImportedContactDecision d)=>d.Kind==SourceImportedContactKind.Hit&&
                    d.Receipt is {Guarded:false,Fall:false,YVelocity:0,ReceiverState:5000 or 5010,ReceiverLifeAfter:>0};
                bool Excluded(SourceImportedContactDecision d)=>d.Kind==SourceImportedContactKind.Miss&&
                    (d.Reason is "Native first-contact hitflag excludes receiver posture/history." or "Native receiver HitBy slot excludes attack.");
                int throwing=Array.FindIndex(pair,c=>c.Layer==SourceImportedContactLayer.Throw);
                var proofs=pair.Select(Probe).ToArray();
                if(throwing>=0)
                {
                    if(pair.Length!=2||!throwMeterReady||!NormalThrowOperands(pair[throwing].Activation))return PendingPriority();
                    int strikeIndex=1-throwing;var th=pair[throwing];
                    if(!Qualified(proofs[strikeIndex]))return PendingPriority();
                    int throwPriority=th.Activation.Values.TryGetValue("priority",out var p)?p.AsInt:4;
                    if(throwPriority>proofs[strikeIndex].Receipt!.Priority)return PendingPriority();
                    selected=strikeIndex;
                    priorityMiss=new(SourceImportedContactKind.Miss,"Qualified normal HIT defeats a same/lower priority MISS throw.");
                }
                else if(pair.Length==1)
                {
                    if(!Qualified(proofs[0]))return PendingPriority();
                    int reverse=pair[0].ReceiverSeat;
                    var from=acts[reverse];var to=acts[1-reverse];var hit=roots[reverse].Action.ActiveHit!;
                    // Recheck actual reverse attack/hurt geometry. The absence of a
                    // collected candidate alone cannot prove a miss.
                    if(from.Local.HitAttackBoxes(hit).Any(x=>to.Local.HitHurtBoxes(hit).Any(y=>Touches(World(x,from.After),World(y,to.After)))))
                        return PendingPriority();
                    priorityMiss=new(SourceImportedContactKind.Miss,"Native counterattack geometry misses.");
                }
                else if(proofs.All(Qualified))
                {
                    if(proofs[0].Receipt!.Priority==proofs[1].Receipt!.Priority)
                        return TryBeginTrade(before,input,contacts,next,masks,continuity,pair,proofs,metered,result,projectiles);
                    selected=proofs[0].Receipt!.Priority>proofs[1].Receipt!.Priority?0:1;
                    priorityMiss=new(SourceImportedContactKind.Miss,"Lower priority lost a qualified native countercheck.");
                }
                else if(Qualified(proofs[0])&&Excluded(proofs[1])||Qualified(proofs[1])&&Excluded(proofs[0]))
                {
                    selected=Qualified(proofs[0])?0:1;
                    priorityMiss=proofs[1-selected];
                }
                else return PendingPriority();
                priorityWinner=proofs[selected];
                priorityDefeated=roots[pair[selected].ReceiverSeat].Action.ActiveHit;
            }
            var layers=candidates[selected];
            var c=layers.OrderBy(x=>x.Layer==SourceImportedContactLayer.GuardPoint?0:x.Layer==SourceImportedContactLayer.Guard?1:2).First();
            bool conditionalHelperRepeatCandidate=continued&&c.Projectile==null&&c.Helper!=null&&ground is {Paid:true,Recovered:false} priorHelper&&
                SourceImportedGroundExchange.IsConditionalHelperHold(priorHelper.Receipt)&&priorHelper.Receipt.Helper==c.Helper&&
                priorHelper.Receipt.AttackerSeat==c.AttackerSeat&&priorHelper.Receipt.ReceiverSeat==c.ReceiverSeat&&
                _programs[c.AttackerSeat].Actions.OwnsConditionalHelperReceiverEffect(c.Activation)&&
                _programs[c.AttackerSeat].Actions.ConditionalHelperPostureTargets(c.Activation.State,c.Activation.Site) is {} repeatPair&&
                repeatPair.Ground==priorHelper.Receipt.ReceiverState;
            if((c.Projectile!=null||c.Helper!=null)&&continued&&!conditionalHelperRepeatCandidate)return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked projectile overlapping ongoing reaction.",contacts.AsReadOnly());
            // Native Char.actionRun pays and clears the previous pending damage
            // after controllers/position update and before the collision phase.
            // A distinct root HitDef may therefore connect on the very same
            // logical tick that the previous reception is paid.
            bool denseRoot=airMode&&scan.Ground is {Paid:false,Recovered:false,AttackerFreeze:0,Receipt:{Guarded:false,GuardPoint:false,Helper:null,ProjectileInstance:null}} pending&&
                ground is {Paid:true,Recovered:false,AttackerFreeze:0} paidNow&&paidNow.Receipt==pending.Receipt&&pending.Receipt.Frame+1==input.Frame&&
                pending.Receipt.AttackerSeat==c.AttackerSeat&&pending.Receipt.ReceiverSeat==c.ReceiverSeat&&
                c.Projectile==null&&c.Helper==null&&c.Layer is null or SourceImportedContactLayer.Body&&candidates.Length==1&&
                scan.Continuity is {} previousHistory&&continuity is {} paidHistory&&paidHistory.Paid.Count==previousHistory.Paid.Count+1&&
                paidHistory.Paid[^1]==SourceImportedPaidContact.From(pending,ActorId(c.ReceiverSeat))&&
                !pending.SameActivation(c.AttackerSeat,roots[c.AttackerSeat].Action,c.Activation)&&
                c.Activation.Values.TryGetValue("id",out var denseId)&&denseId.AsInt!=pending.Receipt.HitDefId&&
                _programs[c.AttackerSeat].Actions.OwnsRootHit(c.Activation)&&
                preActions[c.ReceiverSeat].ReactionEntryPending&&preActions[c.ReceiverSeat].BorrowedStateOwner==null&&
                preActions[c.ReceiverSeat].Execution.MoveType=="H"&&
                (preActions[c.ReceiverSeat].Execution.StateType is "S" or "C"&&preActions[c.ReceiverSeat].Y==0||
                 preActions[c.ReceiverSeat].Execution.StateType=="A"&&preActions[c.ReceiverSeat].State==5020&&
                 pending.Receipt is {ReceiverState:5020,ReceiverY:<=0,AirType:1 or 2}&&
                 pending.Receipt.ReceiverStateOwner==preActions[c.ReceiverSeat].Identity&&
                 preActions[c.ReceiverSeat].Y<=0&&roots[c.ReceiverSeat].Action.Execution.StateType=="A"&&roots[c.ReceiverSeat].Action.Y<=0)&&
                roots[c.ReceiverSeat].Action.Execution.MoveType=="H"&&roots[c.ReceiverSeat].Action.BorrowedStateOwner==null;
            bool denseConditionalHelper=conditionalHelperRepeatCandidate&&scan.Ground is {Paid:false,Recovered:false,AttackerFreeze:0} pendingHelperContact&&
                ground is {Paid:true,Recovered:false,AttackerFreeze:0} paidHelperNow&&paidHelperNow.Receipt==pendingHelperContact.Receipt&&
                pendingHelperContact.Receipt.Frame+1==input.Frame&&
                (c.Activation.Site!=pendingHelperContact.ActivationSite||c.Activation.State!=pendingHelperContact.ActivationState)&&candidates.Length==1&&
                scan.Pair.Helpers?.Instances.SingleOrDefault(h=>h.Birth==c.Helper) is {} priorHelperInstance&&
                priorHelperInstance.Cursor.ActiveHit is {} priorHelperActivation&&priorHelperActivation.State==pendingHelperContact.ActivationState&&
                priorHelperActivation.Site==pendingHelperContact.ActivationSite&&priorHelperActivation.Time==pendingHelperContact.ActivationTime&&
                result.HelperSteps?.Count(h=>h.Birth==c.Helper&&h.Action.After.ActiveHit==c.Activation)==1&&
                scan.Continuity is {} previousHelperHistory&&continuity is {} paidHelperHistory&&
                paidHelperHistory.Paid.Count==previousHelperHistory.Paid.Count+1&&
                paidHelperHistory.Paid[^1]==SourceImportedPaidContact.From(pendingHelperContact,ActorId(c.ReceiverSeat))&&
                preActions[c.ReceiverSeat].ReactionEntryPending&&preActions[c.ReceiverSeat].State==pendingHelperContact.Receipt.ReceiverState&&
                preActions[c.ReceiverSeat].BorrowedStateOwner==pendingHelperContact.Receipt.AttackerOwner;
            if(continued&&(!denseRoot&&!denseConditionalHelper&&scan.Ground is not {Paid:true,AttackerFreeze:0}||ground!.Receipt.AttackerSeat!=c.AttackerSeat))
                return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked competing or unpaid continuous reception.",contacts.AsReadOnly());
            if(continuousMode&&continuity!.Paid.Count>=1024)return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Continuous history budget reached.",contacts.AsReadOnly());
            bool reversedReceiver=airMode&&!continued&&continuity?.Contact(c.ReceiverSeat).Reversed>0&&
                continuity.Reversals?.LastOrDefault() is {} last&&last.CounterSeat==c.AttackerSeat&&
                last.TargetStarted==roots[c.ReceiverSeat].Action.Execution.StartedFrame&&continuity.Freeze(c.ReceiverSeat,input.Frame)==0&&
                roots[c.ReceiverSeat].Action.ActiveHit==null&&roots[c.ReceiverSeat].Action.ActiveReversal==null;
            var helper=c.Helper==null?null:next.Helpers?.Instances.SingleOrDefault(h=>h.Birth==c.Helper);
            if(c.Helper!=null&&helper==null)return Stop(SourceImportedRoundStatus.ContactPending,"Unbound independent helper.",contacts.AsReadOnly());
            SourceImportedContactDecision ResolveLayer(SourceImportedContact c)=>SourceImportedContactResolver.Resolve(c,roots[c.AttackerSeat],roots[c.ReceiverSeat],
                _programs[c.AttackerSeat].Actions,_programs[c.ReceiverSeat].Actions,c.ReceiverSeat==0?input.Left:input.Right,guardMode?nextGuard!.At(c.ReceiverSeat).Guarding:null,
                continuity?.Life(c.ReceiverSeat),continued,continued&&ground!.Receipt.Guarded,airMode,continued?ground!.Receipt:null,metered,before.Meters?.At(c.ReceiverSeat) is {Phase:SourceImportedMeterPhase.Dizzy} or {DizzyRearm:true},reversedReceiver,helper,c.Projectile==null?null:_programs[c.Projectile.DefinitionSeat].Actions);
            var decision=priorityWinner??ResolveLayer(c);
            if(c.Layer==SourceImportedContactLayer.GuardPoint&&decision.Kind==SourceImportedContactKind.Miss&&
                layers.FirstOrDefault(x=>x.Layer==SourceImportedContactLayer.Guard) is {} guardCandidate)
            {c=guardCandidate;decision=ResolveLayer(c);}
            if(c.Layer is SourceImportedContactLayer.Guard or SourceImportedContactLayer.GuardPoint&&decision.Kind==SourceImportedContactKind.Miss&&
                layers.FirstOrDefault(x=>x.Layer is null or SourceImportedContactLayer.Body) is {} body)
            {c=body;decision=ResolveLayer(c);}
            bool borrowedHold=false;
            if(airMode&&live&&continuousMode&&continuity!=null&&!continued&&decision.Receipt is {} holdReceipt&&decision.Kind==SourceImportedContactKind.Hit&&
                c.Projectile==null&&c.Helper==null&&priorityWinner==null&&
                roots[c.ReceiverSeat].Action is {BorrowedStateOwner:null,BorrowedAnimation:null,ReactionEntryPending:false,ActiveHit:null} holdTarget&&
                holdTarget.Execution.MoveType=="I"&&holdTarget.Execution.StateType is "S" or "C"&&holdTarget.Y==0&&
                c.Proposal is {UseAttackerLibrary:true,KeepState:false} holdProposal&&holdProposal.State==holdReceipt.ReceiverState&&
                _programs[c.AttackerSeat].Actions.OwnsRootHit(c.Activation)&&
                _programs[c.AttackerSeat].Actions.BorrowedAirNeutralHoldContinuation(c.Activation.State,c.Activation.Site,holdReceipt.ReceiverState) is int continuation)
            {
                var proved=holdReceipt with{NeutralHoldNext=continuation};
                if(SourceImportedGroundExchange.IsBorrowedNeutralHold(proved))
                {borrowedHold=true;decision=decision with{Receipt=proved};}
            }
            bool repeatHold=false;
            if(airMode&&live&&continuousMode&&continuity!=null&&continued&&ground is {Paid:true,Recovered:false} activeHold&&
                SourceImportedGroundExchange.IsBorrowedNeutralHold(activeHold.Receipt)&&activeHold.Receipt.NeutralHoldNext is int holdNext&&
                decision.Kind==SourceImportedContactKind.Hit&&decision.Receipt is {} repeatReceipt&&priorityWinner==null&&c.Projectile==null&&c.Helper==null&&
                activeHold.Receipt.AttackerSeat==c.AttackerSeat&&activeHold.Receipt.ReceiverSeat==c.ReceiverSeat&&
                roots[c.ReceiverSeat].Action is {ReactionEntryPending:false,ActiveHit:null} repeatTarget&&
                repeatTarget.BorrowedStateOwner==repeatReceipt.AttackerOwner&&repeatTarget.BorrowedAnimation?.Owner==repeatReceipt.AttackerOwner&&
                repeatTarget.Execution.MoveType=="H"&&repeatTarget.Execution.StateType=="A"&&repeatTarget.Y==0&&
                c.Proposal is {UseAttackerLibrary:true,KeepState:false} repeatProposal&&repeatProposal.State==repeatReceipt.ReceiverState&&
                c.Activation.State==holdNext&&_programs[c.AttackerSeat].Actions.OwnsRootHit(c.Activation)&&
                _programs[c.AttackerSeat].Actions.OwnsBorrowedAirNeutralHoldRepeat(c.Activation.State,c.Activation.Site,repeatReceipt.ReceiverState))
            {
                var proved=repeatReceipt with{NeutralHoldNext=holdNext,NeutralHoldEntryFrame=activeHold.Receipt.NeutralHoldEntryFrame??activeHold.Receipt.Frame};
                if(SourceImportedGroundExchange.ContinuesNeutralHold(proved,activeHold.Receipt))
                {repeatHold=true;decision=decision with{Receipt=proved};}
            }
            bool releaseHold=false;
            if(airMode&&live&&continuousMode&&continuity!=null&&continued&&ground is {Paid:true,Recovered:false} capturedHold&&
                SourceImportedGroundExchange.IsBorrowedNeutralHold(capturedHold.Receipt)&&capturedHold.Receipt.NeutralHoldNext==c.Activation.State&&
                decision.Kind==SourceImportedContactKind.Hit&&decision.Receipt is {} releaseReceipt&&priorityWinner==null&&c.Projectile==null&&c.Helper==null&&
                roots[c.ReceiverSeat].Action is {ReactionEntryPending:false,ActiveHit:null} releaseTarget&&
                releaseTarget.BorrowedStateOwner==releaseReceipt.AttackerOwner&&releaseTarget.BorrowedAnimation?.Owner==releaseReceipt.AttackerOwner&&
                releaseTarget.Execution.MoveType=="H"&&releaseTarget.Execution.StateType=="A"&&releaseTarget.Y==0&&c.Proposal==null&&
                _programs[c.AttackerSeat].Actions.OwnsRootHit(c.Activation)&&
                _programs[c.AttackerSeat].Actions.OwnsBorrowedAirNeutralHoldRelease(c.Activation.State,c.Activation.Site))
            {
                var proved=releaseReceipt with{NeutralHoldReleaseFrame=capturedHold.Receipt.NeutralHoldEntryFrame??capturedHold.Receipt.Frame};
                if(SourceImportedGroundExchange.ReleasesNeutralHold(proved,capturedHold.Receipt))
                {releaseHold=true;decision=decision with{Receipt=proved};}
            }
            bool conditionalHelperHold=false;
            if(airMode&&live&&continuousMode&&continuity!=null&&(!continued||conditionalHelperRepeatCandidate)&&decision.Kind==SourceImportedContactKind.Hit&&
                decision.Receipt is {} helperReceipt&&helper!=null&&c.Projectile==null&&priorityWinner==null&&
                roots[c.ReceiverSeat].Action is {ReactionEntryPending:false,ActiveHit:null} frozenTarget&&frozenTarget.Y==0&&
                (conditionalHelperRepeatCandidate?frozenTarget.Execution.MoveType=="H"&&frozenTarget.Execution.StateType=="S"&&
                    frozenTarget.BorrowedStateOwner==helperReceipt.AttackerOwner&&frozenTarget.BorrowedAnimation?.Owner==helperReceipt.AttackerOwner:
                    frozenTarget.Execution.MoveType=="I"&&frozenTarget.Execution.StateType is "S" or "C"&&frozenTarget.BorrowedStateOwner==null&&frozenTarget.BorrowedAnimation==null)&&
                c.Proposal is {UseAttackerLibrary:true,KeepState:false} helperProposal&&helperProposal.State==helperReceipt.ReceiverState&&
                _programs[c.AttackerSeat].Actions.OwnsConditionalHelperReceiverEffect(c.Activation)&&
                _programs[c.AttackerSeat].Actions.OwnsHistoricalConditionalHelperHold(helper.Birth,c.Activation.State,c.Activation.Site,c.Activation.Time,helperReceipt.AttackerTime,helperReceipt.ReceiverState))
            {
                var marked=helperReceipt with{ConditionalHelperHold=true,ConditionalHelperRepeat=conditionalHelperRepeatCandidate};
                if(SourceImportedGroundExchange.IsConditionalHelperHold(marked)&&(!conditionalHelperRepeatCandidate||SourceImportedGroundExchange.RepeatsConditionalHelperHold(marked,ground?.Receipt))){conditionalHelperHold=true;decision=decision with{Receipt=marked};}
            }
            decisions=priorityMiss==null?[decision]:[decision,priorityMiss];
            if(decision.Receipt is {RetainedGuardPoint:true} retained)
            {
                if(!airMode||continued||ground!=null||continuity==null||continuity.AllProofCount>=SourceImportedRoundContinuity.GuardPointProofLimit||
                    continuity.Reversals!=null||c.Projectile!=null||c.Helper!=null||
                    retained.ReceiverLifeAfter<=0||retained.AttackerFreeze is <0 or >3600||retained.ReceiverShake is <0 or >3600||
                    _programs.Any(p=>p.Actions.Profile.HitPauseInput==null))
                    return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked retained GP operands.",contacts.AsReadOnly());
                var atk=roots[c.AttackerSeat];var def=roots[c.ReceiverSeat];
                var count=atk.Action.HitCounts??throw new InvalidOperationException("Unknown native hit counters.");
                roots[c.AttackerSeat]=atk with{Action=atk.Action with{HitCounts=count with{Guards=checked(count.Guards+1)},Power=retained.AttackerPowerAfter}};
                roots[c.ReceiverSeat]=def with{Action=def.Action with{Power=retained.ReceiverPowerAfter}};
                next=next with{Left=roots[0],Right=roots[1]};
                var payment=new SourceImportedPaidContact(retained,c.Activation.Site,c.Activation.Time,atk.Action.Execution.StartedFrame,false,ActorId(c.ReceiverSeat));
                try
                {
                    continuity=(continuity.WithContact(c.AttackerSeat,new(0,1,0)) with{Paid=continuity.Paid.Append(payment).ToArray()})
                        .WithGuardPoint(new(SourceImportedRoundCheckpoint.CaptureProofEntry(before),input,payment));
                }
                catch(ArgumentException e){return Stop(SourceImportedRoundStatus.ContactPending,e.Message,contacts.AsReadOnly());}
            }
            else
            {
            bool borrowedAir=airMode&&continued&&decision.Receipt is {} br&&SourceImportedGroundExchange.IsBorrowedAirReaction(br)&&
                ground is {Paid:true,Recovered:false} previousHit&&!previousHit.Receipt.Guarded&&
                roots[c.ReceiverSeat].Action is {BorrowedStateOwner:null,BorrowedAnimation:null,ReactionEntryPending:false} target&&
                target.Execution.MoveType=="H"&&target.Execution.StateType=="A"&&target.Y<=0&&
                c.Proposal is {UseAttackerLibrary:true,KeepState:false} proposal&&proposal.State==br.ReceiverState&&
                _programs[c.AttackerSeat].Actions.OwnsHistoricalBorrowedHitDef(c.Activation.State,c.Activation.Site,c.Activation.Time,br.AttackerTime,br.ReceiverState);
            bool borrowedTrip=airMode&&!continued&&decision.Receipt is {} tr&&SourceImportedGroundExchange.IsBorrowedGroundTrip(tr)&&
                roots[c.ReceiverSeat].Action is {BorrowedStateOwner:null,BorrowedAnimation:null,ReactionEntryPending:false} tripTarget&&
                tripTarget.Execution.MoveType=="I"&&tripTarget.Execution.StateType is "S" or "C"&&tripTarget.Y==0&&
                c.Proposal is {UseAttackerLibrary:true,KeepState:false} tripProposal&&tripProposal.State==tr.ReceiverState&&
                _programs[c.AttackerSeat].Actions.OwnsHistoricalGroundTripHitDef(c.Activation.State,c.Activation.Site,c.Activation.Time,tr.AttackerTime,tr.ReceiverState,_programs[c.ReceiverSeat].Actions);
            bool borrowedFall=airMode&&!continued&&decision.Receipt is {} gf&&SourceImportedGroundExchange.IsBorrowedGroundFall(gf)&&
                roots[c.ReceiverSeat].Action is {BorrowedStateOwner:null,BorrowedAnimation:null,ReactionEntryPending:false} fallTarget&&
                fallTarget.Execution.MoveType=="I"&&fallTarget.Execution.StateType is "S" or "C"&&fallTarget.Y==0&&
                c.Proposal is {UseAttackerLibrary:true,KeepState:false} fallProposal&&fallProposal.State==gf.ReceiverState&&
                _programs[c.AttackerSeat].Actions.OwnsHistoricalDirectGroundFallHitDef(c.Activation.State,c.Activation.Site,c.Activation.Time,gf.AttackerTime,gf.ReceiverState);
            bool borrowed=borrowedAir||borrowedTrip||borrowedFall||borrowedHold||repeatHold||conditionalHelperHold;
            if(live&&decision.Receipt is {} receipt&&(decision.Kind==SourceImportedContactKind.Hit||guardMode&&decision.Kind==SourceImportedContactKind.Guard)&&
               (borrowed||receipt.ReceiverStateOwnerSeat==receipt.ReceiverSeat&&receipt.ReceiverAnimationOwnerSeat==receipt.ReceiverSeat)&&(!continued||borrowed||!SourceImportedGroundExchange.IsAirReaction(receipt)||airMode&&ground is {} previous&&(!SourceImportedGroundExchange.IsAirReaction(previous.Receipt)&&receipt.ReceiverState is 5000 or 5010||receipt.ReceiverState==5020&&receipt.Juggle!=null))&&
               (receipt.Guarded?receipt.ReceiverState is 150 or 152:receipt.ReceiverState is 5000 or 5010||airMode&&SourceImportedGroundExchange.IsAirReaction(receipt))&&(borrowedHold||repeatHold||releaseHold||(c.Projectile!=null||c.Helper!=null)&&airMode||SourceActionBank.RoundStrikeAttribute(c.Activation.Values["attr"].Text,airMode))&&(!receipt.Fall||airMode&&SourceImportedGroundExchange.IsAirReaction(receipt))&&(receipt.YVelocity==0||airMode&&SourceImportedGroundExchange.IsAirReaction(receipt))&&receipt.XAcceleration==0&&
               (receipt.AttackerFreeze==0||_programs[c.AttackerSeat].Actions.Profile.HitPauseInput!=null)&&(receipt.ReceiverLifeAfter>0||airMode&&receipt.ReceiverLifeAfter==0)&&(receipt.ReceiverY==0||airMode&&SourceImportedGroundExchange.IsAirReaction(receipt))&&roots[c.ReceiverSeat].Action.Facing==receipt.ReceiverFacing&&
               (c.Projectile!=null||c.Helper!=null||roots[c.AttackerSeat].Action.InheritedHit==null)&&(!c.Activation.Values.TryGetValue("numhits",out var hits)||hits.AsInt==1||borrowedHold&&hits.AsInt==0||receipt.Guarded&&SourceActionBank.IsGroundStrikingCapture(c.Activation)))
            {
                try
                {
                    if(receipt.GuardPoint&&(!airMode||continued||continuity==null||continuity.AllProofCount>=SourceImportedRoundContinuity.GuardPointProofLimit))
                        return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked guard point domain or proof budget.",contacts.AsReadOnly());
                    var receiver=roots[c.ReceiverSeat];
                    var issuingBank=_programs[c.AttackerSeat].Actions;
                    // A new air hit may release the receiver from the same
                    // attacker's previously borrowed ordinary hit state.
                    var previousBorrower=continued&&ground is {Paid:true,Recovered:false} lastBorrowedContact&&
                        lastBorrowedContact.Receipt.AttackerSeat==c.AttackerSeat&&lastBorrowedContact.Receipt.ReceiverSeat==c.ReceiverSeat&&
                        receiver.Action.BorrowedStateOwner==issuingBank.Identity&&receiver.Action.BorrowedAnimation?.Owner==issuingBank.Identity&&
                        receipt.ReceiverState==5020?issuingBank:null;
                    var action=borrowed?_programs[c.ReceiverSeat].Actions.PrepareBorrowedReception(receiver.Action,issuingBank,receipt.ReceiverState,allowSameOwnerRetarget:repeatHold||conditionalHelperRepeatCandidate,allowGroundTrip:borrowedTrip,allowGroundFall:borrowedFall,allowNeutralHold:borrowedHold,allowConditionalHelperHold:conditionalHelperHold):_programs[c.ReceiverSeat].Actions.PrepareGroundReception(receiver.Action,receipt.ReceiverState,continued,reversedReceiver,priorityDefeated,capturedIssuer:previousBorrower,forcedGuardPoint:receipt.GuardPoint);
                    var attacker=roots[c.AttackerSeat];
                    if(c.Projectile==null&&c.Helper==null&&airMode&&attacker.Action.Execution.StateType=="A"&&NewCornerPush(c,attacker.Action,receipt.Guarded,receipt.ReceiverState==5020||borrowed).Initial!=0)
                        return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked airborne attack corner recoil.",contacts.AsReadOnly()) with{Decisions=decisions};
                    if(helper!=null)
                    {
                        var own=helper.Cursor.HitCounts??throw new InvalidOperationException("Unknown native helper hit counters.");
                        own=receipt.Guarded?own with{Guards=checked(own.Guards+1)}:own with{Hits=checked(own.Hits+1),UniqueHits=checked(own.UniqueHits+1)};
                        var updated=helper with{Cursor=helper.Cursor with{HitCounts=own,Juggle=receipt.Juggle?.Falling==true?0:helper.Cursor.Juggle},
                            Contact=receipt.Guarded?new(0,1,0):new(1,0,0),TargetNativeId=ActorId(c.ReceiverSeat),TargetHitId=receipt.HitDefId};
                        var hs=next.Helpers!;
                        next=next with{Helpers=new SourceRootHelpersState(hs.NextInstanceId,hs.NextNativeId,hs.MaxPerSeat,hs.Instances.Select(h=>h.Birth==helper.Birth?updated:h).ToArray())};
                    }
                    else if(c.Projectile==null)
                    {
                    var count=attacker.Action.HitCounts??throw new InvalidOperationException("Unknown native hit counters.");
                    count=receipt.Guarded?count with{Guards=checked(count.Guards+(SourceActionBank.IsGroundStrikingCapture(c.Activation)?0:1))}:count with{Hits=checked(count.Hits+receipt.HitCountContribution),UniqueHits=checked(count.UniqueHits+1)};
                    roots[c.AttackerSeat]=attacker with{Action=attacker.Action with{HitCounts=count,Juggle=receipt.Juggle?.Falling==true?0:attacker.Action.Juggle}};
                    }
                    else
                    {
                        var proj=c.Projectile;
                        projectiles=projectiles!.Contact(proj.Seat,proj.Id,receipt.Guarded?SourceProjectileContactKind.Guarded:SourceProjectileContactKind.Hit) with{Instances=projectiles.Instances.Select(p=>p.Instance==proj.Instance?p with{Phase=SourceImportedProjectilePhase.Hit,Hits=0}:p).ToArray()};
                    }
                    roots[c.ReceiverSeat]=receiver with{Action=action};
                    next=next with{Left=roots[0],Right=roots[1]};
                    ground=new(receipt,new(receipt.ReceiverShake,receipt.HitTime,receipt.SlideTime,receipt.ControlTime,receipt.Damage,
                        receipt.AnimType,receipt.GroundType,receipt.XVelocity,receipt.YVelocity,receipt.XAcceleration,receipt.YAcceleration,receipt.Guarded,receipt.Fall){AirType=receipt.AirType,FallFacts=receipt.FallFacts,NonFallingTrip=borrowedTrip,NonFallingLaunch=SourceImportedGroundExchange.IsNonFallingLaunch(receipt),ConditionalHelperLatentFall=conditionalHelperHold},
                        receipt.AttackerFreeze,c.Projectile!=null||helper!=null?0:1,c.Activation.State,c.Activation.Site,c.Activation.Time,c.Projectile?.Birth.ProjectileOrigin?.StartedFrame??helper?.Cursor.Execution.StartedFrame??attacker.Action.Execution.StartedFrame,false,false,continued&&!receipt.Guarded&&!ground!.Receipt.Guarded)
                        {CornerPush=cornerMode?(c.Projectile!=null||helper!=null?new SourceImportedCornerPush(0,0,0):NewCornerPush(c,attacker.Action,receipt.Guarded,receipt.ReceiverState==5020||borrowed)):null};
                    if(continuity!=null&&c.Projectile==null&&helper==null)continuity=continuity.WithContact(c.AttackerSeat,receipt.Guarded?new(0,1,0):new(1,0,0));
                    if(airMode&&!continued&&continuity!=null&&continuity.Reversals==null&&throwMeterReady&&
                        ground is {Paid:false,Receipt:{Damage:0,Guarded:false,Fall:true,ReceiverShake:0,AttackerFreeze:0,ReceiverState:5000}}&&
                        c.Projectile==null&&c.Helper==null&&contacts.All(x=>x.AttackerSeat==c.AttackerSeat&&x.Activation==c.Activation)&&
                        projectiles?.Instances.Count is null or 0&&next.Helpers?.Instances.Any(h=>h.Cursor.ActiveHit!=null||h.Cursor.ActiveReversal!=null)!=true&&
                        issuingBank.DelayedCarryPlan(c.AttackerState,receipt.HitDefId) is {} carry)
                    {
                        throwCapture=new(input.Frame,c.AttackerSeat,attacker.Action,receiver.Action,acts[c.AttackerSeat].Display.AirTime,
                            acts[c.AttackerSeat].Display.Element,acts[c.ReceiverSeat].Display.AirTime,acts[c.ReceiverSeat].Display.Element,
                            c.AttackIndex,c.HurtIndex,c.Attack,c.Hurt){Delayed=new(carry,ground)};
                        if(!BoundThrow(throwCapture,next.Left.Action,next.Right.Action,masks[0],masks[1]))
                            return Stop(SourceImportedRoundStatus.ContactPending,"Unproved delayed capture collision.",contacts.AsReadOnly());
                        ground=null;
                    }
                    if(receipt.GuardPoint&&ground!=null)
                    {
                        var proof=new SourceImportedGuardPointProof(SourceImportedRoundCheckpoint.CaptureProofEntry(before),input,SourceImportedPaidContact.From(ground,ActorId(c.ReceiverSeat)));
                        continuity=continuity!.WithGuardPoint(proof);
                    }
                }
                catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException)
                {return Stop(SourceImportedRoundStatus.ContactPending,e.Message,contacts.AsReadOnly()) with{Decisions=decisions};}
            }
            else if(decision.Kind!=SourceImportedContactKind.Miss)
                return Stop(SourceImportedRoundStatus.ContactPending,decision.Reason??"Native payment prepared; receiver execution not linked.",contacts.AsReadOnly())
                    with{Decisions=decisions};
            }
        }
        var a=World(acts[0].Local.Player,next.Left.Action);var b=World(acts[1].Local.Player,next.Right.Action);
        if(!airMode&&next.Left.Action.X>=next.Right.Action.X||!pushingMode&&(!InStage(a)||!InStage(b)||Penetrates(a,b)))
            return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked wall, crossover or player push.") with{Decisions=decisions};
        if(projectiles!=null)
        {
            projectiles=projectiles with{Instances=projectiles.Instances.Select(p=>p.Tick(_programs[p.DefinitionSeat].Actions)).ToArray()};
        }
        if(nextGuard!=null)nextGuard=new(nextGuard.Left with{InGuardDistance=SourceImportedGuardPair.Near(next.Right.Action,next.Left.Action,airMode)||projectiles?.Near(0,next.Left.Action)==true||SourceImportedGuardPair.HelperNear(next,0,next.Left.Action,airMode)},
                nextGuard.Right with{InGuardDistance=SourceImportedGuardPair.Near(next.Left.Action,next.Right.Action,airMode)||projectiles?.Near(1,next.Right.Action)==true||SourceImportedGuardPair.HelperNear(next,1,next.Right.Action,airMode)});
        // The native Explod update binds to interPos after root motion. The
        // imported host owns final airborne movement and push after the pair scan.
        // P2 binds use the final peer pose on every advancing bound frame,
        // including the last frame of a finite binding; no second clock step.
        if(next.Explods.Instances.Any(e=>e.RootVisual?.PeerAnchor==true&&e.BindTime is 0 or -1))
        {
            var priorEffects=before.Pair.Explods.Instances.ToDictionary(e=>e.InstanceId);
            var boundEffects=next.Explods.Instances.Select(e=>
            {
                if(e.RootVisual is not {PeerAnchor:true} v)return e;
                if(e.BindTime==-1)
                {
                    bool advanced=e.CreatedFrame==input.Frame?e.Time==1:
                        priorEffects.TryGetValue(e.InstanceId,out var prev)&&prev.BindTime==-1&&e.Time==prev.Time+1;
                    if(!advanced)return e;
                }
                else if(e.BindTime!=0||e.CreatedFrame!=input.Frame&&(!priorEffects.TryGetValue(e.InstanceId,out var old)||old.BindTime!=1))return e;
                var target=e.Owner.Seat==0?next.Right.Action:next.Left.Action;
                int sign=e.AnchorFacing==Facing.Right?1:-1;
                var (pose,anchor)=SourceRootExplodTransaction.Project(target.X+v.X*sign,-target.Y-v.Y);
                return e with{X=pose.X,Y=pose.Y,FloatAnchor=anchor};
            }).ToArray();
            next=next with{Explods=new SourceExplodsState(next.Explods.NextInstanceId,boundEffects,next.Explods.Removals,next.Explods.ExternalFightFx)};
        }
        // Finite P1 motion follows the final actor pose on each advancing bound
        // frame, including the last frame that consumes the binding budget.
        if(next.Explods.Instances.Any(e=>e.RootVisual is {InitialBindTime:>1,Helper:null}))
        {
            var priorEffects=before.Pair.Explods.Instances.ToDictionary(e=>e.InstanceId);
            var corrected=next.Explods.Instances.Select(e=>
            {
                if(e.RootVisual is not {InitialBindTime:>1,Helper:null} v)return e;
                bool advanced=e.CreatedFrame==input.Frame?e.Time==1:
                    priorEffects.TryGetValue(e.InstanceId,out var prev)&&prev.BindTime>0&&e.Time==prev.Time+1;
                if(!advanced)return e;
                var root=e.Owner.Seat==0?next.Left.Action:next.Right.Action;
                var (pose,anchor)=SourceRootExplodTransaction.Project(root.X,-root.Y);
                int sign=e.AnchorFacing==Facing.Right?1:-1;
                return e with{X=pose.X+FixedPoint.FromInt(e.OffsetX)*sign,Y=pose.Y-FixedPoint.FromInt(e.OffsetY),FloatAnchor=anchor};
            }).ToArray();
            next=next with{Explods=new SourceExplodsState(next.Explods.NextInstanceId,corrected,next.Explods.Removals,next.Explods.ExternalFightFx)};
        }
        if(next.Explods.ExternalFightFx is {} requests&&requests.Any(e=>e.Frame==input.Frame))
        {
            var finalRequests=requests.Select(e=>e.Frame!=input.Frame?e:e with{X=(e.Seat==0?next.Left:next.Right).Action.X,Y=(e.Seat==0?next.Left:next.Right).Action.Y}).ToArray();
            next=next with{Explods=new SourceExplodsState(next.Explods.NextInstanceId,next.Explods.Instances,next.Explods.Removals,finalRequests)};
        }
        var committed=new SourceImportedRoundCursor(next,_bounds,masks[0],masks[1],ground,nextGuard,continuity,directionalMode,pushingMode,cornerMode,airMode){Projectiles=projectiles,ThrowCapture=throwCapture};
        var pauses=new List<(int Seat,SourceScriptPauseRequest Request)>();
        if(result.Left!.Negative?.Pause is {} leftPauseRequest)pauses.Add((0,leftPauseRequest));
        if(result.Right!.Negative?.Pause is {} rightPauseRequest)pauses.Add((1,rightPauseRequest));
        for(int seat=0;seat<2;seat++)
        foreach(var effect in acts[seat].Effects.Where(e=>e.Kind=="pause"))
        {
            if(!SourceScriptPauseRequest.TryPositiveDuration(effect,out int duration))
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked positive scripted Pause duration or operands.");
            var request=new SourceScriptPauseRequest(0,effect.Line,ActorId(seat),duration)
                {Positive=new(input.Frame,_programs[seat].Actions.Identity,effect)};
            if(!_programs[seat].OwnsPause(request))
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unbound positive scripted Pause controller.");
            pauses.Add((seat,request));
        }
        if(pauses.Count!=0)
        {
            if(caughtWave!=null||bufferedCatch!=null||pauses.Count!=1||!PauseDomain(committed))
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked scripted Pause arbitration, actor, effect or reaction budget.");
            var (owner,request)=pauses[0];
            committed=committed with{Pause=new(input.Frame,owner,request,request.Duration)};
        }
        var supers=acts.SelectMany((a,seat)=>a.Effects.Where(e=>e.Kind=="superpause").Select(e=>(Seat:seat,Effect:e))).ToArray();
        if(supers.Length!=0)
        {
            if(supers.Length!=1||pauses.Count!=0||!airMode||ground!=null||throwCapture!=null||projectiles?.Instances.Count>0||
                next.Helpers==null||next.Helpers.Instances.Any(h=>h.Cursor.Execution.MoveType!="I"||h.Cursor.ActiveHit!=null)||contacts.Count!=0||next.Explods.ExternalFightFx is {Count:>0}||
                _programs.Any(p=>p.Actions.Profile.HitPauseInput==null))
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,$"Unlinked neutral source SuperPause arbitration or object domain. requests={supers.Length} pauses={pauses.Count} ground={ground!=null} throw={throwCapture!=null} projectiles={projectiles?.Instances.Count} helpers={string.Join(',',next.Helpers?.Instances.Select(h=>$"{h.Birth.Seat}:{h.Birth.SourceId}:{h.Cursor.State}")??[])} contacts={contacts.Count} fx={next.Explods.ExternalFightFx?.Count} air={airMode}");
            var (seat,effect)=supers[0];var peer=(seat==0?next.Right:next.Left).Action;
            var owner=(seat==0?next.Left:next.Right).Action;
            var request=new SourcePositiveScriptPause(input.Frame,_programs[seat].Actions.Identity,effect);
            if(!SourceImportedSuperOperands.TryDuration(effect,out int duration)||!_programs[seat].Actions.OwnsPositiveSuperPause(request)||
                peer.Execution.MoveType!="I"||peer.Y!=0||peer.ActiveHit!=null||peer.ActiveReversal!=null||
                owner.Y!=0||!DormantSuperHit(owner,_programs[seat].Actions,acts[seat].Display)||owner.ActiveReversal!=null)
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unproved initial source SuperPause request.");
            committed=committed with{SuperPause=new(input.Frame,seat,request,duration)};
        }
        var helperSupers=(result.HelperSteps??[]).SelectMany(h=>h.Action.Effects.Where(e=>e.Kind=="superpause").Select(e=>(h.Birth,Effect:e))).ToArray();
        if(helperSupers.Length!=0)
        {
            if(helperSupers.Length!=1||supers.Length!=0||pauses.Count!=0||!airMode||ground is not {Paid:true,Recovered:false,Receipt:{Guarded:false}} paidGround||
                throwCapture!=null||projectiles?.Instances.Count>0||next.Helpers==null)
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked helper SuperPause request domain.");
            var (birth,effect)=helperSupers[0];var bank=_programs[birth.Seat].Actions;
            if(paidGround.Receipt.Helper!=birth||!bank.OwnsHelperSuperPause(effect)||
                next.Helpers.Instances.SingleOrDefault(h=>h.Birth==birth) is not {SuperBudget:0,Contact.Hit:>0,Cursor.ActiveHit:not null} issuer||
                continuity?.ConsumedHelper(birth,issuer.Cursor,issuer.Cursor.ActiveHit,ground)!=true)
                return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unproved consumed helper SuperPause request.");
            committed=committed with{SuperPause=new(input.Frame,birth.Seat,new(input.Frame,bank.Identity,effect),1){Helper=birth}};
        }
        var hitOwner=ground is {Receipt.Guarded:false} ownerHit&&ownerHit.Receipt.Frame==input.Frame?ownerHit.Receipt.ReceiverSeat:
            throwCapture is {} caught&&caught.Frame==input.Frame?1-caught.AttackerSeat:-1;
        if(hitOwner>=0)
        {
            var removed=committed.Pair.Explods.Instances.Where(e=>e.Owner.Seat==hitOwner&&e.Owner.HelperId==null&&e.RootVisual?.RemoveOnGetHit==true).ToArray();
            if(removed.Length!=0)
            {
                var fx=committed.Pair.Explods;
                committed=committed with{Pair=committed.Pair with{Explods=new SourceExplodsState(fx.NextInstanceId,
                    fx.Instances.Where(e=>!removed.Contains(e)).ToArray(),fx.Removals.Concat(removed.Select(e=>new SourceExplodRemoval(e.InstanceId,SourceExplodExit.OwnerHit))).ToArray(),fx.ExternalFightFx)}};
            }
        }
        try{committed.Validate();}
        catch(ArgumentException e){return Stop(SourceImportedRoundStatus.PhysicalBoundary,e.Message,contacts.AsReadOnly()) with{Decisions=decisions};}
        if(!metered&&committed.Continuity?.GuardPointProof is {} gpCommitted&&gpCommitted.Input.Frame==input.Frame)RememberMixedHistory(committed.Continuity);
        var visuals=(result.Left!.Negative?.ReactionVisuals??[]).Select(e=>new SourceImportedReactionVisual(0,e))
            .Concat((result.Right!.Negative?.ReactionVisuals??[]).Select(e=>new SourceImportedReactionVisual(1,e)))
            .Concat(acts.SelectMany((a,seat)=>a.Effects.Where(e=>e.Kind is "gamemakeanim" or "fallenvshake" or "groundimpactfx" or "palfx" or "recoveryimpactfx" or "envshake" or "afterimage" or "afterimagetime" or "superpause" or "envcolor"||e.Kind=="assertspecial"&&e.Values.Values.Any(v=>v.Text is "NOFG" or "NOBG" or "GLOBALNOSHADOW")).Select(e=>new SourceImportedReactionVisual(seat,e){SourceOwner=e.VisualOwner??(e.Kind=="envshake"?_programs[1-seat].Actions.Identity:e.Kind is "superpause" or "envcolor" or "assertspecial"?_programs[seat].Actions.Identity:null)}))).Concat(HelperVisuals(result.HelperSteps??[])).ToArray();
        var helperSounds=(result.HelperSteps??[]).SelectMany(h=>h.Action.Effects.Where(e=>e.Kind=="playsnd").Select(e=>
            new SourceImportedHelperSound(h.Birth.Seat,h.Birth.NativeId,h.Birth.InstanceId,h.Birth.ActionOwner,e))).ToArray();
        var rootSounds=acts.SelectMany((a,seat)=>a.Effects.Where(e=>preActions[seat].BorrowedStateOwner==null&&a.After.BorrowedStateOwner==null&&
            _programs[seat].Actions.OwnsRootSound(e))
            .Select(e=>new SourceImportedRootSound(seat,ActorId(seat),_programs[seat].Actions.Identity,e))).ToArray();
        return new(SourceImportedRoundStatus.Advanced,committed,live&&(throwCapture!=null||ground!=null&&!ground.Paid||committed.Continuity?.GuardPointProof is {Payment.Receipt.RetainedGuardPoint:true} retainedProof&&retainedProof.Input.Frame==input.Frame)?contacts.AsReadOnly():[]){Decisions=decisions,ReactionVisuals=visuals.Length==0?null:visuals,HelperSounds=helperSounds.Length==0?null:helperSounds,RootSounds=rootSounds.Length==0?null:rootSounds};
    }
    private static IEnumerable<SourceImportedReactionVisual> HelperVisuals(IEnumerable<SourceRootHelperStep> steps)
        =>steps.SelectMany(h=>h.Action.Effects.Where(e=>e.Kind is "envcolor" or "superpause"||e.Kind=="assertspecial"&&e.Values.Values.Any(v=>v.Text is "NOFG" or "NOBG" or "GLOBALNOSHADOW"))
            .Select(e=>new SourceImportedReactionVisual(h.Birth.Seat,e){SourceOwner=h.Birth.ActionOwner,HelperInstanceId=h.Birth.InstanceId,HelperNativeActorId=h.Birth.NativeId}));

}
