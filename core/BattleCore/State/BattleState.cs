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
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceAdmittedRouteHostState? SourceAdmittedRoute {get;init;}
    public Simulation.RootThrowRound? RootThrow { get; init; }
    public Simulation.ImportedThrowRound? ImportedThrow { get; init; }
    public Simulation.NormalThrowRound? NormalThrow { get; internal init; }
    public SourceRandomState? SourceRandom {get;init;}
    /// <summary>Explicit source match/screenpack clock origin plus committed
    /// previous round ticks. Null retains historical round-local source semantics.</summary>
    public int? SourceGameTimeBase {get;init;}
    internal void ValidateSourceGameTime(){
        if(SourceGameTimeBase is int origin && (origin<0 || (long)origin+Frame>int.MaxValue))
            throw new ArgumentException("Source GameTime outside the proved nonnegative int32 host clock.");
    }
    /// <summary>Experimental historical facts only. No active Target lifetime is exposed.</summary>
    public TargetAcquisitionState? TargetAcquisitions { get; init; }
    /// <summary>Retained ordinary target relations. Null denotes a legacy snapshot without this domain.</summary>
    public IReadOnlyList<SourceTargetRelation>? SourceTargets {get;init;}
    public IReadOnlyList<SourceTargetRelation>? SourceTargetedBy {get;init;}
    /// <summary>Deterministic round generation supplied by the owning session; checkpoints retain it.</summary>
    public int? SourceTargetRoundSerial {get;init;}
    public bool? SourceTargetSelection {get;init;}
    /// <summary>Explicit source pre-fight schedule; a native schedule also remains as the completed host receipt during gameplay.</summary>
    public SourceOpeningTimeline? SourceOpening {get;init;}
    internal void ValidateActualNeutralHost()
    {
        Simulation.BattleSimulation.ValidateRugalOwnedHost(this);
        if(Fighters.All(f=>f.SourceActualNeutralHost is null))return;
        // A rival ChangeState exits the first global pass before Random.
        int skippedDraw=Frame==1 && Fighters[0].SourceActualNeutralHost?.OwnedRound?.MixedOwner!=null?1:0;
        long skippedPause=Fighters.Sum(f=>(long)(f.SourceActualNeutralHost?.OwnedRound?.Duel?.FrozenTicks??0));
        // Global pause masks both roots. A delegated body masks its
        // receiver's -3 guard while still running that receiver's -2.
        skippedPause+=Fighters.Sum(f=>(long)(f.SourceActualNeutralHost?.OwnedRound?.Match?.Clock.Pause?.Frozen??0)
            +(f.SourceActualNeutralHost?.OwnedRound?.Match?.Capture?.BorrowedTicks??0));
        skippedPause+=Fighters.Sum(f=> (long)(f.SourceActualNeutralHost?.OwnedRound?.BorrowedNormal?.Cursor.BorrowedTicks??0)
            +(f.SourceActualNeutralHost?.OwnedRound?.Match?.BorrowHistory?.Sum(r=>r.Cursor.BorrowedTicks)??0));
        // The owned random guard is conditioned on Life > 0. Its last
        // draw is on payment. The peer independently skips draws in pause.
        foreach(var f in Fighters)
            if(f.SourceActualNeutralHost?.OwnedRound is {Foreign:false,Match:{PeerVictoryOwner:not null} m})
                skippedPause+=m.Clock.PastSkippedDraws+Math.Max(0,(m.OwnedKnockout?.ActiveTicks??0)-1);
        if(StateVersion!=CurrentStateVersion||Round.IsFinished&&Fighters[0].SourceActualNeutralHost?.OwnedRound?.Match==null||RoundOutro.IsActive||ScriptedPause.IsActive||SuperPause.IsActive||
            SourceRandom is not {} rng||rng.Draws<2L*Frame-skippedDraw-skippedPause-(Fighters[0].SourceActualNeutralHost?.Root.Session??[]).Sum(h=>Math.Clamp(h.Origin?.InitialFreeze??0,0,90))-Fighters.Sum(f=>f.SourceActualNeutralHost is {ContactRecovery:true,Root.Hit:{Origin:not null} h}?Math.Min(Math.Max(0,h.Clock.ActiveTicks),Math.Clamp(h.Origin!.InitialFreeze,0,90)):0)||rng.Draws>(Fighters[0].SourceActualNeutralHost?.QuietSource==true||Fighters[0].SourceActualNeutralHost?.MixedNeutral==true?128L:6L)*Frame||SourceObjects is not null||Projectiles.Count!=0||
            NextProjectileId!=1||PendingThrow is not null||ThrowLock is not null||RootThrow is not null||ImportedThrow is not null||NormalThrow is not null||
            TargetAcquisitions is not null||SourceTargets is not null||SourceTargetedBy is not null||SourceTargetRoundSerial is not null||
            SourceTargetSelection is not null||SourceOpening is not null||SourceGameTimeBase is not null||RoundTimerRemainingFrames is not null||
            Fighters.Any(f=>f.SourceActualNeutralHost is not {} host||host.Frame!=Frame))
            throw new ArgumentException("Actual neutral requires its exclusive two-root source frame.");
        if(Fighters.Any(f=>f.SourceActualNeutralHost!.PublicRound!=null))
        {
            SourcePublicRound.ValidatePair(Fighters[0].SourceActualNeutralHost!,Fighters[1].SourceActualNeutralHost!,rng);
            if(Fighters.Any(f=>f.SourceActualNeutralHost!.OwnedRound!=null))
                throw new ArgumentException("Competing entry schedulers.");
        }
        else if(Fighters.Any(f=>f.SourceActualNeutralHost!.Root?.Owner is SourceMixedOpening.PublicDigest or SourceMixedOpening.FirstRoot or SourceMixedOpening.SecondRoot))
            throw new ArgumentException("Missing public entry clocks.");
        if(Fighters.Any(f=>f.SourceActualNeutralHost!.OwnedRound!=null))
        {
            SourceOwnedRound.CheckPair(this,rng);
            return;
        }
        bool mixed=Fighters[0].SourceActualNeutralHost!.MixedNeutral;
        if(mixed!=Fighters[1].SourceActualNeutralHost!.MixedNeutral||Fighters[0].SourceActualNeutralHost!.MixedWhiff!=Fighters[1].SourceActualNeutralHost!.MixedWhiff||Fighters[0].SourceActualNeutralHost!.MixedContact!=Fighters[1].SourceActualNeutralHost!.MixedContact||Fighters[0].SourceActualNeutralHost!.MixedPayment!=Fighters[1].SourceActualNeutralHost!.MixedPayment||Fighters[0].SourceActualNeutralHost!.MixedRecovery!=Fighters[1].SourceActualNeutralHost!.MixedRecovery||Fighters[0].SourceActualNeutralHost!.MixedSession!=Fighters[1].SourceActualNeutralHost!.MixedSession||mixed&&Fighters[0].SourceActualNeutralHost!.Root.Owner==Fighters[1].SourceActualNeutralHost!.Root.Owner||!mixed&&(Fighters[0].SourceActualNeutralHost!.ContactGeometry!=Fighters[1].SourceActualNeutralHost!.ContactGeometry||
            Fighters[0].SourceActualNeutralHost!.ContactSettlement!=Fighters[1].SourceActualNeutralHost!.ContactSettlement||
            Fighters[0].SourceActualNeutralHost!.ContactRecovery!=Fighters[1].SourceActualNeutralHost!.ContactRecovery||
            Fighters[0].SourceActualNeutralHost!.ContactSession!=Fighters[1].SourceActualNeutralHost!.ContactSession||
            Fighters[0].SourceActualNeutralHost!.AttackProfile!=Fighters[1].SourceActualNeutralHost!.AttackProfile||
            Fighters[0].SourceActualNeutralHost!.QuietSource!=Fighters[1].SourceActualNeutralHost!.QuietSource||
            Fighters[0].SourceActualNeutralHost!.QuietAttack!=Fighters[1].SourceActualNeutralHost!.QuietAttack||
            Fighters[0].SourceActualNeutralHost!.QuietWalk!=Fighters[1].SourceActualNeutralHost!.QuietWalk))
            throw new ArgumentException("Mixed actual contact host ownership.");
        foreach(var f in Fighters)f.SourceActualNeutralHost!.ValidateProjection(f);
        var left=Fighters[0].SourceActualNeutralHost!;
        var right=Fighters[1].SourceActualNeutralHost!;
        if((left.Root.Owner==SourceActualNeutralProgram.OwnedDigest)!=(left.Root.Owned!=null) ||
            (right.Root.Owner==SourceActualNeutralProgram.OwnedDigest)!=(right.Root.Owned!=null))
            throw new ArgumentException("Actual owner lost its global state.");
        if(left.Root.Owned!=null||right.Root.Owned!=null)
        {
            if(mixed!=(left.Root.Owned==null||right.Root.Owned==null)||
                !mixed&&(left.Root.Owner!=right.Root.Owner||rng.Draws!=2L*Frame)||
                left.Punch!=null||right.Punch!=null)
                throw new ArgumentException("Owned roots cannot share an unrelated scheduler.");
            left.Root.Owned?.ValidateHost(left,0,rng.Draws);
            right.Root.Owned?.ValidateHost(right,1,rng.Draws);
        }
        rng.Validate();
    }
    public const int CurrentStateVersion = 30;
    // V32 is the existing source input domain. V43 keeps the entire verified
    // sequence, including independently flying returns and the recovery tail.
    public const int StrikeSequenceVersion = 43;

    internal void RequireExclusiveSequence(bool entering = false)
    {
        if (!entering && StateVersion != StrikeSequenceVersion) return;
        if (RootThrow != null || NormalThrow != null || ImportedThrow != null || SourceObjects != null ||
            TargetAcquisitions != null || SourceTargets != null || SourceTargetedBy != null ||
            SourceTargetRoundSerial != null || SourceTargetSelection != null || SourceOpening != null ||
            SourceRandom != null || SourceGameTimeBase != null || ThrowLock != null || PendingThrow != null ||
            Fighters.Any(f => f.RootReversal != null || f.HitContext != null || f.SourceLiteral != null ||
                f.SourceNeutral != null || f.SourceAction != null || f.SourceCommandClock != null ||
                f.SourceAttackSamples != null || f.SourceEntryLife != null || f.PendingNativeRoundAir != null ||
                f.SourceLocalPaletteFx != null || f.SourceActualNeutralHost != null))
            throw new NotSupportedException("An E sequence cannot share the two roots with another controller.");
    }

    public const int SourceExplodsVersion = 41;
    public const int SourceObjectPhasesVersion = 42;
    public const int SourceObjectsStateVersion = 31;
    public const int SourceObjectInputStateVersion = 32;
    public const int SourceGlobalsStateVersion = 34;
    public const int SourceObjectMachineVersion = 37;
    public const int SourceFloatMotionVersion = 38;
    public const int WinnerOutroStateVersion = 39;
    public const int WinnerSelectorStateVersion = 40;
    public const int SourceObjectSpaceStateVersion = 36;
    public const int SourcePauseClockStateVersion = 35;
    public const int SourceObjectCombatStateVersion = 33;
    private const int ReversalStateVersion = 16;
    private const int ThrowLockStateVersion = 20;
    private const int MaxModeStateVersion = 22;
    private const int SuperPauseStateVersion = 23;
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
    internal int SourceClockMask=>(Fighter(0).SourceCommandClock.HasValue?1:0)|(Fighter(1).SourceCommandClock.HasValue?2:0);
    internal int SourceAttackSampleMask => (Fighter(0).SourceAttackSamples.HasValue?1:0)|(Fighter(1).SourceAttackSamples.HasValue?2:0);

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

    /// <summary>Optional authoritative neutral object domain. Null means not yet enabled this round.</summary>
    public SourceObjectsState? SourceObjects { get; }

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
        RoundOutroState? roundOutro = null,
        SourceObjectsState? sourceObjects = null)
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
        for (int seat=0;seat<2;seat++)
            if (Fighters[seat].SourceLiteral is {} literal)
            {
                if (stateVersion != CurrentStateVersion || Fighters[1-seat].SourceLiteral != null)
                    throw new ArgumentException("Literal checkpoint requires exactly one linked player root.");
                literal.Validate(Fighters[seat],seat,frame);
            }
        for(int seat=0;seat<2;seat++)if(Fighters[seat].SourceGroundHitReaction is {} ordinary)
        {
            if(stateVersion!=CurrentStateVersion||Fighters[1-seat].SourceGroundHitReaction!=null||Fighters[1-seat].SourceGuardReaction!=null||
                round?.IsFinished==true||roundOutro?.IsActive==true||frame!=ordinary.ContactFrame+1+ordinary.Clock.ActiveTicks)
                throw new ArgumentException("Ordinary source reaction requires its exclusive active frame.");
        }
        foreach(var fighter in Fighters)if(fighter.SourceNeutral is {} neutral) {
            if(stateVersion<30 || round?.IsFinished==true || roundOutro?.IsActive==true)
                throw new ArgumentException("Source root-neutral clock requires regular battle state.");
            neutral.ValidateFrame(frame);
        }
        if (stateVersion==SourceObjectPhasesVersion ? sourceObjects?.PhaseModel!=true : stateVersion==SourceExplodsVersion ? sourceObjects?.Explods is null : roundOutro?.SelectorDomain==true ? stateVersion!=WinnerSelectorStateVersion ||
                roundOutro.WinnerTick.HasValue && sourceObjects is null :
            roundOutro?.WinnerTick is not null ? stateVersion!=WinnerOutroStateVersion || sourceObjects is null :
            stateVersion is WinnerOutroStateVersion or WinnerSelectorStateVersion || (sourceObjects is null ? stateVersion is SourceObjectsStateVersion or SourceObjectInputStateVersion or SourceObjectCombatStateVersion or SourceGlobalsStateVersion or SourcePauseClockStateVersion or SourceObjectSpaceStateVersion or SourceObjectMachineVersion or SourceFloatMotionVersion :
            stateVersion != sourceObjects.SnapshotVersion))
            throw new ArgumentException("Source object domain requires its own snapshot version.");
        if(sourceObjects?.Instances.Count>0) {
            if(round?.IsFinished==true && sourceObjects.Instances.Any(i=>!Combat.SourceObjectPhaseDomain.Retained(i.Continuation)))
                throw new ArgumentException("Finished rounds cannot retain ordinary source objects.");
            if(roundOutro?.IsActive==true)foreach(var item in sourceObjects.Instances) {
                bool phase=item.Continuation?.HasFlag(roundOutro.WinnerTick.HasValue?Combat.SourceObjectPhases.WinnerOutro:Combat.SourceObjectPhases.RoundOutro)==true;
                bool eligible=phase ? item.CreatedFrame<roundOutro.StartFrame || Combat.SourceObjectPhaseDomain.Retained(item.Continuation) && item.CreatedFrame==roundOutro.StartFrame : roundOutro.WinnerTick.HasValue ? item.OwnerSeat==roundOutro.WinnerSeat :
                    roundOutro.KnockoutWaitSourceId==item.SourceId && item.OwnerSeat==roundOutro.WinnerSeat && item.CreatedFrame<roundOutro.StartFrame &&
                    sourceObjects.Instances.Count(i=>i.Continuation is null)==1;
                if(!eligible || item.Input is not null || item.Combat is not null || item.ParentInstanceId is not null)
                    throw new ArgumentException("Only admitted neutral objects may continue through a round verdict.");
            }
        }
        sourceObjects?.ValidateFrame(frame,Fighters);
        SourceObjects=sourceObjects;
        if(stateVersion<30 && Fighters.Any(f=>f.SourceAction is not null))
            throw new ArgumentException("Source controller state requires snapshot version 30.",nameof(stateVersion));
        StateVersion = stateVersion;
        Round = round ?? RoundState.InProgress;
        Round.Validate();
        scriptedPause.Validate(Round.IsFinished);
        ScriptedPause = scriptedPause;
        superPause.Validate(Round.IsFinished);
        if (superPause.IsActive && stateVersion < SuperPauseStateVersion)
            throw new ArgumentException("SuperPause requires snapshot version 23.", nameof(stateVersion));
        if(fighters.Any(f=>f.SourceCommandClock is {} clock && (!clock.Valid || f.SourceAttackSamples is null)))
            throw new ArgumentException("Malformed source command clock or missing physical edge history.");
        SuperPause = superPause;
        RoundOutro = roundOutro ?? RoundOutroState.None;
        RoundOutro.Validate(frame, Round, stateVersion);

        ProjectileState[] projectileCopy = (projectiles ?? Array.Empty<ProjectileState>()).ToArray();
        var seenIds = new HashSet<int>();
        foreach (ProjectileState projectile in projectileCopy)
        {
            projectile.Validate();
            if (projectile.IsHelperReturn && (stateVersion != StrikeSequenceVersion || Round.IsFinished || RoundOutro.IsActive))
                throw new ArgumentException("A live helper return requires an active version 43 snapshot.", nameof(projectiles));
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
            if ((fighter.Var9Latch || fighter.LaunchReaction?.Profile.GroundSlam != null) &&
                stateVersion != StrikeSequenceVersion)
                throw new ArgumentException("Borrowed state requires the sequence version.");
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
                if (stateVersion != StrikeSequenceVersion || Round.IsFinished || RoundOutro.IsActive)
                    throw new ArgumentException("Reflection state requires an active version 43 snapshot.", nameof(fighters));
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
            if (stateVersion < 28 && (fighter.RecoveryProtectionRemainingFrames > 0 ||
                fighter.LaunchReaction is { } reaction &&
                (reaction.AirElapsedTicks != 0 || reaction.Phase == LaunchReactionPhase.AirTech)))
                throw new ArgumentException("Air tech state requires snapshot version 28.", nameof(stateVersion));
        }
        if (stateVersion == StrikeSequenceVersion)
        {
            var returns = projectileCopy.Where(p => p.IsHelperReturn).ToArray();
            if (returns.Length > 1 || Fighters.Count(f => f.ReflectionHelper != null) > 1 ||
                Fighters.Count(f => f.PendingReturn != null) > 1 ||
                returns.Length != 0 && Fighters.Any(f => f.PendingReturn != null) ||
                Fighters.Any(f => f.ReflectionHelper is { } helper && returns.Any(p =>
                    !helper.Returning || helper.Time == 0 || p.ProjectileId <= helper.ConsumedProjectileId ||
                    p.OwnerFighterId != helper.Owner || p.SourceMoveId != helper.SourceMoveId)))
                throw new ArgumentException("Contradictory reflection identities.");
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
    /// 状态格式版本 23 加入 SuperPause（E2）；22 = MAX 计时。16 = 招式实例反制确认。15 = 阶段 11（新增 PendingThrow；14 版扩展空中防御状态）。
    /// 13 = 阶段 09B（新增权威回合计时器 RoundTimerRemainingFrames；
    /// 08D 的 12 版新增了 Projectiles 实体集合与 NextProjectileId）。
    /// 早期版本仅有内存快照；BattleCheckpoint 从状态版本 30 起定义显式持久化边界。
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
