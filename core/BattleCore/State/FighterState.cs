using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.BattleCore.State;

/// <summary>角色朝向。阶段 01 固定，不做自动转身。</summary>
public enum Facing
{
    Right = 1,
    Left = -1,
}

public readonly record struct GroundHitReactionState(GroundHitReaction Kind, bool Crouching, int Tick);

/// <summary>
/// 单名角色的当前数据。
///
/// <para>阶段 04（D57）起，在原有「身份 + 初始数据」之上正式扩展<b>动作状态</b>与
/// <b>识别状态</b>——两者都是权威状态的一部分，随快照携带、可重放：</para>
/// <list type="bullet">
/// <item><see cref="LogicState"/> / <see cref="MoveId"/> / <see cref="PhaseRemainingFrames"/>：
///       角色动作状态机（见 <c>FighterStateMachine</c>），全部在整数逻辑帧上推进。</item>
/// <item><see cref="Recognition"/>：该角色输入的指令识别快照
///       （<see cref="RecognitionState"/>，不可变，含方向历史/蓄力挂起/结果缓冲/消费标记）。</item>
/// </list>
///
/// <para>阶段 05A（D63）起，坐标升级为 <b>Q16.16 定点数</b>（<see cref="FixedPoint"/>）：
/// <see cref="PositionX"/> / <see cref="PositionY"/> 是唯一权威表示（世界单位，
/// Y 轴向上、地面为 0）。旧整数坐标语义由 <see cref="PositionXUnits"/> /
/// <see cref="PositionYUnits"/>（向零截断的只读视图）与「int → FixedPoint 隐式转换 = 世界单位」
/// 共同保留——旧调用点 <c>PositionX: -120</c> 语义不变（-120 单位，不是原始定点值）。</para>
///
/// <para>阶段 05B（D68/D69）起，新增空中运动字段：<see cref="VelocityX"/> /
/// <see cref="VelocityY"/>（世界单位/帧，空中积分，落地归零）、<see cref="JumpKind"/>
/// （小跳/大跳，随快照携带供只读显示）、<see cref="UpHeldLastFrame"/>（上一逻辑帧解析后的
/// 「上」电平——起跳边沿判定的事实来源，防自动连跳 B5）。</para>
///
/// <para>仍然不包含：碰撞、受击。</para>
///
/// <para><b>不可变快照契约不退化</b>：本类型仍是 readonly record struct；新字段全部指向
/// 不可变对象或标量，旧快照不会被新一帧修改。<see cref="RecognitionState"/> 重写了
/// 结构化相等，因此跨实例的确定性比较仍然成立。</para>
/// </summary>
public readonly record struct FighterState(
    int Id,
    int MaxHealth,
    int Health,
    FixedPoint PositionX,
    FixedPoint PositionY,
    Facing Facing,
    FighterLogicState LogicState = FighterLogicState.Standing,
    string? MoveId = null,
    int PhaseRemainingFrames = 0,
    RecognitionState? Recognition = null,
    FixedPoint VelocityX = default,
    FixedPoint VelocityY = default,
    JumpKind JumpKind = Combat.JumpKind.None,
    bool UpHeldLastFrame = false,
    int StunRemainingFrames = 0,
    int MoveStartedFrame = -1,
    int LastHitAttackStartFrame = -1,
    ComboState? ComboRecord = null,
    int HitConfirmFrame = -1,
    int BlockConfirmFrame = -1,
    FixedPoint KnockbackFriction = default,
    int LandingKnockdownFrames = 0,
    int LandingWakeupFrames = 0,
    int MoveElapsedFrames = 0,
    int HitstopRemainingFrames = 0,
    int LastThrowStartFrame = -1,
    int ProjectileSpawnMask = 0,
    uint LastHitContactGroups = 0,
    DamageScriptState DamageScript = default,
    FixedPoint? HitLaunchGravity = null,
    int LogicStateTicks = 0,
    LaunchReactionState? LaunchReaction = null,
    FixedPoint GuardWalkMomentum = default,
    int ProjectileGuardRecoveryRemaining = 0,
    int CrouchReturnTicks = 0,
    GroundHitReactionState GroundReaction = default,
    bool? GroundGuardCrouching = null,
    int? LastContactMoveTick = null,
    ReversalConfirmation? ReversedStrike = null,
    bool AuthoredAirMotion = false,
    HitDefPayloadState? HitDefPayloads = null,
    bool AirAttackUsed = false,
    int Power = 0,
    MovementInputState? MovementInput = null,
    int MovementTicks = 0,
    bool JumpHyper = false,
    int MaxModeRemainingFrames = 0,
    FixedPoint? ProjectileFormationOriginX = null,
    int RecoveryProtectionRemainingFrames = 0,
    bool Var9Latch = false,
    int LastReceivedHitDefId = 0)
{
    /// <summary>Original Terry constants: power gauge maximum 3000 (three 1000-point bars).</summary>
    public const int MaxPower = 3000;

    /// <summary>MAX 计时上限（与 <see cref="Combat.MaxModeDefinition.MaxDurationFrames"/> 一致）。</summary>
    public const int MaxModeMaximumFrames = 3600;

    /// <summary>MAX 模式是否处于发动状态（原版 <c>var(40) &gt; 0</c>）。</summary>
    public bool MaxModeActive => MaxModeRemainingFrames > 0;

    public int LightGroundReactionTick => GroundReaction.Kind == GroundHitReaction.Light ? GroundReaction.Tick : 0;
    public static FighterState Create(int id, int maxHealth, int positionX, Facing facing) =>
        new(id, maxHealth, maxHealth, positionX, 0, facing);

    /// <summary>旧整数坐标只读视图（X，向零截断）：1 单位 = 1 旧整数坐标单位。</summary>
    public int PositionXUnits => PositionX.ToIntTruncated();

    /// <summary>旧整数坐标只读视图（Y，向零截断）。</summary>
    public int PositionYUnits => PositionY.ToIntTruncated();

    /// <summary>该角色的指令识别快照；null（旧构造路径）视为未观察的初始状态。</summary>
    public RecognitionState RecognitionState => Recognition ?? RecognitionState.Empty;

    /// <summary>相对方向边沿记录；null（旧构造路径）视为尚未观察任何方向。</summary>
    public MovementInputState Movement => MovementInput ?? MovementInputState.Initial;

    /// <summary>Last completed input for this voluntary action's natural return to control, independent of the ordinary input clock.</summary>
    public RecoveryBufferedInput? RecoveryInput { get; init; }

    public HitRecoveryState RecoveryAfterHit { get; init; }

    /// <summary>Last Blockstun shake snapshot (hs just reached 0, stun not yet decremented); opt-in GuardCancel window.</summary>
    public bool BlockShakeBoundary { get; init; }

    /// <summary>Meter sampled by a shake cancel before the first block reward becomes eligible.</summary>
    public int? BlockShakeEntryPower { get; init; }

    public ReflectionHelperState? ReflectionHelper { get; init; }
    public PendingReturnDamage? PendingReturn { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StrikeSequenceState? StrikeSequence { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SequenceReaction? SequenceReaction { get; init; }

    internal bool InputFollowUpLatched { get; init; }
    internal FixedPoint FollowUpCarryX { get; init; }
    internal int FollowUpCarryTicks { get; init; }
    internal FixedPoint FollowUpCarryRetention { get; init; }

    public bool IsInAirTech => RecoveryAfterHit.AutomaticAirTechTicks > 0 ||
        LaunchReaction?.Phase == LaunchReactionPhase.AirTech;

    /// <summary>Relative horizontal intent from a completed 268/248, carried only until this jump leaves PreJump.</summary>
    public int? PreJumpBufferedHorizontal { get; init; }

    /// <summary>奔跑/急退状态内已完成的逻辑帧数（进入帧为 0；其余状态必须为 0）。</summary>
    public int MovementTicks { get; init; } = MovementTicks;

    /// <summary>
    /// 本次起跳是否由下方向预输入或奔跑衔接触发（影跳资格）。
    /// 只在 PreJump 期间为 true；起跳帧据此选择小影跳/大影跳。
    /// </summary>
    public bool JumpHyper { get; init; } = JumpHyper;

    /// <summary>
    /// 该角色作为<b>被击方</b>的连段记录（阶段 07B，D90）；null（旧构造路径）视为无连段。
    /// </summary>
    public ComboState Combo => ComboRecord ?? ComboState.None;

    /// <summary>
    /// <b>动作有效经过帧数</b>（阶段 08A，D96）：当前攻击实例自发动起，<b>实际推进过</b>的
    /// 动作帧数（发动当帧 = 0）。它是取消窗口（D91）与表现层「第几帧」显示的唯一时间基准。
    ///
    /// <para>与全局逻辑帧的关系：无 Hitstop 时它恒等于 <c>Frame − MoveStartedFrame</c>；
    /// 有 Hitstop 时冻结帧不推进它——因此<b>停顿不会让取消窗口提前过期</b>。
    /// 非动作状态必须为 0。</para>
    /// </summary>
    public int MoveElapsedFrames { get; init; } = MoveElapsedFrames;

    /// <summary>
    /// <b>命中停顿剩余帧数</b>（阶段 08A，D96）：&gt; 0 表示该角色本帧被冻结——
    /// 动作阶段、硬直计时、击退衰减、空中积分、取消窗口全部停摆，仅<b>输入识别</b>照常推进
    /// （缓冲不丢失）。每冻结一帧 −1，归零后的下一帧恢复正常推进。
    /// 停顿由接触结算分别写入；旧近身攻击配置为双方使用相同值。
    /// </summary>
    public int HitstopRemainingFrames { get; init; } = HitstopRemainingFrames;

    /// <summary>
    /// 最近一次<b>抓取到该角色</b>的投技实例发动帧（阶段 08B，D97）：与
    /// <see cref="LastHitAttackStartFrame"/> 同构，用于「同一投技实例对同一目标只结算一次」。
    /// -1 = 尚未被投技抓取过；单调记录，随快照携带。
    /// </summary>
    public int LastThrowStartFrame { get; init; } = LastThrowStartFrame;

    /// <summary>
    /// 本攻击实例已经生成过哪些飞行道具（阶段 08D，D99）：位掩码，第 n 位 = 招式的第 n 条
    /// <c>ProjectileDefinition</c>。命中停顿会冻结动作时间，若只按「经过帧」判定就会在同一帧
    /// 反复生成，因此用掩码把「这次发动已经发过」变成显式事实。换招/中断时清零。
    /// </summary>
    public int ProjectileSpawnMask { get; init; } = ProjectileSpawnMask;

    /// <summary>是否处于招式阶段（Startup/Active/Recovery）或空中攻击。</summary>
    public bool IsInMove =>
        LogicState is FighterLogicState.Startup
            or FighterLogicState.Active
            or FighterLogicState.Recovery
            or FighterLogicState.AirAttack;

    /// <summary>
    /// <b>逻辑空中资格</b>（原版 StateType = A）：空中/空中受击/空中防御状态，或招式内的
    /// 脚本空中运动（<see cref="AuthoredAirMotion"/>，阶段 32）。
    ///
    /// <para>脚本空中运动的最后一个 tick 可以恰好位于地面坐标 Y=0 而仍保持空中资格与下落速度
    /// （原版 1210 的 F57），落地动作由脚本在下一个 tick 显式转换。<b>几何高度不能替代本判定</b>：
    /// 需要逻辑空中资格的调用点（身体宽度、受击/防御反应、投技资格、地面推挤排除等）一律读取
    /// 本属性；只有真正需要几何高度的计算才读 <see cref="PositionY"/>。</para>
    /// </summary>
    public bool IsAirborne => LogicState.IsAirborneLike() ||
        (LogicState == FighterLogicState.BackDash && PositionY > FixedPoint.Zero) ||
        (IsInMove && (PositionY > FixedPoint.Zero || AuthoredAirMotion));

    /// <summary>校验基础不变式。用于尽早暴露非法初态，而不是让错误无声传播。</summary>
    public void Validate()
    {
        if ((!IsInMove && (InputFollowUpLatched || FollowUpCarryTicks != 0)) ||
            FollowUpCarryTicks < 0 || (FollowUpCarryTicks == 0 && FollowUpCarryX != FixedPoint.Zero))
            throw new InvalidOperationException("Invalid move-local follow-up snapshot.");
        if (LogicStateTicks < 0)
            throw new InvalidOperationException($"角色 {Id} 的状态时间不能为负。");
        if (MovementTicks < 0)
            throw new InvalidOperationException($"角色 {Id} 的移动状态时间不能为负。");
        if (MovementTicks != 0 && LogicState is not (FighterLogicState.Running or FighterLogicState.BackDash))
            throw new InvalidOperationException(
                $"角色 {Id} 处于 {LogicState} 但携带移动状态时间 {MovementTicks}（必须为 0）。");
        if (JumpHyper && LogicState != FighterLogicState.PreJump)
            throw new InvalidOperationException(
                $"角色 {Id} 处于 {LogicState} 但携带影跳预备标记（只允许 PreJump）。");
        if (PreJumpBufferedHorizontal is < -1 or > 1 ||
            (PreJumpBufferedHorizontal.HasValue && LogicState != FighterLogicState.PreJump))
            throw new InvalidOperationException("Buffered jump direction belongs to PreJump only.");
        if (CrouchReturnTicks < -1 ||
            (CrouchReturnTicks < 0 && LogicState != FighterLogicState.Crouching) ||
            (CrouchReturnTicks > 0 && LogicState != FighterLogicState.Standing) ||
            (GroundReaction != default && (GroundReaction.Tick <= 0 || GroundReaction.Kind == GroundHitReaction.Standard ||
                !Enum.IsDefined(GroundReaction.Kind) || LogicState != FighterLogicState.Hitstun)))
            throw new InvalidOperationException($"角色 {Id} 的地面过渡时钟非法。");
        if (ProjectileGuardRecoveryRemaining < 0 ||
            (ProjectileGuardRecoveryRemaining != 0 && LogicState is not (FighterLogicState.Standing or FighterLogicState.Crouching)))
            throw new InvalidOperationException($"角色 {Id} 的防御恢复快照非法。");
        if (GroundGuardCrouching.HasValue && LogicState != FighterLogicState.Blockstun &&
            ProjectileGuardRecoveryRemaining == 0)
            throw new InvalidOperationException($"角色 {Id} 的地面防御姿态快照非法。");
        FixedPoint walkLimit = FixedPoint.FromInt(MovementDefinition.MaxWalkSpeedPerFrameUnits);
        if (GuardWalkMomentum != FixedPoint.Zero &&
            (LogicState != FighterLogicState.Standing || GuardWalkMomentum < -walkLimit || GuardWalkMomentum > walkLimit))
            throw new InvalidOperationException($"角色 {Id} 的防御起始惯性快照非法。");
        if (Id < 0)
            throw new InvalidOperationException($"角色 Id 不能为负：{Id}。");
        if (MaxHealth <= 0)
            throw new InvalidOperationException($"角色 {Id} 的 MaxHealth 必须为正：{MaxHealth}。");
        if (Health < 0 || Health > MaxHealth)
            throw new InvalidOperationException($"角色 {Id} 的 Health 越界：{Health}/{MaxHealth}。");
        if (Power < 0 || Power > MaxPower)
            throw new InvalidOperationException($"角色 {Id} 的 Power 越界：{Power}/{MaxPower}。");
        if (MaxModeRemainingFrames < 0 || MaxModeRemainingFrames > MaxModeMaximumFrames)
            throw new InvalidOperationException(
                $"角色 {Id} 的 MAX 计时越界：{MaxModeRemainingFrames}/{MaxModeMaximumFrames}。");
        int payloadMoveTick = MoveElapsedFrames;
        if (HitDefPayloads is { } payloads && (!IsInMove || payloads.MoveId != MoveId ||
            payloads.AttackStartFrame != MoveStartedFrame || payloads.Payloads.Any(p => p.ExecutedTick > payloadMoveTick)))
            throw new InvalidOperationException("Retained HitDef does not belong to the current move instance.");
        if (!DamageScript.IsValid(IsInMove))
            throw new InvalidOperationException($"角色 {Id} 的动态伤害快照非法：{DamageScript}。");

        // 合法枚举检查（D62）：未定义的 FighterLogicState 无论其他字段是什么都拒绝——
        // 否则 (FighterLogicState)999 + 空 MoveId + 0 帧会被误认为正常待机。
        // Enum.IsDefined 以枚举定义本身为唯一事实来源，不会与状态机维护出两份清单。
        if (!Enum.IsDefined(LogicState))
            throw new InvalidOperationException(
                $"角色 {Id} 携带未定义的角色逻辑状态：{LogicState}（{(int)LogicState}）。");

        // 跳跃类型完整枚举检查（05 专项补修 P2，与 D62 同一模式）：
        // 未定义的 JumpKind（如 (JumpKind)999）此前能借「Airborne + Y>0 + 999 ≠ None」
        // 通过校验进入权威快照。None 合法但只能用于地面（下方分支强制）。
        if (!Enum.IsDefined(JumpKind))
            throw new InvalidOperationException(
                $"角色 {Id} 携带未定义的跳跃类型：{JumpKind}（{(int)JumpKind}）。");

        // 动作状态不变式（D57）：阶段剩余帧数不允许为负；动作期间必须带 MoveId 且
        // 剩余 ≥ 1（阶段切换在归零的同一帧完成，不产生 0 帧的中间状态）；
        // 待机状态必须无 MoveId 且剩余为 0。
        if (PhaseRemainingFrames < 0)
            throw new InvalidOperationException(
                $"角色 {Id} 的阶段剩余帧数不能为负：{PhaseRemainingFrames}。");

        if (IsInMove)
        {
            if (string.IsNullOrEmpty(MoveId))
                throw new InvalidOperationException(
                    $"角色 {Id} 处于 {LogicState} 但没有 MoveId。");
            if (PhaseRemainingFrames < 1)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于 {LogicState} 但阶段剩余帧数为 {PhaseRemainingFrames}（必须 ≥ 1）。");
        }
        else
        {
            if (MoveId is not null)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于待机状态 {LogicState} 但携带招式 {MoveId}。");

            // PreJump 是唯一携带非零剩余帧的非动作状态（预备窗口倒计时，D67）；
            // 其余待机/空中状态剩余必须为 0。
            if (LogicState != FighterLogicState.PreJump && PhaseRemainingFrames != 0)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于待机状态 {LogicState} 但阶段剩余帧数为 {PhaseRemainingFrames}（必须为 0）。");
        }

        // 空中 / 地面几何与速度不变式（阶段 05B D68/D69；阶段 07C D92/D93 扩展）：
        // - Airborne：必须在空中（Y > 0）且携带跳跃类型（顶点垂直速度可为 0）；
        // - AirHitstun：<b>击飞当帧 Y 仍为 0</b>（位置由下一帧的空中积分推进），
        //   因此允许 Y == 0 但垂直速度不得为 0；不携带跳跃类型（击飞不是跳跃）；
        // - 招式内的脚本空中运动（阶段 32）：逻辑空中资格由 AuthoredAirMotion 表达，
        //   高度与垂直速度由脚本给定，最后一个 tick 可以恰好 Y == 0；
        // - 地面状态一律 Y == 0、VelocityY == 0；除受击/防御硬直的击退外速度必须为零。
        // 新增枚举值不能绕过校验：Enum.IsDefined 通过后仍按状态逐项检查（D62 的延伸）。
        // 脚本空中运动（阶段 32）：招式内的空中资格由 AuthoredAirMotion 表达，与几何高度解耦——
        // 原版脚本允许最后一个空中 tick 恰好位于 Y=0（仍为 StateType=A、仍保留下落速度），
        // 下一个 tick 才由脚本转换到落地动作；负高度仍然非法。
        if (AuthoredAirMotion && !(IsInMove || LogicState is FighterLogicState.Airborne or FighterLogicState.AirBlockstun))
            throw new InvalidOperationException($"角色 {Id} 的脚本空中运动标记与当前状态不匹配。");
        if (AuthoredAirMotion && PositionY < FixedPoint.Zero)
            throw new InvalidOperationException($"角色 {Id} 的脚本空中运动高度为负：{PositionY}。");
        if (LogicState is FighterLogicState.Airborne or FighterLogicState.AirHitstun
            or FighterLogicState.AirBlockstun or FighterLogicState.AirAttack)
        {
            if (LogicState is FighterLogicState.Airborne or FighterLogicState.AirBlockstun
                or FighterLogicState.AirAttack)
            {
                if (PositionY <= FixedPoint.Zero)
                    throw new InvalidOperationException(
                        $"角色 {Id} 处于空中但高度为 {PositionY}（空中状态必须 Y > 0；触地在同一帧内完成修正）。");
                if (JumpKind == Combat.JumpKind.None && !AuthoredAirMotion)
                    throw new InvalidOperationException($"角色 {Id} 处于空中但没有跳跃类型。");
            }
            else
            {
                bool groundSlamAir = LaunchReaction is
                {
                    Profile.GroundSlam: not null,
                    Phase: LaunchReactionPhase.Lift or LaunchReactionPhase.Rise
                        or LaunchReactionPhase.Fall or LaunchReactionPhase.Bounce,
                };
                bool airCombo231Air = LaunchReaction is
                    { Profile.AirCombo: true, Phase: LaunchReactionPhase.AirCombo231 };
                if (PositionY < FixedPoint.Zero && !groundSlamAir && !airCombo231Air)
                    throw new InvalidOperationException(
                        $"角色 {Id} 处于空中受击但高度为负：{PositionY}。");
                // Y=0 且垂直速度为 0 是「地面受击误入空中受击」的唯一特征（D93），继续拒绝；
                // 仍在下降（vy < 0）表示击飞已到达地面坐标（含脚本空中运动的最后一个 tick 被
                // 判定为空中目标），由下一帧的空中积分立即落地。
                if (PositionY == FixedPoint.Zero && VelocityY == FixedPoint.Zero &&
                    LaunchReaction is not { GroundCrossed: true } && !airCombo231Air)
                    throw new InvalidOperationException(
                        $"角色 {Id} 处于空中受击且高度为 0，但垂直速度为 0" +
                        "（击飞首帧之后必须由空中积分抬升；地面受击不应进入该状态）。");
                if (JumpKind != Combat.JumpKind.None)
                    throw new InvalidOperationException(
                        $"角色 {Id} 处于空中受击但携带跳跃类型 {JumpKind}（击飞不是跳跃，必须为 None）。");
            }

            if (KnockbackFriction != FixedPoint.Zero)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于空中状态 {LogicState} 但携带地面击退摩擦 {KnockbackFriction}。");
        }
        else if (LogicState == FighterLogicState.Thrown)
        {
            // Capture is a scripted bind: no velocity, no jump kind, and the height is
            // owned by the authoritative throw timeline (0..300 above ground).
            if (PositionY < FixedPoint.Zero)
                throw new InvalidOperationException($"角色 {Id} 被投技绑定的高度为负：{PositionY}。");
            if (VelocityX != FixedPoint.Zero || VelocityY != FixedPoint.Zero)
                throw new InvalidOperationException($"角色 {Id} 被投技绑定时携带速度（必须为 0）。");
            if (JumpKind != Combat.JumpKind.None)
                throw new InvalidOperationException($"角色 {Id} 被投技绑定时携带跳跃类型（必须为 None）。");
            if (KnockbackFriction != FixedPoint.Zero)
                throw new InvalidOperationException($"角色 {Id} 被投技绑定时携带击退摩擦（必须为 0）。");
        }
        else if (IsInMove && AuthoredAirMotion)
        {
            // 脚本空中运动期间垂直速度由脚本给定（顶点可为 0、下落为负），高度不得为负；
            // 只禁止跳跃类型与地面摩擦——它们与脚本轨迹互斥。
            if (JumpKind != Combat.JumpKind.None || KnockbackFriction != FixedPoint.Zero)
                throw new InvalidOperationException($"角色 {Id} 的招式空中运动携带跳跃或地面摩擦。");
        }
        else if (LogicState == FighterLogicState.BackDash)
        {
            // 急退（原版 State 105）：前若干帧贴地（Y=0、无速度），随后按机身物理上升与下落；
            // 不携带跳跃类型、硬直与地面击退摩擦。Y 为 0 且速度非零只允许起跳前的地面帧。
            if (PositionY < FixedPoint.Zero)
                throw new InvalidOperationException($"角色 {Id} 的急退高度为负：{PositionY}。");
            if (JumpKind != Combat.JumpKind.None)
                throw new InvalidOperationException($"角色 {Id} 的急退携带跳跃类型（必须为 None）。");
            if (KnockbackFriction != FixedPoint.Zero)
                throw new InvalidOperationException($"角色 {Id} 的急退携带地面击退摩擦（必须为 0）。");
            if (PositionY == FixedPoint.Zero && (VelocityX != FixedPoint.Zero || VelocityY != FixedPoint.Zero))
            {
                // 只有起跳前的贴地帧可以没有速度；起跳后的 Y=0 会在同帧被落地处理。
                if (VelocityY > FixedPoint.Zero)
                    throw new InvalidOperationException($"角色 {Id} 的急退在贴地帧携带向上速度。");
            }
        }
        else
        {
            if (PositionY != FixedPoint.Zero)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于地面状态 {LogicState} 但高度为 {PositionY}（必须为 0）。");
            if (VelocityY != FixedPoint.Zero)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于地面状态 {LogicState} 但携带垂直速度 {VelocityY}（必须为 0）。");
            if (JumpKind != Combat.JumpKind.None)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于地面状态 {LogicState} 但携带跳跃类型 {JumpKind}。");
            if (LogicState == FighterLogicState.PreJump && PhaseRemainingFrames < 1)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于起跳预备但剩余帧数为 {PhaseRemainingFrames}（必须 ≥ 1）。");

            // 地面击退（阶段 07C，D92）：只有受击/防御硬直可以携带水平速度，
            // 且速度与摩擦必须同时存在或同时为 0（避免「有速度但永不衰减」的非法组合）。
            bool carriesKnockback = LogicState is FighterLogicState.Hitstun or FighterLogicState.Blockstun;
            if (carriesKnockback)
            {
                if ((VelocityX == FixedPoint.Zero) != (KnockbackFriction == FixedPoint.Zero))
                    throw new InvalidOperationException(
                        $"角色 {Id} 处于 {LogicState}，击退速度 {VelocityX} 与摩擦 {KnockbackFriction} " +
                        "必须同时为零或同时非零。");
            }
            else
            {
                if (VelocityX != FixedPoint.Zero && LaunchReaction?.Phase != LaunchReactionPhase.Tech &&
                    LaunchReaction?.Phase != LaunchReactionPhase.AirCombo232 &&
                    LaunchReaction is not { Phase: LaunchReactionPhase.Lying, Profile.Slide: not null } &&
                    LaunchReaction is not
                    {
                        Profile.GroundSlam: not null,
                        Phase: LaunchReactionPhase.LyingImpact or LaunchReactionPhase.Lying,
                    })
                    throw new InvalidOperationException(
                        $"角色 {Id} 处于地面状态 {LogicState} 但携带水平速度 {VelocityX}（必须为 0）。");
                if (KnockbackFriction != FixedPoint.Zero)
                    throw new InvalidOperationException(
                        $"角色 {Id} 处于地面状态 {LogicState} 但携带击退摩擦 {KnockbackFriction}（必须为 0）。");
            }
        }

        // 硬直计数（阶段 06B D78 / 阶段 07C D93）：受击、防御、倒地、起身携带 ≥ 1 的剩余帧；
        // AirHitstun 与其余状态不得携带（空中受击持续到落地，没有独立计时）。
        if (LogicState is FighterLogicState.Hitstun or FighterLogicState.Blockstun or FighterLogicState.AirBlockstun
            or FighterLogicState.Knockdown or FighterLogicState.Wakeup or FighterLogicState.Landing
            or FighterLogicState.RunStop or FighterLogicState.BackDashLanding)
        {
            if (StunRemainingFrames < 1)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于 {LogicState} 但硬直剩余帧数为 {StunRemainingFrames}（必须 ≥ 1）。");
        }
        else if (StunRemainingFrames != 0)
        {
            throw new InvalidOperationException(
                $"角色 {Id} 处于 {LogicState} 但携带硬直剩余帧数 {StunRemainingFrames}（必须为 0）。");
        }

        if (!RecoveryAfterHit.IsValidFor(this))
            throw new InvalidOperationException("Invalid player hit-recovery snapshot.");
        if (RecoveryProtectionRemainingFrames is < 0 or > 600)
            throw new InvalidOperationException("Recovery protection counter must be within 0..600.");
        if (LastReceivedHitDefId < 0)
            throw new InvalidOperationException(
                $"角色 {Id} 的最近受击 HitDef ID 不能为负：{LastReceivedHitDefId}。");
        if (HitLaunchGravity is { } hitGravity && (LogicState != FighterLogicState.AirHitstun ||
            hitGravity <= FixedPoint.Zero || hitGravity > FixedPoint.FromInt(MovementDefinition.MaxGravityUnits)))
            throw new InvalidOperationException($"角色 {Id} 的受击重力 {HitLaunchGravity} 与当前状态不符。");
        if (LaunchReaction is { } reaction && (reaction.Profile is null || !Enum.IsDefined(reaction.Phase) ||
            reaction.LogicState != LogicState || reaction.Ticks < 0 ||
            !reaction.HasValidOwner(Id) ||
            reaction.AirElapsedTicks < 0 || reaction.TechInputTicks < 0 || reaction.TechInputTicks > (reaction.Profile.GroundTech?.InputBufferFrames ?? 0) ||
            reaction.Phase == LaunchReactionPhase.Tech && reaction.Profile.GroundTech is null ||
            reaction.Phase == LaunchReactionPhase.AirTech && (reaction.Profile.AirTech is null ||
                reaction.Ticks > reaction.Profile.AirTech.DurationFrames || HitLaunchGravity is null) ||
            (!reaction.Profile.AirCombo &&
                (reaction.Phase == LaunchReactionPhase.Shake) != (reaction.Ticks == 0)) ||
            HitLaunchGravity is null && reaction.Phase is (LaunchReactionPhase.Shake or LaunchReactionPhase.Lift or
                LaunchReactionPhase.Rise or LaunchReactionPhase.Fall) ||
            reaction.GroundCrossed && (
                (PositionY != FixedPoint.Zero &&
                 !(reaction.Profile.GroundSlam is not null && reaction.Phase == LaunchReactionPhase.Bounce)) ||
                VelocityY >= FixedPoint.Zero ||
                reaction.Phase is not (LaunchReactionPhase.Fall or LaunchReactionPhase.Rise or LaunchReactionPhase.Bounce))))
            throw new InvalidOperationException($"角色 {Id} 的击飞恢复快照与当前状态不符。");

        if (LaunchReaction is { } slamReaction && slamReaction.Profile.GroundSlam is { } slam)
        {
            LaunchReactionProfile profile = slamReaction.Profile;
            int ticks = slamReaction.Ticks;
            if (slamReaction.Phase is not (LaunchReactionPhase.Shake or LaunchReactionPhase.Lift
                or LaunchReactionPhase.Rise or LaunchReactionPhase.Fall or LaunchReactionPhase.Impact
                or LaunchReactionPhase.Bounce or LaunchReactionPhase.LyingImpact
                or LaunchReactionPhase.Lying or LaunchReactionPhase.Wakeup))
                throw new InvalidOperationException($"角色 {Id} 的地面砸地反应阶段非法：{slamReaction.Phase}。");
            if (slamReaction.GroundCrossed && slamReaction.Phase != LaunchReactionPhase.Bounce)
                throw new InvalidOperationException(
                    $"角色 {Id} 的地面砸地仅弹地阶段可携带 GroundCrossed，收到阶段 {slamReaction.Phase}。");

            bool valid = true;
            switch (slamReaction.Phase)
            {
                case LaunchReactionPhase.Shake:
                    valid = ticks == 0 && PositionY >= FixedPoint.Zero && VelocityY < FixedPoint.Zero &&
                        HitLaunchGravity is not null;
                    break;
                case LaunchReactionPhase.Lift:
                    // Lift comes from Shake by PositionY' = PositionY + vy with unchanged vy,
                    // so the original Shake height was PositionY - VelocityY >= 0.
                    valid = ticks == 1 && VelocityY < FixedPoint.Zero && HitLaunchGravity is not null &&
                        PositionY - VelocityY >= FixedPoint.Zero &&
                        LandingKnockdownFrames == 0 && LandingWakeupFrames == 0;
                    break;
                case LaunchReactionPhase.Rise:
                    valid = HitLaunchGravity is { } riseGravity &&
                        IsReachableGroundSlamRise(PositionY, VelocityY, ticks, riseGravity, profile, slam) &&
                        LandingKnockdownFrames == 0 && LandingWakeupFrames == 0;
                    break;
                case LaunchReactionPhase.Fall:
                    valid = HitLaunchGravity is { } fallGravity &&
                        IsReachableGroundSlamFall(PositionY, VelocityY, ticks, fallGravity, profile, slam) &&
                        LandingKnockdownFrames == 0 && LandingWakeupFrames == 0;
                    break;
                case LaunchReactionPhase.Impact:
                    valid = ticks >= 1 && ticks <= profile.ImpactFrames &&
                        PositionY == FixedPoint.Zero && VelocityY == FixedPoint.Zero &&
                        VelocityX == FixedPoint.Zero && HitLaunchGravity is null &&
                        LandingKnockdownFrames == 0 && LandingWakeupFrames == 0 &&
                        StunRemainingFrames == profile.ImpactFrames - ticks + 1;
                    break;
                case LaunchReactionPhase.Bounce:
                    // Impact -> Bounce enters tick 1 at rest horizontally; later bounce
                    // snapshots carry ImpactHorizontalVelocity, never a re-injected speed.
                    valid = IsExactGroundSlamBounce(slam, profile, ticks) &&
                        LandingKnockdownFrames == 0 && LandingWakeupFrames == 0 &&
                        (ticks == 1 ? VelocityX == FixedPoint.Zero
                                    : VelocityX == slamReaction.ImpactHorizontalVelocity);
                    break;
                case LaunchReactionPhase.LyingImpact:
                    valid = ticks >= 1 && ticks <= profile.LieImpactFrames &&
                        PositionY == FixedPoint.Zero && VelocityY == FixedPoint.Zero &&
                        HitLaunchGravity is null &&
                        LandingKnockdownFrames == 0 && LandingWakeupFrames == 0 &&
                        slamReaction.ImpactHorizontalVelocity == FixedPoint.Zero &&
                        StunRemainingFrames == profile.LieDownFrames - ticks + 1;
                    break;
                case LaunchReactionPhase.Lying:
                {
                    int lyingTicks = profile.LieDownFrames - profile.LieImpactFrames;
                    valid = ticks >= 1 && ticks <= lyingTicks &&
                        PositionY == FixedPoint.Zero && VelocityY == FixedPoint.Zero &&
                        HitLaunchGravity is null && StunRemainingFrames == lyingTicks - ticks + 1 &&
                        LandingKnockdownFrames == 0 && LandingWakeupFrames == 0 &&
                        slamReaction.ImpactHorizontalVelocity == FixedPoint.Zero;
                    break;
                }
                case LaunchReactionPhase.Wakeup:
                    valid = ticks >= 1 && ticks <= profile.WakeupFrames &&
                        PositionY == FixedPoint.Zero && VelocityY == FixedPoint.Zero &&
                        VelocityX == FixedPoint.Zero && HitLaunchGravity is null &&
                        LandingKnockdownFrames == 0 && LandingWakeupFrames == 0 &&
                        slamReaction.ImpactHorizontalVelocity == FixedPoint.Zero &&
                        StunRemainingFrames == profile.WakeupFrames - ticks + 1;
                    break;
            }
            if (!valid)
                throw new InvalidOperationException(
                    $"角色 {Id} 的地面砸地快照与离散运动方程不一致：阶段={slamReaction.Phase}，" +
                    $"ticks={ticks}，y={PositionY}，vy={VelocityY}，crossed={slamReaction.GroundCrossed}。");
        }

        if (BlockShakeBoundary && LogicState != FighterLogicState.Blockstun)
            throw new InvalidOperationException($"角色 {Id} 的非防御硬直状态携带了 BlockShakeBoundary。");
        if (BlockShakeEntryPower is { } entryPower &&
            (LogicState != FighterLogicState.Blockstun || !BlockShakeBoundary && HitstopRemainingFrames == 0 ||
                entryPower is < 0 or > MaxPower))
            throw new InvalidOperationException($"角色 {Id} 的 BlockShakeEntryPower 不在合法防御震动快照内。");
        if (LaunchReaction is { } airComboReaction &&
            ScriptedLaunchLanding.IsAirComboPhase(airComboReaction.Phase) != airComboReaction.Profile.AirCombo)
            throw new InvalidOperationException($"角色 {Id} 的 AirCombo 阶段与 profile 标记不一致。");
        if (LaunchReaction is { Profile.AirCombo: true } airCombo && !ScriptedLaunchLanding.IsExactAirComboSnapshot(this, airCombo))
            throw new InvalidOperationException(
                $"角色 {Id} 的 231/232/5120 受击快照与离散运动方程不一致：阶段={airCombo.Phase}，ticks={airCombo.Ticks}。");

        // 落地计划（阶段 07C，D93）：AirHitstun 携带「倒地/起身帧数」计划；
        // 落地后倒地帧数转为 StunRemaining，起身帧数继续携带到倒地结束。
        if (LogicState is FighterLogicState.AirHitstun or FighterLogicState.Knockdown)
        {
            if (LandingKnockdownFrames < 0 || LandingWakeupFrames < 0)
                throw new InvalidOperationException(
                    $"角色 {Id} 的落地计划帧数不能为负：({LandingKnockdownFrames}, {LandingWakeupFrames})。");

            // 空中受击允许「无倒地计划」（被非击飞攻击打中空中目标 → 落地直接站起，D93）；
            // 击飞攻击的「落地必倒地」由 AttackDefinition 构造期保证。
            if (LogicState == FighterLogicState.Knockdown && LandingKnockdownFrames != 0)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于倒地但重复携带倒地计划 {LandingKnockdownFrames}（必须为 0）。");
        }
        else if (LandingKnockdownFrames != 0 || LandingWakeupFrames != 0)
        {
            throw new InvalidOperationException(
                $"角色 {Id} 处于 {LogicState} 但携带落地计划 " +
                $"({LandingKnockdownFrames}, {LandingWakeupFrames})（必须为 0）。");
        }

        // 动作有效时间与停顿（阶段 08A，D96）：
        // - 动作经过帧数只在动作状态存在（发动当帧 = 0，逐帧 +1，非动作必须为 0）；
        // - 停顿剩余帧数在所有状态下都必须落在 [0, MaxHitstopFrames]。
        if (MoveElapsedFrames < 0)
            throw new InvalidOperationException(
                $"角色 {Id} 的动作经过帧数为负：{MoveElapsedFrames}。");
        if (!IsInMove && MoveElapsedFrames != 0)
            throw new InvalidOperationException(
                $"角色 {Id} 处于非动作状态 {LogicState} 但携带动作经过帧数 {MoveElapsedFrames}（必须为 0）。");
        if (ProjectileSpawnMask < 0)
            throw new InvalidOperationException(
                $"角色 {Id} 的投掷物生成掩码非法：{ProjectileSpawnMask}（必须 ≥ 0）。");
        if (!IsInMove && ProjectileSpawnMask != 0)
            throw new InvalidOperationException(
                $"角色 {Id} 处于非动作状态 {LogicState} 但携带投掷物生成掩码 {ProjectileSpawnMask}（必须为 0）。");

        if (LastThrowStartFrame < -1)
            throw new InvalidOperationException(
                $"角色 {Id} 的被投实例记录非法：LastThrowStartFrame={LastThrowStartFrame}（必须 ≥ -1）。");
        if (HitstopRemainingFrames < 0 || HitstopRemainingFrames > Combat.AttackDefinition.MaxHitstopFrames)
            throw new InvalidOperationException(
                $"角色 {Id} 的命中停顿剩余帧数越界：{HitstopRemainingFrames}" +
                $"（允许 0..{Combat.AttackDefinition.MaxHitstopFrames}）。");

        // 攻击实例身份（阶段 06C，D81）：动作期间必须携带发动帧（≥ 0），
        // 非动作状态必须为 -1——「发动帧 + 攻击者 ID」构成攻击实例唯一标识，
        // 供重复命中抑制与事件流使用。被击记录无不变式（单调记录，随快照携带）。
        if (IsInMove)
        {
            if (MoveStartedFrame < 0)
                throw new InvalidOperationException(
                    $"角色 {Id} 处于 {LogicState} 但缺少攻击发动帧（MoveStartedFrame={MoveStartedFrame}）。");
        }
        else if (MoveStartedFrame != -1)
        {
            throw new InvalidOperationException(
                $"角色 {Id} 处于非动作状态 {LogicState} 但携带攻击发动帧 {MoveStartedFrame}（必须为 -1）。");
        }

        if (AirAttackUsed && !IsAirborne)
            throw new InvalidOperationException(
                $"角色 {Id} 在地面状态 {LogicState} 携带空中攻击已使用标记。");

        // 连段记录（阶段 07B，D90）：无连段必须 AttackerId=-1；有连段时攻击者必须是 0/1 且不是自己。
        Combo.Validate(Id);

        // 命中/防御确认帧（阶段 07B，D91）：只在招式期间存在，且必须属于<b>当前</b>攻击实例
        // （换招/中断/回待机后必须清空——否则旧实例的确认会解锁新招式的取消）。
        if (HitConfirmFrame < -1)
            throw new InvalidOperationException(
                $"角色 {Id} 的命中确认帧非法：{HitConfirmFrame}（必须 ≥ -1）。");
        if (BlockConfirmFrame < -1)
            throw new InvalidOperationException(
                $"角色 {Id} 的防御确认帧非法：{BlockConfirmFrame}（必须 ≥ -1）。");
        if (LastContactMoveTick is { } contactTick &&
            (!IsInMove || contactTick < 0 || contactTick > MoveElapsedFrames ||
             HitConfirmFrame < 0 && BlockConfirmFrame < 0))
            throw new InvalidOperationException($"角色 {Id} 的接触动作 tick {contactTick} 与当前攻击实例不符。");
        if (ReversedStrike is { } reversal && (!IsInMove || reversal.Frame < MoveStartedFrame ||
            reversal.MoveTick < 0 || reversal.MoveTick > MoveElapsedFrames || reversal.Group is < 0 or > 31))
            throw new InvalidOperationException($"角色 {Id} 的被反制记录与当前攻击实例不符。");

        if (IsInMove)
        {
            if (HitConfirmFrame >= 0 && HitConfirmFrame < MoveStartedFrame)
                throw new InvalidOperationException(
                    $"角色 {Id} 的命中确认帧 {HitConfirmFrame} 早于当前攻击实例的发动帧 {MoveStartedFrame}。");
            if (BlockConfirmFrame >= 0 && BlockConfirmFrame < MoveStartedFrame)
                throw new InvalidOperationException(
                    $"角色 {Id} 的防御确认帧 {BlockConfirmFrame} 早于当前攻击实例的发动帧 {MoveStartedFrame}。");
        }
        else if (HitConfirmFrame != -1 || BlockConfirmFrame != -1)
        {
            throw new InvalidOperationException(
                $"角色 {Id} 处于非动作状态 {LogicState} 但携带命中/防御确认帧 " +
                $"({HitConfirmFrame}/{BlockConfirmFrame})（必须为 -1）。");
        }
    }
    private bool IsExactGroundSlamBounce(LaunchGroundSlam slam, LaunchReactionProfile profile, int ticks)
    {
        try
        {
            (FixedPoint y, FixedPoint vy, int limit) = slam.BounceAtTick(ticks,
                profile.BounceVerticalVelocity, profile.BounceGravity);
            return ticks >= 1 && ticks <= limit && PositionY == y && VelocityY == vy &&
                HitLaunchGravity is null && LaunchReaction is { GroundCrossed: var crossed } &&
                crossed == (ticks == limit);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsReachableGroundSlamRise(FixedPoint y, FixedPoint vy, int ticks,
        FixedPoint gravity, LaunchReactionProfile profile, LaunchGroundSlam slam)
    {
        if (ticks < 1 || ticks > profile.RiseFrames || vy >= FixedPoint.Zero)
            return false;
        FixedPoint currentY = y, currentVy = vy;
        for (int t = ticks; t >= 2; t--)
        {
            FixedPoint previousY = currentY - currentVy;
            FixedPoint previousVy = currentVy + gravity;
            if (previousY <= LaunchGroundSlam.TransitionDepth || previousVy >= FixedPoint.Zero)
                return false;
            currentY = previousY;
            currentVy = previousVy;
        }
        // Tick 1 came from Lift only when Lift's height had not crossed TransitionDepth.
        FixedPoint liftVy = currentVy + gravity * profile.TransitionGravitySteps;
        FixedPoint liftY = currentY - currentVy;
        return liftVy < FixedPoint.Zero && liftY > LaunchGroundSlam.TransitionDepth &&
            liftY - liftVy >= FixedPoint.Zero;
    }

    private static bool IsReachableGroundSlamFall(FixedPoint y, FixedPoint vy, int ticks,
        FixedPoint gravity, LaunchReactionProfile profile, LaunchGroundSlam slam)
    {
        if (ticks < 1 || vy >= FixedPoint.Zero)
            return false;
        FixedPoint currentY = y, currentVy = vy;
        for (int t = ticks; t >= 2; t--)
        {
            FixedPoint previousY = currentY - currentVy;
            FixedPoint previousVy = currentVy + gravity;
            if (previousY <= LaunchGroundSlam.ImpactDepth || previousVy >= FixedPoint.Zero)
                return false;
            currentY = previousY;
            currentVy = previousVy;
        }

        FixedPoint transitionVy = gravity * profile.TransitionGravitySteps;
        FixedPoint fromLiftY = currentY - currentVy;
        FixedPoint fromLiftVy = currentVy + transitionVy;
        if (fromLiftVy < FixedPoint.Zero && fromLiftY <= LaunchGroundSlam.TransitionDepth &&
            fromLiftY - fromLiftVy >= FixedPoint.Zero)
            return true;

        // Otherwise tick 1 came from a Rise tick that timed out or crossed TransitionDepth.
        FixedPoint riseY = currentY - currentVy;
        FixedPoint riseVy = currentVy + transitionVy;
        for (int riseTick = 1; riseTick <= profile.RiseFrames; riseTick++)
        {
            if ((riseTick == profile.RiseFrames || riseY <= LaunchGroundSlam.TransitionDepth) &&
                IsReachableGroundSlamRise(riseY, riseVy, riseTick, gravity, profile, slam))
                return true;
        }
        return false;
    }

}

/// <summary>A disabled strike group and its confirmation on the effective clock of the owning move.</summary>
public readonly record struct ReversalConfirmation(int Frame, int MoveTick, int Group);
