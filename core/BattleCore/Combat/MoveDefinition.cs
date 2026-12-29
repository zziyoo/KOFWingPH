using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>从动作时钟采样的连续本地受击框。空框列表表示该时段无可接触矩形。</summary>
public sealed class MoveHurtboxSpan
{
    public MoveHurtboxSpan(int frames, IReadOnlyList<FixedRect> boxes)
    {
        if (frames < 1)
            throw new ArgumentOutOfRangeException(nameof(frames), "受击框时段必须至少持续一帧。");
        Frames = frames;
        Boxes = GroundHurtboxes.CopyLocalBoxes(boxes, nameof(boxes));
    }

    public int Frames { get; }
    public IReadOnlyList<FixedRect> Boxes { get; }
}

/// <summary>A facing-relative horizontal displacement at one effective move tick.</summary>
public readonly record struct MovePositionStep(int Frame, FixedPoint X);

/// <summary>
/// 一条<b>招式定义</b>（阶段 04，纯数据）：说明「哪个指令触发哪个动作、
/// 动作各阶段持续多少帧、允许从哪些待机状态发动」。
///
/// <para><b>职责分离（B3）</b>：<see cref="CommandRecognizer"/> 只负责把输入识别成
/// <see cref="CommandDefinition.CommandId"/>；本类负责把 CommandId 映射为动作并定义
/// 时间轴。识别器不认识任何招式，招式表不参与识别流程。</para>
///
/// <para>MoveId 只是逻辑上的动作 ID（如 <c>FireballPrototype</c>），
/// <b>不</b>生成飞行道具、不执行攻击判定、不扣生命值——判定/伤害属于后续阶段。</para>
/// </summary>
public sealed class MoveDefinition
{
/// <param name="moveId">招式唯一标识（同一角色内不得重复）。</param>
/// <param name="commandId">触发的指令 ID；必须存在于同角色的指令表中。</param>
/// <param name="startupFrames">启动阶段帧数（≥ 1）。</param>
/// <param name="activeFrames">生效阶段帧数（≥ 1；本阶段不执行判定）。</param>
/// <param name="recoveryFrames">收招阶段帧数（通常 ≥ 1；源攻击最后一帧仍可接触时为 0）。</param>
/// <param name="allowedFrom">允许发动的待机状态集合，不能为 <see cref="MoveAllowedStates.None"/>。</param>
/// <param name="attacks">攻击判定数据（阶段 06A，D76）；null/空 = 不带攻击框的招式
/// （识别与状态机时间线照常，只是永不产生命中）。</param>
/// <param name="cancels">取消规则（阶段 07B，D91）：本招式可取消到哪些招式；
/// null/空 = 不可取消。目标必须在同一角色配置中且不是自身（由
/// <see cref="FighterDefinition"/> 构造期校验）。</param>
/// <param name="throws">投技定义（阶段 08B，D97）；null/空 = 本招式没有投技判定。
/// 生效帧窗口必须落在 Active 阶段内，且同一招式内 ThrowId 不得重复。</param>
/// <param name="projectiles">飞行道具定义（阶段 08D，D99）；null/空 = 本招式不发射道具。
/// 出生帧必须在 Active 阶段内，且同一招式内 ProjectileTypeId 不得重复。</param>
/// <param name="minimumStartDistance">发动或取消到此招时，帧开始的最小水平中心距。缺省无距离限制。</param>
/// <param name="hurtboxTimeline">可选的局部受击框时间线，持续时间必须覆盖完整招式。</param>
/// <param name="positionSteps">Optional displacements indexed by zero-based effective move ticks.</param>
/// <exception cref="ArgumentException">ID 为空 / 阶段帧数 &lt; 1 / 允许状态为空。</exception>
/// <exception cref="ArgumentException">攻击数据的生效帧范围超出 ActiveFrames。</exception>
public MoveDefinition(
    string moveId,
    string commandId,
    int startupFrames,
    int activeFrames,
    int recoveryFrames,
    MoveAllowedStates allowedFrom = MoveAllowedStates.GroundIdle,
    IReadOnlyList<AttackDefinition>? attacks = null,
    IReadOnlyList<CancelDefinition>? cancels = null,
    IReadOnlyList<ThrowDefinition>? throws = null,
    IReadOnlyList<ProjectileDefinition>? projectiles = null,
    FixedPoint minimumStartDistance = default,
    IReadOnlyList<MoveHurtboxSpan>? hurtboxTimeline = null,
    FixedPoint? maximumStartBodyDistance = null,
    int? guardThreatFrames = null,
    bool returnsToCrouch = false,
    IReadOnlyList<ReservedCancelDefinition>? reservedCancels = null,
    bool walkOnCrouchRecovery = false,
    IReadOnlyList<MovePositionStep>? positionSteps = null,
    bool faceOpponentOnStart = false,
    bool deferCrouchOnNaturalExit = false,
    MoveAirMotion? airMotion = null,
    int invulnerableFrames = 0,
    IReadOnlyList<MoveReversal>? reversals = null,
    IReadOnlyList<int>? contactResetTicks = null,
    bool requiresNoActiveProjectiles = false,
    int playerPushOffFromFrame = -1,
    GuardCancelDefinition? guardCancel = null,
    MaxModeDefinition? maxMode = null,
    int powerCost = 0,
    int powerCostFrame = 0,
    bool requiresNoMaxMode = false,
    SuperPauseDefinition? superPause = null,
    IReadOnlyList<MoveInvulnerabilityWindow>? invulnerabilityWindows = null,
    int? powerCostInMaxMode = null,
    bool clearsMaxMode = false,
    bool requiresMaxMode = false,
    MoveContactTransition? contactTransition = null,
    bool isFollowUp = false,
    IReadOnlyList<string>? maxModeCommandIds = null,
    bool compressProjectileFormation = false,
    SuperTier superTier = SuperTier.None,
    bool excludeFromActionBuffer = false,
    string? displayName = null,
    int? actionBufferFrames = null,
    int powerGainOnStart = 0, MoveFollowUp? inputFollowUp = null, StrikeCaptureProfile? strikeCapture = null, int? controlReturnsAt = null,
    SourceControllerProgram? sourceProgram = null, FixedRect? guardThreatBox = null)
    {
        if(sourceProgram?.IsObjectProgram==true)throw new ArgumentException("Object source cannot run as a root move.");
        if (sourceProgram != null && (guardThreatBox != null || attacks?.Any(a => a?.CounterHitBonus != null) == true))
            throw new ArgumentException("Source-controlled moves require their own guard and HitDef contracts.");
        SourceProgram=sourceProgram;
        if (string.IsNullOrWhiteSpace(moveId))
            throw new ArgumentException("招式 ID 不能为空。", nameof(moveId));
        if (string.IsNullOrWhiteSpace(commandId))
            throw new ArgumentException("招式必须关联一个指令 ID。", nameof(commandId));
        bool recoveryOnly = (isFollowUp || controlReturnsAt.HasValue) && startupFrames == 0 && activeFrames == 0 &&
            (attacks?.Count ?? 0) == 0 && (throws?.Count ?? 0) == 0 && (projectiles?.Count ?? 0) == 0;
        if (startupFrames < 0 || (startupFrames == 0 && !isFollowUp && !recoveryOnly))
            throw new ArgumentOutOfRangeException(nameof(startupFrames), startupFrames,
                "启动阶段帧数必须 ≥ 1（本阶段不支持 0 帧阶段）。");
        if (activeFrames < 1 && !recoveryOnly)
            throw new ArgumentOutOfRangeException(nameof(activeFrames), activeFrames,
                "生效阶段帧数必须 ≥ 1。");
        // A source attack can end on an actual Clsn1/HitDef tick.
        // Do not append one artificial frame to its AIR/controller timeline.
        bool endsOnSourceContact = sourceProgram?.InitialMoveType == "A" &&
            ((allowedFrom & MoveAllowedStates.Airborne) == 0 || sourceProgram.UsesAirPhysics) &&
            activeFrames > 0 &&
            attacks?.Any(a => a is not null && a.LastActiveFrame >= activeFrames - 1) == true &&
            (throws?.Count ?? 0) == 0 && (projectiles?.Count ?? 0) == 0;
        if (recoveryFrames < 0 || (recoveryFrames == 0 && !endsOnSourceContact))
            throw new ArgumentOutOfRangeException(nameof(recoveryFrames), recoveryFrames,
                "收招阶段帧数必须 ≥ 1，除非源攻击最后一帧仍有判定。");
        if (allowedFrom == MoveAllowedStates.None ||
            (allowedFrom & ~(MoveAllowedStates.GroundIdle | MoveAllowedStates.Airborne)) != 0)
            throw new ArgumentException(
                $"允许发动状态只能是 Standing/Crouching 的组合，收到 {allowedFrom}。", nameof(allowedFrom));

        if (sourceProgram?.UsesAirPhysics == true &&
            (allowedFrom != MoveAllowedStates.Airborne || airMotion is not null))
            throw new ArgumentException("Source air physics requires airborne entry and owns the full trajectory.",nameof(sourceProgram));

        if (minimumStartDistance < FixedPoint.Zero)
            throw new ArgumentOutOfRangeException(nameof(minimumStartDistance), "最小发动距离不能为负。");
        if (maximumStartBodyDistance is { } maximum && maximum < FixedPoint.Zero)
            throw new ArgumentOutOfRangeException(nameof(maximumStartBodyDistance), "最大发动身体距离不能为负。");
        if (guardThreatFrames is { } threat && (threat < 1 || threat > (long)startupFrames + activeFrames + recoveryFrames))
            throw new ArgumentOutOfRangeException(nameof(guardThreatFrames));
        if (walkOnCrouchRecovery && !returnsToCrouch)
            throw new ArgumentException("Walking on crouch recovery requires a crouch return.", nameof(walkOnCrouchRecovery));

        MoveId = moveId;
        CommandId = commandId;
        if (displayName is not null)
        {
            displayName = displayName.Trim();
            if (displayName.Length == 0 || displayName.Length > 80)
                throw new ArgumentException("招式显示名称长度必须为 1..80。", nameof(displayName));
        }
        DisplayName = displayName;
        StartupFrames = startupFrames;
        ActiveFrames = activeFrames;
        RecoveryFrames = recoveryFrames;
        AllowedFrom = allowedFrom;
        ReturnsToCrouch = returnsToCrouch;
        WalkOnCrouchRecovery = walkOnCrouchRecovery;
        FaceOpponentOnStart = faceOpponentOnStart;
        if (deferCrouchOnNaturalExit && returnsToCrouch)
            throw new ArgumentException("Deferring crouch conflicts with recovery directly into crouch.",
                nameof(deferCrouchOnNaturalExit));
        DeferCrouchOnNaturalExit = deferCrouchOnNaturalExit;
        MinimumStartDistance = minimumStartDistance;
        MaximumStartBodyDistance = maximumStartBodyDistance;
        GuardThreatFrames = guardThreatFrames;
        GuardThreatBox = GuardThreat.ValidateBox(guardThreatBox, guardThreatFrames);
        RequiresNoActiveProjectiles = requiresNoActiveProjectiles;
        long moveLength = (long)startupFrames + activeFrames + recoveryFrames;
        if (airMotion is not null && airMotion.LandingFrame >= moveLength)
            throw new ArgumentException("The landing must precede the natural action exit.", nameof(airMotion));
        AirMotion = airMotion;
        if (invulnerableFrames < 0 || invulnerableFrames > moveLength)
            throw new ArgumentOutOfRangeException(nameof(invulnerableFrames));
        InvulnerableFrames = invulnerableFrames;
        if (playerPushOffFromFrame < -1 || playerPushOffFromFrame >= moveLength)
            throw new ArgumentOutOfRangeException(nameof(playerPushOffFromFrame),
                "玩家推挤关闭帧必须为 -1（不关闭）或落在招式时间线内。");
        PlayerPushOffFromFrame = playerPushOffFromFrame;
        GuardCancel = guardCancel;
        // MAX 发动（E1）：扣能量帧必须落在本招式时间线内；其余数值由
        // MaxModeDefinition 自行校验。缺省 null = 普通招式，历史配置不变。
        if (maxMode is not null && maxMode.PowerCostFrame >= moveLength)
            throw new ArgumentOutOfRangeException(nameof(maxMode), maxMode.PowerCostFrame,
                $"MAX 扣能量帧必须落在招式 {moveId} 的 0..{moveLength - 1} 内。");
        if (maxMode is { } activation && activation.ActivationEffectFrames > moveLength)
            throw new ArgumentOutOfRangeException(nameof(maxMode), activation.ActivationEffectFrames,
                "MAX activation effect cannot outlast its action timeline.");
        MaxMode = maxMode;
        // 通用能量消费（E2）：超必杀在指定有效 tick 原子扣除；0 = 无消费。
        if (powerCost is < 0 or > 3000)
            throw new ArgumentOutOfRangeException(nameof(powerCost), powerCost, "招式能量消费必须在 0..3000 内。");
        if (powerCost == 0 && powerCostFrame != 0)
            throw new ArgumentException("没有能量消费时不能指定扣除帧。", nameof(powerCostFrame));
        if (powerCostFrame < 0 || powerCostFrame >= moveLength)
            throw new ArgumentOutOfRangeException(nameof(powerCostFrame), powerCostFrame,
                "能量扣除帧必须落在招式时间线内。");
        PowerCost = powerCost;
        PowerCostFrame = powerCostFrame;
        if (powerGainOnStart is < 0 or > 3000)
            throw new ArgumentOutOfRangeException(nameof(powerGainOnStart));
        PowerGainOnStart = powerGainOnStart;
        RequiresNoMaxMode = requiresNoMaxMode;
        // MAX 超必杀（E4）：原版 3050 系列 `poweradd=-1000` + 非 MAX 时额外 -2000，
        // 并在进入帧清除 var(40)。MAX 期间使用 1000 的折扣价（变量来自原版
        // `power >= 3000 && var(40)=0` / `power >= 1000 && var(40)>0` 两条入口）。
        if (powerCostInMaxMode is { } maxCost && (maxCost < 0 || maxCost > 3000))
            throw new ArgumentOutOfRangeException(nameof(powerCostInMaxMode), maxCost,
                "MAX 期间招式能量消费必须在 0..3000 内。");
        if (powerCostInMaxMode.HasValue && powerCost == 0)
            throw new ArgumentException("没有基础能量消费时不能指定 MAX 期间折扣价。",
                nameof(powerCostInMaxMode));
        if (requiresMaxMode && requiresNoMaxMode)
            throw new ArgumentException("招式不能同时要求处于与不处于 MAX 模式。", nameof(requiresMaxMode));
        PowerCostInMaxMode = powerCostInMaxMode;
        ClearsMaxMode = clearsMaxMode;
        RequiresMaxMode = requiresMaxMode;
        if (isFollowUp && contactTransition is not null &&
            !(sourceProgram is not null && contactTransition.OrderedSourceRoute))
            throw new ArgumentException("后续招式不能再声明接触分支。", nameof(contactTransition));
        // R9：MAX 超必杀保留 AC/BD 原始组合入口，同时在 MAX 期间复用普通超必杀的
        // 单键指令（原版 State -1 的 `command = "弱..."` + `var(40) > 0` 分支）。
        // 这些附加指令只在 MAX 生效，且不会遮蔽非 MAX 的普通版。
        if (maxModeCommandIds is { Count: > 0 })
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in maxModeCommandIds)
            {
                if (string.IsNullOrWhiteSpace(id))
                    throw new ArgumentException("MAX 模式附加指令不能为空。", nameof(maxModeCommandIds));
                if (string.Equals(id, commandId, StringComparison.Ordinal))
                    throw new ArgumentException("MAX 模式附加指令不能与主指令相同。", nameof(maxModeCommandIds));
                if (!seen.Add(id))
                    throw new ArgumentException($"MAX 模式附加指令重复：{id}。", nameof(maxModeCommandIds));
            }
            MaxModeCommandIds = Array.AsReadOnly(maxModeCommandIds.ToArray());
        }
        else
        {
            MaxModeCommandIds = Array.Empty<string>();
        }
        if (contactTransition is { } transition &&
            (transition.TargetMoveId == moveId || transition.EarliestTick >= moveLength ||
             transition.LatestTick >= moveLength ||
             transition.WhiffTick is { } whiff && (whiff < startupFrames + activeFrames || whiff >= moveLength)))
            throw new ArgumentException("接触分支必须指向其他招式，且窗口落在本招式时间线内；挥空后续仅在收招阶段触发。",
                nameof(contactTransition));
        if (inputFollowUp is { } route && (contactTransition is not null || route.Last >= startupFrames + activeFrames + recoveryFrames))
            throw new ArgumentException("Follow-up must belong to this move clock and not compete with contact transition.");
        InputFollowUp = inputFollowUp;
        ContactTransition = contactTransition;
        if (strikeCapture is { } bind && (airMotion == null ||
            bind.FirstHitTick < airMotion.TakeoffFrame || bind.FirstHitTick >= airMotion.LandingFrame ||
            contactTransition is not { RequiresHit: true, WhiffTick: null } branch ||
            branch.EarliestTick != airMotion.LandingFrame || branch.LatestTick != airMotion.LandingFrame ||
            !(contactResetTicks?.Contains(bind.FirstHitTick) ?? false)))
            throw new ArgumentException("Strike capture requires a fresh contact group and hit-only landing follow-up.", nameof(strikeCapture));
        StrikeCapture = strikeCapture;
        if (controlReturnsAt is { } unlock && (unlock <= 0 || unlock >= moveLength ||
            (attacks?.Count ?? 0) != 0 || (projectiles?.Count ?? 0) != 0 || (throws?.Count ?? 0) != 0))
            throw new ArgumentException("Early voluntary control requires a nonattacking authored action.", nameof(controlReturnsAt));
        ControlReturnsAt = controlReturnsAt;
        IsFollowUp = isFollowUp;
        CompressProjectileFormation = compressProjectileFormation;
        if (!Enum.IsDefined(superTier))
            throw new ArgumentOutOfRangeException(nameof(superTier));
        if (maxMode is not null && superTier != SuperTier.None)
            throw new ArgumentException("MAX mode activation is not a super start.", nameof(superTier));
        SuperTier = superTier;
        if (actionBufferFrames is < 0 or > ActionBufferOptions.MaximumFrames)
            throw new ArgumentOutOfRangeException(nameof(actionBufferFrames));
        ActionBufferFrames = actionBufferFrames;
        ExcludeFromActionBuffer = excludeFromActionBuffer;
        SuperPause = superPause;
        if (invulnerabilityWindows is not null)
        {
            MoveInvulnerabilityWindow[] windows = invulnerabilityWindows.ToArray();
            if (windows.Any(window => window is null || window.LastFrame >= moveLength))
                throw new ArgumentException("免疫窗口必须完整落在招式时间线内。", nameof(invulnerabilityWindows));
            InvulnerabilityWindows = Array.AsReadOnly(windows);
        }
        if (hurtboxTimeline is not null)
        {
            MoveHurtboxSpan[] spans = hurtboxTimeline.ToArray();
            if (spans.Any(span => span is null) ||
                spans.Sum(span => (long)span.Frames) != (long)startupFrames + activeFrames + recoveryFrames)
                throw new ArgumentException("受击框时段必须覆盖整个招式。", nameof(hurtboxTimeline));
            HurtboxTimeline = Array.AsReadOnly(spans);
        }
        if (positionSteps is not null)
        {
            var steps = positionSteps.OrderBy(step => step.Frame).ToArray();
            long total = (long)startupFrames + activeFrames + recoveryFrames;
            if (steps.Any(step => step.Frame < 0 || step.Frame >= total || step.X == FixedPoint.Zero) ||
                steps.Select(step => step.Frame).Distinct().Count() != steps.Length)
                throw new ArgumentException("Position steps require unique move ticks and nonzero horizontal displacement.",
                    nameof(positionSteps));
            PositionSteps = Array.AsReadOnly(steps);
        }

        // 攻击判定数据（D76）：防御复制 + 生效帧范围必须在 Active 阶段内
        // （0 起始含两端）。LastActiveFrame == int.MaxValue 是「直到 Active 末帧」的
        // 显式哨兵（默认值）；显式给出的其他越界范围构造期失败，不进入模拟。
        var attackCopy = (attacks ?? Array.Empty<AttackDefinition>()).ToArray();
        if (attackCopy.Any(attack => attack.ContactGroup != 0) && attackCopy.Any(attack => attack.ContactGroup == 0))
            throw new ArgumentException("同一招式不能混用 0 和正数 contactGroup。", nameof(attacks));
        if (attackCopy.Any(attack => attack.ContactSegment != 0))
        {
            if (sourceProgram is not null || throws is { Count: > 0 } || projectiles is { Count: > 0 })
                throw new ArgumentException("contactSegment 仅适用于不含源程序、投技或飞行道具的本体近身攻击。", nameof(attacks));
            if (attackCopy.Any(attack => attack.ContactSegment == 0))
                throw new ArgumentException("同一招式不能混用 0 和正数 contactSegment。", nameof(attacks));
            foreach (var segment in attackCopy.GroupBy(attack => attack.ContactSegment))
            {
                int group = segment.First().ContactGroup;
                if (segment.Any(attack => attack.ContactGroup != group))
                    throw new ArgumentException($"同一招式的 contactSegment {segment.Key} 必须使用相同的 contactGroup。", nameof(attacks));
            }
        }
        foreach (AttackDefinition attack in attackCopy)
        {
            if (attack.LastActiveFrame != int.MaxValue && attack.LastActiveFrame >= activeFrames)
                throw new ArgumentException(
                    $"招式 {moveId} 的攻击生效帧范围非法（lastActiveFrame={attack.LastActiveFrame}，" +
                    $"ActiveFrames={activeFrames}；范围须在 0..{activeFrames - 1} 内，或用默认哨兵表示至末帧）。", nameof(attacks));
        }

        static object? Expression(DynamicAttackDamage? damage) => damage is null ? null
            : (damage.NormalBase, damage.CounterBase, damage.UseContactDivisor, damage.UseVariance);
        foreach (var group in attackCopy.Where(a => a.RetainedHitDef is not null).GroupBy(a => a.RetainedHitDef!.Identity))
        {
            var first = group.First();
            var execution = first.RetainedHitDef!;
            if (execution.Ticks.Any(t => t >= moveLength) || group.Any(a =>
                !a.RetainedHitDef!.Ticks.SequenceEqual(execution.Ticks) || a.ContactGroup != first.ContactGroup ||
                a.RetainedHitDef.OnlyWhileUnconfirmed != execution.OnlyWhileUnconfirmed ||
                a.Damage != first.Damage || a.CounterDamage != first.CounterDamage || a.GuardDamage != first.GuardDamage ||
                a.CounterHitBonus != first.CounterHitBonus ||
                a.DamageAfterPriorContact.HasValue ||
                !Equals(Expression(a.DynamicDamage), Expression(first.DynamicDamage)) ||
                !Equals(Expression(a.DynamicGuardDamage), Expression(first.DynamicGuardDamage))))
                throw new ArgumentException("HitDef identity requires consistent expressions, group and execution ticks within the move.", nameof(attacks));
        }
        int[] resets = (contactResetTicks ?? Array.Empty<int>()).ToArray();
        if (resets.Any(t => t < 0 || t >= moveLength) || resets.Distinct().Count() != resets.Length)
            throw new ArgumentException("Contact reset ticks must be unique and inside the move.", nameof(contactResetTicks));
        ContactResetTicks = Array.AsReadOnly(resets.Order().ToArray());
        if (SourceProgram is { } authored) {
            if(authored.ZeroAttackDistanceController.HasValue && GuardThreatFrames!=moveLength)
                throw new ArgumentException("AttackDist requires a full state-entry guard threat window.");
            if(authored.AttackOwners.Count!=attackCopy.Length)
                throw new ArgumentException("Every attack in a source program needs its authored controller.");
            for(int i=0;i<attackCopy.Length;i++)
                if(authored.CapturesHitDef(authored.AttackOwners[i]) &&
                    (attackCopy[i].RetainedHitDef is not null || attackCopy[i].DynamicDamage is not null ||
                     attackCopy[i].DynamicGuardDamage is not null))
                    throw new ArgumentException("Cannot combine authored HitDef capture with legacy retained/dynamic damage.");
        }
        Attacks = Array.AsReadOnly(attackCopy);
        MoveReversal[] reversalCopy = (reversals ?? Array.Empty<MoveReversal>()).OrderBy(reversal => reversal.FirstFrame).ToArray();
        for (int i = 0; i < reversalCopy.Length; i++)
        {
            MoveReversal reversal = reversalCopy[i];
            if (reversal.LastFrame >= moveLength || (i > 0 && reversalCopy[i - 1].LastFrame >= reversal.FirstFrame) ||
                attackCopy.Any(attack => attack.FirstActiveFrame < activeFrames &&
                    (long)startupFrames + attack.FirstActiveFrame <= reversal.LastFrame &&
                    (long)startupFrames + Math.Min(activeFrames - 1, attack.LastActiveFrame) >= reversal.FirstFrame))
                throw new ArgumentException("A reversal needs a distinct window within the move's single attack slot.", nameof(reversals));
        }
        Reversals = Array.AsReadOnly(reversalCopy);

        // 取消规则（D91）：防御复制；目标是否存在/是否自身由 FighterDefinition 校验（它知道全表）。
        Cancels = Array.AsReadOnly((cancels ?? Array.Empty<CancelDefinition>()).ToArray());
        var reservedCopy = (reservedCancels ?? Array.Empty<ReservedCancelDefinition>()).ToArray();
        if (reservedCopy.Any(rule => rule is null || rule.WindowLastFrame >= (long)startupFrames + activeFrames + recoveryFrames))
            throw new ArgumentException("Reserved cancel windows must end before natural move recovery.", nameof(reservedCancels));
        ReservedCancels = Array.AsReadOnly(reservedCopy);
        TracksContactAge = StrikeCapture is not null || Cancels.Any(rule => rule.MaximumContactAge.HasValue) ||
            reservedCopy.Any(rule => rule.MaximumContactAge.HasValue);

        // 投技定义（D97）：生效帧窗口必须在 Active 阶段内，ThrowId 在本招式内唯一。
        ThrowDefinition[] throwCopy = (throws ?? Array.Empty<ThrowDefinition>()).ToArray();
        var seenThrowIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (ThrowDefinition definition in throwCopy)
        {
            if (definition.LastActiveFrame != int.MaxValue && definition.LastActiveFrame >= activeFrames)
                throw new ArgumentException(
                    $"招式 {moveId} 的投技 {definition.ThrowId} 生效帧范围非法" +
                    $"（lastActiveFrame={definition.LastActiveFrame}，ActiveFrames={activeFrames}；" +
                    $"范围须在 0..{activeFrames - 1} 内，或用默认哨兵表示至末帧）。", nameof(throws));
            if (!seenThrowIds.Add(definition.ThrowId))
                throw new ArgumentException(
                    $"招式 {moveId} 内投技 ID 重复：{definition.ThrowId}。", nameof(throws));
        }

        Throws = Array.AsReadOnly(throwCopy);

        // 飞行道具（D99）：出生帧必须在 Active 阶段内，类型 ID 在本招式内唯一。
        ProjectileDefinition[] projectileCopy = (projectiles ?? Array.Empty<ProjectileDefinition>()).ToArray();
        var seenProjectileIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (ProjectileDefinition definition in projectileCopy)
        {
            if (definition.SpawnAtActiveFrame >= activeFrames)
                throw new ArgumentException(
                    $"招式 {moveId} 的投掷物 {definition.ProjectileTypeId} 出生帧非法" +
                    $"（spawnAtActiveFrame={definition.SpawnAtActiveFrame}，ActiveFrames={activeFrames}）。",
                    nameof(projectiles));
            if (!seenProjectileIds.Add(definition.ProjectileTypeId))
                throw new ArgumentException(
                    $"招式 {moveId} 内投掷物类型 ID 重复：{definition.ProjectileTypeId}。", nameof(projectiles));
        }

        // A count gate observes earlier controllers in source order. Splitting
        // that list across both sides of the trade pass would change its input.
        if (projectileCopy.Any(p => p.SpawnWhenEmpty.HasValue) &&
            projectileCopy.Any(p => p.SourcePriorityPoints.HasValue) &&
            projectileCopy.Any(p => !p.SourcePriorityPoints.HasValue))
            throw new ArgumentException("Counted projectile controllers require a single birth phase per move.", nameof(projectiles));
        if (projectileCopy.Any(p => p.ReflectionHelper is not null) &&
            (projectileCopy.Length != 1 || Reversals.Count != 0 || compressProjectileFormation))
            throw new ArgumentException("Reflection helpers require a dedicated spawn slot and no reversal controllers.", nameof(projectiles));
        Projectiles = Array.AsReadOnly(projectileCopy);
    }

    /// <summary>招式唯一标识（同一角色内唯一）。</summary>
    public string MoveId { get; }

    /// <summary>可选的招式显示名称（schemaVersion 2）；null 时出招表回退到本地化或派生名。</summary>
    public string? DisplayName { get; }

    /// <summary>触发该招式的指令 ID（与角色指令表中的 <see cref="CommandDefinition.CommandId"/> 对应）。</summary>
    public string CommandId { get; }

    /// <summary>启动阶段帧数（≥ 1）。</summary>
    public int StartupFrames { get; }

    /// <summary>生效阶段帧数（≥ 1；本阶段不执行判定）。</summary>
    public int ActiveFrames { get; }

    /// <summary>收招阶段帧数（通常 ≥ 1；源攻击最后一帧仍可接触时为 0）。</summary>
    public int RecoveryFrames { get; }

    /// <summary>允许发动的待机状态集合。</summary>
    public MoveAllowedStates AllowedFrom { get; }
    public bool ReturnsToCrouch { get; }
    public bool WalkOnCrouchRecovery { get; }
    public bool FaceOpponentOnStart { get; }
    public bool DeferCrouchOnNaturalExit { get; }
    public MoveAirMotion? AirMotion { get; }
    public int InvulnerableFrames { get; }

    /// <summary>
    /// First effective move tick at which original PlayerPush is disabled, or -1 when the move
    /// always pushes. Terry's State 700/710 sets <c>PlayerPush = 0</c> from
    /// <c>AnimElemTime(1) &gt; 0</c> until the state exits, letting the dodge pass through.
    /// </summary>
    public int PlayerPushOffFromFrame { get; }
    public IReadOnlyList<MoveReversal> Reversals { get; }

    /// <summary>Optional guard-cancel entry; such moves never start from idle or cancels.</summary>
    public GuardCancelDefinition? GuardCancel { get; }

    /// <summary>
    /// 可选 MAX 模式发动配置（E1）。null = 普通招式；非 null 时发动需要
    /// <c>power &gt;= PowerCost</c> 且当前没有 MAX 计时，并在 <see cref="MaxModeDefinition.PowerCostFrame"/>
    /// 原子扣除能量、置位计时。
    /// </summary>
    public MaxModeDefinition? MaxMode { get; }

    /// <summary>Optional authored visual tier for a super start, independent of its resource rules.</summary>
    public SuperTier SuperTier { get; }

    /// <summary>V2: this move requires fresh legal input (or its authored cancel), never a queued start.</summary>
    public bool ExcludeFromActionBuffer { get; }

    /// <summary>V2 opt-in for this move only, in subsequent logic ticks. Missing/zero means direct only.</summary>
    public int? ActionBufferFrames { get; }

    /// <summary>普通/超必杀能量消费（0 = 无）；在 <see cref="PowerCostFrame"/> 原子扣除。</summary>
    public int PowerCost { get; }

    /// <summary>Optional meter grant on actual move entry, before contact; defaults to zero.</summary>
    public int PowerGainOnStart { get; }

    /// <summary>能量扣除的有效招式 tick。</summary>
    public int PowerCostFrame { get; }

    /// <summary>发动资格要求当前不处于 MAX 模式（原版 <c>var(40) = 0</c>）。</summary>
    public bool RequiresNoMaxMode { get; }

    /// <summary>
    /// MAX 模式期间的折扣能量价（原版 3050 系列在 <c>var(40) &gt; 0</c> 时只扣 1000）。
    /// null = 与 <see cref="PowerCost"/> 相同。资格判定与扣除都使用发动时的实际模式。
    /// </summary>
    public int? PowerCostInMaxMode { get; }

    /// <summary>发动时在 <see cref="PowerCostFrame"/> 清除 MAX 计时（原版 <c>varset var(40) = 0</c>）。</summary>
    public bool ClearsMaxMode { get; }

    /// <summary>发动资格要求当前处于 MAX 模式（原版 MAX 期间用普通超必杀指令触发 SDM）。</summary>
    public bool RequiresMaxMode { get; }

    /// <summary>原版 <c>movecontact</c> 之后的后续招式分支；null = 无分支。</summary>
    /// <summary>An internal non-attacking transition with only movement/recovery.</summary>
    public bool RecoveryOnly => StartupFrames == 0 && ActiveFrames == 0;
    public MoveFollowUp? InputFollowUp { get; }
    public MoveContactTransition? ContactTransition { get; }
    public StrikeCaptureProfile? StrikeCapture { get; }
    public int? ControlReturnsAt { get; }

    /// <summary>仅作为接触分支的目标存在，不参与普通指令选招。</summary>
    public bool IsFollowUp { get; }
    public bool CompressProjectileFormation { get; }

    /// <summary>仅当处于 MAX 模式时额外接受的指令 ID（R9）：保留 AC/BD 原始组合，
    /// 同时让 MAX 期间复用普通超必杀的单键入口。</summary>
    public IReadOnlyList<string> MaxModeCommandIds { get; }

    /// <summary>可选超必杀发动停顿；null = 普通招式。</summary>
    public SuperPauseDefinition? SuperPause { get; }

    /// <summary>可选的状态级免疫窗口（原版 NotHitBy SCA）；默认空 = 无额外免疫。</summary>
    public IReadOnlyList<MoveInvulnerabilityWindow> InvulnerabilityWindows { get; } =
        Array.Empty<MoveInvulnerabilityWindow>();
    internal bool TracksContactAge { get; }

    public FixedPoint MinimumStartDistance { get; }
    public FixedPoint? MaximumStartBodyDistance { get; }

    /// <summary>Optional exclusive end of the action's forward proximity-guard threat.</summary>
    public int? GuardThreatFrames { get; }
    /// <summary>Optional local guard-entry area, replacing the horizontal distance during the same window.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public FixedRect? GuardThreatBox { get; }

    /// <summary>
    /// Native CMD `!NumProj`: the move may not start (or be cancel-entered) while the fighter
    /// still owns a live projectile. The buffered input is left unconsumed so a later tick can
    /// start it once the entity is gone; unrelated commands keep competing normally.
    /// </summary>
    public bool RequiresNoActiveProjectiles { get; }

    internal bool CanStartAtDistance(FixedPoint centerDistance, FixedPoint bodyDistance) =>
        centerDistance >= MinimumStartDistance &&
        (MaximumStartBodyDistance is not { } maximum || bodyDistance <= maximum);

    public IReadOnlyList<MoveHurtboxSpan>? HurtboxTimeline { get; }

    public IReadOnlyList<MovePositionStep> PositionSteps { get; } = Array.Empty<MovePositionStep>();

    internal FixedPoint PositionStepAt(int elapsed)
    {
        foreach (MovePositionStep step in PositionSteps)
        {
            if (step.Frame >= elapsed)
                return step.Frame == elapsed ? step.X : FixedPoint.Zero;
        }
        return FixedPoint.Zero;
    }

    internal IReadOnlyList<FixedRect>? HurtboxesAt(int elapsed)
    {
        if (HurtboxTimeline is null)
            return null;
        foreach (MoveHurtboxSpan span in HurtboxTimeline)
        {
            if (elapsed < span.Frames)
                return span.Boxes;
            elapsed -= span.Frames;
        }
        return HurtboxTimeline[^1].Boxes;
    }

    /// <summary>攻击判定数据（阶段 06A，D76；只读，可为空列表 = 无攻击框的招式）。</summary>
    public IReadOnlyList<AttackDefinition> Attacks { get; }
    public IReadOnlyList<int> ContactResetTicks { get; }

    /// <summary>取消规则（阶段 07B，D91；只读，可为空列表 = 不可取消）。</summary>
    public IReadOnlyList<CancelDefinition> Cancels { get; }

    public IReadOnlyList<ReservedCancelDefinition> ReservedCancels { get; }

    /// <summary>投技定义（阶段 08B，D97；只读，可为空列表 = 本招式没有投技判定）。</summary>
    public IReadOnlyList<ThrowDefinition> Throws { get; }

    /// <summary>飞行道具定义（阶段 08D，D99；只读，可为空列表 = 本招式不发射道具）。</summary>
    public IReadOnlyList<ProjectileDefinition> Projectiles { get; }

    /// <summary>招式总帧数（诊断用）。</summary>
    public SourceControllerProgram? SourceProgram { get; }
    public int TotalFrames => StartupFrames + ActiveFrames + RecoveryFrames;
}
