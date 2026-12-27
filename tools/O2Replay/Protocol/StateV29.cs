// Checksum protocol 1, frozen O2 state v29 from eefc11b. Transport only, no simulation.
// The original visitor sorts the backing fields by ordinal name. Enums travel as numbers.
namespace NewKOF.BattleCore.State;

public sealed class AirTechProfile
{
    public required int Buttons { get; init; }
    public required bool DescendingOnly { get; init; }
    public required int DurationFrames { get; init; }
    public required FixedPoint Gravity { get; init; }
    public required FixedPoint HorizontalSpeed { get; init; }
    public required FixedPoint MinimumHeight { get; init; }
    public required int MinimumReactionFrames { get; init; }
    public required int ProtectionFrames { get; init; }
    public required FixedPoint UpwardSpeed { get; init; }
}

public sealed class BattleState
{
    public required IReadOnlyList<FighterState> Fighters { get; init; }
    public required int Frame { get; init; }
    public required int NextProjectileId { get; init; }
    public required PendingThrow PendingThrow { get; init; }
    public required IReadOnlyList<ProjectileState> Projectiles { get; init; }
    public required RoundState Round { get; init; }
    public required RoundOutroState RoundOutro { get; init; }
    public required int? RoundTimerRemainingFrames { get; init; }
    public required ScriptedPauseState ScriptedPause { get; init; }
    public required int StateVersion { get; init; }
    public required SuperPauseState SuperPause { get; init; }
    public required ThrowLock ThrowLock { get; init; }
}

public readonly struct BufferedResult
{
    public required int Buttons { get; init; }
    public required bool Consumed { get; init; }
    public required int DedupeThroughFrame { get; init; }
    public required bool HeldForMaxActivation { get; init; }
    public required bool HelperActive { get; init; }
    public required int HelperTicks { get; init; }
    public required bool ImmediateOnly { get; init; }
    public required int InputAge { get; init; }
    public required CommandMatch Match { get; init; }
    public required CommandBufferPolicy Policy { get; init; }
    public required int RootTicks { get; init; }
    public required int SuperPauseCredit { get; init; }
    public required bool WaitingForThaw { get; init; }
}

public readonly struct ChargePending
{
    public required int AmountHeld { get; init; }
    public required bool HasPending { get; init; }
    public required int ReleasedAtFrame { get; init; }
}

public sealed class ComboState
{
    public required int AttackerId { get; init; }
    public required int Count { get; init; }
}

public sealed class CommandBufferPolicy
{
    public required int HelperHeldDecay { get; init; }
    public required int HelperReleasedDecay { get; init; }
    public required bool HelperRunsDuringGlobalPause { get; init; }
    public required int HelperTicks { get; init; }
    public required bool PreserveDuringHitPause { get; init; }
}

public sealed class CommandMatch
{
    public required bool? AirInputUnlocked { get; init; }
    public required int ButtonFrame { get; init; }
    public required string CommandId { get; init; }
    public required IReadOnlyList<int> DirectionFrames { get; init; }
    public required int ExpiresAtFrame { get; init; }
    public required int PlayerIndex { get; init; }
    public required int Priority { get; init; }
    public required int RecognizedFrame { get; init; }
    public required int SequenceEndFrame { get; init; }
    public required int SequenceLength { get; init; }
    public required int SequenceStartFrame { get; init; }
}

public readonly struct DamageScriptState
{
    public required int ContactDivisor { get; init; }
    public required bool ContactPending { get; init; }
    public required int CounterAge { get; init; }
    public required int Pause { get; init; }
    public required uint RandomState { get; init; }
    public required int Variance { get; init; }
}

public readonly struct DirectionEntry
{
    public required int Direction { get; init; }
    public required int EndFrame { get; init; }
    public required int Frame { get; init; }
}

public sealed class DynamicAttackDamage
{
    public required int CounterBase { get; init; }
    public required int NormalBase { get; init; }
    public required bool UseContactDivisor { get; init; }
    public required bool UseVariance { get; init; }
}

public readonly struct FighterState
{
    public required bool AirAttackUsed { get; init; }
    public required bool AuthoredAirMotion { get; init; }
    public required int BlockConfirmFrame { get; init; }
    public required ComboState ComboRecord { get; init; }
    public required int CrouchReturnTicks { get; init; }
    public required DamageScriptState DamageScript { get; init; }
    public required int Facing { get; init; }
    public required FixedPoint FollowUpCarryRetention { get; init; }
    public required int FollowUpCarryTicks { get; init; }
    public required FixedPoint FollowUpCarryX { get; init; }
    public required bool? GroundGuardCrouching { get; init; }
    public required GroundHitReactionState GroundReaction { get; init; }
    public required FixedPoint GuardWalkMomentum { get; init; }
    public required int Health { get; init; }
    public required int HitConfirmFrame { get; init; }
    public required HitDefPayloadState HitDefPayloads { get; init; }
    public required FixedPoint? HitLaunchGravity { get; init; }
    public required int HitstopRemainingFrames { get; init; }
    public required int Id { get; init; }
    public required bool InputFollowUpLatched { get; init; }
    public required bool JumpHyper { get; init; }
    public required int JumpKind { get; init; }
    public required FixedPoint KnockbackFriction { get; init; }
    public required int LandingKnockdownFrames { get; init; }
    public required int LandingWakeupFrames { get; init; }
    public required int? LastContactMoveTick { get; init; }
    public required int LastHitAttackStartFrame { get; init; }
    public required uint LastHitContactGroups { get; init; }
    public required int LastThrowStartFrame { get; init; }
    public required LaunchReactionState? LaunchReaction { get; init; }
    public required int LogicState { get; init; }
    public required int LogicStateTicks { get; init; }
    public required int MaxHealth { get; init; }
    public required int MaxModeRemainingFrames { get; init; }
    public required int MoveElapsedFrames { get; init; }
    public required string MoveId { get; init; }
    public required int MoveStartedFrame { get; init; }
    public required MovementInputState? MovementInput { get; init; }
    public required int MovementTicks { get; init; }
    public required int PhaseRemainingFrames { get; init; }
    public required FixedPoint PositionX { get; init; }
    public required FixedPoint PositionY { get; init; }
    public required int Power { get; init; }
    public required int? PreJumpBufferedHorizontal { get; init; }
    public required FixedPoint? ProjectileFormationOriginX { get; init; }
    public required int ProjectileGuardRecoveryRemaining { get; init; }
    public required int ProjectileSpawnMask { get; init; }
    public required RecognitionState Recognition { get; init; }
    public required HitRecoveryState RecoveryAfterHit { get; init; }
    public required RecoveryBufferedInput? RecoveryInput { get; init; }
    public required int RecoveryProtectionRemainingFrames { get; init; }
    public required ReversalConfirmation? ReversedStrike { get; init; }
    public required int StunRemainingFrames { get; init; }
    public required bool UpHeldLastFrame { get; init; }
    public required FixedPoint VelocityX { get; init; }
    public required FixedPoint VelocityY { get; init; }
}

public readonly struct FixedPoint
{
    public required long RawValue { get; init; }
}

public readonly struct GroundHitReactionState
{
    public required bool Crouching { get; init; }
    public required int Kind { get; init; }
    public required int Tick { get; init; }
}

public sealed class GroundTechProfile
{
    public required int Buttons { get; init; }
    public required int DurationFrames { get; init; }
    public required FixedPoint InitialSpeed { get; init; }
    public required int InputBufferFrames { get; init; }
    public required int PostRecoveryProtectionFrames { get; init; }
    public required int? ProtectionFrames { get; init; }
    public required bool RequireAllButtonEdges { get; init; }
    public required int SlideFrames { get; init; }
    public required FixedPoint VelocityRetention { get; init; }
}

public readonly struct HeldGroundDirections
{
    public required bool Down { get; init; }
    public required bool Forward { get; init; }
    public required bool Frozen { get; init; }
}

public readonly struct HitDefPayload
{
    public required bool Counter { get; init; }
    public required long? Damage { get; init; }
    public required bool Disabled { get; init; }
    public required int ExecutedTick { get; init; }
    public required long? GuardDamage { get; init; }
    public required string Identity { get; init; }
}

public sealed class HitDefPayloadState
{
    public required int AttackStartFrame { get; init; }
    public required string MoveId { get; init; }
    public required IReadOnlyList<HitDefPayload> Payloads { get; init; }
}

public readonly struct HitRecoveryState
{
    public required int AutomaticAirTechTicks { get; init; }
    public required bool ForcedKnockdown { get; init; }
    public required int GroundTechInputTicks { get; init; }
}

public readonly struct KeyboardEdge
{
    public required int Direction { get; init; }
    public required int Frame { get; init; }
    public required bool Overlap { get; init; }
}

public sealed class LaunchDiveSlam
{
    public required FixedPoint BounceSpeedX { get; init; }
}

public sealed class LaunchReactionProfile
{
    public required AirTechProfile AirTech { get; init; }
    public required bool AllowOwnerProjectilesOnCounter { get; init; }
    public required int AnimationType { get; init; }
    public required FixedPoint BounceGravity { get; init; }
    public required FixedPoint BounceHorizontalRetention { get; init; }
    public required FixedPoint BounceVerticalVelocity { get; init; }
    public required LaunchDiveSlam DiveSlam { get; init; }
    public required GroundTechProfile GroundTech { get; init; }
    public required int ImpactFrames { get; init; }
    public required int LieDownFrames { get; init; }
    public required int LieImpactFrames { get; init; }
    public required int LiftFrames { get; init; }
    public required int RiseFrames { get; init; }
    public required LaunchSlide Slide { get; init; }
    public required bool StartInFall { get; init; }
    public required bool SuppressOwnerProjectilesDuringFall { get; init; }
    public required int TransitionGravitySteps { get; init; }
    public required int WakeupFrames { get; init; }
}

public readonly struct LaunchReactionState
{
    public required int AirElapsedTicks { get; init; }
    public required bool GroundCrossed { get; init; }
    public required FixedPoint ImpactHorizontalVelocity { get; init; }
    public required int LaunchOwner { get; init; }
    public required int Phase { get; init; }
    public required LaunchReactionProfile Profile { get; init; }
    public required int TechInputTicks { get; init; }
    public required int Ticks { get; init; }
}

public sealed class LaunchSlide
{
    public required int Duration { get; init; }
    public required bool ProtectsFlight { get; init; }
    public required bool ProtectsSlide { get; init; }
    public required FixedPoint Retention { get; init; }
    public required FixedPoint Speed { get; init; }
    public required int StopTick { get; init; }
}

public readonly struct MovementInputState
{
    public required bool BackHeld { get; init; }
    public required int BackPressFrame { get; init; }
    public required bool DownHeld { get; init; }
    public required int DownPressFrame { get; init; }
    public required bool ForwardHeld { get; init; }
    public required int ForwardPressFrame { get; init; }
    public required bool UpHeld { get; init; }
}

public sealed class PendingThrow
{
    public required int AttackStartFrame { get; init; }
    public required ThrowDefinition Definition { get; init; }
    public required string MoveId { get; init; }
    public required int StartedFrame { get; init; }
    public required int Target { get; init; }
    public required int Thrower { get; init; }
}

public readonly struct PressRecord
{
    public required int Bits { get; init; }
    public required bool Consumed { get; init; }
    public required int Frame { get; init; }
    public required int Held { get; init; }
    public required bool PressedDuringMaxActivation { get; init; }
    public required bool PressedWhileActionLocked { get; init; }
    public required bool PressedWhileAirActionLocked { get; init; }
    public required bool PreventNewChord { get; init; }
    public required bool SampledWithActionBuffer { get; init; }
    public required bool UsedByMove { get; init; }
}

public readonly struct ProjectileState
{
    public required int? DefinitionOwnerFighterId { get; init; }
    public required bool DynamicCounterHit { get; init; }
    public required long? DynamicDamagePayload { get; init; }
    public required int EntityHitstopRemainingFrames { get; init; }
    public required bool HasContact { get; init; }
    public required int OwnerFighterId { get; init; }
    public required FixedPoint PositionX { get; init; }
    public required FixedPoint PositionY { get; init; }
    public required int ProjectileId { get; init; }
    public required int ReflectionCount { get; init; }
    public required int? RemainingClashHits { get; init; }
    public required int RemainingLifetime { get; init; }
    public required bool Reversed { get; init; }
    public required string SourceMoveId { get; init; }
    public required int? SpawnFacing { get; init; }
    public required string TypeId { get; init; }
    public required FixedPoint VelocityX { get; init; }
    public required FixedPoint VelocityY { get; init; }
}

public sealed class RecognitionState
{
    public required IReadOnlyList<BufferedResult> Buffer { get; init; }
    public required IReadOnlyList<ChargePending> ChargePendings { get; init; }
    public required IReadOnlyList<int> ConsumedEndFrames { get; init; }
    public required IReadOnlyList<DirectionEntry> Directions { get; init; }
    public required int HeldAttacks { get; init; }
    public required IReadOnlyList<DirectionEntry> KeyboardDirections { get; init; }
    public required IReadOnlyList<KeyboardEdge> KeyboardEdges { get; init; }
    public required CommandMatch Last { get; init; }
    public required int LastObservedFrame { get; init; }
    public required int PhysicalDirections { get; init; }
    public required IReadOnlyList<PressRecord> Presses { get; init; }
    public required HeldGroundDirections ReservationDirections { get; init; }
    public required int ResolvedPhysicalDirections { get; init; }
}

public readonly struct RecoveryBufferedInput
{
    public required BufferedResult? Command { get; init; }
    public required int CompletedAt { get; init; }
    public required bool Crouching { get; init; }
    public required int? ForwardFacing { get; init; }
    public required bool ForwardReleased { get; init; }
    public required int Horizontal { get; init; }
    public required int Kind { get; init; }
    public required BufferedResult? SameThrowButton { get; init; }
}

public readonly struct ReversalConfirmation
{
    public required int Frame { get; init; }
    public required int Group { get; init; }
    public required int MoveTick { get; init; }
}

public sealed class RoundOutroState
{
    public required int MaxFrames { get; init; }
    public required int Outcome { get; init; }
    public required int Reason { get; init; }
    public required int StartFrame { get; init; }
}

public sealed class RoundState
{
    public required int Outcome { get; init; }
    public required int Phase { get; init; }
    public required int Reason { get; init; }
    public required int? WinnerFighterId { get; init; }
}

public readonly struct ScriptedPauseState
{
    public required bool IsActive { get; init; }
    public required int Player1Counter { get; init; }
    public required int Player2Counter { get; init; }
}

public readonly struct SuperPauseState
{
    public required int Initiator { get; init; }
    public required int MovetimeRemaining { get; init; }
    public required int RemainingFrames { get; init; }
}

public sealed class ThrowAttackerStep
{
    public required FixedPoint DeltaX { get; init; }
    public required int Tick { get; init; }
}

public sealed class ThrowBindSegment
{
    public required int FirstTick { get; init; }
    public required int LastTick { get; init; }
    public required FixedPoint OffsetX { get; init; }
    public required FixedPoint OffsetY { get; init; }
}

public sealed class ThrowDamageEvent
{
    public required DynamicAttackDamage Damage { get; init; }
    public required int Tick { get; init; }
}

public sealed class ThrowDefinition
{
    public required int Damage { get; init; }
    public required int FirstActiveFrame { get; init; }
    public required int HitstopFrames { get; init; }
    public required int KnockdownFrames { get; init; }
    public required int LastActiveFrame { get; init; }
    public required FixedPoint PushDistance { get; init; }
    public required FixedPoint Range { get; init; }
    public required int TargetStates { get; init; }
    public required bool Techable { get; init; }
    public required string ThrowId { get; init; }
    public required ThrowTimeline Timeline { get; init; }
    public required int WakeupFrames { get; init; }
}

public sealed class ThrowLock
{
    public required int AttackStartFrame { get; init; }
    public required int DamageMask { get; init; }
    public required string MoveId { get; init; }
    public required int StartedFrame { get; init; }
    public required int Target { get; init; }
    public required int Thrower { get; init; }
    public required int Tick { get; init; }
    public required ThrowTimeline Timeline { get; init; }
}

public sealed class ThrowRelease
{
    public required FixedPoint Gravity { get; init; }
    public required int KnockdownFrames { get; init; }
    public required FixedPoint VelocityX { get; init; }
    public required FixedPoint VelocityY { get; init; }
    public required int WakeupFrames { get; init; }
}

public sealed class ThrowTimeline
{
    public required string AttackerHoldClip { get; init; }
    public required IReadOnlyList<ThrowAttackerStep> AttackerSteps { get; init; }
    public required IReadOnlyList<ThrowBindSegment> Binds { get; init; }
    public required int CaptureTicks { get; init; }
    public required IReadOnlyList<ThrowDamageEvent> DamageEvents { get; init; }
    public required ThrowRelease Release { get; init; }
    public required string TargetCaptureClip { get; init; }
    public required string TargetReleaseClip { get; init; }
    public required int TechAttackerRecoveryFrames { get; init; }
    public required int TechWindowTicks { get; init; }
}
