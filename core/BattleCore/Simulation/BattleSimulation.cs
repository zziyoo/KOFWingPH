using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

/// <summary>
/// 战斗内核的唯一调度入口，纯函数式推进一逻辑帧。
///
/// <para><b>阶段 05B 权威流水线（每帧固定顺序，文档与测试共同固定）：</b></para>
/// <list type="number">
/// <item><b>输入校验</b>：<see cref="FrameInput.Frame"/> 必须等于 <c>state.Frame</c>；</item>
/// <item><b>逐角色（双方独立计算候选，互不读取对方中间结果）</b>：
///       ① 按「当帧开始朝向」（D46）解析输入并推进 <see cref="RecognitionState"/>（D55）；
///       ② <see cref="FighterStateMachine.Tick"/>：动作阶段 → 起跳预备 → 待机更新
///          （起跳边沿 → PreJump）→ 消费（D58/D60/D67/D68）；
///       ③ 运动：空中按 <see cref="AirborneMovement.Integrate"/> 定点积分（D69，
///          落地同帧修正并回站立——唯一由运动阶段写入的状态边）；站立按
///          <see cref="GroundMovement.StepX"/> 步行（D65）；其余状态原地；</item>
/// <item><b>场地边界（D70）</b>：双方候选 X 一律钳制到 [MinX, MaxX]（含空中；含边界值，
///       不反弹、不振荡、不穿墙）；</item>
/// <item><b>双人最小间距（D71 修订）</b>：仅双方都<b>不在空中</b>时强制——
///       帧开始双方都在地面时以帧开始顺序为约束（<b>禁止地面角色单帧交换左右</b>，
///       涉及空中时以候选顺序为准，越身合法）；按缺口对称分配（奇数原始单位余数归 P1），
///       触墙方无法承担的份额由仍有墙余量的一方补足（<b>墙角不残留重叠</b>，
///       如贴墙 640 时对方收敛到 580 而非 582）；完全重叠平局规则固定
///       （P1 向左、P2 向右）；同帧双方候选统一求解，无迭代、无逐帧震荡；</item>
/// <item><b>朝向更新（D72）</b>：帧末进行——地面待机（站立/蹲下）面向对手最终位置；
///       X 相等时保持原朝向（不抖动）；PreJump/Airborne/动作三阶段朝向冻结。
///       本帧输入始终按帧开始朝向解析（D46 不变），帧末朝向只影响后续帧；</item>
/// <item><b>构造全新不可变 <see cref="BattleState"/></b>（含每帧更新
///       <c>UpHeldLastFrame</c>——下一帧起跳边沿判定的事实来源）。</item>
/// </list>
///
/// <para><b>所有权与一致性</b>：传入状态永不修改；识别、消费、运动、推挤都是纯计算——
/// Step 抛异常时不产生任何新状态，会话提交失败时整个候选状态被丢弃，
/// 重试同一帧得到同一结果，不存在半提交。识别与消费在权威转换内同帧完成（零帧延迟）；
/// <b>落地帧不消费指令</b>（落地发生在状态机之后），落地后的第一个地面帧按正常待机消费
/// （D69 明确语义，测试固定）。双方候选先各自算完再做双人间距/朝向处理，
/// 计算顺序不产生 P1 先手优势（有镜像对称测试固定）。</para>
///
/// <para><b>阶段 07A 起的固定流水线（顺序即语义，改动必须同步 ARCHITECTURE）：</b></para>
/// <list type="number">
/// <item>帧号与回合状态校验；<b>终局则冻结</b>（帧号 +1，角色/回合/事件逐位不变，D89）；</item>
/// <item>逐角色：指令识别（D46/D55）→ 状态机（含取消判定，D91）→ 运动（地面步行/击退/空中积分）；</item>
/// <item>场地边界钳制（D70）→ 双人最小间距统一求解（D73）；</item>
/// <item>攻击生效快照（结算前，D87）→ 接触检测（D76）→ 双方并行解析结算（D80/D81）；</item>
/// <item>统一应用伤害/硬直/击退/击飞与动作中断（D78/D90）→ 连段更新（D91）→ 朝向更新（D72）；</item>
/// <item><b>KO 裁决</b>：只依据全部结算后的最终体力（D89，双 KO = DoubleKO）；</item>
/// <item>收集战斗事件（D82/D89）→ 构造不可变 <see cref="BattleState"/>；</item>
/// <item><c>BattleSession</c> 完整提交后才向观察者投递事件（D83）。</item>
/// </list>
///
/// <para>不读取 Godot，不使用浮点，不采样设备输入；表现层只读。</para>
/// </summary>
public sealed partial class BattleSimulation
{
    private RootReversalPlan? ReversalPlan { get; init; }
    internal static BattleSimulation ForRootReversal(RootReversalPlan plan) =>
        new(plan.Roster, manageSourceTargets: false) { ReversalPlan = plan };

    private readonly HitContextProbe? _hitProbe;
    internal BattleSimulation(HitContextProbe hitProbe, bool observeReceiver)
        : this(hitProbe.Roster,manageSourceTargets:false)
    {
        if (!observeReceiver) throw new ArgumentException("Explicit receiver observation required.");
        _hitProbe=hitProbe;
    }

    internal BattleState InitializeNativeRootRound(BattleState state,BattleState? previous=null,SourceObjectPlan? previousPlan=null,int carryMask=0)
    {
        if(_admittedRouteProgram!=null||state.SourceAdmittedRoute!=null)throw new ArgumentException("Admitted route cannot enter ordinary round initialization.");
        state=InitializeSourceRandom(state,previous);
        state=InitializeSourceGameTime(state);
        if(_sourceObjects?.HasNativeRootIntegers!=true || state.SourceObjects is not null)return state;
        if(state.Frame!=0 || state.Round.IsFinished || state.RoundOutro.IsActive)
            throw new ArgumentException("A missing native root integer domain can only be seeded at fresh root birth.");
        if(state.Fighters.Any(f=>f.SourceEntryLife is not null))
            throw new ArgumentException("An existing opening life domain cannot be reseeded without its root bank.");
        var domain=_sourceObjects.BirthRootIntegerDomain(previous?.SourceObjects,previousPlan,carryMask);
        IReadOnlyList<FighterState>? roots=null;
        if(_sourceObjects.HasNativeEntries){
            if(_training is not null || _sourceMatch.TeamRoundAges is not {} ages)throw new ArgumentException("Native entry requires an ordinary authoritative two-root round.");
            roots=state.Fighters.Select((f,seat)=>_sourceObjects.NativeEntry(seat) is {} entry
                ? f with {PendingNativeRoundAir=entry.FirstAnimation,PendingNativeRoundContext=new(_sourceMatch.RoundNumber,ages.P1,ages.P2)}:f).ToArray();
            if(_sourceObjects.HasNativeEntryLife){
                if(_sourceMatch.EntryLifeRules is not {} life)throw new NotSupportedException("Opening LifeSet requires an ordinary 1v1 match host; Turns/Tag are not supported.");
                roots=roots.Select((f,seat)=>{
                    int health=(seat==0?ages.P1:ages.P2)>0?f.MaxHealth:f.Health;
                    return f with {Health=health,SourceEntryLife=SourceEntryLifeState.Birth(health,life.RedLifeEnabled,life.LifeShare)};
                }).ToArray();
            }
        }
        var born=WithSourceObjectDomain(state,domain,domain.SnapshotVersion,roots);
        return _sourceObjects.UsesBufferedRootCommand?SampleSourceRootCommands(born,FrameInput.Empty(born.Frame),true):born;
    }
    private static BattleState WithSourceObjectDomain(BattleState state,SourceObjectsState domain,int version,IReadOnlyList<FighterState>? roots=null) =>
        new(state.Frame,roots??state.Fighters,version,state.Round,state.Projectiles,state.NextProjectileId,
            state.RoundTimerRemainingFrames,state.PendingThrow,state.ScriptedPause,state.ThrowLock,state.SuperPause,state.RoundOutro,domain) {
            TargetAcquisitions=state.TargetAcquisitions,SourceTargets=state.SourceTargets,SourceTargetedBy=state.SourceTargetedBy,
            SourceTargetRoundSerial=state.SourceTargetRoundSerial,SourceTargetSelection=state.SourceTargetSelection,SourceRandom=state.SourceRandom,SourceGameTimeBase=state.SourceGameTimeBase};
    internal bool RequiresTeamOpening=>_sourceObjects?.HasTeamPreIntroBootstrap==true;
    internal SourceOpeningTimeline BuildTeamOpening(BattleState state,int preIntro,int intro)
    {
        if(state.Frame!=0 || state.SourceOpening is not null || !RequiresTeamOpening || _training is not null ||
           _sourceMatch.TeamRoundAges is not {} team)
            throw new ArgumentException("Source pre-intro requires an authoritative fresh team-side match opening.");
        var timeline=new SourceOpeningTimeline(preIntro,intro,_sourceMatch.RoundNumber,team.P1,team.P2){
            OrderedRetirement=_sourceObjects?.HasOrderedOpeningRetirement==true};
        timeline.Validate(InitializeNativeRootRound(state));
        return timeline;
    }
    private SourceTeamRoundAges RequireTeamOpeningContext(SourceOpeningTimeline timeline,BattleState state)
    {
        timeline.Validate(state);
        if(!RequiresTeamOpening || _training is not null || _sourceMatch.TeamRoundAges is not {} team ||
           timeline.RoundNumber!=_sourceMatch.RoundNumber || timeline.P1RoundsExisted!=team.P1 ||
           timeline.P2RoundsExisted!=team.P2 || timeline.OrderedRetirement!=(_sourceObjects?.HasOrderedOpeningRetirement==true) ||
           state.SourceOpening is {} prior && prior!=timeline)
            throw new ArgumentException("Source pre-intro timeline does not match the authoritative team-side round context.");
        return team;
    }

    /// <summary>One pre-fight input tick: sample recognition only. No movement, attacks, damage,
    /// resource clocks or round time advance. The committed frame number still advances.</summary>
    internal BattleStepResult SampleOpeningInput(BattleState state, FrameInput input,SourceOpeningTimeline? timeline=null)
    {
        if(_sourceObjects?.HasNativeTailRoundState==true)
            throw new NotSupportedException("Native -1 RoundState reader needs a real source opening host; synthetic input-only intro is unsupported.");
        state=InitializeNativeRootRound(state);
        var random=state.SourceRandom is {} seed?new SourceRandomFrame(seed):null;
        if(_sourceObjects?.HasNativeEntries==true)throw new NotSupportedException("Synthetic pre-fight input ticks are not a native 5900 actionRun host.");
        if (input.Frame != state.Frame) throw new ArgumentException("Opening input frame mismatch.");
        if(RequiresTeamOpening!=(timeline is not null))
            throw new ArgumentException("Source pre-intro needs the authoritative match opening timeline.");
        SourceTeamRoundAges? ages=null;
        if(timeline is not null) {
            ages=RequireTeamOpeningContext(timeline,state);
            if(state.Frame>=timeline.TotalTicks || state.Frame>0 && state.SourceOpening is null)
                throw new ArgumentException("Source pre-intro samples must follow the committed opening cursor.");
        }
        if (_sourceObjects?.UsesBufferedRootCommand==true) state=SampleSourceRootCommands(state,input,false);
        var fighters = new FighterState[2];
        for (int seat = 0; seat < 2; seat++)
        {
            var fighter = state.Fighter(seat);
            var definition = _roster.Fighter(seat);
            int? cap = _roster.ActionBufferFramesFor(seat);
            fighters[seat] = fighter with { Recognition = fighter.RecognitionState.AdvanceForRoster(_roster.FrozenReplayInputs,
                input.ForPlayer(seat),
                fighter.Facing, state.Frame, seat, definition.Commands,
                useCommandPriority: definition.UseCommandPriority, globalPaused: true,
                actionBufferFrames: cap, actionInputLocked: true, airActionInputLocked: true,
                sourceHistory: UsesSourceHistory) };
        }
        var openingObjects=_sourceObjects?.AdvanceOpeningPalette(state,input,_stage,timeline?.PhaseAt(state.Frame)??1,ages,random)??state.SourceObjects;
        int version=ReferenceEquals(openingObjects,state.SourceObjects)?state.StateVersion:openingObjects?.SnapshotVersion??state.StateVersion;
        var next = new BattleState(checked(state.Frame + 1), fighters, version, state.Round,
            state.Projectiles, state.NextProjectileId, state.RoundTimerRemainingFrames, state.PendingThrow,
            state.ScriptedPause, state.ThrowLock, state.SuperPause, state.RoundOutro, openingObjects);
        next=next with {TargetAcquisitions=state.TargetAcquisitions,SourceOpening=timeline,SourceRandom=state.SourceRandom,SourceGameTimeBase=state.SourceGameTimeBase};
        next.ValidateSourceGameTime();
        return CommitSourceRandom(FinishTargetEnvelope(state,new(state.Frame, next.Frame, input, next)),random);
    }
    private BattleState SampleSourceRootCommands(BattleState state,FrameInput input,bool reset)
    {
        FighterState Sample(int seat) {
            var f=state.Fighter(seat);
            if((_sourceObjects!.BufferedRootSeatMask & (1<<seat))==0)return f;
            uint nibble=((uint)input.ForPlayer(seat)>>4)&15u;
            uint previous=f.SourceAttackSamples??0u;
            SourceButtonClock? clock=null;
            if((_sourceObjects.ClockedRootSeatMask & (1<<seat))!=0){
                bool end=state.SuperPause.IsActive?
                    state.SuperPause.Frozen(seat) && state.SuperPause.RemainingFrames<=state.SuperPause.EndCommandBufferFrames:
                    state.ScriptedPause.IsActive && state.ScriptedPause.BufferSourceCommandsThisTick;
                clock=reset?default(SourceButtonClock):(f.SourceCommandClock??default).Sample(nibble & ~previous,f.HitstopRemainingFrames>0,end);
            }
            return f with {SourceAttackSamples=reset?0u:(previous<<4)|nibble,SourceCommandClock=clock};
        }
        return new BattleState(state.Frame,[Sample(0),Sample(1)],state.StateVersion,state.Round,state.Projectiles,state.NextProjectileId,
            state.RoundTimerRemainingFrames,state.PendingThrow,state.ScriptedPause,state.ThrowLock,state.SuperPause,state.RoundOutro,state.SourceObjects) {
                TargetAcquisitions=state.TargetAcquisitions,SourceTargets=state.SourceTargets,SourceTargetedBy=state.SourceTargetedBy,
                SourceTargetSelection=state.SourceTargetSelection,SourceTargetRoundSerial=state.SourceTargetRoundSerial,SourceRandom=state.SourceRandom,SourceGameTimeBase=state.SourceGameTimeBase};
    }
    private readonly FightRoster _roster;
    private readonly StageDefinition _stage;
    private readonly bool _useFighterSeparation;
    private readonly bool _hasScriptedPause;
    private readonly bool _hasSourcePrograms;
    private readonly SourceObjectPlan? _sourceObjects;
    private readonly bool _recordTargetAcquisitions;
    private readonly bool _manageSourceTargets;
    private readonly bool _targetSelection;
    // 原版推挤是双方交互规则：只有两名角色都显式配置时才整场启用，
    // 混用配置保持既有 D73/D94，且与 P1/P2 座位无关（对称谓词）。
    private readonly bool _useOriginalPush;
    // 板边击退转嫁（E5）：受击/防御者已被墙挡住时，把未能应用的击退位移转给攻击方。
    // 只在双方配置都显式开启时生效；历史配置保持逐位不变。
    private readonly bool _wallKnockbackTransfer;
    private readonly TrainingRules? _training;
    // 回合终局演出（可选）：KO 后先让当前动作/击飞/倒地自然结束，再冻结并进入过渡。
    // 仅正式玩家对局启用；历史配置与测试缺省 false，D89 立即冻结语义不变。
    private readonly bool _playRoundEndOutro;
    private readonly int _winnerRoundNumber;
    private readonly SourceMatchContext _sourceMatch;
    private readonly int? _sourceRandomSeed;
    private readonly int? _literalSeat;

    // Literal dispatch is explicitly standalone and has no SourceObjectPlan.
    // Automatic target tracking alone does not opt an ordinary roster into this format.
    private bool UsesSourceHistory => _sourceObjects != null || _hasSourcePrograms ||
        _literalSeat.HasValue || _hitProbe != null || ReversalPlan != null;

    private BattleState InitializeSourceGameTime(BattleState state){
        if(_sourceObjects?.RequiresSourceGameTime!=true){
            if(state.SourceGameTimeBase.HasValue)
                throw new ArgumentException("Authoritative source GameTime checkpoint needs its exact source domain.");
            return state;
        }
        int origin=_sourceMatch.SourceGameTimeBase??throw new ArgumentException("Authoritative source GameTime needs its supplied match clock origin.");
        if(state.SourceGameTimeBase is null){
            if(state.Frame!=0)throw new ArgumentException("Missing mid-round source GameTime origin in checkpoint.");
            state=state with {SourceGameTimeBase=origin};
        }else if(state.SourceGameTimeBase!=origin)throw new ArgumentException("Source GameTime checkpoint belongs to another match clock.");
        state.ValidateSourceGameTime();return state;
    }

    internal BattleState InitializeSourceRandom(BattleState state,BattleState? previous=null)
    {
        if(state.SourceRandom is {} present){present.Validate();return state;}
        if(previous?.SourceRandom is {} carried){carried.Validate();return state with {SourceRandom=carried};}
        if(_sourceRandomSeed is not int seed)return state;
        if(state.Frame!=0)throw new ArgumentException("Shared source RNG must begin at match birth or a complete checkpoint.");
        return state with {SourceRandom=SourceRandomState.Begin(seed)};
    }
    private bool SourceExitForced(BattleState s)=>s.RoundOutro.SourceExit is {} c && _sourceObjects?.RoundExit is {} p &&
        (s.Frame-c.LastProgressFrame>=SourceRoundExitPolicy.StallTicks || c.ActiveTicks>=p.MaximumTicks);
    private const int MaxRoundOutroFrames = 240;

    /// <param name="roster">双方角色配置；null 表示空配置（双方无指令无招式，
    /// 等价于阶段 01–03 的默认行为——识别状态仍随帧推进，只是没有可匹配指令）。</param>
    /// <param name="stage">场地配置（D70）；null 表示默认演示场地
    /// （X ∈ [-640, 640]、地面 0、最小间距 60）。</param>
    /// <param name="training">可选训练规则；null 保持所有历史战斗路径逐位不变。</param>
    public BattleSimulation(FightRoster? roster = null, StageDefinition? stage = null,
        TrainingRules? training = null, bool playRoundEndOutro = false, SourceObjectPlan? sourceObjects = null,
        int winnerRoundNumber = 1,SourceMatchContext? sourceMatch=null, bool recordTargetAcquisitions=false,bool? manageSourceTargets=null,bool manageSourceTargetSelection=false,int? sourceRandomSeed=null,
        bool experimentalLiteralRoot=false)
    {
        _recordTargetAcquisitions=recordTargetAcquisitions;
        _roster = roster ?? FightRoster.CreateEmpty();
        for (int i = 0; i < 2; i++)
        {
            var owner = _roster.Fighter(i);
            var peer = _roster.Fighter(1 - i);
            // Check the whole definition even when a caller copies just a cancel
            // window or a damage rule and never installs a sensor.
            if (owner.RequiresHiddenLink && owner.Sequence == null && !owner.ReflectionProbe)
                throw new NotSupportedException("Detached hidden controllers lack a verified definition.");
            if (owner.Sequence != null && peer.Sequence == null && !peer.SequenceProbeOpponent)
                throw new NotSupportedException("Only the verified mirror or its native trial may enter.");
        }
        _hasReflection = _roster.Player1.HasReflectionSensor || _roster.Player2.HasReflectionSensor;
        if (_hasReflection && (recordTargetAcquisitions || manageSourceTargets == true || manageSourceTargetSelection ||
            sourceObjects != null || training != null || experimentalLiteralRoot ||
            sourceMatch is { NativeOpeningPlan: not null } or { SourceGameTimeBase: not null } ||
            sourceRandomSeed != null || _roster.UsePlayerRecoveryRules || _roster.ActionBufferFramesOverride != null ||
            new[] { _roster.Player1, _roster.Player2 }.Any(f => f.SourceNeutral != null ||
                f.Moves.Any(m => m.SourceProgram != null || m.Throws.Count != 0 || m.StrikeCapture != null ||
                    m.Reversals.Count != 0))))
            throw new NotSupportedException("Unverified joint controller for a reflection duel.");
        if (_roster.Player1.LiteralRoot != null || _roster.Player2.LiteralRoot != null)
        {
            int seat = _roster.Player1.LiteralRoot != null ? 0 : 1;
            var peer = _roster.Fighter(1-seat);
            if (!experimentalLiteralRoot || peer.LiteralRoot != null || peer.Moves.Count != 0 ||
                peer.Commands.Count != 0 || peer.SourceNeutral != null || training != null ||
                playRoundEndOutro || sourceObjects != null || sourceMatch != null || winnerRoundNumber != 1 ||
                stage != null || sourceRandomSeed != null || recordTargetAcquisitions || manageSourceTargets != null ||
                manageSourceTargetSelection || _roster.UsePlayerRecoveryRules || _roster.ActionBufferFramesOverride != null)
                throw new ArgumentException("Literal dispatch requires an explicit standalone single duel with an idle peer.");
            _literalSeat=seat;
        }
        else if (experimentalLiteralRoot) throw new ArgumentException("Missing literal root document.");
        bool needsRandom=new[]{_roster.Player1,_roster.Player2}.Any(f=>f.Moves.Any(m=>m.SourceProgram?.UsesRandom==true)) || sourceObjects?.UsesRandom==true;
        _sourceRandomSeed=sourceRandomSeed??(needsRandom?System.Security.Cryptography.RandomNumberGenerator.GetInt32(1,int.MaxValue):null);
        bool needsTargetPair=new[]{_roster.Player1,_roster.Player2}.Any(f=>f.Moves.Any(m=>m.SourceProgram?.Controllers.Any(c=>c.Kind is "targetstate" or "targetbind")==true));
        if(needsTargetPair && sourceObjects is null)
            throw new ArgumentException("Source TargetState/TargetBind requires a validated recipient/corpus pair.",nameof(sourceObjects));
        if(needsTargetPair || (sourceObjects?.HasBorrowedStates==true || sourceObjects?.HasTargetBinding==true))sourceObjects!.ValidateRootTransfers(_roster);
        bool ordinaryTargetDomain=new[]{_roster.Player1,_roster.Player2}.All(f=>f.Moves.All(m=>
            m.Reversals.Count==0 && m.Throws.Count==0 && m.Projectiles.Count==0 && m.StrikeCapture is null &&
            m.Attacks.All(a=>a.LaunchVelocityY==FixedPoint.Zero && !a.ForceKnockdown && a.LaunchReaction is null)));
        _targetSelection=manageSourceTargetSelection || new[]{_roster.Player1,_roster.Player2}.Any(f=>f.Moves.Any(m=>m.SourceProgram?.UsesTargetConsumers==true)) || sourceObjects?.UsesTargetConsumers==true;
        _manageSourceTargets=manageSourceTargets??(_targetSelection || ordinaryTargetDomain && (sourceObjects is null || sourceObjects.HasHitStateBodies));
        // Turning off Target tracking does not make a different authored get-hit corpus part of this lane.
        if(sourceObjects?.HasOwnMeleeContactFilter==true && (_manageSourceTargets || !ordinaryTargetDomain || sourceObjects.HasHitStateBodies))
            throw new ArgumentException("Own pre-contact NotHitBy requires a melee-only roster without live Targets.",nameof(sourceObjects));
        if(_targetSelection && !_manageSourceTargets)throw new NotSupportedException("Target selection needs the complete live Target domain.");
        if(_manageSourceTargets && !ordinaryTargetDomain)
            throw new NotSupportedException("Live Target semantics for ReversalDef, throws, projectiles, launch/knockdown and custom captures require separate adapters.");
        _useFighterSeparation = stage is null && _roster.FacingGroundSeparation.HasValue;
        _useOriginalPush = _roster.Player1.OriginalPush is not null && _roster.Player2.OriginalPush is not null;
        _wallKnockbackTransfer = _useOriginalPush &&
            _roster.Player1.OriginalPush!.WallKnockbackTransfer &&
            _roster.Player2.OriginalPush!.WallKnockbackTransfer;
        _hasScriptedPause = new[] { _roster.Player1, _roster.Player2 }.Any(fighter => fighter.Moves.Any(move =>
            move.Projectiles.Any(projectile => projectile.Timeline?.RequestPauseOnHit == true)));
        _hasSourcePrograms=_roster.Player1.SourceNeutral is not null || _roster.Player2.SourceNeutral is not null || _roster.Player1.Moves.Any(m=>m.SourceProgram is not null) || _roster.Player2.Moves.Any(m=>m.SourceProgram is not null);
        _stage = stage ?? StageDefinition.CreateDefault(_roster.FacingGroundSeparation);
        training?.Validate();
        _training = training;
        _playRoundEndOutro = playRoundEndOutro;
        if ((_roster.Player1.SourceNeutral?.IsCommon == true || _roster.Player2.SourceNeutral?.IsCommon == true) &&
            (sourceObjects != null || !ordinaryTargetDomain || _roster.Player1.LiteralRoot != null || _roster.Player2.LiteralRoot != null))
            throw new ArgumentException("The common standing host cannot borrow an object, receiver or literal state library.");
        _sourceObjects = sourceObjects;
        if(_sourceObjects?.HasRetainedNeutralOutro==true && (!_playRoundEndOutro || _training is not null))
            throw new ArgumentException("Retained neutral phase requires the ordinary round outro host.");
        if(winnerRoundNumber is <1 or >Match.MatchRules.MaxRoundsAllowed)
            throw new ArgumentOutOfRangeException(nameof(winnerRoundNumber));
        _winnerRoundNumber=winnerRoundNumber;
        _sourceMatch=sourceMatch??new(winnerRoundNumber,0,0,2,Math.Max(5,winnerRoundNumber));_sourceMatch.Validate();
        _nativeOpeningSchedule=_sourceMatch.NativeOpeningPlan;
        if(_nativeOpeningSchedule is not null && _sourceObjects?.RequiresNativeOpeningHost!=true)
            throw new ArgumentException("Native opening schedule needs its explicit source plan.");
        if(_sourceObjects?.RequiresNativePaletteHost==true && (_training is not null || _sourceMatch.TeamRoundAges is null))
            throw new ArgumentException("Native palette identity/topology requires the authoritative ordinary match host.");
        _sourceObjects?.ValidateRoster(_roster);
        if(_sourceObjects?.RequiresSourceGameTime==true && !_sourceMatch.SourceGameTimeBase.HasValue)
            throw new ArgumentException("Authoritative source GameTime requires an explicit match clock origin.");

        for(int seat=0;seat<2;seat++)if(_roster.Fighter(seat).SourceNeutral?.RequiresRootProvider==true){
            if(_sourceObjects is null)throw new ArgumentException("Automatic root entry or mode requires its source provider plan.");
            _sourceObjects.ValidateAutomaticRoster(_roster.Fighter(seat),seat);
        }
    }

    private readonly bool _hasReflection;

    /// <summary>对局双方的角色配置。</summary>
    public FightRoster Roster => _roster;

    private static FixedPoint OpponentBodyDistance(FighterState fighter, FighterState opponent, FixedPoint opponentX,
        FighterDefinition definition, FighterDefinition opponentDefinition)
    {
        if (definition.GroundBodyWidths is not { } own)
            return FixedPoint.Zero;

        int facing = fighter.Facing == Facing.Right ? 1 : -1;
        int opponentFacing = opponent.Facing == Facing.Right ? 1 : -1;
        Int128 distance = ((Int128)opponentX.RawValue - fighter.PositionX.RawValue) * facing;
        GroundBodyWidths? other = opponent.IsAirborne
            ? opponentDefinition.AirBodyWidths ?? opponentDefinition.GroundBodyWidths
            : opponentDefinition.GroundBodyWidths;
        bool opponentFront = (distance >= 0) == (facing != opponentFacing);
        FixedPoint width = (opponentFront ? other?.Front : other?.Back) ?? FighterBoxes.PushboxHalfWidth;
        Int128 opponentEdge = (Int128)width.RawValue * facing * opponentFacing * (opponentFront ? 1 : -1);
        Int128 bodyDistance = distance - own.Front.RawValue + opponentEdge;
        return FixedPoint.FromRaw((long)Int128.Clamp(bodyDistance, long.MinValue, long.MaxValue));
    }

    private bool UsesOrderedGroundHitstunExit(FighterState fighter, int seat) =>
        _roster.Fighter(seat).UseOrderedGroundHitstunExit && fighter.LogicState == FighterLogicState.Hitstun &&
        fighter.StunRemainingFrames == 1 && fighter.HitstopRemainingFrames == 0;

    private static bool CanMoveBeforeGroundHitstunExit(FighterState fighter) =>
        fighter.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching or FighterLogicState.Recovery;

    /// <summary>本模拟使用的场地配置。</summary>
    public StageDefinition Stage => _stage;

    /// <summary>
    /// 逐角色候选：一帧内该角色「识别 → 状态机 → 运动」后的中间结果（Step 私有，
    /// 可变结构体仅供流水线内部组装；最终仍以不可变 <see cref="FighterState"/> 提交）。
    /// </summary>
    private struct FighterCandidate
    {
        public FighterLogicState LogicState;
        public string? MoveId;
        public int PhaseRemainingFrames;
        public RecognitionState Recognition;
        public FixedPoint PositionX;
        public FixedPoint PositionY;
        public FixedPoint VelocityX;
        public FixedPoint GuardWalkMomentum;
        public FixedPoint VelocityY;
        public JumpKind JumpKind;
        public bool AuthoredAirMotion;
        public bool SourceNoAutoTurn;
        public SourceRootNeutralState? PublicWalkCursor;
        public bool AutomaticRootReturn;
        public bool SourceLanding;
        public Facing Facing;
        public bool UpHeld;
        public bool BackHeld;
        public bool DownHeld;
        public int Health;
        public int Power;
        public int StunRemainingFrames;
        public int MoveStartedFrame;
        public bool MoveStartedThisFrame;
        public CommandMatch? StartedMatch;
        public FixedPoint KnockbackFriction;
        public int LandingKnockdownFrames;
        public int LandingWakeupFrames;
        public int MoveElapsedFrames;
        public int CrouchReturnTicks;
        public GroundHitReactionState GroundReaction;
        public int HitstopRemainingFrames;
        public int ProjectileSpawnMask;
        public bool InputFollowUpLatched;
        public FixedPoint FollowUpCarryX;
        public int FollowUpCarryTicks;
        public FixedPoint FollowUpCarryRetention;
        public FixedPoint? HitLaunchGravity;
        public LaunchReactionState? LaunchReaction;
        public bool ProtectWakeup;
        public bool ProtectPersistentRecovery;
        public HitRecoveryState RecoveryAfterHit;
        public int RecoveryProtectionRemainingFrames;
        public bool ProtectGroundStunExit;
        public bool AirAttackUsed;
        public MovementInputState MovementInput;
        public int MovementTicks;
        public bool JumpHyper;
        public int? BufferedJumpHorizontal;
        public RecoveryBufferedInput? RecoveryInput;
        public int MaxModeRemainingFrames;
        public bool MaxModeActivatedThisFrame;

        public readonly bool ProtectsAgainstStrike(FighterState target, bool usePlayerRecoveryRules) =>
            ProtectGroundStunExit || ProtectPersistentRecovery ||
            ProtectWakeup && (!usePlayerRecoveryRules || !target.IsInAirTech);

        /// <summary>是否处于地面可转向状态（站立/蹲下；动作与空中朝向冻结，D72）。</summary>
        public readonly bool CanTurn =>
            LogicState is FighterLogicState.Standing or FighterLogicState.Crouching;
    }

    /// <summary>
    /// 由当前状态与帧输入推进一帧，返回新状态与结果描述。
    /// 传入状态不会被修改；返回值中的 State 一定是新实例。
    /// </summary>
    /// <exception cref="ArgumentNullException">state 为 null。</exception>
    /// <exception cref="InvalidOperationException">输入帧号与状态帧号不匹配；
    /// 或角色状态携带了未配置的招式（配置与状态不匹配，立即失败而非静默修正）。</exception>
    public BattleStepResult Step(BattleState state, FrameInput input)
    {
        ArgumentNullException.ThrowIfNull(state);
        if(_admittedRouteProgram is not null)return StepAdmittedRoute(state,input);
        if(state.SourceAdmittedRoute is not null)throw new ArgumentException("Admitted route checkpoint requires its exclusive source host.");
        if(_rugalOwned is not null)return StepRugalOwned(state,input);
        if(state.Fighters.Any(f=>f.SourceRugalOwnedHost is not null))
            throw new ArgumentException("Source Rugal checkpoint requires its exclusive proven host.");
        if(_ownedBattle!=null)return StepOwnedBattle(state,input);
        if(_actualNeutral is not null)return StepActualNeutral(state,input);
        if(state.Fighters.Any(f=>f.SourceActualNeutralHost is not null))
            throw new ArgumentException("Actual source neutral checkpoint requires its explicit host.");
        if(state.Fighters.Any(f=>f.SourceGuardReaction is not null||f.SourceGroundHitReaction is not null)&&(_normalThrow!=null||_import!=null||_livePair!=null||_hasReflection||ReversalPlan!=null||_hitProbe!=null||_literalSeat!=null))
            throw new ArgumentException("Source guard reaction requires its exclusive ordinary host.");
        // Check before any D/F host can consume, advance or replace a root.
        if (_hasReflection || state.StateVersion == BattleState.StrikeSequenceVersion)
        {
            state.RequireExclusiveSequence(entering: _hasReflection);
            if (state.StateVersion == BattleState.StrikeSequenceVersion && !_hasReflection)
                throw new InvalidOperationException("A sequence checkpoint needs its verified roster.");
            if (state.StateVersion is not (BattleState.CurrentStateVersion or BattleState.StrikeSequenceVersion))
                throw new NotSupportedException("Unverified competing root during reflection.");
        }
        if (ReversalPlan != null) ReversalPlan.Require(state);
        else if (state.Fighter(0).RootReversal != null || state.Fighter(1).RootReversal != null)
            throw new ArgumentException("Root reversal history requires its opt-in plan.");
        if (_hitProbe!=null) _hitProbe.RequireFrame(state,input);
        else if (state.Fighter(0).HitContext!=null || state.Fighter(1).HitContext!=null)
            throw new ArgumentException("Receiver audit checkpoint requires its isolated host.");
        if (_literalSeat is int seat)
            _roster.Fighter(seat).LiteralRoot!.RequireFrame(state,seat,input);
        else if (state.Fighter(0).SourceLiteral != null || state.Fighter(1).SourceLiteral != null)
            throw new ArgumentException("Literal root checkpoint requires its opted-in roster.");
        if (state.ImportedThrow != null && state.RootThrow != null ||
            state.NormalThrow != null && (state.ImportedThrow != null || state.RootThrow != null))
            throw new ArgumentException("Multiple owners of the same root throw.");
        if (_normalThrow!=null) return _normalThrow.Step(state,input);
        if (state.NormalThrow!=null)
            throw new NotSupportedException("Normal throw states require their hidden simulator.");
        if (_import != null) return StepImported(state, input);
        if (state.ImportedThrow != null)
            throw new NotSupportedException("Imported root states require their linked simulator.");
        if (_livePair != null) return StepLive(state, input);
        if (state.RootThrow != null)
            throw new NotSupportedException("The hidden root match requires its own simulator.");
        return StepOrdinary(state, input);
    }

    private BattleStepResult StepOrdinary(BattleState state, FrameInput input)
    {
        state=InitializeSourceGameTime(InitializeSourceRandom(state));
        var random=state.SourceRandom is {} seed?new SourceRandomFrame(seed):null;
        var result=CommitSourceRandom(StepWithSourceRandom(state,input,random),random);
        if (ReversalPlan != null && (state.SuperPause.IsActive || state.ScriptedPause.IsActive))
            result = AdvanceCommandStop(ReversalPlan, state, input, result);
        ReversalPlan?.Require(result.State);
        var nativeOpening=state.SourceOpening is {NativeRootExecution:true}?state.SourceOpening:null;
        if(!state.SourceGameTimeBase.HasValue && nativeOpening is null)return result;
        var next=result.State with {SourceGameTimeBase=state.SourceGameTimeBase,
            SourceOpening=nativeOpening??result.State.SourceOpening};
        next.ValidateSourceGameTime();
        return new(result.FrameBefore,result.FrameAfter,result.Input,next,result.Contacts,result.Events,result.EventAnchors,
            result.ContactBoxes,result.ObjectContacts,result.TargetAcquisitions);
    }

    private static BattleStepResult CommitSourceRandom(BattleStepResult result,SourceRandomFrame? random)=>
        random is null?result:new(result.FrameBefore,result.FrameAfter,result.Input,result.State with {SourceRandom=random.State},
            result.Contacts,result.Events,result.EventAnchors,result.ContactBoxes,result.ObjectContacts,result.TargetAcquisitions);

    private BattleStepResult StepWithSourceRandom(BattleState state,FrameInput input,SourceRandomFrame? random)
    {
        ArgumentNullException.ThrowIfNull(state);
        state=InitializeNativeRootRound(state);
        SourceEntryLifeState.ValidateRound(state);
        for(int seat=0;seat<2;seat++){
            if(state.Fighter(seat).SourceLocalPaletteFx is not null &&
                (_sourceObjects?.HasRootPalette(seat)!=true || state.SourceObjects is null))
                throw new ArgumentException("Source local PalFX checkpoint requires its bound root plan.");
            if(state.SuperPause.IsActive && state.SuperPause.Initiator==seat && state.SuperPause.MovetimeRemaining>0 &&
               _sourceObjects?.HasRootPalette(seat)==true)
                throw new ArgumentException("Movable own SuperPause root PalFX writer phase is unproved.");
            var f=state.Fighter(seat);var nativeEntry=_sourceObjects?.NativeEntry(seat);
            if((_sourceObjects?.HasNativeEntryLife==true)!=(f.SourceEntryLife is not null) || f.SourceEntryLife is {} life &&
                (_sourceMatch.EntryLifeRules is not {} rules || rules.RedLifeEnabled!=life.RedLifeEnabled || rules.LifeShare!=life.LifeShare))
                throw new ArgumentException("Missing or mismatched ordinary opening life context.");
            f.SourceEntryLife?.Validate(f.MaxHealth);
            if(f.PendingNativeRoundAir!=((state.Frame==0)?nativeEntry?.FirstAnimation:null))
                throw new ArgumentException("Mismatched native 5900 selection and owner.");
            if(f.PendingNativeRoundAir.HasValue!=(f.PendingNativeRoundContext is not null) || f.PendingNativeRoundContext is {} key &&
                (_training is not null || !key.IsValid || _sourceMatch.TeamRoundAges is not {} actual || key.RoundNumber!=_sourceMatch.RoundNumber ||
                 key.P1SideAge!=actual.P1 || key.P2SideAge!=actual.P2))
                throw new ArgumentException("Selected native entry requires its original ordinary team-side round.");
            if(f.PendingNativeRoundAir.HasValue && (_sourceMatch.TeamRoundAges is null || state.PendingThrow is not null ||
                state.ScriptedPause.IsActive || state.SuperPause.IsActive || IsMaxActivationScreenFrozen(_roster,state) ||
                state.Round.IsFinished || state.RoundOutro.IsActive || f.HitstopRemainingFrames!=0 || f.LogicState!=FighterLogicState.Standing ||
                f.MoveId is not null || f.SourceAction is not null || f.SourceNeutral is not null || f.Health<=0 ||
                f.PositionY!=FixedPoint.Zero || f.VelocityX!=FixedPoint.Zero || f.VelocityY!=FixedPoint.Zero))
                throw new ArgumentException("Native entry needs the proved unpaused, immobile live root birth.");
        }
        if(_sourceObjects?.RequiresNativeOpeningHost==true && state.SourceOpening?.NativeRootExecution!=true)
            throw new ArgumentException("Authored ctrl=0 native entry requires its retained real opening host schedule.");
        if(state.SourceOpening?.NativeRootExecution!=true && state.Fighters.Any(f=>f.SourceNeutral?.NativeOpeningExitReceipt is not null||f.SourceNeutral?.NativeOpeningBranchReceipt is not null))
            throw new ArgumentException("Source opening transfer receipt needs its actual native opening host.");
        SourceRootNeutralState?[]? nativeBoundarySeeds=null;
        if(state.SourceOpening is {NativeRootExecution:true} nativeOpening){
            RequireNativeOpeningContext(nativeOpening,state);
            if(state.Frame<nativeOpening.TotalTicks)return StepNativeOpening(state,input,nativeOpening,random);
            state=EnterPlayableNativeStanding(state,nativeOpening,out nativeBoundarySeeds) with {SourceOpening=null}; // wrapper retains the actual host receipt
        }
        if(RequiresTeamOpening) {
            if(_training is not null || _sourceMatch.TeamRoundAges is null)
                throw new ArgumentException("Source pre-intro gameplay requires its authoritative team-side match context.");
            if(state.Frame==0)
                throw new ArgumentException("Source pre-intro requires the explicit match opening timeline before the first live tick.");
        }
        if(state.SourceOpening is {} opening){
            RequireTeamOpeningContext(opening,state);
            if(state.Frame!=opening.TotalTicks)
                throw new ArgumentException("Source pre-intro timeline must finish before live gameplay.");
            state=state with {SourceOpening=null};
        }
        if(!state.Round.IsFinished)_sourceObjects?.RequireOpeningPalette(state);
        SourceTargetRelations.Validate(state);
        if(_sourceObjects?.HasTargetBinding==true) {
            if(state.SuperPause.MovetimeRemaining>0)
                throw new NotSupportedException("TargetBind does not yet admit an independently moving root during SuperPause.");
            BattleCheckpoint.ValidateBindings(state);
        }
        if(_targetSelection && state.Frame!=0 && state.SourceTargetSelection!=true)throw new NotSupportedException("Legacy checkpoint has no Target selection metadata.");
        if(!_targetSelection && state.SourceTargetSelection is not null)throw new NotSupportedException("Target selection checkpoint needs its enabled mode.");
        if(!_manageSourceTargets && state.SourceTargets is not null)throw new ArgumentException("Target checkpoint requires its live relationship mode.");
        if(!_recordTargetAcquisitions) {
            if(state.TargetAcquisitions is not null)
                throw new ArgumentException("Acquisition checkpoint requires its experimental recording mode.");
            return FinishTargetEnvelope(state,StepCore(state,input,_targetSelection?new SourceTargetFrame(state,PreparedTargetRows(state),_stage.GroundY,_sourceObjects):null,random,nativeBoundarySeeds));
        }
        if(state.TargetAcquisitions is null && state.Frame != 0)
            throw new ArgumentException("Acquisition recording must begin with a fresh round or its complete checkpoint.");
        state.TargetAcquisitions?.Validate(state.Frame);
        var step=FinishTargetEnvelope(state,StepCore(state,input,_targetSelection?new SourceTargetFrame(state,PreparedTargetRows(state),_stage.GroundY,_sourceObjects):null,random,nativeBoundarySeeds));
        var archive=(state.TargetAcquisitions??new TargetAcquisitionState([])).Append(step.TargetAcquisitions);
        archive.Validate(step.State.Frame);
        var committed=step.State with {TargetAcquisitions=archive};
        return new(step.FrameBefore,step.FrameAfter,step.Input,committed,step.Contacts,step.Events,
            step.EventAnchors,step.ContactBoxes,step.ObjectContacts,step.TargetAcquisitions);
    }

    private BattleStepResult StepCore(BattleState state, FrameInput input,SourceTargetFrame? targets,SourceRandomFrame? random,SourceRootNeutralState?[]? nativeBoundarySeeds)
    {
        ArgumentNullException.ThrowIfNull(state);
        var sourceGuardAdvance=PrepareSourceGuardReaction(state,input);
        var sourceGroundAdvance=PrepareSourceGroundHit(state,input);
        if ((state.RoundOutro.WinnerTick.HasValue || state.RoundOutro.SelectorDomain) &&
            (!_playRoundEndOutro || _sourceObjects is null || state.RoundOutro.SelectorDomain && _training is not null))
            throw new ArgumentException("Winner presentation checkpoint requires its opted-in plan and round mode.");
        if (state.SourceObjects is not null && _sourceObjects is null)
            throw new ArgumentException("Source object checkpoint needs its authored plan.");
        _sourceObjects?.ValidateStart(state.SourceObjects,state.Frame);
        _sourceObjects?.ValidateWinnerOutro(state);
        if(state.RoundOutro.SourceExit is {} sourceExit && (!_playRoundEndOutro || _training is not null || _sourceObjects?.RoundExit is null || sourceExit.MatchOver!=_sourceMatch.WillEnd(state.RoundOutro.Outcome)))
            throw new ArgumentException("Source round exit checkpoint does not match its match rules and verdict.");
        for (int seat = 0; seat < state.Fighters.Count; seat++)
        {
            FighterState fighter = state.Fighters[seat];
            if(_roster.Fighter(seat).SourceNeutral is {HasPublicCrouch:true} &&
                fighter.LogicState==FighterLogicState.Crouching && fighter.SourceNeutral?.State is not (10 or 11) && fighter.SourceNeutral?.CommonGuardCursor is null)
                throw new ArgumentException("Public crouch checkpoint lost its source owner.");
            if(_roster.Fighter(seat).SourceNeutral is {HasAuthoredJump:true} &&
                fighter.LogicState==FighterLogicState.PreJump && fighter.SourceNeutral?.State!=40)
                throw new ArgumentException("Authored preparation checkpoint lost its source owner.");
            if(fighter.SourceNeutral is {} idle) {
                var neutral=_roster.Fighter(seat).SourceNeutral??throw new ArgumentException("Root-neutral checkpoint requires its source definition.");
                neutral.Validate(idle);
                // A techable legacy PendingThrow is an input/freeze window, not
                // a positional bind. Preserve the immobile standing owner until
                // the real throw (or a separate ThrowLock) changes its state.
                if(!neutral.AdmitsMotion(fighter))
                    throw new ArgumentException("Root-neutral checkpoint is outside the immobile standing domain.");
            }
            if (_hasSourcePrograms && fighter.SourceAction is {MoveId:not null} source && source.MoveId==fighter.MoveId &&
                source.StartedFrame==fighter.MoveStartedFrame)
                _roster.Fighter(seat).FindMoveById(fighter.MoveId)?.SourceProgram?.ValidateCapture(source,fighter.MoveElapsedFrames);
            if (_hasReflection)
            {
                CheckSequence(state, seat);
                if (fighter.PendingReturn is { } debit && _roster.Fighter(debit.Owner).Sequence is { } origin &&
                    (debit.MoveId != origin.MoveId || debit.Damage != Math.Min(fighter.Health, MeasuredReturnPayload(debit.Owner, origin))))
                    throw new InvalidOperationException("Unexpected measured return debit.");
            }
            if (fighter.ReflectionHelper is { } sensor)
            {
                var profile = ReturnDefinition(seat, sensor.SourceMoveId).ReflectionHelper!;
                if (sensor.Time > (sensor.Returning ? profile.ReturnFrames : profile.ListeningFrames))
                    throw new InvalidOperationException("Reflection clock exceeds the configured duration.");
            }
            if (fighter.HitDefPayloads is not { } retained)
                continue;
            MoveDefinition? move = _roster.Fighter(seat).FindMoveById(fighter.MoveId!);
            foreach (var payload in retained.Payloads)
            {
                AttackDefinition? attack = move?.Attacks.FirstOrDefault(a => a.RetainedHitDef?.Identity == payload.Identity);
                if (attack?.RetainedHitDef is not { } execution || !execution.Ticks.Contains(payload.ExecutedTick) ||
                    payload.Damage is null || payload.GuardDamage is null ||
                    attack.DynamicDamage is null && payload.Damage != (payload.Counter ? attack.CounterDamage ?? attack.Damage : attack.Damage) ||
                    attack.DynamicGuardDamage is null && payload.GuardDamage != attack.GuardDamage)
                    throw new InvalidOperationException("Retained HitDef snapshot does not match the configured controller.");
            }
        }

        if (input.Frame != state.Frame)
        {
            throw new InvalidOperationException(
                $"输入帧号({input.Frame})与当前状态帧号({state.Frame})不一致；" +
                "输入必须在状态帧号上提交，以保证重放可复现。");
        }

        int frameAfter = state.Frame + 1;
        if((state.SourceAttackSampleMask!=0 || state.SourceObjects!=null) &&
           (state.SourceAttackSampleMask!=(_sourceObjects?.BufferedRootSeatMask??0) || state.SourceClockMask!=(_sourceObjects?.ClockedRootSeatMask??0)))
            throw new ArgumentException("Source command sample domain does not match the configured plan.");

        // 回合终局演出（可选）：KO 成立后锁住双方输入并让当前动作继续完成。
        // 演出状态本身属于 BattleState.RoundOutro（权威快照），模拟器实例不保存计时。
        bool roundOutroPending = state.RoundOutro.IsActive ||
            (_playRoundEndOutro && !state.Round.IsFinished &&
                (state.Fighters[0].Health == 0 || state.Fighters[1].Health == 0));
        FrameInput winnerPhaseInput=input;
        if (roundOutroPending)
            input = new FrameInput(input.Frame, InputBits.None, InputBits.None);

        // ── 终局冻结（D89）：帧号照常前进，角色、回合状态与事件逐位不变。
        //    选择「允许 Step 但冻结」而非「禁止 Step」：BattleSession 的
        //    「Frame − 初始帧 == TotalSteps」不变量与 Godot 的正常 Advance 调用都不需要特判，
        //    终局不会让游戏进入异常/故障状态，也不会重复产生 KO 事件。
        if (state.Round.IsFinished)
        {
            var frozen = new BattleState(frameAfter, state.Fighters, state.StateVersion, state.Round,
                state.Projectiles, state.NextProjectileId, state.RoundTimerRemainingFrames,
                roundOutro: state.RoundOutro, sourceObjects: state.SourceObjects);
            return new BattleStepResult(state.Frame, frameAfter, input, frozen);
        }

        // Collect source input even under stops; -2 readers still follow their own
        // execution eligibility. Do not borrow action matches or their consumed flags.
        if(_sourceObjects?.UsesBufferedRootCommand==true)
            state=SampleSourceRootCommands(state,input,roundOutroPending);
        // The existing hard deadline takes precedence even over a restored scripted pause.
        if (state.ScriptedPause.IsActive &&
            !(state.RoundOutro.SourceExit is not null ? SourceExitForced(state) : (state.RoundOutro.WinnerTick.HasValue || state.RoundOutro.SelectorDomain) && state.RoundOutro.ExpiredAt(state.Frame)))
        {
            var fighters = new FighterState[2];
            for (int seat = 0; seat < fighters.Length; seat++)
            {
                FighterState fighter = state.Fighter(seat);
                FighterDefinition definition = _roster.Fighter(seat);
                int? actionFrames = _roster.ActionBufferFramesFor(seat);
                InputBits bits = input.ForPlayer(seat);
                RelativeInput resolved = DirectionResolver.Resolve(bits, fighter.Facing);
                RecognitionState recognition = fighter.RecognitionState.AdvanceForRoster(_roster.FrozenReplayInputs, bits, fighter.Facing,
                    state.Frame, seat, definition.Commands, useCommandPriority: definition.UseCommandPriority,
                    inHitPause: fighter.HitstopRemainingFrames > 0, globalPaused: true,
                    inMaxActivationPause: IsMaxActivationScreenFrozen(_roster, state),
                    keepMaxActivationInputs: true, actionBufferFrames: actionFrames,
                    actionInputLocked: actionFrames.HasValue, airActionInputLocked: actionFrames.HasValue,
                    sourceHistory: UsesSourceHistory);
                RecoveryBufferedInput? recoveryInput = roundOutroPending ? null :
                    RecoveryInputCapture.Observe(fighter, definition, actionFrames, recognition, resolved, state.Frame);
                fighters[seat] = fighter with
                {
                    Recognition = recognition,
                    RecoveryInput = recoveryInput,
                    MovementInput = TrackRecoveryMovementDuringPause(fighter, actionFrames, resolved, state.Frame) is { } tracked
                        ? RecoveryInputCapture.ConsumeCapturedBackDash(tracked, recoveryInput, state.Frame) : null,
                    // MAX 计时（E1）是 20 秒墙钟：脚本化全场暂停也占一个已提交逻辑帧。
                    MaxModeRemainingFrames = Math.Max(0, fighter.MaxModeRemainingFrames - 1),
                };
            }
            var reasons = SourceObjectPause.Scripted |
                (state.SuperPause.IsActive?SourceObjectPause.Super:SourceObjectPause.None) |
                (IsMaxActivationScreenFrozen(_roster,state)?SourceObjectPause.MaxActivation:SourceObjectPause.None);
            var pausedObjects=state.RoundOutro.SourceExit is not null ? _sourceObjects!.AdvancePaused(state,fighters,input,reasons,_stage,random:random) : (state.RoundOutro.WinnerTick.HasValue || state.RoundOutro.SelectorDomain) ? state.SourceObjects :
                _sourceObjects?.AdvancePaused(state,fighters,input,reasons,_stage,random:random)??state.SourceObjects;
            var frozen = new BattleState(frameAfter, fighters, pausedObjects?.PhaseModel==true?BattleState.SourceObjectPhasesVersion:pausedObjects?.Explods is not null?BattleState.SourceExplodsVersion:state.StateVersion, state.Round,
                state.Projectiles, state.NextProjectileId, state.RoundTimerRemainingFrames, state.PendingThrow,
                ReversalPlan != null ? AdvanceRootPause(state.ScriptedPause) :
                    state.ScriptedPause with { IsActive = false, BufferSourceCommandsThisTick=false }, state.ThrowLock,
                AdvanceSuperPause(state.SuperPause), state.RoundOutro, pausedObjects);
            return new BattleStepResult(state.Frame, frameAfter, input, frozen);
        }

        // ── 第 1-2 阶段：逐角色「识别 → 状态机 → 运动」──
        Int128 separation = (Int128)state.Fighters[0].PositionX.RawValue - state.Fighters[1].PositionX.RawValue;
        FixedPoint opponentDistance = FixedPoint.FromRaw((long)Int128.Min(Int128.Abs(separation), long.MaxValue));
        if(state.RoundOutro.IsActive && _sourceObjects?.HasResultBankHosts==true &&
           !state.SuperPause.IsActive && !state.ScriptedPause.IsActive && !IsMaxActivationScreenFrozen(_roster,state))
            state=WithSourceObjectDomain(state,_sourceObjects.PrepareWinnerIntegerGlobals(state),state.StateVersion);
        var effectFrame=_sourceObjects is null?null:new SourceExplodFrame(state.SourceObjects?.Explods,state);
        var receiver=_hitProbe?.Begin(state,input);
        RootAction[]? roots = ReversalPlan == null ? null :
            [new(ReversalPlan, state, input, 0), new(ReversalPlan, state, input, 1)];
        ScriptedPauseState? rootPause = null;
        var globalFrame=!roundOutroPending && !state.SuperPause.IsActive && !IsMaxActivationScreenFrozen(_roster,state) ?
            _sourceObjects?.BeginGlobals(state,input,_sourceMatch.TeamRoundAges,effectFrame,_sourceMatch.RoundNumber):null;
        if(globalFrame?.EntryRoots is {} entryRoots)state=WithSourceObjectDomain(state,state.SourceObjects!,state.StateVersion,entryRoots);
        var candidates = new FighterCandidate[state.Fighters.Count];
        var frozenThisFrame = new bool[candidates.Length];
        SuperPauseState? superPauseRequest = null;
        SourceLiteralState? literalNext=null;
        // Authored ground-hitstun exits see an idle opponent's current tick of movement.
        bool secondActsFirst = UsesOrderedGroundHitstunExit(state.Fighters[0], 0) &&
            CanMoveBeforeGroundHitstunExit(state.Fighters[1]);
        for (int turn = 0; turn < candidates.Length; turn++)
        {
            int i = secondActsFirst ? 1 - turn : turn;
            FighterState fighter = state.Fighters[i];
            FighterDefinition definition = _roster.Fighter(i);
            InputBits bits = input.ForPlayer(i);
            int? actionFrames = _roster.ActionBufferFramesFor(i);

            // ── SuperPause（E2）：对手冻结；发起方在 movetime 内继续推进。
            //    继续采样输入，只在恢复后按原规则消费，不推进招式、移动或 Hitstop。
            bool superFrozen = state.SuperPause.Frozen(i);
            // A script-controlled body also skips free movement and consumption,
            // but retains ordinary recognition clocks outside SuperPause.
            if (superFrozen || fighter.SequenceReaction is { Landing:<0 } || SequenceGuard(state,i,bits))
            {
                RelativeInput pausedInput = DirectionResolver.Resolve(bits, fighter.Facing);
                RecognitionState pausedRecognition = fighter.RecognitionState.AdvanceForRoster(_roster.FrozenReplayInputs,
                    bits, fighter.Facing, state.Frame, i, definition.Commands,
                    useCommandPriority: definition.UseCommandPriority, inHitPause: superFrozen, globalPaused: superFrozen,
                    inSuperPause: superFrozen, keepMaxActivationInputs: true,
                    actionBufferFrames: actionFrames,
                    actionInputLocked: actionFrames.HasValue, airActionInputLocked: actionFrames.HasValue,
                    sourceHistory: UsesSourceHistory);
                RecoveryBufferedInput? pausedRecoveryInput = roundOutroPending ? null : RecoveryInputCapture.Observe(
                    fighter, definition, actionFrames, pausedRecognition, pausedInput, state.Frame);
                candidates[i] = new FighterCandidate
                {
                    LogicState = fighter.LogicState,
                    MoveId = fighter.MoveId,
                    PhaseRemainingFrames = fighter.PhaseRemainingFrames,
                    Recognition = pausedRecognition,
                    InputFollowUpLatched = fighter.InputFollowUpLatched,
                    FollowUpCarryX = fighter.FollowUpCarryX,
                    FollowUpCarryTicks = fighter.FollowUpCarryTicks,
                    FollowUpCarryRetention = fighter.FollowUpCarryRetention,
                    RecoveryInput = pausedRecoveryInput,
                    PositionX = fighter.PositionX,
                    PositionY = fighter.PositionY,
                    VelocityX = fighter.VelocityX,
                    GuardWalkMomentum = fighter.GuardWalkMomentum,
                    VelocityY = fighter.VelocityY,
                    JumpKind = fighter.JumpKind,
                    AuthoredAirMotion = fighter.AuthoredAirMotion,
                    Facing = fighter.Facing,
                    UpHeld = fighter.UpHeldLastFrame,
                    BackHeld = pausedInput.Back,
                    DownHeld = pausedInput.Down,
                    Health = fighter.Health,
                    Power = fighter.Power,
                    StunRemainingFrames = fighter.StunRemainingFrames,
                    MoveStartedFrame = fighter.MoveStartedFrame,
                    MoveElapsedFrames = fighter.MoveElapsedFrames,
                    CrouchReturnTicks = fighter.CrouchReturnTicks,
                    GroundReaction = fighter.GroundReaction,
                    MoveStartedThisFrame = false,
                    KnockbackFriction = fighter.KnockbackFriction,
                    LandingKnockdownFrames = fighter.LandingKnockdownFrames,
                    LandingWakeupFrames = fighter.LandingWakeupFrames,
                    HitstopRemainingFrames = fighter.HitstopRemainingFrames,
                    ProjectileSpawnMask = fighter.ProjectileSpawnMask,
                    HitLaunchGravity = fighter.HitLaunchGravity,
                    LaunchReaction = fighter.LaunchReaction,
                    RecoveryAfterHit = fighter.RecoveryAfterHit,
                    ProtectWakeup = ProtectsRecovery(fighter.LaunchReaction),
                    AirAttackUsed = fighter.AirAttackUsed,
                    MovementInput = RecoveryInputCapture.ConsumeCapturedBackDash(
                        TrackRecoveryMovementDuringPause(fighter, actionFrames, pausedInput, state.Frame) ?? MovementInputState.Initial,
                        pausedRecoveryInput, state.Frame),
                    MovementTicks = fighter.MovementTicks,
                    JumpHyper = fighter.JumpHyper,
                    BufferedJumpHorizontal = fighter.PreJumpBufferedHorizontal,
                    MaxModeRemainingFrames = fighter.MaxModeRemainingFrames,
                };
                frozenThisFrame[i] = true;
                continue;
            }

            // ── 命中停顿（08A/D96）：本帧<b>整体冻结</b>——动作阶段、硬直计时、击退衰减、
            //    空中积分、取消窗口全部停摆；只有输入识别照常推进（缓冲不丢失、不消费）。
            //    N 帧停顿 = 冻结后续 N 个逻辑帧，第 N+1 帧恢复（计数器逐帧 −1）。
            if (fighter.HitstopRemainingFrames > 0 || state.PendingThrow is not null)
            {
                RelativeInput frozenInput = DirectionResolver.Resolve(bits, fighter.Facing);
                RecognitionState frozenRecognition = fighter.RecognitionState.AdvanceForRoster(_roster.FrozenReplayInputs,
                    bits, fighter.Facing, state.Frame, i, definition.Commands,
                    useCommandPriority: definition.UseCommandPriority, inHitPause: fighter.HitstopRemainingFrames > 0,
                    keepMaxActivationInputs: true, actionBufferFrames: actionFrames,
                    actionInputLocked: actionFrames.HasValue, airActionInputLocked: actionFrames.HasValue,
                    sourceHistory: UsesSourceHistory);

                RecoveryBufferedInput? frozenRecoveryInput = roundOutroPending ? null : RecoveryInputCapture.Observe(
                    fighter, definition, actionFrames, frozenRecognition, frozenInput, state.Frame);
                candidates[i] = new FighterCandidate
                {
                    LogicState = fighter.LogicState,
                    MoveId = fighter.MoveId,
                    PhaseRemainingFrames = fighter.PhaseRemainingFrames,
                    Recognition = frozenRecognition,
                    InputFollowUpLatched = !roundOutroPending && (fighter.InputFollowUpLatched ||
                        state.PendingThrow is null && definition.FindMoveByIdOrNull(fighter.MoveId)?.InputFollowUp is { } frozenRoute &&
                        frozenRoute.Captures(fighter.RecognitionState, frozenRecognition, state.Frame,
                            fighter.MoveElapsedFrames, fighter.MoveStartedFrame)),
                    FollowUpCarryX = fighter.FollowUpCarryX,
                    FollowUpCarryTicks = fighter.FollowUpCarryTicks,
                    FollowUpCarryRetention = fighter.FollowUpCarryRetention,
                    RecoveryInput = frozenRecoveryInput,
                    PositionX = fighter.PositionX,
                    PositionY = fighter.PositionY,
                    VelocityX = fighter.VelocityX,
                    GuardWalkMomentum = fighter.GuardWalkMomentum,
                    VelocityY = fighter.VelocityY,
                    JumpKind = fighter.JumpKind,
                    AuthoredAirMotion = fighter.AuthoredAirMotion,
                    Facing = fighter.Facing,
                    UpHeld = fighter.UpHeldLastFrame,
                    // 防御资格仍按本帧输入解析（停顿不额外授予/剥夺防御）。
                    BackHeld = frozenInput.Back,
                    DownHeld = frozenInput.Down,
                    Health = fighter.Health,
                    Power = fighter.Power,
                    StunRemainingFrames = fighter.StunRemainingFrames,
                    MoveStartedFrame = fighter.MoveStartedFrame,
                    MoveElapsedFrames = fighter.MoveElapsedFrames,
                    CrouchReturnTicks = fighter.CrouchReturnTicks,
                    GroundReaction = fighter.GroundReaction,
                    MoveStartedThisFrame = false,
                    KnockbackFriction = fighter.KnockbackFriction,
                    LandingKnockdownFrames = fighter.LandingKnockdownFrames,
                    LandingWakeupFrames = fighter.LandingWakeupFrames,
                    HitstopRemainingFrames = Math.Max(0, fighter.HitstopRemainingFrames - 1),
                    ProjectileSpawnMask = fighter.ProjectileSpawnMask,
                    HitLaunchGravity = fighter.HitLaunchGravity,
                    LaunchReaction = fighter.LaunchReaction,
                    RecoveryAfterHit = fighter.RecoveryAfterHit,
                    ProtectWakeup = ProtectsRecovery(fighter.LaunchReaction),
                    AirAttackUsed = fighter.AirAttackUsed,
                    MovementInput = RecoveryInputCapture.ConsumeCapturedBackDash(
                        fighter.Movement.Advance(frozenInput, state.Frame), frozenRecoveryInput, state.Frame),
                    MovementTicks = fighter.MovementTicks,
                    JumpHyper = fighter.JumpHyper,
                    BufferedJumpHorizontal = fighter.PreJumpBufferedHorizontal,
                    MaxModeRemainingFrames = fighter.MaxModeRemainingFrames,
                };
                if (roots?[i].Interrupt == true)
                {
                    // Selection retires the old attack now. Do not initialize
                    // the destination or advance its inherited animation yet.
                    candidates[i].LogicState = fighter.IsAirborne ? FighterLogicState.Airborne : FighterLogicState.Standing;
                    candidates[i].MoveId = null;
                    candidates[i].MoveStartedFrame = -1;
                    candidates[i].MoveElapsedFrames = candidates[i].PhaseRemainingFrames = 0;
                }
                frozenThisFrame[i] = true;
                continue;
            }

            // 1) 指令识别（D55）：纯函数推进，朝向取「帧开始状态」（D46）。
            RecognitionState recognition = fighter.RecognitionState.AdvanceForRoster(_roster.FrozenReplayInputs,
                bits, fighter.Facing, state.Frame, i, definition.Commands,
                useCommandPriority: definition.UseCommandPriority,
                keepMaxActivationInputs: StillActionLocked(fighter), actionBufferFrames: actionFrames,
                actionInputLocked: actionFrames.HasValue && StillActionLocked(fighter),
                airActionInputLocked: actionFrames.HasValue &&
                    (fighter.LogicState is not (FighterLogicState.Airborne or FighterLogicState.PreJump) ||
                        fighter.AirAttackUsed),
                sourceHistory: UsesSourceHistory);
            // 终局演出：不再消费任何已缓冲指令，只让当前动作/受击继续推进。
            if (roundOutroPending || definition.SourceNeutral is { IsCommon: true } common &&
                !common.AllowsCommonInput(fighter, state.Frame, bits))
                recognition = recognition.WithoutBufferedResults();

            // 2) 动作状态机 + 起跳 + 指令消费（D58/D60/D67/D68）；硬直倒计时（D78）。
            bool commonLocked = definition.SourceNeutral?.IsCommon == true &&
                (fighter.IsInMove || fighter.SourceNeutral?.State == 52);
            RelativeInput resolved = commonLocked ? default : DirectionResolver.Resolve(bits, fighter.Facing);
            MovementInputState movementInput = fighter.Movement.Advance(resolved, state.Frame);
            RecoveryBufferedInput? recoveryInput = roundOutroPending ? null :
                RecoveryInputCapture.Observe(fighter, definition, actionFrames, recognition, resolved, state.Frame);
            movementInput = RecoveryInputCapture.ConsumeCapturedBackDash(movementInput, recoveryInput, state.Frame);

            if (fighter.LaunchReaction is not null)
            {
                // The source recovery controller owns movement until control returns on the next tick.
                GroundTechProfile? groundTech = fighter.LaunchReaction.Value.Profile.GroundTech;
                InputBits groundButtons = groundTech?.Buttons ?? (InputBits.LightPunch | InputBits.LightKick);
                bool techPressed = groundTech is not null &&
                    PlayerHitRecovery.Pressed(groundTech, bits, fighter.RecognitionState.HeldAttacks);
                AirTechProfile? airTech = fighter.LaunchReaction.Value.Profile.AirTech;
                bool airPressed = airTech is not null && (bits & airTech.Buttons) == airTech.Buttons &&
                    (bits & ~fighter.RecognitionState.HeldAttacks & airTech.Buttons) != 0;
                FighterState reaction = ScriptedLaunchLanding.Advance(fighter, techPressed, airPressed,
                    resolved.Forward ? (int)fighter.Facing : resolved.Back ? -(int)fighter.Facing : 0,
                    includeDescendingTransitions: _roster.UsePlayerRecoveryRules);
                // Historical CMD results expired on their own clock after a successful tech.
                if (!_roster.FrozenReplayInputs &&
                    reaction.LaunchReaction is { Phase: LaunchReactionPhase.AirTech or LaunchReactionPhase.Tech } techTrigger &&
                    fighter.LaunchReaction?.Phase != techTrigger.Phase)
                    recognition = recognition.WithTechInputConsumed(
                        techTrigger.Phase == LaunchReactionPhase.AirTech ? airTech!.Buttons : groundButtons);
                candidates[i] = new FighterCandidate
                {
                    LogicState = reaction.LogicState,
                    Recognition = recognition,
                    PositionX = reaction.PositionX,
                    PositionY = reaction.PositionY,
                    VelocityX = reaction.VelocityX,
                    VelocityY = reaction.VelocityY,
                    JumpKind = reaction.JumpKind,
                    Facing = reaction.Facing,
                    UpHeld = resolved.Up,
                    BackHeld = resolved.Back,
                    DownHeld = resolved.Down,
                    Health = reaction.Health,
                    Power = fighter.Power,
                    StunRemainingFrames = reaction.StunRemainingFrames,
                    MoveStartedFrame = -1,
                    LandingKnockdownFrames = reaction.LandingKnockdownFrames,
                    LandingWakeupFrames = reaction.LandingWakeupFrames,
                    HitLaunchGravity = reaction.HitLaunchGravity,
                    LaunchReaction = reaction.LaunchReaction,
                    ProtectWakeup = RecoveryProtectionForTick(fighter.LaunchReaction, reaction.LaunchReaction),
                    AirAttackUsed = reaction.LogicState.IsAirborneLike() && fighter.AirAttackUsed,
                    MovementInput = fighter.Movement.Advance(resolved, state.Frame),
                    MovementTicks = 0,
                    JumpHyper = false,
                    MaxModeRemainingFrames = reaction.MaxModeRemainingFrames,
                };
                continue;
            }

            // 动作有效经过帧数（D96）：帧开始时已在招式中 → 上一帧值 + 1；
            // 本帧发动/取消时由状态机返回 0（新实例）。
            int moveElapsed = fighter.IsInMove ? fighter.MoveElapsedFrames + 1 : 0;            int opponentSeat = 1 - i;
            FighterState opponent = state.Fighters[opponentSeat];
            bool orderedGroundHitstunExit = UsesOrderedGroundHitstunExit(fighter, i);
            FixedPoint opponentX = orderedGroundHitstunExit && turn > 0 && CanMoveBeforeGroundHitstunExit(opponent)
                ? candidates[opponentSeat].PositionX : opponent.PositionX;
            // During the observed near/far normal selection P1 has already
            // retreated when P2 measures the body gap. Do not move P1 twice.
            if (definition.Sequence != null && i == 1 && turn == 1 && bits == InputBits.HeavyPunch &&
                fighter.LogicState == FighterLogicState.Standing && opponent.LogicState == FighterLogicState.Standing &&
                candidates[opponentSeat].BackHeld)
                opponentX = candidates[opponentSeat].PositionX;
            bool airAttackUsed = fighter.AirAttackUsed;

            var objectChoices=!roundOutroPending ? _sourceObjects?.CommandCandidates(state,i,definition) : null;
            var priorityRecognition=objectChoices is null ? recognition : recognition.WithStepObjectCandidates(objectChoices);
            var sourceGate=!roundOutroPending?_sourceObjects?.CommandGate(state,i,globalFrame):null;
            if(sourceGate is not null)priorityRecognition=priorityRecognition.WithStepGate(sourceGate);
            bool nativeEntryTick=fighter.PendingNativeRoundAir.HasValue;
            var literal = definition.LiteralRoot;
            if (literal != null) literalNext=literal.Advance(fighter,i);
            bool literalStanding = literal != null && literalNext is { Ctrl:true };
            bool rootOverride = roots?[i] is { } action && (action.Interrupt ||
                action.LocksAction && !fighter.IsInMove && fighter.StunRemainingFrames == 0 && !HasHitMoveType(fighter.LogicState));
            var guardInput=resolved;bool sourceThreat=definition.SourceNeutral?.HasPublicGuard==true&&fighter.PositionY==FixedPoint.Zero&&opponent.PositionY==FixedPoint.Zero&&HasGuardThreat(state,i);
            bool publicGuardActive=definition.SourceNeutral?.OwnsPublicGuard(fighter,guardInput,sourceThreat)==true;
            bool publicBackdashActive=!publicGuardActive&&definition.SourceNeutral?.OwnsPublicBackdash(fighter,recognition,bits,state.Frame)==true;
            FighterActionTick tick = publicGuardActive||publicBackdashActive?new(FighterLogicState.Standing,null,0,recognition.WithoutBufferedResults(),null) : rootOverride
                ? new(fighter.IsAirborne ? FighterLogicState.Airborne : FighterLogicState.Standing, null, 0, recognition, null)
                : literalStanding || nativeEntryTick
                ? new(FighterLogicState.Standing,null,0,recognition,null)
                : FighterStateMachine.Tick(
                fighter.LogicState,
                fighter.MoveId,
                fighter.PhaseRemainingFrames,
                resolved,
                priorityRecognition,
                definition,
                state.Frame,
                fighter.UpHeldLastFrame,
                fighter.StunRemainingFrames,
                fighter.MoveStartedFrame,
                fighter.HitConfirmFrame,
                fighter.BlockConfirmFrame,
                fighter.LandingWakeupFrames,
                moveElapsed,
                opponentDistance,
                OpponentBodyDistance(fighter, opponent, opponentX, definition, _roster.Fighter(opponentSeat)),
                fighter.CrouchReturnTicks, fighter.GroundReaction.Crouching,
                !opponent.IsAirborne && (!HasHitMoveType(opponent.LogicState) ||
                    opponent.LaunchReaction?.Phase == LaunchReactionPhase.Wakeup),
                fighter.LastContactMoveTick,
                fighter.ReversedStrike,
                CountOwnedProjectiles(state.Projectiles, i),
                fighter.Facing,
                fighter.AirAttackUsed,
                fighter.Power,
                fighter.LogicStateTicks,
                fighter.MovementTicks,
                fighter.MovementInput,
                fighter.JumpHyper,
                fighter.MaxModeRemainingFrames,
                recoveryInput,
                fighter.PreJumpBufferedHorizontal, actionFrames,
                horizontalConflict: (bits & (InputBits.Left | InputBits.Right)) == (InputBits.Left | InputBits.Right));
            // The explicit source crouch clock owns posture and input lock.
            // Preserve sampled Down in movementInput; no walk or Up transition
            // may replace 10/11/12 before its source boundary.
            if(definition.SourceNeutral is {HasPublicCrouch:true} crouchRoot && fighter.SourceNeutral is {State:10 or 11 or 12} crouch &&
                !(crouch.State==11&&crouchRoot.AllowsCommonInput(fighter,state.Frame,bits)&&crouchRoot.HasCrouchCommand(definition.FindMoveByIdOrNull(tick.MoveId))))
            {
                var posture=crouch.State==10 || crouch.State==11&&resolved.Down
                    ? FighterLogicState.Crouching : FighterLogicState.Standing;
                tick=new(posture,null,0,recognition.WithoutBufferedResults(),null);
                resolved=default;
            }
            var walkRoot=definition.SourceNeutral;
            bool publicRunActive=!publicGuardActive&&!publicBackdashActive&&walkRoot?.OwnsPublicRun(fighter,recognition,bits,state.Frame)==true;
            bool publicWalkActive=!publicGuardActive&&!publicBackdashActive&&!publicRunActive && walkRoot is {HasPublicWalk:true} &&
                (fighter.SourceNeutral?.CommonWalkVelocityBits.HasValue==true ||
                 !resolved.Up&&!resolved.Down&&walkRoot.OwnsPublicWalk(fighter,resolved.Back,resolved.Forward));
            if(publicWalkActive&&walkRoot!.HasMotionCommand(definition.FindMoveByIdOrNull(tick.MoveId)))publicWalkActive=false;
            if(publicRunActive||publicWalkActive)
                tick=new(FighterLogicState.Standing,null,0,recognition.WithoutBufferedResults(),null);
            if (literal != null) literalNext ??= literal.Enter(fighter,i,state.Frame,tick);
            if(sourceGate is not null)tick=tick with {Recognition=tick.Recognition.WithStepGate(null)};
            if(objectChoices is not null)
                tick=tick with {Recognition=tick.Recognition.WithoutStepObjectCandidates(objectChoices)};

            bool automaticReturn=nativeEntryTick || globalFrame is not null && definition.SourceNeutral?.Automatic.Length>0 &&
                _sourceObjects!.AutomaticReturn(state,i,definition,globalFrame,tick);
            if(automaticReturn)tick=new(FighterLogicState.Standing,null,0,recognition,null);
            bool latched = fighter.InputFollowUpLatched;
            FixedPoint carry = fighter.FollowUpCarryX;
            int carryTicks = fighter.FollowUpCarryTicks;
            FixedPoint carryRetention = fighter.FollowUpCarryRetention;
            bool scopedTransition = false;
            if (!roundOutroPending && definition.FindMoveByIdOrNull(fighter.MoveId) is { InputFollowUp: { } route } prior)
            {
                latched = moveElapsed <= route.Last && (latched || route.Captures(fighter.RecognitionState,
                    recognition, state.Frame, moveElapsed, fighter.MoveStartedFrame));
                if (latched && moveElapsed >= route.ExecuteFirst)
                {
                    MoveDefinition next = definition.FindMoveById(route.TargetMoveId)!;
                    tick = FighterStateMachine.StartFollowUp(next,
                        recognition.DiscardActionAlternatives(state.Frame, includeCurrentFrame: true), state.Frame);
                    scopedTransition = true;
                    latched = false;
                    carry = route.CarryTicks > 0 ? prior.PositionStepAt(moveElapsed) : FixedPoint.Zero;
                    carryTicks = route.CarryTicks;
                    carryRetention = route.CarryRetention;
                }
            }
            if (!scopedTransition && tick.MoveStartedFrame != fighter.MoveStartedFrame)
            {
                latched = false;
                carry = FixedPoint.Zero;
                carryTicks = 0;
                carryRetention = FixedPoint.Zero;
            }

            // SuperPause（E2）：招式发动帧触发一次；双方同帧发动时按席位 0 优先，
            // 保证镜像/重放确定性。已有 SuperPause 时忽略新请求。
            if (!state.SuperPause.IsActive && tick.MoveStartedFrame == state.Frame &&
                tick.MoveId is { } superMoveId &&
                definition.FindMoveById(superMoveId) is { SuperPause: { } superPause } &&
                (superPauseRequest is null || i < superPauseRequest.Value.Initiator))
                superPauseRequest = new SuperPauseState(i, superPause.TimeFrames, superPause.MoveTimeFrames){EndCommandBufferFrames=superPause.EndCommandBufferFrames};

            if (tick.State == FighterLogicState.AirAttack && tick.MoveStartedFrame == state.Frame)
                airAttackUsed = true;

            // 3) 运动（D65 地面步行 / D69 空中积分）。
            SourceRootNeutralState? publicWalkCursor=null;
            FixedPoint x = fighter.PositionX;
            FixedPoint y = fighter.PositionY;
            FixedPoint vx = FixedPoint.Zero;
            FixedPoint guardWalkMomentum = FixedPoint.Zero;
            FixedPoint vy = FixedPoint.Zero;
            FighterLogicState logic = tick.State;
            JumpKind jumpKind = JumpKind.None;
            // 脚本空中运动资格由<b>本帧实际执行的招式与经过帧</b>重新推导（见下方 flight 分支），
            // 不沿用上一帧的标记：取消/换招到非空中招式时，旧标记不得把地面招式误当成空中。
            bool authoredAirMotion = false;
            Facing facing = fighter.Facing;

            // A confirmed strike capture switches to its ground finisher before the
            // outgoing motion receives its landing tick. Consume that landing first.
            if (fighter.AuthoredAirMotion && fighter.PositionY > 0 && fighter.HitConfirmFrame >= 0 &&
                tick.State == FighterLogicState.Startup && tick.MoveStartedFrame == state.Frame &&
                definition.FindMoveByIdOrNull(fighter.MoveId) is { StrikeCapture: { } capture,
                    AirMotion: { } flightOut, ContactTransition: { } branch } &&
                fighter.MoveElapsedFrames + 1 == flightOut.LandingFrame && tick.MoveId == branch.TargetMoveId &&
                fighter.LastContactMoveTick >= capture.FirstHitTick &&
                state.Fighter(1-i).LastHitAttackStartFrame == fighter.MoveStartedFrame)
                y = FixedPoint.Zero;

            if (tick.MoveId is { } runningMove && definition.FindMoveById(runningMove) is { } authoredMove)
            {
                // CMD has already consumed input relative to the prior facing.
                if (authoredMove.FaceOpponentOnStart && tick.MoveStartedFrame == state.Frame && opponent.PositionX != x)
                    facing = opponent.PositionX > x ? Facing.Right : Facing.Left;
                // The committed instance owns the tick. Freeze and interruption leave no deferred movement.
                FixedPoint step = authoredMove.PositionStepAt(tick.MoveElapsedFrames);
                if (carryTicks > 0)
                {
                    carry *= carryRetention;
                    step += carry;
                    if (--carryTicks == 0)
                    {
                        carry = FixedPoint.Zero;
                        carryRetention = FixedPoint.Zero;
                    }
                }
                Int128 offset = (Int128)step.RawValue * (facing == Facing.Right ? 1 : -1);
                x = FixedPoint.FromRaw((long)Int128.Clamp((Int128)x.RawValue + offset, long.MinValue, long.MaxValue));
                if (authoredMove.AirMotion is { } flight)
                {
                    if (flight.InFlight(tick.MoveElapsedFrames))
                    {
                        authoredAirMotion = true;
                        bool takingOff = tick.MoveElapsedFrames == flight.TakeoffFrame;
                        vx = takingOff ? (facing == Facing.Right ? flight.ForwardVelocity : -flight.ForwardVelocity)
                            : fighter.VelocityX * flight.HorizontalRetention;
                        vy = takingOff ? flight.UpwardVelocity : fighter.VelocityY - flight.Gravity;
                        x += vx;
                        y += vy;
                        if (flight.ClampAtGround && y < FixedPoint.Zero)
                            y = FixedPoint.Zero;
                    }
                    else if (tick.MoveElapsedFrames == flight.LandingFrame)
                    {
                        y = FixedPoint.Zero;
                        authoredAirMotion = false;
                    }
                }
            }

            // 落地计划（D93）：只有空中受击会消耗它们，落地后立即清空。
            int landingKnockdown = fighter.LandingKnockdownFrames;
            int landingWakeup = fighter.LandingWakeupFrames;
            int stunRemaining = tick.StunRemainingFrames;
            FixedPoint knockbackFriction = FixedPoint.Zero;
            bool landedThisFrame = false;
            LaunchReactionState? enteredGroundTech = null;
            HitRecoveryState hitRecovery = fighter.RecoveryAfterHit;

            if(sourceGuardAdvance is {} sourceGuardMotion&&sourceGuardMotion.Seat==i)
            {
                if(logic!=FighterLogicState.Blockstun||tick.MoveId!=null||
                    x!=fighter.PositionX||y!=fighter.PositionY||vx!=FixedPoint.Zero||vy!=FixedPoint.Zero)
                    throw new ArgumentException("Competing source guard movement.");
                // Native guarded recoil enters the ordinary geometry phase
                // before stage clamp, push and contact; legacy friction stays zero.
                x=sourceGuardMotion.ExpectedX;
            }
            else if(sourceGroundAdvance is {} sourceGroundMotion&&sourceGroundMotion.Seat==i)
            {
                if(logic!=FighterLogicState.Hitstun||tick.MoveId!=null||x!=fighter.PositionX||y!=fighter.PositionY||vx!=FixedPoint.Zero||vy!=FixedPoint.Zero)
                    throw new ArgumentException("Competing ordinary hit movement.");
            }
            else if(publicGuardActive)
            {
                if(fighter.PositionX==opponent.PositionX||(fighter.Facing==Facing.Right)!=(fighter.PositionX<opponent.PositionX))
                    throw new ArgumentException("Unproved public guard facing.");
                var guard=definition.SourceNeutral!.StepPublicGuard(fighter,state.Frame,guardInput,sourceThreat);
                publicWalkCursor=guard;
                logic=guard.CommonGuardCursor?.Posture=="C"||guard.State==11?FighterLogicState.Crouching:FighterLogicState.Standing;
            }
            else if(publicBackdashActive)
            {
                if(fighter.PositionX==opponent.PositionX||(fighter.Facing==Facing.Right)!=(fighter.PositionX<opponent.PositionX))
                    throw new ArgumentException("Unproved public backdash facing.");
                var dash=definition.SourceNeutral!.StepPublicBackdash(fighter,state.Frame);
                publicWalkCursor=dash.State;x+=dash.Displacement;y=dash.Height;
                if(x<_stage.MinX||x>_stage.MaxX)throw new ArgumentException("Unproved public backdash stage clamp.");
                logic=dash.State.State==105?FighterLogicState.BackDash:dash.State.State==106?FighterLogicState.BackDashLanding:FighterLogicState.Standing;
                stunRemaining=dash.State.State==106?8-dash.State.Ticks:0;
            }
            else if (tick.State == FighterLogicState.AirAttack &&
                definition.FindMoveById(tick.MoveId!)?.SourceProgram?.UsesAirPhysics == true)
            {
                // Source controllers update velocity before this same native integral.
                // Do not advance native air motion here as well.
                vx=fighter.VelocityX;
                vy=fighter.VelocityY;
                jumpKind=fighter.JumpKind;
                authoredAirMotion=fighter.AuthoredAirMotion;
            }
            else if (tick.State is FighterLogicState.Airborne or FighterLogicState.AirBlockstun
                or FighterLogicState.AirAttack)
            {
                JumpLaunch? launch = tick.Launch;
                if(launch is {} proposed && definition.SourceNeutral is {HasAuthoredJump:true} authoredJump)
                    launch=authoredJump.AuthoredDeparture(fighter,proposed,resolved.Back,resolved.Forward);
                if (launch is not null)
                    airAttackUsed = false;
                AirborneTick air = AirborneMovement.Integrate(
                    fighter.PositionX,
                    fighter.PositionY,
                    launch?.VelocityX ?? fighter.VelocityX,
                    launch?.VelocityY ?? fighter.VelocityY,
                    definition.Movement.JumpGravity,
                    velocityBeforeGravity: definition.Movement.VelocityBeforeGravity ||
                        (tick.State==FighterLogicState.Airborne && definition.SourceNeutral?.HasCommonFlight==true &&
                         (launch is not null || fighter.SourceNeutral?.State==50)));

                x = air.PositionX;
                y = air.PositionY;
                vx = air.VelocityX;
                vy = air.VelocityY;
                jumpKind = launch?.Kind ?? fighter.JumpKind;

                if (air.Landed)
                {
                    // D69 落地边：贴地、速度归零、回站立（同帧完成，无弹跳）。
                    // 落地帧不消费指令（状态机已按空中运行）；下一个地面帧恢复消费。
                    // 空中攻击落地进入原版 5 帧落地硬直（State 52/53 → 站立）。
                    logic = tick.State == FighterLogicState.AirAttack
                        ? FighterLogicState.Landing
                        : stunRemaining > 0 ? FighterLogicState.Blockstun : FighterLogicState.Standing;
                    stunRemaining = tick.State == FighterLogicState.AirAttack ? AirAttackLandingFrames : stunRemaining;
                    y = FixedPoint.Zero;
                    vx = FixedPoint.Zero;
                    vy = FixedPoint.Zero;
                    jumpKind = JumpKind.None;
                    authoredAirMotion = false;
                    airAttackUsed = false;
                    // Wing/KOF jumps are level-triggered: keeping up held jumps again after landing.
                    landedThisFrame = true;
                }
            }
            else if (tick.State == FighterLogicState.AirHitstun)
            {
                authoredAirMotion = false;
                // 空中受击（D93）：与跳跃共用同一套定点积分；落地转倒地 / 起身 / 站立。
                FixedPoint? scriptedGravity = fighter.HitLaunchGravity;
                AirborneTick air = AirborneMovement.Integrate(
                    fighter.PositionX,
                    fighter.PositionY,
                    fighter.VelocityX,
                    fighter.VelocityY,
                    scriptedGravity ?? definition.Movement.JumpGravity,
                    velocityBeforeGravity: scriptedGravity.HasValue,
                    // AutomaticAirTechTicks is the pose index being entered by this step.
                    // Once that index reaches the terminal hold, resume natural descent on this tick.
                    maxDescentPerTick: _roster.UsePlayerRecoveryRules && hitRecovery.AutomaticAirTechTicks > 0 &&
                        hitRecovery.AutomaticAirTechTicks < _roster.AirTechAnimationFramesFor(i)
                        ? PlayerHitRecovery.AutomaticAirTechMaxFallSpeed : null);

                x = air.PositionX;
                y = air.PositionY;
                vx = air.VelocityX;
                vy = air.VelocityY;

                bool rollOnLanding = _roster.UsePlayerRecoveryRules && !roundOutroPending &&
                    fighter.Health > 0 && landingKnockdown > 0 && !hitRecovery.ForcedKnockdown;
                GroundTechProfile ground = PlayerHitRecovery.DefaultGroundTech;
                if (rollOnLanding && (fighter.VelocityY < FixedPoint.Zero || air.VelocityY < FixedPoint.Zero || air.Landed))
                    hitRecovery = hitRecovery with { GroundTechInputTicks = PlayerHitRecovery.AdvanceTechInput(
                        hitRecovery.GroundTechInputTicks,
                        PlayerHitRecovery.Pressed(ground, bits, fighter.RecognitionState.HeldAttacks), ground) };
                if (hitRecovery.AutomaticAirTechTicks > 0)
                    hitRecovery = hitRecovery with { AutomaticAirTechTicks = checked(hitRecovery.AutomaticAirTechTicks + 1) };

                if (air.Landed)
                {
                    // 触地：贴地、速度归零；倒地计划转为状态计时（D93 时间线）。
                    y = FixedPoint.Zero;
                    vx = FixedPoint.Zero;
                    vy = FixedPoint.Zero;
                    jumpKind = JumpKind.None;

                    if (rollOnLanding && hitRecovery.GroundTechInputTicks > 0)
                    {
                        FighterState roll = ScriptedLaunchLanding.BeginGroundTech(fighter with { PositionX = x },
                            new LaunchReactionState(PlayerHitRecovery.GroundRoll, LaunchReactionPhase.Tech, 1));
                        enteredGroundTech = roll.LaunchReaction;
                        logic = roll.LogicState;
                        x = roll.PositionX;
                        vx = roll.VelocityX;
                        stunRemaining = roll.StunRemainingFrames;
                        landingKnockdown = 0;
                        landingWakeup = 0;
                        tick = tick with { Recognition = tick.Recognition.WithTechInputConsumed(ground.Buttons) };
                    }
                    else if (landingKnockdown > 0)
                    {
                        logic = FighterLogicState.Knockdown;
                        stunRemaining = landingKnockdown;
                        landingKnockdown = 0;
                    }
                    else if (landingWakeup > 0)
                    {
                        logic = FighterLogicState.Wakeup;
                        stunRemaining = landingWakeup;
                        landingWakeup = 0;
                    }
                    else
                    {
                        logic = FighterLogicState.Standing;
                        stunRemaining = 0;
                    }
                    airAttackUsed = false;
                    hitRecovery = default;
                }
            }
            else if (tick.State is FighterLogicState.Hitstun or FighterLogicState.Blockstun)
            {
                // 地面击退（D92）：每帧位移 = 当前速度，速度按摩擦向 0 衰减且不过零。
                // 位移发生在运动阶段，因此仍然经过场地钳制（D70）与双人最小间距（D73）。
                FixedPoint speed = fighter.VelocityX;
                if (speed != FixedPoint.Zero)
                {
                    GroundReactionMovement? reaction = definition.Movement.GroundReaction;
                    if (reaction is not null && logic == FighterLogicState.Hitstun && stunRemaining == 1)
                        speed *= reaction.LastHitStepScale;
                    x = fighter.PositionX + speed;
                    FixedPoint friction = fighter.KnockbackFriction;
                    FixedPoint? crouchRetention = logic == FighterLogicState.Blockstun && resolved.Down
                        ? reaction?.CrouchGuardVelocityRetention
                        : logic == FighterLogicState.Hitstun && fighter.GroundReaction.Crouching
                            ? reaction?.CrouchHitVelocityRetention : null;
                    FixedPoint next = reaction is not null
                        ? speed * (crouchRetention ?? reaction.VelocityRetention)
                        : (speed > FixedPoint.Zero ? speed - friction : speed + friction);
                    if (reaction is not null && crouchRetention is null && (next > -FixedPoint.One && next < FixedPoint.One))
                        next = FixedPoint.Zero;
                    if ((speed > FixedPoint.Zero && next < FixedPoint.Zero)
                        || (speed < FixedPoint.Zero && next > FixedPoint.Zero))
                        next = FixedPoint.Zero;

                    vx = next;
                    // 速度归零即摩擦失效（不变式：两者同时为零或同时非零）。
                    knockbackFriction = next == FixedPoint.Zero ? FixedPoint.Zero : friction;
                }
            }
            else if (tick.State == FighterLogicState.Standing && !automaticReturn)
            {
                // 地面步行（D65）：仅站立待机响应前后输入。
                bool guardThreat = resolved.Back && (roots?[i].SourceGuard == true || HasGuardThreat(state, i));
                bool enteringGuardRecovery = fighter.LogicState == FighterLogicState.Blockstun &&
                    (definition.HoldGroundBlockstunExitPosition || definition.ProjectileGuardRecoveryFrames > 0);
                if(publicRunActive||publicWalkActive)
                {
                    if(guardThreat||fighter.PositionX==opponent.PositionX||
                       (fighter.Facing==Facing.Right)!=(fighter.PositionX<opponent.PositionX))
                        throw new ArgumentException("Unproved public walk facing or guard entry.");
                    var walk=publicRunActive?walkRoot!.StepPublicRun(fighter,state.Frame,resolved.Forward&&!resolved.Down&&!resolved.Up):walkRoot!.StepPublicWalk(fighter,state.Frame,resolved.Back,resolved.Forward);
                    publicWalkCursor=walk.State;
                    x=fighter.PositionX+walk.Displacement;
                    if((fighter.Facing==Facing.Right?x>=opponent.PositionX:x<=opponent.PositionX))
                        throw new ArgumentException("Public walk crossing is not yet admitted.");
                }
                else if(walkRoot is {HasPublicWalk:true} && resolved.Forward!=resolved.Back &&
                        !guardThreat&&!enteringGuardRecovery&&!orderedGroundHitstunExit&&!tick.DeferredCrouch)
                    throw new ArgumentException("Public walk entry requires its committed standing source.");
                else if (!guardThreat && !enteringGuardRecovery && !orderedGroundHitstunExit && !tick.DeferredCrouch)
                    x = GroundMovement.StepX(tick.State, fighter.PositionX, fighter.Facing, resolved, definition.Movement);
                if (definition.PreserveGuardEntryMomentum && resolved.Back)
                {
                    FixedPoint step = guardThreat ? fighter.GuardWalkMomentum : x - fighter.PositionX;
                    if (guardThreat)
                        x += step;
                    FixedPoint residual = step * definition.Movement.GroundReaction!.VelocityRetention;
                    if (residual <= -FixedPoint.One || residual >= FixedPoint.One)
                        guardWalkMomentum = residual;
                }
            }
            else if (tick.State == FighterLogicState.Running)
            {
                // 原版 State 100：起跑元素结束前原地，之后按 run.fwd 位移；不自动转身。
                if (definition.Movement.AdvancedMovement is { } advancedRun)
                {
                    FixedPoint speed = advancedRun.RunSpeedAt(fighter.MovementTicks);
                    if (speed != FixedPoint.Zero)
                    {
                        int forwardSign = fighter.Facing == Facing.Right ? 1 : -1;
                        x = fighter.PositionX + forwardSign * speed;
                    }
                }
            }
            else if (tick.State == FighterLogicState.BackDash)
            {
                // 原版 State 105：VelSet(-10,-4.2) → 每帧 VelAdd y=.62 / VelMul x=.9，
                // 触地转 State 106；前若干帧贴地（仍按地面资格被投/被地面攻击命中）。
                if (definition.Movement.AdvancedMovement is { } advancedDash)
                {
                    int dashSign = fighter.Facing == Facing.Right ? 1 : -1;
                    BackDashTick dash = advancedDash.StepBackDash(fighter.PositionX, fighter.PositionY,
                        fighter.VelocityX, fighter.VelocityY, fighter.MovementTicks, dashSign);
                    x = dash.PositionX;
                    y = dash.PositionY;
                    vx = dash.VelocityX;
                    vy = dash.VelocityY;
                    if (dash.Landed)
                    {
                        logic = FighterLogicState.BackDashLanding;
                        stunRemaining = advancedDash.BackDashLandingFrames;
                        y = FixedPoint.Zero;
                        vx = FixedPoint.Zero;
                        vy = FixedPoint.Zero;
                        jumpKind = JumpKind.None;
                    }
                }
            }
            // PreJump / Crouching / 倒地 / 起身不移动。动作只应用配置的位移步骤。

            int movementTicks = logic is FighterLogicState.Running or FighterLogicState.BackDash
                ? (fighter.LogicState == logic ? checked(fighter.MovementTicks + 1) : 0)
                : 0;
            // Entering BackDash from 44 consumes that second tap; another 44 needs two fresh presses.
            if (tick.State == FighterLogicState.BackDash && fighter.LogicState != FighterLogicState.BackDash)
                movementInput = movementInput with { BackPressFrame = -1 };

            // MAX cost and timer activate atomically before contact. The player
            // cut-in charges on its first punishable tick so interruption cannot give a free pause.
            // Historical definitions still use the authored cost frame.
            int powerAfterCost = Math.Max(0, fighter.Power - tick.PowerCost);
            // Entry includes neutral commands and cancels, and is never repeated by freeze/restore.
            if (tick.MoveId is { } gainMoveId && tick.MoveStartedFrame == state.Frame &&
                (fighter.MoveStartedFrame != tick.MoveStartedFrame || fighter.MoveId != tick.MoveId))
                powerAfterCost = Math.Min(FighterState.MaxPower,
                    powerAfterCost + definition.FindMoveById(gainMoveId)!.PowerGainOnStart);
            int maxModeRemaining = fighter.MaxModeRemainingFrames;
            bool maxModeActivated = false;
            if (tick.MoveId is { } maxMoveId && tick.MoveStartedFrame >= 0 &&
                definition.FindMoveById(maxMoveId) is { MaxMode: { } maxMode } &&
                tick.MoveElapsedFrames == maxMode.EffectivePowerCostFrame && maxModeRemaining == 0)
            {
                powerAfterCost = Math.Max(0, powerAfterCost - maxMode.PowerCost);
                maxModeRemaining = maxMode.DurationFrames;
                maxModeActivated = true;
            }

            // 通用能量消费（E2）：超必杀在配置的有效 tick 原子扣除。
            // MAX 超必杀（E4）：按发动时是否处于 MAX 选择折扣价，并在同一 tick 清除
            // MAX 计时（原版 `varset var(40)=0`）。
            if (tick.MoveId is { } costMoveId && tick.MoveStartedFrame >= 0 &&
                definition.FindMoveById(costMoveId) is { PowerCost: > 0, MaxMode: null } costMove &&
                tick.MoveElapsedFrames == costMove.PowerCostFrame)
            {
                int cost = maxModeRemaining > 0 && costMove.PowerCostInMaxMode is { } inMaxCost
                    ? inMaxCost : costMove.PowerCost;
                powerAfterCost = Math.Max(0, powerAfterCost - cost);
                if (costMove.ClearsMaxMode)
                    maxModeRemaining = 0;
            }

            candidates[i] = new FighterCandidate
            {
                AutomaticRootReturn = automaticReturn,
                SourceLanding = landedThisFrame && tick.State == FighterLogicState.Airborne &&
                    fighter.LogicState == FighterLogicState.Airborne && definition.SourceNeutral?.HasCommonLanding == true &&
                    (definition.SourceNeutral?.HasCommonFlight!=true || fighter.SourceNeutral?.State==50),
                SourceNoAutoTurn = automaticReturn || publicWalkCursor is not null,
                PublicWalkCursor=publicWalkCursor,
                LogicState = logic,
                MoveId = logic == FighterLogicState.Landing ? null : tick.MoveId,
                PhaseRemainingFrames = logic == FighterLogicState.Landing ? 0 : tick.PhaseRemainingFrames,
                Recognition = tick.Recognition,
                InputFollowUpLatched = latched,
                FollowUpCarryX = carry,
                FollowUpCarryTicks = carryTicks,
                FollowUpCarryRetention = carryRetention,
                PositionX = x,
                PositionY = y,
                VelocityX = vx,
                GuardWalkMomentum = guardWalkMomentum,
                VelocityY = vy,
                JumpKind = jumpKind,
                AuthoredAirMotion = authoredAirMotion,
                Facing = facing,
                UpHeld = landedThisFrame ? false : resolved.Up,
                BackHeld = resolved.Back,
                DownHeld = resolved.Down,
                // The audit recipient still had the old life at the global decision.
                Health = fighter.Health - (i==_hitProbe?.Seat ? receiver!.Before.Damage : 0),
                Power = powerAfterCost,
                MaxModeRemainingFrames = maxModeRemaining,
                MaxModeActivatedThisFrame = maxModeActivated,
                StunRemainingFrames = stunRemaining,
                MoveStartedFrame = logic == FighterLogicState.Landing ? -1 : tick.MoveStartedFrame,
                MoveStartedThisFrame = tick.ConsumedMatch is not null || scopedTransition,
                StartedMatch = tick.ConsumedMatch,
                KnockbackFriction = knockbackFriction,
                LandingKnockdownFrames = landingKnockdown,
                LandingWakeupFrames = landingWakeup,
                MoveElapsedFrames = logic == FighterLogicState.Landing ? 0 : tick.MoveElapsedFrames,
                CrouchReturnTicks = tick.CrouchReturnTicks,
                GroundReaction = logic == FighterLogicState.Hitstun && fighter.GroundReaction.Tick > 0
                    ? fighter.GroundReaction with { Tick = checked(fighter.GroundReaction.Tick + 1) } : default,
                HitstopRemainingFrames = 0, // 命中停顿只由结算写入（本帧未冻结）。
                // 投掷物生成掩码只属于当前攻击实例：换招/回到待机由状态机给出 0（见下方归一化）。
                ProjectileSpawnMask = logic != FighterLogicState.Landing && tick.MoveStartedFrame == fighter.MoveStartedFrame
                    ? fighter.ProjectileSpawnMask
                    : 0,
                HitLaunchGravity = enteredGroundTech.HasValue ? null : fighter.HitLaunchGravity,
                LaunchReaction = enteredGroundTech,
                RecoveryAfterHit = hitRecovery,
                ProtectWakeup = ProtectsRecovery(enteredGroundTech),
                AirAttackUsed = airAttackUsed,
                MovementInput = movementInput,
                MovementTicks = movementTicks,
                JumpHyper = logic == FighterLogicState.PreJump && tick.JumpHyper,
                BufferedJumpHorizontal = logic == FighterLogicState.PreJump ? tick.BufferedJumpHorizontal : null,
                RecoveryInput = recoveryInput,
                ProtectGroundStunExit = fighter.StunRemainingFrames == 1 && fighter.LogicState switch
                {
                    FighterLogicState.Hitstun => definition.ProtectGroundHitstunExit,
                    FighterLogicState.Blockstun => definition.ProtectGroundBlockstunExit,
                    _ => false,
                },
            };
        }

        // A MAX cut-in begins before movement/contact on its actual activation frame.
        // Resolve its normal input gate first, but do not commit the other previewed action.
        if (!roundOutroPending &&
            (IsMaxActivationFreezeTick(_roster.Fighter(0), candidates[0].MoveId, candidates[0].MoveElapsedFrames) ||
             IsMaxActivationFreezeTick(_roster.Fighter(1), candidates[1].MoveId, candidates[1].MoveElapsedFrames)))
            return CommitMaxActivationPause(state, input, candidates,random);

        // A proven late -1 creator may only run after a successful earlier
        // ChangeState has been ruled out, but before the normal state body.
        if(globalFrame is not null && _sourceObjects!.HasRootMinusOneTail)
            globalFrame=_sourceObjects.ReserveRootMinusOneTail(state,globalFrame,
                seat=>candidates[seat].MoveStartedThisFrame,seat=>frozenThisFrame[seat]);


        for (int i = 0; i < candidates.Length; i++)
        {
            FighterState previous = state.Fighter(i);
            int protection = previous.RecoveryProtectionRemainingFrames;
            candidates[i].ProtectWakeup |= protection > 0;
            candidates[i].ProtectPersistentRecovery = protection > 0;
            candidates[i].RecoveryProtectionRemainingFrames = frozenThisFrame[i]
                ? protection : Math.Max(0, protection - 1);
            if (previous.LaunchReaction is { Phase: LaunchReactionPhase.Tech } groundRecovery &&
                candidates[i].LaunchReaction is null && candidates[i].LogicState == FighterLogicState.Standing)
                candidates[i].RecoveryProtectionRemainingFrames = groundRecovery.Profile.GroundTech!.PostRecoveryProtectionFrames;
        }

        // 终局演出：双方不再参与攻击/投掷物接触，只完成当前动作与受击运动。
        if (roundOutroPending)
            for (int i = 0; i < candidates.Length; i++)
            {
                candidates[i].ProtectWakeup = true;
                candidates[i].ProtectGroundStunExit = true;
            }

        // Source displacements must enter the same wall/push pass as native displacement.
        // Both seats' committed input, identity and elapsed time are visible before either runs.
        var actionCreations=_sourceObjects is null?null:new List<SourceActionCreation>();
        FighterState[]? sourceTicks = _hasSourcePrograms ? AdvanceSourceTicks(state,candidates,frozenThisFrame,globalFrame?.View??state.SourceObjects,actionCreations,effectFrame,targets,!roundOutroPending,superPauseRequest?.IsActive==true,random,globalFrame?.EntryAir,nativeBoundarySeeds) : null;

        // ── 第 3 阶段：场地边界（D70）——双方候选统一钳制（含空中）。
        // E5 板边击退：地面受击/防御者撞墙时，把被钳制掉的位移转给当前招式的攻击方，
        // 双方分离距离保持不变，表现为攻击方被向后推开（不再需要贴墙抖动）。
        for (int i = 0; i < candidates.Length; i++)
        {
            FixedPoint rawX = candidates[i].PositionX;
            FixedPoint clampedX = _stage.ClampX(rawX);
            candidates[i].PositionX = clampedX;
            if (!_wallKnockbackTransfer || rawX == clampedX)
                continue;

            FighterState defenderBefore = state.Fighters[i];
            if (defenderBefore.LogicState is not (FighterLogicState.Hitstun or FighterLogicState.Blockstun) ||
                defenderBefore.PositionY != FixedPoint.Zero || defenderBefore.LastHitAttackStartFrame < 0)
                continue;

            int attacker = 1 - i;
            if (frozenThisFrame[attacker])
                continue;
            FighterState attackerBefore = state.Fighters[attacker];
            if (!attackerBefore.IsInMove || attackerBefore.MoveStartedFrame != defenderBefore.LastHitAttackStartFrame ||
                attackerBefore.MoveId is not string attackMoveId)
                continue;

            // 只处理地面拳脚（5A–5D）：普通技在板边把攻击方推开；必杀/超必杀保持原行为。
            MoveDefinition? attackMove = _roster.Fighter(attacker).FindMoveById(attackMoveId);
            if (attackMove?.CommandId is not ("5A" or "5B" or "5C" or "5D"))
                continue;

            candidates[attacker].PositionX = _stage.ClampX(candidates[attacker].PositionX - (rawX - clampedX));
        }

        // ── 第 4 阶段：双人最小间距（D71 修订：帧开始顺序约束 + 墙角残差再分配）。
        // 「双方都在地面」= 双方都不是空中状态（D94 统一判定：Airborne | AirHitstun）。
        bool bothGroundAtFrameStart =
            !state.Fighters[0].IsAirborne && !state.Fighters[1].IsAirborne;
        // A committed fixture bind owns the positions through the release step.
        if (_boxFixture is null || state.ThrowLock is null)
        {
            if (_useOriginalPush)
                ApplyOriginalPush(state, candidates, sourceTicks);
            else
                ApplySeparation(candidates, bothGroundAtFrameStart,
                    state.Fighters[0].PositionX, state.Fighters[1].PositionX, frozenThisFrame);
        }

        // 屏幕边界不是物理墙，不重复触发板边反推。先解完双方运动，再统一截断向外增量。
        if (_stage.MaximumFighterSeparation.HasValue)
            (candidates[0].PositionX, candidates[1].PositionX) = _stage.LimitScreenTravel(
                state.Fighter(0).PositionX, state.Fighter(1).PositionX, candidates[0].PositionX, candidates[1].PositionX);

        // ── 第 5 阶段：候选 → FighterState（结算前视图；原状态不受影响）。
        var nextFighters = new FighterState[candidates.Length];
        for (int i = 0; i < candidates.Length; i++)
        {
            FighterState fighter = state.Fighters[i];

            nextFighters[i] = (sourceTicks?[i] ?? fighter) with
            {
                SourceLiteral=i==_literalSeat ? literalNext : null,
                PendingNativeRoundAir=null,PendingNativeRoundContext=null,
                LogicState = candidates[i].LogicState,
                MoveId = candidates[i].MoveId,
                PhaseRemainingFrames = candidates[i].PhaseRemainingFrames,
                Recognition = candidates[i].Recognition,
                InputFollowUpLatched = candidates[i].InputFollowUpLatched,
                FollowUpCarryX = candidates[i].FollowUpCarryX,
                FollowUpCarryTicks = candidates[i].FollowUpCarryTicks,
                FollowUpCarryRetention = candidates[i].FollowUpCarryRetention,
                PositionX = candidates[i].PositionX,
                PositionY = candidates[i].PositionY,
                VelocityX = candidates[i].VelocityX,
                GuardWalkMomentum = candidates[i].GuardWalkMomentum,
                VelocityY = candidates[i].VelocityY,
                JumpKind = candidates[i].JumpKind,
                AuthoredAirMotion = candidates[i].AuthoredAirMotion,
                Facing = candidates[i].Facing,
                UpHeldLastFrame = candidates[i].UpHeld,
                Health = candidates[i].Health,
                Power = candidates[i].Power,
                StunRemainingFrames = candidates[i].StunRemainingFrames,
                MoveStartedFrame = candidates[i].MoveStartedFrame,
                KnockbackFriction = candidates[i].KnockbackFriction,
                LandingKnockdownFrames = candidates[i].LandingKnockdownFrames,
                LandingWakeupFrames = candidates[i].LandingWakeupFrames,
                RecoveryProtectionRemainingFrames = candidates[i].RecoveryProtectionRemainingFrames,
                MoveElapsedFrames = candidates[i].MoveElapsedFrames,
                ReversedStrike = candidates[i].MoveStartedFrame == fighter.MoveStartedFrame ? fighter.ReversedStrike : null,
                CrouchReturnTicks = candidates[i].CrouchReturnTicks,
                GroundReaction = candidates[i].GroundReaction,
                HitstopRemainingFrames = candidates[i].HitstopRemainingFrames,
                ProjectileSpawnMask = candidates[i].ProjectileSpawnMask,
                HitLaunchGravity = candidates[i].HitLaunchGravity,
                LaunchReaction = candidates[i].LaunchReaction,
                RecoveryAfterHit = candidates[i].RecoveryAfterHit,
                AirAttackUsed = candidates[i].AirAttackUsed,
                MovementInput = candidates[i].MovementInput,
                MovementTicks = candidates[i].MovementTicks,
                JumpHyper = candidates[i].JumpHyper,
                PreJumpBufferedHorizontal = candidates[i].BufferedJumpHorizontal,
                RecoveryInput = candidates[i].RecoveryInput,
                MaxModeRemainingFrames = candidates[i].MaxModeRemainingFrames,
            };
            if (!frozenThisFrame[i] && nextFighters[i].LogicState is (FighterLogicState.Standing or FighterLogicState.Crouching))
            {
                int remaining = fighter.LogicState == FighterLogicState.Blockstun
                    ? _roster.Fighter(i).ProjectileGuardRecoveryFrames
                    : fighter.ProjectileGuardRecoveryRemaining > 0 ? fighter.ProjectileGuardRecoveryRemaining - 1 : 0;
                if (nextFighters[i].PositionX != fighter.PositionX && fighter.LogicState != FighterLogicState.Blockstun)
                    remaining = 0;
                nextFighters[i] = nextFighters[i] with { ProjectileGuardRecoveryRemaining = remaining };
            }

            // 命中/防御确认属于「当前攻击实例」：换招、被中断或回到待机后必须清空（D91）。
            nextFighters[i] = NormalizeConfirms(nextFighters[i]);
            // 落地计划只属于空中受击/倒地状态（D93）。
            nextFighters[i] = NormalizeLandingPlan(nextFighters[i]);
        }

        if (roots != null)
        {
            // The already-attacking root has priority, including when it
            // occupies P2. A newly selected command cannot change this order.
            bool secondFirst = state.Fighter(1).RootReversal is
                { Number: 200 or 205 or 1100, SourceCommands.Impact: not null };
            for (int order = 0; order < 2; order++)
            {
                int i = secondFirst ? 1 - order : order;
                roots[i].Passive(nextFighters);
                roots[i].Body(state.Fighter(i), nextFighters[i]);
                roots[i].AfterAction(nextFighters, roots[1-i]);
                if (roots[i].Freeze is not {} request) continue;
                if (rootPause.HasValue || superPauseRequest.HasValue)
                    throw new NotSupportedException("Overlapping root pause requests.");
                if (request.Super) superPauseRequest = new(i, request.Duration, 0) { EndCommandBufferFrames = roots[i].StopBuffer };
                else rootPause = new(i == 0 ? request.Duration : 0, i == 1 ? request.Duration : 0, true);
            }
            // Direct idle command helpers (including births) run after both
            // root bodies and before this tick's collision and hitstop.
            foreach (var root in roots) root.ExecuteCommandHelpers();
            for (int i = 0; i < 2; ++i) roots[i].CheckCommandLaunch(nextFighters, roots[1-i]);
        }
        AdvanceDamageScripts(state, nextFighters);
        AdvanceHitDefPayloads(nextFighters, frozenThisFrame);
        AdvanceStrikeCapture(state, nextFighters, frozenThisFrame);

        // ── 第 5b 阶段：已提交投技时间线（D5）——绑定位置、定时伤害、拆投与释放。
        //    它在命中检测之前推进：捕获期间双方按原版 NotHitBy SCA 处理，不参与普通接触。
        bool lockActiveThisFrame = state.ThrowLock is not null;
        ThrowLock? throwLock = state.ThrowLock;
        List<ThrowTimelineEvent> timelineEvents = new(2);
        bool timelineTech = false;
        if (throwLock is not null)
        {
            ThrowLockStep lockStep = AdvanceThrowLock(state.Frame, input, state, nextFighters, throwLock);
            throwLock = lockStep.Next;
            timelineEvents.AddRange(lockStep.Events);
            timelineTech = lockStep.Tech;
            LimitThrowTravel(candidates, nextFighters);
        }

        AttackActiveSnapshot[] attackActive = CollectAttackActive(nextFighters, _roster, frozenThisFrame);
        string? reversingMoveId = null;
        MoveReversalContact? reversed = state.PendingThrow is null && !roundOutroPending
            ? FindMoveReversal(nextFighters) : null;
        if (reversed is { } reversal)
        {
            reversingMoveId = nextFighters[reversal.SourceId].MoveId;
            ApplyMoveReversal(state.Frame, nextFighters, reversal);
        }

        // ── 第 6 阶段：命中结算（D78/D79/D80/D81）——接触检测 + 双方同时判定（互不先手）
        //    + 攻击实例去重（同一发动对同一目标只结算一次，被防御亦算已结算）。
        IReadOnlyList<AttackContact> contacts = roundOutroPending
            ? Array.Empty<AttackContact>()
            : state.PendingThrow is not null || lockActiveThisFrame
                ? Array.Empty<AttackContact>() : HitDetection.Detect(
            nextFighters[0], nextFighters[1],
            _hitProbe?.CollisionPose(0,receiver!.Collision) ?? _roster.Fighter(0),
            _hitProbe?.CollisionPose(1,receiver!.Collision) ?? _roster.Fighter(1),
            state.Fighters[0].LogicState, state.Fighters[1].LogicState,
            candidates[0].ProtectsAgainstStrike(nextFighters[0], _roster.UsePlayerRecoveryRules) ||
                IsMoveInvulnerable(_roster.Fighter(0), nextFighters[0], HitImmunity.Strike),
            candidates[1].ProtectsAgainstStrike(nextFighters[1], _roster.UsePlayerRecoveryRules) ||
                IsMoveInvulnerable(_roster.Fighter(1), nextFighters[1], HitImmunity.Strike),
            state.Fighters[0].LaunchReaction, state.Fighters[1].LaunchReaction,
            usePlayerRecoveryRules: _roster.UsePlayerRecoveryRules);

        // ── 第 6a 阶段：攻击相杀（D98）——两个攻击实例的攻击框正面积重叠，
        //    且双方都<b>没有</b>打中对方受击框（攻击在空中对撞）。任一方真正命中的帧
        //    按 D80 正常结算（互中/单方命中），不判相杀：同一帧不能既相杀又命中。
        bool strikeClash = !roundOutroPending && state.PendingThrow is null && !lockActiveThisFrame &&
            reversed is null && contacts.Count == 0
            && _roster.Player1.AllowStrikeClash && _roster.Player2.AllowStrikeClash
            && FighterBoxes.HitboxesOverlap(
                nextFighters[0], _roster.Fighter(0), nextFighters[1], _roster.Fighter(1));

        // 结算前事件快照必须早于<b>任何</b>状态改写（D87 / D102）：ApplyStrikeClash 会把双方
        // 从 Active 直接改成 Recovery，若先改写再采集，首个 Active 帧相杀时两条 AttackActive
        // （以及投技尝试）会全部丢失。事件组装只读这两份快照，绝不回读改写后的状态。
        ThrowAttempt[] throwAttempts = roundOutroPending
            ? new ThrowAttempt[2]
            : CollectThrowAttempts(nextFighters, _roster, frozenThisFrame, candidates);

        if (strikeClash)
            ApplyStrikeClash(nextFighters, _roster);

        var outcomes = new CombatSettlement?[2];
        var targetActionRoots=TracksTargets(state)?nextFighters.ToArray():Array.Empty<FighterState>();
        targets?.Roots(nextFighters);
        var objectCombat=!roundOutroPending ? PrepareObjectCombat(state,
            state.SuperPause.IsActive || superPauseRequest?.IsActive==true,globalFrame,input,targets,random) : null;
        // Native custom defense is sampled before collision; later contacts on this frame
        // cannot see a hit reaction just committed by an earlier contact.
        var hitDefense = new HitDefDefenseFrame(SampleHitDefDefense(nextFighters[0],_roster.Fighter(0)),
            SampleHitDefDefense(nextFighters[1],_roster.Fighter(1)));
        ApplyCombatSettlement(state, nextFighters, contacts, candidates, outcomes,
            state.PendingThrow is null && !lockActiveThisFrame && !strikeClash?objectCombat:null,frozenThisFrame,hitDefense);
        if (roots != null)
        {
            if (strikeClash || outcomes.All(o => o.HasValue) ||
                reversed.HasValue && outcomes.Any(o => o.HasValue))
                throw new NotSupportedException("Competing root contacts are not proved.");
            for (int i = 0; i < 2; i++)
            {
                // Use arbitration and accepted settlements, never event playback.
                RootContactKind? kind = reversed is {} r
                    ? r.TargetId == i ? RootContactKind.Reversed : RootContactKind.Hit
                    : outcomes[1 - i] is {} hit ? hit.Blocked ? RootContactKind.Guarded : RootContactKind.Hit : null;
                roots[i].Settle(nextFighters, kind, outcomes[i]?.MoveId, outcomes[i]?.Blocked == true);
            }
            for (int i = 0; i < 2; i++)
                roots[i].CommitImpact(nextFighters, roots[1-i], outcomes[1-i].HasValue);
        }
        if (_hitProbe is {} probe)
        {
            var hit=outcomes[probe.Seat];
            if (outcomes[1-probe.Seat]!=null || hit is { Blocked:true } or { Launch:true } or { Damage:<=0 })
                throw new NotSupportedException("Unproved receiver settlement.");
            probe.Commit(state,nextFighters,receiver!,hit?.Damage ?? 0,
                hit?.Hitstop.DefenderFrames ?? 0,hit?.AcquisitionContactGroup ?? 0);
        }
        if(objectCombat is not null)CommitObjectReceipts(objectCombat,outcomes,nextFighters);

        // ── 第 6b 阶段：投技仲裁与结算（D97）——必须晚于打击结算：有效打击会中断投技。
        PendingThrow? pending = state.PendingThrow;
        ThrowResolution throwResolution;
        bool tech = false; // legacy pending-throw tech only; timeline tech is carried by its event list.
        if (timelineTech)
            throwResolution = default; // events were produced by AdvanceThrowLock
        if (pending is not null)
        {
            if (TechPressed(state, input, pending.Target))
            {
                tech = true;
                throwResolution = new ThrowResolution(false, false, pending.Thrower, pending.Target, pending.MoveId, 0, pending.Definition.ThrowId);
                for (int i = 0; i < nextFighters.Length; i++)
                    nextFighters[i] = ReleaseGrab(nextFighters[i]);
                SeparateTech(nextFighters);
                pending = null;
            }
            else if (state.Frame == pending.StartedFrame + 2)
            {
                var attempts = new ThrowAttempt[2];
                attempts[pending.Thrower] = new ThrowAttempt(true, false, pending.Target,
                    pending.Definition, pending.MoveId, true);
                throwResolution = ApplyThrows(state.Frame, nextFighters, attempts, outcomes, false,
                    allowPending: false, out _);
                pending = null;
            }
            else throwResolution = default;
        }
        else
        {
            throwResolution = ApplyThrows(state.Frame, nextFighters, throwAttempts, outcomes, strikeClash,
                allowPending: true, out pending);
            if (pending is not null && TechPressed(state, input, pending.Target))
            {
                tech = true;
                throwResolution = new ThrowResolution(false, false, pending.Thrower, pending.Target, pending.MoveId, 0, pending.Definition.ThrowId);
                for (int i = 0; i < nextFighters.Length; i++) nextFighters[i] = ReleaseGrab(nextFighters[i]);
                SeparateTech(nextFighters);
                pending = null;
            }
        }

        if (throwResolution.Lock is { } committedLock)
        {
            if (_boxFixture?.Kind == FixtureGrabKind.Air)
            {
                // This original one-pose grab releases on contact, without carrying
                // an AirAttack in the ground-only ThrowLock checkpoint domain.
                ThrowLockStep immediate = AdvanceThrowLock(state.Frame, input, state, nextFighters, committedLock);
                if (immediate.Next != null || immediate.Tech)
                    throw new InvalidOperationException("Unexpected air throw timeline.");
                timelineEvents.AddRange(immediate.Events);
            }
            else throwLock = committedLock;
        }
        if (!lockActiveThisFrame && (throwResolution.Hit || throwResolution.Clash || tech))
            LimitThrowTravel(candidates, nextFighters);

        // ── 第 6c 阶段：飞行道具（D99）——已有实体移动/对撞/命中，随后本帧新生成的实体入列。
        //    放在近战与投技之后：近战优先占用目标本帧的受击资格（相杀/投技同理），
        //    投掷物作为独立实体仍然可以结算（不同来源互不取消），但每名目标每帧至多被
        //    一枚投掷物命中（按 ID 升序取第一枚）。
        if (!roundOutroPending && (_roster.Player1.Sequence != null || _roster.Player2.Sequence != null))
            StepSequence(state, input, nextFighters, outcomes, attackActive, ref contacts);
        if (!state.SuperPause.IsActive && !roundOutroPending &&
            (nextFighters[0].PendingReturn is not null || nextFighters[1].PendingReturn is not null))
            SettleReturnHits(nextFighters);
        bool throwImmune = lockActiveThisFrame || throwLock is not null;
        ProjectileStep projectileStep = StepProjectiles(state, nextFighters, candidates, hitDefense,
            new[] { throwImmune, throwImmune }, resolveFighterContacts: !roundOutroPending);

        // The event amount denotes applied life loss, not the previous tick's queue.
        if (roots != null)
            for (int i = 0; i < 2; i++)
                if (roots[i].PaidShot is {} paid)
                    projectileStep.Events.Add(new(roots[i].PaidGuard ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit, i, 1-i, "1100",
                        paid.Damage, ProjectileId: 1100));

        // Independent projectiles remain active. A hit to either participant cancels the unresolved grab.
        if (pending is not null && projectileStep.Events.Any(e => e.Type == BattleEventType.ProjectileHit))
            pending = null;

        // 攻击实例附属状态归一化（D100）：掩码属于「角色 + 发动帧」这一次攻击实例，
        // 不是角色本身。命中结算/投技结算/相杀会改写状态，必须在全部结算完成后统一核账：
        // 离开招式或换到新实例就清零，同一实例 Active → Recovery 则原样保留。
        for (int i = 0; i < nextFighters.Length; i++)
        {
            FighterState fighter = NormalizeLandingPlan(NormalizeSpawnMask(
                nextFighters[i], state.Fighters[i].MoveStartedFrame));
            // An independent second shot may interrupt a whiff after the
            // projectile pass. The existing Helper has its own lifetime.
            if (fighter.StrikeSequence is { Close:false } whiff && fighter.MoveId != whiff.MoveId)
                fighter = fighter with { StrikeSequence = null };
            if (!fighter.IsInMove && (fighter.InputFollowUpLatched || fighter.FollowUpCarryTicks != 0))
                fighter = fighter with { InputFollowUpLatched = false, FollowUpCarryX = default,
                    FollowUpCarryTicks = 0, FollowUpCarryRetention = default };
            if (fighter.HitDefPayloads is { } payloads && (!fighter.IsInMove ||
                fighter.MoveId != payloads.MoveId || fighter.MoveStartedFrame != payloads.AttackStartFrame))
                fighter = fighter with { HitDefPayloads = null };
            if (!fighter.IsInMove && fighter.ReversedStrike is not null)
                fighter = fighter with { ReversedStrike = null };
            // 脚本空中运动标记只属于「招式中的空中段」：被打击/投技/反制改写状态后统一清除，
            // 空中受击保留原有落地计划语义（D93）。
            if (fighter.AuthoredAirMotion && !fighter.IsInMove &&
                fighter.LogicState is not (FighterLogicState.Airborne or FighterLogicState.AirBlockstun))
                fighter = fighter with { AuthoredAirMotion = false };
            if (fighter.LastContactMoveTick.HasValue)
                fighter = NormalizeConfirms(fighter);
            if (fighter.DamageScript.RandomState != 0 && !fighter.IsInMove)
                fighter = fighter with { DamageScript = ClearDamageMove(fighter.DamageScript) };
            if ((fighter.CrouchReturnTicks < 0 && fighter.LogicState != FighterLogicState.Crouching) ||
                (fighter.CrouchReturnTicks > 0 && fighter.LogicState != FighterLogicState.Standing) || fighter.Health == 0)
                fighter = fighter with { CrouchReturnTicks = 0 };
            if (fighter.GroundReaction != default && (fighter.LogicState != FighterLogicState.Hitstun || fighter.Health == 0))
                fighter = fighter with { GroundReaction = default };
            if (fighter.LogicState is not (FighterLogicState.Standing or FighterLogicState.Crouching) &&
                (fighter.GuardWalkMomentum != FixedPoint.Zero || fighter.ProjectileGuardRecoveryRemaining != 0))
                fighter = fighter with { GuardWalkMomentum = FixedPoint.Zero, ProjectileGuardRecoveryRemaining = 0 };
            if (fighter.GroundGuardCrouching.HasValue &&
                (fighter.Health == 0 || fighter.LogicState != FighterLogicState.Blockstun && fighter.ProjectileGuardRecoveryRemaining == 0))
                fighter = fighter with { GroundGuardCrouching = null };
            nextFighters[i] = fighter;
        }

        // 连段收尾（D90）：恢复自由行动的角色清空旧记录（命中帧本身不会到这里——命中后必为受击状态）。
        UpdateCombos(nextFighters);

        // Optional practice rules run after every normal settlement and before round
        // adjudication. The UI never writes FighterState; recovery and anti-KO live here.
        if (_training is not null)
        {
            for (int i = 0; i < nextFighters.Length; i++)
            {
                FighterState fighter = nextFighters[i];
                if (_training.HealthRecoveryPerFrame > 0 && fighter.Health < fighter.MaxHealth &&
                    fighter.LogicState is not (FighterLogicState.Hitstun or FighterLogicState.Blockstun or
                        FighterLogicState.AirHitstun or FighterLogicState.AirBlockstun))
                {
                    int recovered = Math.Min(_training.HealthRecoveryPerFrame,
                        fighter.MaxHealth - fighter.Health);
                    if (recovered > 0)
                    {
                        fighter = fighter with { Health = fighter.Health + recovered };
                        _training.RecordRecovery(recovered);
                    }
                }
                if (_training.PreventKnockout && fighter.Health <= 0)
                    fighter = fighter with { Health = 1 };
                nextFighters[i] = fighter;
            }
            if (_training.InfinitePower)
                for (int i = 0; i < nextFighters.Length; i++)
                    nextFighters[i] = nextFighters[i] with { Power = FighterState.MaxPower };
            else if (_training.PowerRecoveryPerFrame > 0)
                for (int i = 0; i < nextFighters.Length; i++)
                {
                    FighterState fighter = nextFighters[i];
                    nextFighters[i] = fighter with
                    {
                        Power = Math.Min(FighterState.MaxPower,
                            fighter.Power + _training.PowerRecoveryPerFrame),
                    };
                }
            if (_training.TryTakePowerRequest(out int? requestedP1, out int? requestedP2))
                for (int i = 0; i < nextFighters.Length; i++)
                {
                    int? requested = i == 0 ? requestedP1 : requestedP2;
                    if (requested is { } value)
                        nextFighters[i] = nextFighters[i] with
                        {
                            Power = Math.Clamp(value, 0, FighterState.MaxPower),
                        };
                }
        }

        // ── MAX 计时（E1）：每个已提交战斗逻辑帧 −1（含 Hitstop 冻结帧，20 秒墙钟）。
        //    发动帧本身不扣减，使提交快照中的置位值恰好为 1200；整场暂停不进入本函数。
        for (int i = 0; i < nextFighters.Length; i++)
        {
            if (!candidates[i].MaxModeActivatedThisFrame && nextFighters[i].MaxModeRemainingFrames > 0)
                nextFighters[i] = nextFighters[i] with
                {
                    MaxModeRemainingFrames = nextFighters[i].MaxModeRemainingFrames - 1,
                };
        }

        // ── 第 7 阶段：KO 裁决（D89）——只依据<b>全部结算完成之后</b>的双方体力，
        //    双方同帧归零即 DoubleKO（不存在先手优势）；已结束的回合原样保留。
        //    终局演出（可选）：KO 帧先不结束回合，等招式/击飞/倒地全部停止后再结算。
        bool koDetected = _playRoundEndOutro && !state.Round.IsFinished &&
            (nextFighters[0].Health == 0 || nextFighters[1].Health == 0);
        RoundOutroState nextOutro = state.RoundOutro;
        if (koDetected && !nextOutro.IsActive)
        {
            RoundState decided = RoundState.FromFinalHealth(state.Round,
                nextFighters[0].Health, nextFighters[1].Health);
            nextOutro = RoundOutroState.Start(state.Frame, decided.Outcome, MaxRoundOutroFrames);
            if(_training is null && decided.WinnerFighterId is int won && _sourceObjects?.WinnerSelector(won) is not null &&
                _sourceObjects.WinnerDuration(won,decided.Reason)>0)
                nextOutro=nextOutro.WithSelectorRound(_winnerRoundNumber).WithKnockoutWait(_sourceObjects.KnockoutWaitSourceId(won));
        }
        if (koDetected && projectileStep.Projectiles.Any(p => p.IsHelperReturn))
            projectileStep = projectileStep with { Projectiles = projectileStep.Projectiles.Where(p => !p.IsHelperReturn).ToArray() };
        if(nextOutro.IsActive && nextOutro.SourceExit is null && _training is null && _sourceObjects?.RoundExit is not null)
            nextOutro=nextOutro.WithSourceExit(SourceRoundExitClock.Begin(nextOutro.StartFrame,_sourceMatch.WillEnd(nextOutro.Outcome)));
        bool sourceProgress=!state.ScriptedPause.IsActive && !state.SuperPause.IsActive && !IsMaxActivationScreenFrozen(_roster,state);
        SourceObjectsState? phaseObjects=null;
        if(state.RoundOutro.SourceExit is not null && _sourceObjects is not null) {
            if(state.RoundOutro.WinnerTick is int phaseTick && phaseTick<_sourceObjects.WinnerDuration(state.RoundOutro.WinnerSeat!.Value,state.RoundOutro.Reason) &&
                sourceProgress && !frozenThisFrame[state.RoundOutro.WinnerSeat.Value])
                phaseObjects=_sourceObjects.AdvanceWinnerOutro(state,nextFighters,state.RoundOutro.WinnerSeat.Value,phaseTick,state.RoundOutro.WinnerBranch?.Branch,_stage,random);
            else phaseObjects=_sourceObjects.AdvancePhase(state,nextFighters,state.RoundOutro.WinnerTick.HasValue?SourceObjectPhases.WinnerOutro:SourceObjectPhases.RoundOutro,_stage,
                state.SuperPause.IsActive?SourceObjectPause.Super:state.ScriptedPause.IsActive?SourceObjectPause.Scripted:SourceObjectPause.None,random);
        }
        bool outroActionsStopped = RoundOutroActionsStopped(nextFighters, projectileStep.Projectiles);
        RoundState nextRound;
        bool winnerStep=false;
        bool finishByTimeOver=false;
        if (nextOutro.IsActive)
        {
            // 演出年龄完全由权威帧号推导：同快照 + 同输入在任何模拟器实例上同时结束。
            int winDuration=nextOutro.WinnerSeat is int winner &&
                (_training is null || _sourceObjects?.WinnerSelector(winner) is null)
                ? _sourceObjects?.WinnerDuration(winner,nextOutro.Reason)??0 : 0;
            bool expired=nextOutro.SourceExit is not null?SourceExitForced(state):nextOutro.ExpiredAt(state.Frame);
            bool waitForHelper=_sourceObjects?.StillWaitingForKnockoutHelper(state,nextOutro)==true || _sourceObjects?.WaitingForPhaseObjects(state)==true;
            if(nextOutro.SourceExit is {} exitClock && _sourceObjects?.RoundExit is {} exitPolicy) {
                if(!expired && nextOutro.WinnerTick is int sourceTick && sourceTick<winDuration) {
                    winnerStep=sourceProgress && !frozenThisFrame[nextOutro.WinnerSeat!.Value];
                    if(winnerStep){
                        var branch=nextOutro.WinnerBranch;
                        if(branch is {} oldBranch)branch=_sourceObjects.WinnerSelector(nextOutro.WinnerSeat!.Value)!.Advance(oldBranch,sourceTick,winnerPhaseInput.ForPlayer(nextOutro.WinnerSeat.Value));
                        nextOutro=nextOutro.WithWinnerTick(sourceTick+1,branch);
                    }
                } else if(!expired && outroActionsStopped && !waitForHelper && nextOutro.WinnerTick is null && winDuration>0) {
                    var branch=nextOutro.SelectorRound is int round?_sourceObjects.WinnerSelector(nextOutro.WinnerSeat!.Value)!.Begin(round,nextOutro.StartFrame):(WinnerBranchState?)null;
                    nextOutro=nextOutro.WithWinnerTick(0,branch);
                }
                bool contentReady=outroActionsStopped && !waitForHelper && (winDuration==0 || nextOutro.WinnerTick>=winDuration);
                bool skip=((winnerPhaseInput.Player1|winnerPhaseInput.Player2)&InputBits.Taunt)!=0;
                var decision=exitClock.Advance(state.Frame,sourceProgress && state.Frame>nextOutro.StartFrame,contentReady,phaseObjects?.Assertions,skip,exitPolicy);
                if(decision.Finished) {
                    nextRound=RoundState.ForOutcome(nextOutro.Outcome,nextOutro.Reason);
                    finishByTimeOver=nextOutro.Reason is RoundEndReason.TimeOver or RoundEndReason.TimeOverDraw;
                    nextOutro=RoundOutroState.None;
                } else {nextOutro=nextOutro.WithSourceExit(decision.Clock);nextRound=state.Round;}
            } else {
            if (!expired && nextOutro.WinnerTick is int winTick && winTick<winDuration)
            {
                // The opted-in clock does not advance under an active freeze.
                winnerStep=!state.SuperPause.IsActive && !frozenThisFrame[nextOutro.WinnerSeat!.Value];
                if(winnerStep){
                    int seat=nextOutro.WinnerSeat!.Value;
                    var branch=nextOutro.WinnerBranch;
                    if(branch is {} oldBranch)
                        branch=_sourceObjects!.WinnerSelector(seat)!.Advance(oldBranch,winTick,winnerPhaseInput.ForPlayer(seat));
                    nextOutro=nextOutro.WithWinnerTick(winTick+1,branch);
                }
                nextRound=state.Round;
            }
            else if (!expired && outroActionsStopped && !waitForHelper && nextOutro.WinnerTick is null && winDuration>0 &&
                nextOutro.MaxFrames-nextOutro.AgeAt(state.Frame)>winDuration)
            {
                // This is the exact transition at which the original KO outro settled.
                // Clear battle objects now and begin the winner clock on the next committed tick.
                var branch=nextOutro.SelectorRound is int round ?
                    _sourceObjects!.WinnerSelector(nextOutro.WinnerSeat!.Value)!.Begin(round,nextOutro.StartFrame) : (WinnerBranchState?)null;
                nextOutro=nextOutro.WithWinnerTick(0,branch);
                nextRound=state.Round;
            }
            else if (expired || outroActionsStopped && !waitForHelper || nextOutro.WinnerTick.HasValue)
            {
                nextRound = RoundState.ForOutcome(nextOutro.Outcome, nextOutro.Reason);
                finishByTimeOver=nextOutro.Reason==RoundEndReason.TimeOver;
                nextOutro = RoundOutroState.None;
            }
            else
            {
                nextRound = state.Round;
            }
            }
        }
        else
        {
            nextRound = RoundState.FromFinalHealth(state.Round, nextFighters[0].Health, nextFighters[1].Health);
        }

        // ── 第 7b 阶段：权威回合计时（09B，D107/D108）——计时器是 BattleState 的一部分，
        //    只有「成功推进一个进行中战斗逻辑帧」才递减 1（Step 成功即代表该帧已提交）。
        //    Hitstop 冻结帧仍是一个成功提交的逻辑帧，照常扣时；暂停/未提交/被丢弃的时间预算
        //    不会走到这里；终局冻结在 Step 开头已返回，因此已结束回合不再扣时。
        //
        //    顺序即语义（D108）：本帧的攻击/伤害/防御/投技/飞行道具/KO 已全部结算完成，
        //    只有回合仍进行中（本帧没有 KO/DoubleKO）且计时从 1 归零，才按剩余体力比例
        //    裁决 Time Over —— 绝不因为计时归零就取消同帧已经合法成立的攻击。
        int? timerAfter = state.RoundTimerRemainingFrames;
        bool timeOverThisFrame = finishByTimeOver;
        bool openedTimeoutOutro = false;
        if (timerAfter.HasValue && !roundOutroPending)
        {
            int decremented = Math.Max(0, timerAfter.Value - 1);
            timerAfter = decremented;

            if (decremented == 0 && !nextRound.IsFinished && !koDetected)
            {
                FighterState p1 = nextFighters[0];
                FighterState p2 = nextFighters[1];
                RoundOutcome timeOutcome = TimeOverResolver.Resolve(
                    p1.Health, p1.MaxHealth, p2.Health, p2.MaxHealth);
                var verdict=RoundState.ForOutcome(timeOutcome,timeOutcome==RoundOutcome.Draw
                    ?RoundEndReason.TimeOverDraw:RoundEndReason.TimeOver);
                if(_playRoundEndOutro && _training is null && (_sourceObjects?.RoundExit is not null || verdict.WinnerFighterId is int timeoutWinner && _sourceObjects?.WinnerDuration(timeoutWinner,RoundEndReason.TimeOver)>0)) {
                    // Actual clock reaches zero after combat settlement; never a test-owned verdict or a fake KO.
                    nextOutro=verdict.WinnerFighterId is int timeoutSeat && _sourceObjects!.WinnerDuration(timeoutSeat,RoundEndReason.TimeOver)>0 ?
                        RoundOutroState.StartTimeoutWinner(state.Frame,timeOutcome,MaxRoundOutroFrames,_winnerRoundNumber):
                        RoundOutroState.StartVerdict(state.Frame,timeOutcome,verdict.Reason,MaxRoundOutroFrames);
                    if(_sourceObjects?.RoundExit is not null)nextOutro=nextOutro.WithSourceExit(SourceRoundExitClock.Begin(state.Frame,_sourceMatch.WillEnd(timeOutcome)));
                    openedTimeoutOutro=true;
                } else {
                    nextRound=verdict;
                    timeOverThisFrame=true;
                }
            }
        }

        if (nextRound.IsFinished || koDetected || openedTimeoutOutro)
        {
            // 角色死亡时必须倒地：地面受击/防御致死的 KO 直接转入倒地，
            // 击飞中的目标保持原轨迹，落地后自然进入倒地。
            if (_playRoundEndOutro)
                ForceKnockoutFall(nextFighters);
            for (int i = 0; i < nextFighters.Length; i++)
                if (nextFighters[i].DamageScript.RandomState != 0)
                    nextFighters[i] = nextFighters[i] with
                    {
                        DamageScript = ClearDamageMove(nextFighters[i].DamageScript) with { CounterAge = 0 },
                    };
            bool retainThrow = throwLock is not null && !nextRound.IsFinished && !openedTimeoutOutro &&
                nextFighters[throwLock.Thrower].Health > 0 &&
                nextFighters[throwLock.Thrower].LogicState is
                    FighterLogicState.Active or FighterLogicState.Recovery &&
                nextFighters[throwLock.Target].LogicState == FighterLogicState.Thrown;
            if (throwLock is not null && !retainThrow)
            {
                // 已结束的回合或投技双方状态不再满足锁定时，直接收尾到倒地。
                // Opt-in TimeOver cancels future timeline damage just like immediate TimeOver;
                // damage prior to the verdict already settled above. A KO can still retain its authored throw outro.
                int victim = throwLock.Target;
                nextFighters[victim] = nextFighters[victim] with
                {
                    LogicState = FighterLogicState.Knockdown,
                    MoveId = null,
                    PhaseRemainingFrames = 0,
                    StunRemainingFrames = 240,
                    MoveStartedFrame = -1,
                    MoveElapsedFrames = 0,
                    PositionY = FixedPoint.Zero,
                    VelocityX = FixedPoint.Zero,
                    VelocityY = FixedPoint.Zero,
                    JumpKind = JumpKind.None,
                    HitLaunchGravity = null,
                    LaunchReaction = null,
                    LandingKnockdownFrames = 0,
                    LandingWakeupFrames = 0,
                };
                throwLock = null;
            }
            pending = null;
        }

        // ── 第 8 阶段：战斗事件（D82）——由权威结算产生，帧内顺序固定。
        IReadOnlyList<BattleEvent> events = CollectEvents(
            state.Frame, nextFighters, candidates, outcomes, attackActive,
            throwAttempts, throwResolution, timelineEvents, strikeClash,
            projectileStep.Events, state.Round, nextRound, timeOverThisFrame, tech, reversed, reversingMoveId,sourceGuardAdvance?.PayNow,sourceGroundAdvance?.PayNow);

        // ── 第 9 阶段：朝向更新（D72）——基于结算后的最终状态与位置；
        //    被命中进入硬直的角色朝向冻结（非待机不转向）。
        for (int i = 0; i < nextFighters.Length; i++)
        {
            FighterState fighter = nextFighters[i];
            if (candidates[i].SourceNoAutoTurn ||
                fighter.LogicState is not (FighterLogicState.Standing or FighterLogicState.Crouching))
                continue; // PreJump/Airborne/动作/硬直朝向冻结。

            FixedPoint opponentX = nextFighters[1 - i].PositionX;
            if (opponentX > fighter.PositionX)
                nextFighters[i] = fighter with { Facing = Facing.Right };
            else if (opponentX < fighter.PositionX)
                nextFighters[i] = fighter with { Facing = Facing.Left };
            // X 相等：保持原朝向（平局不抖动，D72）。
        }

        if (_hasScriptedPause)
            UpdateScriptedStateClocks(state, nextFighters);

        // 结算可能把 Running/BackDash 直接改写为受击/击飞/倒地；移动时钟与影跳预备标记
        // 只属于它们各自的权威状态，必须在进入快照前归一化。
        for (int i = 0; i < nextFighters.Length; i++)
        {
            FighterState fighter = nextFighters[i];
            if (fighter.LogicState is not (FighterLogicState.Running or FighterLogicState.BackDash)
                && fighter.MovementTicks != 0)
                fighter = fighter with { MovementTicks = 0 };
            if (fighter.LogicState != FighterLogicState.PreJump &&
                (fighter.JumpHyper || fighter.PreJumpBufferedHorizontal.HasValue))
                fighter = fighter with { JumpHyper = false, PreJumpBufferedHorizontal = null };
            if(fighter.SourceAction is {} sourceState && sourceState.MoveId is not null &&
                (!fighter.IsInMove || sourceState.MoveId!=fighter.MoveId || sourceState.StartedFrame!=fighter.MoveStartedFrame))
                fighter=RetireSource(fighter);
            if (fighter.RecoveryInput.HasValue && (roundOutroPending || openedTimeoutOutro || koDetected || nextRound.IsFinished ||
                !RecoveryInputCapture.IsSameOwner(state.Fighters[i], fighter)))
                fighter = fighter with
                {
                    RecoveryInput = null,
                    Recognition = fighter.RecognitionState.DiscardActionAlternatives(state.Frame, includeCurrentFrame: true),
                };
            nextFighters[i] = fighter;
        }

        // SuperPause（E2）：已有停顿按帧推进；本帧新发动的招式在无停顿或停顿刚结束时接管。
        SuperPauseState advancedPause = AdvanceSuperPause(state.SuperPause);
        // E16 retains the ordinary host's verdict-entry cancellation. A later
        // valid SuperPause in the ongoing outro must not be canceled just
        // because the losing root remains at zero health on every tick.
        bool clearKoPause=koDetected && !(_sourceObjects?.HasRetainedNeutralOutro==true && state.RoundOutro.IsActive);
        SuperPauseState nextSuperPause = nextRound.IsFinished || clearKoPause || openedTimeoutOutro ? default
            : advancedPause.IsActive ? advancedPause
            : superPauseRequest ?? default;

        int snapshotVersion = reversed.HasValue ? Math.Max(state.StateVersion, BattleState.CurrentStateVersion) : state.StateVersion;
        if(nextFighters.Any(f=>f.SourceAction is not null))snapshotVersion=Math.Max(snapshotVersion,30);
        if (nextFighters.Any(f => f.HitDefPayloads is not null || f.MaxModeRemainingFrames > 0 ||
                f.LaunchReaction is { AirElapsedTicks: > 0 } || f.RecoveryProtectionRemainingFrames > 0 ||
                f.RecoveryAfterHit != default) ||
            nextSuperPause.IsActive || nextOutro.IsActive || projectileStep.Projectiles.Any(p =>
                p.DefinitionOwnerFighterId is not null || p.RemainingClashHits is not null || p.ReflectionCount != 0))
            snapshotVersion = Math.Max(snapshotVersion, BattleState.CurrentStateVersion);
        // -2 already ran ahead of settlement. Retain only its committed native
        // integer values on verdict, not reserved creations or late helper work.
        bool retainVerdictGlobals=nextRound.IsFinished || koDetected || openedTimeoutOutro;
        var nextObjects = retainVerdictGlobals?_sourceObjects?.RetainNativeVerdictGlobals(state.SourceObjects,globalFrame):state.SourceObjects;
        var verdictSourceState=nextObjects is not null && !ReferenceEquals(nextObjects,state.SourceObjects)?
            WithSourceObjectDomain(state,nextObjects,state.StateVersion):state;
        if(_sourceObjects?.HasRetainedNeutralOutro==true && (nextRound.IsFinished || nextOutro.IsActive || roundOutroPending)){
            var phasePause=(state.SuperPause.IsActive?SourceObjectPause.Super:SourceObjectPause.None) |
                (state.ScriptedPause.IsActive?SourceObjectPause.Scripted:SourceObjectPause.None);
            nextObjects=!state.RoundOutro.IsActive ?
                _sourceObjects.AdvanceRetainedVerdict(state,nextFighters,_stage,phasePause,globalFrame,random) :
                _sourceObjects.AdvancePhase(state,nextFighters,SourceObjectPhases.RoundOutro,_stage,phasePause,random);
            if(nextRound.IsFinished)nextObjects=_sourceObjects.Finish(nextObjects);
        }
        else if(phaseObjects is not null) {
            nextObjects=nextRound.IsFinished?_sourceObjects!.Finish(phaseObjects):state.RoundOutro.WinnerTick is null && nextOutro.WinnerTick.HasValue?
                _sourceObjects!.BeginWinnerDomain(phaseObjects):phaseObjects;
        }
        else if (nextOutro.WinnerTick.HasValue) {
            if (state.RoundOutro.WinnerTick is not int elapsed)
                nextObjects=_sourceObjects!.BeginWinnerDomain(nextObjects);
            else if(winnerStep)
                nextObjects=_sourceObjects!.AdvanceWinnerOutro(verdictSourceState,nextFighters,nextOutro.WinnerSeat!.Value,elapsed,nextOutro.WinnerBranch?.Branch,_stage,random);
        }
        else if(nextOutro.IsActive && _sourceObjects?.HasPhaseContinuations==true)
            nextObjects=_sourceObjects.AdvancePhase(verdictSourceState,nextFighters,SourceObjectPhases.RoundOutro,_stage,random:random);
        else if(nextOutro.KnockoutWaitSourceId.HasValue)
            nextObjects=_sourceObjects!.AdvanceKnockoutCarry(verdictSourceState,nextFighters,nextOutro,_stage);
        else if(!nextRound.IsFinished && (koDetected || roundOutroPending || nextOutro.IsActive) && nextObjects?.Explods is not null)
            nextObjects=SourceObjectPlan.AdvanceOutroEffects(verdictSourceState,nextFighters);
        else if (nextRound.IsFinished || koDetected || roundOutroPending || nextOutro.IsActive)
            nextObjects = _sourceObjects?.Finish(nextObjects);
        else if (_sourceObjects is not null)
            nextObjects = !state.SuperPause.IsActive && nextSuperPause.IsActive && globalFrame is not null
                ? _sourceObjects.CommitPauseEntryGlobals(state,nextFighters,input,_stage,globalFrame,actionCreations,effectFrame,random)
                : state.SuperPause.IsActive || nextSuperPause.IsActive
                ? _sourceObjects.AdvancePaused(state,nextFighters,input,SourceObjectPause.Super,_stage,requestedSuper:!state.SuperPause.IsActive,effects:effectFrame,random:random)
                : _sourceObjects.Advance(state,nextFighters,input,stage:_stage,resolvedBodies:objectCombat?.Bodies,preparedActivations:objectCombat?.Activated,activationScans:objectCombat?.Scans??0,global:globalFrame,actionCreations:actionCreations,effects:effectFrame,preparedActors:objectCombat?.Actors,incomingHits:objectCombat?.IncomingHits,targets:targets,
                    interruptedBinders:(outcomes[0] is not null?1:0)|(outcomes[1] is not null?2:0),random:random);
        if (nextOutro.SelectorDomain)
            snapshotVersion=BattleState.WinnerSelectorStateVersion;
        else if (nextOutro.WinnerTick.HasValue)
            snapshotVersion=BattleState.WinnerOutroStateVersion;
        else if (state.RoundOutro.WinnerTick.HasValue || state.RoundOutro.SelectorDomain)
            snapshotVersion=nextObjects?.SnapshotVersion??BattleState.CurrentStateVersion;
        else if (nextObjects is not null)
            snapshotVersion = Math.Max(snapshotVersion,nextObjects.SnapshotVersion);
        if(nextObjects?.Explods is not null)snapshotVersion=BattleState.SourceExplodsVersion;
        if(nextObjects?.PhaseModel==true)snapshotVersion=BattleState.SourceObjectPhasesVersion;
        CommitGroundHit(state,candidates,outcomes,nextFighters,sourceGroundAdvance,nextRound.IsFinished||nextOutro.IsActive);
        for(int i=0;i<nextFighters.Length;i++)
            if(outcomes[i] is not null&&(state.Fighter(i).SourceNeutral?.CommonGuardCursor is not null||
                candidates[i].PublicWalkCursor?.CommonGuardCursor is not null))
            {
                // The opt-in audit can identify the true site and materialize
                // its first native reaction cursor, but never commits a
                // partial/legacy Blockstun frame as a linked source reaction.
                var blocked=outcomes[i]!.Value;
                int other=1-i;
                var attacker=_roster.Fighter(other);
                var contactReceiver=_roster.Fighter(i);
                var own=attacker.SourceNeutral?.GuardContactOwner;
                var target=contactReceiver.SourceNeutral?.GuardContactOwner;
                if(blocked.Blocked&&blocked.SourceObjectId is null&&outcomes[other] is null&&
                    own is not null&&target is not null&&
                    candidates[i].PublicWalkCursor?.CommonGuardCursor is {} contactGuard&&blocked.ContactBox.HasValue&&
                    state.Fighter(i).PositionY==FixedPoint.Zero&&nextFighters[i].Health>0&&
                    state.Fighter(i).Facing!=state.Fighter(other).Facing&&
                    attacker.FindMoveById(blocked.MoveId)?.SourceProgram is {} program&&
                    nextFighters[other].SourceAction is {} action&&action.MoveId==blocked.MoveId&&
                    action.StartedFrame==blocked.AttackStartFrame&&action.ActiveHitDef==own.Site(program.State)&&
                    blocked.AcquisitionHitDefController==action.ActiveHitDef&&
                    blocked.KnockbackX==GuardDescriptorX(own,program.State,state.Fighter(i).Facing))
                {
                    var bound=own.Bind(program.State,target);
                    var reaction=bound.Enter(contactGuard.Posture=="C",
                        state.Fighter(i).Facing==Facing.Right?1:-1);
                    bool paymentAdmitted=blocked.SourceGuardPayment is {} debit?
                        debit.Valid&&own.Payment(program.State)==(debit.Damage,debit.AttackerPower,debit.ReceiverPower)&&
                        nextFighters[i].Health==debit.InitialLife&&nextFighters[i].Power==debit.InitialReceiverPower&&
                        nextFighters[other].Power==debit.InitialAttackerPower:
                        own.IsZeroPayment(program.State)&&blocked.AttackerPower==0&&blocked.DefenderPower==0;
                    if(paymentAdmitted&&blocked.Damage==0&&
                        sourceGuardAdvance is null&&AdmitsSourceGuardHost(state)&&!nextRound.IsFinished&&!nextOutro.IsActive&&
                        state.Fighter(other).HitstopRemainingFrames==0&&
                        nextFighters[i].PositionX==state.Fighter(i).PositionX&&nextFighters[other].PositionX==state.Fighter(other).PositionX)
                    {
                        if(own.Knockback(program.State)!=FixedPoint.Zero&&
                            (ExactGuardFloat(SourceFloat32.FromFixed(state.Fighter(i).PositionX))!=state.Fighter(i).PositionX||
                             ExactGuardFloat(SourceFloat32.FromFixed(state.Fighter(other).PositionX))!=state.Fighter(other).PositionX))
                            throw new ArgumentException("Source guard origin is not exactly projectable.");
                        var pendingGuard=new SourceGuardReactionState(other,blocked.MoveId,program.State,action.ActiveHitDef,
                            blocked.AttackStartFrame,state.Frame,reaction){Payment=blocked.SourceGuardPayment,
                                Motion=own.Knockback(program.State)==FixedPoint.Zero?null:
                                    new(state.Fighter(i).PositionX,state.Fighter(other).PositionX,state.Fighter(i).PositionX)};
                        nextFighters[i]=nextFighters[i] with {SourceNeutral=null,SourceGuardReaction=pendingGuard,
                            HitstopRemainingFrames=0,StunRemainingFrames=pendingGuard.ProjectionStun,
                            VelocityX=FixedPoint.Zero,KnockbackFriction=FixedPoint.Zero,
                            GroundGuardCrouching=reaction.Reaction.Posture=="C"};
                        nextFighters[other]=nextFighters[other] with {HitstopRemainingFrames=bound.InitialAttackerPause-1};
                        continue;
                    }
                    throw new SourceGuardContactBoundaryException(state.Frame,other,program.State,action.ActiveHitDef,
                        bound.InitialAttackerPause,blocked.Damage,blocked.AttackerPower,blocked.DefenderPower,reaction);
                }
                throw new ArgumentException("Unproved source guard contact/reaction.");
            }
        if(sourceGuardAdvance is {} guardAdvance)
        {
            int seat=guardAdvance.Seat;
            var prior=state.Fighter(seat);var after=nextFighters[seat];var pendingGuard=guardAdvance.Next;
            if(outcomes.Any(o=>o.HasValue)||nextRound.IsFinished||nextOutro.IsActive||
                after.LogicState!=FighterLogicState.Blockstun||after.MoveId!=null||after.HitstopRemainingFrames!=0||
                after.PositionX!=guardAdvance.ExpectedX||after.PositionY!=prior.PositionY||after.Facing!=prior.Facing||
                after.Health!=prior.Health||after.Power!=prior.Power||
                nextFighters[1-seat].PositionX!=state.Fighter(1-seat).PositionX)
                throw new ArgumentException("Competing source guard continuation.");
            if(guardAdvance.Returned is {} returned)
            {
                if(pendingGuard is not null||returned.CommonGuardCursor is not {} guardReturn)
                    throw new ArgumentException("Conflicting source guard return.");
                nextFighters[seat]=after with {SourceGuardReaction=null,SourceNeutral=returned,
                    LogicState=guardReturn.Posture=="C"?FighterLogicState.Crouching:FighterLogicState.Standing,
                    LogicStateTicks=1,StunRemainingFrames=0,GroundGuardCrouching=null,CrouchReturnTicks=0,
                    ProjectileGuardRecoveryRemaining=0,GuardWalkMomentum=FixedPoint.Zero};
            }
            else if(pendingGuard is not null)
                nextFighters[seat]=after with {SourceGuardReaction=pendingGuard,SourceNeutral=null,
                    StunRemainingFrames=pendingGuard.ProjectionStun,GroundGuardCrouching=pendingGuard.Clock.Reaction.Posture=="C"};
            else throw new ArgumentException("Missing source guard continuation.");
            // At the first active action following contact: native GH life
            // debit and both GH/MH power payouts, even during attacker pause.
            if(guardAdvance.PayNow?.Payment is {} payment)
            {
                if(nextFighters[1-seat].Power!=payment.InitialAttackerPower)
                    throw new ArgumentException("Competing source guard attacker payment.");
                nextFighters[seat]=GrantPower(nextFighters[seat] with {Health=payment.InitialLife-payment.Damage},payment.ReceiverPower);
                nextFighters[1-seat]=GrantPower(nextFighters[1-seat],payment.AttackerPower);
            }
        }
        // Real post-source contacts can interrupt the neutral program on either seat.
        // Do not retain its visual/clock while the native reaction owns the root.
        for(int i=0;i<nextFighters.Length;i++)
            if(nextFighters[i].SourceNeutral is not null &&
                ((nextFighters[i].SourceNeutral?.CommonGuardCursor is {} guard ? nextFighters[i].LogicState!=(guard.Posture=="C"?FighterLogicState.Crouching:FighterLogicState.Standing) :
                 nextFighters[i].SourceNeutral?.State==105 ? nextFighters[i].LogicState!=FighterLogicState.BackDash :
                 nextFighters[i].SourceNeutral?.State==106 ? nextFighters[i].LogicState!=FighterLogicState.BackDashLanding :
                 nextFighters[i].SourceNeutral?.State==50 ? nextFighters[i].LogicState!=FighterLogicState.Airborne :
                 _roster.Fighter(i).SourceNeutral?.HasAuthoredJump==true && nextFighters[i].SourceNeutral?.State==40 ? nextFighters[i].LogicState!=FighterLogicState.PreJump :
                 _roster.Fighter(i).SourceNeutral?.HasPublicCrouch==true && nextFighters[i].SourceNeutral?.State is 10 or 11 ? nextFighters[i].LogicState!=FighterLogicState.Crouching :
                 nextFighters[i].LogicState!=FighterLogicState.Standing) || nextFighters[i].MoveId is not null || nextRound.IsFinished || nextOutro.IsActive ||
                 !_roster.Fighter(i).SourceNeutral!.AdmitsMotion(nextFighters[i])))
                nextFighters[i]=nextFighters[i] with {SourceNeutral=null};
        // This controller lifecycle is independent from action hitstop. Explicit
        // scripted/MAX frozen paths return before this point; opponent SuperPause
        // freezes the affected root. A newly committed normal tick samples before
        // decrementing, just like the fixed native actor color timer.
        if(_sourceObjects is not null)for(int seat=0;seat<2;seat++)
            if(_sourceObjects.HasRootPalette(seat) && !state.SuperPause.Frozen(seat))
                nextFighters[seat]=nextFighters[seat] with {SourceLocalPaletteFx=SourceLocalPaletteFx.Advance(
                    state.Fighter(seat).SourceLocalPaletteFx,globalFrame?.PaletteUpdates?[seat])};
        if (nextRound.IsFinished || koDetected || openedTimeoutOutro)
            for (int i = 0; i < nextFighters.Length; i++)
                if (nextFighters[i].HasSequenceState)
                    nextFighters[i] = nextFighters[i] with
                    {
                        Var9Latch = false, ReflectionHelper = null, PendingReturn = null,
                        StrikeSequence = null, SequenceReaction = null,
                    };
        if (_hasReflection)
            snapshotVersion = BattleState.StrikeSequenceVersion;
        var nextState = new BattleState(frameAfter, nextFighters, snapshotVersion, nextRound,
            nextRound.IsFinished ? projectileStep.Projectiles.Where(p => p.SpawnFacing is null).ToArray()
                : projectileStep.Projectiles,
            projectileStep.NextProjectileId, timerAfter,
            nextRound.IsFinished || koDetected || openedTimeoutOutro ? null : pending,
            nextRound.IsFinished || koDetected || openedTimeoutOutro ? default
                : rootPause ?? (_hasScriptedPause ? AdvanceScriptedPause(state, candidates, projectileStep.Events) : default),
            nextRound.IsFinished ? null : throwLock,
            nextSuperPause,
            nextOutro.IsActive ? nextOutro : null, nextObjects);
        nextState=CommitTargetPhases(state,nextState,targetActionRoots,outcomes,objectCombat,targets);

        var clashEvents = events.Where(e => e.Type == BattleEventType.ProjectileClash).ToArray();
        var clashPositions = projectileStep.Events.Where(e => e.Type == BattleEventType.ProjectileClash).ToArray();
        var objectHitEvents=objectCombat is null ? Array.Empty<BattleEvent>() :
            events.Where(e=>e.SourceObjectId is not null && e.Type is BattleEventType.Hit or BattleEventType.Blocked).ToArray();
        var anchors = new EventAnchor[clashEvents.Length+objectHitEvents.Length];
        for (int i = 0; i < clashEvents.Length; i++)
            anchors[i]=new EventAnchor(clashEvents[i].EventId,
                clashPositions[i].AnchorX!.Value, clashPositions[i].AnchorY!.Value,
                clashPositions[i].ProjectileId, clashPositions[i].OtherProjectileId);
        for(int i=0;i<objectHitEvents.Length;i++) {
            var e=objectHitEvents[i];
            var impact=objectCombat!.Outgoing[e.TargetFighterId]!.Value;
            anchors[clashEvents.Length+i]=new EventAnchor(e.EventId,impact.X,impact.Y,SourceObjectId:impact.InstanceId);
        }
        List<AttackContactBox>? contactBoxes = null;
        foreach (CombatSettlement? outcome in outcomes)
            if (outcome?.ContactBox is { } hit)
                (contactBoxes ??= new()).Add(hit);
        foreach (ProjectileEvent stepEvent in projectileStep.Events)
            if (stepEvent.ContactBox is { } hit)
                (contactBoxes ??= new()).Add(hit);
        return new BattleStepResult(state.Frame, frameAfter, input, nextState, contacts, events, anchors, contactBoxes,
            objectCombat?.Receipts, _recordTargetAcquisitions ? CaptureRootAcquisitions(state,outcomes,objectCombat) : null)
            { ReceiverObservation=receiver, RootTraces = roots?.Select(root => root.Trace).ToArray() };
    }

    private const int AirAttackLandingFrames = 5;

    private static void CompleteAirAttackLanding(ref FighterCandidate c)
    {
        c.LogicState=FighterLogicState.Landing;c.MoveId=null;c.PhaseRemainingFrames=0;
        c.MoveStartedFrame=-1;c.MoveElapsedFrames=0;
        c.StunRemainingFrames=AirAttackLandingFrames;
        c.PositionY=FixedPoint.Zero;c.VelocityX=FixedPoint.Zero;c.VelocityY=FixedPoint.Zero;
        c.JumpKind=JumpKind.None;c.AuthoredAirMotion=false;c.AirAttackUsed=false;c.UpHeld=false;
        c.ProjectileSpawnMask=0;
    }

    private static FighterState RetireSource(FighterState fighter) => fighter with {
        SourceAction=fighter.SourceAction! with { MoveId=null,ActiveHitDef=-1,MoveType="I",
            TerminalRequested=false,EvaluatedHitDef=null },
        SourceVelocityX=FixedPoint.Zero,SourceVelocityY=FixedPoint.Zero,SourceVelocitySet=false
    };

    private FighterState[] AdvanceSourceTicks(BattleState state,FighterCandidate[] candidates,bool[] frozen,SourceObjectsState? sourceDomain,List<SourceActionCreation>? actionCreations,SourceExplodFrame? effects,SourceTargetFrame? targets,bool neutralEligible,bool pauseStarting,SourceRandomFrame? random,int?[]? entryAir,SourceRootNeutralState?[]? nativeBoundarySeeds)
    {
        var views=new FighterState[candidates.Length];
        for(int i=0;i<views.Length;i++) {
            var before=state.Fighter(i);var c=candidates[i];
            views[i]=NormalizeConfirms(OriginalPushPreview(before,c) with {
                MoveStartedFrame=c.MoveStartedFrame,
                ReversedStrike=c.MoveStartedFrame==before.MoveStartedFrame ? before.ReversedStrike : null });
        }
        targets?.Roots(views);
        var result=(FighterState[])views.Clone();
        for(int i=0;i<result.Length;i++) {
            if(state.SuperPause.Frozen(i) || state.PendingThrow is not null)continue;
            var before=state.Fighter(i);var fighter=views[i];var target=views[1-i];var definition=_roster.Fighter(i);
            bool authoredCrouchReturn=false;
            if(!frozen[i] && !candidates[i].AutomaticRootReturn && before.IsInMove &&
                definition.FindMoveById(before.MoveId!) is { SourceProgram: {} boundaryProgram } old &&
                !boundaryProgram.UsesAirPhysics && before.MoveElapsedFrames==old.TotalFrames-1 &&
                (fighter.MoveId!=before.MoveId || fighter.MoveStartedFrame!=before.MoveStartedFrame)) {
                // The outgoing animation boundary may write shared variables; it is not a second
                // movement tick and its terminal request does not belong to the incoming move.
                var boundary=boundaryProgram.Advance(before with { MoveElapsedFrames=old.TotalFrames },target,false,out _,out _,out _,
                    sourceDomain,i,actionCreations is null?null:actionCreations.Add,effects,state.Frame,targets,random,_sourceMatch.TeamRoundAges?.ForSeat(i));
                fighter=fighter with { SourceAction=boundary.SourceAction,SourceVelocityX=boundary.SourceVelocityX,
                    SourceVelocityY=boundary.SourceVelocityY,SourceVelocitySet=boundary.SourceVelocitySet };
                if(definition.SourceNeutral?.ReturnsToPublicCrouch(old)==true)
                {
                    if(candidates[i].MoveId is not null)throw new ArgumentException("Crouch return cannot be stolen by another action.");
                    authoredCrouchReturn=true;
                    candidates[i].LogicState=FighterLogicState.Crouching;
                }
            }
            if(fighter.IsInMove && definition.FindMoveById(fighter.MoveId!)?.SourceProgram is {} program) {
                fighter=program.Advance(fighter,target,frozen[i],out var dx,out var dy,out bool noAutoTurn,sourceDomain,i,actionCreations is null?null:actionCreations.Add,effects,state.Frame,targets,random,_sourceMatch.TeamRoundAges?.ForSeat(i));
                ref var c=ref candidates[i];
                c.SourceNoAutoTurn=noAutoTurn;
                Int128 motionX=(Int128)dx.RawValue*(c.Facing==Facing.Right ? 1 : -1);
                c.PositionX=FixedPoint.FromRaw((long)Int128.Clamp((Int128)c.PositionX.RawValue+motionX,long.MinValue,long.MaxValue));
                c.PositionY-=dy;
                if(program.UsesAirPhysics && !frozen[i])
                {
                    FixedPoint worldVX=c.Facing==Facing.Right ? fighter.SourceVelocityX : -fighter.SourceVelocityX;
                    AirborneTick air=AirborneMovement.Integrate(c.PositionX,c.PositionY,worldVX,-fighter.SourceVelocityY,
                        definition.Movement.JumpGravity,velocityBeforeGravity:true);
                    c.PositionX=air.PositionX;c.PositionY=air.PositionY;
                    c.VelocityX=air.VelocityX;c.VelocityY=air.VelocityY;
                    fighter=fighter with { SourceVelocityY=-air.VelocityY };
                    if(air.Landed)
                    {
                        CompleteAirAttackLanding(ref c);
                        fighter=RetireSource(fighter);
                    }
                }
                if(fighter.SourceAction!.TerminalRequested) {
                    authoredCrouchReturn=definition.SourceNeutral?.ReturnsToPublicCrouch(definition.FindMoveById(fighter.MoveId!))==true;
                    c.LogicState=authoredCrouchReturn?FighterLogicState.Crouching:FighterLogicState.Standing;c.MoveId=null;c.PhaseRemainingFrames=0;
                    c.MoveStartedFrame=-1;c.MoveElapsedFrames=0;
                    fighter=RetireSource(fighter);
                }
            } else if(fighter.SourceAction is { } detached && (detached.MoveId is not null ||
                detached.TerminalRequested || fighter.SourceVelocitySet || fighter.SourceVelocityX!=FixedPoint.Zero || fighter.SourceVelocityY!=FixedPoint.Zero))
                fighter=RetireSource(fighter);
            if(definition.SourceNeutral is {} rootNeutral) {
                ref var c=ref candidates[i];
                if(authoredCrouchReturn)
                {
                    if(!neutralEligible||frozen[i]||pauseStarting)throw new ArgumentException("Unproved frozen crouch return.");
                    fighter=fighter with{MoveId=null,SourceNeutral=rootNeutral.ReturnToPublicCrouch(fighter with {MoveId=null},state.Frame)};
                    c.LogicState=FighterLogicState.Crouching;
                }
                else if(c.PublicWalkCursor is {} walkCursor)
                    fighter=fighter with {SourceNeutral=walkCursor};
                else if(rootNeutral.HasPublicCrouch && c.MoveId is null &&
                    (before.SourceNeutral?.State is 10 or 11 or 12 && c.LogicState is FighterLogicState.Crouching or FighterLogicState.Standing ||
                     before.SourceNeutral?.State==0 && before.LogicState==FighterLogicState.Standing && c.LogicState==FighterLogicState.Crouching))
                {
                    if(neutralEligible&&!frozen[i])
                    {
                        var updated=rootNeutral.StepPublicCrouch(before.SourceNeutral,fighter,state.Frame,c.MovementInput.DownHeld);
                        fighter=fighter with{SourceNeutral=updated};
                        c.LogicState=updated.State is 10 or 11?FighterLogicState.Crouching:FighterLogicState.Standing;
                    }
                }
                else if(rootNeutral.HasPublicCrouch && c.LogicState==FighterLogicState.Crouching && c.MoveId is null && neutralEligible&&!frozen[i])
                    throw new ArgumentException("Public crouch entry requires an owned stationary standing root.");
                else if(rootNeutral.HasAuthoredJump && c.LogicState==FighterLogicState.PreJump && c.MoveId is null)
                {
                    if(neutralEligible && !frozen[i])
                    {
                        if(rootNeutral.HasPublicJump && before.SourceNeutral?.State!=40 &&
                           (before.LogicState!=FighterLogicState.Standing || before.SourceNeutral is not {State:0} ||
                            before.MoveId is not null || before.PositionX==target.PositionX ||
                            (before.Facing==Facing.Right)!=(before.PositionX<target.PositionX)))
                            throw new ArgumentException("Public jump entry requires proven stationary root and facing.");
                        fighter=fighter with {SourceNeutral=rootNeutral.StepAuthoredPrep(before.SourceNeutral,state.Frame,c.PhaseRemainingFrames,
                            c.MovementInput.BackHeld,c.MovementInput.ForwardHeld)};
                    }
                    else if(before.SourceNeutral?.State!=40) fighter=fighter with {SourceNeutral=null};
                }
                else if(rootNeutral.HasCommonFlight && c.LogicState==FighterLogicState.Airborne && c.MoveId is null &&
                   (before.SourceNeutral?.State==50 || before.LogicState==FighterLogicState.PreJump)) {
                    if(neutralEligible && !frozen[i] && !pauseStarting) {
                        var flight=before.SourceNeutral?.State==50?before.SourceNeutral:rootNeutral.SeedCommonFlight(state.Frame);
                        fighter=fighter with {SourceNeutral=rootNeutral.StepCommonFlight(flight!,fighter,definition.Movement.JumpGravity)};
                    } else if(before.SourceNeutral?.State!=50) fighter=fighter with {SourceNeutral=null};
                } else if(c.LogicState!=FighterLogicState.Standing || c.MoveId is not null)
                    fighter=fighter with {SourceNeutral=null};
                else if(neutralEligible && !frozen[i]) {
                    if(c.SourceLanding && before.SourceNeutral?.State==50)
                        fighter=fighter with {SourceNeutral=null};
                    // Native walking is still Standing; use committed directional
                    // intent, not displacement (which may come from push or clamp).
                    if(!c.SourceLanding && (!c.AutomaticRootReturn && c.MovementInput.HasStandingWalkIntent(before.LogicState,c.LogicState,c.PositionY) ||
                        before.LogicState.IsAirborneLike()) || c.CrouchReturnTicks>0 || c.PositionY!=FixedPoint.Zero ||
                        c.VelocityX!=FixedPoint.Zero || !rootNeutral.AdmitsMotion(fighter)) {
                        fighter=fighter with {SourceNeutral=null};
                        result[i]=fighter;targets?.Roots(result);
                        continue;
                    }
                    // -2 and native/CMD phase already ran. On an authored exit,
                    // re-enter the actual standing program with the last owned AIR,
                    // not the synthetic visual standing clip. Startup/native returns
                    // outside an authored motion use the explicitly linked birth AIR.
                    var leaving=before.MoveId is string priorMove?definition.FindMoveByIdOrNull(priorMove)?.SourceProgram:null;
                    var idle=c.SourceLanding ? rootNeutral.SeedCommonLanding(state.Frame) :
                        before.SourceNeutral??nativeBoundarySeeds?[i]??(entryAir?[i] is int activeAir?rootNeutral.SeedAfterEntryAnimation(state.Frame,activeAir):rootNeutral.Seed(state.Frame,leaving?.Animation,before.MoveElapsedFrames));
                    if(rootNeutral.NativeStandingTurn is not null) {
                        // Only the actual completed native opening grants this
                        // source control path. Current admitted authored returns
                        // have explicit ctrl=1; unknown ctrl inheritance is closed.
                        // StepWithSourceRandom has already verified the retained
                        // receipt and intentionally removes it inside StepCore.
                        if(_nativeOpeningSchedule is not {NativeRootExecution:true} opening || state.Frame<opening.TotalTicks)
                            throw new ArgumentException("Native standing Turn is missing its completed source control boundary.");
                        if(rootNeutral.ShouldNativeStandingTurn(true,"single",sourceDomain?.RootVariables?[i],fighter,target))
                            throw new InvalidOperationException("Ctrl=1 cannot run the admitted source Turn.");
                    }
                    if(!pauseStarting) {
                        var progress = rootNeutral.IsCommon ? rootNeutral.StepCommon(idle, fighter, state.Frame)
                            : rootNeutral.Step(idle, sourceDomain?.RootVariables?[i]);
                        idle=progress.State;
                        if(progress.StopVelocity)c.VelocityX=c.VelocityY=FixedPoint.Zero;
                    }
                    // A fresh competing SuperPause holds entry itself. Keep the
                    // exact AIR without consuming authored Time=0 until thaw.
                    fighter=fighter with {SourceNeutral=idle};
                }
            }
            result[i]=fighter;targets?.Roots(result);
        }
        return result;
    }

    // Payload consumption lasts for the whole move. MoveHitReset only releases the
    // source move-level contact latch, so a fresh group may connect in the next epoch.
    private readonly record struct ContactHistory(int Epoch,bool SameInstance,uint Groups,bool SourceLatch)
    {
        public static ContactHistory For(FighterState attacker,FighterState target) {
            bool source=attacker.SourceAction is { MoveId:not null } a && a.MoveId==attacker.MoveId && a.StartedFrame==attacker.MoveStartedFrame;
            int epoch=source?attacker.SourceAction!.ContactEpoch:0;
            bool same=attacker.MoveStartedFrame==target.LastHitAttackStartFrame;
            return new(epoch,same,same?target.LastHitContactGroups:0,same && source && epoch==target.LastHitContactEpoch);
        }
        public static uint Mask(int group) => group==0?0:1u<<(group-1);
        public bool Allows(uint group) => group==0 ? !SameInstance : (Groups & group)==0 && !SourceLatch;
    }

    private MoveReversalContact? FindMoveReversal(FighterState[] fighters)
    {
        IReadOnlyList<MoveReversal> Reversals(int seat) =>
            _roster.Fighter(seat).FindMoveById(fighters[seat].MoveId ?? "")?.Reversals ?? Array.Empty<MoveReversal>();
        IReadOnlyList<MoveReversal> p1 = Reversals(0);
        IReadOnlyList<MoveReversal> p2 = Reversals(1);
        if (p1.Count == 0 && p2.Count == 0)
            return null;

        IReadOnlyList<ActiveHitbox> LiveStrikes(int seat)
        {
            FighterState source = fighters[seat];
            FighterState target = fighters[1 - seat];
            FighterDefinition definition = _roster.Fighter(seat);
            var history=ContactHistory.For(source,target);
            return FighterBoxes.GetActiveHitboxesWithIndex(source, definition).Where(box =>
            {
                AttackDefinition attack = definition.FindMoveById(source.MoveId!)!.Attacks[box.AttackIndex];
                return !(attack.RespectsAirFollowupRestriction && target.LaunchReaction?.RestrictsAirFollowupFrom(seat) == true) &&
                    HitDetection.CanHitTarget(attack,target,_roster.UsePlayerRecoveryRules) &&
                    history.Allows(ContactHistory.Mask(attack.ContactGroup));
            }).ToArray();
        }

        MoveReversalContact? contact = MoveReversalResolver.Detect(fighters[0], fighters[1], p1, p2,
            p2.Count == 0 ? Array.Empty<ActiveHitbox>() : LiveStrikes(0),
            p1.Count == 0 ? Array.Empty<ActiveHitbox>() : LiveStrikes(1));
        if (contact is not { } reversal)
            return null;
        int sourceSeat = fighters[0].Id == reversal.SourceId ? 0 : 1;
        return reversal with { SourceId = sourceSeat, TargetId = 1 - sourceSeat };
    }

    private void ApplyMoveReversal(int frame, FighterState[] fighters, MoveReversalContact reversal)
    {
        int source = reversal.SourceId;
        int target = reversal.TargetId;
        FighterState victim = fighters[target];
        MoveDefinition move = _roster.Fighter(target).FindMoveById(victim.MoveId!)!;
        int group = move.Attacks[reversal.TargetAttackIndex].ContactGroup;
        fighters[source] = ConfirmReversal(frame, fighters[source], reversal.SourceHitstop);
        if (move.Attacks[reversal.TargetAttackIndex].RetainedHitDef is { } hitdef && victim.HitDefPayloads is { } retained)
            victim = victim with { HitDefPayloads = new HitDefPayloadState(retained.MoveId, retained.AttackStartFrame,
                retained.Payloads.Select(p => p.Identity == hitdef.Identity ? p with { Disabled = true } : p).ToArray()) };
        fighters[target] = victim with { ReversedStrike = new(frame, victim.MoveElapsedFrames, group),
            HitstopRemainingFrames = Math.Max(victim.HitstopRemainingFrames, reversal.TargetHitstop) };
    }

    private static FighterState ConfirmReversal(int frame, FighterState source, int freeze) => source with
    {
        HitConfirmFrame = frame,
        HitstopRemainingFrames = Math.Max(source.HitstopRemainingFrames, freeze),
        DamageScript = source.DamageScript.RandomState == 0 ? source.DamageScript
            : source.DamageScript with { Pause = Math.Max(source.DamageScript.Pause, freeze) },
    };

    private static void UpdateScriptedStateClocks(BattleState state, FighterState[] fighters)
    {
        for (int seat = 0; seat < fighters.Length; seat++)
        {
            FighterState previous = state.Fighter(seat);
            FighterState current = fighters[seat];
            bool sameState = current.IsInMove ? current.MoveStartedFrame == previous.MoveStartedFrame
                : current.LogicState == previous.LogicState;
            bool newReaction = current.HitstopRemainingFrames > previous.HitstopRemainingFrames &&
                HasHitMoveType(current.LogicState);
            bool sourceFlightTransition = previous.LaunchReaction?.Phase != current.LaunchReaction?.Phase &&
                (previous.LaunchReaction?.Phase, current.LaunchReaction?.Phase) !=
                    (LaunchReactionPhase.LyingImpact, LaunchReactionPhase.Lying);
            if (newReaction)
                fighters[seat] = current with { LogicStateTicks = 0 };
            else if (!sameState || sourceFlightTransition)
                fighters[seat] = current with { LogicStateTicks = 1 };
            else if (state.PendingThrow is null && (previous.HitstopRemainingFrames == 0 || HasHitMoveType(previous.LogicState)))
                fighters[seat] = current with { LogicStateTicks = checked(previous.LogicStateTicks + 1) };
        }
    }

    private bool HasGuardThreat(BattleState state, int defendingSeat)
    {
        int attackingSeat = 1 - defendingSeat;
        FighterDefinition attacker = _roster.Fighter(attackingSeat);
        return GuardThreat.IsThreatened(state.Fighter(defendingSeat), _roster.Fighter(defendingSeat),
            state.Fighter(attackingSeat), attacker, attacker.ForwardGuardDistance, state.Projectiles,
            state.Projectiles.Count == 0 ? null : ResolveProjectile);
    }

    /// <summary>The committed cut-in uses the same action window as the activation effect and immunity.</summary>
    public static bool IsMaxActivationScreenFrozen(FightRoster roster, BattleState state) =>
        IsMaxActivationFreezeTick(roster.Fighter(0), state.Fighter(0).MoveId, state.Fighter(0).MoveElapsedFrames) ||
        IsMaxActivationFreezeTick(roster.Fighter(1), state.Fighter(1).MoveId, state.Fighter(1).MoveElapsedFrames);

    public static bool IsMaxActivationFreezeTick(FighterDefinition definition, string? moveId, int tick) =>
        moveId is not null && definition.FindMoveById(moveId)?.MaxMode?.IsActivationEffectActive(tick) == true;

    // Applies only to edges captured by MAX, never to a newly pressed button in recovery.
    // Keep such an input until the first ordinary legal attempt (cancel or completed lock).
    private static bool StillActionLocked(FighterState fighter) => fighter.LogicState switch
    {
        FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.AirAttack or
        FighterLogicState.PreJump or FighterLogicState.BackDash or FighterLogicState.Knockdown or
        FighterLogicState.Airborne or FighterLogicState.AirHitstun or FighterLogicState.AirBlockstun or
        FighterLogicState.Thrown => true,
        FighterLogicState.Recovery => fighter.PhaseRemainingFrames > 1,
        FighterLogicState.RunStop or FighterLogicState.BackDashLanding or FighterLogicState.Landing or
        FighterLogicState.Wakeup or FighterLogicState.Hitstun or FighterLogicState.Blockstun =>
            fighter.StunRemainingFrames > 1 || fighter.LaunchReaction is not null,
        _ => false,
    };

    private static MovementInputState? TrackRecoveryMovementDuringPause(FighterState fighter, int? frames,
        RelativeInput input, int frame) => frames is > 0 && RecoveryInputCapture.OwnsSlot(fighter.LogicState)
        ? fighter.Movement.Advance(input, frame) : fighter.MovementInput;

    private BattleStepResult CommitMaxActivationPause(BattleState state, FrameInput input,
        FighterCandidate[] candidates,SourceRandomFrame? random)
    {
        var next = new FighterState[candidates.Length];
        var events = new List<BattleEvent>(2);
        for (int seat = 0; seat < candidates.Length; seat++)
        {
            FighterState before = state.Fighter(seat);
            FighterDefinition definition = _roster.Fighter(seat);
            FighterCandidate candidate = candidates[seat];
            int? actionFrames = _roster.ActionBufferFramesFor(seat);
            InputBits bits = input.ForPlayer(seat);
            RelativeInput resolved = DirectionResolver.Resolve(bits, before.Facing);
            // Sample actual directions and button edges while the world is held. In particular,
            // don't retain the other preview's consumed input on the activation frame.
            RecognitionState recognition = before.RecognitionState.AdvanceForRoster(_roster.FrozenReplayInputs, bits,
                before.Facing, state.Frame, seat, definition.Commands, useCommandPriority: definition.UseCommandPriority,
                inHitPause: before.HitstopRemainingFrames > 0, globalPaused: true, inMaxActivationPause: true,
                actionBufferFrames: actionFrames, actionInputLocked: actionFrames.HasValue, airActionInputLocked: actionFrames.HasValue,
                sourceHistory: UsesSourceHistory);
            RecoveryBufferedInput? recoveryInput = RecoveryInputCapture.Observe(
                before, definition, actionFrames, recognition, resolved, state.Frame);
            MovementInputState? movementInput = TrackRecoveryMovementDuringPause(before, actionFrames, resolved, state.Frame);
            if (movementInput.HasValue)
                movementInput = RecoveryInputCapture.ConsumeCapturedBackDash(movementInput.Value, recoveryInput, state.Frame);
            if (!IsMaxActivationFreezeTick(definition, candidate.MoveId, candidate.MoveElapsedFrames))
            {
                next[seat] = before with
                {
                    Recognition = recognition,
                    RecoveryInput = recoveryInput,
                    MovementInput = movementInput,
                    // MAX duration remains wall-clock; round clock/entity/pose clocks do not.
                    MaxModeRemainingFrames = Math.Max(0, before.MaxModeRemainingFrames - 1),
                };
                continue;
            }

            bool started = candidate.MoveStartedFrame == state.Frame && candidate.StartedMatch is not null;
            if (started)
            {
                // A recovery-buffered activation may outlive the original ordinary result.
                int recognized = candidate.StartedMatch!.RecognizedFrame;
                if (recognition.Buffer.Any(result => !result.Consumed && result.Match.RecognizedFrame == recognized))
                    recognition = recognition.WithStartedMoveInputConsumed(recognized);
                if (recoveryInput.HasValue)
                    recognition = recognition.DiscardActionAlternatives(state.Frame, includeCurrentFrame: true);
                int eventId = checked(state.Frame * BattleEvent.MaxEventsPerFrame + events.Count);
                events.Add(new BattleEvent(state.Frame, eventId, BattleEventType.MoveStarted,
                    seat, seat, candidate.MoveId, 0));
            }
            next[seat] = NormalizeConfirms(before with
            {
                Recognition = recognition,
                RecoveryInput = started ? null : recoveryInput,
                MovementInput = movementInput,
                PreJumpBufferedHorizontal = null,
                LogicState = candidate.LogicState,
                SourceNeutral = null,
                MoveId = candidate.MoveId,
                MoveStartedFrame = candidate.MoveStartedFrame,
                MoveElapsedFrames = candidate.MoveElapsedFrames,
                PhaseRemainingFrames = candidate.PhaseRemainingFrames,
                CrouchReturnTicks = candidate.CrouchReturnTicks,
                ProjectileGuardRecoveryRemaining = 0,
                GroundGuardCrouching = null,
                GuardWalkMomentum = candidate.GuardWalkMomentum,
                StunRemainingFrames = candidate.StunRemainingFrames,
                MovementTicks = candidate.MovementTicks,
                HitstopRemainingFrames = candidate.HitstopRemainingFrames,
                ProjectileSpawnMask = candidate.ProjectileSpawnMask,
                Power = candidate.Power,
                MaxModeRemainingFrames = candidate.MaxModeActivatedThisFrame
                    ? candidate.MaxModeRemainingFrames : Math.Max(0, candidate.MaxModeRemainingFrames - 1),
            });
        }
        var reasons=SourceObjectPause.MaxActivation |
            (state.SuperPause.IsActive?SourceObjectPause.Super:SourceObjectPause.None);
        var pausedObjects=_sourceObjects?.AdvancePaused(state,next,input,reasons,_stage,random:random)??state.SourceObjects;
        var committed = new BattleState(state.Frame + 1, next, pausedObjects?.PhaseModel==true?BattleState.SourceObjectPhasesVersion:pausedObjects?.Explods is not null?BattleState.SourceExplodsVersion:state.StateVersion, state.Round,
            state.Projectiles, state.NextProjectileId, state.RoundTimerRemainingFrames, state.PendingThrow,
            state.ScriptedPause, state.ThrowLock, AdvanceSuperPause(state.SuperPause), state.RoundOutro, pausedObjects);
        return new BattleStepResult(state.Frame, committed.Frame, input, committed, events: events.AsReadOnly());
    }

    /// <summary>SuperPause 每逻辑帧推进：冻结帧与发起方可动帧同步 −1。</summary>
    private static SuperPauseState AdvanceSuperPause(SuperPauseState pause)
    {
        if (!pause.IsActive)
            return default;
        int remaining = pause.RemainingFrames - 1;
        if (remaining <= 0)
            return default;
        return new SuperPauseState(pause.Initiator, remaining, Math.Max(0, pause.MovetimeRemaining - 1)){EndCommandBufferFrames=pause.EndCommandBufferFrames};
    }

    private static ScriptedPauseState AdvanceRootPause(ScriptedPauseState pause)
    {
        int first = Math.Max(0, pause.Player1Counter - 1);
        int second = Math.Max(0, pause.Player2Counter - 1);
        return new(first, second, first + second > 0);
    }

    private ScriptedPauseState AdvanceScriptedPause(BattleState state, FighterCandidate[] candidates,
        List<ProjectileEvent> events)
    {
        bool request = false;

        int AdvanceSeat(int seat)
        {
            FighterState previous = state.Fighter(seat);
            FighterState target = state.Fighter(1 - seat);
            int counter = state.ScriptedPause.ForSeat(seat);
            // Native victim shake keeps State -2 running. When both roots are in hit reactions,
            // the second root observes the first root's completed shake in the same native tick.
            bool scriptedShake = previous.HitLaunchGravity.HasValue && previous.HitstopRemainingFrames > 0;
            bool targetShakeEndsEarlier = seat == 1 && HasHitMoveType(previous.LogicState) &&
                target.HitLaunchGravity.HasValue && target.HitstopRemainingFrames == 1;
            if (counter != 0 && (previous.HitstopRemainingFrames == 0 || scriptedShake) && state.PendingThrow is null)
            {
                if (counter == ScriptedPauseState.ResetCounter)
                    counter = 0;
                if (counter > 0 && (target.HitstopRemainingFrames == 0 || targetShakeEndsEarlier))
                    counter++;

                // The native basic crouch transition resets State Time before the Pause controller
                // reads it, even when a command replaces the intermediate state on the same tick.
                bool crouchEntry = _roster.Fighter(seat).ResetPauseClockOnCrouchEntry &&
                    previous.LogicState == FighterLogicState.Standing && candidates[seat].DownHeld;
                request |= counter >= 2 && (crouchEntry || previous.LogicStateTicks % 2 == 0);
            }

            return events.Any(e => e.Source == seat && e.RequestPauseOnHit) ? 1 : counter;
        }

        int player1 = AdvanceSeat(0);
        int player2 = AdvanceSeat(1);
        return new ScriptedPauseState(player1, player2, request);
    }

    /// <summary>
    /// 命中结算（阶段 06B，D78/D79/D80）。
    ///
    /// <para><b>同时性（D80）</b>：先基于<b>同一份</b>结算前状态为双方各解析一个
    /// 命中结果，再统一应用——先处理的角色不会打断另一角色同帧成立的攻击
    /// （双方同帧互中时各自掉血并进入硬直，无相杀、无先手优势）。</para>
    ///
    /// <para><b>防御（D79）</b>：资格 = 帧末状态为站立/蹲下待机 + 按住「后」
    /// （输入按<b>帧开始朝向</b>解析，D46——帧末转身不回头解释本帧输入）。
    /// 高度表（D77）：High 只能站防、Low 只能蹲防、Mid 皆可。成功防御不掉血、
    /// 进入 Blockstun；否则命中：Health = max(0, Health − Damage) 并进入 Hitstun，
    /// 进行中的招式被中断（MoveId/阶段清空）。动作中（Startup/Active/Recovery）、
    /// PreJump 与已有硬直中<b>不能防御</b>。空中被击显式跳过（本阶段不做空中受击）。</para>
    ///
    /// <para>每次结算每名被击者至多应用一条接触（接触顺序由
    /// <see cref="HitDetection.Detect"/> 固定）；体力边界由 max(0, …) 保证，
    /// 不允许负数或溢出；同一命中只扣一次（重复命中抑制属 06C）。</para>
    /// </summary>
    private void AdvanceStrikeCapture(BattleState state, FighterState[] fighters, bool[] frozen)
    {
        if (state.PendingThrow is not null || state.ThrowLock is not null)
            return;

        // Derive ownership from the confirmed strike instance, not any incoming command.
        // Hitstop retains poses; the first movable controller tick starts the actual bind.
        for (int source = 0; source < 2; source++)
        {
            FighterState prior = state.Fighter(source);
            FighterState oldTarget = state.Fighter(1-source);
            if (_roster.Fighter(source).FindMoveByIdOrNull(prior.MoveId)?.StrikeCapture is not { } bind ||
                prior.HitConfirmFrame < 0 || prior.LastContactMoveTick is not { } contactTick || contactTick < bind.FirstHitTick ||
                oldTarget.LastHitAttackStartFrame != prior.MoveStartedFrame)
                continue;

            FighterState actor = fighters[source];
            FighterState target = fighters[1-source];
            if (frozen[source] && oldTarget.LogicState != FighterLogicState.Thrown)
                continue;
            bool binds = actor.Health > 0 && target.Health > 0 && actor.MoveId == prior.MoveId &&
                actor.MoveStartedFrame == prior.MoveStartedFrame;
            if (!binds && oldTarget.LogicState != FighterLogicState.Thrown &&
                actor.MoveStartedFrame != state.Frame)
                continue;

            var sign = actor.Facing == Facing.Right ? FixedPoint.One : -FixedPoint.One;
            // The source reserves the forward bind axis at the physical wall.
            var edge = _stage.ClampX(actor.Facing == Facing.Right ? _stage.MaxX - bind.GroundOffsetX
                : _stage.MinX + bind.GroundOffsetX);
            var boundBase = (actor.Facing == Facing.Right ? actor.PositionX > edge : actor.PositionX < edge)
                ? edge : actor.PositionX;
            fighters[source] = actor with { PositionX = boundBase };
            fighters[1-source] = target with
            {
                LogicState = binds ? FighterLogicState.Thrown : FighterLogicState.Knockdown,
                MoveId = null, MoveStartedFrame = -1, MoveElapsedFrames = 0, PhaseRemainingFrames = 0,
                PositionX = _stage.ClampX(boundBase + sign * (binds ? bind.AirOffsetX : bind.GroundOffsetX)),
                PositionY = binds ? actor.PositionY + bind.AirOffsetY : FixedPoint.Zero,
                VelocityX = FixedPoint.Zero, VelocityY = FixedPoint.Zero,
                Facing = actor.Facing == Facing.Right ? Facing.Left : Facing.Right,
                JumpKind = JumpKind.None, AuthoredAirMotion = false, AirAttackUsed = false,
                StunRemainingFrames = binds ? 0 : bind.GroundTicks,
                LandingWakeupFrames = 0, LandingKnockdownFrames = 0, HitLaunchGravity = null,
                HitstopRemainingFrames = 0, KnockbackFriction = FixedPoint.Zero,
                LaunchReaction = null, RecoveryAfterHit = default, RecoveryInput = null,
                HitConfirmFrame = -1, BlockConfirmFrame = -1, LastContactMoveTick = null,
            };
        }
    }

    private void AdvanceHitDefPayloads(FighterState[] fighters, bool[] frozen)
    {
        for (int seat = 0; seat < fighters.Length; seat++)
        {
            FighterState fighter = fighters[seat];
            HitDefPayloadState? previous = fighter.HitDefPayloads;
            if (previous is not null && (!fighter.IsInMove || previous.MoveId != fighter.MoveId ||
                previous.AttackStartFrame != fighter.MoveStartedFrame))
                previous = null;
            if (!frozen[seat] && fighter.IsInMove &&
                _roster.Fighter(seat).FindMoveById(fighter.MoveId!)?.ContactResetTicks.Contains(fighter.MoveElapsedFrames) == true)
            {
                fighter = fighter with { HitConfirmFrame = -1, BlockConfirmFrame = -1,
                    LastContactMoveTick = null, ReversedStrike = null };
            }
            var payloads = previous?.Payloads.ToList() ?? [];
            if (!frozen[seat] && fighter.IsInMove &&
                _roster.Fighter(seat).FindMoveById(fighter.MoveId!) is { } move)
            {
                foreach (var attack in move.Attacks.DistinctBy(a => a.RetainedHitDef?.Identity))
                {
                    if (attack.RetainedHitDef is not { } execution || !execution.Ticks.Contains(fighter.MoveElapsedFrames))
                        continue;
                    FighterState target = fighters[1 - seat];
                    if (execution.OnlyWhileUnconfirmed && (fighter.ReversedStrike is not null ||
                        fighter.HitConfirmFrame >= fighter.MoveStartedFrame || fighter.BlockConfirmFrame >= fighter.MoveStartedFrame))
                        continue;
                    HitDefPayload? old = previous?.Find(execution.Identity);
                    if (old?.ExecutedTick == fighter.MoveElapsedFrames)
                        continue;
                    var rules = _roster.Fighter(seat).DamageRules;
                    payloads.RemoveAll(p => p.Identity == execution.Identity);
                    bool counter = attack.DynamicDamage is not null
                        ? fighter.DamageScript.CounterAge > 0 : CounterHitRules.LegacyAttack(target, _roster.Fighter(1-seat));
                    payloads.Add(new HitDefPayload(execution.Identity, fighter.MoveElapsedFrames,
                        attack.DynamicDamage is { } damage ? rules!.EvaluatePayload(damage, fighter.DamageScript)
                            : counter ? attack.CounterDamage ?? attack.Damage : attack.Damage,
                        attack.DynamicGuardDamage is { } guard ? rules!.EvaluatePayload(guard, fighter.DamageScript) : attack.GuardDamage,
                        counter));
                }
            }
            fighters[seat] = fighter with { HitDefPayloads = payloads.Count == 0 ? null
                : new HitDefPayloadState(fighter.MoveId!, fighter.MoveStartedFrame, payloads) };
        }
    }

    private void AdvanceDamageScripts(BattleState state, FighterState[] nextFighters)
    {
        for (int i = 0; i < nextFighters.Length; i++)
        {
            if (_roster.Fighter(i).DamageRules is not { } rules)
                continue;

            FighterState before = state.Fighters[i];
            FighterState fighter = nextFighters[i];
            FighterState targetBefore = state.Fighters[1 - i];
            FighterState target = nextFighters[1 - i];
            // Both sides read the same frame-start attack activity; simultaneous entries are visible to both.
            bool targetAttacking = CounterHitRules.LegacyAttack(targetBefore, _roster.Fighter(1-i)) ||
                target.MoveStartedFrame == state.Frame &&
                (target.LogicState == FighterLogicState.Startup || target.LogicState == FighterLogicState.AirAttack &&
                 CounterHitRules.LegacyAttack(target, _roster.Fighter(1-i)));
            bool sameMove = fighter.IsInMove && (fighter.MoveStartedFrame == before.MoveStartedFrame ||
                fighter.MoveStartedFrame == state.Frame &&
                _roster.Fighter(i).FindMoveByIdOrNull(before.MoveId)?.ContactTransition is { RetainContactDivisor: true } continuation &&
                fighter.MoveId == continuation.TargetMoveId);
            DamageScriptState script = before.DamageScript.RandomState != 0 ? before.DamageScript
                : DamageScriptState.FromSeed(DamageScriptState.DefaultSeed, i);
            nextFighters[i] = fighter with
            {
                DamageScript = script.Advance(rules, targetAttacking, HasHitMoveType(targetBefore.LogicState),
                    sameMove, state.PendingThrow is not null),
            };
        }
    }

    private static bool HasHitMoveType(FighterLogicState state) =>
        state.IsHitReaction() || state is FighterLogicState.Blockstun or FighterLogicState.AirBlockstun;

    private static DamageRatio? SampleHitDefDefense(FighterState target,FighterDefinition definition) =>
        HasHitMoveType(target.LogicState) ? definition.HitDefOnHitDefenseMultiplier : null;

    private readonly record struct HitDefDefenseFrame(DamageRatio? First,DamageRatio? Second)
    {
        public DamageRatio? For(int seat) => seat==0?First:Second;
    }

    private static DamageScriptState ClearDamageMove(DamageScriptState state) =>
        state with { Pause = 0, ContactDivisor = 1, ContactPending = false };

    private static FighterState GrantPower(FighterState fighter, int amount) =>
        amount <= 0 ? fighter : fighter with { Power = Math.Min(FighterState.MaxPower, fighter.Power + amount) };

    private void ApplyCombatSettlement(
        BattleState state,
        FighterState[] fighters,
        IReadOnlyList<AttackContact> contacts,
        FighterCandidate[] candidates,
        CombatSettlement?[] outcomes,ObjectCombatFrame? objects,bool[] frozen,HitDefDefenseFrame hitDefense)
    {
        int frame=state.Frame;
        if (contacts.Count == 0 && objects is null)
            return;

        // 同时性：先解析双方结果（此时数组仍是结算前状态），再统一应用。
        // （CombatSettlement 含 string 引用，不可 stackalloc；接触帧才到达此处，2 元素分配可忽略。）
        if(contacts.Count>0)
            for (int defender = 0; defender < fighters.Length; defender++)
                outcomes[defender] = ResolveSettlement(defender, fighters, contacts,
                    candidates[defender].BackHeld, candidates[defender].DownHeld,hitDefense.For(defender));
        // Only two actually eligible root strikes can compete. Geometric contacts, inactive
        // HitDefs and already-consumed contact groups must never confer priority protection.
        // Index is defender, not attacker: suppress the outcome targeting the higher-priority actor.
        if (outcomes[0] is { Blocked:false, HitPriority: int fromOne } &&
            outcomes[1] is { Blocked:false, HitPriority: int fromZero } && fromOne != fromZero)
            outcomes[fromZero > fromOne ? 0 : 1] = null;
        if(objects is not null)ResolveObjectContacts(objects,fighters,candidates,outcomes,frozen,hitDefense);

        for (int defender = 0; defender < fighters.Length; defender++)
        {
            CombatSettlement? outcome = outcomes[defender];
            if (outcome is not CombatSettlement settled)
                continue;

            FighterState defenderState = fighters[defender];
            int attacker = 1 - defender;

            if (ReversalPlan?.Bank(attacker).SourceBirth?.Impact != null)
            {
                // Keep actual contact, confirmation and attack-instance dedupe.
                // The measured jab uses deferred life and common-state recoil.
                if (settled is not { Blocked: false, Damage: 78, AttackerPower: 0, DefenderPower: 0 } ||
                    settled.Hitstop != new HitstopPair(10, 10) || defenderState.LogicState != FighterLogicState.Standing)
                    throw new NotSupportedException("Unproved preliminary strike.");
                settled = settled with { Damage = 0, StunFrames = 11 + 9 + 2, Hitstop = new(10, 0),
                    KnockbackX = default, KnockbackFriction = default };
            }

            // 攻击者的确认记录（D91）：命中/防御确认只属于「当前攻击实例」。
            // 先于被击者状态写入，避免后面的 with 覆盖；实例身份由 MoveStartedFrame 校验。
            FighterState attackerState = fighters[attacker];
            if (settled.SourceObjectId is null && attackerState.IsInMove && attackerState.MoveStartedFrame == settled.AttackStartFrame)
            {
                fighters[attacker] = settled.Blocked
                    ? attackerState with { BlockConfirmFrame = frame }
                    : attackerState with { HitConfirmFrame = frame };
                if (_roster.Fighter(attacker).FindMoveById(settled.MoveId) is {} contactMove &&
                    (contactMove.TracksContactAge || contactMove.SourceProgram is not null))
                    fighters[attacker] = fighters[attacker] with { LastContactMoveTick = attackerState.MoveElapsedFrames };
                if (attackerState.DamageScript.RandomState != 0)
                    fighters[attacker] = fighters[attacker] with
                    {
                        DamageScript = attackerState.DamageScript with
                        {
                            Pause = settled.Hitstop.AttackerFrames,
                            ContactPending = settled.UsesContactDivisor,
                        },
                    };
            }

            // 连段（D90）：用<b>结算前</b>的状态判断目标是否仍在受击延续中；
            // 成功防御不增加命中数，并立即清空连段（防御方重新获得行动框架）。
            ComboState comboAfter = settled.Blocked
                ? ComboState.None
                : ComboState.AfterHit(defenderState.Combo, attacker, defenderState.LogicState.IsHitReaction());

            var deferred=TryDeferSourceGuardPayment(state,fighters,candidates,outcomes,defender,settled);
            var ordinaryDeferred=TryDeferGroundHitPayment(state,fighters,candidates,outcomes,defender,settled);
            var (healthAfter, appliedDamage) = deferred is not null || ordinaryDeferred is not null ? (defenderState.Health,0) : _roster.SettleAttackDamage(
                attacker, defender, defenderState.Health, settled.Damage);
            outcomes[defender] = settled with { Damage = appliedDamage, SourceGuardPayment=deferred,SourceGroundHitPayment=ordinaryDeferred };
            if (settled.Blocked)
            {
                fighters[defender] = defenderState with
                {
                    LogicState = defenderState.IsAirborne ? FighterLogicState.AirBlockstun : FighterLogicState.Blockstun,
                    GroundGuardCrouching = settled.FollowupGuardCrouching ??
                        ResolveGroundGuard(defenderState, _roster.Fighter(defender)),
                    MoveId = null,
                    PhaseRemainingFrames = 0,
                    StunRemainingFrames = settled.StunFrames,
                    Health = healthAfter,
                    // 防御击退（D92）：独立配置，默认 0；仍然遵守「速度与摩擦同时存在」不变式。
                    VelocityX = defenderState.IsAirborne ? defenderState.VelocityX : settled.KnockbackX,
                    VelocityY = defenderState.IsAirborne ? defenderState.VelocityY : FixedPoint.Zero,
                    KnockbackFriction = defenderState.IsAirborne ? FixedPoint.Zero : settled.KnockbackFriction,
                    // 被防御亦视为该攻击实例已结算（D81）：记录发动帧，抑制后续帧重复结算。
                    LastHitAttackStartFrame = settled.SourceObjectId is null ? settled.AttackStartFrame : defenderState.LastHitAttackStartFrame,
                    LastHitContactGroups = settled.SourceObjectId is null ? settled.ContactGroups : defenderState.LastHitContactGroups,
                    LastHitContactEpoch = settled.SourceObjectId is null ? settled.ContactEpoch : defenderState.LastHitContactEpoch,
                    // 被击者自身的动作被打断：攻击实例身份一并清除（防御者通常无动作，
                    // 但同帧互中时防御不成立，此处理覆盖所有路径）。
                    MoveStartedFrame = -1,
                    MoveElapsedFrames = 0, // 招式中断：动作时间随实例一并清除（D96）
                    // 被击者的攻击实例随之中断：确认帧属于旧实例，必须一并清空（D91 不变式）。
                    HitConfirmFrame = -1,
                    BlockConfirmFrame = -1,
                    ComboRecord = comboAfter,
                };
                if(deferred is null)
                {
                    fighters[attacker] = GrantPower(fighters[attacker], settled.AttackerPower);
                    fighters[defender] = GrantPower(fighters[defender], settled.DefenderPower);
                }
                continue; // 防御不会击飞：到此为止。
            }

            // Preserve the actual settlement receipt. The isolated probe commits
            // its life cost after the next globals, before any new collision.
            if (defender==_hitProbe?.Seat) healthAfter=defenderState.Health;

            if (settled.Launch)
            {
                // 击飞 / 空中追击（D93）：进入空中受击，速度由<b>攻击配置</b>决定（方向远离攻击者）。
                // 地面目标当帧位置仍为 0——位置从下一帧起由空中积分推进（Validate 允许 Y=0 且 vy>0）。
                fighters[defender] = defenderState with
                {
                    LogicState = FighterLogicState.AirHitstun,
                    MoveId = null,
                    PhaseRemainingFrames = 0,
                    StunRemainingFrames = 0,
                    Health = healthAfter,
                    VelocityX = settled.LaunchVelocityX,
                    VelocityY = settled.LaunchVelocityY,
                    JumpKind = JumpKind.None, // 击飞不是跳跃：不携带跳跃类型
                    KnockbackFriction = FixedPoint.Zero,
                    LandingKnockdownFrames = settled.KnockdownFrames,
                    LandingWakeupFrames = settled.WakeupFrames,
                    HitLaunchGravity = settled.LaunchGravity,
                    LaunchReaction = PlayerHitRecovery.ApplyGroundTechPermission(settled.LaunchReaction,
                        _roster.UsePlayerRecoveryRules, settled.ForceKnockdown) is { } profile
                            ? LaunchReactionState.Begin(profile, attacker, settled.NativeCounter) : null,
                    RecoveryAfterHit = _roster.UsePlayerRecoveryRules && settled.LaunchReaction is null &&
                        settled.ForceKnockdown ? new HitRecoveryState(ForcedKnockdown: true) : default,
                    LastHitAttackStartFrame = settled.SourceObjectId is null ? settled.AttackStartFrame : defenderState.LastHitAttackStartFrame,
                    LastHitContactGroups = settled.SourceObjectId is null ? settled.ContactGroups : defenderState.LastHitContactGroups,
                    LastHitContactEpoch = settled.SourceObjectId is null ? settled.ContactEpoch : defenderState.LastHitContactEpoch,
                    MoveStartedFrame = -1,
                    MoveElapsedFrames = 0, // 招式中断：动作时间随实例一并清除（D96）
                    HitConfirmFrame = -1,
                    BlockConfirmFrame = -1,
                    ComboRecord = comboAfter,
                };
            }
            else if (settled.AirHit)
            {
                // 空中被非击飞攻击命中（D93）：保持原轨迹继续下落，落地直接站起（无倒地计划）。
                fighters[defender] = defenderState with
                {
                    LogicState = FighterLogicState.AirHitstun,
                    MoveId = null,
                    PhaseRemainingFrames = 0,
                    StunRemainingFrames = 0,
                    Health = healthAfter,
                    VelocityX = defenderState.VelocityX,
                    VelocityY = defenderState.VelocityY,
                    JumpKind = JumpKind.None,
                    KnockbackFriction = FixedPoint.Zero,
                    LandingKnockdownFrames = 0,
                    LandingWakeupFrames = 0,
                    HitLaunchGravity = defenderState.LaunchReaction is null or { Phase: LaunchReactionPhase.AirTech }
                        ? null : defenderState.HitLaunchGravity,
                    LaunchReaction = defenderState.LaunchReaction?.Phase == LaunchReactionPhase.AirTech
                        ? null : defenderState.LaunchReaction,
                    RecoveryAfterHit = default,
                    LastHitAttackStartFrame = settled.SourceObjectId is null ? settled.AttackStartFrame : defenderState.LastHitAttackStartFrame,
                    LastHitContactGroups = settled.SourceObjectId is null ? settled.ContactGroups : defenderState.LastHitContactGroups,
                    LastHitContactEpoch = settled.SourceObjectId is null ? settled.ContactEpoch : defenderState.LastHitContactEpoch,
                    MoveStartedFrame = -1,
                    MoveElapsedFrames = 0, // 招式中断：动作时间随实例一并清除（D96）
                    HitConfirmFrame = -1,
                    BlockConfirmFrame = -1,
                    ComboRecord = comboAfter,
                };
            }
            else
            {
                // 地面命中（D92）：进入受击硬直，可携带逐帧衰减的水平击退。
                fighters[defender] = defenderState with
                {
                    LogicState = FighterLogicState.Hitstun,
                    GroundReaction = ResolveGroundReaction(defenderState, _roster.Fighter(defender),
                        settled.GroundReaction, settled.FollowupGuardCrouching),
                    MoveId = null,
                    PhaseRemainingFrames = 0,
                    StunRemainingFrames = settled.StunFrames,
                    Health = healthAfter,
                    VelocityX = settled.KnockbackX,
                    VelocityY = FixedPoint.Zero,
                    KnockbackFriction = settled.KnockbackFriction,
                    LastHitAttackStartFrame = settled.SourceObjectId is null ? settled.AttackStartFrame : defenderState.LastHitAttackStartFrame,
                    LastHitContactGroups = settled.SourceObjectId is null ? settled.ContactGroups : defenderState.LastHitContactGroups,
                    LastHitContactEpoch = settled.SourceObjectId is null ? settled.ContactEpoch : defenderState.LastHitContactEpoch,
                    MoveStartedFrame = -1, // 招式中断（D78）：实例身份随 MoveId 一并清除。
                    MoveElapsedFrames = 0, // 动作时间随实例一并清除（D96）。
                    // 确认帧属于被中断的旧实例，必须一并清空（D91 不变式）。
                    HitConfirmFrame = -1,
                    BlockConfirmFrame = -1,
                    ComboRecord = comboAfter,
                };
            }
            // Practice restores nominally lethal hits to 1 HP at commit. The victim
            // still receives air recovery; damage accounting keeps using the raw result.
            if (_roster.UsePlayerRecoveryRules && settled.CanAutoAirTech && SurvivesHit(healthAfter))
            {
                FighterState recovery = fighters[defender];
                fighters[defender] = PlayerHitRecovery.BeginAutomaticAirTech(recovery,
                    _roster.Fighter(defender).Movement,
                    settled.Launch ? recovery.HitLaunchGravity : defenderState.HitLaunchGravity);
            }
            if(ordinaryDeferred is null)
            {
                fighters[attacker] = GrantPower(fighters[attacker], settled.AttackerPower);
                fighters[defender] = GrantPower(fighters[defender], settled.DefenderPower);
            }
        }

        // 每人取自己收到的最大停顿；D81 去重保证每个攻击实例只结算一次。
        // 写入发生在全部状态应用之后，避免 with 覆盖。
        for (int defender = 0; defender < fighters.Length; defender++)
        {
            if (outcomes[defender] is not CombatSettlement settled || settled.Hitstop == default)
                continue;

            int attacker = 1 - defender;
            if(settled.SourceObjectId is null)fighters[attacker] = fighters[attacker] with
            {
                HitstopRemainingFrames = Math.Max(
                    fighters[attacker].HitstopRemainingFrames, settled.Hitstop.AttackerFrames),
            };
            // In this HitDef the receiver's 1 is get-hit shake, not HitPause.
            if (defender==_hitProbe?.Seat) continue;
            fighters[defender] = fighters[defender] with
            {
                HitstopRemainingFrames = Math.Max(
                    fighters[defender].HitstopRemainingFrames, settled.Hitstop.DefenderFrames),
            };
        }
    }

    /// <summary>
    /// 采集本帧的<b>投技尝试</b>（阶段 08B，D97）。必须在命中结算<b>之前</b>调用：
    /// 结算会把被打中的人送进 Hitstun，事后判断「能不能抓」会得到完全不同的答案。
    ///
    /// <para>资格 = 处于 Active + 招式配置了投技 + 当前经过帧在该投技的生效窗口 +
    /// 目标状态可投（<see cref="ThrowDefinition.AllowsTarget"/>，空中/倒地/起身一律不可）+
    /// 目标在投技者<b>面前</b>且水平距离 ≤ 范围 + 本实例尚未抓过该目标（D81 同构去重）。</para>
    /// </summary>
    private ThrowAttempt[] CollectThrowAttempts(
        FighterState[] fighters, FightRoster roster, bool[] frozenThisFrame, FighterCandidate[] candidates)
    {
        var attempts = new ThrowAttempt[fighters.Length];

        for (int i = 0; i < fighters.Length; i++)
        {
            if (frozenThisFrame[i])
                continue; // 冻结帧不推进动作时间，生效帧会重复成立。

            FighterState attacker = fighters[i];
            bool airGrab = _boxFixture?.Kind == FixtureGrabKind.Air;
            if (attacker.LogicState != (airGrab ? FighterLogicState.AirAttack : FighterLogicState.Active)
                || attacker.MoveId is null)
                continue;

            MoveDefinition? move = roster.Fighter(i).FindMoveById(attacker.MoveId);
            if (move is null || move.Throws.Count == 0)
                continue;

            int elapsed = airGrab ? attacker.MoveElapsedFrames - move.StartupFrames
                : move.ActiveFrames - attacker.PhaseRemainingFrames;
            if (airGrab && (elapsed < 0 || elapsed >= move.ActiveFrames))
                continue;

            ThrowDefinition? definition = null;
            int firstActive = int.MaxValue;
            for (int t = 0; t < move.Throws.Count; t++)
            {
                ThrowDefinition candidate = move.Throws[t];
                if (candidate.FirstActiveFrame < firstActive)
                    firstActive = candidate.FirstActiveFrame;
                if (definition is null
                    && elapsed >= candidate.FirstActiveFrame
                    && elapsed <= candidate.LastActiveFrame)
                {
                    definition = candidate;
                }
            }

            if (definition is null)
                continue;

            int target = 1 - i;
            FighterState defender = fighters[target];
            bool inRange = !candidates[target].ProtectWakeup
                && defender.LastThrowStartFrame != attacker.MoveStartedFrame
                && !IsMoveInvulnerable(roster.Fighter(target), defender, HitImmunity.Throw)
                && (_boxFixture is {} fixture
                    ? fixture.Touches(attacker, defender, definition)
                    : _contract?.Route.Source is {} program
                    ? program.Touches(attacker,defender)
                    : definition.AllowsTarget(defender.LogicState)
                       && IsWithinThrowReach(attacker, defender, definition.Range));

            attempts[i] = new ThrowAttempt(
                Active: true,
                FirstActive: elapsed == firstActive,
                TargetIndex: target,
                Definition: definition,
                MoveId: attacker.MoveId,
                InRange: inRange);
        }

        return attempts;
    }

    /// <summary>
    /// 投技的几何资格（D97）：目标必须在投技者<b>面前</b>且水平中心距离 ≤ 范围。
    /// 位置完全重合时视为可抓（确定性的平局规则，与 D92 的「方向退化」同源）。
    /// </summary>
    private static bool IsWithinThrowReach(
        FighterState attacker, FighterState defender, FixedPoint range)
    {
        // 只有地面目标可投（状态由 ThrowDefinition.AllowsTarget 先筛过），且必须同时满足
        // 逻辑地面资格与贴地高度——脚本空中运动的最后一个 tick 虽然 Y=0，原版仍是 StateType=A。
        if (defender.PositionY != FixedPoint.Zero || defender.IsAirborne)
            return false;

        FixedPoint dx = defender.PositionX - attacker.PositionX;
        FixedPoint distance = dx < FixedPoint.Zero ? -dx : dx;
        if (distance > range)
            return false;

        if (dx == FixedPoint.Zero)
            return true; // 完全重合：允许（平局规则固定）。

        bool inFront = attacker.Facing == Facing.Right
            ? dx > FixedPoint.Zero
            : dx < FixedPoint.Zero;
        return inFront;
    }

    /// <summary>
    /// 攻击相杀的<b>状态应用</b>（阶段 08C，D98）：双方的攻击实例同时被打断，直接进入
    /// 本招式的 <see cref="FighterLogicState.Recovery"/>（剩余帧 = 该招式的 RecoveryFrames）。
    ///
    /// <para><b>为什么是 Recovery</b>：它是既有状态里唯一「合法携带 MoveId/MoveStartedFrame、
    /// 不产生攻击框、走完就能回到待机重新行动」的状态——不需要新状态，也不会绕过 D62 的校验。
    /// 进入 Recovery 后 <c>GetActiveHitboxes</c> 立即为空，因此同一实例不会在下一次
    /// Active 帧重复相杀；确认帧一并清空（旧实例的确认不能带到新阶段）。</para>
    ///
    /// <para>相杀停顿取双方招式 <c>HitstopFrames</c> 的较大值（D96 同一套字段），
    /// 冻结期间不会再产生任何相杀/命中事件。</para>
    /// </summary>
    private static void ApplyStrikeClash(FighterState[] fighters, FightRoster roster)
    {
        int hitstop = 0;

        for (int i = 0; i < fighters.Length; i++)
        {
            FighterState fighter = fighters[i];
            if (fighter.LogicState != FighterLogicState.Active || fighter.MoveId is null)
                continue;

            MoveDefinition? move = roster.Fighter(i).FindMoveById(fighter.MoveId);
            if (move is null)
                continue;

            if (move.Attacks.Count == 0)
                continue;

            for (int a = 0; a < move.Attacks.Count; a++)
                hitstop = Math.Max(hitstop, move.Attacks[a].HitstopFrames);

            fighters[i] = fighter with
            {
                LogicState = FighterLogicState.Recovery,
                PhaseRemainingFrames = move.RecoveryFrames,
                HitConfirmFrame = -1,
                BlockConfirmFrame = -1,
            };
        }

        if (hitstop <= 0)
            return;

        for (int i = 0; i < fighters.Length; i++)
        {
            fighters[i] = fighters[i] with
            {
                HitstopRemainingFrames = Math.Max(fighters[i].HitstopRemainingFrames, hitstop),
            };
        }
    }

    // Throw timelines and tech can write a new bind/release position after the
    // movement phase. Also cap those offsets before contact/projectile queries.
    private void LimitThrowTravel(FighterCandidate[] before, FighterState[] after)
    {
        if (!_stage.MaximumFighterSeparation.HasValue)
            return;
        var (first, second) = _stage.LimitScreenTravel(
            before[0].PositionX, before[1].PositionX, after[0].PositionX, after[1].PositionX);
        if (first != after[0].PositionX) after[0] = after[0] with { PositionX = first };
        if (second != after[1].PositionX) after[1] = after[1] with { PositionX = second };
    }

    private void SeparateTech(FighterState[] fighters)
    {
        int left = fighters[0].PositionX <= fighters[1].PositionX ? 0 : 1;
        int right = 1 - left;
        fighters[left] = fighters[left] with { PositionX = _stage.ClampX(fighters[left].PositionX - FixedPoint.FromInt(8)) };
        fighters[right] = fighters[right] with { PositionX = _stage.ClampX(fighters[right].PositionX + FixedPoint.FromInt(8)) };
    }

    private static bool TechPressed(BattleState state, FrameInput input, int target)
    {
        const InputBits chord = InputBits.LightPunch | InputBits.LightKick;
        InputBits now = input.ForPlayer(target);
        return (now & chord) == chord && (state.Fighter(target).RecognitionState.HeldAttacks & chord) != chord;
    }

    private static FighterState ReleaseGrab(FighterState fighter) => fighter with {
        LogicState = FighterLogicState.Standing, MoveId = null, PhaseRemainingFrames = 0,
        StunRemainingFrames = 0, MoveStartedFrame = -1, MoveElapsedFrames = 0,
        VelocityX = FixedPoint.Zero, VelocityY = FixedPoint.Zero, KnockbackFriction = FixedPoint.Zero,
        HitConfirmFrame = -1, BlockConfirmFrame = -1, ProjectileSpawnMask = 0,
        LandingKnockdownFrames = 0, LandingWakeupFrames = 0, ComboRecord = ComboState.None
    };

    /// <summary>
    /// 投技仲裁与结算（阶段 08B，D97）。<b>唯一冲突规则表</b>：
    /// <list type="number">
    /// <item>投技者本帧被<b>有效打击命中</b>（非防御）→ 投技被打断，不成立；</item>
    /// <item>目标本帧被有效打击命中 → 抓不住（避免同帧双重结算）；</item>
    /// <item>双方本帧都有有效投技 → <b>互相冲突，两边都不成立</b>（不固定 P1 先手），发一条 ThrowClash；</item>
    /// <item>否则该投技成立：扣血 → 目标倒地 → 沿「远离投技者」方向平移（D70 边界 + D73 间距）。</item>
    /// </list>
    /// </summary>
    private ThrowResolution ApplyThrows(
        int frame,
        FighterState[] fighters,
        ThrowAttempt[] attempts,
        CombatSettlement?[] outcomes,
        bool strikeClash,
        bool allowPending,
        out PendingThrow? pending)
    {
        pending = null;
        bool[] interrupted = new bool[fighters.Length];
        for (int i = 0; i < fighters.Length; i++)
        {
            // 被有效打击命中、或本帧攻击相杀（招式被迫中断）→ 投技不成立。
            interrupted[i] = strikeClash || outcomes[i] is CombatSettlement { Blocked: false };
        }

        bool[] valid = new bool[fighters.Length];
        for (int i = 0; i < fighters.Length; i++)
        {
            if (!attempts[i].Active || !attempts[i].InRange || interrupted[i])
                continue;
            if (interrupted[attempts[i].TargetIndex])
                continue;
            valid[i] = true;
        }

        if (valid[0] && valid[1])
            return new ThrowResolution(Clash: true, Hit: false, Thrower: 0, Target: 1, MoveId: null, Damage: 0);

        int thrower = valid[0] ? 0 : valid[1] ? 1 : -1;
        if (thrower < 0)
            return default;

        ThrowAttempt attempt = attempts[thrower];
        ThrowDefinition definition = attempt.Definition
            ?? throw new InvalidOperationException(
                $"帧 {frame}：投技仲裁内部错误（角色 {thrower} 的尝试缺少定义）。");

        int target = attempt.TargetIndex;
        FighterState attacker = fighters[thrower];
        FighterState defender = fighters[target];

        if (definition.Timeline is { } timeline)
        {
            ThrowBindSegment bind = timeline.BindAt(0);
            FixedPoint sign = attacker.Facing == Facing.Right ? FixedPoint.One : -FixedPoint.One;
            FixedPoint bindX = _stage.ClampX(attacker.PositionX + sign * bind.OffsetX);

            fighters[target] = defender with
            {
                LogicState = FighterLogicState.Thrown,
                MoveId = null,
                PhaseRemainingFrames = 0,
                StunRemainingFrames = 0,
                MoveStartedFrame = -1,
                MoveElapsedFrames = 0,
                VelocityX = FixedPoint.Zero,
                VelocityY = FixedPoint.Zero,
                JumpKind = JumpKind.None,
                PositionX = bindX,
                PositionY = bind.OffsetY,
                Facing = attacker.Facing == Facing.Right ? Facing.Left : Facing.Right,
                KnockbackFriction = FixedPoint.Zero,
                LandingKnockdownFrames = 0,
                LandingWakeupFrames = 0,
                HitLaunchGravity = null,
                LaunchReaction = null,
                HitConfirmFrame = -1,
                BlockConfirmFrame = -1,
                LastThrowStartFrame = attacker.MoveStartedFrame,
                ComboRecord = ComboState.AfterHit(
                    defender.Combo, thrower, defender.LogicState.IsHitReaction()),
            };

            FighterState attackerCommit = fighters[thrower];
            if (attackerCommit.IsInMove && attackerCommit.MoveStartedFrame == attacker.MoveStartedFrame)
                fighters[thrower] = attackerCommit with { HitConfirmFrame = frame };

            return new ThrowResolution(
                Clash: false, Hit: true, Thrower: thrower, Target: target,
                MoveId: attempt.MoveId, Damage: 0,
                Lock: new ThrowLock(thrower, target, attacker.MoveStartedFrame, attempt.MoveId!,
                    frame, 0, 0, timeline));
        }

        if (allowPending && definition.Techable)
        {
            pending = new PendingThrow(thrower, target, attacker.MoveStartedFrame, attempt.MoveId!, frame, definition);
            fighters[target] = defender with { LastThrowStartFrame = attacker.MoveStartedFrame };
            return default;
        }

        var (healthAfter, appliedDamage) = _roster.SettleAttackDamage(
            thrower, target, defender.Health, definition.Damage);

        // 方向 = 远离投技者（与 D92 同一规则：权威相对位置，重合时退化为朝向）。
        int direction = defender.PositionX > attacker.PositionX ? 1
            : defender.PositionX < attacker.PositionX ? -1
            : (attacker.Facing == Facing.Right ? 1 : -1);

        FixedPoint push = direction > 0 ? definition.PushDistance : -definition.PushDistance;
        FixedPoint targetX = _stage.ClampX(defender.PositionX + push);

        // D73：不得因投技位移与投技者重叠（保持最小间距；仍受 D70 边界约束）。
        FixedPoint separation = _stage.MinimumFighterSeparation;
        if (targetX >= attacker.PositionX && targetX < attacker.PositionX + separation)
            targetX = _stage.ClampX(attacker.PositionX + separation);
        else if (targetX <= attacker.PositionX && targetX > attacker.PositionX - separation)
            targetX = _stage.ClampX(attacker.PositionX - separation);

        fighters[target] = defender with
        {
            LogicState = FighterLogicState.Knockdown,
            MoveId = null,
            PhaseRemainingFrames = 0,
            StunRemainingFrames = definition.KnockdownFrames,
            Health = healthAfter,
            PositionX = targetX,
            PositionY = FixedPoint.Zero,
            VelocityX = FixedPoint.Zero,
            VelocityY = FixedPoint.Zero,
            JumpKind = JumpKind.None,
            KnockbackFriction = FixedPoint.Zero,
            LandingKnockdownFrames = 0,
            LandingWakeupFrames = definition.WakeupFrames,
            MoveStartedFrame = -1,
            MoveElapsedFrames = 0,
            HitConfirmFrame = -1,
            BlockConfirmFrame = -1,
            // 被投记录：同一投技实例不会再抓第二次（D97 去重）。
            LastThrowStartFrame = attacker.MoveStartedFrame,
            // 连段（D90）：被投属于受击延续，沿用同一套连段记录。
            ComboRecord = ComboState.AfterHit(
                defender.Combo, thrower, defender.LogicState.IsHitReaction()),
        };

        // 投技者：成功抓取也算「命中确认」（可用于取消规则，D91 同源）。
        FighterState attackerAfter = fighters[thrower];
        if (attackerAfter.IsInMove && attackerAfter.MoveStartedFrame == attacker.MoveStartedFrame)
            fighters[thrower] = attackerAfter with { HitConfirmFrame = frame };

        // 命中停顿（D96）：投技同样可以配置停顿，双方同值。
        if (definition.HitstopFrames > 0)
        {
            fighters[thrower] = fighters[thrower] with
            {
                HitstopRemainingFrames = Math.Max(
                    fighters[thrower].HitstopRemainingFrames, definition.HitstopFrames),
            };
            fighters[target] = fighters[target] with
            {
                HitstopRemainingFrames = Math.Max(
                    fighters[target].HitstopRemainingFrames, definition.HitstopFrames),
            };
        }

        return new ThrowResolution(
            Clash: false, Hit: true, Thrower: thrower, Target: target,
            MoveId: attempt.MoveId, Damage: appliedDamage);
    }

    private ThrowLockStep AdvanceThrowLock(int frame, FrameInput input, BattleState state,
        FighterState[] fighters, ThrowLock current)
    {
        ThrowTimeline timeline = current.Timeline;
        int tick = current.Tick + 1;
        int thrower = current.Thrower;
        int target = current.Target;
        var events = new List<ThrowTimelineEvent>(2);

        // Counter-throw window comes from the original target state (`time < 9`), not from the
        // legacy three-frame PendingThrow path.
        if (tick > 0 && tick < timeline.TechWindowTicks)
        {
            InputBits bits = input.ForPlayer(target);
            InputBits previous = state.Fighter(target).RecognitionState.HeldAttacks;
            const InputBits buttons = InputBits.HeavyPunch | InputBits.HeavyKick;
            InputBits pressed = bits & ~previous;
            RelativeInput direction = DirectionResolver.Resolve(bits, state.Fighter(target).Facing);
            if ((pressed & buttons) != 0 && !direction.Up && !direction.Down && direction.Forward != direction.Back)
            {
                ThrowBindSegment bind = timeline.BindAt(Math.Min(tick, timeline.CaptureTicks - 1));
                FixedPoint sign = fighters[thrower].Facing == Facing.Right ? FixedPoint.One : -FixedPoint.One;
                FixedPoint x = _stage.ClampX(fighters[thrower].PositionX + sign * bind.OffsetX);

                fighters[target] = fighters[target] with
                {
                    // Original 890 -> 5940 keeps the victim locked through the tech animation,
                    // so a held tech button cannot immediately start a fresh throw.
                    LogicState = FighterLogicState.Landing,
                    MoveId = null,
                    PhaseRemainingFrames = 0,
                    StunRemainingFrames = Math.Max(1, timeline.TechAttackerRecoveryFrames),
                    MoveStartedFrame = -1,
                    MoveElapsedFrames = 0,
                    VelocityX = FixedPoint.Zero,
                    VelocityY = FixedPoint.Zero,
                    JumpKind = JumpKind.None,
                    PositionX = x,
                    PositionY = FixedPoint.Zero,
                    Facing = fighters[thrower].Facing == Facing.Right ? Facing.Left : Facing.Right,
                    KnockbackFriction = FixedPoint.Zero,
                    LandingKnockdownFrames = 0,
                    LandingWakeupFrames = 0,
                    HitLaunchGravity = null,
                    // The tech command must not immediately start a new throw after release.
                    Recognition = RecognitionState.Empty,
                };
                FighterState attacker = fighters[thrower];
                fighters[thrower] = attacker with
                {
                    LogicState = FighterLogicState.Recovery,
                    PhaseRemainingFrames = Math.Max(1, timeline.TechAttackerRecoveryFrames),
                    HitConfirmFrame = frame,
                };
                events.Add(new ThrowTimelineEvent(BattleEventType.ThrowTech, target, thrower, current.MoveId, 0));
                return new ThrowLockStep(null, events, Tech: true);
            }
        }

        // Thrower displacement is part of the timeline, not of the generic move steps.
        FixedPoint delta = timeline.AttackerStepAt(tick);
        if (delta != FixedPoint.Zero)
        {
            FighterState attacker = fighters[thrower];
            FixedPoint step = attacker.Facing == Facing.Right ? delta : -delta;
            fighters[thrower] = attacker with { PositionX = _stage.ClampX(attacker.PositionX + step) };
        }

        // Scheduled damage: evaluated with the thrower's current damage script, applied once.
        ThrowLock next = current with { Tick = tick };
        ThrowDamageEvent? damageEvent = timeline.DamageAt(tick);
        if (damageEvent is not null)
        {
            int index = 0;
            while (index < timeline.DamageEvents.Count && !ReferenceEquals(timeline.DamageEvents[index], damageEvent))
                index++;
            if (index >= timeline.DamageEvents.Count)
                throw new InvalidOperationException($"帧 {frame}：投技伤害事件不在时间线内。");
            if (!current.HasAppliedDamage(index))
            {
                DynamicDamageRules? rules = _roster.Fighter(thrower).DamageRules;
                int nativeDamage = 0;
                if (rules is not null)
                {
                    long payload = rules.EvaluateThrowPayload(damageEvent.Damage, fighters[thrower].DamageScript);
                    nativeDamage = rules.ApplyThrowPayload(payload, _roster.Fighter(target).DamageRules);
                }
                var (health, applied) = _roster.SettleAttackDamage(thrower, target, fighters[target].Health, nativeDamage);
                fighters[target] = fighters[target] with { Health = health };
                next = next.WithAppliedDamage(index);
                events.Add(new ThrowTimelineEvent(BattleEventType.ThrowDamage, thrower, target, current.MoveId, applied));
            }
        }

        if (tick < timeline.CaptureTicks)
        {
            ThrowBindSegment bind = timeline.BindAt(tick);
            FixedPoint sign = fighters[thrower].Facing == Facing.Right ? FixedPoint.One : -FixedPoint.One;
            FixedPoint x = _stage.ClampX(fighters[thrower].PositionX + sign * bind.OffsetX);
            fighters[target] = fighters[target] with
            {
                LogicState = FighterLogicState.Thrown,
                PositionX = x,
                PositionY = bind.OffsetY,
                Facing = fighters[thrower].Facing == Facing.Right ? Facing.Left : Facing.Right,
            };
            return new ThrowLockStep(next, events, Tech: false);
        }

        // Release: the victim enters the existing air-hitstun path with the configured
        // launch, gravity and landing plan; the throw lock ends on this tick.
        ThrowBindSegment last = timeline.BindAt(timeline.CaptureTicks - 1);
        FixedPoint releaseSign = fighters[thrower].Facing == Facing.Right ? FixedPoint.One : -FixedPoint.One;
        FixedPoint releaseX = _stage.ClampX(fighters[thrower].PositionX + releaseSign * last.OffsetX);
        int away = releaseX >= fighters[thrower].PositionX ? 1 : -1;
        fighters[target] = fighters[target] with
        {
            LogicState = FighterLogicState.AirHitstun,
            MoveId = null,
            PhaseRemainingFrames = 0,
            StunRemainingFrames = 0,
            MoveStartedFrame = -1,
            MoveElapsedFrames = 0,
            PositionX = releaseX,
            PositionY = last.OffsetY,
            VelocityX = timeline.Release.VelocityX * away,
            VelocityY = timeline.Release.VelocityY,
            JumpKind = JumpKind.None,
            Facing = fighters[thrower].Facing == Facing.Right ? Facing.Left : Facing.Right,
            HitLaunchGravity = timeline.Release.Gravity,
            LandingKnockdownFrames = timeline.Release.KnockdownFrames,
            LandingWakeupFrames = timeline.Release.WakeupFrames,
            LaunchReaction = null,
            KnockbackFriction = FixedPoint.Zero,
        };
        events.Add(new ThrowTimelineEvent(BattleEventType.ThrowRelease, thrower, target,
            current.MoveId, 0));
        return new ThrowLockStep(null, events, Tech: false);
    }

    /// <summary>
    /// 飞行道具阶段（阶段 08D，D99）。顺序固定：
    /// <list type="number">
    /// <item>已有实体按速度和寿命更新；普通投掷物越界移除，带时间线实体按寿命移除。</item>
    /// <item>不同发射者的普通投掷物正面积重叠时互相抵消。</item>
    /// <item>每名目标每帧至多结算一个实体接触；带时间线的实体记录一次接触后继续演出。</item>
    /// <item>新生成的带时间线实体在出生帧推进一次位移；双方均从下一帧开始判定。</item>
    /// </list>
    ///
    /// <para>每枚实体最多结算一次，动作切换与打断独立于已生成实体的寿命。
    /// 动态 HitDef 从结算前的角色快照读取所属席位的伤害变量。</para>
    /// </summary>
    private ProjectileStep StepProjectiles(BattleState before, FighterState[] fighters,
        FighterCandidate[] candidates, HitDefDefenseFrame hitDefense, bool[]? throwImmune = null, bool resolveFighterContacts = true)
    {
        IReadOnlyList<ProjectileState> incoming = before.Projectiles;
        int nextProjectileId = before.NextProjectileId;
        var events = new List<ProjectileEvent>(4);
        var alive = new List<ProjectileState>(incoming.Count);
        var definitions = new List<ProjectileDefinition>(incoming.Count);
        var frozenInteractionEntities = new HashSet<int>();

        // ① 运动 + 寿命 + 出界。
        for (int i = 0; i < incoming.Count; i++)
        {
            ProjectileState projectile = incoming[i];
            ProjectileDefinition incomingDefinition = ResolveProjectile(projectile);
            if (projectile.IsHelperReturn != (incomingDefinition.ReflectionHelper is not null) ||
                projectile.IsHelperReturn && (projectile.VelocityX != (projectile.SpawnFacing == Facing.Right
                    ? incomingDefinition.SpeedX : -incomingDefinition.SpeedX) ||
                    projectile.DynamicDamagePayload.HasValue != (incomingDefinition.Timeline!.HitSpans[0].DynamicDamage is not null) ||
                    _roster.Fighter(projectile.OwnerFighterId).Sequence is { } linked &&
                    projectile.DynamicDamagePayload != MeasuredReturnPayload(projectile.OwnerFighterId, linked)))
                throw new InvalidOperationException("Invalid reflection projectile snapshot.");
            if (incomingDefinition.Interaction?.FreezeDuringSuperPause == true && before.SuperPause.IsActive)
            {
                frozenInteractionEntities.Add(projectile.ProjectileId);
                alive.Add(projectile);
                definitions.Add(incomingDefinition);
                continue;
            }
            if (projectile.EntityHitstopRemainingFrames > 0)
            {
                if (incomingDefinition.Interaction is not null)
                    frozenInteractionEntities.Add(projectile.ProjectileId);
                alive.Add(projectile with
                {
                    EntityHitstopRemainingFrames = projectile.EntityHitstopRemainingFrames - 1,
                });
                definitions.Add(ResolveProjectile(projectile));
                continue;
            }
            int life = projectile.RemainingLifetime - 1;
            if (life <= 0)
                continue;
            // A verified sensor also needs the incoming ordinary shot's facing.
            // Only timelines use the timeline movement and retirement clock.
            if (projectile.SpawnFacing is not null && (!_hasReflection || incomingDefinition.Timeline != null))
            {
                ProjectileDefinition definition = ResolveProjectile(projectile);
                ProjectileTimeline timeline = definition.Timeline ??
                    throw new InvalidOperationException($"实体 {projectile.ProjectileId} 携带时间线状态但缺少时间线定义。");
                // Native projremovetime=1: a contacted entity survives its contact tick, then leaves.
                if (projectile.HasContact && timeline.RemoveAfterFirstContact)
                    continue;
                if (projectile.RemainingLifetime > definition.LifetimeFrames)
                    throw new InvalidOperationException($"实体 {projectile.ProjectileId} 的剩余寿命超过定义。");
                int age = definition.LifetimeFrames - life;
                FixedPoint speedX = age < timeline.MovementFrames ? projectile.VelocityX : FixedPoint.Zero;
                FixedPoint speedY = age < timeline.MovementFrames ? projectile.VelocityY : FixedPoint.Zero;
                FixedPoint movedX = projectile.PositionX + speedX;
                FixedPoint movedY = projectile.PositionY + speedY;
                // Native Projectile `edgebound`: the entity is checked before this tick's move,
                // so a projectile that crosses the bound still exists for one audit tick.
                if (definition.EdgeBound is { } bound &&
                    (projectile.PositionX > _stage.MaxX + bound || projectile.PositionX < _stage.MinX - bound))
                    continue;
                alive.Add(projectile with
                {
                    PositionX = movedX,
                    PositionY = movedY,
                    VelocityX = speedX,
                    VelocityY = speedY,
                    RemainingLifetime = life,
                });
                definitions.Add(definition);
                continue;
            }
            FixedPoint x = projectile.PositionX + projectile.VelocityX;
            FixedPoint y = projectile.PositionY + projectile.VelocityY;
            if (x < _stage.MinX || x > _stage.MaxX)
                continue;
            if (y < FixedPoint.Zero)
                continue;

            alive.Add(projectile with { PositionX = x, PositionY = y, RemainingLifetime = life });
            ProjectileDefinition ordinary = ResolveProjectile(projectile);
            if (ordinary.Timeline is not null)
                throw new InvalidOperationException($"实体 {projectile.ProjectileId} 的时间线快照缺少出生朝向。");
            definitions.Add(ordinary);
        }

        // ② 投掷物 × 投掷物：不同发射者、正面积重叠 → 同归于尽。
        var destroyed = new bool[alive.Count];
        var redirected = new HashSet<int>();
        bool InteractionLive(int index) => !frozenInteractionEntities.Contains(alive[index].ProjectileId) &&
            HasInteractionHitbox(alive[index], definitions[index]);
        bool canReflect = resolveFighterContacts && fighters[0].Health > 0 && fighters[1].Health > 0;
        if (canReflect && (fighters[0].ReflectionHelper is not null || fighters[1].ReflectionHelper is not null))
            StepReflectionHelpers(before, fighters, alive, definitions, destroyed, frozenInteractionEntities, events);

        // Explicit response windows operate on live projectiles before fighter contact.
        if (resolveFighterContacts && definitions.Any(d => d.Interaction is not null))
        {
            for (int source = 0; source < fighters.Length; source++)
            {
                FighterState actor = fighters[source];
                if (!actor.IsInMove || before.Fighter(source).HitstopRemainingFrames > 0 ||
                    before.SuperPause.Frozen(source) || before.PendingThrow is not null ||
                    throwImmune?[source] == true) continue;
                MoveDefinition? move = _roster.Fighter(source).FindMoveById(actor.MoveId!);
                if (move is null) continue;
                foreach (MoveReversal response in move.Reversals)
                {
                    if (response.ProjectileResponse == ProjectileResponse.LegacyReversal) continue;
                    for (int index = 0; index < alive.Count; index++)
                    {
                        ProjectileState entity = alive[index];
                        ProjectileDefinition definition = definitions[index];
                        ProjectileInteractionProfile? policy = definition.Interaction;
                        if (destroyed[index] || redirected.Contains(entity.ProjectileId) ||
                            entity.OwnerFighterId == source || policy is null ||
                            response.ProjectileResponse == ProjectileResponse.Reflect && !policy.Reflectable ||
                            response.ProjectileResponse == ProjectileResponse.Destroy && !policy.DestructibleByStrikes ||
                            !InteractionLive(index)) continue;
                        var contact = MoveReversalResolver.DetectProjectile(actor, [response],
                            [new ProjectileReversalCandidate(entity.ProjectileId, ClashBox(entity, definition))]);
                        if (contact is null) continue;
                        redirected.Add(entity.ProjectileId);
                        if (response.ProjectileResponse == ProjectileResponse.Destroy)
                            destroyed[index] = true;
                        else
                        {
                            long? payload = entity.DynamicDamagePayload;
                            bool counter = entity.DynamicCounterHit;
                            int origin = entity.DefinitionOwner;
                            if (payload is null && definition.Timeline?.HitSpans.FirstOrDefault(s => s.DynamicDamage is not null)
                                ?.DynamicDamage is { } dynamic)
                            {
                                payload = _roster.Fighter(origin).DamageRules!.EvaluatePayload(dynamic, before.Fighter(origin).DamageScript);
                                counter = before.Fighter(origin).DamageScript.CounterAge > 0;
                            }
                            alive[index] = entity with { OwnerFighterId = source, DefinitionOwnerFighterId = origin,
                                VelocityX = -entity.VelocityX, SpawnFacing = entity.SpawnFacing is { } facing
                                    ? facing == Facing.Left ? Facing.Right : Facing.Left : null,
                                ReflectionCount = checked(entity.ReflectionCount + 1),
                                DynamicDamagePayload = payload, DynamicCounterHit = counter,
                                EntityHitstopRemainingFrames = response.TargetHitstop };
                        }
                        ApplyRemoteHitstop(fighters, source, response.SourceHitstop);
                        events.Add(new ProjectileEvent(response.ProjectileResponse == ProjectileResponse.Reflect
                            ? BattleEventType.ProjectileReflected : BattleEventType.ProjectileDestroyed,
                            source, entity.OwnerFighterId, entity.TypeId, 0, ProjectileId: entity.ProjectileId));
                    }
                }
                foreach (ActiveHitbox strike in FighterBoxes.GetActiveHitboxesWithIndex(actor, _roster.Fighter(source)))
                    for (int index = 0; index < alive.Count; index++)
                    {
                        ProjectileState entity = alive[index];
                        ProjectileDefinition definition = definitions[index];
                        if (destroyed[index] || redirected.Contains(entity.ProjectileId) || entity.OwnerFighterId == source ||
                            definition.Interaction?.DestructibleByStrikes != true || !InteractionLive(index) ||
                            !strike.Box.Overlaps(ClashBox(entity, definition))) continue;
                        destroyed[index] = true;
                        events.Add(new ProjectileEvent(BattleEventType.ProjectileDestroyed, source, entity.OwnerFighterId,
                            entity.TypeId, 0, ProjectileId: entity.ProjectileId));
                    }
            }
        }
        for (int i = 0; i < alive.Count; i++)
        {
            for (int j = i + 1; j < alive.Count; j++)
            {
                if (destroyed[i] || destroyed[j])
                    continue;
                if (alive[i].OwnerFighterId == alive[j].OwnerFighterId)
                    continue;
                if (!ClashEligible(definitions[i]) || !ClashEligible(definitions[j]))
                    continue;
                if (definitions[i].Interaction is not null && !InteractionLive(i) ||
                    definitions[j].Interaction is not null && !InteractionLive(j))
                    continue;

                if (!ClashBox(alive[i], definitions[i]).Overlaps(ClashBox(alive[j], definitions[j])))
                    continue;

                int priorityI = definitions[i].Interaction?.Priority ?? 0;
                int priorityJ = definitions[j].Interaction?.Priority ?? 0;
                int hitsI = alive[i].RemainingClashHits ?? definitions[i].Interaction?.ClashHits ?? 1;
                int hitsJ = alive[j].RemainingClashHits ?? definitions[j].Interaction?.ClashHits ?? 1;
                if (priorityI <= priorityJ) hitsI--;
                if (priorityJ <= priorityI) hitsJ--;
                destroyed[i] = hitsI == 0;
                destroyed[j] = hitsJ == 0;
                if (!destroyed[i] && definitions[i].Interaction is not null)
                    alive[i] = alive[i] with { RemainingClashHits = hitsI };
                if (!destroyed[j] && definitions[j].Interaction is not null)
                    alive[j] = alive[j] with { RemainingClashHits = hitsJ };
                events.Add(new ProjectileEvent(
                    BattleEventType.ProjectileClash,
                    Math.Min(alive[i].OwnerFighterId, alive[j].OwnerFighterId),
                    Math.Max(alive[i].OwnerFighterId, alive[j].OwnerFighterId),
                    MoveId: null,
                    Amount: 0,
                    AnchorX: (alive[i].PositionX + alive[j].PositionX) / FixedPoint.FromInt(2),
                    AnchorY: (alive[i].PositionY + alive[j].PositionY) / FixedPoint.FromInt(2),
                    ProjectileId: alive[i].ProjectileId, OtherProjectileId: alive[j].ProjectileId));
            }
        }

        // ReversalDef matches a live entity HitDef before it can settle against a fighter.
        // The Helper keeps its own lifetime/position clock and pause; its owner is not frozen.
        for (int source = 0; source < fighters.Length; source++)
        {
            if (!resolveFighterContacts)
                break; // KO 已成立：不再产生新的反制/接触状态。
            FighterState reverser = fighters[source];
            MoveDefinition? move = reverser.MoveId is { } moveId
                ? _roster.Fighter(source).FindMoveById(moveId) : null;
            if (!reverser.IsInMove || move is null || move.Reversals.Count == 0)
                continue;
            MoveReversal[] legacyReversals = move.Reversals.Where(r =>
                r.ProjectileResponse == ProjectileResponse.LegacyReversal).ToArray();

            var candidatesForReversal = new List<ProjectileReversalCandidate>();
            for (int i = 0; i < alive.Count; i++)
            {
                ProjectileState entity = alive[i];
                if (destroyed[i] || frozenInteractionEntities.Contains(entity.ProjectileId) || entity.OwnerFighterId == source ||
                    entity.Reversed || entity.EntityHitstopRemainingFrames > 0)
                    continue;

                ProjectileDefinition definition = definitions[i];
                // This controller targets Helper HitDefs. Ordinary engine projectiles have no Helper state.
                if (entity.IsHelperReturn || entity.SpawnFacing is null || entity.HasContact ||
                    definition.Timeline?.HitAt(definition.LifetimeFrames - entity.RemainingLifetime) is not { } span)
                    continue;
                candidatesForReversal.Add(new ProjectileReversalCandidate(entity.ProjectileId, EntityHitbox(entity, span)));
            }

            ProjectileReversalContact? contact = MoveReversalResolver.DetectProjectile(
                reverser, legacyReversals, candidatesForReversal);
            if (contact is not { } reversal)
                continue;

            int entityIndex = alive.FindIndex(entity => entity.ProjectileId == reversal.ProjectileId);
            if (entityIndex < 0)
                throw new InvalidOperationException($"Reversed entity {reversal.ProjectileId} disappeared during resolution.");
            ProjectileState reversedEntity = alive[entityIndex] with
            {
                Reversed = true,
                EntityHitstopRemainingFrames = Math.Max(alive[entityIndex].EntityHitstopRemainingFrames,
                    reversal.TargetHitstop),
            };
            alive[entityIndex] = reversedEntity;

            int owner = reversedEntity.OwnerFighterId;
            fighters[source] = reverser with
            {
                HitstopRemainingFrames = Math.Max(reverser.HitstopRemainingFrames, reversal.SourceHitstop),
                DamageScript = reverser.DamageScript.RandomState == 0 ? reverser.DamageScript
                    : reverser.DamageScript with
                    {
                        Pause = Math.Max(reverser.DamageScript.Pause, reversal.SourceHitstop),
                    },
            };
            events.Add(new ProjectileEvent(BattleEventType.ProjectileReversed, source, owner,
                reverser.MoveId, 0, ProjectileId: reversal.ProjectileId));
        }

        // ③ 投掷物 × 角色：每名目标每帧至多一枚（按 ID 升序先到先得）。
        var survivors = new List<ProjectileState>(alive.Count);
        var alreadyHit = new bool[fighters.Length];
        // Wave HitDefs read the owner and defender before any other projectile settles this tick.
        FighterState[] waveInputs = (FighterState[])fighters.Clone();
        for (int i = 0; i < alive.Count; i++)
        {
            if (destroyed[i])
                continue;
            if (!resolveFighterContacts)
            {
                // KO 已成立：实体只继续飞行/寿命/表现，不再产生新的伤害或受击结算。
                // 这样残留飞行道具无法把单方胜利改写成 Double KO。
                survivors.Add(alive[i]);
                continue;
            }

            ProjectileState projectile = alive[i];
            int target = 1 - projectile.OwnerFighterId;
            if (frozenInteractionEntities.Contains(projectile.ProjectileId) || projectile.Reversed || projectile.EntityHitstopRemainingFrames > 0)
            {
                survivors.Add(projectile);
                continue;
            }
            if (alreadyHit[target] || throwImmune?[target] == true ||
                candidates[target].ProtectsAgainstStrike(fighters[target], _roster.UsePlayerRecoveryRules) ||
                IsMoveInvulnerable(_roster.Fighter(target), fighters[target], HitImmunity.Projectile))
            {
                survivors.Add(projectile); // 本帧该目标已被另一枚命中：这枚继续飞（不消失）。
                continue;
            }

            ProjectileDefinition definition = definitions[i];
            ProjectileHitSpan? span = definition.Timeline?.HitAt(definition.LifetimeFrames - projectile.RemainingLifetime);
            // The source controller reads the reaction before this tick's landing transition.
            if (definition.Timeline is { } timeline && (projectile.HasContact || span is null ||
                (timeline.RespectsAirFollowupRestriction &&
                    before.Fighter(target).LaunchReaction?.RestrictsAirFollowupFrom(projectile.OwnerFighterId) == true)))
            {
                survivors.Add(projectile);
                continue;
            }

            FixedRect projectileBox = span is null ? ProjectileBox(projectile, definition) : EntityHitbox(projectile, span);
            FighterState defender = span is null ? fighters[target] : waveInputs![target];
            if (!SpanAllowsTarget(projectile, span, waveInputs?[projectile.OwnerFighterId] ?? fighters[projectile.OwnerFighterId], defender) ||
                !HitDetection.CanHitTarget(span?.Hit ?? definition.Hit, defender, _roster.UsePlayerRecoveryRules) ||
                !FighterBoxes.GetHurtboxes(defender, _roster.Fighter(target)).Any(
                    span is { ContactOnEdge: true } ? projectileBox.IntersectsOrTouches : projectileBox.Overlaps))
            {
                survivors.Add(projectile);
                continue;
            }

            alreadyHit[target] = true;
            ApplyProjectileHit(
                fighters, projectile, definition, candidates[target].BackHeld, candidates[target].DownHeld,
                events, span, waveInputs,hitDefense.For(target));
            if (span is not null && !projectile.IsHelperReturn)
                survivors.Add(projectile with { HasContact = true });
        }

        // ④ 本帧新生成的实体：时间线可在出生帧推进位置，碰撞从下一帧开始。
        if (canReflect && !before.SuperPause.IsActive && fighters[0].Health > 0 && fighters[1].Health > 0)
            for (int seat = 0; seat < fighters.Length; seat++)
                if (before.Fighter(seat).ReflectionHelper is { Returning: true, Time: 0 } helper)
                    SpawnReturn(fighters[seat], helper, survivors, ref nextProjectileId);

        int spawnedStart = survivors.Count;
        for (int i = 0; i < fighters.Length; i++)
        {
            FighterState fighter = fighters[i];
            if (fighter.LogicState != FighterLogicState.Active || fighter.MoveId is null)
                continue;

            MoveDefinition? move = _roster.Fighter(i).FindMoveById(fighter.MoveId);
            if (move is null || move.Projectiles.Count == 0)
                continue;

            int elapsed = move.ActiveFrames - fighter.PhaseRemainingFrames;
            int mask = fighter.ProjectileSpawnMask;
            if (move.CompressProjectileFormation && mask == 0)
                fighter = fighter with { ProjectileFormationOriginX = fighter.PositionX };

            // 玩家反馈：板边时定点喷泉会整组生成到墙外，看起来“固定/消失”且打不到角落对手。
            // 只在角色与墙之间的空间不足时，按整组最大前向偏移等比压缩到可用空间内；
            // 离开板边时比例恒为 1，不改变正常距离。飞行类投射物不受影响。
            FixedPoint formationMax = FixedPoint.Zero;
            for (int p = 0; p < move.Projectiles.Count; p++)
            {
                ProjectileDefinition candidate = move.Projectiles[p];
                if (candidate.Timeline is not null && candidate.SpeedX == FixedPoint.Zero &&
                    candidate.SpeedY == FixedPoint.Zero && candidate.Hit.OffsetForward > formationMax)
                    formationMax = candidate.Hit.OffsetForward;
            }

            for (int k = 0; k < move.Projectiles.Count; k++)
            {
                ProjectileDefinition definition = move.Projectiles[k];
                if (elapsed != definition.SpawnAtActiveFrame)
                    continue;
                if ((mask & (1 << k)) != 0)
                    continue;

                // 无论是否因数量上限被拒绝，都要标记「本次发动已经处理过这一条」——
                // 命中停顿会冻结动作时间，否则同一帧会反复尝试生成。
                if (definition.ReflectionHelper is not null)
                {
                    if (!canReflect || before.SuperPause.IsActive)
                        continue;
                    mask |= 1 << k;
                    if (fighter.ReflectionHelper is null)
                        fighter = fighter with { ReflectionHelper = new ReflectionHelperState(i, fighter.MoveId,
                            fighter.MoveStartedFrame, fighter.PositionX, fighter.PositionY, fighter.Facing, Time: 1) };
                    continue;
                }
                mask |= 1 << k;

                if (CountAlive(survivors, i, definition.ProjectileTypeId) >= definition.MaxAlive)
                    continue;

                if (nextProjectileId == int.MaxValue)
                    throw new InvalidOperationException(
                        $"帧 {before.Frame}：投掷物 ID 空间耗尽（NextProjectileId 已达 int 上限）。");

                FixedPoint forwardSign = fighter.Facing == Facing.Right
                    ? FixedPoint.One
                    : -FixedPoint.One;
                bool usesTimeline = definition.Timeline is not null;
                FixedPoint spawnOffset = definition.Hit.OffsetForward;
                FixedPoint spawnOriginX = fighter.PositionX;
                if (move.CompressProjectileFormation && usesTimeline && definition.SpeedX == FixedPoint.Zero && definition.SpeedY == FixedPoint.Zero &&
                    formationMax > FixedPoint.Zero)
                {
                    spawnOriginX = fighter.ProjectileFormationOriginX ?? fighter.PositionX;
                    FixedPoint room = forwardSign > FixedPoint.Zero
                        ? _stage.MaxX - spawnOriginX
                        : spawnOriginX - _stage.MinX;
                    if (room < FixedPoint.Zero)
                        room = FixedPoint.Zero;
                    if (formationMax > room)
                        spawnOffset = spawnOffset * room / formationMax;
                }
                FixedPoint spawnX = spawnOriginX + forwardSign * spawnOffset;
                FixedPoint spawnY = fighter.PositionY + definition.Hit.OffsetUp;
                FixedPoint velocityX = forwardSign * definition.SpeedX;

                // The native Projectile controller evaluates its damage expression at spawn and
                // keeps that payload; later contact only applies attack/defense/reaction multipliers.
                long? dynamicPayload = null;
                bool dynamicCounter = false;
                if (definition.Timeline is { LatchesDynamicDamageAtSpawn: true } spawnTimeline &&
                    _roster.Fighter(i).DamageRules is { } spawnRules)
                {
                    ProjectileHitSpan? dynamicSpan = spawnTimeline.HitSpans
                        .FirstOrDefault(span => span.DynamicDamage is not null);
                    if (dynamicSpan?.DynamicDamage is { } dynamicDamage)
                    {
                        dynamicPayload = spawnRules.EvaluatePayload(dynamicDamage, fighter.DamageScript);
                        dynamicCounter = fighter.DamageScript.CounterAge > 0;
                    }
                }

                survivors.Add(new ProjectileState(
                    ProjectileId: nextProjectileId++,
                    OwnerFighterId: i,
                    TypeId: definition.ProjectileTypeId,
                    SourceMoveId: fighter.MoveId,
                    PositionX: usesTimeline ? spawnX + velocityX : _stage.ClampX(spawnX),
                    PositionY: usesTimeline ? spawnY + definition.SpeedY : spawnY,
                    VelocityX: velocityX,
                    VelocityY: definition.SpeedY,
                    RemainingLifetime: definition.LifetimeFrames,
                    SpawnFacing: usesTimeline || _hasReflection
                        ? fighter.Facing : null,
                    DynamicDamagePayload: dynamicPayload,
                    DynamicCounterHit: dynamicCounter));
            }

            fighters[i] = fighter with { ProjectileSpawnMask = mask };
        }

        // ④b Opt-in native spawn-tick contact: State 1070's Projectile is hit-checked on the
        // same tick it is created (and already advanced by its velocity).
        for (int i = spawnedStart; i < survivors.Count; i++)
        {
            ProjectileState projectile = survivors[i];
            ProjectileDefinition definition = ResolveProjectile(projectile);
            ProjectileTimeline? timeline = definition.Timeline;
            if (timeline is null || !timeline.ContactOnSpawnFrame)
                continue;
            int target = 1 - projectile.OwnerFighterId;
            if (projectile.Reversed || projectile.EntityHitstopRemainingFrames > 0 ||
                alreadyHit[target] || candidates[target].ProtectsAgainstStrike(fighters[target], _roster.UsePlayerRecoveryRules) ||
                IsMoveInvulnerable(_roster.Fighter(target), fighters[target], HitImmunity.Projectile))
                continue;
            if (timeline.RespectsAirFollowupRestriction &&
                before.Fighter(target).LaunchReaction?.RestrictsAirFollowupFrom(projectile.OwnerFighterId) == true)
                continue;

            ProjectileHitSpan span = timeline.HitSpans[0];
            FixedRect box = EntityHitbox(projectile, span);
            FighterState defender = waveInputs![target];
            if (!SpanAllowsTarget(projectile, span, waveInputs[projectile.OwnerFighterId], defender) ||
                !HitDetection.CanHitTarget(span.Hit, defender, _roster.UsePlayerRecoveryRules) ||
                !FighterBoxes.GetHurtboxes(defender, _roster.Fighter(target)).Any(
                    span.ContactOnEdge ? box.IntersectsOrTouches : box.Overlaps))
                continue;

            alreadyHit[target] = true;
            ApplyProjectileHit(fighters, projectile, definition, candidates[target].BackHeld, candidates[target].DownHeld,
                events, span, waveInputs,hitDefense.For(target));
            survivors[i] = projectile with { HasContact = true };
        }

        return new ProjectileStep(survivors, events, nextProjectileId);
    }

    /// <summary>场上属于该发射者的实体数量（原版 `NumProj` / CMD `!NumProj` 的求值相位）。</summary>
    private static int CountOwnedProjectiles(IReadOnlyList<ProjectileState> projectiles, int owner)
    {
        int count = 0;
        for (int i = 0; i < projectiles.Count; i++)
            if (projectiles[i].OwnerFighterId == owner)
                count++;
        return count;
    }

    /// <summary>场上（含本帧新生成）属于该发射者、该类型的实体数量（数量上限判定用）。</summary>
    private static int CountAlive(List<ProjectileState> projectiles, int owner, string typeId)
    {
        int count = 0;
        for (int i = 0; i < projectiles.Count; i++)
        {
            if (projectiles[i].OwnerFighterId == owner
                && string.Equals(projectiles[i].TypeId, typeId, StringComparison.Ordinal))
                count++;
        }
        return count;
    }

    /// <summary>投掷物的权威碰撞盒（中心 ± 半宽/半高，全部定点数）。</summary>
    private static FixedRect ProjectileBox(ProjectileState projectile, ProjectileDefinition definition) =>
        new(
            projectile.PositionX - definition.Hit.HalfWidth,
            projectile.PositionX + definition.Hit.HalfWidth,
            projectile.PositionY - definition.Hit.HalfHeight,
            projectile.PositionY + definition.Hit.HalfHeight);

    /// <summary>
    /// Projects this entity's attack box from committed state for the debug overlay.
    /// The box is a contact candidate, not a guarantee against a particular target's defenses.
    /// </summary>
    public static FixedRect? ProjectileHitboxForDisplay(ProjectileState projectile, ProjectileDefinition definition)
    {
        if (projectile.Reversed || projectile.EntityHitstopRemainingFrames > 0)
            return null;
        if (definition.Timeline is not { } timeline)
            return ProjectileBox(projectile, definition);
        if (projectile.HasContact)
            return null;

        int age = definition.LifetimeFrames - projectile.RemainingLifetime;
        ProjectileHitSpan? span = age == 0 && timeline.ContactOnSpawnFrame
            ? timeline.HitSpans[0] : timeline.HitAt(age);
        return span is null ? null : EntityHitbox(projectile, span);
    }

    private static bool ClashEligible(ProjectileDefinition definition) =>
        definition.Interaction?.ClashesWithProjectiles ?? (definition.Timeline is null || definition.Timeline.ProjectileClash);

    private static bool HasInteractionHitbox(ProjectileState entity, ProjectileDefinition definition) =>
        !entity.Reversed && !entity.HasContact && entity.EntityHitstopRemainingFrames == 0 &&
        (definition.Timeline is null || definition.Timeline.HitAt(definition.LifetimeFrames - entity.RemainingLifetime) is not null ||
         definition.Timeline.ContactOnSpawnFrame && entity.RemainingLifetime == definition.LifetimeFrames);

    private static FixedRect ClashBox(ProjectileState projectile, ProjectileDefinition definition)
    {
        if (definition.Timeline is { } timeline)
        {
            int age = definition.LifetimeFrames - projectile.RemainingLifetime;
            ProjectileHitSpan? span = timeline.HitAt(age) ??
                (timeline.ContactOnSpawnFrame && age == 0 ? timeline.HitSpans[0] : null);
            if (span is null)
                return new FixedRect(projectile.PositionX, projectile.PositionX + FixedPoint.One,
                    projectile.PositionY, projectile.PositionY + FixedPoint.One);
            return EntityHitbox(projectile, span.ClashHitbox ?? span.LocalHitbox);
        }
        return ProjectileBox(projectile, definition);
    }

    private static bool SpanAllowsTarget(ProjectileState projectile, ProjectileHitSpan? span,
        FighterState owner, FighterState target) => span?.RequiresTargetAheadOfOwner != true ||
        (projectile.SpawnFacing == Facing.Left ? target.PositionX <= owner.PositionX : target.PositionX >= owner.PositionX);

    private static FixedRect EntityHitbox(ProjectileState projectile, ProjectileHitSpan span) =>
        EntityHitbox(projectile, span.LocalHitbox);

    private static FixedRect EntityHitbox(ProjectileState projectile, FixedRect local) =>
        local.ToWorld(projectile.PositionX, projectile.PositionY, projectile.SpawnFacing ?? Facing.Right);

    /// <summary>按来源身份解析投掷物定义（配置缺失立即失败，不静默跳过）。</summary>
    private ProjectileDefinition ResolveProjectile(ProjectileState projectile)
    {
        MoveDefinition? move = _roster.Fighter(projectile.DefinitionOwner).FindMoveById(projectile.SourceMoveId);
        if (move is not null)
        {
            for (int i = 0; i < move.Projectiles.Count; i++)
            {
                if (string.Equals(move.Projectiles[i].ProjectileTypeId, projectile.TypeId, StringComparison.Ordinal))
                    return move.Projectiles[i];
            }
        }

        throw new InvalidOperationException(
            $"投掷物 {projectile.ProjectileId} 的类型 {projectile.TypeId}" +
            $"（来源招式 {projectile.SourceMoveId}）在角色 {projectile.OwnerFighterId} 的配置中不存在。");
    }

    // ── D103：远程命中停顿的唯一入口（命中 / 成功防御共用）────────────────
    /// <summary>
    /// 远程命中停顿（阶段 08 最终补修，D103）：飞行道具触发的 Hitstop <b>只作用于被命中或
    /// 成功防御的目标</b>，绝不自动冻结远处的发射者（D99 的远程停顿语义）。
    ///
    /// <para>命中与成功防御共用本方法，避免两个分支再次分叉：<c>frames = 0</c> 不产生停顿；
    /// 已有更长的停顿用 <see cref="Math.Max(int, int)"/> 保留，不覆盖成更小值；冻结期间
    /// 不重复消费攻击、Blockstun 不提前计时（由 D96 冻结分支统一保证）。</para>
    /// </summary>
    private static void ApplyRemoteHitstop(FighterState[] fighters, int target, int frames)
    {
        if (frames <= 0)
            return;
        fighters[target] = fighters[target] with
        {
            HitstopRemainingFrames = Math.Max(fighters[target].HitstopRemainingFrames, frames),
        };
    }

    /// <summary>
    /// 投掷物命中/被防御的结算（D99）：与前程打击共用同一套防御表（D77）、击退/击飞（D92/D93）
    /// 与实扣伤害语义；<b>命中与成功防御都按配置停顿，且只作用于被击者</b>。
    /// </summary>
    private void ApplyProjectileHit(
        FighterState[] fighters,
        ProjectileState projectile,
        ProjectileDefinition definition,
        bool backHeld,
        bool downHeld,
        List<ProjectileEvent> events,
        ProjectileHitSpan? span,
        FighterState[]? waveInputs, DamageRatio? sourceHitDefense)
    {
        int target = 1 - projectile.OwnerFighterId;
        FighterState defender = fighters[target];
        bool defenderAirborne = defender.IsAirborne;

        AttackDefinition hit = span?.Hit ?? definition.Hit;
        FighterDefinition defenderDefinition = _roster.Fighter(target);
        bool? heldGuard = HeldGroundBlockstunGuard(defender, defenderDefinition, backHeld, downHeld);
        bool guarding = heldGuard is { } crouching
            ? GuardCovers(hit.Height, crouching ? FighterLogicState.Crouching : FighterLogicState.Standing)
            : CanGuard(defender, backHeld, hit.Height, hit.GroundGuardOnly, defenderDefinition.Movement) ||
              (span is not null && hit.Height == AttackHeight.Mid &&
               (defenderDefinition.RetainProjectileGuard || hit.RetainsGroundGuardOnFollowup) &&
               (defender.LogicState == FighterLogicState.Blockstun || defender.ProjectileGuardRecoveryRemaining > 0));
        HitstopByOutcome? stop = hit.HitstopByOutcome;
        var contactBox = new AttackContactBox(projectile.OwnerFighterId, projectile.SourceMoveId,
            span is null ? ProjectileBox(projectile, definition) : EntityHitbox(projectile, span),
            projectile.ProjectileId, guarding);

        // 方向 = 投掷物自己的飞行方向（不是「远离发射者」——弹可能已经飞过发射者）。
        int direction = projectile.SpawnFacing is { } facing
            ? (facing == Facing.Right ? 1 : -1)
            : (projectile.VelocityX >= FixedPoint.Zero ? 1 : -1);

        if (guarding)
        {
            int chip = DynamicDamageRules.ApplyEntityChip(span?.GuardDamage ?? 0, _roster.Fighter(target).DamageRules,
                HasHitMoveType(defender.LogicState),sourceHitDefense);
            var (blockHealth, _) = _roster.SettleAttackDamage(projectile.OwnerFighterId, target, defender.Health, chip);
            FixedPoint knockback = hit.BlockKnockback;
            FixedPoint knockbackX = direction > 0 ? knockback : -knockback;
            FixedPoint friction = knockback == FixedPoint.Zero
                ? FixedPoint.Zero
                : hit.GroundKnockbackFriction;

            fighters[target] = defender with
            {
                LogicState = defenderAirborne ? FighterLogicState.AirBlockstun : FighterLogicState.Blockstun,
                GroundGuardCrouching = heldGuard ?? ResolveGroundGuard(defender, defenderDefinition),
                MoveId = null,
                PhaseRemainingFrames = 0,
                StunRemainingFrames = hit.BlockstunFrames,
                Health = blockHealth,
                VelocityX = defenderAirborne ? defender.VelocityX : knockbackX,
                VelocityY = defenderAirborne ? defender.VelocityY : FixedPoint.Zero,
                KnockbackFriction = defenderAirborne ? FixedPoint.Zero : friction,
                MoveStartedFrame = -1,
                MoveElapsedFrames = 0,
                ProjectileSpawnMask = 0,
                HitConfirmFrame = -1,
                BlockConfirmFrame = -1,
            };

            fighters[projectile.OwnerFighterId] = GrantPower(
                fighters[projectile.OwnerFighterId], hit.GetPowerGuard);
            fighters[target] = GrantPower(fighters[target], hit.GivePowerGuard);
            events.Add(new ProjectileEvent(BattleEventType.ProjectileBlocked,
                projectile.OwnerFighterId, target, projectile.TypeId, hit.BlockstunFrames, ContactBox: contactBox));
            // 成功防御与命中走同一个停顿入口（D103）：只冻结目标，不冻结远处发射者。
            ApplyRemoteHitstop(fighters, target, stop?.Block.DefenderFrames ?? hit.HitstopFrames);
            return;
        }

        int damage = hit.Damage;
        CounterHitPhase phase = CounterHitRules.Sample(defender, _roster.Fighter(target));
        CounterHitBonus? bonus = phase == CounterHitPhase.None ? null : hit.CounterHitBonus;
        CounterLaunch? launch = bonus?.Launch;
        bool counterHit = CounterHitRules.LegacyAttack(defender, _roster.Fighter(target));
        if (span?.DynamicDamage is { } dynamic)
        {
            int owner = projectile.DefinitionOwner;
            DynamicDamageRules rules = _roster.Fighter(owner).DamageRules!;
            if (projectile.DynamicDamagePayload is { } latched)
            {
                counterHit = projectile.DynamicCounterHit;
                damage = rules.ApplyPayload(latched, _roster.Fighter(target).DamageRules,
                    HasHitMoveType(waveInputs![target].LogicState),sourceHitDefense);
            }
            else
            {
                // Legacy snapshots/tests predating the spawn-time latch.
                counterHit = waveInputs![owner].DamageScript.CounterAge > 0;
                damage = rules.ComputeEntity(dynamic, waveInputs![owner].DamageScript,
                    _roster.Fighter(target).DamageRules, HasHitMoveType(waveInputs[target].LogicState),sourceHitDefense);
            }
        }
        if(span?.DynamicDamage is null)damage=DynamicDamageRules.ApplyFixedHitDefDefense(damage,sourceHitDefense);
        // 反射保留原始脚本定义，最终输出倍率取命中时的实际归属。
        var (healthAfter, appliedDamage) = _roster.SettleAttackDamage(
            projectile.OwnerFighterId, target, defender.Health, bonus?.ApplyDamage(damage) ?? damage);
        if (projectile.IsHelperReturn)
        {
            defender = defender with { PendingReturn = new PendingReturnDamage(projectile.OwnerFighterId,
                projectile.ProjectileId, projectile.SourceMoveId, appliedDamage) };
            healthAfter = defender.Health;
        }

        ComboState comboAfter = ComboState.AfterHit(
            defender.Combo, projectile.OwnerFighterId, defender.LogicState.IsHitReaction());

        if (launch is not null || hit.LaunchesAgainst(defenderAirborne))
        {
            LaunchReactionProfile? profile = launch is not null ? null : PlayerHitRecovery.ApplyGroundTechPermission(
                defenderAirborne ? span?.AirLaunchReaction ?? span?.LaunchReaction : span?.LaunchReaction,
                _roster.UsePlayerRecoveryRules, hit.ForceKnockdown);
            fighters[target] = defender with
            {
                LogicState = FighterLogicState.AirHitstun,
                MoveId = null,
                PhaseRemainingFrames = 0,
                StunRemainingFrames = 0,
                Health = healthAfter,
                VelocityX = (launch?.VelocityX ?? hit.LaunchVelocityX) * direction,
                VelocityY = launch?.VelocityY ?? hit.LaunchVelocityY,
                JumpKind = JumpKind.None,
                KnockbackFriction = FixedPoint.Zero,
                LandingKnockdownFrames = launch?.KnockdownFrames ?? hit.KnockdownFrames,
                LandingWakeupFrames = launch?.WakeupFrames ?? hit.WakeupFrames,
                HitLaunchGravity = launch is not null ? null : span?.LaunchGravity,
                LaunchReaction = profile is not null
                    ? LaunchReactionState.Begin(profile, projectile.OwnerFighterId, counterHit) : null,
                RecoveryAfterHit = _roster.UsePlayerRecoveryRules && profile is null && hit.ForceKnockdown
                    ? new HitRecoveryState(ForcedKnockdown: true) : default,
                MoveStartedFrame = -1,
                MoveElapsedFrames = 0,
                ProjectileSpawnMask = 0,
                HitConfirmFrame = -1,
                BlockConfirmFrame = -1,
                ComboRecord = comboAfter,
            };
        }
        else if (defenderAirborne)
        {
            fighters[target] = defender with
            {
                LogicState = FighterLogicState.AirHitstun,
                MoveId = null,
                PhaseRemainingFrames = 0,
                StunRemainingFrames = 0,
                Health = healthAfter,
                VelocityX = defender.VelocityX,
                VelocityY = defender.VelocityY,
                JumpKind = JumpKind.None,
                KnockbackFriction = FixedPoint.Zero,
                LandingKnockdownFrames = 0,
                LandingWakeupFrames = 0,
                HitLaunchGravity = defender.LaunchReaction is null or { Phase: LaunchReactionPhase.AirTech }
                    ? null : defender.HitLaunchGravity,
                LaunchReaction = defender.LaunchReaction?.Phase == LaunchReactionPhase.AirTech
                    ? null : defender.LaunchReaction,
                RecoveryAfterHit = default,
                MoveStartedFrame = -1,
                MoveElapsedFrames = 0,
                ProjectileSpawnMask = 0,
                HitConfirmFrame = -1,
                BlockConfirmFrame = -1,
                ComboRecord = comboAfter,
            };
        }
        else
        {
            FixedPoint knockback = hit.GroundKnockback;
            FixedPoint knockbackX = direction > 0 ? knockback : -knockback;
            FixedPoint friction = knockback == FixedPoint.Zero
                ? FixedPoint.Zero
                : hit.GroundKnockbackFriction;

            fighters[target] = defender with
            {
                LogicState = FighterLogicState.Hitstun,
                GroundReaction = ResolveGroundReaction(defender, _roster.Fighter(target), hit.GroundReaction),
                MoveId = null,
                PhaseRemainingFrames = 0,
                StunRemainingFrames = hit.HitstunFrames + (bonus?.ExtraHitstunFrames ?? 0),
                Health = healthAfter,
                VelocityX = knockbackX,
                VelocityY = FixedPoint.Zero,
                KnockbackFriction = friction,
                MoveStartedFrame = -1,
                MoveElapsedFrames = 0,
                ProjectileSpawnMask = 0,
                HitConfirmFrame = -1,
                BlockConfirmFrame = -1,
                ComboRecord = comboAfter,
            };
        }

        if (!projectile.IsHelperReturn)
        {
            fighters[projectile.OwnerFighterId] = GrantPower(
                fighters[projectile.OwnerFighterId], hit.GetPowerHit);
            fighters[target] = GrantPower(fighters[target], hit.GivePowerHit);
        }

        // 远程停顿只作用于被击者（D96 同一套字段；不冻结发射者）。
        ApplyRemoteHitstop(fighters, target, (stop?.Hit.DefenderFrames ?? hit.HitstopFrames) +
            (bonus?.ExtraHitstopFrames ?? 0));

        events.Add(new ProjectileEvent(BattleEventType.ProjectileHit,
            projectile.OwnerFighterId, target, projectile.TypeId, appliedDamage,
            RequestPauseOnHit: definition.Timeline?.RequestPauseOnHit == true, ContactBox: contactBox,
            ProjectileId: projectile.IsHelperReturn ? projectile.ProjectileId : null, CounterPhase: phase));
    }

    /// <summary>
    /// 命中的连段记录归一化（阶段 07B，D90）：<b>帧末</b>状态已不在受击延续中的角色，
    /// 清空旧连段——「恢复自由行动」的判定落在帧末（含硬直归零转待机的那一帧）。
    /// </summary>
    private static void UpdateCombos(FighterState[] fighters)
    {
        for (int i = 0; i < fighters.Length; i++)
        {
            FighterState fighter = fighters[i];
            if (fighter.Combo.IsActive && !fighter.LogicState.IsHitReaction())
                fighters[i] = fighter with { ComboRecord = ComboState.None };
        }
    }

    // ── D100：攻击实例附属状态的唯一清理入口 ────────────────────────────────
    /// <summary>
    /// 攻击实例附属状态归一化（阶段 08 最终补修，D100）。
    ///
    /// <para><c>ProjectileSpawnMask</c> 记录的是<b>这一次攻击实例</b>（角色 + 发动帧）已经生成过
    /// 哪些投掷物。命中结算（Hitstun / AirHitstun / Blockstun）与投技结算（Knockdown）会把角色
    /// 直接改出招式状态，但只清 <c>MoveId</c> / <c>MoveStartedFrame</c> 并不足以让掩码归零——
    /// <see cref="FighterState.Validate"/> 明确拒绝「非动作状态携带生成掩码」，整帧会因此失败。</para>
    ///
    /// <para>规则（唯一入口，不做每帧无条件清零）：掩码非零时，只要帧末<b>不在招式中</b>，
    /// 或<b>发动帧已不同于帧开始</b>（取消到新实例），就清零；否则属于同一实例的正常阶段
    /// 转换（Active → Recovery），必须保留，使尚未触发的生成配置仍可生效且不会重复生成。</para>
    ///
    /// <para>本方法只改 <c>FighterState</c> 的掩码：已生成的 <see cref="ProjectileState"/>、
    /// <c>NextProjectileId</c> 与实体身份（Owner / SourceMoveId / ID）一概不动。</para>
    /// </summary>
    private static FighterState NormalizeSpawnMask(FighterState fighter, int instanceStartFrame)
    {
        if (fighter.ProjectileSpawnMask == 0)
            return fighter;
        if (!fighter.IsInMove || fighter.MoveStartedFrame != instanceStartFrame)
            return fighter with { ProjectileSpawnMask = 0 };
        return fighter;
    }

    /// <summary>
    /// 落地计划归一化（阶段 07C，D93）：只有 <see cref="FighterLogicState.AirHitstun"/> 可以携带
    /// 完整的落地计划；<see cref="FighterLogicState.Knockdown"/> 只保留待用的起身帧数；
    /// 其余状态必须为 0（落地/起身完成后立即清空，防止旧计划污染下一次击飞）。
    /// </summary>
    private bool SurvivesHit(int health) => health > 0 || _training?.PreventKnockout == true;

    private FighterState NormalizeLandingPlan(FighterState fighter)
    {
        if (fighter.LaunchReaction is { } reaction && reaction.LogicState != fighter.LogicState)
            fighter = fighter with { LaunchReaction = null };

        if (fighter.LogicState == FighterLogicState.AirHitstun)
        {
            if (fighter.Health == 0 && fighter.RecoveryAfterHit != default &&
                !(fighter.RecoveryAfterHit.AutomaticAirTechTicks > 0 && SurvivesHit(fighter.Health)))
                fighter = fighter with { RecoveryAfterHit = default };
            return fighter;
        }

        if (fighter.RecoveryAfterHit != default)
            fighter = fighter with { RecoveryAfterHit = default };
        if (fighter.HitLaunchGravity is not null)
            fighter = fighter with { HitLaunchGravity = null };

        bool cleared = fighter.LandingKnockdownFrames == 0 && fighter.LandingWakeupFrames == 0;
        if (fighter.LogicState == FighterLogicState.Knockdown)
            return fighter.LandingKnockdownFrames == 0 ? fighter : fighter with { LandingKnockdownFrames = 0 };

        return cleared ? fighter : fighter with { LandingKnockdownFrames = 0, LandingWakeupFrames = 0 };
    }

    private static bool ProtectsRecovery(LaunchReactionState? reaction) => reaction is { } r &&
        (r.Phase == LaunchReactionPhase.Wakeup || r.Phase == LaunchReactionPhase.Tech &&
            (r.Profile.GroundTech?.ProtectionFrames is not { } ground || r.Ticks <= ground) ||
         r.Phase == LaunchReactionPhase.AirTech && r.Ticks <= r.Profile.AirTech!.ProtectionFrames);

    private static bool RecoveryProtectionForTick(LaunchReactionState? previous, LaunchReactionState? next) =>
        previous?.Phase == LaunchReactionPhase.AirTech || previous?.Phase == LaunchReactionPhase.Tech &&
        previous.Value.Profile.GroundTech?.ProtectionFrames is not null
            ? ProtectsRecovery(next) : ProtectsRecovery(previous) || ProtectsRecovery(next);

    /// <summary>
    /// 命中/防御确认帧归一化（阶段 07B，D91）：确认只属于当前攻击实例。
    /// 非动作状态一律清空；动作中若确认帧早于当前发动帧（换招）也清空。
    /// </summary>
    private static FighterState NormalizeConfirms(FighterState fighter)
    {
        int hit = fighter.IsInMove && fighter.HitConfirmFrame >= fighter.MoveStartedFrame ? fighter.HitConfirmFrame : -1;
        int block = fighter.IsInMove && fighter.BlockConfirmFrame >= fighter.MoveStartedFrame ? fighter.BlockConfirmFrame : -1;
        int? contactTick = hit == -1 && block == -1 ? null : fighter.LastContactMoveTick;

        return hit == fighter.HitConfirmFrame && block == fighter.BlockConfirmFrame && contactTick == fighter.LastContactMoveTick
            ? fighter
            : fighter with { HitConfirmFrame = hit, BlockConfirmFrame = block, LastContactMoveTick = contactTick };
    }

    /// <summary>单名被击者的结算解析（不修改状态；null = 本帧不被结算）。</summary>
    private CombatSettlement? ResolveSettlement(
        int defender,
        FighterState[] fighters,
        IReadOnlyList<AttackContact> contacts,
        bool backHeld,
        bool downHeld, DamageRatio? sourceHitDefense)
    {
        FighterState attackerState = fighters[1 - defender];
        if (attackerState.MoveStartedFrame < 0 || attackerState.MoveId is not { } moveId ||
            _roster.Fighter(1 - defender).FindMoveById(moveId) is not { } move)
            return null;

        FighterState defenderState = fighters[defender];
        var history=ContactHistory.For(attackerState,defenderState);
        // Detect 的顺序决定本帧优先级。同组已结算时仍检查后续独立组。
        foreach (AttackContact contact in contacts)
        {
            if (contact.TargetId != defender || contact.MoveId != moveId || contact.AttackIndex >= move.Attacks.Count)
                continue;
            AttackDefinition attack = move.Attacks[contact.AttackIndex];
            if(move.SourceProgram is { } source && !source.IsSourceAttackLive(attackerState.SourceAction,contact.AttackIndex))
                continue;
            if (attack.RetainedHitDef is { } execution && attackerState.HitDefPayloads?.Find(execution.Identity) is not {Disabled:false})
                continue;
            uint group=ContactHistory.Mask(attack.ContactGroup);
            if (!history.Allows(group))
                continue;
            if(move.SourceProgram?.KeepsReceiverState(attackerState.SourceAction)==true)throw new NotSupportedException("Root receiver KeepState is outside the local object response contract.");
            FighterDefinition attackerDefinition = _roster.Fighter(1 - defender);
            CombatSettlement settlement = ResolveAttack(attack, moveId, attackerState, defenderState,
                backHeld, downHeld, history.Groups, group, attackerDefinition.DamageRules,
                _roster.Fighter(defender),
                move.SourceProgram is not null?attackerState.SourceAction?.EvaluatedHitDef:null,sourceHitDefense);
            settlement = settlement with
            {
                ForceKnockdown = attack.ForceKnockdown,
                HitPriority = attack.HitPriority,
                ContactEpoch = history.Epoch,
                AcquisitionContactGroup = attack.ContactGroup,
                AcquisitionHitDefController = move.SourceProgram is not null && attackerState.SourceAction?.ActiveHitDef is >=0
                    ? attackerState.SourceAction.ActiveHitDef : null,
                CanAutoAirTech = _roster.UsePlayerRecoveryRules && settlement.AirHit &&
                    !(settlement.CounterPhase != CounterHitPhase.None && attack.CounterHitBonus?.Launch is not null) &&
                    !(settlement.Launch && attack.ForceKnockdown) &&
                    !defenderState.IsInAirTech && PlayerHitRecovery.IsOrdinaryNormal(attackerDefinition, move),
            };
            foreach (ActiveHitbox hitbox in FighterBoxes.GetActiveHitboxesWithIndex(attackerState, attackerDefinition))
                if (hitbox.AttackIndex == contact.AttackIndex)
                    return settlement with
                    {
                        ContactBox = new AttackContactBox(1 - defender, moveId, hitbox.Box, Blocked: settlement.Blocked),
                    };
            return settlement;
        }
        return null;
    }

    private static CombatSettlement ResolveAttack(AttackDefinition attack, string moveId,
        FighterState attackerState, FighterState defenderState, bool backHeld, bool downHeld, uint lifetimeGroups, uint group,
        DynamicDamageRules? attackerRules, FighterDefinition defenderDefinition,
        EvaluatedSourceHitDef? evaluatedSource, DamageRatio? sourceHitDefense)
    {
        DynamicDamageRules? defenderRules = defenderDefinition.DamageRules;
        // D79 与 D131 的传统状态资格保持不变。正式档允许在地面防御硬直中继续持后防独立接触。
        bool? followupGuardCrouching = attack.RetainsGroundGuardOnFollowup && defenderState.LogicState == FighterLogicState.Blockstun
            ? downHeld : HeldGroundBlockstunGuard(defenderState, defenderDefinition, backHeld, downHeld);
        bool guarding = followupGuardCrouching is { } crouching
            ? GuardCovers(attack.Height, crouching ? FighterLogicState.Crouching : FighterLogicState.Standing)
            : CanGuard(defenderState, backHeld, attack.Height, attack.GroundGuardOnly, defenderDefinition.Movement) ||
                (lifetimeGroups != 0 && defenderState.LogicState == FighterLogicState.Blockstun && attack.Height == AttackHeight.Mid);

        // 击退/击飞方向（D92/D93）：按<b>命中时双方的权威相对位置</b>决定「远离攻击者」；
        // 位置完全相同时退化为攻击者的朝向（确定性平局规则）。
        int direction = defenderState.PositionX > attackerState.PositionX ? 1
            : defenderState.PositionX < attackerState.PositionX ? -1
            : (attackerState.Facing == Facing.Right ? 1 : -1);

        FixedPoint Impact(FixedPoint speed) => speed != FixedPoint.Zero && attackerState.MaxModeActive
            ? speed + attack.MaxModeImpactSpeedBonus : speed;
        FixedPoint knockback = guarding ? Impact(attack.BlockKnockback) : Impact(attack.GroundKnockback);
        FixedPoint knockbackX = direction > 0 ? knockback : -knockback;
        FixedPoint friction = knockback == FixedPoint.Zero
            ? FixedPoint.Zero
            : attack.GroundKnockbackFriction;

        HitDefPayload? payload = attack.RetainedHitDef is { } execution
            ? attackerState.HitDefPayloads?.Find(execution.Identity) : null;
        if (guarding)
        {
            int chipDamage = evaluatedSource?.GuardDamage ?? (attack.DynamicGuardDamage is { } dynamicGuard
                ? payload?.GuardDamage is { } rawGuard
                    ? attackerRules!.ApplyPayload(rawGuard, defenderRules, HasHitMoveType(defenderState.LogicState),sourceHitDefense)
                    : attackerRules!.Compute(dynamicGuard, attackerState.DamageScript, defenderRules,
                    HasHitMoveType(defenderState.LogicState),sourceHitDefense)
                : attack.GuardDamage);
            if(evaluatedSource?.GuardDamage is not null || attack.DynamicGuardDamage is null)
                chipDamage=DynamicDamageRules.ApplyFixedHitDefDefense(chipDamage,sourceHitDefense);
            var guardStop=attack.ResolveMeleeHitstop(blocked:true);
            return new CombatSettlement(
                Blocked: true, Damage: chipDamage, StunFrames: attack.BlockstunFrames,
                MoveId: moveId, AttackStartFrame: attackerState.MoveStartedFrame,
                ContactGroups: lifetimeGroups | group,
                UsesContactDivisor: attack.DynamicDamage?.UseContactDivisor == true,
                AirHit: false, Launch: false,
                KnockbackX: knockbackX, KnockbackFriction: friction,
                LaunchVelocityX: FixedPoint.Zero, LaunchVelocityY: FixedPoint.Zero,
                KnockdownFrames: 0, WakeupFrames: 0,
                Hitstop: evaluatedSource?.ApplyStop(guardStop,true)??guardStop, FollowupGuardCrouching: followupGuardCrouching,
                AttackerPower: attack.GetPowerGuard, DefenderPower: attack.GivePowerGuard);
        }

        bool airborne = defenderState.IsAirborne;
        CounterHitPhase phase = CounterHitRules.Sample(defenderState, defenderDefinition);
        CounterHitBonus? bonus = phase == CounterHitPhase.None ? null : attack.CounterHitBonus;
        CounterLaunch? launch = bonus?.Launch;
        bool launches = launch is not null || attack.LaunchesAgainst(airborne);
        bool nativeCounter = payload?.Counter ?? (attack.DynamicDamage is not null
            ? attackerState.DamageScript.CounterAge > 0 : CounterHitRules.LegacyAttack(defenderState, defenderDefinition));
        int damage = evaluatedSource?.Damage ?? (attack.DynamicDamage is { } dynamic
            ? payload?.Damage is { } rawDamage
                ? attackerRules!.ApplyPayload(rawDamage, defenderRules, HasHitMoveType(defenderState.LogicState),sourceHitDefense)
                : attackerRules!.Compute(dynamic, attackerState.DamageScript, defenderRules, HasHitMoveType(defenderState.LogicState),sourceHitDefense)
            : payload?.Damage is { } fixedPayload ? checked((int)fixedPayload)
            : lifetimeGroups != 0 && attack.DamageAfterPriorContact is { } afterContact ? afterContact
            : nativeCounter ? attack.CounterDamage ?? attack.Damage : attack.Damage);
        if(evaluatedSource?.Damage is not null || attack.DynamicDamage is null)
            damage=DynamicDamageRules.ApplyFixedHitDefDefense(damage,sourceHitDefense);
        HitstopPair stop = attack.ResolveMeleeHitstop(blocked: false);
        stop = evaluatedSource?.ApplyStop(stop, false) ?? stop;
        if (bonus is { ExtraHitstopFrames: > 0 })
            stop = new HitstopPair(stop.AttackerFrames + bonus.ExtraHitstopFrames,
                stop.DefenderFrames + bonus.ExtraHitstopFrames);
        return new CombatSettlement(
            Blocked: false, Damage: bonus?.ApplyDamage(damage) ?? damage,
            StunFrames: attack.HitstunFrames + (airborne || launches ? 0 : bonus?.ExtraHitstunFrames ?? 0),
            MoveId: moveId, AttackStartFrame: attackerState.MoveStartedFrame,
            ContactGroups: lifetimeGroups | group,
            UsesContactDivisor: attack.DynamicDamage?.UseContactDivisor == true,
            AirHit: airborne, Launch: launches,
            KnockbackX: launches ? FixedPoint.Zero : knockbackX,
            KnockbackFriction: launches ? FixedPoint.Zero : friction,
            LaunchVelocityX: launch is not null ? launch.VelocityX * direction :
                launches ? (attack.LaunchReaction is { Slide: not null } or { DiveSlam: not null }
                ? attack.LaunchVelocityX : Impact(attack.LaunchVelocityX)) * direction : FixedPoint.Zero,
            LaunchVelocityY: launch is not null ? launch.VelocityY :
                !launches ? FixedPoint.Zero : attack.LaunchReaction?.DiveSlam is not null ? -attack.LaunchVelocityY
                : attack.LaunchReaction?.Slide is not null ? attack.LaunchVelocityY
                : Impact(!airborne && attack.GroundLaunchSpeedY is { } lift ? lift : attack.LaunchVelocityY),
            KnockdownFrames: launch?.KnockdownFrames ?? (launches ? attack.KnockdownFrames : 0),
            WakeupFrames: launch?.WakeupFrames ?? (launches ? attack.WakeupFrames : 0),
            Hitstop: stop,
            GroundReaction: attack.GroundReaction,
            LaunchGravity: launches && launch is null ? attack.LaunchGravity : null,
            LaunchReaction: launches && launch is null ? attack.LaunchReaction : null,
            FollowupGuardCrouching: followupGuardCrouching,
            NativeCounter: nativeCounter,
            CounterPhase: phase,
            AttackerPower: attack.GetPowerHit,
            DefenderPower: attack.GivePowerHit);
    }

    private static GroundHitReactionState ResolveGroundReaction(
        FighterState defender, FighterDefinition definition, GroundHitReaction reaction, bool? posture = null)
    {
        bool crouching = definition.GroundHurtboxes?.HitReactionTimeline(reaction, crouching: true) is not null &&
            reaction is GroundHitReaction.Heavy or GroundHitReaction.CrouchingLight or GroundHitReaction.HeavyLow or GroundHitReaction.LightLow &&
            (posture ?? (defender.LogicState == FighterLogicState.Crouching || defender.GroundReaction.Crouching ||
             defender.IsInMove && definition.FindMoveById(defender.MoveId!)?.AllowedFrom == MoveAllowedStates.Crouching));
        return definition.GroundHurtboxes?.HitReactionTimeline(reaction, crouching) is null
            ? default : new GroundHitReactionState(reaction, crouching, 1);
    }

    private static bool? ResolveGroundGuard(FighterState defender, FighterDefinition definition) =>
        definition.GroundHurtboxes?.StandingGuard is null || defender.IsAirborne ? null
            : defender.LogicState == FighterLogicState.Blockstun
                ? defender.GroundGuardCrouching ?? false
                : defender.LogicState == FighterLogicState.Crouching;

    private static bool? HeldGroundBlockstunGuard(
        FighterState defender, FighterDefinition definition, bool backHeld, bool downHeld)
        => definition.ContinueGroundGuardWhileHeld && backHeld && defender.LogicState == FighterLogicState.Blockstun
            ? downHeld : null;

    /// <summary>防御高度表（D77）：High 只能站防、Low 只能蹲防、Mid 皆可。</summary>
    private static bool CanGuard(FighterState defender, bool backHeld, AttackHeight height, bool groundGuardOnly, MovementDefinition movement) =>
        backHeld && (defender.LogicState == FighterLogicState.Airborne
            ? !groundGuardOnly && movement.CanAirGuard(defender.JumpKind) &&
              height is (AttackHeight.High or AttackHeight.Mid)
            : defender.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching &&
              GuardCovers(height, defender.LogicState));

    private static bool GuardCovers(AttackHeight height, FighterLogicState guardState) => height switch
    {
        AttackHeight.High => guardState == FighterLogicState.Standing,
        AttackHeight.Low => guardState == FighterLogicState.Crouching,
        _ => true, // Mid：站防与蹲防皆可。
    };

    /// <summary>
    /// 结算前的<b>攻击生效快照</b>（D87）：本帧是否进入生效窗 + 该次发动的招式身份。
    ///
    /// <para>招式身份必须在结算前取——命中结算会把被中断者的 <c>MoveId</c> 清空，
    /// 事后读 <see cref="FighterState.MoveId"/> 会得到 null（同帧互中时两个事件全丢负载）。
    /// 快照是纯值数组，不共享任何可变状态，也不写回权威快照。</para>
    /// </summary>
    /// <param name="IsActive">本帧是否是该攻击实例的首个生效帧。</param>
    /// <param name="MoveId">该次发动的招式 ID（IsActive 时保证非空）。</param>
    private readonly record struct AttackActiveSnapshot(bool IsActive, string? MoveId);

    /// <summary>本帧某个角色的投技尝试（阶段 08B，D97；结算前采集）。</summary>
    private readonly record struct ThrowAttempt(
        bool Active,
        bool FirstActive,
        int TargetIndex,
        ThrowDefinition? Definition,
        string? MoveId,
        bool InRange);

    /// <summary>本帧飞行道具的一条事件（D99），在事件收集阶段按发生顺序写入事件流。</summary>
    private readonly record struct ProjectileEvent(
        BattleEventType Type,
        int Source,
        int Target,
        string? MoveId,
        int Amount,
        FixedPoint? AnchorX = null,
        FixedPoint? AnchorY = null,
        bool RequestPauseOnHit = false,
        int? ProjectileId = null,
        AttackContactBox? ContactBox = null,
        int? OtherProjectileId = null,
        CounterHitPhase CounterPhase = CounterHitPhase.None);

    /// <summary>本帧飞行道具阶段的输出（D99）：存活实体、事件、下一个可分配 ID。</summary>
    private readonly record struct ProjectileStep(
        IReadOnlyList<ProjectileState> Projectiles,
        List<ProjectileEvent> Events,
        int NextProjectileId);

    /// <summary>本帧投技的最终仲裁结果（D97）。</summary>
    private readonly record struct ThrowResolution(
        bool Clash,
        bool Hit,
        int Thrower,
        int Target,
        string? MoveId,
        int Damage,
        string? ThrowId = null,
        ThrowLock? Lock = null);

    private readonly record struct ThrowTimelineEvent(
        BattleEventType Type, int Source, int Target, string? MoveId, int Amount);

    private readonly record struct ThrowLockStep(
        ThrowLock? Next, IReadOnlyList<ThrowTimelineEvent> Events, bool Tech);

    /// <summary>
    /// 计算本帧「攻击实例首个生效帧」快照（D82 的 AttackActive 语义来源）。
    ///
    /// <para>必须在<b>结算之前</b>用结算前状态调用：本帧生效的攻击即使在同帧命中结算中
    /// 被打断（进入 Hitstun），其生效事实与招式身份都已经发生，事件不得丢失。</para>
    ///
    /// <para>语义 = <b>该次发动的首个生效帧</b>：本帧有至少一个攻击定义进入生效窗口
    /// （<c>elapsed == min(FirstActiveFrame)</c>），且下一次发动（新 MoveStarted）会重新计数。
    /// 一个攻击实例至多产生一条 AttackActive——多攻击定义、错开窗口也只发一次。</para>
    /// </summary>
    private static AttackActiveSnapshot[] CollectAttackActive(
        FighterState[] fighters, FightRoster roster, bool[] frozenThisFrame)
    {
        var snapshots = new AttackActiveSnapshot[fighters.Length];

        for (int i = 0; i < fighters.Length; i++)
        {
            // 冻结帧不推进动作时间，因此「首个生效帧」会重复成立——必须跳过（D96）。
            if (frozenThisFrame[i])
                continue;

            FighterState fighter = fighters[i];
            if (fighter.LogicState is not (FighterLogicState.Active or FighterLogicState.AirAttack) ||
                fighter.MoveId is null)
                continue;

            MoveDefinition? move = roster.Fighter(i).FindMoveById(fighter.MoveId);
            if (move is null || move.Attacks.Count == 0 || move.ActiveFrames <= 0)
                continue;

            int elapsed = fighter.LogicState == FighterLogicState.Active
                ? move.ActiveFrames - fighter.PhaseRemainingFrames
                : fighter.MoveElapsedFrames - move.StartupFrames;
            if (elapsed < 0 || elapsed >= move.ActiveFrames)
                continue;

            int firstActive = int.MaxValue;
            for (int a = 0; a < move.Attacks.Count; a++)
            {
                int first = move.Attacks[a].FirstActiveFrame;
                if (first < firstActive)
                    firstActive = first;
            }

            if (elapsed == firstActive)
                snapshots[i] = new AttackActiveSnapshot(IsActive: true, fighter.MoveId);
        }

        return snapshots;
    }

    /// <summary>
    /// 收集本帧战斗事件（D82）：帧内顺序按权威阶段固定——
    /// ① MoveStarted（攻击者 ID 升序）；② AttackActive（攻击者 ID 升序，每次发动仅首个生效帧）；
    /// ③ 逐被击者（ID 升序）：Hit → HitstunStarted 或 Blocked → BlockstunStarted；
    /// ④ 回合终局（D89）：Knockout 或 DoubleKnockout → RoundEnded（只在本帧刚结束时产生）。
    /// EventId = Frame × 16 + 帧内序号（帧号或帧内事件数超上限时显式失败）。
    /// </summary>
    /// <param name="attackActive">结算前快照（见 <see cref="CollectAttackActive"/>）；
    /// AttackActive 的招式身份只从这里取，绝不回读结算后的状态。</param>
    /// <param name="previousRound">帧开始的回合状态（判断「本帧刚结束」）。</param>
    /// <param name="nextRound">结算后的回合状态（事件负载的唯一来源）。</param>
    /// <param name="timeOverThisFrame">
    /// 本帧是否由计时耗尽完成回合裁决（09B，D109）。true 时在 RoundEnded 之前发一条
    /// <c>TimeOver</c>；与 KO 互斥（同帧 KO 以 KO 为准，本标志恒 false）。
    /// </param>
    private static IReadOnlyList<BattleEvent> CollectEvents(
        int frame,
        FighterState[] fighters,
        FighterCandidate[] candidates,
        CombatSettlement?[] outcomes,
        AttackActiveSnapshot[] attackActive,
        ThrowAttempt[] throwAttempts,
        ThrowResolution throwResolution,
        IReadOnlyList<ThrowTimelineEvent> timelineThrowEvents,
        bool strikeClash,
        List<ProjectileEvent> projectileEvents,
        RoundState previousRound,
        RoundState nextRound,
        bool timeOverThisFrame,
        bool throwTech = false,
        MoveReversalContact? reversed = null,
        string? reversingMoveId = null,
        SourceGuardReactionState? sourceGuardPayNow=null,SourceGroundHitReactionState? sourceGroundPayNow=null)
    {
        List<BattleEvent>? events = null;
        int seq = 0;

        void Add(BattleEventType type, int source, int target, string? moveId, int amount,int? sourceObject=null)
        {
            if (frame > BattleEvent.MaxFrameForEventIds)
                throw new InvalidOperationException(
                    $"帧 {frame} 超过 EventId 可用上限 {BattleEvent.MaxFrameForEventIds}" +
                    $"（Frame × {BattleEvent.MaxEventsPerFrame} 会溢出 int）。");
            if (seq >= BattleEvent.MaxEventsPerFrame)
                throw new InvalidOperationException(
                    $"帧 {frame} 的事件数超过每帧上限 {BattleEvent.MaxEventsPerFrame}（EventId 空间不足）。");
            // 生效事件必须可追溯招式：标记为生效却没有身份，说明快照取错了（D87 不变式）。
            if (type == BattleEventType.AttackActive && string.IsNullOrEmpty(moveId))
                throw new InvalidOperationException(
                    $"帧 {frame}：AttackActive 缺少招式身份（结算前快照为空）。" +
                    "生效事件不允许用 null MoveId 表示。");
            if (type is BattleEventType.ThrowAttempt or BattleEventType.ThrowHit
                    or BattleEventType.ThrowDamage or BattleEventType.ThrowRelease
                && string.IsNullOrEmpty(moveId))
                throw new InvalidOperationException(
                    $"帧 {frame}：{type} 缺少招式身份（投技事件必须可追溯到招式）。");
            events ??= new List<BattleEvent>(8);
            events.Add(new BattleEvent(frame, frame * BattleEvent.MaxEventsPerFrame + seq, type, source, target, moveId, amount)
                {SourceObjectId=sourceObject});
            seq++;
        }

        // ① MoveStarted。
        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i].MoveStartedThisFrame)
                Add(BattleEventType.MoveStarted, i, i, candidates[i].MoveId, 0);
        }

        // ② AttackActive（每次发动的首个生效帧；标记与招式身份都来自结算前快照）。
        for (int i = 0; i < fighters.Length; i++)
        {
            if (attackActive[i].IsActive)
                Add(BattleEventType.AttackActive, i, i, attackActive[i].MoveId, 0);
        }

        // ③ 投技尝试（每次发动的首个生效帧；与 AttackActive 同构，冻结帧已跳过）。
        for (int i = 0; i < fighters.Length; i++)
        {
            if (throwAttempts[i].Active && throwAttempts[i].FirstActive)
                Add(BattleEventType.ThrowAttempt, i, throwAttempts[i].TargetIndex, throwAttempts[i].MoveId, 0);
        }

        // ④ 逐被击者：命中/防御 + 硬直开始。
        if (reversed is { } reversal)
            Add(BattleEventType.Reversed, reversal.SourceId, reversal.TargetId, reversingMoveId, 0);

        for (int defender = 0; defender < fighters.Length; defender++)
        {
            if (outcomes[defender] is not CombatSettlement settled)
                continue;

            int attacker = 1 - defender;
            if (settled.Blocked)
            {
                Add(BattleEventType.Blocked, attacker, defender, settled.MoveId, settled.Damage,settled.SourceObjectId);
                Add(BattleEventType.BlockstunStarted, attacker, defender, settled.MoveId, settled.StunFrames,settled.SourceObjectId);
            }
            else
            {
                Add(BattleEventType.Hit, attacker, defender, settled.MoveId, settled.Damage,settled.SourceObjectId);
                events![^1] = events[^1] with { CounterPhase = settled.CounterPhase };
                Add(BattleEventType.HitstunStarted, attacker, defender, settled.MoveId, settled.StunFrames,settled.SourceObjectId);
            }
        }

        if(sourceGuardPayNow?.Payment is {Damage:>0} guardDebit)
            Add(BattleEventType.SourceGuardDamage,sourceGuardPayNow.AttackerSeat,1-sourceGuardPayNow.AttackerSeat,
                sourceGuardPayNow.MoveId,guardDebit.Damage);

        if(sourceGroundPayNow?.Payment is {Damage:>0} ordinaryDebit)
            Add(BattleEventType.SourceGroundHitDamage,sourceGroundPayNow.AttackerSeat,1-sourceGroundPayNow.AttackerSeat,sourceGroundPayNow.MoveId,ordinaryDebit.Damage);

        // ⑤ 攻击相杀（D98）：双方攻击在空中对撞 → 一条事件，无伤害。
        if (strikeClash)
            Add(BattleEventType.StrikeClash, 0, 1, null, 0);

        // ⑥ 投技结果（D97）：成功一条 ThrowHit（Amount = 实扣伤害）；双方互投则一条 ThrowClash。
        //    每帧至多一条（1v1 下投技冲突只有「互相抓」一种，两边都不成立）。
        if (throwTech)
        {
            Add(BattleEventType.ThrowTech, throwResolution.Target, throwResolution.Thrower, throwResolution.MoveId, 0);
            events![^1] = events[^1] with { ThrowId = throwResolution.ThrowId };
        }
        else if (throwResolution.Clash)
            Add(BattleEventType.ThrowClash, 0, 1, null, 0);
        else if (throwResolution.Hit)
            Add(BattleEventType.ThrowHit, throwResolution.Thrower, throwResolution.Target,
                throwResolution.MoveId, throwResolution.Damage);

        // ⑥b 已提交投技时间线的定时事件（D5）：伤害/拆投发生在抓取之后的帧。
        foreach (ThrowTimelineEvent timelineEvent in timelineThrowEvents)
            Add(timelineEvent.Type, timelineEvent.Source, timelineEvent.Target,
                timelineEvent.MoveId, timelineEvent.Amount);

        // ⑦ 飞行道具事件（D99）：对撞 / 命中 / 被防御，按发生顺序（ID 升序）追加。
        for (int i = 0; i < projectileEvents.Count; i++)
        {
            ProjectileEvent e = projectileEvents[i];
            Add(e.Type, e.Source, e.Target, e.MoveId, e.Amount);
            if (e.CounterPhase != CounterHitPhase.None)
                events![^1] = events[^1] with { CounterPhase = e.CounterPhase };
            if (e.ProjectileId is { } projectileId && e.Type != BattleEventType.ProjectileClash)
                events![^1] = events[^1] with { ProjectileId = projectileId };
        }

        // ⑧ 回合终局（D89 / 09B D109）：只在「本帧刚结束」时产生一次。
        //    事件顺序固定：KO/DoubleKO 或 TimeOver（互斥）→ RoundEnded。
        //    - KO：Knockout(胜者→败者) 或 DoubleKnockout(0→1)，绝不发 TimeOver；
        //    - Time Over：只发一条 TimeOver，绝不把超时胜利伪装成 Knockout；
        //    - 两者同帧时 D108 已保证以 KO 为准（timeOverThisFrame = false）。
        //    RoundEnded.Amount = (int)RoundOutcome，是消费方判断胜负的唯一依据；
        //    TimeOverDraw 的 Amount = (int)Draw，且 WinnerFighterId = null（不取 .Value）。
        if (!previousRound.IsFinished && nextRound.IsFinished)
        {
            if (timeOverThisFrame)
            {
                Add(BattleEventType.TimeOver, 0, 1, null, (int)nextRound.Outcome);
            }
            else if (nextRound.IsDoubleKO)
            {
                Add(BattleEventType.DoubleKnockout, 0, 1, null, 0);
            }
            else
            {
                int winner = nextRound.WinnerFighterId!.Value;
                Add(BattleEventType.Knockout, winner, 1 - winner, null, 0);
            }

            Add(BattleEventType.RoundEnded, nextRound.WinnerFighterId ?? -1, -1, null, (int)nextRound.Outcome);
        }

        return events is null
            ? (IReadOnlyList<BattleEvent>)Array.Empty<BattleEvent>()
            : events.AsReadOnly();
    }

    /// <summary>单次命中的结算结果（不可变）。</summary>
    /// <param name="Blocked">是否被防御。防御使用削血和 Blockstun，命中使用命中伤害和 Hitstun。</param>
    /// <param name="Damage">解析时为原生命中伤害或削血，扣血后更新为实扣值，事件直接读取。</param>
    /// <param name="StunFrames">硬直帧数（命中硬直或防御硬直）。</param>
    /// <param name="MoveId">攻击招式 ID。</param>
    /// <param name="AttackStartFrame">攻击实例的发动帧（D81；写入被击者的已结算记录）。</param>
    /// <param name="AirHit">被击者在结算前是否处于空中（Airborne / AirHitstun，D93）。</param>
    /// <param name="Launch">本次是否击飞（攻击配置了垂直初速且未被防御）。</param>
    /// <param name="KnockbackX">地面击退的有符号水平速度（世界单位/帧；0 = 不击退）。</param>
    /// <param name="KnockbackFriction">击退摩擦（向 0 衰减）；无击退时为 0。</param>
    /// <param name="LaunchVelocityX">击飞有符号水平初速（远离攻击者）。</param>
    /// <param name="LaunchVelocityY">击飞垂直初速（向上）。</param>
    /// <param name="KnockdownFrames">落地后的倒地帧数（击飞时 ≥ 1）。</param>
    /// <param name="WakeupFrames">倒地后的起身帧数。</param>
    private readonly record struct CombatSettlement(
        bool Blocked,
        int Damage,
        int StunFrames,
        string MoveId,
        int AttackStartFrame,
        uint ContactGroups,
        int ContactEpoch = 0,
        bool UsesContactDivisor = false,
        bool AirHit = false,
        bool Launch = false,
        FixedPoint KnockbackX = default,
        FixedPoint KnockbackFriction = default,
        FixedPoint LaunchVelocityX = default,
        FixedPoint LaunchVelocityY = default,
        int KnockdownFrames = 0,
        int WakeupFrames = 0,
        HitstopPair Hitstop = default,
        GroundHitReaction GroundReaction = GroundHitReaction.Standard,
        FixedPoint? LaunchGravity = null,
        LaunchReactionProfile? LaunchReaction = null,
        bool? FollowupGuardCrouching = null,
        bool NativeCounter = false,
        CounterHitPhase CounterPhase = CounterHitPhase.None,
        int AttackerPower = 0,
        int DefenderPower = 0,
        AttackContactBox? ContactBox = null,
        bool CanAutoAirTech = false,
        bool ForceKnockdown = false,
        int? SourceObjectId = null,
        int AcquisitionContactGroup = 0,
        int? AcquisitionHitDefController = null,
        int? HitPriority = null,
        SourceGuardPayment? SourceGuardPayment = null,
        SourceGroundHitPayment? SourceGroundHitPayment = null);

    /// <summary>
    /// 原版 Clsn3/Clsn2 玩家推挤（阶段 32 可选兼容；仅双方都配置
    /// <see cref="FighterDefinition.OriginalPush"/> 时启用）。
    ///
    /// <para><b>与原版一致的部分</b>：双方候选完成运动与场地钳制后，用当前姿态的尺寸盒
    /// （站/蹲/倒地 = <see cref="FighterDefinition.GroundBodyWidths"/>，空中 =
    /// <see cref="FighterDefinition.AirBodyWidths"/>，高度 = <see cref="OriginalPushDefinition.Height"/>）
    /// 做 X/Y 重叠判定；空中角色因此可以参与推挤，高跳越过对手时因垂直范围不重叠而不推挤。
    /// 只有双方当前 Clsn2（受击框）存在且相互接触时才推挤；推挤量等于 X 重叠宽度，
    /// 等权双方各承担一半，墙角时未被墙限制的一方承担剩余重叠（与原版等 pushfactor 行为一致）。
    /// 推挤对 Hitstop 冻结角色同样生效（原版推挤在碰撞检测阶段、停顿之外执行）。</para>
    ///
    /// <para><b>刻意保留的差异</b>：NewKOF 未导入 weight/pushfactor，按等权处理；X 重叠的
    /// 奇数定点余数给右侧角色（镜像一致）。位置完全相同的平局按 P1 朝向决定左右，
    /// 与 P1 座位绑定但镜像对称。</para>
    /// </summary>
    private void ApplyOriginalPush(BattleState state, Span<FighterCandidate> candidates, FighterState[]? sourceTicks)
    {
        // 原版投技状态关闭 PlayerPush（State 5605 等）；NewKOF 的待决投技同样把双方绑定，
        // 本帧不进行玩家推挤。
        if (state.PendingThrow is not null)
            return;

        FighterDefinition firstDefinition = _roster.Fighter(0);
        FighterDefinition secondDefinition = _roster.Fighter(1);
        // Original State 700/710: PlayerPush = 0 after AnimElemTime(1) until the state exits.
        // Suppressing the push lets the dodge pass through without disabling hurtboxes.
        if (PlayerPushDisabled(state.Fighters[0], firstDefinition) ||
            PlayerPushDisabled(state.Fighters[1], secondDefinition))
            return;

        // Opt-in swept geometry prevents tunnelling without forbidding an entire jump type.
        // Older profiles retain their explicit clearance rule.
        ApplyAirCrossoverLimit(state, candidates, firstDefinition, secondDefinition);

        PushSizeBox first = OriginalPushBox(candidates[0], firstDefinition);
        PushSizeBox second = OriginalPushBox(candidates[1], secondDefinition);

        FixedPoint overlapX = (first.Right < second.Right ? first.Right : second.Right)
            - (first.Left > second.Left ? first.Left : second.Left);
        if (overlapX <= FixedPoint.Zero)
            return;
        FixedPoint overlapY = (first.Top < second.Top ? first.Top : second.Top)
            - (first.Bottom > second.Bottom ? first.Bottom : second.Bottom);
        if (overlapY < FixedPoint.Zero)
            return;

        // Clsn2：双方都必须有受击框且实际接触（原版 !ASF_sizepushonly 的
        // !getter.clsnCheck(c, 2, 2, false) 条件）。
        // Overlay only the neutral program's already-committed result. In
        // particular a present tick with a null neutral means native geometry.
        FighterState Preview(int seat, in FighterCandidate c)
        {
            var start = state.Fighters[seat];
            if (sourceTicks is not null && start.SourceNeutral != sourceTicks[seat].SourceNeutral)
                start = start with { SourceNeutral = sourceTicks[seat].SourceNeutral };
            return OriginalPushPreview(start, c);
        }
        IReadOnlyList<FixedRect> firstHurt = FighterBoxes.GetHurtboxes(
            Preview(0, candidates[0]), firstDefinition, state.Fighters[0].LogicState);
        IReadOnlyList<FixedRect> secondHurt = FighterBoxes.GetHurtboxes(
            Preview(1, candidates[1]), secondDefinition, state.Fighters[1].LogicState);
        if (firstHurt.Count == 0 || secondHurt.Count == 0 ||
            !firstHurt.Any(a => secondHurt.Any(b => a.IntersectsOrTouches(b))))
            return;

        bool firstLeft = candidates[0].PositionX != candidates[1].PositionX
            ? candidates[0].PositionX < candidates[1].PositionX
            : candidates[0].Facing == Facing.Right;
        int lo = firstLeft ? 0 : 1;
        int hi = 1 - lo;
        FixedPoint loX = candidates[lo].PositionX;
        FixedPoint hiX = candidates[hi].PositionX;
        FixedPoint loShare = overlapX / FixedPoint.FromInt(2);
        FixedPoint hiShare = overlapX - loShare; // 奇数原始单位给右侧，镜像一致。

        FixedPoint loFinal = _stage.ClampX(loX - loShare);
        FixedPoint hiFinal = _stage.ClampX(hiX + hiShare);

        // 墙角：一方被场地边界挡住时，未触墙方承担剩余重叠（原版等权 corner redistribution）。
        FixedPoint residual = overlapX - ((loX - loFinal) + (hiFinal - hiX));
        if (residual > FixedPoint.Zero)
        {
            FixedPoint roomLo = loFinal - _stage.MinX;
            FixedPoint roomHi = _stage.MaxX - hiFinal;
            FixedPoint takeLo = residual < roomLo ? residual : roomLo;
            FixedPoint takeHi = residual - takeLo < roomHi ? residual - takeLo : roomHi;
            FixedPoint leftover = residual - takeLo - takeHi;
            if (leftover > FixedPoint.Zero)
            {
                if (roomLo > takeLo)
                    loFinal -= leftover;
                else
                    hiFinal += leftover;
            }
            loFinal = _stage.ClampX(loFinal - takeLo);
            hiFinal = _stage.ClampX(hiFinal + takeHi);
        }

        candidates[lo].PositionX = loFinal;
        candidates[hi].PositionX = hiFinal;
    }

    /// <summary>
    /// KO 倒地：体力归零且仍在地面的角色转为倒地，并在终局演出期间持续保持倒地
    /// （每帧重置倒地计时，倒地/起身都不会在回合结算前提前起身）。
    /// 空中受击保持原轨迹，落地时按攻击配置进入倒地。仅终局演出启用。
    /// </summary>
    private static void ForceKnockoutFall(FighterState[] fighters)
    {
        for (int i = 0; i < fighters.Length; i++)
        {
            FighterState fighter = fighters[i];
            if (fighter.Health != 0 || fighter.PositionY != FixedPoint.Zero)
                continue;
            if (fighter.LogicState is not (FighterLogicState.Hitstun or FighterLogicState.Blockstun
                or FighterLogicState.Standing or FighterLogicState.Crouching
                or FighterLogicState.Landing or FighterLogicState.Knockdown or FighterLogicState.Wakeup))
                continue;
            fighters[i] = fighter with
            {
                LogicState = FighterLogicState.Knockdown,
                MoveId = null,
                PhaseRemainingFrames = 0,
                StunRemainingFrames = 240,
                PositionY = FixedPoint.Zero,
                VelocityX = FixedPoint.Zero,
                VelocityY = FixedPoint.Zero,
                KnockbackFriction = FixedPoint.Zero,
                JumpKind = JumpKind.None,
                HitLaunchGravity = null,
                LaunchReaction = null,
                LandingKnockdownFrames = 0,
                LandingWakeupFrames = 0,
                MoveStartedFrame = -1,
                MoveElapsedFrames = 0,
                HitConfirmFrame = -1,
                BlockConfirmFrame = -1,
            };
        }
    }

    /// <summary>
    /// 终局演出是否已等到「所有动作停止」：没有招式、击飞、受击硬直、速度或残留实体，
    /// 且双方已落地（站立/蹲姿/倒地/起身）。Hitstop 未结束时继续等待。
    /// </summary>
    private static bool RoundOutroActionsStopped(FighterState[] fighters,
        IReadOnlyList<ProjectileState> projectiles)
    {
        if (projectiles.Count > 0)
            return false;
        for (int i = 0; i < fighters.Length; i++)
        {
            FighterState fighter = fighters[i];
            if (fighter.HitstopRemainingFrames > 0 || fighter.IsInMove || fighter.LaunchReaction is not null)
                return false;
            if (fighter.PositionY != FixedPoint.Zero || fighter.VelocityX != FixedPoint.Zero ||
                fighter.VelocityY != FixedPoint.Zero)
                return false;
            if (fighter.LogicState is not (FighterLogicState.Standing or FighterLogicState.Crouching
                or FighterLogicState.Knockdown or FighterLogicState.Wakeup))
                return false;
        }
        return true;
    }

    private static bool PlayerPushDisabled(in FighterState fighter, FighterDefinition definition)
    {
        if (!fighter.IsInMove || fighter.MoveId is not string moveId)
            return false;
        MoveDefinition? move = definition.FindMoveById(moveId);
        return move is not null && move.PlayerPushOffFromFrame >= 0 &&
            fighter.MoveElapsedFrames >= move.PlayerPushOffFromFrame;
    }

    /// <summary>
    /// 低空越身限制（E5）：一名角色在空中、另一名在地面时，若空中角色脚底低于其
    /// <see cref="OriginalPushDefinition.AirCrossoverClearance"/>，则不允许从对手身位的一侧
    /// 穿到另一侧。判定使用「帧开始身体框」与「候选身体框」的扫掠关系，因此高速小影跳
    /// 也无法在离散帧之间漏过。未配置该参数（历史配置）时完全不介入。
    /// </summary>
    private void ApplyAirCrossoverLimit(BattleState state, Span<FighterCandidate> candidates,
        FighterDefinition firstDefinition, FighterDefinition secondDefinition)
    {
        bool firstAir = IsAirborneCandidate(candidates[0]);
        bool secondAir = IsAirborneCandidate(candidates[1]);
        if (firstAir == secondAir)
        {
            if (firstAir)
                return;
            // The candidate has just landed: the flight still traversed
            // this tick's horizontal distance. Keep the swept guard on that
            // final tick, without changing legacy or ground/ground behavior.
            bool firstWasAir = state.Fighters[0].LogicState.IsAirborneLike() ||
                state.Fighters[0].PositionY > FixedPoint.Zero;
            bool secondWasAir = state.Fighters[1].LogicState.IsAirborneLike() ||
                state.Fighters[1].PositionY > FixedPoint.Zero;
            if (firstWasAir == secondWasAir)
                return;
            int landing = firstWasAir ? 0 : 1;
            FighterDefinition landingDefinition = landing == 0 ? firstDefinition : secondDefinition;
            FighterDefinition otherDefinition = landing == 0 ? secondDefinition : firstDefinition;
            if (landingDefinition.OriginalPush?.SweepAirCrossover == true &&
                !state.Fighters[landing].AuthoredAirMotion)
                ApplyGeometryAirCrossover(state, candidates, landing, 1 - landing, landingDefinition, otherDefinition);
            return;
        }

        int air = firstAir ? 0 : 1;
        int ground = 1 - air;
        // Authored attack flight uses the Clsn3/Clsn2 solver below. The locomotion
        // jump clearance must not keep pushing after those real boxes separate.
        if (candidates[air].AuthoredAirMotion)
            return;
        FighterDefinition airDefinition = air == 0 ? firstDefinition : secondDefinition;
        FighterDefinition groundDefinition = ground == 0 ? firstDefinition : secondDefinition;
        if (airDefinition.OriginalPush?.SweepAirCrossover == true)
        {
            ApplyGeometryAirCrossover(state, candidates, air, ground, airDefinition, groundDefinition);
            return;
        }
        if (airDefinition.OriginalPush?.AirCrossoverClearance is not { } clearance ||
            airDefinition.AirBodyWidths is not { } ownWidths ||
            groundDefinition.GroundBodyWidths is not { } opponentWidths)
            return;
        if (candidates[air].PositionY >= clearance &&
            state.Fighters[air].PositionY >= clearance)
            return;

        FixedPoint startX = state.Fighters[air].PositionX;
        FixedPoint newX = candidates[air].PositionX;
        FixedPoint opponentX = candidates[ground].PositionX;
        bool opponentRight = candidates[ground].Facing == Facing.Right;
        FixedPoint opponentLeft = opponentX - (opponentRight ? opponentWidths.Back : opponentWidths.Front);
        FixedPoint opponentRightEdge = opponentX + (opponentRight ? opponentWidths.Front : opponentWidths.Back);

        bool ownRight = candidates[air].Facing == Facing.Right;
        FixedPoint front = ownRight ? ownWidths.Front : ownWidths.Back;
        FixedPoint back = ownRight ? ownWidths.Back : ownWidths.Front;

        // 帧开始已经与对手身体框重叠（贴身起跳）时不强行回拉；交给常规推挤分离。
        bool fromLeft = startX + front <= opponentLeft;
        bool fromRight = startX - back >= opponentRightEdge;
        if (!fromLeft && !fromRight)
            return;

        // 低空撞到对手身位时按原版玩家推挤等权分离：双方各让一半，而不是把
        // 空中角色单方面钉在原地。这样跳跃会真实推动对手 X 轴，同时仍不能越身。
        if (fromLeft && newX + front > opponentLeft)
            PushAirCrossover(candidates, air, ground, newX + front - opponentLeft, pushLeft: true);
        else if (fromRight && newX - back < opponentRightEdge)
            PushAirCrossover(candidates, air, ground, opponentRightEdge - (newX - back), pushLeft: false);
    }

    /// <summary>
    /// 低空越身推挤：<paramref name="overlap"/> 为空中角色越入对手身体框的宽度。
    /// 先按等权各半分配（空中退回原侧、对手被推向另一侧），场地边界钳制后的
    /// 剩余重叠全部由空中角色承担，保证不会从一侧穿到另一侧。
    /// </summary>
    private void PushAirCrossover(Span<FighterCandidate> candidates, int air, int ground,
        FixedPoint overlap, bool pushLeft)
    {
        FixedPoint airShare = overlap / FixedPoint.FromInt(2);
        FixedPoint groundShare = overlap - airShare; // 奇数原始单位给对手，镜像一致。
        FixedPoint airX = candidates[air].PositionX;
        FixedPoint groundX = candidates[ground].PositionX;

        FixedPoint airNew = _stage.ClampX(pushLeft ? airX - airShare : airX + airShare);
        FixedPoint groundNew = _stage.ClampX(pushLeft ? groundX + groundShare : groundX - groundShare);

        // 对手被墙挡住时，剩余重叠全部由空中角色退回。
        FixedPoint appliedGround = pushLeft ? groundNew - groundX : groundX - groundNew;
        FixedPoint residual = groundShare - appliedGround;
        if (residual > FixedPoint.Zero)
            airNew = _stage.ClampX(pushLeft ? airNew - residual : airNew + residual);

        candidates[air].PositionX = airNew;
        candidates[ground].PositionX = groundNew;
    }

    // Ordinary same-side contact continues to use ApplyOriginalPush. A
    // side swap needs an additional sweep because the endpoint can already
    // lie entirely beyond the other body. Use the candidate posture/boxes
    // translated over the actual relative motion of both actors.
    private void ApplyGeometryAirCrossover(BattleState state, Span<FighterCandidate> candidates,
        int air, int ground, FighterDefinition airDefinition, FighterDefinition groundDefinition)
    {
        FixedPoint oldOffset = state.Fighters[air].PositionX - state.Fighters[ground].PositionX;
        FixedPoint newOffset = candidates[air].PositionX - candidates[ground].PositionX;
        bool fromLeft = oldOffset < FixedPoint.Zero && newOffset >= FixedPoint.Zero;
        bool fromRight = oldOffset > FixedPoint.Zero && newOffset <= FixedPoint.Zero;
        if (!fromLeft && !fromRight)
            return;

        var airSize = OriginalPushBox(candidates[air], airDefinition);
        var groundSize = OriginalPushBox(candidates[ground], groundDefinition);
        FixedPoint relativeX = newOffset - oldOffset;
        FixedPoint relativeY = (candidates[air].PositionY - state.Fighters[air].PositionY) -
            (candidates[ground].PositionY - state.Fighters[ground].PositionY);
        FixedPoint enter = FixedPoint.Zero, exit = FixedPoint.One;
        if (!SweepAxis(airSize.Left, airSize.Right, groundSize.Left, groundSize.Right, relativeX, ref enter, ref exit) ||
            !SweepAxis(airSize.Bottom, airSize.Top, groundSize.Bottom, groundSize.Top, relativeY, ref enter, ref exit))
            return;

        var airHurt = FighterBoxes.GetHurtboxes(OriginalPushPreview(state.Fighters[air], candidates[air]),
            airDefinition, state.Fighters[air].LogicState);
        var groundHurt = FighterBoxes.GetHurtboxes(OriginalPushPreview(state.Fighters[ground], candidates[ground]),
            groundDefinition, state.Fighters[ground].LogicState);
        foreach (var a in airHurt)
        foreach (var b in groundHurt)
        {
            FixedPoint contactEnter = enter, contactExit = exit;
            if (!SweepAxis(a.MinX, a.MaxX, b.MinX, b.MaxX, relativeX, ref contactEnter, ref contactExit) ||
                !SweepAxis(a.MinY, a.MaxY, b.MinY, b.MaxY, relativeY, ref contactEnter, ref contactExit))
                continue;

            FixedPoint overlap = fromLeft ? airSize.Right - groundSize.Left : groundSize.Right - airSize.Left;
            if (overlap > FixedPoint.Zero)
                PushAirCrossover(candidates, air, ground, overlap, pushLeft: fromLeft);
            return;
        }
    }

    // Intersection of the existing [enter, exit] interval with the interval
    // where the two one-dimensional extents touch/overlap. End coordinates
    // are transformed into the defender's reference frame; no float math.
    private static bool SweepAxis(FixedPoint aMin, FixedPoint aMax, FixedPoint bMin, FixedPoint bMax,
        FixedPoint relativeMotion, ref FixedPoint enter, ref FixedPoint exit)
    {
        if (relativeMotion == FixedPoint.Zero)
            return aMin <= bMax && bMin <= aMax;

        FixedPoint startMin = aMin - relativeMotion;
        FixedPoint startMax = aMax - relativeMotion;
        FixedPoint t0 = (bMin - startMax) / relativeMotion;
        FixedPoint t1 = (bMax - startMin) / relativeMotion;
        if (t0 > t1)
            (t0, t1) = (t1, t0);
        if (t0 > enter)
            enter = t0;
        if (t1 < exit)
            exit = t1;
        return enter <= exit;
    }

    private static bool IsAirborneCandidate(in FighterCandidate candidate) =>
        candidate.LogicState.IsAirborneLike() || candidate.AuthoredAirMotion || candidate.PositionY > FixedPoint.Zero;

    private readonly record struct PushSizeBox(
        FixedPoint Left, FixedPoint Right, FixedPoint Bottom, FixedPoint Top);

    private static PushSizeBox OriginalPushBox(in FighterCandidate candidate, FighterDefinition definition)
    {
        bool airborne = candidate.LogicState.IsAirborneLike() || candidate.AuthoredAirMotion ||
            candidate.PositionY > FixedPoint.Zero;
        GroundBodyWidths widths = airborne ? definition.AirBodyWidths! : definition.GroundBodyWidths!;
        bool right = candidate.Facing == Facing.Right;
        FixedPoint left = candidate.PositionX - (right ? widths.Back : widths.Front);
        FixedPoint rightEdge = candidate.PositionX + (right ? widths.Front : widths.Back);
        return new PushSizeBox(left, rightEdge, candidate.PositionY,
            candidate.PositionY + definition.OriginalPush!.Height);
    }

    /// <summary>
    /// 由本帧候选构造仅用于 Clsn2 查询的预览状态：只覆盖受击框解析读取的字段，
    /// 其余字段保持帧开始值（本帧结算尚未发生）。
    /// </summary>
    private static FighterState OriginalPushPreview(FighterState start, in FighterCandidate candidate) =>
        start with
        {
            LogicState = candidate.LogicState,
            MoveId = candidate.MoveId,
            PhaseRemainingFrames = candidate.PhaseRemainingFrames,
            Recognition = candidate.Recognition,
            PositionX = candidate.PositionX,
            PositionY = candidate.PositionY,
            VelocityX = candidate.VelocityX,
            VelocityY = candidate.VelocityY,
            Facing = candidate.Facing,
            MoveElapsedFrames = candidate.MoveElapsedFrames,
            CrouchReturnTicks = candidate.CrouchReturnTicks,
            GroundReaction = candidate.GroundReaction,
            HitstopRemainingFrames = candidate.HitstopRemainingFrames,
            StunRemainingFrames = candidate.StunRemainingFrames,
            LaunchReaction = candidate.LaunchReaction,
            AuthoredAirMotion = candidate.AuthoredAirMotion,
            JumpKind = candidate.JumpKind,
        };

    /// <summary>
    /// 双人最小间距统一求解（D71 修订，05 专项补修 P1）。
    ///
    /// <para><b>顺序约束（防地面穿越）</b>：帧开始双方都在地面（非空中，见
    /// <see cref="FighterLogicStateExtensions.IsAirborneLike"/>，D94）时，
    /// 以<b>帧开始相对顺序</b>为约束——地面角色禁止在一个逻辑帧内交换左右；
    /// 完全重叠的初态平局规则保持确定（P1 视为在左）。涉及空中（一方帧开始为
    /// Airborne——合法越身或落地帧）时以<b>候选顺序</b>为准，新地面顺序在落地帧建立；
    /// 空中越身不被本约束禁止；空中状态（Airborne / AirHitstun）<b>完全不参与</b>
    /// 本求解（D94：击飞当帧 Y 可能为 0，因此判定只看逻辑状态，不看高度）。</para>
    ///
    /// <para><b>求解（闭式，同帧双方统一计算，无迭代、无逐帧震荡）</b>：</para>
    /// <list type="number">
    /// <item>候选间距 ≥ 最小间距 → 不推挤；</item>
    /// <item>否则按缺口对称分配（deficit/2；<b>奇数原始单位的余数归 P1</b>——与 D71
    ///       平局规则同源，身份映射下镜像一致）；</item>
    /// <item>钳制到场地边界（D70）；</item>
    /// <item>若钳制后间距仍不足（一方触墙无法承担份额）：<b>剩余量由仍有墙余量的
    ///       一方承担</b>——二次对称分配、触墙方取其可用量、剩余全给未触墙方
    ///       （两侧同时触墙意味着间距已 = 场地宽度 ≥ 最小间距，由 StageDefinition
    ///       构造期校验保证不会发生）。墙角不再残留重叠（旧算法会停在 582/640）。</item>
    /// </list>
    ///
    /// <para>全部运算为 <see cref="FixedPoint"/> 整数算术（deficit/2 对偶数原始值精确、
    /// 奇数原始值向零截断后余数显式归属 P1），无浮点、无 NaN、无静默溢出；
    /// 纯函数——只修改候选副本，不入原快照，Step 失败整体丢弃。</para>
    /// </summary>
    /// <param name="candidates">双方候选（本帧「识别 → 状态机 → 运动」之后）。</param>
    /// <param name="bothGroundAtFrameStart">帧开始双方是否都在地面（决定顺序约束来源）。</param>
    /// <param name="frameStartP1X">帧开始 P1 的 X（顺序约束基准）。</param>
    /// <param name="frameStartP2X">帧开始 P2 的 X（顺序约束基准）。</param>
    /// <param name="frozenThisFrame">本帧各角色是否处于 Hitstop 冻结（D101 固定锚点资格）。</param>
    ///
    /// <para><b>D101（阶段 08 最终补修）</b>：冻结资格优先于对称分摊。两人都不冻结时本求解器
    /// 逐位沿用旧 D73 行为；只有一方冻结时，冻结方坐标固定，缺口全部由未冻结方承担；
    /// 双方都冻结时保持二者已有的合法位置。冻结方位置在冻结分支里就是帧开始位置，
    /// 因此不会因对方移动而滑动，也不会留下非法的另一方坐标。</para>
    private void ApplySeparation(
        Span<FighterCandidate> candidates,
        bool bothGroundAtFrameStart,
        FixedPoint frameStartP1X,
        FixedPoint frameStartP2X,
        bool[] frozenThisFrame)
    {
        // 仅双方候选都非空中时强制（有一方在空中 → 不推挤，允许越身）。
        // D94：空中状态 = Airborne | AirHitstun（击飞当帧 Y 可能为 0，不能靠高度判断）；
        // 阶段 32：脚本空中运动的最后一个 tick 位于 Y=0，仍按逻辑空中处理，不参与地面推挤。
        if (candidates[0].LogicState.IsAirborneLike() || candidates[1].LogicState.IsAirborneLike() ||
            candidates[0].AuthoredAirMotion || candidates[1].AuthoredAirMotion ||
            candidates[0].PositionY > FixedPoint.Zero || candidates[1].PositionY > FixedPoint.Zero ||
            candidates[0].LaunchReaction?.Phase == LaunchReactionPhase.Tech ||
            candidates[1].LaunchReaction?.Phase == LaunchReactionPhase.Tech)
            return;

        FixedPoint p1Cand = candidates[0].PositionX;
        FixedPoint p2Cand = candidates[1].PositionX;

        // 顺序约束（P1-B）：帧开始双方都在地面 → 禁止本帧交换左右；
        // 涉及空中（越身/落地帧）→ 以候选顺序为准（新地面顺序在落地帧建立）。
        bool p1IsLeft = bothGroundAtFrameStart
            ? frameStartP1X <= frameStartP2X
            : p1Cand <= p2Cand;

        int lo = p1IsLeft ? 0 : 1; // 本帧结束时必须在左侧的角色
        int hi = 1 - lo;
        FixedPoint separation = _stage.MinimumFighterSeparation;
        if (_useFighterSeparation)
        {
            GroundBodyWidths left = _roster.Fighter(lo).GroundBodyWidths!;
            GroundBodyWidths right = _roster.Fighter(hi).GroundBodyWidths!;
            separation = (candidates[lo].Facing == Facing.Right ? left.Front : left.Back)
                + (candidates[hi].Facing == Facing.Left ? right.Front : right.Back);
        }
        FixedPoint loCand = candidates[lo].PositionX;
        FixedPoint hiCand = candidates[hi].PositionX;
        FixedPoint gap = hiCand - loCand;

        // ── D101：Hitstop 固定锚点求解（先于对称分摊）──────────────────────
        if (gap >= separation)
            return; // 候选已满足顺序与间距（冻结方本来也没动）。

        bool loFrozen = frozenThisFrame[lo];
        bool hiFrozen = frozenThisFrame[hi];
        if (loFrozen || hiFrozen)
        {
            if (loFrozen && hiFrozen)
                return; // 双方都冻结：帧开始位置本已合法，不做任何推挤。

            // 冻结方坐标固定，缺口全部由未冻结方承担；未冻结方仍受 D70 边界钳制。
            // 若人为注入「冻结方贴墙且已无空间」的非法初态，required 会被钳到边界、
            // 间距仍可能不足——那是约束本身不可同时满足，不编造额外位移；正常可达
            // 状态（上一帧已满足 D70/D73）不会出现这种情况。
            if (loFrozen)
            {
                FixedPoint required = loCand + separation;
                candidates[hi].PositionX = _stage.ClampX(hiCand < required ? required : hiCand);
            }
            else
            {
                FixedPoint required = hiCand - separation;
                candidates[lo].PositionX = _stage.ClampX(loCand > required ? required : loCand);
            }
            return;
        }

        FixedPoint deficit = separation - gap;

        // 第一次分配：对称分摊缺口；奇数原始单位的余数归 P1（身份规则，镜像一致）。
        FixedPoint half = deficit / FixedPoint.FromInt(2); // 向零截断（仅奇数 raw 丢失 1 单位）
        FixedPoint p1Share = deficit - half;
        FixedPoint p2Share = half;
        FixedPoint loShare = lo == 0 ? p1Share : p2Share;
        FixedPoint hiShare = hi == 0 ? p1Share : p2Share;

        FixedPoint loFinal = _stage.ClampX(loCand - loShare);
        FixedPoint hiFinal = _stage.ClampX(hiCand + hiShare);

        // 墙角残差再分配（P1-A）：触墙方无法承担的份额由仍有余量的一方补足。
        FixedPoint newGap = hiFinal - loFinal;
        if (newGap < separation)
        {
            FixedPoint residual = separation - newGap;
            FixedPoint roomLo = loFinal - _stage.MinX;
            FixedPoint roomHi = _stage.MaxX - hiFinal;

            FixedPoint halfResidual = residual / FixedPoint.FromInt(2);
            FixedPoint p1ResidualShare = residual - halfResidual; // 余数归 P1
            FixedPoint p2ResidualShare = halfResidual;
            FixedPoint loResidualShare = lo == 0 ? p1ResidualShare : p2ResidualShare;
            FixedPoint hiResidualShare = hi == 0 ? p1ResidualShare : p2ResidualShare;

            FixedPoint takeLo = loResidualShare < roomLo ? loResidualShare : roomLo;
            FixedPoint takeHi = hiResidualShare < roomHi ? hiResidualShare : roomHi;
            FixedPoint leftover = residual - takeLo - takeHi;
            if (leftover > FixedPoint.Zero)
            {
                // 恰有一侧触墙（两侧同时触墙 ⟹ 间距 = 场地宽度 ≥ 最小间距，不会发生）：
                // 剩余量全给仍有余量的一方。
                if (roomLo > takeLo)
                    loFinal -= leftover;
                else
                    hiFinal += leftover;
            }

            loFinal -= takeLo;
            hiFinal += takeHi;
            loFinal = _stage.ClampX(loFinal);
            hiFinal = _stage.ClampX(hiFinal);
        }

        candidates[lo].PositionX = loFinal;
        candidates[hi].PositionX = hiFinal;
    }

    /// <summary>
    /// 招式状态级免疫（E2）：历史 <see cref="MoveDefinition.InvulnerableFrames"/> 只覆盖
    /// 打击/飞行道具；新 <see cref="MoveDefinition.InvulnerabilityWindows"/> 可覆盖投技。
    /// </summary>
    public static bool IsMoveInvulnerable(FighterDefinition definition, FighterState fighter, HitImmunity kind)
    {
        if (kind != HitImmunity.None && fighter.LaunchReaction is { Profile.Slide: { } slide } landing &&
            (landing.IsInInitialFlight && slide.ProtectsFlight || landing.Phase == LaunchReactionPhase.Lying && slide.ProtectsSlide))
            return true;
        if (kind != HitImmunity.None && fighter.LaunchReaction is { Profile.DiveSlam: not null } slam &&
            (slam.IsInInitialFlight || slam.Phase == LaunchReactionPhase.Impact))
            return true;
        if (!fighter.IsInMove || fighter.MoveId is not { } moveId ||
            definition.FindMoveById(moveId) is not { } move)
            return false;
        int tick = fighter.MoveElapsedFrames;
        if (kind != HitImmunity.None && move.StrikeCapture is { } strike &&
            fighter.HitConfirmFrame >= 0 && fighter.LastContactMoveTick >= strike.FirstHitTick)
            return true;
        if ((kind & HitImmunity.All) != 0 && move.MaxMode?.IsActivationEffectActive(tick) == true)
            return true;
        if ((kind & (HitImmunity.Strike | HitImmunity.Projectile)) != 0 &&
            tick < move.InvulnerableFrames)
            return true;
        foreach (MoveInvulnerabilityWindow window in move.InvulnerabilityWindows)
            if (window.Covers(tick, kind))
                return true;
        return false;
    }
}
