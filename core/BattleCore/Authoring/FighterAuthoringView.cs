using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Authoring;

/// <summary>Result of validating a character document through the formal loader.</summary>
public sealed record AuthoringDiagnostic(bool IsValid, string? SourceName, string? FieldPath, string? Reason);

/// <summary>Editor/AI read result: either a normalized view or one loader diagnostic.</summary>
public sealed record AuthoringLoadResult(bool Ok, FighterAuthoringView? View, AuthoringDiagnostic? Diagnostic);

/// <summary>
/// Entry point for editors and tools. It reuses schemaVersion 2 and
/// <see cref="FighterDataLoader"/>; the view is a derived read-only projection, never an input format.
/// </summary>
public static class FighterAuthoring
{
    public static AuthoringLoadResult Load(string json, string sourceName = "fighters/<inline>.json")
    {
        try
        {
            FighterDataResult loaded = FighterDataLoader.LoadDocument(json, sourceName);
            return new AuthoringLoadResult(true,
                FighterAuthoringView.FromDefinition(loaded.Definition, loaded.DisplayName), null);
        }
        catch (FighterDataException ex)
        {
            return new AuthoringLoadResult(false, null,
                new AuthoringDiagnostic(false, ex.SourceName, ex.FieldPath, ex.Reason));
        }
    }

    public static FighterAuthoringView FromDefinition(FighterDefinition definition,
        string? displayName = null) =>
        FighterAuthoringView.FromDefinition(definition, displayName);
}

/// <summary>
/// Normalized read-only snapshot of a loaded <see cref="FighterDefinition"/> for an editor or AI.
/// Frame ticks are 0-based effective move ticks; attack/throw/cancel windows keep their formal
/// definitions (see docs/CHARACTER_AUTHORING.md). No simulation behaviour is added here.
/// </summary>
public sealed record FighterAuthoringView(
    int SchemaVersion,
    string Note,
    string FighterId,
    string? DisplayName,
    bool UseCommandPriority,
    bool UseStandardActionBuffer,
    bool ContinueGroundGuardWhileHeld,
    bool RetainProjectileGuard,
    bool PreserveGuardEntryMomentum,
    int ProjectileGuardRecoveryFrames,
    bool ProtectGroundHitstunExit,
    bool UseOrderedGroundHitstunExit,
    bool ProtectGroundBlockstunExit,
    bool HoldGroundBlockstunExitPosition,
    bool ResetPauseClockOnCrouchEntry,
    bool AllowStrikeClash,
    AuthoringMovement Movement,
    AuthoringBody Body,
    AuthoringCommand[] Commands,
    AuthoringMove[] Moves,
    AuthoringAiMove[] AiMoves,
    FighterAiHints? AiHints = null,
    AuthoringDamageRules? DamageRules = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AuthoringVar9Rule? Var9Rule = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool AllowWallPushOvershoot = false)
{
    private static readonly JsonSerializerOptions CompactJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly JsonSerializerOptions IndentedJson = new(CompactJson) { WriteIndented = true };

    public string ToJson(bool indented = false) =>
        JsonSerializer.Serialize(this, indented ? IndentedJson : CompactJson);

    public AuthoringMove? FindMove(string moveId) =>
        Moves.FirstOrDefault(move => string.Equals(move.MoveId, moveId, StringComparison.Ordinal));

    public AuthoringCommand? FindCommand(string commandId) =>
        Commands.FirstOrDefault(command => string.Equals(command.CommandId, commandId, StringComparison.Ordinal));

    internal static FighterAuthoringView FromDefinition(FighterDefinition definition, string? displayName)
    {
        CommandDefinition[] commands = definition.Commands.ToArray();
        AuthoringCommand[] authoringCommands = commands.Select(ToCommand).ToArray();
        AuthoringMove[] moves = definition.Moves.Select(ToMove).ToArray();
        AuthoringAiMove[] aiMoves = moves.Select(move => new AuthoringAiMove(
            move.MoveId, move.CommandId, move.AllowedFrom, move.StartupFrames, move.ActiveFrames,
            move.RecoveryFrames, move.TotalFrames, move.IsSuper, move.Resource.PowerCost,
            move.Resource.PowerCostInMaxMode, move.Resource.RequiresMaxMode, move.SuperTier,
            move.Cancels.Select(cancel => cancel.TargetMoveId).Distinct().ToArray(),
            move.Projectiles.Length > 0, move.Throws.Length > 0, move.Reversals.Length > 0,
            move.InvulnerableFrames, move.Motion.MinimumStartDistance,
            move.Motion.MaximumStartBodyDistance, move.Motion.PlayerPushOffFromFrame,
            move.IsFollowUp, move.HasContactTransition)).ToArray();
        return new FighterAuthoringView(
            FighterDataLoader.SupportedSchemaVersion,
            "Derived read-only view of FighterDefinition. Not an input format; validate and save schemaVersion 2 JSON.",
            definition.FighterId, displayName,
            definition.UseCommandPriority, definition.UseStandardActionBuffer,
            definition.ContinueGroundGuardWhileHeld, definition.RetainProjectileGuard,
            definition.PreserveGuardEntryMomentum, definition.ProjectileGuardRecoveryFrames,
            definition.ProtectGroundHitstunExit, definition.UseOrderedGroundHitstunExit,
            definition.ProtectGroundBlockstunExit, definition.HoldGroundBlockstunExitPosition,
            definition.ResetPauseClockOnCrouchEntry, definition.AllowStrikeClash,
            ToMovement(definition.Movement), ToBody(definition),
            authoringCommands, moves, aiMoves, definition.AiHints, ToDamageRules(definition.DamageRules),
            ToVar9Rule(definition.Var9Rule), definition.AllowWallPushOvershoot);
    }

    private static AuthoringVar9Rule? ToVar9Rule(SourceVar9Rule? rule) => rule is null ? null : new(
        rule.LatchHitDefIds.ToArray(), rule.ExcludedHitDefIds.ToArray(), rule.ResetOnTargetCanAct,
        rule.ResetOnTargetLying, rule.ResetOnTargetWakeupState);

    private static AuthoringDamageRules? ToDamageRules(DynamicDamageRules? rules) => rules is null ? null : new(
        rules.BaseScale.Numerator / (double)rules.BaseScale.Denominator,
        rules.AttackMultiplier.Numerator / (double)rules.AttackMultiplier.Denominator,
        rules.DefenseMultiplier.Numerator / (double)rules.DefenseMultiplier.Denominator,
        rules.HitstunDefenseMultiplier.Numerator / (double)rules.HitstunDefenseMultiplier.Denominator,
        rules.VarianceMaximum, rules.CounterGraceTicks, rules.CounterAirAttacks,
        rules.HitDefRounding.ToString(), rules.ThrowRounding.ToString());

    private static AuthoringMovement ToMovement(MovementDefinition movement) => new(
        movement.WalkForwardSpeed.ToDouble(), movement.WalkBackwardSpeed.ToDouble(), movement.PreJumpFrames,
        movement.ShortHopInitialVelocity.ToDouble(), movement.ShortHopCanGuard,
        movement.HighJumpInitialVelocity.ToDouble(), movement.JumpGravity.ToDouble(),
        movement.HorizontalJumpSpeed.ToDouble(), movement.VelocityBeforeGravity,
        movement.AdvancedMovement is not null, movement.GroundReaction is not null);

    private static AuthoringBody ToBody(FighterDefinition definition)
    {
        GroundHurtboxes? boxes = definition.GroundHurtboxes;
        return new AuthoringBody(
            definition.GroundBodyWidths?.Front.ToDouble(), definition.GroundBodyWidths?.Back.ToDouble(),
            definition.AirBodyWidths?.Front.ToDouble(), definition.AirBodyWidths?.Back.ToDouble(),
            boxes?.Standing.Count ?? 0, boxes?.Crouching.Count ?? 0,
            definition.NeutralAirHurtboxes?.Count, boxes?.StandingGuard is not null,
            boxes?.CrouchingGuard is not null, definition.DirectionalAirHurtboxes?.Count,
            definition.OriginalPush?.SweepAirCrossover ?? false);
    }

    private static AuthoringCommand ToCommand(CommandDefinition command) => new(
        command.CommandId, command.AliasOf, command.DirectionSequence.Select(d => d.ToString()).ToArray(),
        ButtonNames(command.RequiredButtons), command.RequiredButtons.ToString(),
        command.MaxSequenceFrames, command.ButtonToleranceFrames, command.Priority,
        command.BufferLifetimeFrames, command.ChargeHoldFrames, command.ChargeReleaseToleranceFrames,
        command.MatchHeldMotion, command.MatchHeldDirection, command.MatchHeldChord,
        command.ChordWindowFrames, command.RollingChordFrames, command.ExactButtons,
        command.KeyboardOverlapDirections, command.KeyboardNeutralGapFrames, command.KeyboardWing246,
        command.NeutralGapFrames, command.NeutralGapEntries, command.TransitionGapFrames,
        command.TransitionGapEntries, command.ReserveGroundInput, command.MatchCompletedMotion,
        command.MatchInitialCardinalRelease, command.ReserveOnEdgeDirection,
        command.BufferPolicy is { } policy
            ? new AuthoringBufferPolicy(policy.PreserveDuringHitPause, policy.HelperTicks,
                policy.HelperHeldDecay, policy.HelperReleasedDecay, policy.HelperRunsDuringGlobalPause)
            : null, command.KeyboardWing426);

    private static AuthoringMove ToMove(MoveDefinition move) => new(
        move.MoveId, move.CommandId, AllowedNames(move.AllowedFrom),
        move.StartupFrames, move.ActiveFrames, move.RecoveryFrames, move.TotalFrames,
        IsSuper(move), move.SuperTier.ToString(), move.MaxMode is not null, move.IsFollowUp,
        move.ExcludeFromActionBuffer, move.ReturnsToCrouch, move.WalkOnCrouchRecovery,
        move.FaceOpponentOnStart, move.DeferCrouchOnNaturalExit, move.RequiresNoActiveProjectiles,
        move.CompressProjectileFormation, move.GuardCancel is not null, move.ContactTransition is not null,
        new AuthoringResource(move.PowerCost, move.PowerCostFrame, move.PowerCostInMaxMode,
            move.RequiresMaxMode, move.RequiresNoMaxMode, move.ClearsMaxMode, move.PowerGainOnStart),
        move.SuperPause is { } pause ? new AuthoringSuperPause(pause.TimeFrames, pause.MoveTimeFrames) : null,
        move.MaxMode is { } max ? new AuthoringMaxMode(max.PowerCost, max.PowerCostFrame,
            max.DurationFrames, max.ActivationEffectFrames) : null,
        move.InvulnerableFrames,
        move.InvulnerabilityWindows.Select(window => new AuthoringInvulnerabilityWindow(
            window.FirstFrame, window.LastFrame, window.Immunity.ToString())).ToArray(),
        new AuthoringMotion(move.AirMotion is { } air ? new AuthoringAirMotion(air.TakeoffFrame,
                air.LandingFrame, air.ForwardVelocity.ToDouble(), air.UpwardVelocity.ToDouble(),
                air.Gravity.ToDouble(), air.HorizontalRetention.ToDouble(), air.ClampAtGround) : null,
            move.PositionSteps.Select(step => new AuthoringPositionStep(step.Frame, step.X.ToDouble())).ToArray(),
            move.MinimumStartDistance.ToDouble(),
            move.MaximumStartBodyDistance?.ToDouble(), move.GuardThreatFrames, move.PlayerPushOffFromFrame),
        (move.HurtboxTimeline ?? Array.Empty<MoveHurtboxSpan>()).Select(span => new AuthoringHurtboxSpan(
            span.Frames, span.Boxes.Select(ToBox).ToArray())).ToArray(),
        move.Reversals.Select(reversal => new AuthoringReversal(reversal.FirstFrame, reversal.LastFrame,
            reversal.Boxes.Select(ToBox).ToArray(), reversal.SourceHitstop, reversal.TargetHitstop,
            reversal.ProjectileResponse.ToString())).ToArray(),
        move.Attacks.Select((attack, index) => ToAttack(attack, index)).ToArray(),
        move.ContactResetTicks.ToArray(),
        move.Cancels.Select(cancel => new AuthoringCancel(cancel.TargetMoveId, cancel.WindowFirstFrame,
            cancel.WindowLastFrame, MoveCancelPhaseNames(cancel.Phases), cancel.RequiresHitConfirm,
            cancel.RequiresBlockConfirm, cancel.RequiresReversalConfirm, cancel.AllowWhiff,
            cancel.AllowSameMove, cancel.StandingInputOnly, cancel.MaximumInputAge,
            cancel.MaximumContactAge, cancel.RequireFreshMotion, cancel.RetainBufferedMotionHelper,
            cancel.MinimumContactAge, cancel.RequiresWhiff)).ToArray(),
        move.ReservedCancels.Select(cancel => new AuthoringReservedCancel(cancel.CommandId,
            cancel.WindowFirstFrame, cancel.WindowLastFrame, MoveCancelPhaseNames(cancel.Phases),
            cancel.RequiresHitConfirm, cancel.RequiresBlockConfirm, cancel.RequiresReversalConfirm,
            cancel.MaximumContactAge, cancel.RequireFreshMotion,
            !cancel.RequiresHitConfirm && !cancel.RequiresBlockConfirm && !cancel.RequiresReversalConfirm,
            cancel.MinimumContactAge, cancel.RequiresWhiff)).ToArray(),
        move.ContactTransition is { } transition ? new AuthoringContactTransition(transition.TargetMoveId,
            transition.EarliestTick, transition.LatestTick, transition.WhiffTick,
            transition.RequiresHit, transition.RetainContactDivisor) : null,
        move.Throws.Select(ToThrow).ToArray(),
        move.Projectiles.Select(ToProjectile).ToArray(),
        move.MaxModeCommandIds.ToArray(), move.DisplayName, move.ActionBufferFrames,
        move.InputFollowUp is { } route ? new AuthoringInputFollowUp(route.TargetMoveId,
            route.Notation, route.Button.ToString(), route.MotionTicks, route.CaptureFirst, route.ExecuteFirst,
            route.Last, route.CarryTicks, route.CarryRetention.ToDouble(), route.Ai.ToString()) : null,
        move.ControlReturnsAt, move.StrikeCapture is { } capture ? new AuthoringStrikeCapture(
            capture.FirstHitTick, capture.AirOffsetX.ToDouble(), capture.AirOffsetY.ToDouble(),
            capture.GroundOffsetX.ToDouble(), capture.GroundTicks, capture.AttackerClip, capture.TargetClip,
            capture.TargetGroundClip) : null, move.CancelOnly, move.ControlReturnsOnFinalFrame,
        move.GuardCancel is { } guardCancel ? new AuthoringGuardCancel(guardCancel.CommandId,
            guardCancel.PowerCost, guardCancel.MinimumBlockstunTicks, guardCancel.AllowDuringBlockShake,
            guardCancel.ForbidHeldDown) : null);

    private static AuthoringAttack ToAttack(AttackDefinition attack, int index) => new(
        index, attack.FirstActiveFrame, attack.LastActiveFrame, attack.Height.ToString(),
        attack.OffsetForward.ToDouble(), attack.OffsetUp.ToDouble(), attack.HalfWidth.ToDouble(),
        attack.HalfHeight.ToDouble(), attack.Damage, attack.GuardDamage, attack.CounterDamage,
        attack.HitstunFrames, attack.BlockstunFrames, attack.HitstopFrames,
        attack.GroundKnockback.ToDouble(), attack.BlockKnockback.ToDouble(),
        attack.LaunchVelocityX.ToDouble(), attack.LaunchVelocityY.ToDouble(),
        attack.LaunchGravity?.ToDouble(), attack.KnockdownFrames, attack.WakeupFrames,
        attack.GroundReaction.ToString(), attack.LaunchOnAirborneOnly, attack.RejectsFallingTargets,
        attack.RejectsLyingTargets, attack.RetainsGroundGuardOnFollowup, attack.GroundGuardOnly,
        attack.ContactGroup, attack.GetPowerHit, attack.GetPowerGuard, attack.GivePowerHit, attack.GivePowerGuard,
        ToLaunchReaction(attack.LaunchReaction), attack.UniversalFollowUp, attack.ForceKnockdown, attack.MaxModeImpactSpeedBonus.ToDouble(), attack.GroundLaunchSpeedY?.ToDouble(),
        attack.RetainedHitDef is { } execution ? new AuthoringHitDefExecution(execution.Identity, execution.Ticks.ToArray(),
            execution.OnlyWhileUnconfirmed, execution.CounterUsesPreviousState) : null,
        attack.GuardVelocityDefaultsToGround, attack.AirLaunchVelocityX?.ToDouble(),
        attack.SourceHitDefId, attack.RequiresVar9Clear);

    private static AuthoringLaunchReaction? ToLaunchReaction(LaunchReactionProfile? profile) => profile is null ? null : new(
        profile.ImpactFrames, profile.BounceHorizontalRetention.ToDouble(), profile.BounceVerticalVelocity.ToDouble(),
        profile.BounceGravity.ToDouble(), profile.LieDownFrames, profile.WakeupFrames, profile.RiseFrames,
        profile.LieImpactFrames, profile.TransitionGravitySteps, profile.StartInFall, profile.AnimationType.ToString(),
        profile.LiftFrames, profile.GroundTech is { } ground ? new AuthoringGroundTech(ground.InputBufferFrames,
            ground.DurationFrames, ground.SlideFrames, ground.InitialSpeed.ToDouble(), ground.VelocityRetention.ToDouble(),
            ground.ProtectionFrames, ground.PostRecoveryProtectionFrames, ButtonNames(ground.Buttons),
            ground.RequireAllButtonEdges) : null,
        profile.AirTech is { } air ? new AuthoringAirTech(ButtonNames(air.Buttons), air.MinimumReactionFrames,
            air.MinimumHeight.ToDouble(), air.DurationFrames, air.ProtectionFrames, air.HorizontalSpeed.ToDouble(),
            air.UpwardSpeed.ToDouble(), air.Gravity.ToDouble(), air.DescendingOnly) : null,
        profile.Slide is { } slide ? new AuthoringLaunchSlide(slide.Speed.ToDouble(), slide.Retention.ToDouble(),
            slide.StopTick, slide.Duration, slide.ProtectsFlight, slide.ProtectsSlide) : null, profile.DiveSlam?.BounceSpeedX.ToDouble(),
        profile.GroundSlam?.BounceStartDepth.ToDouble(), profile.GroundSlam?.BounceEndDepth.ToDouble(),
        profile.GroundSlam?.ImpactHorizontalRetention.ToDouble(), profile.GroundSlam?.LyingHorizontalRetention.ToDouble());

    private static AuthoringThrow ToThrow(ThrowDefinition thr) => new(
        thr.ThrowId, thr.Range.ToDouble(), thr.FirstActiveFrame, thr.LastActiveFrame, thr.Damage,
        thr.KnockdownFrames, thr.WakeupFrames, thr.PushDistance.ToDouble(), thr.HitstopFrames,
        thr.Techable, thr.TargetStates.ToString(), thr.Timeline is not null,
        thr.Timeline?.CaptureTicks, thr.Timeline?.TechWindowTicks, thr.Timeline?.Binds.Count ?? 0,
        thr.Timeline?.DamageEvents.Count ?? 0, thr.Timeline?.AttackerSteps.Count ?? 0);

    private static AuthoringProjectile ToProjectile(ProjectileDefinition projectile) => new(
        projectile.ProjectileTypeId, projectile.SpawnAtActiveFrame, projectile.LifetimeFrames,
        projectile.MaxAlive, projectile.SpeedX.ToDouble(), projectile.SpeedY.ToDouble(),
        projectile.EdgeBound?.ToDouble(), projectile.Hit.FirstActiveFrame, projectile.Hit.LastActiveFrame,
        projectile.Hit.Damage, projectile.Hit.GuardDamage, projectile.Timeline is not null,
        projectile.Timeline?.MovementFrames, projectile.Timeline?.HitSpans.Count ?? 0,
        projectile.Timeline?.ContactOnSpawnFrame, projectile.Timeline?.RemoveAfterFirstContact,
        projectile.Timeline?.ProjectileClash,
        projectile.Interaction, ToAttack(projectile.Hit, 0),
        projectile.Timeline?.HitSpans.Select(span => new AuthoringProjectileSpan(span.FirstFrame, span.LastFrame,
            ToBox(span.LocalHitbox), ToAttack(span.Hit, 0), span.GuardDamage, span.ContactOnEdge,
            span.LaunchGravity?.ToDouble(), ToLaunchReaction(span.LaunchReaction), ToLaunchReaction(span.AirLaunchReaction),
            span.ClashHitbox is { } box ? ToBox(box) : null, span.RequiresTargetAheadOfOwner)).ToArray() ?? []);

    private static AuthoringBox ToBox(FixedRect rect) => new(
        rect.MinX.ToDouble(), rect.MaxX.ToDouble(), rect.MinY.ToDouble(), rect.MaxY.ToDouble());

    private static bool IsSuper(MoveDefinition move) =>
        move.SuperPause is not null || move.RequiresMaxMode || move.PowerCostInMaxMode is not null ||
        (move.PowerCost > 0 && move.MaxMode is null);

    private static string[] ButtonNames(InputBits bits)
    {
        var names = new List<string>();
        foreach (InputBits value in Enum.GetValues<InputBits>())
        {
            if (value == InputBits.None || (value & (value - 1)) != 0)
                continue;
            if ((bits & value) == value)
                names.Add(value.ToString());
        }
        return names.ToArray();
    }

    private static string[] AllowedNames(MoveAllowedStates states)
    {
        var names = new List<string>();
        if ((states & MoveAllowedStates.Standing) != 0) names.Add("Standing");
        if ((states & MoveAllowedStates.Crouching) != 0) names.Add("Crouching");
        if ((states & MoveAllowedStates.Airborne) != 0) names.Add("Airborne");
        return names.ToArray();
    }

    private static string[] MoveCancelPhaseNames(MoveCancelPhases phases)
    {
        var names = new List<string>();
        if ((phases & MoveCancelPhases.Startup) != 0) names.Add("Startup");
        if ((phases & MoveCancelPhases.Active) != 0) names.Add("Active");
        if ((phases & MoveCancelPhases.Recovery) != 0) names.Add("Recovery");
        return names.ToArray();
    }
}

public sealed record AuthoringMovement(
    double WalkForwardSpeed, double WalkBackwardSpeed, int PreJumpFrames,
    double ShortHopInitialVelocity, bool ShortHopCanGuard, double HighJumpInitialVelocity,
    double JumpGravity, double HorizontalJumpSpeed, bool VelocityBeforeGravity,
    bool HasAdvancedMovement, bool HasGroundReaction);

public sealed record AuthoringBody(
    double? GroundBodyFront, double? GroundBodyBack, double? AirBodyFront, double? AirBodyBack,
    int StandingHurtboxes, int CrouchingHurtboxes, int? NeutralAirHurtboxes,
    bool HasStandingGuardBoxes, bool HasCrouchingGuardBoxes,
    int? DirectionalAirHurtboxes = null, bool SweepAirCrossover = false);

public sealed record AuthoringBufferPolicy(
    bool PreserveDuringHitPause, int HelperTicks, int HelperHeldDecay, int HelperReleasedDecay,
    bool HelperRunsDuringGlobalPause);

public sealed record AuthoringCommand(
    string CommandId, string? AliasOf, string[] Directions, string[] Buttons, string ButtonsFlag,
    int MaxSequenceFrames, int ButtonToleranceFrames, int Priority, int BufferLifetimeFrames,
    int ChargeHoldFrames, int ChargeReleaseToleranceFrames, bool MatchHeldMotion,
    bool MatchHeldDirection, bool MatchHeldChord, int ChordWindowFrames, int RollingChordFrames,
    bool ExactButtons, bool KeyboardOverlapDirections, int KeyboardNeutralGapFrames,
    bool KeyboardWing246, int NeutralGapFrames, int NeutralGapEntries, int TransitionGapFrames,
    int TransitionGapEntries, bool ReserveGroundInput, bool MatchCompletedMotion,
    bool MatchInitialCardinalRelease, bool ReserveOnEdgeDirection, AuthoringBufferPolicy? BufferPolicy,
    bool KeyboardWing426 = false);

public sealed record AuthoringResource(
    int PowerCost, int PowerCostFrame, int? PowerCostInMaxMode, bool RequiresMaxMode,
    bool RequiresNoMaxMode, bool ClearsMaxMode, int PowerGainOnStart);

public sealed record AuthoringSuperPause(int TimeFrames, int MoveTimeTicks);

public sealed record AuthoringMaxMode(
    int PowerCost, int PowerCostFrame, int DurationFrames, int ActivationEffectFrames);

public sealed record AuthoringInvulnerabilityWindow(int FirstFrame, int LastFrame, string Immunity);

public sealed record AuthoringAirMotion(
    int TakeoffFrame, int LandingFrame, double ForwardVelocity, double UpwardVelocity,
    double Gravity, double HorizontalRetention, bool ClampAtGround = false);

public sealed record AuthoringPositionStep(int Frame, double X);

public sealed record AuthoringMotion(
    AuthoringAirMotion? AirMotion, AuthoringPositionStep[] PositionSteps, double MinimumStartDistance,
    double? MaximumStartBodyDistance, int? GuardThreatFrames, int PlayerPushOffFromFrame);

public sealed record AuthoringBox(double MinX, double MaxX, double MinY, double MaxY);

public sealed record AuthoringHurtboxSpan(int Frames, AuthoringBox[] Boxes);

public sealed record AuthoringReversal(
    int FirstFrame, int LastFrame, AuthoringBox[] Boxes, int SourceHitstop, int TargetHitstop,
    string ProjectileResponse = "LegacyReversal");

public sealed record AuthoringAirTech(string[] Buttons, int MinimumReactionFrames, double MinimumHeight,
    int DurationFrames, int ProtectionFrames, double HorizontalSpeed, double UpwardSpeed, double Gravity, bool DescendingOnly);

public sealed record AuthoringGroundTech(int InputBufferFrames, int DurationFrames, int SlideFrames,
    double InitialSpeed, double VelocityRetention, int? ProtectionFrames, int PostRecoveryProtectionFrames,
    string[] Buttons, bool RequireAllButtonEdges);

public sealed record AuthoringLaunchReaction(int ImpactFrames, double BounceHorizontalRetention,
    double BounceVerticalVelocity, double BounceGravity, int LieDownFrames, int WakeupFrames,
    int RiseFrames, int LieImpactFrames, int TransitionGravitySteps, bool StartInFall,
    string AnimationType, int LiftFrames, AuthoringGroundTech? GroundTech, AuthoringAirTech? AirTech,
    AuthoringLaunchSlide? Slide = null, double? DiveSlamBounceSpeedX = null,
    double? GroundSlamBounceStartDepth = null, double? GroundSlamBounceEndDepth = null,
    double? GroundSlamImpactHorizontalRetention = null, double? GroundSlamLyingHorizontalRetention = null);

public sealed record AuthoringAttack(
    int Index, int FirstActiveFrame, int LastActiveFrame, string Height,
    double OffsetForward, double OffsetUp, double HalfWidth, double HalfHeight,
    int Damage, int GuardDamage, int? CounterDamage, int HitstunFrames, int BlockstunFrames,
    int HitstopFrames, double GroundKnockback, double BlockKnockback,
    double LaunchVelocityX, double LaunchVelocityY, double? LaunchGravity,
    int KnockdownFrames, int WakeupFrames, string GroundReaction, bool LaunchOnAirborneOnly,
    bool RejectsFallingTargets, bool RejectsLyingTargets, bool RetainsGroundGuardOnFollowup,
    bool GroundGuardOnly, int ContactGroup, int GetPowerHit, int GetPowerGuard,
    int GivePowerHit, int GivePowerGuard, AuthoringLaunchReaction? LaunchReaction = null,
    bool UniversalFollowUp = false, bool ForceKnockdown = false, double MaxModeImpactSpeedBonus = 0,
    double? GroundLaunchSpeedY = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AuthoringHitDefExecution? RetainedHitDef = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool GuardVelocityDefaultsToGround = false,
    double? AirLaunchVelocityX = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int SourceHitDefId = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RequiresVar9Clear = false);

public sealed record AuthoringVar9Rule(
    int[] LatchHitDefIds, int[] ExcludedHitDefIds, bool ResetOnTargetCanAct,
    bool ResetOnTargetLying, bool ResetOnTargetWakeupState);

public sealed record AuthoringHitDefExecution(string Identity, int[] Ticks, bool OnlyWhileUnconfirmed,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool CounterUsesPreviousState = false);

public sealed record AuthoringCancel(
    string TargetMoveId, int WindowFirstFrame, int WindowLastFrame, string[] Phases,
    bool RequiresHitConfirm, bool RequiresBlockConfirm, bool RequiresReversalConfirm,
    bool AllowWhiff, bool AllowSameMove, bool StandingInputOnly, int? MaximumInputAge,
    int? MaximumContactAge, bool RequireFreshMotion = false, bool RetainBufferedMotionHelper = false,
    int? MinimumContactAge = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RequiresWhiff = false);

public sealed record AuthoringReservedCancel(
    string CommandId, int WindowFirstFrame, int WindowLastFrame, string[] Phases,
    bool RequiresHitConfirm, bool RequiresBlockConfirm, bool RequiresReversalConfirm,
    int? MaximumContactAge, bool RequireFreshMotion = false, bool AllowWhiff = false,
    int? MinimumContactAge = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RequiresWhiff = false);

public sealed record AuthoringDamageRules(
    double BaseScale, double AttackMultiplier, double DefenseMultiplier, double HitstunDefenseMultiplier,
    int VarianceMaximum, int CounterGraceTicks, bool CounterAirAttacks, string HitDefRounding,
    string ThrowRounding = "Legacy");

public sealed record AuthoringLaunchSlide(double Speed, double Retention, int StopTick, int Duration,
    bool ProtectsFlight, bool ProtectsSlide);

public sealed record AuthoringInputFollowUp(string TargetMoveId, string Notation, string Button,
    int MotionTicks, int CaptureFirst, int ExecuteFirst, int Last, int CarryTicks, double CarryRetention, string Ai = "None");

public sealed record AuthoringContactTransition(
    string TargetMoveId, int EarliestTick, int LatestTick, int? WhiffTick, bool RequiresHit = false,
    bool RetainsContactDivisor = false);

public sealed record AuthoringStrikeCapture(int FirstHitTick, double AirOffsetX, double AirOffsetY,
    double GroundOffsetX, int GroundTicks, string AttackerClip, string TargetClip, string TargetGroundClip);

public sealed record AuthoringThrow(
    string ThrowId, double Range, int FirstActiveFrame, int LastActiveFrame, int Damage,
    int KnockdownFrames, int WakeupFrames, double PushDistance, int HitstopFrames, bool Techable,
    string TargetStates, bool HasTimeline, int? CaptureTicks, int? TechWindowTicks,
    int BindSegments, int DamageEvents, int AttackerSteps);

public sealed record AuthoringProjectile(
    string ProjectileTypeId, int SpawnAtActiveFrame, int LifetimeFrames, int MaxAlive,
    double SpeedX, double SpeedY, double? EdgeBound, int HitFirstActiveFrame, int HitLastActiveFrame,
    int HitDamage, int HitGuardDamage, bool HasTimeline, int? MovementFrames, int HitSpanCount,
    bool? ContactOnSpawnFrame, bool? RemoveAfterFirstContact, bool? ProjectileClash,
    ProjectileInteractionProfile? Interaction = null, AuthoringAttack? Hit = null, AuthoringProjectileSpan[]? HitSpans = null);

public sealed record AuthoringProjectileSpan(int FirstFrame, int LastFrame, AuthoringBox LocalHitbox,
    AuthoringAttack Hit, int GuardDamage, bool ContactOnEdge, double? LaunchGravity,
    AuthoringLaunchReaction? LaunchReaction, AuthoringLaunchReaction? AirLaunchReaction,
    AuthoringBox? ClashHitbox, bool RequiresTargetAheadOfOwner);

public sealed record AuthoringMove(
    string MoveId, string CommandId, string[] AllowedFrom,
    int StartupFrames, int ActiveFrames, int RecoveryFrames, int TotalFrames,
    bool IsSuper, string SuperTier, bool IsMaxActivation, bool IsFollowUp,
    bool ExcludeFromActionBuffer, bool ReturnsToCrouch, bool WalkOnCrouchRecovery,
    bool FaceOpponentOnStart, bool DeferCrouchOnNaturalExit, bool RequiresNoActiveProjectiles,
    bool CompressProjectileFormation, bool HasGuardCancel, bool HasContactTransition,
    AuthoringResource Resource, AuthoringSuperPause? SuperPause, AuthoringMaxMode? MaxMode,
    int InvulnerableFrames, AuthoringInvulnerabilityWindow[] InvulnerabilityWindows,
    AuthoringMotion Motion, AuthoringHurtboxSpan[] HurtboxTimeline,
    AuthoringReversal[] Reversals, AuthoringAttack[] Attacks, int[] ContactResetTicks,
    AuthoringCancel[] Cancels, AuthoringReservedCancel[] ReservedCancels,
    AuthoringContactTransition? ContactTransition, AuthoringThrow[] Throws,
    AuthoringProjectile[] Projectiles, string[] MaxModeCommandIds, string? DisplayName = null,
    int? ActionBufferFrames = null, AuthoringInputFollowUp? InputFollowUp = null,
    int? ControlReturnsAt = null, AuthoringStrikeCapture? StrikeCapture = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool CancelOnly = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool ControlReturnsOnFinalFrame = false,
    AuthoringGuardCancel? GuardCancel = null);

public sealed record AuthoringGuardCancel(string CommandId, int PowerCost, int MinimumBlockstunTicks,
    bool AllowDuringBlockShake, bool ForbidHeldDown);

public sealed record AuthoringAiMove(
    string MoveId, string CommandId, string[] AllowedFrom,
    int StartupFrames, int ActiveFrames, int RecoveryFrames, int TotalFrames,
    bool IsSuper, int PowerCost, int? PowerCostInMaxMode, bool RequiresMaxMode, string SuperTier,
    string[] CancelTargets, bool HasProjectile, bool HasThrow, bool HasReversal,
    int InvulnerableFrames, double MinimumStartDistance, double? MaximumStartBodyDistance,
    int PlayerPushOffFromFrame, bool IsFollowUp, bool HasContactTransition);
