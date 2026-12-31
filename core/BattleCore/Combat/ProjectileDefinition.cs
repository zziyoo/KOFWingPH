using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// 一条<b>飞行道具定义</b>（阶段 08D，D99）：挂在 <see cref="MoveDefinition.Projectiles"/> 上，
/// 由招式的 Active 阶段在指定帧生成一个<b>权威实体</b>（不是附着在角色身上的判定框）。
///
/// <para><b>命中载荷复用 <see cref="AttackDefinition"/></b>（避免第二套伤害/硬直/击退规则）：</para>
/// <list type="bullet">
/// <item><c>OffsetForward</c> / <c>OffsetUp</c> → 出生点相对发射者脚底锚点的偏移（按朝向镜像）；</item>
/// <item><c>HalfWidth</c> / <c>HalfHeight</c> → 投掷物自身的碰撞盒半尺寸；</item>
/// <item><c>Height</c> → 防御高度表（High/Low/Mid，与近战同一张表 D77）；</item>
/// <item><c>Damage</c> / <c>HitstunFrames</c> / <c>BlockstunFrames</c> / 击退 / 击飞 / <c>HitstopFrames</c>
///       → 命中结算载荷（与近战完全同源）；</item>
/// <item><c>FirstActiveFrame</c> / <c>LastActiveFrame</c> <b>不适用</b>：投掷物在存活期间恒为生效。</item>
/// </list>
///
/// <para><b>生成时机</b>：发射者在该招式的 Active 阶段、经过帧 == <see cref="SpawnAtActiveFrame"/> 的那一帧
/// 生成实体。普通投掷物从下一帧移动与命中；配置 <see cref="Timeline"/> 的实体从生成帧移动，
/// 并按实体年龄选择判定。</para>
/// </summary>
public sealed class ProjectileDefinition
{
    /// <param name="projectileTypeId">投掷物类型 ID（同一招式内唯一；也写进事件 MoveId）。</param>
    /// <param name="hit">命中载荷 + 出生偏移 + 碰撞盒尺寸（见类型说明）。</param>
    /// <param name="speedX">沿发射者朝向的水平速度（世界单位/帧，≥ 0；0 = 定点 Helper，朝向在生成时镜像）。</param>
    /// <param name="speedY">垂直速度（世界单位/帧，默认 0 = 水平飞行）。</param>
    /// <param name="lifetimeFrames">存活帧数（≥ 1；每帧 −1，归零即消失）。</param>
    /// <param name="maxAlive">同一发射者、同一类型同时存在的上限（≥ 1）。</param>
    /// <param name="spawnAtActiveFrame">在 Active 阶段的哪一经过帧生成（0 起始，≥ 0）。</param>
    /// <exception cref="ArgumentException">ID 为空 / 出生帧为负。</exception>
    /// <exception cref="ArgumentOutOfRangeException">速度、存活、上限越界。</exception>
    public ProjectileDefinition(
        string projectileTypeId,
        AttackDefinition hit,
        FixedPoint speedX,
        FixedPoint speedY = default,
        int lifetimeFrames = 120,
        int maxAlive = 1,
        int spawnAtActiveFrame = 0,
        ProjectileTimeline? timeline = null,
        FixedPoint? edgeBound = null,
        ProjectileInteractionProfile? interaction = null,
        ReflectionHelperProfile? reflectionHelper = null,
        IReadOnlyList<int>? additionalSpawnFrames = null)
    {
        ArgumentNullException.ThrowIfNull(hit);
        if (hit.HitPriority.HasValue)
            throw new ArgumentException("Static Hit priority is only supported for root melee strikes.", nameof(hit));

        if (string.IsNullOrWhiteSpace(projectileTypeId))
            throw new ArgumentException("投掷物类型 ID 不能为空。", nameof(projectileTypeId));
        if (hit.HitstopByOutcome is not null)
            throw new ArgumentException("投掷物使用 hitstopFrames；hitstopByOutcome 仅用于近身攻击。", nameof(hit));
        if (hit.ContactOnEdge)
            throw new ArgumentException("contactOnEdge 仅用于近身攻击。", nameof(hit));
        if (hit.CounterDamage is not null)
            throw new ArgumentException("counterDamage 仅用于近身攻击。", nameof(hit));
        if (hit.ContactGroup != 0)
            throw new ArgumentException("contactGroup 仅用于近身攻击。", nameof(hit));
        if (hit.DynamicDamage is not null)
            throw new ArgumentException("dynamicDamage 仅用于近身攻击。", nameof(hit));
        // E3：原版 State 3020 是固定在发射者前方升起的 Helper（无水平/垂直速度）。
        // 0 = 定点实体；负值仍拒绝。
        if (speedX < FixedPoint.Zero)
            throw new ArgumentOutOfRangeException(nameof(speedX), speedX,
                "投掷物水平速度不能为负（0 = 定点实体，方向由发射者朝向决定）。");
        if (speedX > FixedPoint.FromInt(MaxSpeedUnits))
            throw new ArgumentOutOfRangeException(nameof(speedX), speedX,
                $"投掷物水平速度超过上限 {MaxSpeedUnits} 世界单位/帧。");
        if (speedY < -FixedPoint.FromInt(MaxSpeedUnits) || speedY > FixedPoint.FromInt(MaxSpeedUnits))
            throw new ArgumentOutOfRangeException(nameof(speedY), speedY,
                $"投掷物垂直速度超出 ±{MaxSpeedUnits} 世界单位/帧。");
        if (lifetimeFrames < 1)
            throw new ArgumentOutOfRangeException(nameof(lifetimeFrames), lifetimeFrames,
                "投掷物存活帧数必须 ≥ 1。");
        if (lifetimeFrames > MaxLifetimeFrames)
            throw new ArgumentOutOfRangeException(nameof(lifetimeFrames), lifetimeFrames,
                $"投掷物存活帧数超过上限 {MaxLifetimeFrames}。");
        if (maxAlive < 1)
            throw new ArgumentOutOfRangeException(nameof(maxAlive), maxAlive,
                "同类型同时存在数量上限必须 ≥ 1。");
        if (maxAlive > MaxAlivePerType)
            throw new ArgumentOutOfRangeException(nameof(maxAlive), maxAlive,
                $"同类型同时存在数量上限超过 {MaxAlivePerType}。");
        if (spawnAtActiveFrame < 0)
            throw new ArgumentOutOfRangeException(nameof(spawnAtActiveFrame), spawnAtActiveFrame,
                "投掷物出生帧不能为负。");
        if (additionalSpawnFrames is not null)
        {
            if (additionalSpawnFrames.Count == 0 || reflectionHelper != null)
                throw new ArgumentException("Only ordinary projectile definitions can have extra birth slots.", nameof(additionalSpawnFrames));
            var copy = additionalSpawnFrames.ToArray();
            int last = spawnAtActiveFrame;
            foreach (int frame in copy)
            {
                if (frame <= last)
                    throw new ArgumentException("Additional birth slots must follow the first in strictly increasing order.", nameof(additionalSpawnFrames));
                last = frame;
            }
            AdditionalSpawnFrames = Array.AsReadOnly(copy);
        }
        if (interaction?.ClashSpans?[^1].LastFrame >= lifetimeFrames ||
            interaction?.ReflectionSpans?[^1].LastFrame >= lifetimeFrames)
            throw new ArgumentException("Projectile interaction spans must fit the lifetime.", nameof(interaction));
        if (interaction?.ClashSpans != null && timeline?.HitSpans.Any(span => span.ClashHitbox != null) == true)
            throw new ArgumentException("Choose either clashSpans or the per-hit clashHitbox.", nameof(interaction));

        if (timeline is not null && (timeline.MovementFrames > lifetimeFrames ||
            timeline.HitSpans[^1].LastFrame >= lifetimeFrames || timeline.GuardThreatFrames > lifetimeFrames))
            throw new ArgumentException("Entity movement, hit spans and guard threat must fit its lifetime.", nameof(timeline));
        if (edgeBound is { } bound && (bound < FixedPoint.Zero || bound > FixedPoint.FromInt(MaxEdgeBoundUnits)))
            throw new ArgumentOutOfRangeException(nameof(edgeBound), bound,
                $"Entity edge bound must be within 0..{MaxEdgeBoundUnits} world units.");

        ProjectileTypeId = projectileTypeId;
        Hit = hit;
        SpeedX = speedX;
        SpeedY = speedY;
        LifetimeFrames = lifetimeFrames;
        MaxAlive = maxAlive;
        SpawnAtActiveFrame = spawnAtActiveFrame;
        Timeline = timeline;
        EdgeBound = edgeBound;
        Interaction = interaction;
        ReflectionHelper = reflectionHelper;
        if (reflectionHelper is not null)
        {
            // This is a replacement shot with one uninterrupted flight, never a generic reflector.
            if (speedX <= FixedPoint.Zero || speedY != FixedPoint.Zero || maxAlive != 1 ||
                timeline?.GuardThreatFrames is not null ||
                interaction is not { Reflectable: false, DestructibleByStrikes: false,
                    ClashesWithProjectiles: false, Priority: 0, ClashHits: 1, FreezeDuringSuperPause: true, ClashHitbox: null } ||
                timeline is not { RemoveAfterFirstContact: true, ContactOnSpawnFrame: false,
                    ProjectileClash: false, RequestPauseOnHit: false, HitSpans.Count: 1,
                    RespectsAirFollowupRestriction: false } ||
                timeline.MovementFrames != lifetimeFrames ||
                timeline.HitSpans[0] is not { FirstFrame: 1, RequiresTargetAheadOfOwner: false,
                    ClashHitbox: null } span || span.LastFrame != lifetimeFrames - 1 ||
                span.DynamicDamage is not null && !timeline.LatchesDynamicDamageAtSpawn)
                throw new ArgumentException("Reflection requires a single, horizontal, non-interacting return shot.", nameof(reflectionHelper));
        }
    }

    /// <summary>投掷物类型 ID（同一招式内唯一；事件 MoveId 用它）。</summary>
    public string ProjectileTypeId { get; }

    /// <summary>命中载荷（伤害/硬直/防御高度/击退/击飞/停顿）+ 出生偏移 + 碰撞盒尺寸。</summary>
    public AttackDefinition Hit { get; }

    /// <summary>沿发射者朝向的水平速度（世界单位/帧，≥ 0；0 = 定点 Helper）。</summary>
    public FixedPoint SpeedX { get; }

    /// <summary>垂直速度（世界单位/帧）。</summary>
    public FixedPoint SpeedY { get; }

    /// <summary>存活帧数（≥ 1）。</summary>
    public int LifetimeFrames { get; }

    /// <summary>同一发射者、同一类型同时存在的上限。</summary>
    public int MaxAlive { get; }

    /// <summary>在 Active 阶段的哪一经过帧生成（0 起始）。</summary>
    public int SpawnAtActiveFrame { get; }

    /// <summary>Further independent births of this definition in the same move instance.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? AdditionalSpawnFrames { get; }

    public ProjectileTimeline? Timeline { get; }

    /// <summary>
    /// Optional world-unit padding beyond the stage bounds at which a timeline entity is removed.
    /// Native Projectile uses `edgebound` (40) beyond the camera/stage bound; null keeps the
    /// legacy lifetime-only behaviour used by the frozen State-1020 helper.
    /// </summary>
    public FixedPoint? EdgeBound { get; }

    public ProjectileInteractionProfile? Interaction { get; }

    internal bool HasInteractionHitDefAtBirth => Interaction != null && Timeline?.ContactOnSpawnFrame == true;
    internal bool ParticipatesAtBirth => HasInteractionHitDefAtBirth || Interaction?.InteractsAtBirth == true;

    internal bool NeedsFlightFacing => Timeline != null || Interaction is { HasLocalBoxes: true } or { Reflectable: true };
    internal bool ReportsProjectileId => ReflectionHelper != null || Interaction != null || AdditionalSpawnFrames != null;

    /// <summary>When set, the spawn slot creates a sensor. Only its first contact fires this definition.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ReflectionHelperProfile? ReflectionHelper { get; }

    /// <summary>单帧速度上限（健全性边界）。</summary>
    public const int MaxSpeedUnits = 64;

    /// <summary>实体边缘补偿上限（世界单位）。</summary>
    public const int MaxEdgeBoundUnits = 160;

    /// <summary>存活帧数上限（20 秒）。</summary>
    public const int MaxLifetimeFrames = 1200;

    /// <summary>同类型同时存在数量上限。</summary>
    public const int MaxAlivePerType = 8;
}
