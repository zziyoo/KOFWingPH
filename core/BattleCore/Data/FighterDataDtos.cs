using System.Text.Json.Serialization;
using System.Text.Json;

namespace NewKOF.BattleCore.Data;

/// <summary>
/// JSON 角色配置 v1 的<b>数据传输对象</b>（阶段 09D，D113）。
///
/// <para><b>职责</b>：只负责把 JSON 原样反序列化成可空字段，<b>不做任何战斗规则判断</b>；
/// 校验与转换全部在 <see cref="FighterDataLoader"/> 中完成，最终仍由既有
/// <c>FighterDefinition</c> / <c>MoveDefinition</c> / <c>AttackDefinition</c> 等构造器
/// 承担权威不变式（D114：加载器只会更严格，绝不放宽）。</para>
///
/// <para>所有字段可空是为了区分「缺失 / 显式 null / 合法值」；必填字段的缺失会立即失败，
/// 不会被默认值掩盖。未知字段由 <see cref="JsonUnmappedMemberHandling.Disallow"/> 拒绝。</para>
/// </summary>
public sealed class FighterDocumentDto
{
    [JsonPropertyName("winnerClockSource")]
    public System.Text.Json.JsonElement? WinnerClockSource {get;set;}
    [JsonPropertyName("sourceNeutral")]
    public System.Text.Json.JsonElement? SourceNeutral {get;set;}
    [JsonPropertyName("schemaVersion")]
    public int? SchemaVersion { get; set; }

    [JsonPropertyName("fighterId")]
    public string? FighterId { get; set; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("movement")]
    public MovementDto? Movement { get; set; }

    [JsonPropertyName("originalPush")]
    public OriginalPushDto? OriginalPush { get; set; }

    [JsonPropertyName("commands")]
    public List<CommandDto>? Commands { get; set; }

    [JsonPropertyName("useCommandPriority")]
    public bool UseCommandPriority { get; set; }

    [JsonPropertyName("allowStrikeClash")]
    public bool AllowStrikeClash { get; set; } = true;

    [JsonPropertyName("forwardGuardDistance")]
    public FractionDto? ForwardGuardDistance { get; set; }

    [JsonPropertyName("retainProjectileGuard")]
    public bool RetainProjectileGuard { get; set; }

    [JsonPropertyName("continueGroundGuardWhileHeld")]
    public bool ContinueGroundGuardWhileHeld { get; set; }

    [JsonPropertyName("preserveGuardEntryMomentum")]
    public bool PreserveGuardEntryMomentum { get; set; }

    [JsonPropertyName("projectileGuardRecoveryFrames")]
    public int ProjectileGuardRecoveryFrames { get; set; }

    [JsonPropertyName("protectGroundHitstunExit")]
    public bool ProtectGroundHitstunExit { get; set; }

    [JsonPropertyName("useOrderedGroundHitstunExit")]
    public bool UseOrderedGroundHitstunExit { get; set; }

    [JsonPropertyName("protectGroundBlockstunExit")]
    public bool ProtectGroundBlockstunExit { get; set; }

    [JsonPropertyName("holdGroundBlockstunExitPosition")]
    public bool HoldGroundBlockstunExitPosition { get; set; }

    [JsonPropertyName("resetPauseClockOnCrouchEntry")]
    public bool ResetPauseClockOnCrouchEntry { get; set; }

    [JsonPropertyName("moves")]
    public List<MoveDto>? Moves { get; set; }

    [JsonPropertyName("groundHurtboxes")]
    public GroundHurtboxesDto? GroundHurtboxes { get; set; }

    [JsonPropertyName("groundBodyWidths")]
    public GroundBodyWidthsDto? GroundBodyWidths { get; set; }

    [JsonPropertyName("airBodyWidths")]
    public GroundBodyWidthsDto? AirBodyWidths { get; set; }

    [JsonPropertyName("neutralAirHurtboxes")]
    public List<HurtboxDto>? NeutralAirHurtboxes { get; set; }

    [JsonPropertyName("directionalAirHurtboxes")]
    public List<HurtboxDto>? DirectionalAirHurtboxes { get; set; }

    [JsonPropertyName("damageRules")]
    public DamageRulesDto? DamageRules { get; set; }
    [JsonPropertyName("hitDefOnHitDefenseMultiplier")]
    public FractionDto? HitDefOnHitDefenseMultiplier { get; set; }

    // Undefined 表示省略。显式 null 和重复指定均须报错。
    private JsonElement _outgoing, _incoming;

    [JsonPropertyName("outgoingDamageMultiplier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public JsonElement OutgoingDamageMultiplier
    {
        get => _outgoing;
        set => SetOnce(ref _outgoing, value);
    }

    [JsonPropertyName("incomingDamageMultiplier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public JsonElement IncomingDamageMultiplier
    {
        get => _incoming;
        set => SetOnce(ref _incoming, value);
    }

    private static void SetOnce(ref JsonElement field, JsonElement value)
    {
        if (field.ValueKind != JsonValueKind.Undefined)
            throw new JsonException("伤害倍率不能重复指定。");
        field = value;
    }

    [JsonPropertyName("ai")]
    public FighterAiDto? Ai { get; set; }
}

/// <summary>Optional AI hints (schemaVersion 2+). Missing fields use automatic evaluation.</summary>
public sealed class FighterAiDto
{
    [JsonPropertyName("preferredDistance")]
    public FractionDto? PreferredDistance { get; set; }

    [JsonPropertyName("moves")]
    public Dictionary<string, MoveAiDto>? Moves { get; set; }
}

public sealed class MoveAiDto
{
    /// <summary>Multiplier applied to the derived score; 0 disables, default 1.</summary>
    [JsonPropertyName("weight")]
    public FractionDto? Weight { get; set; }

    /// <summary>Additional risk penalty 0..100.</summary>
    [JsonPropertyName("risk")]
    public int? Risk { get; set; }

    /// <summary>Whether direct neutral selection is allowed (default true).</summary>
    [JsonPropertyName("allowActive")]
    public bool? AllowActive { get; set; }

    [JsonPropertyName("minDistance")]
    public FractionDto? MinDistance { get; set; }

    [JsonPropertyName("maxDistance")]
    public FractionDto? MaxDistance { get; set; }

    /// <summary>Priority added when used as a combo follow-up, 0..100.</summary>
    [JsonPropertyName("comboPriority")]
    public int? ComboPriority { get; set; }

    /// <summary>Optional comma-separated contexts: Neutral,Punish,Combo,AntiAir,Zoning,Defense,Okizeme.</summary>
    [JsonPropertyName("contexts")]
    public string? Contexts { get; set; }
}

public sealed class DamageRulesDto
{
    [JsonPropertyName("counterAirAttacks")]
    public bool CounterAirAttacks { get; set; }
    [JsonPropertyName("baseScale")]
    public FractionDto? BaseScale { get; set; }

    [JsonPropertyName("attackMultiplier")]
    public FractionDto? AttackMultiplier { get; set; }

    [JsonPropertyName("defenseMultiplier")]
    public FractionDto? DefenseMultiplier { get; set; }

    [JsonPropertyName("hitstunDefenseMultiplier")]
    public FractionDto? HitstunDefenseMultiplier { get; set; }

    [JsonPropertyName("varianceMaximum")]
    public int? VarianceMaximum { get; set; }

    [JsonPropertyName("counterGraceTicks")]
    public int? CounterGraceTicks { get; set; }
}

public sealed class DynamicAttackDamageDto
{
    [JsonPropertyName("normalBase")]
    public int? NormalBase { get; set; }

    [JsonPropertyName("counterBase")]
    public int? CounterBase { get; set; }

    [JsonPropertyName("useContactDivisor")]
    public bool UseContactDivisor { get; set; }

    [JsonPropertyName("useVariance")]
    public bool? UseVariance { get; set; }
}

public sealed class GroundBodyWidthsDto
{
    [JsonPropertyName("front")]
    public FractionDto? Front { get; set; }

    [JsonPropertyName("back")]
    public FractionDto? Back { get; set; }
}

public sealed class GroundHurtboxesDto
{
    [JsonPropertyName("standingLightHitstun")]
    public List<MoveHurtboxSpanDto>? StandingLightHitstun { get; set; }

    [JsonPropertyName("tripFall")]
    public List<MoveHurtboxSpanDto>? TripFall { get; set; }

    [JsonPropertyName("launchAir")]
    public List<HurtboxDto>? LaunchAir { get; set; }

    [JsonPropertyName("standingOnCrouchEntry")]
    public bool StandingOnCrouchEntry { get; set; }

    [JsonPropertyName("standing")]
    public List<HurtboxDto>? Standing { get; set; }

    [JsonPropertyName("crouching")]
    public List<HurtboxDto>? Crouching { get; set; }

    [JsonPropertyName("hitstun")]
    public List<HurtboxDto>? Hitstun { get; set; }

    [JsonPropertyName("hitstunRecoveryFrames")]
    public int HitstunRecoveryFrames { get; set; }

    [JsonPropertyName("crouchRise")]
    public List<MoveHurtboxSpanDto>? CrouchRise { get; set; }

    [JsonPropertyName("lightHitstun")]
    public List<MoveHurtboxSpanDto>? LightHitstun { get; set; }

    [JsonPropertyName("heavyHitstun")]
    public List<MoveHurtboxSpanDto>? HeavyHitstun { get; set; }

    [JsonPropertyName("crouchingHeavyHitstun")]
    public List<MoveHurtboxSpanDto>? CrouchingHeavyHitstun { get; set; }

    [JsonPropertyName("crouchingLightHitstun")]
    public List<MoveHurtboxSpanDto>? CrouchingLightHitstun { get; set; }

    [JsonPropertyName("lowHeavyHitstun")]
    public List<MoveHurtboxSpanDto>? LowHeavyHitstun { get; set; }

    [JsonPropertyName("standingGuard")]
    public List<HurtboxDto>? StandingGuard { get; set; }

    [JsonPropertyName("crouchingGuard")]
    public List<HurtboxDto>? CrouchingGuard { get; set; }

    [JsonPropertyName("standingGuardReady")]
    public List<HurtboxDto>? StandingGuardReady { get; set; }

    [JsonPropertyName("crouchingGuardReady")]
    public List<HurtboxDto>? CrouchingGuardReady { get; set; }
}

public sealed class HurtboxDto
{
    [JsonPropertyName("minX")]
    public FractionDto? MinX { get; set; }

    [JsonPropertyName("minY")]
    public FractionDto? MinY { get; set; }

    [JsonPropertyName("maxX")]
    public FractionDto? MaxX { get; set; }

    [JsonPropertyName("maxY")]
    public FractionDto? MaxY { get; set; }
}

/// <summary>Q16.16 定点数的<b>整数分数</b>表示：numerator / denominator。</summary>
public sealed class FractionDto
{
    [JsonPropertyName("numerator")]
    public long? Numerator { get; set; }

    [JsonPropertyName("denominator")]
    public long? Denominator { get; set; }
}

/// <summary>原版 Clsn3/Clsn2 推挤兼容配置（可选；双方都配置时整场启用）。</summary>
public sealed class OriginalPushDto
{
    [JsonPropertyName("height")]
    public FractionDto? Height { get; set; }

    /// <summary>可选：空中越身所需的最低脚底高度（0 = 不启用低空身位限制）。</summary>
    [JsonPropertyName("airCrossoverClearance")]
    public FractionDto? AirCrossoverClearance { get; set; }

    [JsonPropertyName("sweepAirCrossover")]
    public bool SweepAirCrossover { get; set; }

    /// <summary>可选：击退被墙挡住时把未应用位移转给攻击方（默认 false = 历史行为）。</summary>
    [JsonPropertyName("wallKnockbackTransfer")]
    public bool WallKnockbackTransfer { get; set; }
}

/// <summary>运动配置（7 个定点分数，全部必填）。</summary>
public sealed class MovementDto
{
    [JsonPropertyName("velocityBeforeGravity")]
    public bool VelocityBeforeGravity { get; set; }

    [JsonPropertyName("shortHopCanGuard")]
    public bool ShortHopCanGuard { get; set; } = true;

    [JsonPropertyName("noAirGuard")]
    public bool NoAirGuard { get; set; }

    [JsonPropertyName("walkForwardSpeed")]
    public FractionDto? WalkForwardSpeed { get; set; }

    [JsonPropertyName("walkBackwardSpeed")]
    public FractionDto? WalkBackwardSpeed { get; set; }

    [JsonPropertyName("preJumpFrames")]
    public FractionDto? PreJumpFrames { get; set; }

    [JsonPropertyName("shortHopInitialVelocity")]
    public FractionDto? ShortHopInitialVelocity { get; set; }

    [JsonPropertyName("highJumpInitialVelocity")]
    public FractionDto? HighJumpInitialVelocity { get; set; }

    [JsonPropertyName("jumpGravity")]
    public FractionDto? JumpGravity { get; set; }

    [JsonPropertyName("automaticAirTechRise")]
    public FractionDto? AutomaticAirTechRise { get; set; }

    [JsonPropertyName("horizontalJumpSpeed")]
    public FractionDto? HorizontalJumpSpeed { get; set; }

    [JsonPropertyName("groundReaction")]
    public GroundReactionMovementDto? GroundReaction { get; set; }

    /// <summary>可选的原版奔跑/急退/影跳扩展；缺失表示保持旧移动合同。</summary>
    [JsonPropertyName("advancedMovement")]
    public AdvancedMovementDto? AdvancedMovement { get; set; }
}

/// <summary>原版奔跑、急退与影跳参数（MVP-D-Patch2）。</summary>
public sealed class AdvancedMovementDto
{
    [JsonPropertyName("runForwardSpeed")]
    public FractionDto? RunForwardSpeed { get; set; }

    [JsonPropertyName("runStartupFrames")]
    public int? RunStartupFrames { get; set; }

    [JsonPropertyName("runStopFrames")]
    public int? RunStopFrames { get; set; }

    [JsonPropertyName("runMinimumFrames")]
    public int? RunMinimumFrames { get; set; }

    [JsonPropertyName("doubleTapWindowFrames")]
    public int? DoubleTapWindowFrames { get; set; }

    [JsonPropertyName("backDashHorizontalSpeed")]
    public FractionDto? BackDashHorizontalSpeed { get; set; }

    [JsonPropertyName("backDashVerticalSpeed")]
    public FractionDto? BackDashVerticalSpeed { get; set; }

    [JsonPropertyName("backDashGravity")]
    public FractionDto? BackDashGravity { get; set; }

    [JsonPropertyName("backDashHorizontalRetention")]
    public FractionDto? BackDashHorizontalRetention { get; set; }

    [JsonPropertyName("backDashStartupFrames")]
    public int? BackDashStartupFrames { get; set; }

    [JsonPropertyName("backDashLandingFrames")]
    public int? BackDashLandingFrames { get; set; }

    [JsonPropertyName("downPrefixWindowFrames")]
    public int? DownPrefixWindowFrames { get; set; }

    [JsonPropertyName("hyperJumpHorizontalMultiplier")]
    public FractionDto? HyperJumpHorizontalMultiplier { get; set; }

    /// <summary>可选：起跳方向意图保留窗口（0/缺省 = 关闭，只读起跳帧当前方向）。</summary>
    [JsonPropertyName("jumpDirectionBufferFrames")]
    public int? JumpDirectionBufferFrames { get; set; }
}

public sealed class GroundReactionMovementDto
{
    [JsonPropertyName("velocityRetention")]
    public FractionDto? VelocityRetention { get; set; }

    [JsonPropertyName("lastHitStepScale")]
    public FractionDto? LastHitStepScale { get; set; }

    [JsonPropertyName("crouchGuardVelocityRetention")]
    public FractionDto? CrouchGuardVelocityRetention { get; set; }

    [JsonPropertyName("crouchHitVelocityRetention")]
    public FractionDto? CrouchHitVelocityRetention { get; set; }
}

public sealed class CommandDto
{    [JsonPropertyName("commandId")]
    public string? CommandId { get; set; }

    /// <summary>相对朝向方向名序列（空数组 = 裸按键指令）。</summary>
    [JsonPropertyName("directions")]
    public List<string>? Directions { get; set; }

    /// <summary>攻击键名数组（同一帧全部按下；空数组 = 纯方向指令）。</summary>
    [JsonPropertyName("buttons")]
    public List<string>? Buttons { get; set; }

    [JsonPropertyName("maxSequenceFrames")]
    public int? MaxSequenceFrames { get; set; }

    [JsonPropertyName("buttonToleranceFrames")]
    public int? ButtonToleranceFrames { get; set; }

    [JsonPropertyName("priority")]
    public int? Priority { get; set; }

    [JsonPropertyName("bufferLifetimeFrames")]
    public int? BufferLifetimeFrames { get; set; }

    [JsonPropertyName("chargeHoldFrames")]
    public int? ChargeHoldFrames { get; set; }

    [JsonPropertyName("chargeDownDiagonals")]
    public bool ChargeDownDiagonals { get; set; }

    [JsonPropertyName("chargeReleaseToleranceFrames")]
    public int? ChargeReleaseToleranceFrames { get; set; }

    [JsonPropertyName("matchHeldMotion")]
    public bool MatchHeldMotion { get; set; }

    [JsonPropertyName("matchCompletedMotion")]
    public bool MatchCompletedMotion { get; set; }

    [JsonPropertyName("matchInitialCardinalRelease")]
    public bool MatchInitialCardinalRelease { get; set; }

    [JsonPropertyName("matchHeldDirection")]
    public bool MatchHeldDirection { get; set; }

    /// <summary>可选：别名入口指向的目标指令 ID（复用目标指令的招式表）。</summary>
    [JsonPropertyName("aliasOf")]
    public string? AliasOf { get; set; }

    /// <summary>方向元素之间允许的 Neutral 间隔总帧数（0 = 严格相邻）。</summary>
    [JsonPropertyName("keyboardOverlapDirections")]
    public bool KeyboardOverlapDirections { get; set; }

    [JsonPropertyName("neutralGapFrames")]
    public int NeutralGapFrames { get; set; }

    /// <summary>方向元素之间允许跳过的 Neutral 条目数。</summary>
    [JsonPropertyName("neutralGapEntries")]
    public int NeutralGapEntries { get; set; }

    [JsonPropertyName("keyboardNeutralGapFrames")]
    public int KeyboardNeutralGapFrames { get; set; }

    [JsonPropertyName("keyboardWing246")]
    public bool KeyboardWing246 { get; set; }

    [JsonPropertyName("keyboardWing426")]
    public bool KeyboardWing426 { get; set; }

    /// <summary>裸按键要求精确匹配按键集合（禁止 ABC 输入触发 AB/单键）。</summary>
    [JsonPropertyName("exactButtons")]
    public bool ExactButtons { get; set; }

    /// <summary>裸按键按当前按住集合匹配（组合键可跨帧陆续按下）。</summary>
    [JsonPropertyName("matchHeldChord")]
    public bool MatchHeldChord { get; set; }

    /// <summary>组合等待窗口：最近一次攻击键按下后先等待的帧数。</summary>
    [JsonPropertyName("chordWindowFrames")]
    public int ChordWindowFrames { get; set; }

    /// <summary>滚动组合窗口：窗口内的按下边沿可依次完成组合（不要求同时按住）。</summary>
    [JsonPropertyName("rollingChordFrames")]
    public int RollingChordFrames { get; set; }

    /// <summary>方向元素之间允许跳过的过渡方向总帧数。</summary>
    [JsonPropertyName("transitionGapFrames")]
    public int TransitionGapFrames { get; set; }

    /// <summary>方向元素之间允许跳过的过渡方向条目数。</summary>
    [JsonPropertyName("transitionGapEntries")]
    public int TransitionGapEntries { get; set; }

    [JsonPropertyName("bufferPolicy")]
    public CommandBufferPolicyDto? BufferPolicy { get; set; }

    [JsonPropertyName("reserveGroundInput")]
    public bool ReserveGroundInput { get; set; }

    [JsonPropertyName("reserveOnEdgeDirection")]
    public bool ReserveOnEdgeDirection { get; set; }

    [JsonPropertyName("groundReservationTarget")]
    public GroundReservationTargetDto? GroundReservationTarget { get; set; }
}

/// <summary>接触后切换后续招式的窗口（原版 movecontact）。</summary>
public sealed class ContactTransitionDto
{
    [JsonPropertyName("targetMoveId")]
    public string? TargetMoveId { get; set; }

    [JsonPropertyName("earliestTick")]
    public int? EarliestTick { get; set; }

    [JsonPropertyName("latestTick")]
    public int? LatestTick { get; set; }

    [JsonPropertyName("whiffTick")]
    public int? WhiffTick { get; set; }

    [JsonPropertyName("requiresHit")]
    public bool RequiresHit { get; set; }

    [JsonPropertyName("orderedSourceRoute")]
    public bool OrderedSourceRoute { get; set; }

    [JsonPropertyName("retainContactDivisor")]
    public bool RetainContactDivisor { get; set; }
}

public sealed class StrikeCaptureDto
{
    [JsonPropertyName("firstHitTick")]
    public int FirstHitTick { get; set; }

    [JsonPropertyName("airOffsetX")]
    public FractionDto? AirOffsetX { get; set; }

    [JsonPropertyName("airOffsetY")]
    public FractionDto? AirOffsetY { get; set; }

    [JsonPropertyName("groundOffsetX")]
    public FractionDto? GroundOffsetX { get; set; }

    [JsonPropertyName("groundTicks")]
    public int GroundTicks { get; set; }

    [JsonPropertyName("attackerClip")]
    public string? AttackerClip { get; set; }

    [JsonPropertyName("targetClip")]
    public string? TargetClip { get; set; }

    [JsonPropertyName("targetGroundClip")]
    public string? TargetGroundClip { get; set; }
}

public sealed class GroundReservationTargetDto
{
    [JsonPropertyName("maximumBodyDistance")]
    public FractionDto? MaximumBodyDistance { get; set; }

    [JsonPropertyName("requiresGroundedNonHitstun")]
    public bool RequiresGroundedNonHitstun { get; set; }
}

public sealed class CommandBufferPolicyDto
{
    [JsonPropertyName("preserveDuringHitPause")]
    public bool PreserveDuringHitPause { get; set; }

    [JsonPropertyName("helperTicks")]
    public int? HelperTicks { get; set; }

    [JsonPropertyName("helperHeldDecay")]
    public int? HelperHeldDecay { get; set; }

    [JsonPropertyName("helperReleasedDecay")]
    public int? HelperReleasedDecay { get; set; }

    [JsonPropertyName("helperRunsDuringGlobalPause")]
    public bool HelperRunsDuringGlobalPause { get; set; }
}

public sealed class MoveDto
{
    [JsonPropertyName("sourceProgram")]
    public JsonElement? SourceProgram { get; set; }
    [JsonPropertyName("powerGainOnStart")]
    public int PowerGainOnStart { get; set; }

    [JsonPropertyName("moveId")]
    public string? MoveId { get; set; }

    /// <summary>Optional display name for menus/move lists (schemaVersion 2).</summary>
    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("commandId")]
    public string? CommandId { get; set; }

    [JsonPropertyName("startupFrames")]
    public int? StartupFrames { get; set; }

    [JsonPropertyName("activeFrames")]
    public int? ActiveFrames { get; set; }

    [JsonPropertyName("recoveryFrames")]
    public int? RecoveryFrames { get; set; }

    [JsonPropertyName("allowedFrom")]
    public string? AllowedFrom { get; set; }

    [JsonPropertyName("minimumStartDistance")]
    public FractionDto? MinimumStartDistance { get; set; }

    [JsonPropertyName("maximumStartBodyDistance")]
    public FractionDto? MaximumStartBodyDistance { get; set; }

    [JsonPropertyName("guardThreatFrames")]
    public int? GuardThreatFrames { get; set; }

    [JsonPropertyName("guardThreatBox")]
    public HurtboxDto? GuardThreatBox { get; set; }

    [JsonPropertyName("hurtboxTimeline")]
    public List<MoveHurtboxSpanDto>? HurtboxTimeline { get; set; }

    [JsonPropertyName("positionSteps")]
    public List<MovePositionStepDto>? PositionSteps { get; set; }

    [JsonPropertyName("returnsToCrouch")]
    public bool ReturnsToCrouch { get; set; }

    [JsonPropertyName("walkOnCrouchRecovery")]
    public bool WalkOnCrouchRecovery { get; set; }

    [JsonPropertyName("faceOpponentOnStart")]
    public bool FaceOpponentOnStart { get; set; }

    [JsonPropertyName("deferCrouchOnNaturalExit")]
    public bool DeferCrouchOnNaturalExit { get; set; }

    [JsonPropertyName("airMotion")]
    public MoveAirMotionDto? AirMotion { get; set; }

    [JsonPropertyName("invulnerableFrames")]
    public int InvulnerableFrames { get; set; }

    [JsonPropertyName("playerPushOffFromFrame")]
    public int? PlayerPushOffFromFrame { get; set; }

    [JsonPropertyName("reversals")]
    public List<MoveReversalDto>? Reversals { get; set; }
    [JsonPropertyName("contactResetTicks")]
    public int[]? ContactResetTicks { get; set; }

    [JsonPropertyName("attacks")]
    public List<AttackDto>? Attacks { get; set; }

    [JsonPropertyName("cancels")]
    public List<CancelDto>? Cancels { get; set; }

    [JsonPropertyName("reservedCancels")]
    public List<ReservedCancelDto>? ReservedCancels { get; set; }

    [JsonPropertyName("throws")]
    public List<ThrowDto>? Throws { get; set; }

    [JsonPropertyName("projectiles")]
    public List<ProjectileDto>? Projectiles { get; set; }

    [JsonPropertyName("requiresNoActiveProjectiles")]
    public bool RequiresNoActiveProjectiles { get; set; }

    [JsonPropertyName("guardCancel")]
    public GuardCancelDto? GuardCancel { get; set; }

    [JsonPropertyName("maxMode")]
    public MaxModeDto? MaxMode { get; set; }

    [JsonPropertyName("superTier")]
    public string? SuperTier { get; set; }

    [JsonPropertyName("actionBufferFrames")]
    public int? ActionBufferFrames { get; set; }

    [JsonPropertyName("excludeFromActionBuffer")]
    public bool ExcludeFromActionBuffer { get; set; }

    [JsonPropertyName("powerCost")]
    public int? PowerCost { get; set; }

    [JsonPropertyName("powerCostFrame")]
    public int? PowerCostFrame { get; set; }

    [JsonPropertyName("requiresNoMaxMode")]
    public bool RequiresNoMaxMode { get; set; }

    [JsonPropertyName("superPause")]
    public SuperPauseDto? SuperPause { get; set; }

    [JsonPropertyName("invulnerabilityWindows")]
    public List<InvulnerabilityWindowDto>? InvulnerabilityWindows { get; set; }

    [JsonPropertyName("powerCostInMaxMode")]
    public int? PowerCostInMaxMode { get; set; }

    [JsonPropertyName("clearsMaxMode")]
    public bool ClearsMaxMode { get; set; }

    [JsonPropertyName("requiresMaxMode")]
    public bool RequiresMaxMode { get; set; }

    /// <summary>接触分支（原版 movecontact → ChangeState）。</summary>
    [JsonPropertyName("inputFollowUp")]
    public InputFollowUpDto? InputFollowUp { get; set; }

    [JsonPropertyName("contactTransition")]
    public ContactTransitionDto? ContactTransition { get; set; }

    [JsonPropertyName("strikeCapture")]
    public StrikeCaptureDto? StrikeCapture { get; set; }

    [JsonPropertyName("controlReturnsAt")]
    public int? ControlReturnsAt { get; set; }

    /// <summary>仅作为接触分支目标，不参与普通选招。</summary>
    [JsonPropertyName("compressProjectileFormation")]
    public bool CompressProjectileFormation { get; set; }

    [JsonPropertyName("isFollowUp")]
    public bool IsFollowUp { get; set; }

    /// <summary>仅当处于 MAX 模式时额外接受的指令 ID（R9）。</summary>
    [JsonPropertyName("maxModeCommandIds")]
    public List<string>? MaxModeCommandIds { get; set; }
}

public sealed class InputFollowUpDto
{
    [JsonPropertyName("target")] public string? Target { get; set; }
    [JsonPropertyName("button")] public string? Button { get; set; }
    [JsonPropertyName("chord")] public List<string>? Chord { get; set; }
    [JsonPropertyName("motionTicks")] public int MotionTicks { get; set; }
    [JsonPropertyName("captureFirst")] public int CaptureFirst { get; set; }
    [JsonPropertyName("executeFirst")] public int ExecuteFirst { get; set; }
    [JsonPropertyName("last")] public int Last { get; set; }
    [JsonPropertyName("carryTicks")] public int CarryTicks { get; set; }
    [JsonPropertyName("ai")] public string? Ai { get; set; }
    [JsonPropertyName("carryRetention")] public FractionDto? CarryRetention { get; set; }
}

public sealed class SuperPauseDto
{
    public int? EndCommandBufferFrames {get;set;}
    [JsonPropertyName("time")]
    public int? Time { get; set; }

    [JsonPropertyName("movetime")]
    public int? Movetime { get; set; }
}

public sealed class InvulnerabilityWindowDto
{
    [JsonPropertyName("firstFrame")]
    public int? FirstFrame { get; set; }

    [JsonPropertyName("lastFrame")]
    public int? LastFrame { get; set; }

    [JsonPropertyName("immunity")]
    public string? Immunity { get; set; }
}

public sealed class MaxModeDto
{
    [JsonPropertyName("powerCost")]
    public int? PowerCost { get; set; }

    [JsonPropertyName("powerCostFrame")]
    public int? PowerCostFrame { get; set; }

    [JsonPropertyName("durationFrames")]
    public int? DurationFrames { get; set; }

    [JsonPropertyName("activationEffectFrames")]
    public int? ActivationEffectFrames { get; set; }
}

public sealed class GuardCancelDto
{
    [JsonPropertyName("commandId")]
    public string? CommandId { get; set; }

    [JsonPropertyName("powerCost")]
    public int? PowerCost { get; set; }

    [JsonPropertyName("minimumBlockstunTicks")]
    public int? MinimumBlockstunTicks { get; set; }
}

public sealed class MoveAirMotionDto
{
    [JsonPropertyName("clampAtGround")]
    public bool? ClampAtGround { get; set; }

    [JsonPropertyName("takeoffFrame")]
    public int? TakeoffFrame { get; set; }

    [JsonPropertyName("landingFrame")]
    public int? LandingFrame { get; set; }

    [JsonPropertyName("forwardVelocity")]
    public FractionDto? ForwardVelocity { get; set; }

    [JsonPropertyName("upwardVelocity")]
    public FractionDto? UpwardVelocity { get; set; }

    [JsonPropertyName("gravity")]
    public FractionDto? Gravity { get; set; }

    [JsonPropertyName("horizontalRetention")]
    public FractionDto? HorizontalRetention { get; set; }
}

public sealed class MoveReversalDto
{
    private JsonElement _reflectionDamageMultiplier;
    private int? _reflectionFixedDamage;
    private string? _reflectionDirection;

    [JsonPropertyName("reflectionDamageMultiplier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public JsonElement ReflectionDamageMultiplier
    {
        get => _reflectionDamageMultiplier;
        set
        {
            if (_reflectionDamageMultiplier.ValueKind != JsonValueKind.Undefined)
                throw new JsonException("Duplicate reflectionDamageMultiplier.");
            _reflectionDamageMultiplier = value;
        }
    }

    [JsonPropertyName("reflectionFixedDamage")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ReflectionFixedDamage
    {
        get => _reflectionFixedDamage;
        set => _reflectionFixedDamage = ProjectileField.Once(_reflectionFixedDamage, value);
    }

    [JsonPropertyName("reflectionDirection")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReflectionDirection
    {
        get => _reflectionDirection;
        set => _reflectionDirection = ProjectileField.Once(_reflectionDirection, value);
    }

    [JsonPropertyName("projectileResponse")]
    public string? ProjectileResponse { get; set; }
    [JsonPropertyName("firstFrame")]
    public int? FirstFrame { get; set; }

    [JsonPropertyName("lastFrame")]
    public int? LastFrame { get; set; }

    [JsonPropertyName("boxes")]
    public List<HurtboxDto>? Boxes { get; set; }

    [JsonPropertyName("sourceHitstop")]
    public int? SourceHitstop { get; set; }

    [JsonPropertyName("targetHitstop")]
    public int? TargetHitstop { get; set; }
}

public sealed class MoveHurtboxSpanDto
{
    [JsonPropertyName("frames")]
    public int? Frames { get; set; }

    [JsonPropertyName("boxes")]
    public List<HurtboxDto>? Boxes { get; set; }
}

public sealed class MovePositionStepDto
{
    [JsonPropertyName("frame")]
    public int? Frame { get; set; }

    [JsonPropertyName("x")]
    public FractionDto? X { get; set; }
}

public sealed class AttackDto
{
    [JsonPropertyName("sourceHitAttr")]
    public string? SourceHitAttr { get; set; }
    [JsonPropertyName("hitPriority")]
    public int? HitPriority { get; set; }
    [JsonPropertyName("universalFollowUp")]
    public bool UniversalFollowUp { get; set; }

    [JsonPropertyName("forceKnockdown")]
    public bool ForceKnockdown { get; set; }

    [JsonPropertyName("launchOnAirborneOnly")]
    public bool LaunchOnAirborneOnly { get; set; }

    [JsonPropertyName("rejectsLyingTargets")]
    public bool RejectsLyingTargets { get; set; }

    [JsonPropertyName("rejectsFallingTargets")]
    public bool RejectsFallingTargets { get; set; }

    [JsonPropertyName("retainsGroundGuardOnFollowup")]
    public bool RetainsGroundGuardOnFollowup { get; set; }

    [JsonPropertyName("groundGuardOnly")]
    public bool GroundGuardOnly { get; set; }

    [JsonPropertyName("respectsAirFollowupRestriction")]
    public bool RespectsAirFollowupRestriction { get; set; }

    [JsonPropertyName("launchGravity")]
    public FractionDto? LaunchGravity { get; set; }

    [JsonPropertyName("launchReaction")]
    public LaunchReactionDto? LaunchReaction { get; set; }

    [JsonPropertyName("lightGroundReaction")]
    public bool LightGroundReaction { get; set; }

    [JsonPropertyName("groundHitReaction")]
    public string? GroundHitReaction { get; set; }

    [JsonPropertyName("offsetForward")]
    public FractionDto? OffsetForward { get; set; }

    [JsonPropertyName("offsetUp")]
    public FractionDto? OffsetUp { get; set; }

    [JsonPropertyName("halfWidth")]
    public FractionDto? HalfWidth { get; set; }

    [JsonPropertyName("halfHeight")]
    public FractionDto? HalfHeight { get; set; }

    [JsonPropertyName("firstActiveFrame")]
    public int? FirstActiveFrame { get; set; }

    /// <summary>省略或 null = 哨兵「直到 Active 末帧」（int.MaxValue）。</summary>
    [JsonPropertyName("lastActiveFrame")]
    public int? LastActiveFrame { get; set; }

    [JsonPropertyName("height")]
    public string? Height { get; set; }

    [JsonPropertyName("damage")]
    public int? Damage { get; set; }

    [JsonPropertyName("hitstunFrames")]
    public int? HitstunFrames { get; set; }

    [JsonPropertyName("blockstunFrames")]
    public int? BlockstunFrames { get; set; }

    [JsonPropertyName("groundKnockback")]
    public FractionDto? GroundKnockback { get; set; }

    [JsonPropertyName("groundKnockbackFriction")]
    public FractionDto? GroundKnockbackFriction { get; set; }

    [JsonPropertyName("blockKnockback")]
    public FractionDto? BlockKnockback { get; set; }

    [JsonPropertyName("launchVelocityX")]
    public FractionDto? LaunchVelocityX { get; set; }

    [JsonPropertyName("groundLaunchSpeedY")]
    public FractionDto? GroundLaunchSpeedY { get; set; }

    [JsonPropertyName("maxModeImpactSpeedBonus")]
    public FractionDto? MaxModeImpactSpeedBonus { get; set; }

    [JsonPropertyName("launchVelocityY")]
    public FractionDto? LaunchVelocityY { get; set; }

    [JsonPropertyName("knockdownFrames")]
    public int? KnockdownFrames { get; set; }

    [JsonPropertyName("wakeupFrames")]
    public int? WakeupFrames { get; set; }

    [JsonPropertyName("hitstopFrames")]
    public int? HitstopFrames { get; set; }

    [JsonPropertyName("hitstopByOutcome")]
    public HitstopByOutcomeDto? HitstopByOutcome { get; set; }

    [JsonPropertyName("contactOnEdge")]
    public bool ContactOnEdge { get; set; }

    [JsonPropertyName("counterDamage")]
    public int? CounterDamage { get; set; }

    [JsonPropertyName("counterHitBonus")]
    public CounterHitBonusDto? CounterHitBonus { get; set; }

    [JsonPropertyName("contactGroup")]
    public int ContactGroup { get; set; }

    [JsonPropertyName("damageAfterPriorContact")]
    public int? DamageAfterPriorContact { get; set; }

    [JsonPropertyName("dynamicDamage")]
    public DynamicAttackDamageDto? DynamicDamage { get; set; }

    [JsonPropertyName("guardDamage")]
    public int GuardDamage { get; set; }

    [JsonPropertyName("dynamicGuardDamage")]
    public DynamicAttackDamageDto? DynamicGuardDamage { get; set; }

    [JsonPropertyName("retainedHitDef")]
    public HitDefExecutionDto? RetainedHitDef { get; set; }

    [JsonPropertyName("getPowerHit")]
    public int? GetPowerHit { get; set; }

    [JsonPropertyName("getPowerGuard")]
    public int? GetPowerGuard { get; set; }

    [JsonPropertyName("givePowerHit")]
    public int? GivePowerHit { get; set; }

    [JsonPropertyName("givePowerGuard")]
    public int? GivePowerGuard { get; set; }
}

public sealed class CounterHitBonusDto
{
    [JsonPropertyName("extraDamage")]
    public int ExtraDamage { get; set; }
    [JsonPropertyName("extraHitstunFrames")]
    public int ExtraHitstunFrames { get; set; }
    [JsonPropertyName("extraHitstopFrames")]
    public int ExtraHitstopFrames { get; set; }
    [JsonPropertyName("launch")]
    public CounterLaunchDto? Launch { get; set; }
}

public sealed class CounterLaunchDto
{
    [JsonPropertyName("velocityX")]
    public FractionDto? VelocityX { get; set; }
    [JsonPropertyName("velocityY")]
    public FractionDto? VelocityY { get; set; }
    [JsonPropertyName("knockdownFrames")]
    public int? KnockdownFrames { get; set; }
    [JsonPropertyName("wakeupFrames")]
    public int WakeupFrames { get; set; }
}

public sealed class HitstopByOutcomeDto
{
    [JsonPropertyName("hit")]
    public HitstopPairDto? Hit { get; set; }

    [JsonPropertyName("block")]
    public HitstopPairDto? Block { get; set; }
}

public sealed class HitstopPairDto
{
    [JsonPropertyName("attackerFrames")]
    public int? AttackerFrames { get; set; }

    [JsonPropertyName("defenderFrames")]
    public int? DefenderFrames { get; set; }
}

public sealed class CancelDto
{
    [JsonPropertyName("requiresWhiff")]
    public bool RequiresWhiff { get; set; }
    [JsonPropertyName("targetMoveId")]
    public string? TargetMoveId { get; set; }

    [JsonPropertyName("windowFirstFrame")]
    public int? WindowFirstFrame { get; set; }

    [JsonPropertyName("windowLastFrame")]
    public int? WindowLastFrame { get; set; }

    /// <summary>逗号分隔的阶段名（如 "Active,Recovery"）。</summary>
    [JsonPropertyName("phases")]
    public string? Phases { get; set; }

    [JsonPropertyName("requiresHitConfirm")]
    public bool? RequiresHitConfirm { get; set; }

    [JsonPropertyName("requiresBlockConfirm")]
    public bool? RequiresBlockConfirm { get; set; }

    [JsonPropertyName("requireFreshMotion")]
    public bool RequireFreshMotion { get; set; }

    [JsonPropertyName("requiresReversalConfirm")]
    public bool RequiresReversalConfirm { get; set; }

    [JsonPropertyName("allowWhiff")]
    public bool? AllowWhiff { get; set; }

    [JsonPropertyName("allowSameMove")]
    public bool AllowSameMove { get; set; }

    [JsonPropertyName("standingInputOnly")]
    public bool StandingInputOnly { get; set; }

    [JsonPropertyName("maximumBodyDistance")]
    public FractionDto? MaximumBodyDistance { get; set; }
    [JsonPropertyName("orderedSourceRoute")]
    public bool OrderedSourceRoute { get; set; }

    [JsonPropertyName("maximumInputAge")]
    public int? MaximumInputAge { get; set; }

    [JsonPropertyName("maximumContactAge")]
    public int? MaximumContactAge { get; set; }

    [JsonPropertyName("retainBufferedMotionHelper")]
    public bool RetainBufferedMotionHelper { get; set; }
}

public sealed class ReservedCancelDto
{
    [JsonPropertyName("commandId")]
    public string? CommandId { get; set; }

    [JsonPropertyName("windowFirstFrame")]
    public int? WindowFirstFrame { get; set; }

    [JsonPropertyName("windowLastFrame")]
    public int? WindowLastFrame { get; set; }

    [JsonPropertyName("phases")]
    public string? Phases { get; set; }

    [JsonPropertyName("requiresHitConfirm")]
    public bool RequiresHitConfirm { get; set; }

    [JsonPropertyName("requiresBlockConfirm")]
    public bool RequiresBlockConfirm { get; set; }

    [JsonPropertyName("requireFreshMotion")]
    public bool RequireFreshMotion { get; set; }

    [JsonPropertyName("requiresReversalConfirm")]
    public bool RequiresReversalConfirm { get; set; }

    [JsonPropertyName("maximumContactAge")]
    public int? MaximumContactAge { get; set; }
}

public sealed class ThrowDto
{
    [JsonPropertyName("techable")]
    public bool Techable { get; set; } = true;

    [JsonPropertyName("throwId")]
    public string? ThrowId { get; set; }

    [JsonPropertyName("range")]
    public FractionDto? Range { get; set; }

    [JsonPropertyName("firstActiveFrame")]
    public int? FirstActiveFrame { get; set; }

    [JsonPropertyName("lastActiveFrame")]
    public int? LastActiveFrame { get; set; }

    [JsonPropertyName("damage")]
    public int? Damage { get; set; }

    [JsonPropertyName("knockdownFrames")]
    public int? KnockdownFrames { get; set; }

    [JsonPropertyName("wakeupFrames")]
    public int? WakeupFrames { get; set; }

    [JsonPropertyName("pushDistance")]
    public FractionDto? PushDistance { get; set; }

    [JsonPropertyName("hitstopFrames")]
    public int? HitstopFrames { get; set; }

    /// <summary>目标状态类别（Flags 名，逗号分隔）。</summary>
    [JsonPropertyName("targetStates")]
    public string? TargetStates { get; set; }

    [JsonPropertyName("timeline")]
    public ThrowTimelineDto? Timeline { get; set; }
}

public sealed class ThrowTimelineDto
{
    [JsonPropertyName("captureTicks")]
    public int? CaptureTicks { get; set; }

    [JsonPropertyName("techWindowTicks")]
    public int? TechWindowTicks { get; set; }

    [JsonPropertyName("targetCaptureClip")]
    public string? TargetCaptureClip { get; set; }

    [JsonPropertyName("targetReleaseClip")]
    public string? TargetReleaseClip { get; set; }

    [JsonPropertyName("attackerHoldClip")]
    public string? AttackerHoldClip { get; set; }

    [JsonPropertyName("techAttackerRecoveryFrames")]
    public int? TechAttackerRecoveryFrames { get; set; }

    [JsonPropertyName("binds")]
    public List<ThrowBindSegmentDto>? Binds { get; set; }

    [JsonPropertyName("damageEvents")]
    public List<ThrowDamageEventDto>? DamageEvents { get; set; }

    [JsonPropertyName("attackerSteps")]
    public List<ThrowAttackerStepDto>? AttackerSteps { get; set; }

    [JsonPropertyName("release")]
    public ThrowReleaseDto? Release { get; set; }
}

public sealed class ThrowBindSegmentDto
{
    [JsonPropertyName("firstTick")]
    public int? FirstTick { get; set; }

    [JsonPropertyName("lastTick")]
    public int? LastTick { get; set; }

    [JsonPropertyName("offsetX")]
    public FractionDto? OffsetX { get; set; }

    [JsonPropertyName("offsetY")]
    public FractionDto? OffsetY { get; set; }
}

public sealed class ThrowDamageEventDto
{
    [JsonPropertyName("tick")]
    public int? Tick { get; set; }

    [JsonPropertyName("damage")]
    public DynamicAttackDamageDto? Damage { get; set; }
}

public sealed class ThrowAttackerStepDto
{
    [JsonPropertyName("tick")]
    public int? Tick { get; set; }

    [JsonPropertyName("deltaX")]
    public FractionDto? DeltaX { get; set; }
}

public sealed class ThrowReleaseDto
{
    [JsonPropertyName("velocityX")]
    public FractionDto? VelocityX { get; set; }

    [JsonPropertyName("velocityY")]
    public FractionDto? VelocityY { get; set; }

    [JsonPropertyName("gravity")]
    public FractionDto? Gravity { get; set; }

    [JsonPropertyName("knockdownFrames")]
    public int? KnockdownFrames { get; set; }

    [JsonPropertyName("wakeupFrames")]
    public int? WakeupFrames { get; set; }
}

public sealed class ReflectionHelperDto
{
    [JsonPropertyName("sensor")]
    public HurtboxDto? Sensor { get; set; }
    [JsonPropertyName("sensorTimeline")]
    public List<MoveHurtboxSpanDto>? SensorTimeline { get; set; }
    [JsonPropertyName("listeningFrames")]
    public int? ListeningFrames { get; set; }
    [JsonPropertyName("returnFrames")]
    public int? ReturnFrames { get; set; }
}

internal static class ProjectileField
{
    internal static T Once<T>(T current, T value, [System.Runtime.CompilerServices.CallerMemberName] string field = "")
    {
        if (current is not null || value is null)
            throw new JsonException($"{field} cannot be null or repeated.");
        return value;
    }
}

public sealed class ProjectileDto
{
    private List<int>? _additionalSpawnFrames;
    [JsonPropertyName("additionalSpawnFrames")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? AdditionalSpawnFrames
    {
        get => _additionalSpawnFrames;
        set => _additionalSpawnFrames = ProjectileField.Once(_additionalSpawnFrames, value);
    }

    [JsonPropertyName("reflectionHelper")]
    public ReflectionHelperDto? ReflectionHelper { get; set; }
    [JsonPropertyName("interaction")]
    public ProjectileInteractionDto? Interaction { get; set; }
    [JsonPropertyName("projectileTypeId")]
    public string? ProjectileTypeId { get; set; }

    /// <summary>命中载荷（复用 AttackDto 的全部字段）。</summary>
    [JsonPropertyName("hit")]
    public AttackDto? Hit { get; set; }

    [JsonPropertyName("speedX")]
    public FractionDto? SpeedX { get; set; }

    [JsonPropertyName("speedY")]
    public FractionDto? SpeedY { get; set; }

    [JsonPropertyName("lifetimeFrames")]
    public int? LifetimeFrames { get; set; }

    [JsonPropertyName("maxAlive")]
    public int? MaxAlive { get; set; }

    [JsonPropertyName("spawnAtActiveFrame")]
    public int? SpawnAtActiveFrame { get; set; }

    [JsonPropertyName("timeline")]
    public ProjectileTimelineDto? Timeline { get; set; }

    [JsonPropertyName("edgeBound")]
    public FractionDto? EdgeBound { get; set; }
}

public sealed class ProjectileBoxSpanDto
{
    private int? _firstFrame, _lastFrame;
    private List<HurtboxDto>? _boxes;

    [JsonPropertyName("firstFrame")]
    public int? FirstFrame
    {
        get => _firstFrame;
        set => _firstFrame = ProjectileField.Once(_firstFrame, value);
    }

    [JsonPropertyName("lastFrame")]
    public int? LastFrame
    {
        get => _lastFrame;
        set => _lastFrame = ProjectileField.Once(_lastFrame, value);
    }

    [JsonPropertyName("boxes")]
    public List<HurtboxDto>? Boxes
    {
        get => _boxes;
        set => _boxes = ProjectileField.Once(_boxes, value);
    }
}

public sealed class ProjectileInteractionDto
{
    private List<ProjectileBoxSpanDto>? _clashSpans, _reflectionSpans;
    private HurtboxDto? _clashHitbox, _reflectionHitbox;
    private int? _maxReflections;
    [JsonPropertyName("clashSpans")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ProjectileBoxSpanDto>? ClashSpans
    {
        get => _clashSpans;
        set => _clashSpans = ProjectileField.Once(_clashSpans, value);
    }
    [JsonPropertyName("reflectionSpans")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ProjectileBoxSpanDto>? ReflectionSpans
    {
        get => _reflectionSpans;
        set => _reflectionSpans = ProjectileField.Once(_reflectionSpans, value);
    }
    [JsonPropertyName("clashHitbox")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HurtboxDto? ClashHitbox
    {
        get => _clashHitbox;
        set => _clashHitbox = ProjectileField.Once(_clashHitbox, value);
    }
    [JsonPropertyName("reflectionHitbox")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HurtboxDto? ReflectionHitbox
    {
        get => _reflectionHitbox;
        set => _reflectionHitbox = ProjectileField.Once(_reflectionHitbox, value);
    }
    [JsonPropertyName("maxReflections")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxReflections
    {
        get => _maxReflections;
        set => _maxReflections = ProjectileField.Once(_maxReflections, value);
    }
    [JsonPropertyName("freezeDuringSuperPause")]
    public bool FreezeDuringSuperPause { get; set; }
    [JsonPropertyName("reflectable")]
    public bool Reflectable { get; set; }
    [JsonPropertyName("destructibleByStrikes")]
    public bool DestructibleByStrikes { get; set; }
    [JsonPropertyName("clashesWithProjectiles")]
    public bool ClashesWithProjectiles { get; set; } = true;
    [JsonPropertyName("clashHits")]
    public int ClashHits { get; set; } = 1;
    [JsonPropertyName("priority")]
    public int Priority { get; set; }
}

public sealed class ProjectileTimelineDto
{
    [JsonPropertyName("respectsAirFollowupRestriction")]
    public bool RespectsAirFollowupRestriction { get; set; }

    [JsonPropertyName("movementFrames")]
    public int? MovementFrames { get; set; }

    [JsonPropertyName("hitSpans")]
    public List<ProjectileHitSpanDto>? HitSpans { get; set; }

    [JsonPropertyName("requestPauseOnHit")]
    public bool RequestPauseOnHit { get; set; }

    [JsonPropertyName("guardThreatFrames")]
    public int? GuardThreatFrames { get; set; }

    [JsonPropertyName("guardThreatBox")]
    public HurtboxDto? GuardThreatBox { get; set; }

    [JsonPropertyName("contactOnSpawnFrame")]
    public bool ContactOnSpawnFrame { get; set; }

    [JsonPropertyName("removeAfterFirstContact")]
    public bool RemoveAfterFirstContact { get; set; }

    [JsonPropertyName("projectileClash")]
    public bool ProjectileClash { get; set; }

    [JsonPropertyName("latchesDynamicDamageAtSpawn")]
    public bool LatchesDynamicDamageAtSpawn { get; set; }
}

public sealed class ProjectileHitSpanDto
{
    [JsonPropertyName("airLaunchReaction")]
    public LaunchReactionDto? AirLaunchReaction { get; set; }
    [JsonPropertyName("clashHitbox")]
    public HurtboxDto? ClashHitbox { get; set; }

    [JsonPropertyName("requiresTargetAheadOfOwner")]
    public bool RequiresTargetAheadOfOwner { get; set; }

    [JsonPropertyName("firstFrame")]
    public int? FirstFrame { get; set; }

    [JsonPropertyName("lastFrame")]
    public int? LastFrame { get; set; }

    [JsonPropertyName("localHitbox")]
    public HurtboxDto? LocalHitbox { get; set; }

    [JsonPropertyName("hit")]
    public AttackDto? Hit { get; set; }

    [JsonPropertyName("guardDamage")]
    public int GuardDamage { get; set; }

    [JsonPropertyName("dynamicDamage")]
    public DynamicAttackDamageDto? DynamicDamage { get; set; }

    [JsonPropertyName("contactOnEdge")]
    public bool ContactOnEdge { get; set; } = true;

    [JsonPropertyName("launchGravity")]
    public FractionDto? LaunchGravity { get; set; }

    [JsonPropertyName("launchReaction")]
    public LaunchReactionDto? LaunchReaction { get; set; }
}

public sealed class LaunchSlideDto
{
    [JsonPropertyName("speed")] public FractionDto? Speed { get; set; }
    [JsonPropertyName("retention")] public FractionDto? Retention { get; set; }
    [JsonPropertyName("stopTick")] public int StopTick { get; set; }
    [JsonPropertyName("duration")] public int Duration { get; set; }
    [JsonPropertyName("protectsFlight")] public bool ProtectsFlight { get; set; } = true;
    [JsonPropertyName("protectsSlide")] public bool ProtectsSlide { get; set; } = true;
}

public sealed class LaunchReactionDto
{
    [JsonPropertyName("slide")] public LaunchSlideDto? Slide { get; set; }
    [JsonPropertyName("diveSlamBounceSpeedX")] public FractionDto? DiveSlamBounceSpeedX { get; set; }
    [JsonPropertyName("airTech")]
    public AirTechDto? AirTech { get; set; }
    [JsonPropertyName("liftFrames")]
    public int LiftFrames { get; set; } = 1;
    [JsonPropertyName("animationType")]
    public string? AnimationType { get; set; }
    [JsonPropertyName("suppressOwnerProjectilesDuringFall")]
    public bool SuppressOwnerProjectilesDuringFall { get; set; }

    [JsonPropertyName("allowOwnerProjectilesOnCounter")]
    public bool AllowOwnerProjectilesOnCounter { get; set; }

    [JsonPropertyName("startInFall")]
    public bool StartInFall { get; set; }

    [JsonPropertyName("groundTech")]
    public GroundTechDto? GroundTech { get; set; }

    [JsonPropertyName("impactFrames")]
    public int? ImpactFrames { get; set; }

    [JsonPropertyName("bounceHorizontalRetention")]
    public FractionDto? BounceHorizontalRetention { get; set; }

    [JsonPropertyName("bounceVerticalVelocity")]
    public FractionDto? BounceVerticalVelocity { get; set; }

    [JsonPropertyName("bounceGravity")]
    public FractionDto? BounceGravity { get; set; }

    [JsonPropertyName("lieDownFrames")]
    public int? LieDownFrames { get; set; }

    [JsonPropertyName("wakeupFrames")]
    public int? WakeupFrames { get; set; }

    [JsonPropertyName("riseFrames")]
    public int? RiseFrames { get; set; }

    [JsonPropertyName("lieImpactFrames")]
    public int? LieImpactFrames { get; set; }

    [JsonPropertyName("transitionGravitySteps")]
    public int? TransitionGravitySteps { get; set; }
}

public sealed class AirTechDto
{
    [JsonPropertyName("buttons")]
    public List<string>? Buttons { get; set; }
    [JsonPropertyName("minimumReactionFrames")]
    public int? MinimumReactionFrames { get; set; }
    [JsonPropertyName("minimumHeight")]
    public FractionDto? MinimumHeight { get; set; }
    [JsonPropertyName("durationFrames")]
    public int? DurationFrames { get; set; }
    [JsonPropertyName("protectionFrames")]
    public int? ProtectionFrames { get; set; }
    [JsonPropertyName("horizontalSpeed")]
    public FractionDto? HorizontalSpeed { get; set; }
    [JsonPropertyName("upwardSpeed")]
    public FractionDto? UpwardSpeed { get; set; }
    [JsonPropertyName("gravity")]
    public FractionDto? Gravity { get; set; }
    [JsonPropertyName("descendingOnly")]
    public bool DescendingOnly { get; set; }
}

public sealed class GroundTechDto
{
    [JsonPropertyName("buttons")]
    public List<string>? Buttons { get; set; }
    [JsonPropertyName("requireAllButtonEdges")]
    public bool RequireAllButtonEdges { get; set; } = true;
    [JsonPropertyName("postRecoveryProtectionFrames")]
    public int PostRecoveryProtectionFrames { get; set; }
    [JsonPropertyName("protectionFrames")]
    public int? ProtectionFrames { get; set; }
    [JsonPropertyName("inputBufferFrames")]
    public int? InputBufferFrames { get; set; }

    [JsonPropertyName("durationFrames")]
    public int? DurationFrames { get; set; }

    [JsonPropertyName("slideFrames")]
    public int? SlideFrames { get; set; }

    [JsonPropertyName("initialSpeed")]
    public FractionDto? InitialSpeed { get; set; }

    [JsonPropertyName("velocityRetention")]
    public FractionDto? VelocityRetention { get; set; }
}

public sealed class HitDefExecutionDto
{
    [JsonPropertyName("identity")]
    public string? Identity { get; set; }
    [JsonPropertyName("ticks")]
    public int[]? Ticks { get; set; }
    [JsonPropertyName("onlyWhileUnconfirmed")]
    public bool OnlyWhileUnconfirmed { get; set; }
}
