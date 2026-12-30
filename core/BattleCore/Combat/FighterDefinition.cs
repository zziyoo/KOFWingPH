using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>地面角色原点到朝向两侧身体边缘的距离。</summary>
public sealed class GroundBodyWidths
{
    public GroundBodyWidths(FixedPoint front, FixedPoint back)
    {
        FixedPoint max = FixedPoint.FromInt(640);
        if (front <= FixedPoint.Zero || front > max || back <= FixedPoint.Zero || back > max)
            throw new ArgumentOutOfRangeException(nameof(front), "地面身体宽度必须在 (0, 640] 内。");
        Front = front;
        Back = back;
    }

    public FixedPoint Front { get; }
    public FixedPoint Back { get; }
}

/// <summary>站立和蹲伏的局部受击矩形，X 沿面向，Y 向上。</summary>
public sealed class GroundHurtboxes
{
    public const int MaxLocalCoordinate = 8192;

    public GroundHurtboxes(IReadOnlyList<FixedRect> standing, IReadOnlyList<FixedRect> crouching,
        bool standingOnCrouchEntry = false, IReadOnlyList<FixedRect>? hitstun = null, int hitstunRecoveryFrames = 0,
        IReadOnlyList<MoveHurtboxSpan>? crouchRise = null, IReadOnlyList<MoveHurtboxSpan>? lightHitstun = null,
        IReadOnlyList<MoveHurtboxSpan>? heavyHitstun = null, IReadOnlyList<MoveHurtboxSpan>? crouchingHeavyHitstun = null,
        IReadOnlyList<MoveHurtboxSpan>? crouchingLightHitstun = null, IReadOnlyList<MoveHurtboxSpan>? lowHeavyHitstun = null,
        IReadOnlyList<FixedRect>? standingGuard = null, IReadOnlyList<FixedRect>? crouchingGuard = null,
        IReadOnlyList<FixedRect>? standingGuardReady = null, IReadOnlyList<FixedRect>? crouchingGuardReady = null,
        IReadOnlyList<MoveHurtboxSpan>? tripFall = null, IReadOnlyList<FixedRect>? launchAir = null,
        IReadOnlyList<MoveHurtboxSpan>? standingLightHitstun = null)
    {
        Standing = Copy(standing, nameof(standing));
        Crouching = Copy(crouching, nameof(crouching));
        StandingOnCrouchEntry = standingOnCrouchEntry;
        if ((hitstun is null && hitstunRecoveryFrames != 0) ||
            (hitstun is not null && hitstunRecoveryFrames <= 0))
            throw new ArgumentException("受击恢复框需要正数持续帧，并与持续帧一起配置。", nameof(hitstunRecoveryFrames));
        Hitstun = hitstun is null ? null : Copy(hitstun, nameof(hitstun));
        HitstunRecoveryFrames = hitstunRecoveryFrames;
        CrouchRise = CopyTimeline(crouchRise, nameof(crouchRise));
        StandingLightHitstun = CopyTimeline(standingLightHitstun, nameof(standingLightHitstun));
        LightHitstun = CopyTimeline(lightHitstun, nameof(lightHitstun));
        HeavyHitstun = CopyTimeline(heavyHitstun, nameof(heavyHitstun));
        CrouchingHeavyHitstun = CopyTimeline(crouchingHeavyHitstun, nameof(crouchingHeavyHitstun));
        CrouchingLightHitstun = CopyTimeline(crouchingLightHitstun, nameof(crouchingLightHitstun));
        LowHeavyHitstun = CopyTimeline(lowHeavyHitstun, nameof(lowHeavyHitstun));
        StandingGuard = standingGuard is null ? null : Copy(standingGuard, nameof(standingGuard));
        CrouchingGuard = crouchingGuard is null ? null : Copy(crouchingGuard, nameof(crouchingGuard));
        StandingGuardReady = standingGuardReady is null ? null : Copy(standingGuardReady, nameof(standingGuardReady));
        CrouchingGuardReady = crouchingGuardReady is null ? null : Copy(crouchingGuardReady, nameof(crouchingGuardReady));
        TripFall = CopyTimeline(tripFall, nameof(tripFall));
        LaunchAir = launchAir is null ? null : Copy(launchAir, nameof(launchAir));
        if ((StandingGuard is null) != (CrouchingGuard is null) ||
            (StandingGuardReady is null) != (CrouchingGuardReady is null) ||
            (StandingGuardReady is not null && StandingGuard is null))
            throw new ArgumentException("站姿和蹲姿防御框需要成对配置，续防框需要基础防御框。");
        CrouchRiseFrames = CrouchRise?.Sum(span => span.Frames) ?? 0;
    }

    public IReadOnlyList<FixedRect> Standing { get; }
    public IReadOnlyList<FixedRect> Crouching { get; }
    public bool StandingOnCrouchEntry { get; }
    public IReadOnlyList<FixedRect>? Hitstun { get; }
    public int HitstunRecoveryFrames { get; }
    public IReadOnlyList<MoveHurtboxSpan>? CrouchRise { get; }
    public IReadOnlyList<MoveHurtboxSpan>? LightHitstun { get; }
    public IReadOnlyList<MoveHurtboxSpan>? StandingLightHitstun { get; }
    public IReadOnlyList<MoveHurtboxSpan>? HeavyHitstun { get; }
    public IReadOnlyList<MoveHurtboxSpan>? CrouchingHeavyHitstun { get; }
    public IReadOnlyList<MoveHurtboxSpan>? CrouchingLightHitstun { get; }
    public IReadOnlyList<MoveHurtboxSpan>? LowHeavyHitstun { get; }
    public IReadOnlyList<FixedRect>? StandingGuard { get; }
    public IReadOnlyList<FixedRect>? CrouchingGuard { get; }
    public IReadOnlyList<FixedRect>? StandingGuardReady { get; }
    public IReadOnlyList<FixedRect>? CrouchingGuardReady { get; }
    public IReadOnlyList<MoveHurtboxSpan>? TripFall { get; }
    public IReadOnlyList<FixedRect>? LaunchAir { get; }
    public int CrouchRiseFrames { get; }

    internal IReadOnlyList<MoveHurtboxSpan>? HitReactionTimeline(GroundHitReaction reaction, bool crouching) =>
        reaction switch
        {
            GroundHitReaction.Light => LightHitstun,
            GroundHitReaction.Heavy => crouching ? CrouchingHeavyHitstun : HeavyHitstun,
            GroundHitReaction.CrouchingLight => crouching ? CrouchingLightHitstun : StandingLightHitstun,
            GroundHitReaction.HeavyLow => crouching ? CrouchingHeavyHitstun : LowHeavyHitstun,
            GroundHitReaction.LightLow => crouching ? CrouchingLightHitstun : LightHitstun,
            _ => null,
        };

    private static IReadOnlyList<MoveHurtboxSpan>? CopyTimeline(IReadOnlyList<MoveHurtboxSpan>? spans, string name)
    {
        if (spans is null)
            return null;
        if (spans.Count == 0 || spans.Any(span => span is null) || spans.Sum(span => (long)span.Frames) > 600)
            throw new ArgumentException("地面姿态受击框时间线必须包含 1–600 帧。", name);
        return Array.AsReadOnly(spans.ToArray());
    }

    internal static IReadOnlyList<FixedRect>? BoxesAt(IReadOnlyList<MoveHurtboxSpan>? spans, int tick)
    {
        if (spans is null || tick < 0)
            return null;
        foreach (MoveHurtboxSpan span in spans)
        {
            if (tick < span.Frames)
                return span.Boxes;
            tick -= span.Frames;
        }
        return null;
    }

    private static IReadOnlyList<FixedRect> Copy(IReadOnlyList<FixedRect> boxes, string name)
    {
        if (boxes is { Count: 0 })
            throw new ArgumentException("需要至少一个具有正面积的受击矩形。", name);
        return CopyLocalBoxes(boxes, name);
    }

    internal static IReadOnlyList<FixedRect> CopyLocalBoxes(IReadOnlyList<FixedRect> boxes, string name)
    {
        ArgumentNullException.ThrowIfNull(boxes, name);
        if (boxes.Any(box => box.MinX >= box.MaxX || box.MinY >= box.MaxY))
            throw new ArgumentException("受击矩形必须具有正面积。", name);
        FixedPoint limit = FixedPoint.FromInt(MaxLocalCoordinate);
        if (boxes.Any(box => box.MinX < -limit || box.MaxX > limit || box.MinY < -limit || box.MaxY > limit))
            throw new ArgumentOutOfRangeException(name, $"受击框局部坐标必须在 ±{MaxLocalCoordinate} 内。");
        return Array.AsReadOnly(boxes.ToArray());
    }
}

/// <summary>
/// 一名角色的<b>配置</b>（阶段 04，纯数据）：角色 ID + 专属指令表 + 专属招式表。
///
/// <para><b>角色专属指令表（B4）</b>：不同角色可拥有不同指令集合；两名角色可以拥有
/// 相同的 <see cref="CommandDefinition.CommandId"/> 但映射到不同
/// <see cref="MoveDefinition.MoveId"/>。识别器不认识角色，只按本配置给出的指令表匹配；
/// 指令到招式的映射只在本配置中。</para>
///
/// <para><b>不可变性</b>：构造时对传入集合做防御性复制，外部修改源数组不影响本配置；
/// 配置对象在模拟构造后被视为只读事实。</para>
/// </summary>
public sealed class FighterDefinition
{
    /// <param name="fighterId">角色唯一标识（如 <c>Kai</c>）。</param>
    /// <param name="commands">该角色的指令表（可为空 = 该角色没有可识别指令）。</param>
    /// <param name="moves">该角色的招式表（可为空）。</param>
    /// <param name="movement">该角色的运动配置（阶段 05A，D64）；null 使用
    /// <see cref="MovementDefinition.CreateDefault"/>，保证 P1/P2 可携带不同运动数据。</param>
    /// <param name="groundHurtboxes">可选地面待机受击框；其他状态沿用通用受击框。</param>
    /// <param name="outgoingDamageMultiplier">本形态最终造成的攻击伤害倍率，默认 1。</param>
    /// <param name="incomingDamageMultiplier">本形态最终承受的攻击伤害倍率，默认 1。</param>
    /// <exception cref="ArgumentException">ID 为空 / 指令 ID 重复 / 招式 ID 重复 /
    /// 招式引用了指令表中不存在的 CommandId。</exception>
    public SourceRootNeutralProgram? SourceNeutral {get;}
    // The internal native probes do not grant a public fighter document or
    // copied move list permission to participate in this isolated duel.
    internal bool HasReflectionSensor { get; }
    internal bool RequiresHiddenLink { get; }
    internal bool ReflectionProbe { get; init; }
    internal bool SequenceProbeOpponent { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StrikeSequenceProfile? Sequence { get; internal init; }
    internal LaunchReactionProfile? SequenceLanding { get; init; }
    internal SourceLiteralProgram? LiteralRoot { get; init; }
    internal SourceWinnerClockCorpus? WinnerClockCorpus {get;}
    public FighterDefinition(
        string fighterId,
        IReadOnlyList<CommandDefinition> commands,
        IReadOnlyList<MoveDefinition> moves,
        MovementDefinition? movement = null,
        GroundHurtboxes? groundHurtboxes = null,
        GroundBodyWidths? groundBodyWidths = null,
        GroundBodyWidths? airBodyWidths = null,
        IReadOnlyList<FixedRect>? neutralAirHurtboxes = null,
        DynamicDamageRules? damageRules = null,
        bool useCommandPriority = false,
        bool allowStrikeClash = true,
        FixedPoint? forwardGuardDistance = null,
        bool retainProjectileGuard = false,
        bool preserveGuardEntryMomentum = false,
        int projectileGuardRecoveryFrames = 0,
        bool protectGroundHitstunExit = false,
        bool useOrderedGroundHitstunExit = false,
        bool protectGroundBlockstunExit = false,
        bool holdGroundBlockstunExitPosition = false,
        bool resetPauseClockOnCrouchEntry = false,
        OriginalPushDefinition? originalPush = null,
        bool continueGroundGuardWhileHeld = false,
        bool useStandardActionBuffer = false,
        FighterAiHints? aiHints = null,
        IReadOnlyList<FixedRect>? directionalAirHurtboxes = null,
        decimal outgoingDamageMultiplier = 1m,
        decimal incomingDamageMultiplier = 1m,
        SourceRootNeutralProgram? sourceNeutral = null, SourceWinnerClockCorpus? winnerClockCorpus = null,
        DamageRatio? hitDefOnHitDefenseMultiplier = null)
    {
        if(hitDefOnHitDefenseMultiplier is {} factor && (factor.Numerator<=0 || factor.Denominator<=0 ||
            damageRules is {} legacy && (legacy.DefenseMultiplier!=DamageRatio.One || legacy.HitstunDefenseMultiplier!=DamageRatio.One)))
            throw new ArgumentException("Explicit OnHit defense requires a positive ratio and unity legacy defense ratios.",nameof(hitDefOnHitDefenseMultiplier));
        HitDefOnHitDefenseMultiplier=hitDefOnHitDefenseMultiplier;
        if (string.IsNullOrWhiteSpace(fighterId))
            throw new ArgumentException("角色 ID 不能为空。", nameof(fighterId));
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(moves);

        var sources=moves.Select(m=>m?.SourceProgram).OfType<SourceControllerProgram>().ToArray();
        var rangeSlots=sources.SelectMany(p=>p.OwnedRangeSlots).ToHashSet(StringComparer.Ordinal);
        if(rangeSlots.Count!=0 && sources.SelectMany(p=>p.InitialVariables.Keys).Any(k=>
            k!=SourceControllerProgram.NormalizedRangeSlot(k) && rangeSlots.Contains(SourceControllerProgram.NormalizedRangeSlot(k))))
            throw new ArgumentException("Cross-action source range overlaps a padded variable alias.");
        FighterId = fighterId;
        OutgoingDamageUnits = MultiplierUnits(outgoingDamageMultiplier, nameof(outgoingDamageMultiplier));
        IncomingDamageUnits = MultiplierUnits(incomingDamageMultiplier, nameof(incomingDamageMultiplier));
        AiHints = aiHints;
        SourceNeutral=sourceNeutral;
        WinnerClockCorpus=winnerClockCorpus;
        if(winnerClockCorpus is not null && sourceNeutral?.RequiresRootProvider!=true)throw new ArgumentException("Winner clock source receipt requires an actual retained root bank.");
        if(sourceNeutral?.RequiresRootProvider==true && moves.Any(m=>m.SuperPause?.MoveTimeFrames>0))
            throw new ArgumentException("Movable SuperPause for a source automatic root or mode is not proved.");
        if(sourceNeutral?.Automatic is {Length:>0} dispatch){
            foreach(var r in dispatch){
                var from=moves.Where(m=>m.SourceProgram?.State==r.From).ToArray();
                // One source row can lower to several time/confirm arms for the same target.
                // Do not let the native global command rank pick between different source rows.
                if(from.Length==1 && (from[0].ReservedCancels.Count!=0 ||
                    from[0].Cancels.Any(c=>!c.OrderedSourceRoute) ||
                    from[0].Cancels.Select(c=>c.TargetMoveId).Distinct(StringComparer.Ordinal).Skip(1).Any()))
                    throw new ArgumentException("Unproved CMD cancel competition on automatic source predecessor.");
                if(from.Length!=1 || from[0].InputFollowUp is not null || from[0].ContactTransition is not null ||
                    r.Prior.Any(n=>!moves.Any(m=>m.SourceProgram?.State==n && from[0].Cancels.Any(c=>c.OrderedSourceRoute && c.TargetMoveId==m.MoveId))))
                    throw new ArgumentException("Unresolved automatic predecessor or earlier source cancel.");
            }
        }
        if(sourceNeutral is not null && (moves.Count==0 || moves.Any(m=>m.SourceProgram is not {} p ||
            p.RootNeutralReturn!=sourceNeutral.State || p.HasUnprovedNeutralReturnVelocity || !sourceNeutral.HasAnimation(p.Animation))) ||
            sourceNeutral is null && moves.Any(m=>m.SourceProgram?.RootNeutralReturn is not null))
            throw new ArgumentException("Root-neutral source return needs exact standing AIR and no unproved residual velocity.");
        UseCommandPriority = useCommandPriority;
        UseStandardActionBuffer = useStandardActionBuffer;
        AllowStrikeClash = allowStrikeClash;
        RetainProjectileGuard = retainProjectileGuard;
        ContinueGroundGuardWhileHeld = continueGroundGuardWhileHeld;
        if (projectileGuardRecoveryFrames < 0 || (projectileGuardRecoveryFrames > 0 && !retainProjectileGuard))
            throw new ArgumentOutOfRangeException(nameof(projectileGuardRecoveryFrames));
        if (preserveGuardEntryMomentum && movement?.GroundReaction is null)
            throw new ArgumentException("防御起始惯性需要地面反应摩擦配置。", nameof(preserveGuardEntryMomentum));
        PreserveGuardEntryMomentum = preserveGuardEntryMomentum;
        ProjectileGuardRecoveryFrames = projectileGuardRecoveryFrames;
        ProtectGroundHitstunExit = protectGroundHitstunExit;
        UseOrderedGroundHitstunExit = useOrderedGroundHitstunExit;
        ProtectGroundBlockstunExit = protectGroundBlockstunExit;
        HoldGroundBlockstunExitPosition = holdGroundBlockstunExitPosition;
        ResetPauseClockOnCrouchEntry = resetPauseClockOnCrouchEntry;
        if (forwardGuardDistance is { } guardDistance &&
            (guardDistance <= FixedPoint.Zero || guardDistance > FixedPoint.FromInt(GroundHurtboxes.MaxLocalCoordinate)))
            throw new ArgumentOutOfRangeException(nameof(forwardGuardDistance));
        ForwardGuardDistance = forwardGuardDistance;

        // 防御性复制：外部改动源集合不影响配置（B4.6）。
        var commandCopy = commands.ToArray();
        var moveCopy = moves.ToArray();

        var commandIds = new HashSet<string>(StringComparer.Ordinal);
        var reserved = new Dictionary<string, CommandDefinition>(StringComparer.Ordinal);
        var commandsById = new Dictionary<string, CommandDefinition>(StringComparer.Ordinal);
        foreach (CommandDefinition command in commandCopy)
        {
            if (command.ReserveGroundInput)
                reserved.TryAdd(command.CommandId, command);
            if (!commandIds.Add(command.CommandId))
                throw new ArgumentException(
                    $"角色 {fighterId} 的指令 ID 重复：{command.CommandId}（同一角色内同一指令" +
                    "映射到多个招式会产生歧义）。", nameof(commands));
            commandsById.Add(command.CommandId, command);
        }
        // 指令别名（E5）：别名只借用目标指令的招式表，不复制招式数据。禁止链式别名。
        var commandAliases = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (CommandDefinition command in commandCopy)
        {
            if (command.AliasOf is not { } target)
                continue;
            if (!commandsById.TryGetValue(target, out CommandDefinition? targetCommand))
                throw new ArgumentException(
                    $"角色 {fighterId} 的指令 {command.CommandId} 指向不存在的别名目标 {target}。",
                    nameof(commands));
            if (targetCommand.AliasOf is not null)
                throw new ArgumentException(
                    $"角色 {fighterId} 的指令别名 {command.CommandId} 不能指向另一个别名 {target}。",
                    nameof(commands));
            // Different exact attack buttons may finish the same held/released motion.
            // Both routes use their own recognition provenance but resolve to one move.
            // Keep the original prohibition for reservation, charge, held direction,
            // and aliases with a different motion recognizer contract.
            bool matchingHeldMotion = command.MatchHeldMotion && targetCommand.MatchHeldMotion &&
                !targetCommand.ReserveGroundInput && targetCommand.ChargeHoldFrames == 0 &&
                !targetCommand.MatchHeldDirection &&
                command.ExactButtons && targetCommand.ExactButtons &&
                command.RequiredButtons != targetCommand.RequiredButtons &&
                (command.RequiredButtons & targetCommand.RequiredButtons) == 0 &&
                command.DirectionSequence.SequenceEqual(targetCommand.DirectionSequence) &&
                command.MatchCompletedMotion == targetCommand.MatchCompletedMotion &&
                command.MatchInitialCardinalRelease == targetCommand.MatchInitialCardinalRelease &&
                command.KeyboardOverlapDirections == targetCommand.KeyboardOverlapDirections &&
                command.MaxSequenceFrames == targetCommand.MaxSequenceFrames &&
                command.ButtonToleranceFrames == targetCommand.ButtonToleranceFrames &&
                command.NeutralGapFrames == targetCommand.NeutralGapFrames &&
                command.NeutralGapEntries == targetCommand.NeutralGapEntries &&
                command.TransitionGapFrames == targetCommand.TransitionGapFrames &&
                command.TransitionGapEntries == targetCommand.TransitionGapEntries;
            if (command.ReserveGroundInput || command.ChargeHoldFrames > 0 ||
                command.MatchHeldDirection || (command.MatchHeldMotion && !matchingHeldMotion))
                throw new ArgumentException(
                    $"角色 {fighterId} 的指令别名 {command.CommandId} 不能配置保留指令、蓄力或不同的按住解析。",
                    nameof(commands));
            commandAliases.Add(command.CommandId, target);
        }
        // 保留指令仍要求优先级选招；阶段 28 起允许绑定<b>恰好一个</b>真实招式
        // （State 300 Back Knuckle），未绑定的保留指令维持占位消费语义。
        if (reserved.Count > 0 && !useCommandPriority)
            throw new ArgumentException("保留的地面指令需要优先级选招。", nameof(commands));
        ReservedGroundCommands = reserved;

        var moveIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (MoveDefinition move in moveCopy)
        {
            if (!moveIds.Add(move.MoveId))
                throw new ArgumentException(
                    $"角色 {fighterId} 的招式 ID 重复：{move.MoveId}。", nameof(moves));

            if (!commandIds.Contains(move.CommandId))
                throw new ArgumentException(
                    $"角色 {fighterId} 的招式 {move.MoveId} 引用了指令表中不存在的 " +
                    $"CommandId：{move.CommandId}。", nameof(moves));

            if(move.SourceProgram?.ZeroAttackDistanceController.HasValue==true && !ForwardGuardDistance.HasValue)
                throw new ArgumentException("AttackDist requires an explicit positive default forward guard distance.",nameof(moves));
            foreach (AttackDefinition attack in move.Attacks)
            {
                foreach (DynamicAttackDamage? damage in new[] { attack.DynamicDamage, attack.DynamicGuardDamage })
                    if (damage is not null && (damageRules is null || damage.UseVariance &&
                        Math.Min(damage.NormalBase, damage.CounterBase) < damageRules.VarianceMaximum))
                        throw new ArgumentException($"招式 {move.MoveId} 的动态伤害需要 damageRules，且启用波动时基数必须覆盖波动上限。", nameof(moves));
            }
            foreach (ProjectileDefinition projectile in move.Projectiles)
            {
                if (projectile.CountsActiveP1 && (moveCopy.Length != 1 || move.Projectiles.Count != 1 ||
                    move.ActiveFrames != 1 || move.StartupFrames < 1 || move.RecoveryFrames < 1 ||
                    move.RequiresNoActiveProjectiles || move.SourceProgram is not null ||
                    move.AirMotion is not null || move.PositionSteps.Count != 0 || move.SuperPause is not null ||
                    move.ControlReturnsAt.HasValue || move.Attacks.Count != 0 || move.Reversals.Count != 0 ||
                    move.Cancels.Count != 0 || move.ReservedCancels.Count != 0 || move.CompressProjectileFormation))
                    throw new ArgumentException("Active projectile counting requires an isolated root move.", nameof(moves));
                if (projectile.Timeline is not { } timeline)
                    continue;
                foreach (ProjectileHitSpan span in timeline.HitSpans)
                    if (span.DynamicDamage is { } damage &&
                        (damageRules is null || damage.UseVariance &&
                            Math.Min(damage.NormalBase, damage.CounterBase) < damageRules.VarianceMaximum))
                        throw new ArgumentException($"实体 {projectile.ProjectileTypeId} 的动态伤害需要有效的 damageRules 与启用波动时足够的基数。", nameof(moves));
            }
        }

        // 取消目标必须存在于本角色，重进必须显式允许。必须在 moveIds 完整后再校验。
        foreach (MoveDefinition move in moveCopy)
        {
            if (move.InputFollowUp is { } route &&
                !moveCopy.Any(m => m.MoveId == route.TargetMoveId && m.IsFollowUp &&
                    m.MoveId != move.MoveId && m.PowerCost == 0 && m.MaxMode is null))
                throw new ArgumentException($"Invalid input follow-up for {move.MoveId}.", nameof(moves));
            if (move.ContactTransition is { } transition)
            {
                if (transition.TargetMoveId == move.MoveId || !moveIds.Contains(transition.TargetMoveId))
                    throw new ArgumentException(
                        $"角色 {fighterId} 的招式 {move.MoveId} 接触分支指向了无效招式 {transition.TargetMoveId}。",
                        nameof(moves));
                if (transition.OrderedSourceRoute && (move.SourceProgram is null ||
                    !moveCopy.Any(m=>m.MoveId==transition.TargetMoveId && m.SourceProgram is not null)))
                    throw new ArgumentException("Ordered contact routes require real source bodies.",nameof(moves));
                if (transition.WhiffTick.HasValue)
                {
                    var followUp = moveCopy.First(m => m.MoveId == transition.TargetMoveId);
                    if (!followUp.IsFollowUp || followUp.ContactTransition is not null ||
                        followUp.PowerCost != 0 || followUp.MaxMode is not null)
                        throw new ArgumentException("挥空后续必须是独立且无额外耗气的末段。", nameof(moves));
                }
            }
            foreach (ReservedCancelDefinition cancel in move.ReservedCancels)
                if (!reserved.ContainsKey(cancel.CommandId))
                    throw new ArgumentException(
                        $"招式 {move.MoveId} 的保留取消引用了非保留指令 {cancel.CommandId}。", nameof(moves));
            foreach (CancelDefinition cancel in move.Cancels)
            {
                if (!cancel.AllowSameMove && string.Equals(cancel.TargetMoveId, move.MoveId, StringComparison.Ordinal))
                    throw new ArgumentException(
                        $"角色 {fighterId} 的招式 {move.MoveId} 配置了取消到自身的规则。", nameof(moves));
                if (!moveIds.Contains(cancel.TargetMoveId))
                    throw new ArgumentException(
                        $"角色 {fighterId} 的招式 {move.MoveId} 取消了不存在的招式 " +
                        $"{cancel.TargetMoveId}。", nameof(moves));
                if (cancel.OrderedSourceRoute && (move.SourceProgram is null ||
                    moveCopy.First(m=>m.MoveId==cancel.TargetMoveId).SourceProgram is null ||
                    cancel.MaximumBodyDistance.HasValue && groundBodyWidths is null))
                    throw new ArgumentException("Ordered source cancel needs real source bodies and measured body widths.", nameof(moves));
                if (cancel.RetainBufferedMotionHelper && !useCommandPriority)
                    throw new ArgumentException("Retaining a motion helper requires priority-based command selection.", nameof(moves));
            }
        }

        Commands = Array.AsReadOnly(commandCopy);
        HasUpReleaseCharge = commandCopy.Any(c => c.ChargeDownDiagonals && c.DirectionSequence[^1] == CommandDirection.Up);
        Moves = Array.AsReadOnly(moveCopy);
        HasReflectionSensor = moveCopy.Any(m => m.Projectiles.Any(p => p.ReflectionHelper != null));
        RequiresHiddenLink = HasReflectionSensor || damageRules?.CeilHitDef == true ||
            moveCopy.Any(m => m.Cancels.Any(c => c.RequiresWhiff));

        // 运动配置（D64）：null → 默认配置；非 null 直接持有（MovementDefinition 自身构造期不可变）。
        Movement = movement ?? MovementDefinition.CreateDefault();
        GroundHurtboxes = groundHurtboxes;
        GroundBodyWidths = groundBodyWidths;
        AirBodyWidths = airBodyWidths;
        DamageRules = damageRules;
        if (airBodyWidths is not null && groundBodyWidths is null)
            throw new ArgumentException("airBodyWidths 需要配置 groundBodyWidths。", nameof(airBodyWidths));
        if (originalPush is not null && (groundBodyWidths is null || airBodyWidths is null))
            throw new ArgumentException("原版推挤需要同时配置 groundBodyWidths 与 airBodyWidths。",
                nameof(originalPush));
        OriginalPush = originalPush;
        if (neutralAirHurtboxes is not null)
        {
            if (neutralAirHurtboxes.Count == 0)
                throw new ArgumentException("垂直跳跃需要至少一个受击矩形。", nameof(neutralAirHurtboxes));
            NeutralAirHurtboxes = GroundHurtboxes.CopyLocalBoxes(neutralAirHurtboxes, nameof(neutralAirHurtboxes));
        }

        if (directionalAirHurtboxes is not null)
        {
            if (directionalAirHurtboxes.Count == 0)
                throw new ArgumentException("Directional jump requires at least one hurtbox.", nameof(directionalAirHurtboxes));
            DirectionalAirHurtboxes = GroundHurtboxes.CopyLocalBoxes(directionalAirHurtboxes, nameof(directionalAirHurtboxes));
        }

        _movesByCommandId = new(StringComparer.Ordinal);
        foreach (var group in moveCopy.GroupBy(move => move.CommandId, StringComparer.Ordinal))
        {
            // 后续招式只作为接触分支目标存在，不参与指令选招。
            MoveDefinition[] variants = group.Where(move => !move.IsFollowUp).ToArray();
            if (variants.Length == 0)
                continue;
            int ordinaryVariants = variants.Count(move => move.GuardCancel is null);
            if (ReservedGroundCommands.ContainsKey(group.Key) && ordinaryVariants > 1)
                throw new ArgumentException(
                    $"角色 {fighterId} 的保留指令 {group.Key} 只能绑定一个真实招式（收到 {ordinaryVariants} 个）。",
                    nameof(moves));
            if (variants.Any(move => move.MaximumStartBodyDistance.HasValue) && groundBodyWidths is null)
                throw new ArgumentException($"指令 {group.Key} 的身体距离条件需要 groundBodyWidths。", nameof(moves));
            foreach (MoveAllowedStates stance in new[] { MoveAllowedStates.Standing, MoveAllowedStates.Crouching })
            {
                // E4：同一指令可以同时拥有「仅 MAX 期间」与「仅非 MAX」的互斥变体
                // （原版 MAX 超必杀借用普通超必杀指令）。模式门禁互斥后，各自仍必须
                // 按距离阈值递增排列，避免选招歧义。
                foreach (var modeGroup in variants
                             .Where(move => (move.AllowedFrom & stance) != 0)
                             .GroupBy(move => (move.RequiresMaxMode, move.RequiresNoMaxMode)))
                {
                    MoveDefinition[] eligible = modeGroup.ToArray();
                    for (int i = 0; i < eligible.Length - 1; i++)
                        if (eligible[i].MaximumStartBodyDistance is not { } threshold ||
                            eligible[i + 1].MaximumStartBodyDistance is { } next && threshold >= next)
                            throw new ArgumentException($"指令 {group.Key} 的距离变体必须按递增阈值排列。", nameof(moves));
                }
            }
            _movesByCommandId.Add(group.Key, Array.AsReadOnly(variants));
        }
        foreach ((string alias, string target) in commandAliases)
        {
            if (_movesByCommandId.TryGetValue(alias, out _))
                throw new ArgumentException(
                    $"角色 {fighterId} 的指令别名 {alias} 与普通指令重名。", nameof(commands));
            _movesByCommandId[alias] = _movesByCommandId.TryGetValue(target, out var targetMoves)
                ? targetMoves : Array.Empty<MoveDefinition>();
        }
        _moveById = moveCopy.ToDictionary(move => move.MoveId, StringComparer.Ordinal);
        var maxModeLists = new Dictionary<string, List<MoveDefinition>>(StringComparer.Ordinal);
        foreach (MoveDefinition move in moveCopy)
        {
            if (move.IsFollowUp)
                continue;
            foreach (string maxCommandId in move.MaxModeCommandIds)
            {
                if (!maxModeLists.TryGetValue(maxCommandId, out List<MoveDefinition>? list))
                {
                    list = new List<MoveDefinition>();
                    maxModeLists.Add(maxCommandId, list);
                }
                list.Add(move);
            }
        }
        _maxModeMovesByCommandId = new(StringComparer.Ordinal);
        foreach ((string commandId, List<MoveDefinition> list) in maxModeLists)
            _maxModeMovesByCommandId[commandId] = list.AsReadOnly();
    }

    /// <summary>角色唯一标识。</summary>
    public string FighterId { get; }

    /// <summary>Optional AI tuning hints; null uses automatic data-derived evaluation.</summary>
    public FighterAiHints? AiHints { get; }

    /// <summary>该角色的专属指令表（只读，识别器按此匹配）。</summary>
    public IReadOnlyList<CommandDefinition> Commands { get; }
    internal bool HasUpReleaseCharge { get; }
    internal CommandDefinition? FindCommandById(string commandId) => Commands.FirstOrDefault(c => c.CommandId == commandId);
    private Dictionary<string, CommandDefinition> ReservedGroundCommands { get; }
    internal CommandDefinition? ReservedGroundCommand(string commandId) => ReservedGroundCommands.GetValueOrDefault(commandId);

    public bool UseCommandPriority { get; }

    /// <summary>Schema v2 uses the ordinary player queue instead of legacy command-by-command expiry.</summary>
    public bool UseStandardActionBuffer { get; }

    public bool AllowStrikeClash { get; }

    public FixedPoint? ForwardGuardDistance { get; }

    public bool RetainProjectileGuard { get; }

    /// <summary>Ground blockstun accepts a new valid held guard in formal player profiles.</summary>
    public bool ContinueGroundGuardWhileHeld { get; }
    public bool PreserveGuardEntryMomentum { get; }
    public int ProjectileGuardRecoveryFrames { get; }
    public bool ProtectGroundHitstunExit { get; }
    public bool UseOrderedGroundHitstunExit { get; }
    public bool ProtectGroundBlockstunExit { get; }
    public bool HoldGroundBlockstunExitPosition { get; }
    public bool ResetPauseClockOnCrouchEntry { get; }

    /// <summary>该角色的专属招式表（只读）。</summary>
    public IReadOnlyList<MoveDefinition> Moves { get; }

    /// <summary>该角色的运动配置（阶段 05A，D64；恒非 null）。</summary>
    public MovementDefinition Movement { get; }

    public GroundHurtboxes? GroundHurtboxes { get; }
    public GroundBodyWidths? GroundBodyWidths { get; }
    public GroundBodyWidths? AirBodyWidths { get; }

    /// <summary>原版 Clsn3/Clsn2 推挤兼容配置；null = 保持 D73/D94。</summary>
    public OriginalPushDefinition? OriginalPush { get; }
    public IReadOnlyList<FixedRect>? NeutralAirHurtboxes { get; }

    /// <summary>Optional authored hurtboxes for ordinary moving airborne locomotion.</summary>
    public IReadOnlyList<FixedRect>? DirectionalAirHurtboxes { get; }
    public DynamicDamageRules? DamageRules { get; }

    /// <summary>原生伤害结算后，本形态造成的攻击伤害倍率。</summary>
    public decimal OutgoingDamageMultiplier => OutgoingDamageUnits / (decimal)MultiplierScale;

    /// <summary>原生防御结算后，本形态承受的攻击伤害倍率。</summary>
    public decimal IncomingDamageMultiplier => IncomingDamageUnits / (decimal)MultiplierScale;

    // 仅配置边界读写十进制数。模拟只读取精确的百万分之一整数单位。
    internal const int MultiplierScale = 1_000_000;
    internal const string MultiplierRangeError = "伤害倍率须在 0.10..10.0 内，最多六位小数。";
    internal int OutgoingDamageUnits { get; }
    internal int IncomingDamageUnits { get; }

    internal static bool IsValidDamageMultiplier(decimal value) =>
        value is >= 0.10m and <= 10m &&
        value * MultiplierScale == decimal.Truncate(value * MultiplierScale);

    internal static int MultiplierUnits(decimal value, string name)
    {
        if (!IsValidDamageMultiplier(value))
            throw new ArgumentOutOfRangeException(name, value, MultiplierRangeError);
        return checked((int)(value * MultiplierScale));
    }
    /// <summary>Opt-in constant receiver damage factor, sampled once before HitDef collision while in hit/guard reaction.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DamageRatio? HitDefOnHitDefenseMultiplier { get; }

    private readonly Dictionary<string, IReadOnlyList<MoveDefinition>> _movesByCommandId;
    private readonly Dictionary<string, IReadOnlyList<MoveDefinition>> _maxModeMovesByCommandId;
    private readonly Dictionary<string, MoveDefinition> _moveById;

    /// <summary>按指令 ID 查第一个配置的招式。</summary>
    public MoveDefinition? FindMove(string commandId) => FindMoves(commandId).FirstOrDefault();

    /// <summary>按配置优先级返回该指令的招式候选。</summary>
    public IReadOnlyList<MoveDefinition> FindMoves(string commandId) =>
        _movesByCommandId.GetValueOrDefault(commandId) ?? Array.Empty<MoveDefinition>();

    /// <summary>仅 MAX 模式生效的附加指令候选（R9）；非 MAX 时忽略。</summary>
    public IReadOnlyList<MoveDefinition> FindMaxModeMoves(string commandId) =>
        _maxModeMovesByCommandId.GetValueOrDefault(commandId) ?? Array.Empty<MoveDefinition>();

    /// <summary>按招式 ID 查招式；未配置时抛出异常由调用方处理（状态携带的 MoveId 必须已配置）。</summary>
    internal MoveDefinition? FindMoveByIdOrNull(string? id) => id is null ? null : FindMoveById(id);

    public MoveDefinition? FindMoveById(string moveId) =>
        _moveById.TryGetValue(moveId, out MoveDefinition? move) ? move : null;
}
