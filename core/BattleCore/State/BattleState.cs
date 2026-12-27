using NewKOF.BattleCore.Combat;
namespace NewKOF.BattleCore.State;

/// <summary>
/// 权威战斗状态快照。**不可变**：所有字段为 readonly，构造后不得修改。
///
/// 所有权规则（阶段 01 已确定）：
/// - <see cref="BattleState"/> 由 <c>BattleSimulation</c> 唯一创建与持有。
/// - <c>Step()</c> 永不修改传入的状态，而是返回一个全新的实例。
/// - 表现层（Godot）只读，不得写回。
/// - 后续阶段的快照/回滚/重放直接依赖这一约定。
/// </summary>
public sealed record BattleState
{
    public const int CurrentStateVersion = 32;
    // Keep ordinary E4 saves on 32. Q2 already uses 33..42 for unrelated domains.
    public const int StrikeSequenceVersion = 43;
    private const int ReflectionStateVersion = 32;
    private const int ReversalStateVersion = 16;
    private const int ThrowLockStateVersion = 20;
    private const int MaxModeStateVersion = 22;
    private const int SuperPauseStateVersion = 23;
    private const int Var9StateVersion = 30;
    private const int BlockShakeEntryStateVersion = 31;
    private const int AirComboPauseStateVersion = 31;
    /// <summary>终局演出权威状态加入快照的版本（MVP-E5-r8）。</summary>
    public const int RoundOutroStateVersion = 24;
    /// <summary>下一个待模拟的逻辑帧号。初始为 0。</summary>
    public int Frame { get; }

    public PendingThrow? PendingThrow { get; }

    /// <summary>Committed data-driven throw timeline; null when no throw is in progress.</summary>
    public ThrowLock? ThrowLock { get; }

    public ScriptedPauseState ScriptedPause { get; }

    /// <summary>权威 SuperPause（E2）：发起席、剩余冻结帧与发起方可动帧。</summary>
    public SuperPauseState SuperPause { get; }

    /// <summary>
    /// 权威终局演出状态（MVP-E5-r8）：KO 成立后、正式结算前的可重放窗口。
    /// 未进入演出时为 <see cref="RoundOutroState.None"/>。
    /// </summary>
    public RoundOutroState RoundOutro { get; }

    /// <summary>1v1 固定两名角色。数组本身在构造时复制，对外只读。</summary>
    public IReadOnlyList<FighterState> Fighters { get; }

    /// <summary>状态版本号，用于未来快照格式兼容判断。</summary>
    public int StateVersion { get; }

    /// <summary>
    /// 权威回合状态（阶段 07A，D89）。不可变；进行中为 <see cref="RoundState.InProgress"/>。
    /// 终局后本状态不再变化（战斗冻结），胜负只能由最终体力判定一次。
    /// </summary>
    public RoundState Round { get; }

    /// <summary>飞行道具集合（阶段 08D，D99）；构造时复制并只读，顺序 = 生成顺序（ID 升序）。</summary>
    public IReadOnlyList<ProjectileState> Projectiles { get; }

    /// <summary>
    /// 下一个可分配的投掷物 ID（阶段 08D，D99）：单调递增、随快照携带，
    /// 保证「同一快照重放 → 同一串 ID」，且同帧多弹不会撞号。
    /// </summary>
    public int NextProjectileId { get; }

    /// <summary>
    /// 当前回合剩余逻辑帧（阶段 09B，D107）：<b>权威计时器</b>，只由
    /// <c>BattleSimulation.Step</c> 在成功推进一个逻辑帧后递减；
    /// <c>null</c> = 未启用计时（旧单回合 API 的默认路径，逐位兼容阶段 01–08）。
    /// 终局冻结时原样保留，过渡/暂停/未提交帧都不改变它。
    /// </summary>
    public int? RoundTimerRemainingFrames { get; }

    /// <param name="round">回合状态；null 表示进行中（旧构造路径语义不变）。</param>
    /// <param name="projectiles">飞行道具集合；null/空 = 场上没有实体。</param>
    /// <param name="nextProjectileId">下一个投掷物 ID（≥ 1，且必须大于集合内所有 ID）。</param>
    /// <param name="roundTimerRemainingFrames">
    /// 回合剩余逻辑帧；null = 不启用计时。必须落在 0..<see cref="BattleCoreInfo.MaxRoundTimerFrames"/>。
    /// </param>
    public BattleState(int frame, IReadOnlyList<FighterState> fighters, int stateVersion,
        RoundState? round = null,
        IReadOnlyList<ProjectileState>? projectiles = null,
        int nextProjectileId = 1,
        int? roundTimerRemainingFrames = null,
        PendingThrow? pendingThrow = null,
        ScriptedPauseState scriptedPause = default,
        ThrowLock? throwLock = null,
        SuperPauseState superPause = default,
        RoundOutroState? roundOutro = null)
    {
        if (frame < 0)
            throw new ArgumentOutOfRangeException(nameof(frame), frame, "逻辑帧号不能为负。");
        ArgumentNullException.ThrowIfNull(fighters);
        if (fighters.Count != 2)
            throw new ArgumentException($"阶段 01 仅支持 2 名角色，实际 {fighters.Count}。", nameof(fighters));

        pendingThrow?.Validate(frame);
        if (pendingThrow is not null && round?.IsFinished == true)
            throw new ArgumentException("Finished round cannot retain a pending throw.");
        if (pendingThrow is not null && throwLock is not null)
            throw new ArgumentException("PendingThrow and ThrowLock cannot coexist.");
        throwLock?.Validate(frame);
        if (throwLock is not null && round?.IsFinished == true)
            throw new ArgumentException("Finished round cannot retain a throw lock.");
        if (throwLock is not null && stateVersion < ThrowLockStateVersion)
            throw new ArgumentException("ThrowLock requires snapshot version 20.", nameof(throwLock));
        ThrowLock = throwLock;
        PendingThrow = pendingThrow;
        Frame = frame;
        Fighters = Array.AsReadOnly(fighters.ToArray());
        StateVersion = stateVersion;
        Round = round ?? RoundState.InProgress;
        Round.Validate();
        scriptedPause.Validate(Round.IsFinished);
        ScriptedPause = scriptedPause;
        superPause.Validate(Round.IsFinished);
        if (superPause.IsActive && stateVersion < SuperPauseStateVersion)
            throw new ArgumentException("SuperPause requires snapshot version 23.", nameof(stateVersion));
        if ((superPause.Player1AirComboMovetime != 0 || superPause.Player2AirComboMovetime != 0) &&
            stateVersion < AirComboPauseStateVersion)
            throw new ArgumentException(
                $"AirCombo pause movetime requires snapshot version {AirComboPauseStateVersion}.", nameof(stateVersion));
        SuperPause = superPause;
        RoundOutro = roundOutro ?? RoundOutroState.None;
        RoundOutro.Validate(frame, Round, stateVersion);

        ProjectileState[] projectileCopy = (projectiles ?? Array.Empty<ProjectileState>()).ToArray();
        var seenIds = new HashSet<int>();
        foreach (ProjectileState projectile in projectileCopy)
        {
            projectile.Validate();
            if (projectile.IsHelperReturn && (stateVersion < ReflectionStateVersion || Round.IsFinished || RoundOutro.IsActive))
                throw new ArgumentException("A live helper return requires an active version 32 snapshot.", nameof(projectiles));
            if (stateVersion < 28 && (projectile.DefinitionOwnerFighterId is not null ||
                projectile.RemainingClashHits is not null || projectile.ReflectionCount != 0))
                throw new ArgumentException("Projectile interaction state requires snapshot version 28.", nameof(stateVersion));
            if (!seenIds.Add(projectile.ProjectileId))
                throw new ArgumentException(
                    $"投掷物 ID 重复：{projectile.ProjectileId}（同一快照内必须唯一）。", nameof(projectiles));
            if (projectile.ProjectileId >= nextProjectileId)
                throw new ArgumentException(
                    $"投掷物 {projectile.ProjectileId} 的 ID 不小于 NextProjectileId={nextProjectileId}" +
                    "（分配器必须已经越过已存在的实体）。", nameof(nextProjectileId));
        }

        if (nextProjectileId < 1)
            throw new ArgumentOutOfRangeException(nameof(nextProjectileId), nextProjectileId,
                "下一个投掷物 ID 必须 ≥ 1。");

        Projectiles = Array.AsReadOnly(projectileCopy);
        NextProjectileId = nextProjectileId;

        if (roundTimerRemainingFrames is int timer
            && (timer < 0 || timer > BattleCoreInfo.MaxRoundTimerFrames))
        {
            throw new ArgumentOutOfRangeException(nameof(roundTimerRemainingFrames), timer,
                $"回合剩余逻辑帧必须在 0..{BattleCoreInfo.MaxRoundTimerFrames} 内。");
        }
        RoundTimerRemainingFrames = roundTimerRemainingFrames;

        for (int seat = 0; seat < Fighters.Count; seat++)
        {
            FighterState fighter = Fighters[seat];
            fighter.Validate();
            if (fighter.StrikeSequence != null || fighter.SequenceReaction != null)
            {
                var opponent = Fighters[1-seat];
                if (stateVersion != StrikeSequenceVersion || Round.IsFinished || RoundOutro.IsActive ||
                    throwLock != null || pendingThrow != null || fighter.Id != seat ||
                    fighter.StrikeSequence is { } chain && (chain.Source != seat || chain.StartFrame < 0 ||
                        chain.StartFrame >= frame || chain.Contact < 0 || chain.Count < 0 ||
                        opponent.StrikeSequence != null || chain.Pending && opponent.SequenceReaction == null) ||
                    fighter.SequenceReaction is { } receiver && (receiver.Source != 1-seat ||
                        opponent.StrikeSequence == null || receiver.Age < 0 || receiver.Landing < -1 ||
                        receiver.Guard != opponent.StrikeSequence.Guard || fighter.PendingReturn != null))
                    throw new ArgumentException("Inconsistent strike sequence snapshot.", nameof(fighters));
            }
            if (fighter.ReflectionHelper is not null || fighter.PendingReturn is not null)
            {
                if (stateVersion < ReflectionStateVersion || Round.IsFinished || RoundOutro.IsActive)
                    throw new ArgumentException("Reflection state requires an active version 32 snapshot.", nameof(fighters));
                if (fighter.Id != seat ||
                    fighter.PendingReturn is { } pending && (pending.Damage > fighter.Health || !fighter.LogicState.IsHitReaction()))
                    throw new ArgumentException("Invalid reflection participant or pending hit.", nameof(fighters));
                fighter.ReflectionHelper?.Validate(fighter.Id, frame, nextProjectileId, seenIds);
                fighter.PendingReturn?.Validate(fighter.Id, nextProjectileId, seenIds);
            }
            if (stateVersion < 29 && fighter.RecoveryAfterHit != default)
                throw new ArgumentException("Player hit recovery requires snapshot version 29.", nameof(stateVersion));
            if (fighter.HitDefPayloads is not null && stateVersion < 18)
                throw new ArgumentException("Retained HitDef requires snapshot version 18.", nameof(stateVersion));
            if (fighter.ReversedStrike is { } reversal && (stateVersion < ReversalStateVersion || reversal.Frame >= frame))
                throw new ArgumentException("Reversal confirmation requires snapshot version 16 and an already committed frame.",
                    nameof(stateVersion));
            if (fighter.MaxModeRemainingFrames > 0 && stateVersion < MaxModeStateVersion)
                throw new ArgumentException("MAX mode requires snapshot version 22.", nameof(stateVersion));
            if (stateVersion < Var9StateVersion && (fighter.Var9Latch || fighter.LastReceivedHitDefId != 0))
                throw new ArgumentException("var(9) latch state requires snapshot version 30.", nameof(stateVersion));
            if (fighter.BlockShakeEntryPower is not null && stateVersion < BlockShakeEntryStateVersion)
                throw new ArgumentException(
                    $"Block shake entry power requires snapshot version {BlockShakeEntryStateVersion}.", nameof(stateVersion));
            if (stateVersion < 28 && (fighter.RecoveryProtectionRemainingFrames > 0 ||
                fighter.LaunchReaction is { } reaction &&
                (reaction.AirElapsedTicks != 0 || reaction.Phase == LaunchReactionPhase.AirTech)))
                throw new ArgumentException("Air tech state requires snapshot version 28.", nameof(stateVersion));
        }
        if (PendingThrow is { } grab &&
            (!Fighters[grab.Thrower].IsInMove ||
             Fighters[grab.Thrower].MoveStartedFrame != grab.AttackStartFrame ||
             Fighters[grab.Thrower].MoveId != grab.MoveId ||
             Fighters[grab.Target].LastThrowStartFrame != grab.AttackStartFrame ||
             Fighters.Any(f => f.IsAirborne)))
            throw new ArgumentException("Pending throw does not match the locked ground fighters.", nameof(pendingThrow));
        if (ThrowLock is { } sequence &&
            (Fighters[sequence.Thrower].LogicState is not (FighterLogicState.Active or FighterLogicState.Recovery) ||
             Fighters[sequence.Thrower].MoveStartedFrame != sequence.AttackStartFrame ||
             Fighters[sequence.Thrower].MoveId != sequence.MoveId ||
             Fighters[sequence.Target].LogicState != FighterLogicState.Thrown ||
             Fighters[sequence.Target].LastThrowStartFrame != sequence.AttackStartFrame))
            throw new ArgumentException("Throw lock does not match the committed throwers.", nameof(throwLock));
    }

    /// <summary>按索引取角色（0 = P1，1 = P2）。</summary>
    public FighterState Fighter(int index) =>
        index is 0 or 1
            ? Fighters[index]
            : throw new ArgumentOutOfRangeException(nameof(index), index, "阶段 01 仅支持 1v1（索引 0/1）。");

    /// <summary>
    /// 创建默认对局状态：两名满血角色面对面站立（动作待机，无识别历史）。
    /// 状态格式版本 32 加入弹反 Helper、回弹身份及待结算伤害。
    /// 31 加入防御震动首拍气量（BlockShakeEntryPower）与每席 AirCombo 暂停可动帧。
    /// 30 = var(9) 锁存；23 = SuperPause（E2）；22 = MAX 计时；16 = 招式实例反制确认；15 = 阶段 11（新增 PendingThrow；14 版扩展空中防御状态）。
    /// 13 = 阶段 09B（新增权威回合计时器 RoundTimerRemainingFrames；
    /// 08D 的 12 版新增了 Projectiles 实体集合与 NextProjectileId）。
    /// 项目尚无序列化快照，无迁移负担，版本号只标记格式边界。
    /// <b>默认不启用计时</b>（null），保持旧单回合 API 逐位兼容。
    /// </summary>
    public static BattleState CreateDefault(int stateVersion = CurrentStateVersion) => new(
        frame: 0,
        fighters: new[]
        {
            FighterState.Create(id: 0, maxHealth: 1000, positionX: -120, facing: Facing.Right),
            FighterState.Create(id: 1, maxHealth: 1000, positionX: 120, facing: Facing.Left),
        },
        stateVersion: stateVersion);
}
