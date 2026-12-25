using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>命中或防御结算后，双方各自冻结的后续逻辑帧数。</summary>
public readonly record struct HitstopPair
{
    public HitstopPair(int attackerFrames, int defenderFrames)
    {
        if (attackerFrames is < 0 or > AttackDefinition.MaxHitstopFrames)
            throw new ArgumentOutOfRangeException(nameof(attackerFrames));
        if (defenderFrames is < 0 or > AttackDefinition.MaxHitstopFrames)
            throw new ArgumentOutOfRangeException(nameof(defenderFrames));
        AttackerFrames = attackerFrames;
        DefenderFrames = defenderFrames;
    }

    public int AttackerFrames { get; }
    public int DefenderFrames { get; }
}

/// <summary>近身攻击在两种结算结果下的独立停顿。相杀和飞行道具沿用各自的规则。</summary>
public readonly record struct HitstopByOutcome(HitstopPair Hit, HitstopPair Block);

/// <summary>Grounded melee response selected from the defender's authored reaction timelines.</summary>
public enum GroundHitReaction
{
    Standard,
    Light,
    Heavy,
    CrouchingLight,
    HeavyLow,
    LightLow,
}

/// <summary>
/// 一段<b>攻击判定数据</b>（阶段 06A，D76）：招式在 Active 阶段的攻击框几何、
/// 生效帧范围与攻击高度。纯数据，构造期校验；06B 在此之上接入伤害与硬直结算。
///
/// <para><b>几何</b>：攻击框以角色<b>脚底锚点</b>（PositionX, PositionY）为基准——
/// <see cref="OffsetForward"/> 沿角色面向（世界 X 按朝向镜像：朝右 +，朝左 −），
/// <see cref="OffsetUp"/> 沿世界 Y 向上。框尺寸由半宽/半高给出（必须严格为正）。
/// 攻击框<b>跟随角色当帧权威位置</b>，左右镜像只由权威 <c>Facing</c> 决定，
/// 与 Godot 的精灵翻转状态无关。</para>
///
/// <para><b>生效帧范围</b>：<see cref="FirstActiveFrame"/> / <see cref="LastActiveFrame"/>
/// 是 Active 阶段内的 0 起始帧号（含两端）。D58 时序下，「Startup → Active 转换完成的
/// 那一逻辑帧」就是 Active 第 1 帧（elapsed 0）；Recovery 首帧不再有攻击框。
/// 范围由 <see cref="MoveDefinition"/> 构造期校验（不得超出 ActiveFrames）。</para>
/// </summary>
public sealed class AttackDefinition
{
    /// <param name="offsetForward">攻击框中心沿面向的前向偏移（世界单位，按朝向镜像）。</param>
    /// <param name="offsetUp">攻击框中心相对脚底锚点的向上偏移（世界单位）。</param>
    /// <param name="halfWidth">攻击框半宽（&gt; 0）。</param>
    /// <param name="halfHeight">攻击框半高（&gt; 0）。</param>
    /// <param name="firstActiveFrame">Active 阶段内首个生效帧（0 起始，含）。</param>
    /// <param name="lastActiveFrame">Active 阶段内末个生效帧（含；≥ firstActiveFrame；
    /// <see cref="int.MaxValue"/> = 哨兵「直到 Active 末帧」，由招式的 ActiveFrames 界定）。</param>
    /// <param name="height">攻击高度类别（06B 防御表；默认 Mid）。</param>
    /// <param name="damage">基础伤害（非负整数体力值，06B；默认 0 = 无伤害）。</param>
    /// <param name="hitstunFrames">命中硬直帧数（≥ 1；06B）。</param>
    /// <param name="blockstunFrames">防御硬直帧数（≥ 1；06B）。</param>
    /// <param name="groundKnockback">地面命中击退初速（世界单位/帧，≥ 0；方向 = 远离攻击者，07C/D92）。</param>
    /// <param name="groundKnockbackFriction">地面击退<b>通用</b>摩擦（世界单位/帧²，向 0 衰减）：
    /// 命中击退与防御击退共用；<paramref name="groundKnockback"/> 或
    /// <paramref name="blockKnockback"/> 任一为正时它必须为正（D95）。</param>
    /// <param name="blockKnockback">被防御时的击退初速（≥ 0；默认 0 = 防御不掉位）。</param>
    /// <param name="launchVelocityX">击飞水平初速（≥ 0；方向 = 远离攻击者）。</param>
    /// <param name="launchVelocityY">击飞垂直初速（≥ 0；&gt; 0 即「这一击会击飞」）。</param>
    /// <param name="knockdownFrames">落地后的倒地帧数（击飞时 ≥ 1）。</param>
    /// <param name="wakeupFrames">倒地后的起身帧数（0 = 直接站起）。</param>
    /// <param name="hitstopFrames">命中停顿帧数（阶段 08A，D96）：命中或成功防御后，
    /// 攻击方与被击方各冻结该数量的<b>后续</b>逻辑帧；0 = 不产生停顿。</param>
    /// <param name="hitstopByOutcome">可选的近身命中与防御停顿，覆盖上述对称默认值。</param>
    /// <param name="contactOnEdge">近身攻击是否把边缘相接计为接触；默认要求正面积重叠。</param>
    /// <param name="counterDamage">可选的近身反击伤害，目标处于起手或生效阶段时使用。</param>
    /// <exception cref="ArgumentOutOfRangeException">半宽/半高 ≤ 0、帧号 &lt; 0、
    /// 伤害 &lt; 0 或硬直帧数 &lt; 1，或击退/击飞参数越界。</exception>
    /// <exception cref="ArgumentException">lastActiveFrame &lt; firstActiveFrame，
    /// 或击退/击飞参数组合不自洽。</exception>
    public AttackDefinition(
        FixedPoint offsetForward,
        FixedPoint offsetUp,
        FixedPoint halfWidth,
        FixedPoint halfHeight,
        int firstActiveFrame = 0,
        int lastActiveFrame = int.MaxValue,
        AttackHeight height = AttackHeight.Mid,
        int damage = 0,
        int hitstunFrames = 1,
        int blockstunFrames = 1,
        FixedPoint? groundKnockback = null,
        FixedPoint? groundKnockbackFriction = null,
        FixedPoint? blockKnockback = null,
        FixedPoint launchVelocityX = default,
        FixedPoint launchVelocityY = default,
        int knockdownFrames = 0,
        int wakeupFrames = 0,
        int hitstopFrames = 0,
        HitstopByOutcome? hitstopByOutcome = null,
        bool contactOnEdge = false,
        int? counterDamage = null,
        int contactGroup = 0,
        int? damageAfterPriorContact = null,
        DynamicAttackDamage? dynamicDamage = null,
        bool lightGroundReaction = false,
        GroundHitReaction groundHitReaction = GroundHitReaction.Standard,
        FixedPoint? launchGravity = null,
        LaunchReactionProfile? launchReaction = null,
        bool rejectsLyingTargets = false,
        bool rejectsFallingTargets = false,
        bool retainsGroundGuardOnFollowup = false,
        bool groundGuardOnly = false,
        bool respectsAirFollowupRestriction = false,
        bool launchOnAirborneOnly = false,
        int guardDamage = 0,
        DynamicAttackDamage? dynamicGuardDamage = null,
        HitDefExecution? retainedHitDef = null,
        int getPowerHit = 0,
        int getPowerGuard = 0,
        int givePowerHit = 0,
        int givePowerGuard = 0,
        bool universalFollowUp = false,
        bool forceKnockdown = false,
        FixedPoint maxModeImpactSpeedBonus = default, FixedPoint? groundLaunchSpeedY = null,
        bool guardVelocityDefaultsToGround = false, FixedPoint? airLaunchVelocityX = null,
        int sourceHitDefId = 0, bool requiresVar9Clear = false)
    {
        if (sourceHitDefId < 0)
            throw new ArgumentOutOfRangeException(nameof(sourceHitDefId), sourceHitDefId,
                "Source HitDef ID cannot be negative.");
        if (requiresVar9Clear && (sourceHitDefId <= 0 || retainedHitDef is null))
            throw new ArgumentException(
                "requiresVar9Clear requires a positive sourceHitDefId and a retained HitDef controller.",
                nameof(requiresVar9Clear));
        if (halfWidth <= FixedPoint.Zero)
            throw new ArgumentOutOfRangeException(nameof(halfWidth), halfWidth, "攻击框半宽必须为正。");
        if (halfHeight <= FixedPoint.Zero)
            throw new ArgumentOutOfRangeException(nameof(halfHeight), halfHeight, "攻击框半高必须为正。");
        if (firstActiveFrame < 0)
            throw new ArgumentOutOfRangeException(nameof(firstActiveFrame), firstActiveFrame,
                "攻击生效首帧不能为负。");
        if (lastActiveFrame < firstActiveFrame)
            throw new ArgumentException(
                $"攻击生效帧范围非法（first={firstActiveFrame} > last={lastActiveFrame}）。", nameof(lastActiveFrame));
        if (damage < 0)
            throw new ArgumentOutOfRangeException(nameof(damage), damage, "伤害不能为负。");
        if (counterDamage < 0)
            throw new ArgumentOutOfRangeException(nameof(counterDamage), counterDamage, "反击伤害不能为负。");
        if (contactGroup is < 0 or > 31)
            throw new ArgumentOutOfRangeException(nameof(contactGroup), "接触组必须在 0..31 内。");
        if (damageAfterPriorContact < 0 || (damageAfterPriorContact.HasValue && contactGroup == 0))
            throw new ArgumentException("接触后的伤害必须非负且仅用于显式接触组。", nameof(damageAfterPriorContact));
        if (getPowerHit < 0 || getPowerGuard < 0 || givePowerHit < 0 || givePowerGuard < 0)
            throw new ArgumentOutOfRangeException(nameof(getPowerHit), "Power gain values must be nonnegative.");
        if (guardDamage < 0 || (guardDamage > 0 && dynamicGuardDamage is not null))
            throw new ArgumentOutOfRangeException(nameof(guardDamage), "Guard chip must be nonnegative and cannot be both fixed and dynamic.");
        if (dynamicDamage is not null && (damage != 0 || counterDamage.HasValue || damageAfterPriorContact.HasValue ||
            dynamicDamage.UseContactDivisor && contactGroup == 0))
            throw new ArgumentException("动态伤害不能与固定伤害混用，分段伤害必须配置接触组。", nameof(dynamicDamage));
        if (hitstunFrames < 1)
            throw new ArgumentOutOfRangeException(nameof(hitstunFrames), hitstunFrames,
                "命中硬直帧数必须 ≥ 1（命中必进入 Hitstun）。");
        if (blockstunFrames < 1)
            throw new ArgumentOutOfRangeException(nameof(blockstunFrames), blockstunFrames,
                "防御硬直帧数必须 ≥ 1（防御必进入 Blockstun）。");

        // 击退 / 击飞参数（阶段 07C，D92/D93）：全部非负，且组合自洽。
        FixedPoint knockback = groundKnockback ?? FixedPoint.Zero;
        FixedPoint friction = groundKnockbackFriction ?? FixedPoint.Zero;
        FixedPoint blockPush = blockKnockback ?? FixedPoint.Zero;
        // Source omission of guard.velocity is explicit opt-in: an authored blockKnockback
        // (including an explicit zero) keeps its own value and must not silently default.
        if (guardVelocityDefaultsToGround && blockKnockback.HasValue)
            throw new ArgumentException(
                "guardVelocityDefaultsToGround requires an omitted blockKnockback; use blockKnockback: 0 for an explicit zero.",
                nameof(guardVelocityDefaultsToGround));
        ValidateMagnitude(blockPush, nameof(blockKnockback), MaxKnockbackUnits);
        FixedPoint effectiveBlockPush = guardVelocityDefaultsToGround ? knockback : blockPush;

        ValidateMagnitude(knockback, nameof(groundKnockback), MaxKnockbackUnits);
        ValidateMagnitude(friction, nameof(groundKnockbackFriction), MaxKnockbackUnits);
        ValidateMagnitude(effectiveBlockPush, nameof(blockKnockback), MaxKnockbackUnits);
        ValidateMagnitude(launchVelocityX, nameof(launchVelocityX), MaxLaunchUnits);
        ValidateMagnitude(launchVelocityY, nameof(launchVelocityY), MaxLaunchUnits);

        // D95：摩擦是<b>地面击退通用</b>配置——命中击退（GroundKnockback）与
        // 防御击退（BlockKnockback）都会在结算时产生水平速度，两者任一为正就必须有正摩擦。
        // 只校验 GroundKnockback 会让「仅防御击退 + 零摩擦」通过构造，在对局中触发
        // FighterState.Validate 的「速度与摩擦必须同时为零或同时非零」而整帧失败。
        if ((knockback > FixedPoint.Zero || effectiveBlockPush > FixedPoint.Zero) && friction <= FixedPoint.Zero)
            throw new ArgumentException(
                "配置了地面击退或防御击退就必须配置正的击退摩擦，否则角色会无限滑行。",
                nameof(groundKnockbackFriction));
        if (knockdownFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(knockdownFrames), knockdownFrames, "倒地帧数不能为负。");
        if (wakeupFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(wakeupFrames), wakeupFrames, "起身帧数不能为负。");
        if (launchVelocityY > FixedPoint.Zero && knockdownFrames < 1)
            throw new ArgumentException(
                "击飞必须配置倒地帧数（≥ 1）：落地后不允许直接恢复站立。", nameof(knockdownFrames));
        if (hitstopFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(hitstopFrames), hitstopFrames,
                "命中停顿帧数不能为负。");
        if (hitstopFrames > MaxHitstopFrames)
            throw new ArgumentOutOfRangeException(nameof(hitstopFrames), hitstopFrames,
                $"命中停顿帧数超过上限 {MaxHitstopFrames}（防止配置错误导致长时间冻结）。");

        if (!Enum.IsDefined(groundHitReaction) ||
            (lightGroundReaction && groundHitReaction is not (GroundHitReaction.Standard or GroundHitReaction.Light)))
            throw new ArgumentException("地面受击反应配置非法或冲突。", nameof(groundHitReaction));
        if (launchGravity is { } gravity && (launchVelocityY <= FixedPoint.Zero || gravity <= FixedPoint.Zero ||
            gravity > FixedPoint.FromInt(MovementDefinition.MaxGravityUnits)))
            throw new ArgumentException("受击重力需要有效的击飞速度和重力。", nameof(launchGravity));
        if (launchReaction is not null && launchGravity is null)
            throw new ArgumentException("击飞反应需要受击重力。", nameof(launchReaction));
        if (launchOnAirborneOnly && launchVelocityY <= FixedPoint.Zero)
            throw new ArgumentException("Airborne-only launch requires launch velocity.", nameof(launchOnAirborneOnly));
        GroundReaction = lightGroundReaction ? GroundHitReaction.Light : groundHitReaction;
        OffsetForward = offsetForward;
        OffsetUp = offsetUp;
        HalfWidth = halfWidth;
        HalfHeight = halfHeight;
        FirstActiveFrame = firstActiveFrame;
        LastActiveFrame = lastActiveFrame;
        Height = height;
        Damage = damage;
        HitstunFrames = hitstunFrames;
        BlockstunFrames = blockstunFrames;
        GroundKnockback = knockback;
        GroundKnockbackFriction = friction;
        BlockKnockback = blockPush;
        GuardVelocityDefaultsToGround = guardVelocityDefaultsToGround;
        EffectiveBlockKnockback = effectiveBlockPush;
        // Source HitDef may increase each nonzero impact velocity while the attacker is in MAX.
        ValidateMagnitude(maxModeImpactSpeedBonus, nameof(maxModeImpactSpeedBonus), MaxLaunchUnits);
        if (maxModeImpactSpeedBonus != FixedPoint.Zero)
        {
            if (effectiveBlockPush != FixedPoint.Zero) ValidateMagnitude(effectiveBlockPush + maxModeImpactSpeedBonus, nameof(blockPush), MaxKnockbackUnits);
            if (launchVelocityX != FixedPoint.Zero) ValidateMagnitude(launchVelocityX + maxModeImpactSpeedBonus, nameof(launchVelocityX), MaxLaunchUnits);
            if (launchVelocityY != FixedPoint.Zero) ValidateMagnitude(launchVelocityY + maxModeImpactSpeedBonus, nameof(launchVelocityY), MaxLaunchUnits);
        }
        MaxModeImpactSpeedBonus = maxModeImpactSpeedBonus;
        if (groundLaunchSpeedY is { } groundLift)
        {
            if (launchOnAirborneOnly || launchVelocityY <= FixedPoint.Zero || groundLift <= FixedPoint.Zero)
                throw new ArgumentException("Ground launch override requires a move that launches both postures.");
            ValidateMagnitude(groundLift + maxModeImpactSpeedBonus, nameof(groundLaunchSpeedY), MaxLaunchUnits);
        }
        if (launchReaction?.DiveSlam is not null && !launchOnAirborneOnly)
            throw new ArgumentException("The dive slam must not be applied to grounded targets.");
        if (launchReaction?.GroundSlam is not null)
        {
            if (!forceKnockdown)
                throw new ArgumentException("Ground slam requires forceKnockdown (source fall.recover=0).",
                    nameof(forceKnockdown));
            if (launchOnAirborneOnly)
                throw new ArgumentException("Ground slam applies to grounded and airborne targets.",
                    nameof(launchOnAirborneOnly));
            if (launchVelocityY <= FixedPoint.Zero)
                throw new ArgumentException("Ground slam requires a downward launch magnitude.",
                    nameof(launchVelocityY));
        }
        if (launchReaction?.AirCombo == true)
        {
            if (!forceKnockdown || launchOnAirborneOnly || launchVelocityX == FixedPoint.Zero)
                throw new ArgumentException("Air combo (231/232) requires forceKnockdown for both postures and a nonzero launchVelocityX direction carrier.",
                    nameof(launchReaction));
        }
        if (airLaunchVelocityX is { } airX)
        {
            // Signed magnitude: the sign carries the source air.velocity direction, so bound |x|.
            ValidateSignedMagnitude(airX, nameof(airLaunchVelocityX), MaxLaunchUnits);
            // The MAX bonus enlarges the source magnitude without reversing the signed direction;
            // validate the boosted magnitude (|x| + bonus), not the signed sum.
            if (maxModeImpactSpeedBonus != FixedPoint.Zero &&
                (airX < FixedPoint.Zero ? -airX : airX) + maxModeImpactSpeedBonus > FixedPoint.FromInt(MaxLaunchUnits))
                throw new ArgumentOutOfRangeException(nameof(airLaunchVelocityX), airX,
                    $"带符号速度叠加 MAX 加成后的绝对值超过每帧上限 {MaxLaunchUnits}：{airX} + {maxModeImpactSpeedBonus}。");
        }
        GroundLaunchSpeedY = groundLaunchSpeedY;
        LaunchVelocityX = launchVelocityX;
        LaunchVelocityY = launchVelocityY;
        AirLaunchVelocityX = airLaunchVelocityX;
        LaunchGravity = launchGravity;
        LaunchReaction = launchReaction;
        LaunchOnAirborneOnly = launchOnAirborneOnly;
        RejectsLyingTargets = rejectsLyingTargets;
        RejectsFallingTargets = rejectsFallingTargets;
        RetainsGroundGuardOnFollowup = retainsGroundGuardOnFollowup;
        GroundGuardOnly = groundGuardOnly;
        RespectsAirFollowupRestriction = respectsAirFollowupRestriction;
        KnockdownFrames = knockdownFrames;
        WakeupFrames = wakeupFrames;
        HitstopFrames = hitstopFrames;
        HitstopByOutcome = hitstopByOutcome;
        ContactOnEdge = contactOnEdge;
        CounterDamage = counterDamage;
        ContactGroup = contactGroup;
        DamageAfterPriorContact = damageAfterPriorContact;
        DynamicDamage = dynamicDamage;
        GuardDamage = guardDamage;
        DynamicGuardDamage = dynamicGuardDamage;
        RetainedHitDef = retainedHitDef;
        GetPowerHit = getPowerHit;
        GetPowerGuard = getPowerGuard;
        GivePowerHit = givePowerHit;
        GivePowerGuard = givePowerGuard;
        UniversalFollowUp = universalFollowUp;
        ForceKnockdown = forceKnockdown;
        SourceHitDefId = sourceHitDefId;
        RequiresVar9Clear = requiresVar9Clear;
    }

    /// <summary>攻击框中心沿面向的前向偏移（世界单位；朝向镜像在查询时按权威 Facing 施加）。</summary>
    public FixedPoint OffsetForward { get; }
    public GroundHitReaction GroundReaction { get; }
    public FixedPoint? LaunchGravity { get; }
    public LaunchReactionProfile? LaunchReaction { get; }
    public bool LaunchOnAirborneOnly { get; }
    public bool RejectsLyingTargets { get; }
    public bool RejectsFallingTargets { get; }
    public bool RetainsGroundGuardOnFollowup { get; }
    public bool GroundGuardOnly { get; }
    public FixedPoint MaxModeImpactSpeedBonus { get; }
    public FixedPoint? GroundLaunchSpeedY { get; }
    public bool RespectsAirFollowupRestriction { get; }
    /// <summary>Source HitDef ID used by NumTarget(...) variable conditions (0 = unspecified).</summary>
    public int SourceHitDefId { get; }
    /// <summary>
    /// Source HitDef trigger = !var(9). Evaluated at HitDef controller execution/latching
    /// (AdvanceHitDefPayloads), never as a per-frame target filter on installed payloads.
    /// </summary>
    public bool RequiresVar9Clear { get; }

    /// <summary>攻击框中心相对脚底锚点的向上偏移（世界单位）。</summary>
    public FixedPoint OffsetUp { get; }

    /// <summary>攻击框半宽（世界单位，&gt; 0）。</summary>
    public FixedPoint HalfWidth { get; }

    /// <summary>攻击框半高（世界单位，&gt; 0）。</summary>
    public FixedPoint HalfHeight { get; }

    /// <summary>Active 阶段内首个生效帧（0 起始，含）。</summary>
    public int FirstActiveFrame { get; }

    /// <summary>Active 阶段内末个生效帧（含）。</summary>
    public int LastActiveFrame { get; }

    /// <summary>攻击高度类别（06B 防御表使用）。</summary>
    public AttackHeight Height { get; }

    /// <summary>基础伤害（非负整数体力值；命中时 Health = max(0, Health − Damage)）。</summary>
    public int Damage { get; }

    /// <summary>命中硬直帧数（≥ 1）。</summary>
    public int HitstunFrames { get; }

    /// <summary>防御硬直帧数（≥ 1）。</summary>
    public int BlockstunFrames { get; }

    /// <summary>地面命中击退初速（世界单位/帧，≥ 0；方向 = 远离攻击者）。0 = 不击退。</summary>
    public FixedPoint GroundKnockback { get; }

    /// <summary>地面击退<b>通用</b>摩擦（世界单位/帧²，向 0 衰减）：命中击退与防御击退共用；
    /// 配置了任一地面击退（命中或防御）时必须为正（D95）。</summary>
    public FixedPoint GroundKnockbackFriction { get; }

    /// <summary>被防御时的击退初速（≥ 0；默认 0）。</summary>
    public FixedPoint BlockKnockback { get; }
    /// <summary>Source HitDef omitted guard.velocity; Ikemen defaults its x to ground.velocity.x.</summary>
    public bool GuardVelocityDefaultsToGround { get; }
    public FixedPoint EffectiveBlockKnockback { get; }

    /// <summary>击飞水平初速（≥ 0；方向 = 远离攻击者）。</summary>
    public FixedPoint LaunchVelocityX { get; }

    /// <summary>Optional airborne-only horizontal launch override (signed away-from-attacker magnitude).</summary>
    public FixedPoint? AirLaunchVelocityX { get; }

    /// <summary>击飞垂直初速（≥ 0）；&gt; 0 表示这一击会击飞。</summary>
    public FixedPoint LaunchVelocityY { get; }

    /// <summary>落地后的倒地帧数（击飞时必须 ≥ 1）。</summary>
    public int KnockdownFrames { get; }

    /// <summary>倒地后的起身帧数（0 = 直接从倒地回到待机）。</summary>
    public int WakeupFrames { get; }

    /// <summary>
    /// 命中停顿帧数（阶段 08A，D96）：命中或成功防御后，攻击方与被击方各冻结
    /// 该数量的<b>后续</b>逻辑帧（命中当帧照常完成结算）。0 = 不产生停顿。
    /// </summary>
    public int HitstopFrames { get; }

    public HitstopByOutcome? HitstopByOutcome { get; }

    public bool ContactOnEdge { get; }

    public int? CounterDamage { get; }
    /// <summary>同一招式中共享结算资格的判定框组；0 表示整招一次结算。</summary>
    public int ContactGroup { get; }
    public int? DamageAfterPriorContact { get; }
    public DynamicAttackDamage? DynamicDamage { get; }
    public int GuardDamage { get; }
    public DynamicAttackDamage? DynamicGuardDamage { get; }
    public HitDefExecution? RetainedHitDef { get; }

    /// <summary>Original HitDef getpower / givepower (attacker / defender) per outcome.</summary>
    public int GetPowerHit { get; }
    public int GetPowerGuard { get; }
    public int GivePowerHit { get; }
    public int GivePowerGuard { get; }

    /// <summary>Can catch air recovery in production fights; not a ground recovery or invulnerability bypass.</summary>
    public bool UniversalFollowUp { get; }

    /// <summary>Keeps this hit's authored knockdown but suppresses the airborne-to-ground AB recovery.</summary>
    public bool ForceKnockdown { get; }

    public HitstopPair ResolveMeleeHitstop(bool blocked) => HitstopByOutcome is { } outcome
        ? (blocked ? outcome.Block : outcome.Hit)
        : new HitstopPair(HitstopFrames, HitstopFrames);

    /// <summary>这一击是否配置了击飞（垂直初速 &gt; 0）。</summary>
    public bool Launches => LaunchVelocityY > FixedPoint.Zero;
    public bool LaunchesAgainst(bool airborne) => Launches && (!LaunchOnAirborneOnly || airborne);

    /// <summary>
    /// Applies the source MAX-mode impact bonus to the <b>magnitude</b> of a velocity:
    /// positive speeds grow upward, negative signed speeds grow downward (never toward zero).
    /// Zero stays zero; the bonus is ignored outside MAX mode.
    /// </summary>
    public static FixedPoint ApplyImpactBonus(FixedPoint speed, FixedPoint bonus, bool maxModeActive) =>
        !maxModeActive || bonus == FixedPoint.Zero || speed == FixedPoint.Zero
            ? speed
            : speed > FixedPoint.Zero ? speed + bonus : speed - bonus;

    /// <summary>单帧击退/摩擦配置上限（健全性边界）。</summary>
    public const int MaxKnockbackUnits = 32;

    /// <summary>单帧击飞初速上限（健全性边界）。</summary>
    public const int MaxLaunchUnits = 64;

    /// <summary>命中停顿帧数上限（健全性边界：1 秒）。原版 3150 的 pausetime 44,46 需要超过 30。</summary>
    public const int MaxHitstopFrames = 60;

    private static void ValidateMagnitude(FixedPoint value, string paramName, int maxUnits)
    {
        if (value < FixedPoint.Zero)
            throw new ArgumentOutOfRangeException(paramName, value,
                "击退/击飞数值必须是非负的<b>大小</b>；方向由命中时双方的权威相对位置决定。");
        if (value > FixedPoint.FromInt(maxUnits))
            throw new ArgumentOutOfRangeException(paramName, value,
                $"击退/击飞数值超过每帧上限 {maxUnits}：{value}。");
    }

    private static void ValidateSignedMagnitude(FixedPoint value, string paramName, int maxUnits)
    {
        FixedPoint limit = FixedPoint.FromInt(maxUnits);
        if (value < -limit || value > limit)
            throw new ArgumentOutOfRangeException(paramName, value,
                $"带符号速度的绝对值超过每帧上限 {maxUnits}：{value}。");
    }
}
