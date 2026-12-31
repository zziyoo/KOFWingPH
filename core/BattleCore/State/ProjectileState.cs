using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>The last responding move, independent of the fighter's current action.
/// Its non-overlapping window identifies the policy a restored roster must supply.</summary>
public readonly record struct ProjectileReflectionSource(string MoveId, int FirstFrame, Facing ResponderFacing, Facing IncomingFacing);

/// <summary>
/// 一个<b>飞行道具实体</b>（阶段 08D，D99）。它是 <see cref="BattleState"/> 的一部分，
/// 与角色一样是权威数据：位置、速度、剩余寿命全部使用定点数与逻辑帧，
/// Godot 只读、<b>不得</b>自行模拟。
///
/// <para><b>身份</b>：<see cref="ProjectileId"/> 由 <see cref="BattleState.NextProjectileId"/> 单调分配
/// （随快照携带、溢出显式失败），不使用 GUID / 时钟 / 随机数 / Godot Node ID；
/// 同一快照重放必得同一串 ID。发射者进入收招、被击中、被投中都不会删除已有实体——
/// 实体只认自己的 <see cref="SourceMoveId"/> 与寿命，不依赖发射者当前的动作。</para>
///
/// <para><b>锁存伤害</b>：原版 Projectile 控制器在生成时求值 damage 表达式；
/// <see cref="DynamicDamagePayload"/> 保存该载荷，接触时只应用攻击/防御/受击倍率，
/// 不再读取命中帧的随机状态。</para>
/// </summary>
public readonly record struct ProjectileState(
    int ProjectileId,
    int OwnerFighterId,
    string TypeId,
    string SourceMoveId,
    FixedPoint PositionX,
    FixedPoint PositionY,
    FixedPoint VelocityX,
    FixedPoint VelocityY,
    int RemainingLifetime,
    Facing? SpawnFacing = null,
    bool HasContact = false,
    bool Reversed = false,
    int EntityHitstopRemainingFrames = 0,
    long? DynamicDamagePayload = null,
    bool DynamicCounterHit = false,
    int? DefinitionOwnerFighterId = null,
    int? RemainingClashHits = null,
    int ReflectionCount = 0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsHelperReturn { get; init; }

    /// <summary>Only the latest Reflect window's non-unit hit multiplier, in millionths.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ReflectionDamageUnits { get; init; }

    /// <summary>Optional replacement for the hit amount before ordinary roster scaling. Zero is intentional.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ReflectionFixedDamage { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ProjectileReflectionSource? ReflectedBy { get; init; }

    /// <summary>Fractional entity rules need the pre-scale sample to preserve HitDef rounding.
    /// Absent on spawn latches and older snapshots, whose payload already includes BaseScale.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsUnscaledEntitySample { get; init; }

    internal bool HasReflectionPolicy =>
        ReflectionDamageUnits.HasValue || ReflectionFixedDamage.HasValue || ReflectedBy.HasValue || IsUnscaledEntitySample;

    /// <summary>Resource and combat definition origin stays fixed when hit ownership changes.</summary>
    public int DefinitionOwner => DefinitionOwnerFighterId ?? OwnerFighterId;
    /// <summary>校验基本不变式（非法实体不允许进入快照）。</summary>
    public void Validate()
    {
        if (HasReflectionPolicy && (IsHelperReturn || ReflectionCount == 0 ||
            (DefinitionOwner == OwnerFighterId) != (ReflectionCount % 2 == 0)))
            throw new InvalidOperationException("Invalid reflected projectile ownership.");
        if (ReflectionFixedDamage is < 0 || ReflectionFixedDamage.HasValue &&
            (ReflectionDamageUnits.HasValue || !ReflectedBy.HasValue))
            throw new InvalidOperationException("Invalid fixed projectile damage.");
        if (ReflectedBy is { } source && (string.IsNullOrWhiteSpace(source.MoveId) || source.FirstFrame < 0 ||
            source.ResponderFacing is not (Facing.Left or Facing.Right) ||
            source.IncomingFacing is not (Facing.Left or Facing.Right) || SpawnFacing is null ||
            VelocityX != FixedPoint.Zero && (VelocityX > FixedPoint.Zero) != (SpawnFacing == Facing.Right)))
            throw new InvalidOperationException("Invalid reflection source or direction.");
        if (IsUnscaledEntitySample && (SpawnFacing is null || DynamicDamagePayload is null or > 1_000_000))
            throw new InvalidOperationException("Invalid unscaled projectile damage sample.");
        if (ReflectionDamageUnits is { } scale && (scale == Combat.FighterDefinition.MultiplierScale ||
            !Combat.FighterDefinition.IsValidDamageMultiplier(scale / (decimal)Combat.FighterDefinition.MultiplierScale)))
            throw new InvalidOperationException("Invalid reflected damage multiplier.");
        if (IsHelperReturn && (DefinitionOwnerFighterId != OwnerFighterId || ReflectionCount != 1 ||
            SpawnFacing is null || Reversed || HasContact || EntityHitstopRemainingFrames != 0 ||
            RemainingClashHits is not null || VelocityY != FixedPoint.Zero ||
            (SpawnFacing == Facing.Right ? VelocityX <= FixedPoint.Zero : VelocityX >= FixedPoint.Zero)))
            throw new InvalidOperationException("Invalid helper return identity or flight.");
        if (ProjectileId < 1)
            throw new InvalidOperationException($"投掷物 ID 必须 ≥ 1，收到 {ProjectileId}。");
        if (OwnerFighterId is < 0 or > 1)
            throw new InvalidOperationException(
                $"投掷物 {ProjectileId} 的发射者 ID 非法：{OwnerFighterId}（只支持 0/1）。");
        if (DefinitionOwnerFighterId is < 0 or > 1 || RemainingClashHits is < 1 or > 64 ||
            ReflectionCount is < 0 or > 1200 || ReflectionCount > 0 && DefinitionOwnerFighterId is null)
            throw new InvalidOperationException("Invalid projectile interaction state.");
        if (string.IsNullOrWhiteSpace(TypeId))
            throw new InvalidOperationException($"投掷物 {ProjectileId} 缺少类型 ID。");
        if (string.IsNullOrWhiteSpace(SourceMoveId))
            throw new InvalidOperationException($"投掷物 {ProjectileId} 缺少来源招式 ID。");
        if (RemainingLifetime < 1)
            throw new InvalidOperationException(
                $"投掷物 {ProjectileId} 的剩余寿命为 {RemainingLifetime}（存活实体必须 ≥ 1，寿命归零应被移除）。");
        if (EntityHitstopRemainingFrames < 0 || (Reversed && SpawnFacing is null))
            throw new InvalidOperationException($"投掷物 {ProjectileId} 的反制或实体 HitPause 状态非法。");
        if (DynamicDamagePayload is < 0 || (DynamicCounterHit && DynamicDamagePayload is null))
            throw new InvalidOperationException($"投掷物 {ProjectileId} 的锁存伤害状态非法。");
        if ((SpawnFacing is { } facing && facing is not (Facing.Left or Facing.Right)) ||
            (HasContact && SpawnFacing is null))
            throw new InvalidOperationException($"投掷物 {ProjectileId} 的实体朝向或接触历史非法。");
    }
}
