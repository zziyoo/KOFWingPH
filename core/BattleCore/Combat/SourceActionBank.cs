using System.Collections.ObjectModel;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.State;
using Controller = NewKOF.BattleCore.Combat.SourceControllerProgram.Controller;

namespace NewKOF.BattleCore.Combat;

/// <summary>The result of an already resolved own-state ChangeState. Apply -1 writes before the header.</summary>
public sealed record SourceActionSelection(string Archive, string CommandSource, int State,
    int? Animation = null, bool? Control = null, IReadOnlyDictionary<int, int>? VariableWrites = null,
    string? Definition = null, string? DefinitionSource = null);

/// <summary>Root immediately before selection. Missing register slots are unknown, never implicitly zero.</summary>
public sealed record SourceActionOrigin(int Frame, int State, string StateType, string MoveType, string Physics,
    bool Control, int Facing, float X, float Y, float VelocityX, float VelocityY, int Power, int PowerMax,
    IReadOnlyDictionary<int, int> Variables, IReadOnlyDictionary<int, float> Floats,
    int? Animation = null, int AirTime = 0, SourceRandomState? Random = null, int SpritePriority = 0, int Juggle = 0,
    int? AirElement = null, SourceActionHitState? HitState = null);

public sealed record SourceActionOpponent(float X, float Y, int Facing, int State, string StateType, string MoveType,
    int Life, float? Front = null, float? Back = null, string? Name = null);
public readonly record struct SourceActionContact(int Hit, int Guarded, int Reversed);
public readonly record struct SourceActionHitCounts(int Hits, int UniqueHits, int Guards);
/// <summary>Distances outward from the actor axis. Back is the negation of the local left edge.</summary>
public readonly record struct SourceActionRange(float Front, float Back);
public readonly record struct SourceActionSize(float Front, float Back, float Top, float Bottom);
public sealed record SourceActionSizes(SourceActionSize Standing, SourceActionSize Crouching, SourceActionSize Airborne);
public readonly record struct SourceActionWidth(float PlayerFront, float PlayerBack, float EdgeFront, float EdgeBack);
public sealed record SourceContactPowerDefaults(float NormalAttack,float NormalReceive,float SuperAttack,float SuperReceive);
public sealed record SourceContactMeterDefaults(float NormalDizzy,float SuperDizzy,float NormalGuard,float SuperGuard,bool EnableDizzy,bool EnableGuard);
public sealed record SourceBodyPushProfile(int Weight,float Factor);
public sealed record SourceActionProfile(int Life, int PowerMax, float ScaleX, float ScaleY, float Height,
    SourceActionSizes Sizes, SourceActionRange AttackDistance)
{
    // Null on older banks that did not prove these raw CNS fields.
    public int? DataAttack {get;init;}
    public int? DataAirJuggle {get;init;}
    public int? DataDizzyPoints {get;init;}
    public int? DataGuardPoints {get;init;}
    public SourceContactMeterDefaults? ContactMeters {get;init;}
    public int? DataDefence {get;init;}
    public SourceContactPowerDefaults? ContactPower {get;init;}
    public bool? HitPauseInput {get;init;}
    public SourceBodyPushProfile? BodyPush {get;init;}
    public bool? LegacyCornerPush {get;init;}
    public SourceActionRange? GuardHeight {get;init;}
    public SourceActionRange? ProjectileGuardDistance {get;init;}
    public SourceActionRange? ProjectileGuardHeight {get;init;}
    public SourceActionSize? Downed {get;init;}
    public int? LieDownTime {get;init;}
}

/// <summary>Read-only observations. Helpers are living owned helpers in creation order.
/// Enemy and EnemyNear order are separate from the P2 reference. Null means unobserved.</summary>
public sealed record SourceActionSubject(int Id, int? State = null, int? Time = null, int? Animation = null,
    string? MoveType = null, string? StateType = null, bool? Control = null, int? Facing = null, int? Life = null,
    IReadOnlyDictionary<int, int>? Variables = null, IReadOnlyDictionary<int, float>? Floats = null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? Power {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? NativeId {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? HitOver {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? Win {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? DrawGame {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceRouteTeamMode? TeamMode {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? Palette {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? TeamSide {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? Lose {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? Alive {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? LifeMax {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public float? PositionX {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public float? PositionY {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public float? VelocityX {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public float? VelocityY {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyCollection<string>? Commands {get;init;}
}
public sealed record SourceActionTarget(int HitId,SourceActionSubject Actor);
public sealed record SourceActionSubjects(IReadOnlyList<SourceActionSubject>? Helpers = null,
    IReadOnlyList<SourceActionSubject>? Enemies = null, IReadOnlyList<SourceActionSubject>? NearestEnemies = null,
    IReadOnlyList<int>? TargetHitIds = null, IReadOnlyList<int>? ProjectileIds = null, IReadOnlyList<int>? ExplodIds = null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionTarget>? Targets {get;init;}
}
public sealed record SourceActionRegisterWrites(IReadOnlyDictionary<int, int>? Variables = null,
    IReadOnlyDictionary<int, float>? Floats = null);

/// <summary>Live observations before this positive phase. The host owns contact, negative states,
/// stage bounds, push, command clocks, global pauses and inter-actor scheduling.</summary>
/// <summary>Observed native GetHitVar values owned by the reception host; velocity X is world-signed.</summary>
public sealed record SourceActionReactionFacts(int ShakeTime,int HitTime,int SlideTime,int ControlTime,int Damage,
    int AnimType,int GroundType,float XVelocity,float YVelocity,float XAcceleration,float YAcceleration,bool Guarded,bool Fall)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int AirType {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceActionFallFacts? FallFacts {get;init;}
    [JsonIgnore] internal bool NonFallingCapture {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool NonFallingTrip {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool NonFallingLaunch {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ConditionalHelperLatentFall {get;init;}
    public bool Valid => (FallFacts==null||(Fall||NonFallingCapture||NonFallingTrip||NonFallingLaunch||ConditionalHelperLatentFall)&&FallFacts.Valid)&&
        (!ConditionalHelperLatentFall||!Fall&&!Guarded&&FallFacts is {Valid:true,Elapsed:0}&&!NonFallingTrip&&!NonFallingCapture&&!NonFallingLaunch)&&
        (!NonFallingLaunch||!Fall&&!Guarded&&AirType==0&&GroundType is 1 or 2&&YVelocity<0&&FallFacts is {Elapsed:0}&&!NonFallingTrip&&!NonFallingCapture)&&(!(NonFallingCapture||NonFallingTrip)||!Fall)&&(!NonFallingTrip||!Guarded&&GroundType==3&&FallFacts!=null)&&AirType is >=0 and <=4&&ShakeTime>=0&&HitTime>=-1&&SlideTime>=0&&ControlTime>=0&&Damage>=0&&
        AnimType is >=0 and <=5&&GroundType is >=0 and <=4&&
        float.IsFinite(XVelocity)&&float.IsFinite(YVelocity)&&float.IsFinite(XAcceleration)&&float.IsFinite(YAcceleration);
}
public sealed record SourceActionFallFacts(bool Recover,int RecoverTime,int Elapsed,int DownTime,float? XVelocity,float YVelocity)
{
    public bool Valid=>RecoverTime>=0&&Elapsed>=0&&DownTime>=0&&(!XVelocity.HasValue||float.IsFinite(XVelocity.Value))&&float.IsFinite(YVelocity);
}
/// <summary>Guard proximity is the previous collision phase; back is this physical input sample.</summary>
public sealed record SourceActionGuardFacts(bool InGuardDistance,bool BackHeld);
public sealed record SourceActionFacts(int HitPause, SourceActionContact Contact, SourceActionOpponent? Opponent = null,
    IReadOnlyCollection<string>? Commands = null, int? Life = null, int? LifeMax = null, int? RoundState = null,
    int? PalNo = null, int? GameTime = null, float? Front = null, bool AutoTurn = true,
    float CameraX = 0, SourceRandomState? SharedRandom = null, bool? Alive = null,
    SourceActionSubjects? Subjects = null, SourceActionRegisterWrites? PriorWrites = null,
    SourceActionSizes? Sizes = null, bool OwnState = true, bool GlobalPaused = false,
    SourceActionHitCounts? HitCounts = null,int? NativeActorId = null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceActionReactionFacts? Reaction {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? ScriptedPauseTime {get;init;}
    [JsonIgnore] internal SourceLiveRootLabels? RootLabels {get;init;}
    [JsonIgnore] internal SourceActionBank? BorrowedStateBank {get;init;}
    [JsonIgnore] internal SourceBorrowedHitAuthority? BorrowedHitAuthority {get;init;}
    [JsonIgnore] internal SourceConditionalHelperContactAuthority? ConditionalHelperContact {get;init;}
    [JsonIgnore] internal int? ConditionalHelperReceiverState {get;init;}
    [JsonIgnore] internal SourceActionEffect? ReversalTransferAuthority {get;init;}
    [JsonIgnore] internal SourceThrowActionAuthority? ThrowAuthority {get;init;}
    [JsonIgnore] internal SourceNeutralHoldAuthority? NeutralHoldAuthority {get;init;}
    [JsonIgnore] internal bool ThrowBoundThisFrame {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceActionGuardFacts? GroundGuard {get;init;}
    [JsonIgnore] internal int? PreparedGroundDirection {get;init;}
    [JsonIgnore] internal bool AirAwareGroundGuard {get;init;}
    [JsonIgnore] internal bool AdmitPositiveScriptedPause {get;init;}
    [JsonIgnore] internal bool SuperPauseOwner {get;init;}
    [JsonIgnore] internal int? CommonLockAnimation {get;init;}
    [JsonIgnore] internal float CornerPushOffset {get;init;}
    [JsonIgnore] internal SourceActionWidth? PreparedWidth {get;init;}
    [JsonIgnore] internal SourceLiveStageBounds? PositiveStageBounds {get;init;}
    [JsonIgnore] internal SourceTargetTransfer? PositiveTargetTransfer {get;init;}
    [JsonIgnore] internal int? PreparedPower {get;init;}
    [JsonIgnore] internal (float X,float Y)? PreparedVelocity {get;init;}
    [JsonIgnore] internal (float X,float Y)? PreparedPosition {get;init;}
    [JsonIgnore] internal SourceRootHelperTransaction? RootHelperSpawner {get;init;}
    [JsonIgnore] internal int RootHelperSeat {get;init;}
    [JsonIgnore] internal SourceActionHelperContext? HelperContext {get;init;}
    [JsonIgnore] internal SourceRootExplodTransaction? ExplodContext {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? TeamSide {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? NumPartner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? NumEnemy {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? HitOver {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? Win {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? DrawGame {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceRouteTeamMode? TeamMode {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? WinKo {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? Lose {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? MatchOver {get;init;}
}
internal sealed record SourceThrowActionAuthority(string Issuer,string Receiver,int Frame,int State,bool IsReceiver)
{
    internal bool AsymmetricIssuer {get;init;}
    internal SourceDelayedCarryPlan? DelayedCarry {get;init;}
    internal SourceCountedStrikeCapturePlan? CountedStrike {get;init;}
    internal SourceActionEffect? PersistentCarryBind {get;init;}
    internal bool Matches(SourceActionCursor a)=>a.Frame==Frame&&a.State==State&&a.Identity==(IsReceiver?Receiver:Issuer)&&
        (IsReceiver?(a.BorrowedStateOwner==Issuer&&a.Execution.MoveType=="H"&&!a.Control||
            a.BorrowedStateOwner==null&&(a.Execution.MoveType=="H"&&!a.Control||a.Execution.MoveType=="I")):
            a.BorrowedStateOwner==null&&a.Execution.MoveType is "A" or "I");
}
public sealed record SourceCountedStrikeCapturePlan(int Initial,int HitSite,int HitId,int Finish,int Hold,int Release);
public sealed record SourceDelayedCarryPlan(int Initial,int HitId,int ReceiverEntry,int Carry,int Finish,int Hold,int Release,int Recover);
internal sealed record SourceBorrowedHitAuthority(string Owner,int State,int Site,int Time,int Started,int Target,int? NeutralHoldNext=null,bool NeutralHoldRepeat=false,bool ConditionalHelper=false);
internal sealed record SourceConditionalHelperContactAuthority(int NativeId,SourceBorrowedHitAuthority Hit);
internal sealed record SourceNeutralHoldAuthority(string Issuer,string Receiver,int Entry,int EntrySite,int Hold,int Continuation,bool IsReceiver)
{internal int EntryTarget {get;init;}=Hold;}
internal sealed record SourceActionHelperContext(Func<SourceActionSubject> Parent,Func<SourceActionSubject> Root,
    Action<string,SourceActionValue,bool> ParentWrite,Func<int> Power,int ScriptId)
{
    internal Func<int,SourceActionValue>? ParentAnimElem {get;init;}
    internal int? OverrideProjectileState {get;init;}
}


public readonly record struct SourceActionBox(int Left, int Top, int Right, int Bottom);
public enum SourceActionBlend { None, Add, Subtract, SubtractAdd }
public readonly record struct SourceActionAppearance(SourceActionBlend Blend, byte SourceAlpha, byte DestinationAlpha,
    float ScaleX, float ScaleY, float Angle);
public sealed record SourceGuardPointRule(string Mode,string Postures,string Classes,string? Chip=null,string? ReceiverPause=null)
{
    internal bool Valid=>(Mode=="forceGuard"&&Chip==null&&ReceiverPause==null||Mode=="retainGuard"&&Chip is "none" or "guardDamage"&&ReceiverPause is "none" or "guardPause")&&!string.IsNullOrEmpty(Postures)&&Postures.Length<=3&&Postures.Distinct().Count()==Postures.Length&&
        Postures.All(c=>"SCA".Contains(c))&&!string.IsNullOrEmpty(Classes)&&
        Classes.Split(',').Distinct(StringComparer.Ordinal).Count()==Classes.Split(',').Length&&
        Classes.Split(',').All(c=>c is "NA" or "SA" or "HA" or "NP" or "SP" or "HP");
    internal bool Allows(string posture,string attack)=>Valid&&posture.Length==1&&Postures.Contains(posture,StringComparison.Ordinal)&&
        Classes.Split(',').Contains(attack,StringComparer.Ordinal);
}
public sealed record SourceActionElement(int Group, int Image, int X, int Y, int Time, string Flip,
    IReadOnlyList<SourceActionBox> Attack, IReadOnlyList<SourceActionBox> Hurt, SourceActionAppearance Appearance)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceActionBox>? ProjectileClash {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ProjectileReflect {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ProjectileReflectable {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionBox>? ThrowAttack {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionBox>? ThrowHurt {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionBox>? Guard {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionBox>? GuardPoint {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceGuardPointRule? GuardPointRule {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionBox>? ProjectileCancel {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionBox>? ProjectileCancelHurt {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionBox>? Reversal {get;init;}
}
public sealed record SourceActionPose(int Animation, int AirTime, int AnimTime, int Element, int ElementTime,
    SourceActionElement Frame);
public sealed record SourceActionAirView(SourceActionPose Pose, IReadOnlyList<int> Durations, int TotalTime, int LoopElement);
public readonly record struct SourceActionLocalBox(float Left, float Top, float Right, float Bottom);
public sealed record SourceActionCollision(IReadOnlyList<SourceActionLocalBox> Attack,
    IReadOnlyList<SourceActionLocalBox> Hurt, SourceActionLocalBox Player)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionLocalBox>? ThrowAttack {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionLocalBox>? ThrowHurt {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionLocalBox>? Guard {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionLocalBox>? GuardPoint {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionLocalBox>? Reversal {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceActionLocalBox>? ProjectileCancel {get;init;}
    [JsonIgnore] internal IReadOnlyList<SourceActionLocalBox> RootProjectileCancelBoxes=>ProjectileCancel??Attack;
    internal static bool IsThrow(SourceActionEffect hit)=>hit.Values.GetValueOrDefault("attr").Text?.Split(',').LastOrDefault() is "NT" or "ST" or "HT";
    internal IReadOnlyList<SourceActionLocalBox> HitAttackBoxes(SourceActionEffect hit)=>IsThrow(hit)?ThrowAttack??Attack:Attack;
    internal IReadOnlyList<SourceActionLocalBox> HitHurtBoxes(SourceActionEffect hit)=>IsThrow(hit)?ThrowHurt??Hurt:Hurt;
}

/// <summary>One parameter value captured when the controller fired. Exactly one of integer, real and text.</summary>
public readonly record struct SourceActionValue(int Integer, float? Real = null, string? Text = null)
{
    [JsonIgnore] internal bool LegacyUndefined {get;init;}
    [JsonIgnore] public int AsInt => LegacyUndefined ? throw new InvalidOperationException("Unproved legacy AnimElem numeric operand.") : Text is not null ? throw new InvalidOperationException("Expected number.")
        : Real is float f ? checked((int)f) : Integer;
    [JsonIgnore] public float AsFloat => LegacyUndefined ? throw new InvalidOperationException("Unproved legacy AnimElem numeric operand.") : Text is null ? Real ?? Integer : throw new InvalidOperationException("Expected number.");
    [JsonIgnore] internal bool Truth => !LegacyUndefined&&AsFloat != 0;
    internal static SourceActionValue Flag(bool value) => new(value ? 1 : 0);
    internal static SourceActionValue Number(float value) => float.IsFinite(value) ? new(0, value)
        : throw new InvalidOperationException("Nonfinite source result.");
    internal static SourceActionValue Literal(string text) => new(0, null, text);
}

/// <summary>Site is the source ordinal including motion. HitDef, PlaySnd, Width and HitBy receipts
/// are requests for the host. No damage, target transfer, push, audio or graphics is performed here.</summary>
public sealed record SourceProjectileBirthOrigin(int Frame,int StartedFrame,float X,float Y,int Facing);
public sealed record SourceActionEffect(int State, int Time, int Site, int Line, string Kind,
    IReadOnlyDictionary<string, SourceActionValue> Values)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceProjectileBirthOrigin? ProjectileOrigin {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<int>? CallPath {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int CallOrdinal {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? VisualOwner {get;init;}
}
/// <summary>The currently active own-source HitDef and AttackDist. A known empty activation is distinct
/// from an unknown host hit state. Preserve its original source state, slot, time and RNG result.</summary>
public sealed record SourceActionReceiverState(string ActionOwner,int State,bool UseAttackerLibrary,bool KeepState,int? Facing);
public sealed record SourceActionHitState(string Identity, SourceActionEffect? Activation,
    EvaluatedSourceHitDef? Payload, SourceActionRange AttackDistance)
{
    // Pinned HitDef_p2stateno sets p2getp1state=true before the optional
    // explicit override. This is a contact proposal, not a transferred actor.
    [JsonIgnore] public SourceActionReceiverState? ReceiverState
    {
        get
        {
            if(Activation is not {} hit||!hit.Values.TryGetValue("p2stateno",out var v)||v.AsInt<0)return null;
            bool own=!hit.Values.TryGetValue("p2getp1state",out var stateOwner)||stateOwner.Truth;
            bool keep=hit.Values.TryGetValue("keepstate",out var keepState)&&keepState.Truth;
            return new(Identity,v.AsInt,own,keep,hit.Values.TryGetValue("p2facing",out var facing)?facing.AsInt:null);
        }
    }
}
public sealed record SourceActionIssue(int State, string File, int Line, string Kind, string Reason);
/// <summary>AIR belongs to the state-owner bank; the sprite owner remains the actor.</summary>
public sealed record SourceBorrowedAnimation(string Owner,int State,int Site,int Line,int Frame,int Animation);
public sealed record SourceActionCursor(string Identity, int Frame, int State, int PreviousState, int Time,
    int Animation, int AirTime, int AirElement, bool Control, int Facing, string Physics, float X, float Y,
    float VelocityX, float VelocityY, int Power, int PowerMax, int SpritePriority, int Juggle,
    SourceActionState Execution, IReadOnlyDictionary<int, float> Floats, SourceRandomState? Random,
    SourceActionEffect? ActiveHit, SourceActionHitCounts? HitCounts,
    SourceActionWidth Width = default, SourceActionRange AttackDistance = default,
    IReadOnlyList<int>? MotionRepeatCounters = null, EvaluatedSourceHitDef? InheritedHit = null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceActionEffect? ActiveReversal {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ThrowEntryPending {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ReactionEntryPending {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool GuardEntryPending {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool DirectionEntryPending {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ReversalEntryPending {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? BorrowedStateOwner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceBorrowedAnimation? BorrowedAnimation {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool PushDisabled {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceActionRange? GuardHeight {get;init;}
    // Execution binds only controllers of this state. An inherited activation
    // never aliases an unrelated (or absent) slot in the new controller list.
    [JsonIgnore] public EvaluatedSourceHitDef? CurrentHit => InheritedHit ?? Execution.EvaluatedHitDef;
    [JsonIgnore] public SourceActionHitState HitState => new(Identity, ActiveHit, CurrentHit, AttackDistance);
}
public enum SourceActionTransferKind { Selection, ChangeState, SelfState, Landing, NativeDirection }
public sealed record SourceActionTransfer(int From, int To, SourceActionTransferKind Kind,
    int? ControllerIndex, int? SourceLine, bool KeepHitCounts, bool KeepContact, bool KeepHitDef = false);
public sealed record SourceActionStep(SourceActionCursor After, SourceActionPose Display,
    IReadOnlyList<SourceActionEffect> Effects, int Visits, SourceActionContact Contact,
    IReadOnlyList<SourceActionTransfer> Transfers, SourceActionCollision Local)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Destroyed {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? Guarding {get;init;}
}

public sealed class SourceActionRefusedException(SourceActionIssue issue)
    : InvalidOperationException($"State {issue.State}, {issue.File}:{issue.Line} ({issue.Kind}): {issue.Reason}")
{
    public SourceActionIssue Issue { get; } = issue;
}

/// <summary>Digest-bound, reusable own-root positive state phase for one DEF. No roster route is installed.</summary>
public sealed partial class SourceActionBank
{
    internal const string Engine = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0";
    private const string Common = "data/common1.cns.zss";
    internal static readonly IReadOnlyDictionary<string, string> EngineFiles =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [Common] = "d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0",
        ["src/common.go"] = "1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b",
        ["src/compiler.go"] = "34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb",
        ["src/compiler_functions.go"] = "9a970c936abab09906305d6b81017111b52c4b05abca2dc99b7c201bf3604a96",
        ["src/char.go"] = "57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed",
        ["src/anim.go"] = "6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2",
        ["src/bytecode.go"] = "919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8"
    });
    private sealed record Site(int Line, Controller Code, int Slot, string? Barrier, int[]? CallPath=null, int CallOrdinal=0);
    private sealed record Body(int State, string File, int Line, Dictionary<string, JsonElement> Header,
        Site[] Sites, int Ordinary, int Motion, bool Repeats, bool RepeatsMotion);
    private readonly Dictionary<int, Body> _states = [];
    private readonly Dictionary<int, ActionAir> _air = [];
    private readonly Dictionary<string, float> _movement = new(StringComparer.Ordinal);
    private readonly bool _truncateDistance;
    public string Identity { get; }
    public string Archive { get; }
    public string CommandSource { get; }
    public string Definition { get; }
    public string DefinitionSource { get; }
    public bool MultipleDefinitions { get; }
    public SourceActionProfile Profile { get; }
    internal float DownBounceOffsetY=>_movement["down.bounce.offset.y"];
    internal float DownBounceGroundLevel=>_movement["down.bounce.groundlevel"];
    internal float GroundRecoverLevel=>_movement["air.gethit.groundrecover.groundlevel"];
    internal float AirGetHitGroundLevel=>_movement["air.gethit.groundlevel"];
    internal float TripGroundLevel=>_movement["air.gethit.trip.groundlevel"];
    internal float Gravity=>_movement["yaccel"];
    internal float GroundFriction(string posture)=>_movement[posture=="C"?"crouch.friction":"stand.friction"];
    internal bool UsesMugen1HitPause=>!_truncateDistance;
    internal bool TruncatesDistance=>_truncateDistance;
    // Same-scale caller binding only. Attack/defence are raw data, not runtime multipliers.
    internal void BindRouteConstants(Dictionary<string,int> ints,Dictionary<string,float> floats,string prefix="")
    {
        ints[prefix+"const(data.life)"]=Profile.Life;ints[prefix+"const(data.power)"]=Profile.PowerMax;
        if(Profile.DataAttack is int attack)ints[prefix+"const(data.attack)"]=attack;
        if(Profile.DataDefence is int defence)ints[prefix+"const(data.defence)"]=defence;
        floats[prefix+"const(movement.yaccel)"]=Gravity;
        floats[prefix+"const(size.xscale)"]=Profile.ScaleX;floats[prefix+"const(size.yscale)"]=Profile.ScaleY;
        floats[prefix+"const(size.height)"]=Profile.Height;
    }
    public bool GlobalEffectsLinked => false;
    public bool BattleAdmitted => false;
    public IReadOnlyCollection<int> States => _states.Keys;
    /// <summary>Source-identified foreign reaction bodies; not live match admission.</summary>
    public IReadOnlyList<int> BorrowedReactionCandidates { get; }
    public IReadOnlyList<int> BorrowedRecoveryCandidates { get; }
    public IReadOnlyList<SourceActionIssue> Rejected { get; }
    public IReadOnlyList<SourceActionIssue> Guarded { get; }
    public IReadOnlyList<SourceActionIssue> ExternalControllers { get; }
    public IReadOnlyDictionary<int, string> RejectedAnimations { get; }
    /// <summary>Own AIR inventory for the host. Null if a partial list could yield a false SelfAnimExist.</summary>
    public IReadOnlyList<int>? OwnActions { get; }

    private SourceActionBank AnimationBank(SourceActionCursor cursor,SourceActionBank? peer)
    {
        if(cursor.BorrowedAnimation is not {} origin)return this;
        Need(peer!=null&&origin.Owner==peer.Identity&&origin.Frame>=0&&origin.Frame<cursor.Frame&&
             origin.Animation==cursor.Animation&&peer._states.TryGetValue(origin.State,out var state)&&
             Text(state.Header["movetype"],"value")=="H"&&(GroundReactionState(origin.State)||peer.BorrowedReactionCandidates.Contains(origin.State))&&
             origin.Site>=0&&origin.Site<state.Sites.Length&&state.Sites[origin.Site] is {} site&&
             site.Barrier==null&&site.Line==origin.Line&&site.Code.Kind=="changeanim2"&&
             site.Code.Values.TryGetValue("value",out var operand)&&
             Text(operand,"kind")=="number"&&Numeric(Text(operand,"value")).AsInt==origin.Animation&&
             peer._air.ContainsKey(origin.Animation),"Unbound borrowed AIR origin.");
        return peer!;
    }
    public SourceActionAirView ReadCursorAir(SourceActionCursor cursor,SourceActionBank? peer=null)
    {
        Need(cursor.Identity==Identity,"Unbound AIR actor.");
        return AnimationBank(cursor,peer).ReadAir(cursor.Animation,cursor.AirTime,cursor.AirElement);
    }

    internal SourceActionValue LegacyElementStart(SourceActionPose pose,int element)
    {
        var air=_air[pose.Animation];
        return air.ContainsElement(element)?SourceActionValue.Flag(air.ElementTime(pose.AirTime,element)==0):new SourceActionValue(){LegacyUndefined=true};
    }
    internal bool HasKnownAction(int animation) => _air.ContainsKey(animation);

    public SourceActionAirView ReadAir(int animation, int clock, int? element = null)
    {
        if (!_air.TryGetValue(animation, out var air))
            throw new ArgumentException("Missing or unsupported own animation.", nameof(animation));
        int actual = element ?? air.ElementAt(clock);
        air.Check(clock, actual);
        return air.View(clock, actual);
    }

    internal int AdvanceProjectileAir(int animation,int clock)=>_air[animation].Advance(clock);
    internal IReadOnlyList<SourceActionLocalBox> ProjectileAirBoxes(int animation,int clock,bool attack,int? element=null)
        =>LocalBoxes(attack?ReadAir(animation,clock,element).Pose.Frame.Attack:ReadAir(animation,clock,element).Pose.Frame.Hurt);
    internal IReadOnlyList<SourceActionLocalBox> ProjectileCancelAirBoxes(int animation,int clock,bool attack,int? element=null)
    {
        var cell=ReadAir(animation,clock,element).Pose.Frame;
        return LocalBoxes(attack?cell.ProjectileCancel??cell.Attack:cell.ProjectileCancelHurt??cell.Hurt);
    }
    internal IReadOnlyList<SourceActionLocalBox> ProjectileClashAirBoxes(int animation,int clock)
    {
        var cell=ReadAir(animation,clock).Pose.Frame;
        return LocalBoxes(cell.ProjectileClash??cell.Hurt);
    }

    private static SourceActionLocalBox LocalRect(float left, float top, float right, float bottom)
    {
        Need(float.IsFinite(left) && float.IsFinite(top) && float.IsFinite(right) && float.IsFinite(bottom),
            "Nonfinite local collision rectangle.");
        if (left > right) (left, right) = (right, left);
        if (top > bottom) (top, bottom) = (bottom, top);
        return new(left, top, right, bottom);
    }

    /// <summary>Signed local Clsn3 after the supplied Width modifiers. The host chooses its scheduling boundary.</summary>
    public SourceActionLocalBox PlayerBox(string stateType, SourceActionWidth width = default,
        SourceActionSizes? sizes = null, float? front = null)
    {
        var source = sizes ?? Profile.Sizes;
        var size = stateType switch
        {
            "S" => source.Standing, "C" => source.Crouching, "A" => source.Airborne,
            "L" => Profile.Downed??throw new ArgumentException("Missing native downed box."),
            _ => throw new ArgumentException("Unsupported player posture.", nameof(stateType))
        };
        return LocalRect(-size.Back - width.PlayerBack, size.Top,
            (sizes == null ? front ?? size.Front : size.Front) + width.PlayerFront, size.Bottom);
    }

    private IReadOnlyList<SourceActionLocalBox>? OptionalLocalBoxes(IReadOnlyList<SourceActionBox>? raw)=>raw==null?null:LocalBoxes(raw);
    internal SourceActionCollision CollisionLayers(SourceActionElement pose,SourceActionLocalBox player)=>
        new(LocalBoxes(pose.Attack),LocalBoxes(pose.Hurt),player)
        {ThrowAttack=OptionalLocalBoxes(pose.ThrowAttack),ThrowHurt=OptionalLocalBoxes(pose.ThrowHurt),Guard=OptionalLocalBoxes(pose.Guard),
         GuardPoint=OptionalLocalBoxes(pose.GuardPoint),Reversal=OptionalLocalBoxes(pose.Reversal),ProjectileCancel=OptionalLocalBoxes(pose.ProjectileCancel)};
    private IReadOnlyList<SourceActionLocalBox> LocalBoxes(IReadOnlyList<SourceActionBox> raw)
    {
        if (raw.Count == 0) return Array.Empty<SourceActionLocalBox>();
        var boxes = new SourceActionLocalBox[raw.Count];
        for (int i = 0; i < boxes.Length; i++)
        {
            var box = raw[i];
            boxes[i] = LocalRect(box.Left * Profile.ScaleX, box.Top * Profile.ScaleY,
                box.Right * Profile.ScaleX, box.Bottom * Profile.ScaleY);
        }
        return Array.AsReadOnly(boxes);
    }

    public static SourceActionBank Parse(byte[] wire, string digest)
    {
        ArgumentNullException.ThrowIfNull(wire);
        Need(wire.Length is > 0 and <= 64 * 1024 * 1024 && Hex(digest) &&
             Convert.ToHexString(SHA256.HashData(wire)).Equals(digest, StringComparison.OrdinalIgnoreCase),
             "Action bank digest mismatch.");
        try
        {
            using var doc = JsonDocument.Parse(wire, new JsonDocumentOptions { MaxDepth = 96 });
            return new SourceActionBank(doc.RootElement.Clone(), digest.ToLowerInvariant());
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException
            or OverflowException or FormatException or NullReferenceException or IndexOutOfRangeException)
        {
            throw new ArgumentException("Malformed source action bank.", e);
        }
    }

    private static void Need(bool ok, string reason)
    {
        if (!ok) throw new ArgumentException(reason);
    }
    private static bool Hex(string? text) => text is { Length: 64 } && text.All(Uri.IsHexDigit);
    private static string Text(JsonElement row, string key) =>
        row.GetProperty(key).GetString() is { Length: > 0 and <= 4096 } s ? s
            : throw new ArgumentException("Missing action bank field " + key);
    // Negative-state reads use the same validated activation receipt as positive reads.
    // Inherited captures are not promoted until their native posture update is proved.
    internal string? BoundHitAttribute(SourceActionCursor cursor,SourceActionBank? borrowed=null)
    {
        ValidateCursor(cursor,borrowed);
        if(cursor.InheritedHit!=null)return null;
        return cursor.ActiveHit==null?"":cursor.ActiveHit.Values["attr"].Text;
    }
    private static void Shape(JsonElement row, params string[] keys)
    {
        var remaining = new HashSet<string>(keys, StringComparer.Ordinal);
        foreach (var p in row.EnumerateObject())
            Need(remaining.Remove(p.Name), "Duplicate or unknown field " + p.Name);
        Need(remaining.Count == 0, "Incomplete action bank row.");
    }
    private static Dictionary<string, JsonElement> Values(JsonElement row)
    {
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var p in row.EnumerateObject())
        {
            Need(values.Count < 160 && values.TryAdd(p.Name, p.Value), "Duplicate or excessive source operands.");
            ValidateExpression(p.Value);
        }
        return values;
    }

    private static SourceActionProfile ReadProfile(JsonElement row)
    {
        string[] keys=["life","power","scaleX","scaleY","height","standing","crouching","airborne","attackDistance"];
        bool authoredData=row.TryGetProperty("dataAttack",out var attack);
        if(authoredData)keys=[..keys,"dataAttack","dataDefence"];
        bool hasJuggle=row.TryGetProperty("dataAirJuggle",out var juggle);
        if(hasJuggle){keys=[..keys,"dataAirJuggle"];Need(juggle.GetInt32() is >=0 and <=100000,"Invalid native airjuggle.");}
        bool hasPoints=row.TryGetProperty("dataDizzyPoints",out var dizzyPoints);
        if(hasPoints){keys=[..keys,"dataDizzyPoints","dataGuardPoints"];Need(dizzyPoints.GetInt32()>=0&&row.GetProperty("dataGuardPoints").GetInt32()>=0,"Invalid native meter limits.");}
        bool hasMeters=row.TryGetProperty("contactMeters",out var meterDefaults);
        if(hasMeters){keys=[..keys,"contactMeters"];Need(hasPoints,"Unbound native meter limits.");}
        bool hasPower=row.TryGetProperty("contactPower",out var powerDefaults);
        if(hasPower)keys=[..keys,"contactPower"];
        bool hasHitPause=row.TryGetProperty("hitPauseInput",out var pauseInput);
        if(hasHitPause)keys=[..keys,"hitPauseInput"];
        bool hasPush=row.TryGetProperty("bodyPush",out var push);
        if(hasPush)keys=[..keys,"bodyPush"];
        bool hasCorner=row.TryGetProperty("legacyCornerPush",out var legacyCorner);
        bool hasHeight=row.TryGetProperty("guardHeight",out var guardHeight);if(hasHeight)keys=[..keys,"guardHeight"];
        bool hasProjWidth=row.TryGetProperty("projGuardDistance",out var projWidth);if(hasProjWidth)keys=[..keys,"projGuardDistance"];
        bool hasProjHeight=row.TryGetProperty("projGuardHeight",out var projHeight);if(hasProjHeight)keys=[..keys,"projGuardHeight"];
        bool hasDown=row.TryGetProperty("downed",out _);if(hasDown)keys=[..keys,"downed","lieDownTime"];
        if(hasCorner)keys=[..keys,"legacyCornerPush"];
        Shape(row,keys);
        Need(!hasCorner||hasPower,"Unproved common cornerpush constants.");
        if(hasHitPause){Shape(pauseInput,"commonSha256","enabled");Need(Text(pauseInput,"commonSha256")=="bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081","Unproved hitpause input constant.");}
        int life = row.GetProperty("life").GetInt32(), power = row.GetProperty("power").GetInt32();
        Need(life > 0 && power >= 0, "Invalid profile limits.");
        static float Read(JsonElement raw)
        {
            float value = BitConverter.UInt32BitsToSingle(raw.GetUInt32());
            Need(Math.Abs(value) <= 65536, "Invalid profile constant.");
            return value;
        }
        SourceActionSize Size(string name)
        {
            var box = row.GetProperty(name);
            Need(box.GetArrayLength() == 4, "Invalid player size box.");
            return new(Read(box[0]), Read(box[1]), Read(box[2]), Read(box[3]));
        }
        SourceBodyPushProfile? bodyPush=null;
        if(hasPush)
        {
            Shape(push,"weight","factor");
            int weight=push.GetProperty("weight").GetInt32();
            float factor=Read(push.GetProperty("factor"));
            Need(weight is >0 and <=1000000&&factor is >=0 and <=16,"Invalid native body push constants.");
            bodyPush=new(weight,factor);
        }
        var stand = Size("standing");
        var range = row.GetProperty("attackDistance");
        float height = Read(row.GetProperty("height"));
        Need(range.GetArrayLength() == 2 && height == -stand.Top, "Invalid player height or attack distance.");
        SourceContactPowerDefaults? contact=null;
        if(hasPower)
        {
            Shape(powerDefaults,"commonSha256","normalAttack","normalReceive","superAttack","superReceive");
            Need(Text(powerDefaults,"commonSha256")=="bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081","Unproved contact constants.");
            float Multiplier(string key){float value=Read(powerDefaults.GetProperty(key));Need(value>=0&&value<=16,"Invalid native contact power multiplier.");return value;}
            contact=new(Multiplier("normalAttack"),Multiplier("normalReceive"),Multiplier("superAttack"),Multiplier("superReceive"));
        }
        SourceContactMeterDefaults? meters=null;
        if(hasMeters)
        {
            Shape(meterDefaults,"commonSha256","normalDizzy","superDizzy","normalGuard","superGuard","enableDizzy","enableGuard");
            Need(Text(meterDefaults,"commonSha256")=="bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081","Unproved meter defaults.");
            float Mul(string key){float value=Read(meterDefaults.GetProperty(key));Need(value>=0&&value<=16,"Invalid native meter multiplier.");return value;}
            meters=new(Mul("normalDizzy"),Mul("superDizzy"),Mul("normalGuard"),Mul("superGuard"),meterDefaults.GetProperty("enableDizzy").GetBoolean(),meterDefaults.GetProperty("enableGuard").GetBoolean());
        }
        return new(life, power, Read(row.GetProperty("scaleX")), Read(row.GetProperty("scaleY")), height,
            new(stand, Size("crouching"), Size("airborne")), new(Read(range[0]), Read(range[1])))
            {ProjectileGuardDistance=hasProjWidth?new(Read(projWidth[0]),Read(projWidth[1])):null,ProjectileGuardHeight=hasProjHeight?new(Read(projHeight[0]),Read(projHeight[1])):null,GuardHeight=hasHeight?new(Read(guardHeight[0]),Read(guardHeight[1])):null,Downed=hasDown?Size("downed"):null,LieDownTime=hasDown?row.GetProperty("lieDownTime").GetInt32():null,DataAttack=authoredData?attack.GetInt32():null,DataAirJuggle=hasJuggle?juggle.GetInt32():null,DataDizzyPoints=hasPoints?dizzyPoints.GetInt32():null,DataGuardPoints=hasPoints?row.GetProperty("dataGuardPoints").GetInt32():null,ContactMeters=meters,DataDefence=authoredData?row.GetProperty("dataDefence").GetInt32():null,ContactPower=contact,BodyPush=bodyPush,LegacyCornerPush=hasCorner?legacyCorner.GetBoolean():null,HitPauseInput=hasHitPause?pauseInput.GetProperty("enabled").GetBoolean():null};
    }

    private SourceActionBank(JsonElement root, string digest)
    {
        Shape(root, "schema", "engine", "engineFiles", "archive", "definition", "definitionSource", "multipleDefinitions", "commandSource",
            "members", "order", "precedence", "equivalentAir", "commonReturns", "truncateDistance", "profile", "movement", "velocity",
            "states", "animations", "rejected", "rejectedAnimations", "negativeStates", "scope", "globalEffectsLinked", "battleAdmitted");
        Need(Text(root, "schema") == "source-action-bank-v1" && Text(root, "engine") == Engine &&
             Text(root, "scope") == "positive-root-only" && !root.GetProperty("globalEffectsLinked").GetBoolean() &&
             !root.GetProperty("battleAdmitted").GetBoolean(), "Unsupported action bank scope.");
        var sources = root.GetProperty("engineFiles");
        Shape(sources, EngineFiles.Keys.ToArray());
        foreach (var (path, pin) in EngineFiles) Need(Text(sources, path) == pin, "Unverified engine source.");
        Identity = digest;
        Archive = Text(root, "archive");
        Definition = Text(root, "definition");
        DefinitionSource = Text(root, "definitionSource");
        MultipleDefinitions = root.GetProperty("multipleDefinitions").GetBoolean();
        Need(Definition.EndsWith(".def", StringComparison.OrdinalIgnoreCase), "Invalid definition member.");
        CommandSource = Text(root, "commandSource");
        Need(Hex(Archive) && Hex(DefinitionSource) && Hex(CommandSource), "Invalid DEF identity.");
        var members = root.GetProperty("members").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString());
        var order = root.GetProperty("order").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Need(order.Length > 0 && order.Distinct().Count() == order.Length && order.All(n => members.ContainsKey(n)) &&
             members.Keys.All(k => k.Length is > 0 and <= 4096) && members.Values.All(Hex), "Unproved CNS ownership.");
        bool common = root.GetProperty("commonReturns").GetBoolean();
        _truncateDistance = root.GetProperty("truncateDistance").GetBoolean();
        Profile = ReadProfile(root.GetProperty("profile"));
        var movement = root.GetProperty("movement");
        string[] movementFields=["stand.friction", "crouch.friction", "yaccel", "stand.friction.threshold", "crouch.friction.threshold"];
        if(movement.TryGetProperty("air.gethit.trip.groundlevel",out _))movementFields=[..movementFields,"air.gethit.trip.groundlevel"];
        if(movement.TryGetProperty("air.gethit.groundlevel",out _))movementFields=[..movementFields,"air.gethit.groundlevel"];
        if(movement.TryGetProperty("down.bounce.offset.x",out _))movementFields=[..movementFields,"air.gethit.groundrecover.ground.threshold","air.gethit.airrecover.threshold","down.bounce.offset.x","down.bounce.offset.y","down.bounce.yaccel","down.bounce.groundlevel","down.friction.threshold"];
        if(movement.TryGetProperty("air.gethit.airrecover.yaccel",out _))movementFields=[..movementFields,"air.gethit.groundrecover.groundlevel","air.gethit.airrecover.yaccel"];
        Shape(movement,movementFields);
        foreach (var p in movement.EnumerateObject())
        {
            float value = BitConverter.UInt32BitsToSingle(p.Value.GetUInt32());
            Need(value >= (p.Name.Contains("recover")&&p.Name.EndsWith("threshold")||p.Name.Contains("offset")?-256:0) && value <= (p.Name.EndsWith(".friction", StringComparison.Ordinal) ? 1 : 256),
                "Invalid source movement.");
            _movement.Add(p.Name, value);
        }
        var velocity = root.GetProperty("velocity");
        string[] baseVelocity=["velocity.walk.fwd.x","velocity.walk.back.x","velocity.run.fwd.x","velocity.run.fwd.y","velocity.run.back.x","velocity.run.back.y"];
        string[] jumpVelocity=["velocity.jump.neu.x","velocity.jump.y","velocity.jump.back.x","velocity.jump.fwd.x","velocity.runjump.back.x","velocity.runjump.fwd.x","velocity.runjump.y"];
        if(velocity.TryGetProperty("velocity.jump.y",out _))baseVelocity=[..baseVelocity,..jumpVelocity];
        if(velocity.TryGetProperty("velocity.air.gethit.groundrecover.x",out _))baseVelocity=[..baseVelocity,"velocity.air.gethit.groundrecover.x","velocity.air.gethit.groundrecover.y","velocity.air.gethit.airrecover.mul.x","velocity.air.gethit.airrecover.mul.y","velocity.air.gethit.airrecover.add.x","velocity.air.gethit.airrecover.add.y","velocity.air.gethit.airrecover.up","velocity.air.gethit.airrecover.down","velocity.air.gethit.airrecover.fwd","velocity.air.gethit.airrecover.back"];
        Shape(velocity,baseVelocity);
        foreach (var p in velocity.EnumerateObject())
        {
            float value = BitConverter.UInt32BitsToSingle(p.Value.GetUInt32());
            Need(Math.Abs(value) <= 256, "Invalid velocity constant.");
            _movement.Add(p.Name, value);
        }
        var failures = new List<SourceActionIssue>();
        var guarded = new List<SourceActionIssue>();
        var external = new List<SourceActionIssue>();
        bool Owned(int state, string file) => order.Contains(file) || common && file == Common &&
            (state is 0 or 10 or 11 or 12 or 20 or 50 or 52 or 100 or 105 or 106 or 120 or 130 or 131 or 140 || GroundReactionState(state));
        foreach (var row in root.GetProperty("negativeStates").EnumerateArray())
        {
            Shape(row, "state", "file", "line", "controllers");
            int n = row.GetProperty("state").GetInt32();
            string file = Text(row, "file");
            int line = row.GetProperty("line").GetInt32();
            Need(n < 0 && line > 0 && order.Contains(file), "Invalid external controller owner.");
            foreach (var c in row.GetProperty("controllers").EnumerateArray())
            {
                Shape(c, "line", "kind");
                int at = c.GetProperty("line").GetInt32();
                Need(at > line, "External controller source order.");
                external.Add(new(n, file, at, c.GetProperty("kind").GetString() ?? "",
                    n == -1 ? "Selection is external." : "Global controller is not executed by the positive phase."));
                line = at;
            }
        }
        foreach (var row in root.GetProperty("rejected").EnumerateArray())
        {
            Shape(row, "state", "file", "line", "kind", "reason");
            int n = row.GetProperty("state").GetInt32(), line = row.GetProperty("line").GetInt32();
            string file = Text(row, "file");
            Need(Owned(n, file) && line > 0, "Unbound source rejection.");
            failures.Add(new(n, file, line,
                row.GetProperty("kind").GetString() ?? "", Text(row, "reason")));
        }
        Dictionary<int, string> badAir = [];
        foreach (var row in root.GetProperty("rejectedAnimations").EnumerateArray())
        {
            Shape(row, "animation", "reason");
            int n = row.GetProperty("animation").GetInt32();
            Need(n >= 0 && badAir.TryAdd(n, Text(row, "reason")), "Ambiguous AIR rejection.");
        }
        foreach (var row in root.GetProperty("animations").EnumerateArray())
        {
            var air = new ActionAir(row);
            Need(!badAir.ContainsKey(air.Id) && _air.Count < 16384 && _air.TryAdd(air.Id, air), "Ambiguous AIR.");
        }
        foreach (var row in root.GetProperty("states").EnumerateArray())
        {
            Shape(row, "state", "file", "line", "header", "controllers");
            int n = row.GetProperty("state").GetInt32(), line = row.GetProperty("line").GetInt32();
            string file = Text(row, "file");
            Need(n is >= 0 and <= 9_999_999 && line > 0 && Owned(n, file),
                 "Invalid positive state definition.");
            var header = Values(row.GetProperty("header"));
            ValidateFields("statedef", header);
            Need(Text(header["movetype"],"value")!="H"||GroundReactionState(n)||order.Contains(file),"Unproved reaction state header.");
            if (header.TryGetValue("anim", out var entry) && Text(entry, "kind") == "number" &&
                int.TryParse(Text(entry, "value"), NumberStyles.None, CultureInfo.InvariantCulture, out int id))
                Need(_air.ContainsKey(id), "Missing StateDef AIR.");
            List<Site> sites = [];
            int ordinary = 0, motions = 0, prior = line, priorOrdinal=0;
            foreach (var site in row.GetProperty("controllers").EnumerateArray())
            {
                bool called=site.TryGetProperty("callPath",out var path);
                if(called)Shape(site,"kind","line","condition","values","persistent","ignoreHitPause","barrier","originLine","callOrdinal","callPath");
                else Shape(site, "kind", "line", "condition", "values", "persistent", "ignoreHitPause", "barrier");
                string kind = Text(site, "kind");
                int at = site.GetProperty("line").GetInt32(), period = site.GetProperty("persistent").GetInt32();
                bool motion = kind is "veladd" or "velset" or "velmul" or "posadd" or "posset";
                int origin=at,ordinal=0;int[]? callPath=null;
                if(called)
                {
                    origin=site.GetProperty("originLine").GetInt32();ordinal=site.GetProperty("callOrdinal").GetInt32();
                    callPath=path.EnumerateArray().Select(x=>x.GetInt32()).ToArray();
                    Need(common&&file==Common&&(GroundReactionState(n)||n is 120 or 130 or 131 or 140)&&
                         callPath.Length is >=1 and <=3&&callPath[0]==at&&origin>0&&origin<callPath[^1]&&
                         callPath.Zip(callPath.Skip(1),(a,b)=>a>b).All(x=>x)&&
                         ordinal==(at==prior?priorOrdinal+1:1),
                         "Unproved common ground call provenance.");
                }
                Need((at>prior||called&&at==prior&&priorOrdinal>0)&&period is >=0 and <=128,"Invalid controller order or persistence.");
                prior=at;priorOrdinal=ordinal;
                string? barrier = site.GetProperty("barrier").GetString();
                var condition = site.GetProperty("condition");
                ValidateExpression(condition, guarded: reason => guarded.Add(new(n, file, at, kind, reason)));
                var values = Values(site.GetProperty("values"));
                if (barrier == null)
                {
                    Need(kind!="afterimagetime"||!site.GetProperty("ignoreHitPause").GetBoolean(),"Unproved AfterImageTime hitpause history.");
                    if(kind=="afterimage")Need((values.TryGetValue("ignorehitpause",out var ihp)&&Text(ihp,"value")=="1")==site.GetProperty("ignoreHitPause").GetBoolean(),"Mixed AfterImage hitpause receipt.");
                    ValidateFields(kind, values);
                    Need(!(kind=="palfx"&&values.ContainsKey("color")&&values.Count==5||
                           kind=="fightfxexplod"&&Text(values["supermovetime"],"kind")=="unary")||
                         Text(header["movetype"],"value")=="H","Unproved foreign presentation controller scope.");
                    Need(kind!="changeanim2"||Text(header["movetype"],"value")=="H"||GroundReactionState(n)||n is 120 or 130 or 131 or 140,
                         "Unproved foreign reaction controller scope.");
                }
                else
                {
                    Need(barrier.Length > 0 && values.Count == 0, "Malformed action barrier.");
                    guarded.Add(new(n, file, at, kind, barrier));
                }
                var code = new Controller(kind, condition, period, site.GetProperty("ignoreHitPause").GetBoolean(), values);
                sites.Add(new Site(origin, code, motion ? ~motions++ : ordinary++, barrier,callPath,ordinal));
            }
            Need(ordinary <= 128 && motions <= 16 && _states.Count < 4096, "Controller budget exceeded.");
            _states.Add(n, new(n, file, line, header, sites.ToArray(), ordinary, motions,
                sites.Any(s => s.Slot >= 0 && s.Code.Persistent > 1), sites.Any(s => s.Slot < 0 && s.Code.Persistent > 1)));
        }
        Need(failures.All(r => r.State >= 0 && !_states.ContainsKey(r.State)), "Rejected body was also installed.");
        (BorrowedReactionCandidates,BorrowedRecoveryCandidates)=ValidateBorrowedReactionCandidates();
        Rejected = failures.AsReadOnly();
        Guarded = guarded.AsReadOnly();
        ExternalControllers = external.AsReadOnly();
        RejectedAnimations = new ReadOnlyDictionary<int, string>(badAir);
        OwnActions = badAir.Count == 0 ? Array.AsReadOnly(_air.Keys.Order().ToArray()) : null;
        ValidatePrecedence(root, order);
    }

    private static int? LiteralSite(Site s,string name)=>s.Barrier==null&&s.Code.Values.TryGetValue(name,out var v)&&Text(v,"kind")=="number"&&
        int.TryParse(Text(v,"value"),NumberStyles.None,CultureInfo.InvariantCulture,out int id)?id:null;
    private static bool RecoveryHeader(Body b)=>Text(b.Header["type"],"value")=="L"&&Text(b.Header["movetype"],"value")=="I"&&Text(b.Header["physics"],"value")=="N";
    private static bool TerminalForeignRecovery(Body b)
    {
        if(b.Header.Count!=3||!RecoveryHeader(b)||b.Sites.Length==0)return false;
        static bool EqualZero(JsonElement e,string name)
        {
            if(Text(e,"kind")!="binary"||Text(e,"value")!="=")return false;
            var a=e.GetProperty("args");
            return a.GetArrayLength()==2&&Text(a[0],"kind")=="symbol"&&Text(a[0],"value")==name&&Text(a[1],"kind")=="number"&&Text(a[1],"value")=="0";
        }
        static bool Pure(JsonElement e)=>Text(e,"kind") is not ("assign" or "unresolved")&&
            !(Text(e,"kind")=="symbol"&&Text(e,"value")=="random")&&e.GetProperty("args").EnumerateArray().All(Pure);
        if(b.Sites.Any(s=>s.Barrier!=null||s.Code.Kind is not ("changeanim" or "velset" or "nothitby" or "hitfallset" or "selfstate")||
            s.Code.Persistent!=1||s.Code.IgnoreHitPause||s.CallPath!=null||!Pure(s.Code.Condition)||!s.Code.Values.Values.All(Pure)))return false;
        var exit=b.Sites[^1];
        if(exit.Code.Kind!="selfstate"||exit.Code.Values.Count!=2||LiteralSite(exit,"value")!=0||LiteralSite(exit,"ctrl")!=1||!EqualZero(exit.Code.Condition,"animtime")||
            b.Sites.Take(b.Sites.Length-1).Any(s=>s.Code.Kind=="selfstate"))return false;
        var fall=b.Sites.Where(s=>s.Code.Kind=="hitfallset").ToArray();
        if(fall.Length!=1||LiteralSite(fall[0],"value")!=1||!EqualZero(fall[0].Code.Condition,"animtime"))return false;
        if(b.Sites.Any(s=>s.Code.Kind=="velset"&&(s.Code.Values.Count!=1||LiteralSite(s,"x")!=0||!EqualZero(s.Code.Condition,"time"))||
            s.Code.Kind=="changeanim"&&(s.Code.Values.Count!=1||!s.Code.Values.ContainsKey("value"))))return false;
        return b.Sites.Any(s=>s.Code.Kind=="changeanim")&&b.Sites.Any(s=>s.Code.Kind=="nothitby"&&
            Text(s.Code.Condition,"kind")=="number"&&Text(s.Code.Condition,"value")=="1"&&s.Code.Values.TryGetValue("value",out var v)&&
            Text(v,"kind")=="string"&&Text(v,"value")=="SCA");
    }
    internal bool OwnsBorrowedRecoveryEdge(int from,int target)=>
        BorrowedReactionCandidates.Contains(from)&&BorrowedRecoveryCandidates.Contains(target)&&_states.TryGetValue(from,out var previous)&&
        previous.Sites.Any(s=>s.Code.Kind=="changestate"&&LiteralSite(s,"value")==target);
    private (IReadOnlyList<int>,IReadOnlyList<int>) ValidateBorrowedReactionCandidates()
    {
        bool IsH(Body b)=>Text(b.Header["movetype"],"value")=="H";
        var reached=new HashSet<int>();var recovery=new HashSet<int>();var throwIssuers=new HashSet<int>();var queue=new Queue<int>();
        void Add(int? n)
        {
            if(n is int id&&_states.TryGetValue(id,out var target)&&IsH(target)&&reached.Add(id))queue.Enqueue(id);
        }
        IReadOnlyList<int> ThrowDestinations(JsonElement e,int depth=0)
        {
            if(Text(e,"kind")=="number"&&int.TryParse(Text(e,"value"),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int n)&&n>=0)return [n];
            if(depth>=4||Text(e,"kind")!="call"||Text(e,"value") is not ("ifelse" or "cond"))return [];
            var args=e.GetProperty("args").EnumerateArray().ToArray();
            if(args.Length!=3)return [];
            var a=ThrowDestinations(args[1],depth+1);var b=ThrowDestinations(args[2],depth+1);
            return a.Count!=0&&b.Count!=0?a.Concat(b).Distinct().ToArray():[];
        }
        foreach(var b in _states.Values.Where(b=>Text(b.Header["movetype"],"value") is "A" or "I" or "U"))
            foreach(var site in b.Sites.Where(s=>s.Code.Kind=="hitdef"&&s.Barrier==null))
                if(!site.Code.Values.ContainsKey("p2getp1state")||LiteralSite(site,"p2getp1state")==1)
                {
                    Add(LiteralSite(site,"p2stateno"));
                    // Match the compiler's finite projectile-Helper posture branch.
                    if(site.Code.Values.TryGetValue("attr",out var helperAttr)&&helperAttr.TryGetProperty("value",out var hav)&&hav.ValueKind==JsonValueKind.String&&hav.GetString()=="S,HP"&&
                        site.Code.Values.TryGetValue("p2stateno",out var dynamicTarget)&&Text(dynamicTarget,"kind")=="call"&&Text(dynamicTarget,"value")=="ifelse")
                    {
                        var args=dynamicTarget.GetProperty("args");
                        if(args.GetArrayLength()==3&&Text(args[0],"kind")=="binary"&&Text(args[0],"value")=="!=")
                        {
                            var cmp=args[0].GetProperty("args");
                            if(cmp.GetArrayLength()==2&&Text(cmp[0],"kind")=="symbol"&&Text(cmp[0],"value")=="p2statetype"&&
                                Text(cmp[1],"kind")=="string"&&Text(cmp[1],"value")=="A"&&
                                Text(args[1],"kind")=="number"&&Text(args[2],"kind")=="number"&&
                                int.TryParse(Text(args[1],"value"),out int standing)&&int.TryParse(Text(args[2],"value"),out int air)&&
                                _states.TryGetValue(standing,out var standBody)&&IsH(standBody)&&_states.TryGetValue(air,out var airBody)&&IsH(airBody))
                            {Add(standing);Add(air);}
                        }
                    }
                    if(site.Code.Values.TryGetValue("attr",out var attr)&&attr.TryGetProperty("value",out var av)&&av.ValueKind==JsonValueKind.String&&
                        (av.GetString()=="S,NT"||av.GetString()=="S,SA"&&site.Code.Values.TryGetValue("priority.type",out var priority)&&Text(priority,"value")=="MISS"&&
                            site.Code.Values.TryGetValue("guardflag",out var guard)&&guard.TryGetProperty("value",out var gv)&&gv.GetString()=="MA"&&LiteralSite(site,"damage")==0&&
                            LiteralSite(site,"numhits")==0&&LiteralSite(site,"hitpausedefender")==12&&LiteralSite(site,"p2stateno") is int capturedVictim&&
                            _states.TryGetValue(capturedVictim,out var capturedBody)&&IsH(capturedBody))&&site.Code.Values.ContainsKey("p1stateno"))
                    {
                        // Some native throws seize first, then issue TargetState
                        // from their own destination body (no initial p2stateno).
                        if(site.Code.Values.TryGetValue("p2stateno",out var target))
                            foreach(int n in ThrowDestinations(target))Add(n);
                        foreach(int n in ThrowDestinations(site.Code.Values["p1stateno"]))throwIssuers.Add(n);
                    }
                }
        foreach(var b in _states.Values.Where(b=>Text(b.Header["movetype"],"value") is "A" or "I" or "U"))
        {
            var hitIds=b.Sites.Where(s=>s.Code.Kind=="hitdef"&&s.Barrier==null&&
                s.Code.Values.TryGetValue("attr",out var attr)&&attr.TryGetProperty("value",out var attrValue)&&attrValue.ValueKind==JsonValueKind.String&&attrValue.GetString()!.EndsWith("A",StringComparison.Ordinal))
                .Select(s=>LiteralSite(s,"id")).Where(id=>id.HasValue).ToHashSet();
            foreach(var site in b.Sites.Where(s=>s.Code.Kind=="targetstate"&&s.Barrier==null))
                if(LiteralSite(site,"id") is int id&&hitIds.Contains(id))Add(LiteralSite(site,"value"));
        }
        foreach(var body in _states.Values)
            foreach(var route in DelayedCarryRoutes(body))
                foreach(var site in route.Finish.Sites.Where(s=>s.Code.Kind=="targetstate"&&s.Barrier==null))
                    Add(LiteralSite(site,"value"));
        foreach(var body in _states.Values)
            foreach(var route in CountedStrikeCaptureRoutes(body))
            {Add(route.Hold);Add(route.Release);}
        foreach(int n in throwIssuers)
            if(_states.TryGetValue(n,out var issuer))
                foreach(var site in issuer.Sites.Where(s=>s.Code.Kind=="targetstate"&&s.Barrier==null))
                    Add(LiteralSite(site,"value"));
        while(queue.TryDequeue(out int state))
            foreach(var site in _states[state].Sites.Where(s=>s.Code.Kind=="changestate"))
            {
                var target=LiteralSite(site,"value");Add(target);
                if(target is int id&&!GroundReactionState(id)&&_states.TryGetValue(id,out var body)&&TerminalForeignRecovery(body))recovery.Add(id);
            }
        var disconnected=_states.Values.Where(b=>!( (!IsH(b)||GroundReactionState(b.State)||reached.Contains(b.State))&&
            (!RecoveryHeader(b)||GroundReactionState(b.State)||recovery.Contains(b.State)) )).Select(b=>b.State).ToArray();
        Need(disconnected.Length==0,"Unproved compiled borrowed reaction reachability: "+string.Join(",",disconnected));
        return (Array.AsReadOnly(reached.Order().ToArray()),Array.AsReadOnly(recovery.Order().ToArray()));
    }

    // Discovery is independent of the live payment ledger. The live host
    // must additionally prove the exact counted hit site and bound target.
    private IEnumerable<(int HitSite,int HitId,int Finish,int Hold,int Release)> CountedStrikeCaptureRoutes(Body body)
    {
        static bool Compare(JsonElement c,string symbol,int value)
        {
            if(Text(c,"kind")!="binary"||Text(c,"value")!="=")return false;
            var a=c.GetProperty("args");
            return a.GetArrayLength()==2&&Text(a[0],"kind")=="symbol"&&Text(a[0],"value")==symbol&&
                Text(a[1],"kind")=="number"&&Text(a[1],"value")==value.ToString(CultureInfo.InvariantCulture);
        }
        static bool NegativePayment(Site s)
        {
            if(s.Barrier!=null||s.Code.Kind!="targetlifeadd"||!s.Code.Values.TryGetValue("value",out var v)||
                Text(v,"kind")!="unary"||Text(v,"value")!="-")return false;
            var a=v.GetProperty("args");
            return a.GetArrayLength()==1&&Text(a[0],"kind")=="number"&&int.TryParse(Text(a[0],"value"),out int n)&&n>0;
        }
        bool H(int n)=>_states.TryGetValue(n,out var t)&&Text(t.Header["movetype"],"value")=="H";
        if(Text(body.Header["movetype"],"value")!="A")yield break;
        for(int i=0;i<body.Sites.Length;i++)
        {
            var edge=body.Sites[i];
            if(edge.Barrier!=null||edge.Code.Kind!="changestate"||!Compare(edge.Code.Condition,"movehit",1)||
                LiteralSite(edge,"value") is not int finish||!_states.TryGetValue(finish,out var b)||Text(b.Header["movetype"],"value")!="A")continue;
            var transfers=b.Sites.Where(s=>s.Code.Kind=="targetstate").ToArray();
            if(transfers.Length!=2||transfers.Any(t=>t.Barrier!=null||t.Code.Values.ContainsKey("id"))||
                LiteralSite(transfers[0],"value") is not int hold||LiteralSite(transfers[1],"value") is not int release||hold==release||!H(hold)||!H(release)||
                !Compare(transfers[0].Code.Condition,"time",0)||!b.Sites.Any(s=>s.Code.Kind=="targetbind"&&LiteralSite(s,"time")==1)||
                !b.Sites.Any(NegativePayment))continue;
            for(int j=0;j<i;j++)
            {
                var hit=body.Sites[j];
                if(hit.Barrier==null&&hit.Code.Kind=="hitdef"&&hit.Code.Values.TryGetValue("attr",out var attr)&&Text(attr,"value")=="S,SA"&&
                    LiteralSite(hit,"damage") is >0&&LiteralSite(hit,"kill")==0&&!hit.Code.Values.ContainsKey("p1stateno")&&!hit.Code.Values.ContainsKey("p2stateno")&&
                    (!hit.Code.Values.ContainsKey("id")||LiteralSite(hit,"id")!=null))
                    yield return(j,LiteralSite(hit,"id")??0,finish,hold,release);
            }
        }
    }

    internal SourceCountedStrikeCapturePlan? CountedStrikeCapturePlan(int initial,int hitSite,int hitId)
    {
        if(!_states.TryGetValue(initial,out var body))return null;
        var routes=CountedStrikeCaptureRoutes(body).Where(r=>r.HitSite==hitSite&&r.HitId==hitId).ToArray();
        if(routes.Length!=1)return null;
        var r=routes[0];
        bool AirReceiver(int n)=>BorrowedReactionCandidates.Contains(n)&&_states.TryGetValue(n,out var receiver)&&
            Text(receiver.Header["type"],"value")=="A"&&Text(receiver.Header["movetype"],"value")=="H"&&Text(receiver.Header["physics"],"value")=="N"&&
            receiver.Sites.All(s=>s.Barrier==null);
        if(!AirReceiver(r.Hold)||!AirReceiver(r.Release))return null;
        return new(initial,hitSite,hitId,r.Finish,r.Hold,r.Release);
    }

    // Exact delayed zero-damage strike -> foreign capture -> authored
    // own carry branch -> edge transition -> bound-damage body.
    private IEnumerable<(int HitId,int Victim,Body Carry,Body Finish)> DelayedCarryRoutes(Body body)
    {
        static bool Compare(JsonElement c,string op,string symbol,int value)
        {
            if(Text(c,"kind")!="binary"||Text(c,"value")!=op)return false;
            var a=c.GetProperty("args");
            return a.GetArrayLength()==2&&Text(a[0],"kind")=="symbol"&&Text(a[0],"value")==symbol&&
                Text(a[1],"kind")=="number"&&Text(a[1],"value")==value.ToString(CultureInfo.InvariantCulture);
        }
        static bool AfterCapture(JsonElement c,int victim)
        {
            if(Text(c,"kind") is not ("binary" or "group")||Text(c,"value")!="&&")return false;
            var a=c.GetProperty("args");
            return a.GetArrayLength()==2&&Text(a[0],"kind")=="symbol"&&Text(a[0],"value")=="movehit"&&Compare(a[1],"=","p2stateno",victim);
        }
        if(Text(body.Header["movetype"],"value")!="A")yield break;
        var sites=body.Sites;
        for(int i=0;i<sites.Length;i++)
        {
            var transfer=sites[i];
            if(transfer.Barrier!=null||transfer.Code.Kind!="targetstate"||LiteralSite(transfer,"id") is not int hitId||
                LiteralSite(transfer,"value") is not int victim||!_states.TryGetValue(victim,out var captured)||
                Text(captured.Header["movetype"],"value")!="H"||!Compare(transfer.Code.Condition,"=","movehit",1))continue;
            if(!sites.Take(i).Any(s=>s.Barrier==null&&s.Code.Kind=="hitdef"&&LiteralSite(s,"id")==hitId&&
                s.Code.Values.TryGetValue("attr",out var attr)&&Text(attr,"value")=="S,SA"&&
                s.Code.Values.TryGetValue("priority.type",out var priority)&&Text(priority,"value")=="MISS"&&
                LiteralSite(s,"fall")==1&&(!s.Code.Values.ContainsKey("damage")||LiteralSite(s,"damage")==0)&&
                !s.Code.Values.ContainsKey("p1stateno")&&!s.Code.Values.ContainsKey("p2stateno")))continue;
            foreach(var branch in sites.Skip(i+1))
            {
                if(branch.Barrier!=null||branch.Code.Kind!="changestate"||!AfterCapture(branch.Code.Condition,victim)||
                    LiteralSite(branch,"value") is not int carryId||!_states.TryGetValue(carryId,out var carry)||
                    Text(carry.Header["movetype"],"value")!="A"||!carry.Sites.Any(s=>s.Barrier==null&&s.Code.Kind=="targetbind"&&
                        s.Code.Values.TryGetValue("time",out var t)&&Text(t,"value")=="-1"))continue;
                foreach(var edge in carry.Sites)
                {
                    if(edge.Barrier!=null||edge.Code.Kind!="changestate"||!Compare(edge.Code.Condition,"<=","frontedgebodydist",0)||
                        LiteralSite(edge,"value") is not int finishId||!_states.TryGetValue(finishId,out var finish)||
                        Text(finish.Header["movetype"],"value")!="A"||!finish.Sites.Any(s=>s.Barrier==null&&s.Code.Kind=="targetbind")||
                        !finish.Sites.Any(s=>s.Barrier==null&&s.Code.Kind=="targetlifeadd"))continue;
                    yield return(hitId,victim,carry,finish);
                }
            }
        }
    }

    internal SourceDelayedCarryPlan? DelayedCarryPlan(int initial,int hitId)
    {
        if(!_states.TryGetValue(initial,out var body))return null;
        var routes=DelayedCarryRoutes(body).Where(r=>r.HitId==hitId).ToArray();
        if(routes.Length!=1)return null;
        var route=routes[0];
        var targets=route.Finish.Sites.Where(s=>s.Barrier==null&&s.Code.Kind=="targetstate"&&!s.Code.Values.ContainsKey("id"))
            .Select(s=>LiteralSite(s,"value")).ToArray();
        var exits=route.Finish.Sites.Where(s=>s.Barrier==null&&s.Code.Kind=="changestate").Select(s=>LiteralSite(s,"value")).ToArray();
        bool GroundVictim(int state)=>BorrowedReactionCandidates.Contains(state)&&_states.TryGetValue(state,out var v)&&
            Text(v.Header["type"],"value")=="S"&&Text(v.Header["movetype"],"value")=="H"&&Text(v.Header["physics"],"value")=="N";
        if(targets.Length!=2||targets[0] is not int hold||targets[1] is not int release||hold==release||
            !GroundVictim(route.Victim)||!GroundVictim(hold)||!GroundVictim(release)||exits.Length!=1||
            exits[0] is not int recover||!_states.TryGetValue(recover,out var recovery)||Text(recovery.Header["movetype"],"value")!="I")return null;
        return new(initial,hitId,route.Victim,route.Carry.State,route.Finish.State,hold,release,recover);
    }

    // A suppressed definition never authorizes a second body. Tie the chosen
    // source site to the compiled state (or its rejection) and DEF load order.
    private void ValidatePrecedence(JsonElement root, string[] order)
    {
        var receipt = root.GetProperty("precedence");
        if (receipt.ValueKind != JsonValueKind.Null)
        {
            Shape(receipt, "rule", "compilerOrder", "suppressedDefinitions");
            Need(Text(receipt, "rule") == "CNS-cross-file-nonnegative-first-definition" &&
                 receipt.GetProperty("compilerOrder").EnumerateArray().Select(e => e.GetString()).SequenceEqual(order),
                 "Unverified CNS precedence.");
            var seen = new HashSet<int>();
            foreach (var row in receipt.GetProperty("suppressedDefinitions").EnumerateArray())
            {
                Shape(row, "state", "selected", "suppressed");
                int state = row.GetProperty("state").GetInt32();
                var selected = row.GetProperty("selected");
                Shape(selected, "file", "line");
                string file = Text(selected, "file");
                int line = selected.GetProperty("line").GetInt32();
                int prior = Array.IndexOf(order, file);
                Need(prior >= 0 && line > 0 && seen.Add(state) &&
                     (_states.TryGetValue(state, out var body) ? body.File == file && body.Line == line :
                         Rejected.Any(r => r.State == state && r.File == file && r.Line >= line)),
                     "Unbound first CNS definition.");
                var later = row.GetProperty("suppressed");
                Need(later.GetArrayLength() > 0, "Empty CNS precedence.");
                foreach (var site in later.EnumerateArray())
                {
                    Shape(site, "file", "line");
                    int rank = Array.IndexOf(order, Text(site, "file"));
                    Need(rank > prior && site.GetProperty("line").GetInt32() > 0, "Nonsequential CNS precedence.");
                    prior = rank;
                }
            }
            Need(seen.Count > 0, "Empty CNS precedence receipt.");
        }
        var equivalent = root.GetProperty("equivalentAir");
        if (equivalent.ValueKind == JsonValueKind.Null) return;
        Shape(equivalent, "rule", "actions");
        var rule=Text(equivalent,"rule");
        Need(rule is "equivalent-first-air-definition" or "valid-visual-first-air-definition" or "valid-collision-first-air-definition", "Unverified AIR precedence.");
        var ids = new HashSet<int>();
        bool visualFirst=false,collisionFirst=false;
        foreach (var row in equivalent.GetProperty("actions").EnumerateArray())
        {
            bool visual=row.TryGetProperty("visualOnly",out var marker);
            bool collision=row.TryGetProperty("collisionFirst",out var collisionMarker);
            Need(!(visual&&collision),"Mixed AIR precedence markers.");
            if(visual)Shape(row,"action","selectedLine","suppressedLines","visualOnly");
            else if(collision)Shape(row,"action","selectedLine","suppressedLines","collisionFirst");
            else Shape(row,"action","selectedLine","suppressedLines");
            int id = row.GetProperty("action").GetInt32();
            if(visual)
            {
                Need((rule is "valid-visual-first-air-definition" or "valid-collision-first-air-definition")&&marker.ValueKind==JsonValueKind.True&&
                    _air.TryGetValue(id,out var chosen)&&chosen.CollisionFree,"Unproved differing visual AIR definition.");
                visualFirst=true;
            }
            if(collision)
            {
                Need(rule=="valid-collision-first-air-definition"&&collisionMarker.ValueKind==JsonValueKind.True&&
                    _air.ContainsKey(id),"Unproved differing collision AIR definition.");
                collisionFirst=true;
            }
            int line = row.GetProperty("selectedLine").GetInt32();
            var later = row.GetProperty("suppressedLines");
            Need(ids.Add(id) && (_air.ContainsKey(id) || RejectedAnimations.ContainsKey(id)) &&
                 line > 0 && later.GetArrayLength() > 0, "Unbound first AIR definition.");
            foreach (var n in later.EnumerateArray())
            {
                int next = n.GetInt32();
                Need(next > line, "Nonsequential AIR precedence.");
                line = next;
            }
        }
        Need(ids.Count > 0 && (rule=="valid-collision-first-air-definition")==collisionFirst&&
            (collisionFirst||(rule=="valid-visual-first-air-definition")==visualFirst), "Empty or malformed AIR precedence receipt.");
    }

    private sealed class ActionAir
    {
        public readonly int Id;
        private readonly SourceActionElement[] _elements;
        internal bool CollisionFree=>_elements.All(e=>e.Attack.Count==0&&e.Hurt.Count==0);
        internal bool FiniteNonAttackingHold=>_total is >0 and <=600&&_elements.All(e=>e.Attack.Count==0&&
            e.ThrowAttack is not {Count:>0}&&e.GuardPoint is not {Count:>0}&&e.Reversal is not {Count:>0}&&e.ProjectileCancel is not {Count:>0});
        private readonly IReadOnlyList<int> _durations;
        private readonly int[] _starts;
        private readonly int _loop, _total;

        private static IReadOnlyList<SourceActionBox> Boxes(JsonElement row)
        {
            Need(row.ValueKind==JsonValueKind.Array&&row.GetArrayLength()<=128, "Invalid or excessive AIR boxes.");
            var boxes = new List<SourceActionBox>();
            foreach (var box in row.EnumerateArray())
            {
                Need(box.ValueKind==JsonValueKind.Array&&box.GetArrayLength()==4&&box.EnumerateArray().All(n=>n.ValueKind==JsonValueKind.Number&&n.TryGetInt32(out _)), "Invalid AIR rectangle.");
                var b = new SourceActionBox(box[0].GetInt32(), box[1].GetInt32(), box[2].GetInt32(), box[3].GetInt32());
                Need(b.Left <= b.Right && b.Top <= b.Bottom, "Unordered collision box.");
                boxes.Add(b);
            }
            return boxes.AsReadOnly();
        }

        public ActionAir(JsonElement row)
        {
            Shape(row, "id", "loop", "elements");
            Id = row.GetProperty("id").GetInt32();
            _loop = row.GetProperty("loop").GetInt32();
            var cells = row.GetProperty("elements");
            int count = cells.GetArrayLength();
            Need(Id is >= 0 and <= 9_999_999 && count is > 0 and <= 512 && _loop >= 0 && _loop < count,
                "Invalid action or loop index.");
            _elements = new SourceActionElement[count];
            _starts = new int[count];
            int i = 0;
            foreach (var cell in cells.EnumerateArray())
            {
                bool authoredClash=cell.TryGetProperty("projectileClash",out var clash);
                bool reflect=cell.TryGetProperty("projectileReflect",out var reflectNode),reflectable=cell.TryGetProperty("projectileReflectable",out var reflectableNode);
                string[] fields=["group","image","x","y","time","flip","attack","hurt","appearance",..(authoredClash?new[]{"projectileClash"}:[]),..(reflect?new[]{"projectileReflect"}:[]),..(reflectable?new[]{"projectileReflectable"}:[])];
                string[] layers=["throwAttack","throwHurt","guard","guardPoint","reversal","projectileCancel","projectileCancelHurt"];
                bool hasGpRule=cell.TryGetProperty("guardPointRule",out var gpRule);
                Shape(cell,[..fields,..layers.Where(k=>cell.TryGetProperty(k,out _)),..(hasGpRule?new[]{"guardPointRule"}:[])]);
                SourceGuardPointRule? guardRule=null;
                if(hasGpRule)
                {
                    bool retain=Text(gpRule,"mode")=="retainGuard";
                    Shape(gpRule,retain?["mode","postures","classes","chip","receiverPause"]:["mode","postures","classes"]);
                    guardRule=new(Text(gpRule,"mode"),Text(gpRule,"postures"),Text(gpRule,"classes"),retain?Text(gpRule,"chip"):null,retain?Text(gpRule,"receiverPause"):null);
                    Need(guardRule.Valid&&cell.TryGetProperty("guardPoint",out var gp)&&gp.GetArrayLength()>0,"Invalid authored guard point rule.");
                }
                IReadOnlyList<SourceActionBox>? Optional(string k)=>cell.TryGetProperty(k,out var raw)?Boxes(raw):null;
                Need((!reflect||reflectNode.ValueKind is JsonValueKind.True or JsonValueKind.False)&&(!reflectable||reflectableNode.ValueKind is JsonValueKind.True or JsonValueKind.False),"Invalid authored reflection flags.");
                int duration = cell.GetProperty("time").GetInt32();
                var flip = cell.GetProperty("flip").GetString();
                Need((duration is >= 0 and <= 3600 || i == count - 1 && duration == -1) &&
                     flip is "" or "H" or "V" or "HV" or "VH", "Unsupported AIR frame.");
                _elements[i] = new(cell.GetProperty("group").GetInt32(), cell.GetProperty("image").GetInt32(),
                    cell.GetProperty("x").GetInt32(), cell.GetProperty("y").GetInt32(), duration, flip!,
                    Boxes(cell.GetProperty("attack")), Boxes(cell.GetProperty("hurt")), Appearance(cell.GetProperty("appearance")))
                    {ProjectileClash=authoredClash?Boxes(clash):null,ProjectileReflect=reflect&&reflectNode.GetBoolean(),ProjectileReflectable=reflectable&&reflectableNode.GetBoolean(),
                     ThrowAttack=Optional("throwAttack"),ThrowHurt=Optional("throwHurt"),Guard=Optional("guard"),GuardPoint=Optional("guardPoint"),GuardPointRule=guardRule,Reversal=Optional("reversal"),ProjectileCancel=Optional("projectileCancel"),ProjectileCancelHurt=Optional("projectileCancelHurt")};
                _starts[i++] = _total;
                _total = duration == -1 ? -1 : checked(_total + duration);
            }
            Need(_total < 0 || _total > _starts[_loop], "AIR loop does not advance.");
            _durations = Array.AsReadOnly(_elements.Select(e => e.Time).ToArray());
        }

        public SourceActionAirView View(int clock, int element) =>
            new(Pose(clock, element), _durations, _total, _loop + 1);

        private static SourceActionAppearance Appearance(JsonElement a)
        {
            Need(a.GetArrayLength() == 6 && a[0].GetInt32() is >= 0 and <= 3, "Invalid AIR blend.");
            float Scalar(int i)
            {
                float value = BitConverter.UInt32BitsToSingle(a[i].GetUInt32());
                Need(Math.Abs(value) <= 3600, "Invalid AIR draw parameter.");
                return value;
            }
            return new((SourceActionBlend)a[0].GetInt32(), a[1].GetByte(), a[2].GetByte(), Scalar(3), Scalar(4), Scalar(5));
        }

        // A zero-time source cell can be visible before the first Action(),
        // at loop rollover, or after a direct SetAnimElem on a held animation.
        // Several such cells may share one clock, so save the actual element.
        public (int Clock, int Element) Start(int? element, int elapsed)
        {
            if (element is not int selected) return (0, 1);
            if (selected <= 0 || selected > _starts.Length) (selected, elapsed) = (1, 0);
            int i = selected - 1, duration = _elements[i].Time;
            if (elapsed < 0 || duration >= 0 && elapsed >= duration) elapsed = 0;
            // SetAnimElem invokes UpdateSprite before recomputing the clock.
            if (_total > 0)
                while (i + 1 < _elements.Length && _elements[i].Time == 0) i++;
            return (checked(_starts[i] + elapsed), i + 1);
        }

        private int TimedIndex(int clock)
        {
            int index = Array.BinarySearch(_starts, clock);
            if (index < 0) index = ~index - 1;
            while (_elements[index].Time == 0) index++;
            return index;
        }

        public int ElementAt(int clock)
        {
            Need(clock >= 0 && (_total < 0 || clock <= _total), "AIR clock out of range.");
            return clock == 0 ? 1 : clock == _total ? _loop + 1 : TimedIndex(clock) + 1;
        }

        public void Check(int clock, int element)
        {
            Need(element > 0 && element <= _elements.Length, "AIR element out of range.");
            int i = element - 1;
            Need(element == ElementAt(clock) || _starts[i] == clock &&
                 (_total < 0 || clock == 0 && _elements[i].Time > 0 ||
                  clock == _total && i == _elements.Length - 1 && _elements[i].Time == 0),
                 "AIR element does not belong to this clock.");
        }

        public bool ContainsElement(int element)=>element>0&&element<=_starts.Length;
        public int ElementTime(int clock, int element) => element > 0 && element <= _starts.Length
            ? clock - _starts[element - 1] : throw new InvalidOperationException("Undefined AnimElemTime.");
        public int ElementNo(int clock, int element, int offset)
        {
            if (offset < -clock) throw new InvalidOperationException("Undefined AnimElemNo.");
            if (offset == 0) return element;
            int start = _starts[_loop], current = clock == _total && element == _loop + 1 ? start : clock;
            int target = checked(current + offset);
            // Read relative to the displayed element. Native AnimElemNo stops at
            // the last element for an exact forward step onto the first boundary.
            if (_total >= 0 && target == _total) return _elements.Length;
            if (_total >= 0 && target > _total) target = start + (target - _total) % (_total - start);
            if (element > _loop && target < start)
            {
                if (_total < 0) return _elements.Length;
                target = _total - 1 - (start - 1 - target) % (_total - start);
            }
            return TimedIndex(target) + 1;
        }

        // At exactly the finite boundary AnimTime is zero and AnimElemTime still uses
        // the unwrapped clock, even though the current frame already points to loopstart.
        public SourceActionPose Pose(int clock, int element)
        {
            int time = clock == _total && element == _loop + 1 ? 0 : clock - _starts[element - 1];
            return new(Id, clock, checked(clock - _total), element, time, _elements[element - 1]);
        }

        public int Advance(int clock) => checked((clock == _total ? _starts[_loop] : clock) + 1);
    }
}
