using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// 一帧内单名角色的动作推进结果（不可变）。
/// </summary>
/// <param name="State">新的角色逻辑状态。</param>
/// <param name="MoveId">进行中的招式（待机为 null）。</param>
/// <param name="PhaseRemainingFrames">当前阶段剩余帧数（待机为 0；动作/预备跳期间恒 ≥ 1）。</param>
/// <param name="Recognition">应用了消费标记后的识别状态（纯函数结果）。</param>
/// <param name="ConsumedMatch">本帧被消费的识别结果（无消费为 null；诊断/测试用）。</param>
/// <param name="Launch">起跳参数（D68）：仅 PreJump 归零同帧起跳时非 null，
/// 由运动阶段据此开始空中积分；其余帧为 null。</param>
public readonly record struct FighterActionTick(
    FighterLogicState State,
    string? MoveId,
    int PhaseRemainingFrames,
    RecognitionState Recognition,
    CommandMatch? ConsumedMatch,
    JumpLaunch? Launch = null,
    int StunRemainingFrames = 0,
    int MoveStartedFrame = -1,
    int MoveElapsedFrames = 0,
    int CrouchReturnTicks = 0,
    bool DeferredCrouch = false,
    int PowerCost = 0,
    int MovementTicks = 0,
    bool JumpHyper = false,
    int? BufferedJumpHorizontal = null);

/// <summary>
/// 角色<b>动作状态机</b>（阶段 04/05B）：集中、显式、纯函数的状态转换。
///
/// <para>
/// <b>每帧推进顺序（<see cref="Tick"/>，整数逻辑帧）：</b></para>
/// <list type="number">
/// <item><b>动作阶段推进</b>：若处于 Startup/Active/Recovery，剩余帧数 −1；
///       归零时按招式数据切换到下一阶段（Startup → Active → Recovery）；
///       Recovery 结束回到待机——<b>同帧</b>即可进行待机更新、起跳与消费（B5）。</item>
/// <item><b>起跳预备推进（D67，05B）</b>：PreJump 剩余 −1；归零同帧起跳——
///       按当帧输入锁定跳跃类型（末帧「上」仍按住 → 大跳，否则小跳，D68）与
///       水平初速度（前/后/中立），进入 Airborne 并由 <see cref="FighterActionTick.Launch"/>
///       携带初始速度。PreJump 期间不消费指令、不做待机更新（不可取消）。</item>
/// <item><b>待机更新（B9）</b>：仅待机状态下——①「上」按下边沿
///       （<paramref name="upHeldLastFrame"/> 为上一帧电平，B5 防自动连跳）→ 进入
///       PreJump（站立/蹲下皆可起跳，SOCD 上优先由解析层保证）；
///       ② 否则按当帧解析输入切换 Standing ↔ Crouching。
///       动作期间<b>不</b>被蹲下或起跳覆盖。</item>
/// <item><b>指令消费（D60）</b>：按缓冲顺序（识别帧升序，每帧至多一条胜者）取
///       第一条未消费的有效结果；若其 CommandId 映射到招式、且招式允许从当前
///       待机状态发动 → 消费并进入 Startup；否则该结果<b>保留在缓冲中</b>到有效期
///       结束（失败不消费、不破坏其他结果）。每帧至多消费一条、发动一个动作。
///       Airborne / PreJump 不消费（本阶段无空中招式；缓冲保留到有效期，
///       落地后的第一个地面帧恢复消费——D69 明确语义并测试固定）。</item>
/// </list>
///
/// <para>
/// <b>不允许的状态跳转</b>：转换边唯一（待机 ↔ 蹲；待机 → PreJump → Airborne →
/// 落地 → 待机；待机 → Startup → Active → Recovery → 待机）。落地边在运动阶段
/// （D69）——Tick 对 Airborne 原样保持，由 <c>BattleSimulation</c> 的积分触地后置为待机。
/// 非法输入（未配置的 MoveId 等）立即抛出而非静默修正。所有输入均为不可变数据，
/// 同初态同输入必得同结果。</para>
/// </summary>
public static class FighterStateMachine
{
    /// <summary>
    /// 推进一帧动作状态。不修改任何传入对象；返回新的状态与识别快照。
    /// </summary>
    /// <param name="state">帧开始时的角色逻辑状态。</param>
    /// <param name="moveId">帧开始时进行中的招式（待机为 null）。</param>
    /// <param name="phaseRemainingFrames">帧开始时当前阶段剩余帧数（待机为 0）。</param>
    /// <param name="resolvedInput">本帧按当帧朝向解析后的相对输入（SOCD 已处理）。</param>
    /// <param name="recognition">本帧识别推进<b>之后</b>的识别状态（含本帧新识别结果）。</param>
    /// <param name="definition">该角色的配置（指令表 + 招式表 + 运动数据）。</param>
    /// <param name="frame">本逻辑帧号（诊断与异常信息用）。</param>
    /// <param name="upHeldLastFrame">上一逻辑帧解析后的「上」电平（D67 起跳边沿判定；
    /// 默认 false——首次观察时「按住上」即视为新按下）。</param>
    /// <param name="stunRemainingFrames">帧开始时的硬直剩余帧数（Hitstun/Blockstun 状态使用，
    /// 其他状态为 0；阶段 06B，D78）。</param>
    /// <param name="moveStartedFrame">帧开始时的攻击发动帧（动作实例身份，阶段 06C，D81；
    /// 非动作状态为 -1。动作阶段间携带，消费同帧赋值为当帧号）。</param>
    /// <param name="hitConfirmFrame">本攻击实例最近一次有效命中的帧（阶段 07B，D91；-1 = 尚未命中）。</param>
    /// <param name="blockConfirmFrame">本攻击实例最近一次被防御的帧（阶段 07B，D91；-1 = 尚未被防御）。</param>
    /// <param name="landingWakeupFrames">倒地结束后要进入的起身帧数（阶段 07C，D93；0 = 直接站起）。</param>
    /// <param name="moveElapsedFrames">当前攻击实例的<b>动作有效经过帧数</b>（阶段 08A，D96）：
    /// 由调用方按「上一帧值 + 1」给出（发动/取消当帧为 0）。取消窗口用它而不是
    /// <c>frame − moveStartedFrame</c>，这样 Hitstop 不会让窗口提前过期。</param>
    /// <param name="opponentDistance">本逻辑帧开始时双方的水平中心距。</param>
    public static FighterActionTick Tick(
        FighterLogicState state,
        string? moveId,
        int phaseRemainingFrames,
        RelativeInput resolvedInput,
        RecognitionState recognition,
        FighterDefinition definition,
        int frame,
        bool upHeldLastFrame = false,
        int stunRemainingFrames = 0,
        int moveStartedFrame = -1,
        int hitConfirmFrame = -1,
        int blockConfirmFrame = -1,
        int landingWakeupFrames = 0,
        int moveElapsedFrames = 0,
        FixedPoint opponentDistance = default,
        FixedPoint opponentBodyDistance = default,
        int crouchReturnTicks = 0,
        bool crouchingHitReaction = false,
        bool opponentGroundedNonHitstun = true,
        int? lastContactMoveTick = null,
        ReversalConfirmation? reversed = null,
        int activeProjectiles = 0,
        Facing facing = Facing.Right,
        bool airAttackUsed = false,
        int power = 0,
        int logicStateTicks = 0,
        int movementTicks = 0,
        MovementInputState? movementInput = null,
        bool jumpHyper = false,
        int maxModeRemainingFrames = 0,
        RecoveryBufferedInput? pendingRecoveryInput = null,
        int? bufferedJumpHorizontal = null,
        int? actionBufferFrames = null,
        bool horizontalConflict = false, bool useLiveMovementDirection = false)
    {
        ArgumentNullException.ThrowIfNull(recognition);
        ArgumentNullException.ThrowIfNull(definition);

        // 入口合法性校验（D62）：直接调用 Tick 也必须拒绝未定义状态——
        // 不允许未知枚举被当作待机「修正」，也不依赖 BattleState 构造代为校验。
        // Enum.IsDefined 以枚举定义本身为唯一事实来源（与 FighterState.Validate 一致）。
        if (!Enum.IsDefined(state))
        {
            throw new InvalidOperationException(
                $"帧 {frame}：未定义的角色逻辑状态 {state}（{(int)state}）不能推进。");
        }

        FighterActionTick? TryUpCharge()
        {
            // Authored down-family charge > up+button is checked before neutral jump,
            // matching CMD's ctrl/State 40 branch. Unconfigured fighters are unchanged.
            if (!definition.HasUpReleaseCharge)
                return null;
            foreach (var result in CommandCandidates(recognition, definition))
            {
                if (result.Consumed || result.Match.RecognizedFrame != frame ||
                    definition.FindCommandById(result.Match.CommandId) is not { ChargeDownDiagonals: true } charge ||
                    charge.DirectionSequence[^1] != CommandDirection.Up)
                    continue;
                var move = EligibleGroundMove(definition, result.Match.CommandId, MoveAllowedStates.Standing,
                    duringRun: false, activeProjectiles, power, maxModeRemainingFrames, opponentDistance,
                    opponentBodyDistance, out _);
                if (move is not null)
                    return StartMove(move, recognition.WithStartedMoveInputConsumed(frame), result.Match, frame);
            }
            return null;
        }

        bool returnToCrouch = false;
        bool deferCrouch = false;
        bool running = false;
        bool runStopping = false;
        int runStopRemaining = 0;
        bool runStopBlocking = false;
        // 1) 动作阶段推进。
        if (IsInMove(state))
        {
            if (moveId is null)
                throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 处于 {state} 但没有 MoveId（状态损坏）。");
            MoveDefinition move = definition.FindMoveById(moveId)
                ?? throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 携带了未配置的招式 {moveId}。");

            // 取消判定（阶段 07B，D91）：必须在<b>阶段推进之前</b>用帧开始状态判定——
            // 否则「Recovery 首帧」会被推进成「剩余帧减一」，窗口语义随实现漂移。
            // 取消窗口用<b>动作有效经过帧数</b>（D96）：Hitstop 冻结帧不推进它，
            // 因此停顿期间窗口不会悄悄过期（无 Hitstop 时它恒等于 frame − moveStartedFrame）。
            FighterActionTick? cancel = move.AirMotion?.InFlight(moveElapsedFrames - 1) == true ? null : TryCancel(
                state, move, definition, ref recognition, resolvedInput, frame,
                moveStartedFrame, moveElapsedFrames, hitConfirmFrame, blockConfirmFrame,
                opponentDistance, opponentBodyDistance, opponentGroundedNonHitstun, lastContactMoveTick, reversed,
                activeProjectiles, power, maxModeRemainingFrames);
            if (cancel is FighterActionTick cancelled)
                return cancelled;

            // 接触确认优先；显式配置时，挥空也能在动作帧到达收招后开启同一个独立末段。
            // 后续的命中、格挡和距离仍由正常碰撞判定，不继承或伪造首段接触。
            if (move.ContactTransition is { } transition &&
                transition.IsReady(moveElapsedFrames, hitConfirmFrame >= 0, blockConfirmFrame >= 0))
            {
                MoveDefinition followUp = definition.FindMoveById(transition.TargetMoveId)
                    ?? throw new InvalidOperationException(
                        $"帧 {frame}：角色 {definition.FighterId} 的接触分支目标 " +
                        $"{transition.TargetMoveId} 未配置。");
                return StartFollowUp(followUp, recognition, frame);
            }

            bool earlyControl = move.ControlReturnsAt is { } unlock && moveElapsedFrames >= unlock &&
                (resolvedInput.Up || resolvedInput.Down || resolvedInput.Forward || resolvedInput.Back ||
                    recognition.CandidatesThisStep.Any(r => !r.Consumed && r.Match.RecognizedFrame == frame &&
                        r.Match.CommandId != move.CommandId));
            int remaining = earlyControl ? 0 : phaseRemainingFrames - 1;
            if (remaining > 0)
                return new FighterActionTick(state, moveId, remaining, recognition, ConsumedMatch: null,
                    MoveStartedFrame: moveStartedFrame, MoveElapsedFrames: moveElapsedFrames);

            switch (state)
            {
                case FighterLogicState.Startup:
                    return new FighterActionTick(FighterLogicState.Active, moveId,
                        move.ActiveFrames, recognition, ConsumedMatch: null,
                        MoveStartedFrame: moveStartedFrame, MoveElapsedFrames: moveElapsedFrames);
                case FighterLogicState.Active when move.RecoveryFrames == 0:
                    goto case FighterLogicState.Recovery; // original timeline ended on its final active tick
                case FighterLogicState.Active:
                    return new FighterActionTick(FighterLogicState.Recovery, moveId,
                        move.RecoveryFrames, recognition, ConsumedMatch: null,
                        MoveStartedFrame: moveStartedFrame, MoveElapsedFrames: moveElapsedFrames);
                case FighterLogicState.Recovery:
                    // 收招完成 → 回到待机；同帧继续走待机更新、起跳与消费（B5）。
                    bool walkRequested = !resolvedInput.Down && resolvedInput.Forward != resolvedInput.Back;
                    returnToCrouch = move.ReturnsToCrouch && !(move.WalkOnCrouchRecovery && walkRequested);
                    deferCrouch = move.DeferCrouchOnNaturalExit && resolvedInput.Down;
                    break;
            }
        }
        else if (state == FighterLogicState.PreJump)
        {
            if (TryUpCharge() is { } chargedInPreJump)
                return chargedInPreJump;
            // 2) 起跳预备推进（D67）：剩余 −1，归零同帧起跳（D68）。
            //    跳跃类型与水平方向都按「本帧」（预备窗口末帧）的输入锁定——
            //    不预知未来输入，也不回溯修改已提交状态。
            int remaining = phaseRemainingFrames - 1;
            if (remaining > 0)
                return new FighterActionTick(FighterLogicState.PreJump, null, remaining,
                    recognition, ConsumedMatch: null, JumpHyper: jumpHyper,
                    BufferedJumpHorizontal: bufferedJumpHorizontal);

            bool hyper = jumpHyper && definition.Movement.AdvancedMovement is not null;
            JumpKind kind = resolvedInput.Up
                ? (hyper ? JumpKind.SuperJump : JumpKind.HighJump)
                : (hyper ? JumpKind.HyperHop : JumpKind.ShortHop);
            int forwardSign = facing == Facing.Right ? 1 : -1;
            bool forward = resolvedInput.Forward;
            bool back = resolvedInput.Back;
            // 玩家兼容（E0-11）：快速 268/248 常在起跳帧前已松开水平键。
            // 仅在当前没有水平输入时，回退到窗口内最后一次前/后按下边沿；
            // 窗口为 0（原版研究配置）时保持只读当前方向。
            if (bufferedJumpHorizontal is null && !forward && !back && !horizontalConflict &&
                definition.Movement.AdvancedMovement is { JumpDirectionBufferFrames: > 0 } jumpBuffer &&
                movementInput is { } movementHistory)
            {
                int window = jumpBuffer.JumpDirectionBufferFrames;
                if (hyper)
                {
                    // Pick the latest genuine horizontal edge in or just
                    // before the pre-jump, at or after the down prefix. Release
                    // on the launch tick must not erase the previous level.
                    // Earlier opposite taps are not simultaneous intent.
                    int entryFrame = frame - definition.Movement.PreJumpFrames;
                    int f = movementHistory.ForwardPressFrame;
                    int b = movementHistory.BackPressFrame;
                    int latest = Math.Max(f, b);
                    if (latest >= 0 && latest >= movementHistory.DownPressFrame &&
                        entryFrame - latest <= window && f != b)
                    {
                        forward = f > b;
                        back = b > f;
                    }
                }
                else if (!movementHistory.ForwardHeld && !movementHistory.BackHeld)
                {
                    // Preserve the existing ordinary jump window.
                    int entryFrame = frame - definition.Movement.PreJumpFrames - 1;
                    bool recentForward = movementHistory.ForwardPressFrame >= 0 &&
                        entryFrame - movementHistory.ForwardPressFrame <= window;
                    bool recentBack = movementHistory.BackPressFrame >= 0 &&
                        entryFrame - movementHistory.BackPressFrame <= window;
                    if (recentForward != recentBack)
                    {
                        forward = recentForward;
                        back = recentBack;
                    }
                }
            }
            int horizontalIntent = useLiveMovementDirection && !hyper && horizontalConflict ? 0
                : useLiveMovementDirection && !hyper && forward != back ? (forward ? 1 : -1)
                : bufferedJumpHorizontal ?? (forward == back ? 0 : forward ? 1 : -1);
            FixedPoint horizontal = horizontalIntent * forwardSign * definition.Movement.HorizontalJumpSpeed;
            if (hyper)
                horizontal *= definition.Movement.AdvancedMovement!.HyperJumpHorizontalMultiplier;
            FixedPoint vertical = kind is JumpKind.ShortHop or JumpKind.HyperHop
                ? definition.Movement.ShortHopInitialVelocity
                : definition.Movement.HighJumpInitialVelocity;

            return new FighterActionTick(FighterLogicState.Airborne, null, 0,
                recognition, ConsumedMatch: null,
                Launch: new JumpLaunch(kind, horizontal, vertical));
        }
        else if (state == FighterLogicState.Running)
        {
            AdvancedMovementDefinition advanced = definition.Movement.AdvancedMovement
                ?? throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 处于 Running 但未配置奔跑参数。");
            // 原版 State 100：按住上立即转 State 40；奔跑衔接的跳跃为影跳。
            if (resolvedInput.Up)
            {
                return new FighterActionTick(FighterLogicState.PreJump, null,
                    definition.Movement.PreJumpFrames, recognition.WithActualJumpEntry(frame), ConsumedMatch: null, JumpHyper: true);
            }
            // 原版 time >= 14 且不再按住前方向 → State 101。State -1 在状态控制器之后执行，
            // 因此停止同帧仍允许原版攻击取消：先尝试指令，无指令才回 RunStop。
            if (movementTicks >= advanced.RunMinimumFrames && !resolvedInput.Forward)
            {
                runStopping = true;
                runStopRemaining = advanced.RunStopFrames;
            }
            else
            {
                running = true;
            }
        }
        else if (state == FighterLogicState.RunStop)
        {
            AdvancedMovementDefinition advanced = definition.Movement.AdvancedMovement
                ?? throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 处于 RunStop 但未配置奔跑参数。");
            if (stunRemainingFrames < 1)
                throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 处于 RunStop 但剩余帧数为 " +
                    $"{stunRemainingFrames}（状态损坏）。");
            runStopRemaining = stunRemainingFrames - 1;
            runStopBlocking = runStopRemaining > 0;
            _ = advanced;
        }
        else if (state == FighterLogicState.BackDash)
        {
            _ = definition.Movement.AdvancedMovement
                ?? throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 处于 BackDash 但未配置急退参数。");
            // 急退期间不可行动/防御/取消；位移、落地与剩余时间由运动阶段推进。
            return new FighterActionTick(state, null, 0, recognition, ConsumedMatch: null);
        }
        else if (state == FighterLogicState.BackDashLanding)
        {
            if (stunRemainingFrames < 1)
                throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 处于 BackDashLanding 但剩余帧数为 " +
                    $"{stunRemainingFrames}（状态损坏）。");
            int remaining = stunRemainingFrames - 1;
            if (remaining > 0)
            {
                return new FighterActionTick(state, null, 0, recognition, ConsumedMatch: null,
                    StunRemainingFrames: remaining);
            }
        }
        else if (state == FighterLogicState.AirBlockstun)
        {
            if (stunRemainingFrames < 1) throw new InvalidOperationException("Invalid air blockstun timer.");
            int remaining = stunRemainingFrames - 1;
            return new FighterActionTick(remaining > 0 ? state : FighterLogicState.Airborne,
                null, 0, recognition, ConsumedMatch: null, StunRemainingFrames: remaining);
        }
        else if (state == FighterLogicState.AirAttack)
        {
            if (moveId is null)
                throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 处于 AirAttack 但没有 MoveId（状态损坏）。");
            MoveDefinition airMove = definition.FindMoveById(moveId)
                ?? throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 携带了未配置的空中招式 {moveId}。");
            // Reuse existing native cancel rules for source flight; do not turn a
            // ground command into an aerial cancel or import any source CMD graph.
            if (airMove.SourceProgram?.UsesAirPhysics == true &&
                TryCancel(AirCancelPhase(airMove,moveElapsedFrames), airMove, definition, ref recognition,
                    resolvedInput,frame,moveStartedFrame,moveElapsedFrames,hitConfirmFrame,blockConfirmFrame,
                    opponentDistance,opponentBodyDistance,opponentGroundedNonHitstun,lastContactMoveTick,
                    reversed,activeProjectiles,power,maxModeRemainingFrames,airborneOnly:true) is { } airCancel)
                return airCancel with { State=FighterLogicState.AirAttack,PhaseRemainingFrames=1 };
            // 原版空中普通技持续到落地：阶段推进只累计经过帧，供攻击窗与表现层读取。
            return new FighterActionTick(FighterLogicState.AirAttack, moveId, 1, recognition,
                ConsumedMatch: null, MoveStartedFrame: moveStartedFrame, MoveElapsedFrames: moveElapsedFrames);
        }
        else if (state == FighterLogicState.Landing)
        {
            if (stunRemainingFrames < 1)
                throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 处于 Landing 但剩余帧数为 " +
                    $"{stunRemainingFrames}（状态损坏）。");
            int remaining = stunRemainingFrames - 1;
            if (remaining > 0)
                return new FighterActionTick(FighterLogicState.Landing, null, 0, recognition,
                    ConsumedMatch: null, StunRemainingFrames: remaining);
            // 归零：继续执行待机更新与消费（与硬直恢复同语义）。
        }
        else if (state is FighterLogicState.Airborne or FighterLogicState.AirHitstun)
        {
            if (state == FighterLogicState.Airborne && !airAttackUsed)
            {
                foreach (BufferedResult result in CommandCandidates(recognition, definition))
                {
                    if (result.Consumed)
                        continue;
                    foreach (MoveDefinition move in definition.FindMoves(result.Match.CommandId))
                    {
                        if ((move.AllowedFrom & MoveAllowedStates.Airborne) == 0 ||
                            (definition.UseStandardActionBuffer && recognition.IsDelayedAction(result.Match, frame, air: true) &&
                             !ActionBufferOptions.AllowsLockedInput(move, actionBufferFrames, result, frame)))
                            continue;
                        return new FighterActionTick(
                            FighterLogicState.AirAttack,
                            move.MoveId,
                            1,
                            recognition.WithStartedMoveInputConsumed(result.Match.RecognizedFrame),
                            result.Match,
                            MoveStartedFrame: frame,
                            MoveElapsedFrames: 0);
                    }
                }
            }
            // 空中 / 空中受击：状态机原样保持（重力积分与落地在运动阶段完成，D69/D93）。
            // 空中不响应「上」（空中无跳，B5）；每次跳跃至多一次空中攻击。
            return new FighterActionTick(state, null, 0, recognition, ConsumedMatch: null);
        }
        else if (state is FighterLogicState.Knockdown or FighterLogicState.Wakeup)
        {
            // 倒地 / 起身（D93）：只倒计时，不消费指令、不做待机更新、不能起跳。
            if (stunRemainingFrames < 1)
                throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 处于 {state} 但剩余帧数为 " +
                    $"{stunRemainingFrames}（状态损坏，不允许静默修正为待机）。");

            int remaining = stunRemainingFrames - 1;
            if (remaining > 0)
                return new FighterActionTick(state, null, 0, recognition, ConsumedMatch: null,
                    StunRemainingFrames: remaining);

            // 倒地归零：有起身帧数 → 起身；否则同帧回到待机更新（可消费，D60）。
            if (state == FighterLogicState.Knockdown && landingWakeupFrames > 0)
            {
                return new FighterActionTick(FighterLogicState.Wakeup, null, 0,
                    recognition, ConsumedMatch: null,
                    StunRemainingFrames: landingWakeupFrames);
            }
            // 归零：继续执行待机更新与消费（无独立 return）。
        }
        else if (state == FighterLogicState.Thrown)
        {
            // Capture is owned by ThrowLock; the state machine never moves or consumes
            // commands. Recognition still advanced at the caller so a buffered tech edge
            // survives into the throw timeline.
            return new FighterActionTick(state, null, 0, recognition, ConsumedMatch: null);
        }
        else if (state is FighterLogicState.Hitstun or FighterLogicState.Blockstun)
        {
            // 硬直（D78）：剩余 −1；归零同帧落到待机更新与消费（与 Recovery 完成同语义）。
            // 期间不步行、不响应「上」边沿、不消费指令（下方 return 拦截）。
            if (stunRemainingFrames < 1)
                throw new InvalidOperationException(
                    $"帧 {frame}：角色 {definition.FighterId} 处于 {state} 但硬直剩余帧数为 " +
                    $"{stunRemainingFrames}（状态损坏，不允许静默修正为待机）。");

            if (state == FighterLogicState.Blockstun &&
                TryGuardCancel(definition, ref recognition, frame, power, logicStateTicks) is { } guardCancel)
                return guardCancel;

            int stunRemaining = stunRemainingFrames - 1;
            if (stunRemaining > 0)
                return new FighterActionTick(state, null, 0, recognition, ConsumedMatch: null,
                    StunRemainingFrames: stunRemaining);
            returnToCrouch = state == FighterLogicState.Hitstun && crouchingHitReaction;
            // 归零：继续执行待机更新与消费（无独立 return）。
        }

        // 3) 待机更新（B9）：起跳边沿优先于蹲下切换。
        // 原版拳皇/Wing 的跳跃是电平触发：收招、硬直或落地结束恢复控制时，仍按住的
        // 跳跃方向应立即起跳；站立/蹲下的持续按住仍只算一次（不重复起跳）。
        bool controlJustReturned = state is FighterLogicState.Recovery or FighterLogicState.Landing
            or FighterLogicState.Hitstun or FighterLogicState.Blockstun
            or FighterLogicState.Knockdown or FighterLogicState.Wakeup
            or FighterLogicState.RunStop or FighterLogicState.BackDashLanding;
        bool movementLocked = running || runStopping || runStopBlocking;
        if (!movementLocked && (controlJustReturned && RecoveryInputCapture.OwnsSlot(state) ||
            state == FighterLogicState.Standing) && pendingRecoveryInput is { } pending)
        {
            recognition = recognition.DiscardActionAlternatives(frame);
            // An excluded move is still a valid manual input on this exact actionable frame.
            // Do not mistake the first legal direct edge for a new queued input.
            MoveAllowedStates freshPosture = resolvedInput.Down ? MoveAllowedStates.Crouching : MoveAllowedStates.Standing;
            if (pending.CompletedAt < frame)
                foreach (var result in CommandCandidates(recognition, definition))
                {
                    if (result.Consumed || recognition.IsDelayedAction(result.Match, frame))
                        continue;
                    if (definition.ReservedGroundCommand(result.Match.CommandId) is { } reservation &&
                        !AllowsReservation(recognition, reservation, result, opponentBodyDistance, opponentGroundedNonHitstun))
                        continue;
                    var manualMove = EligibleGroundMove(definition, result.Match.CommandId, freshPosture, duringRun: false,
                        activeProjectiles, power, maxModeRemainingFrames, opponentDistance, opponentBodyDistance, out _);
                    if (manualMove is not null && !DirectionalMovement.CanQueue(definition,manualMove,actionBufferFrames,directional:useLiveMovementDirection))
                        return StartMove(manualMove, recognition.WithStartedMoveInputConsumed(result.Match.RecognizedFrame), result.Match, frame);
                }
            FighterActionTick? start = TryRecoveryStart(pending, definition, ref recognition, resolvedInput, frame,
                opponentDistance, opponentBodyDistance, opponentGroundedNonHitstun, activeProjectiles, power,
                maxModeRemainingFrames, actionBufferFrames,useLiveMovementDirection);
            if (start is { } accepted)
                return accepted;
        }
        bool jumpRequested = !movementLocked && resolvedInput.Up && (!upHeldLastFrame || controlJustReturned);
        if (jumpRequested)
        {
            if (TryUpCharge() is { } chargedBeforeJump)
                return chargedBeforeJump;
            // 下方向预输入（原版 jump = D,$U，time 12）：在下方向的窗口内起跳 → 影跳资格。
            bool hyperFromDown = definition.Movement.AdvancedMovement is { } jumpAdvanced &&
                (movementInput ?? MovementInputState.Initial)
                    .HasDownPrefix(frame, jumpAdvanced.DownPrefixWindowFrames);
            return new FighterActionTick(FighterLogicState.PreJump, null,
                definition.Movement.PreJumpFrames, recognition.WithActualJumpEntry(frame), ConsumedMatch: null,
                JumpHyper: hyperFromDown);
        }

        // 原版 66/44：站立待机中的第二次前/后方向按下边沿；单纯长按不会产生边沿。
        if (!movementLocked && state == FighterLogicState.Standing && !resolvedInput.Down &&
            definition.Movement.AdvancedMovement is { } advancedMovement)
        {
            MovementInputState edges = movementInput ?? MovementInputState.Initial;
            if (edges.IsForwardDoubleTap(resolvedInput.Forward, frame, advancedMovement.DoubleTapWindowFrames))
            {
                return new FighterActionTick(FighterLogicState.Running, null, 0, recognition,
                    ConsumedMatch: null);
            }
            if (edges.IsBackDoubleTap(resolvedInput.Back, frame, advancedMovement.DoubleTapWindowFrames))
            {
                return new FighterActionTick(FighterLogicState.BackDash, null, 0, recognition,
                    ConsumedMatch: null);
            }
        }

        FighterLogicState idle = running || runStopping || state is FighterLogicState.Running or FighterLogicState.RunStop
            ? FighterLogicState.Standing
            : resolvedInput.Down ? FighterLogicState.Crouching : FighterLogicState.Standing;

        // Default D60 uses FIFO. An opted-in fighter evaluates eligible commands in its CMD order.
        HashSet<int>? failedDistanceInputs = definition.UseCommandPriority ? new() : null;
        HashSet<int>? closedInputs = null;
        foreach (BufferedResult result in CommandCandidates(recognition, definition))
        {
            if (result.Consumed || closedInputs?.Contains(result.Match.RecognizedFrame) == true)
                continue;

            CommandMatch match = result.Match;
            if (definition.ReservedGroundCommand(match.CommandId) is { } reservation)
            {
                if (!AllowsReservation(recognition, reservation, result, opponentBodyDistance, opponentGroundedNonHitstun))
                    continue;
                if (definition.FindMoves(match.CommandId).All(move => move.GuardCancel is not null))
                {
                    // 延期占位（805／310／720／250）：只占用输入，不产生招式或攻击实例。
                    recognition = reservation.MatchHeldMotion || reservation.ReserveOnEdgeDirection ||
                        reservation.BufferPolicy is not null || reservation.GroundReservationTarget is not null
                        ? recognition.WithResultConsumed(match.RecognizedFrame)
                        : recognition.WithReservedGroundInputConsumed(match.RecognizedFrame, frame);
                    break;
                }
                // 阶段 28：绑定真实招式的保留指令（State 300）继续走下方与普通技相同的
                // 姿态/距离/发动流程——AllowsReservation 已表达原版「根组合或 Helper」判据。
            }
            MoveAllowedStates required = idle == FighterLogicState.Crouching
                ? MoveAllowedStates.Crouching
                : MoveAllowedStates.Standing;
            bool delayed = definition.UseStandardActionBuffer && recognition.IsDelayedAction(match, frame);
            string command = useLiveMovementDirection && delayed
                ? DirectionalMovement.DodgeCommand(definition,match.CommandId,resolvedInput,
                    DirectionalMovement.CapturedDodgeDirection(definition,match.CommandId,resolvedInput))
                : match.CommandId;
            MoveDefinition? move = EligibleGroundMove(definition, command, required, running || runStopping,
                activeProjectiles, power, maxModeRemainingFrames, opponentDistance, opponentBodyDistance,
                out bool eligiblePosture);
            if (command != match.CommandId && move is not null && !DirectionalMovement.IsDodge(definition,move))
                move = null;
            if (move is not null)
            {
                if (delayed && !DirectionalMovement.AllowsLockedInput(definition,move,actionBufferFrames,result,frame,useLiveMovementDirection) &&
                    !(running && movementTicks == 0 && !move.ExcludeFromActionBuffer &&
                      IsNativeMotionRunHandoff(definition, recognition, result, frame)))
                {
                    // A completed 236A, for example, must not reappear as its A button on recovery.
                    // Consume only its recognition group. A newer, independently pressed A is still legal.
                    (closedInputs ??= new()).Add(match.RecognizedFrame);
                    recognition = recognition.WithClosedActionInputConsumed(match);
                    continue;
                }
                if (failedDistanceInputs is not null)
                    ConsumeRejected(ref recognition, failedDistanceInputs, match.RecognizedFrame);
                return StartMove(move, recognition.WithStartedMoveInputConsumed(match.RecognizedFrame), match, frame);
            }

            // 距离未通过的输入不能等到距离变化时自动发动；姿态未通过仍沿用缓冲规则。
            if (eligiblePosture)
            {
                if (failedDistanceInputs is null)
                    recognition = recognition.WithResultConsumed(match.RecognizedFrame);
                else
                    failedDistanceInputs.Add(match.RecognizedFrame);
            }
        }

        if (failedDistanceInputs is not null)
            ConsumeRejected(ref recognition, failedDistanceInputs);

        if (running)
        {
            return new FighterActionTick(FighterLogicState.Running, null, 0, recognition,
                ConsumedMatch: null, MovementTicks: movementTicks);
        }
        if (runStopping)
        {
            return new FighterActionTick(FighterLogicState.RunStop, null, 0, recognition,
                ConsumedMatch: null, StunRemainingFrames: runStopRemaining);
        }
        if (runStopBlocking)
        {
            return new FighterActionTick(FighterLogicState.RunStop, null, 0, recognition,
                ConsumedMatch: null, StunRemainingFrames: runStopRemaining);
        }

        int riseFrames = definition.GroundHurtboxes?.CrouchRiseFrames ?? 0;
        // -1 remembers State 11 while Down is held. Positive values are the one-based rise clock.
        int rise = returnToCrouch ? (riseFrames > 0 ? -1 : 0)
            : crouchReturnTicks == -1 ? (resolvedInput.Down ? -1 : 1)
            : !resolvedInput.Down && !resolvedInput.Back && !resolvedInput.Forward &&
              crouchReturnTicks > 0 && crouchReturnTicks < riseFrames ? crouchReturnTicks + 1 : 0;
        if (!returnToCrouch && (resolvedInput.Back || resolvedInput.Forward) && !resolvedInput.Down)
            rise = 0;
        FighterLogicState exit = deferCrouch ? FighterLogicState.Standing
            : returnToCrouch ? FighterLogicState.Crouching : idle;
        return new FighterActionTick(exit, MoveId: null, 0, recognition, ConsumedMatch: null,
            CrouchReturnTicks: rise, DeferredCrouch: deferCrouch);
    }

    private static bool IsNativeMotionRunHandoff(FighterDefinition definition, RecognitionState recognition,
        BufferedResult result, int frame)
    {
        // A released DownForward can supply the first forward edge in 66. The next free tick
        // may enter Running before a motion completed by that very same F+A edge gets its turn.
        // On the first run tick only, the source-authored held-motion Helper may finish that
        // direct gesture. This is neither the player queue nor permission to read an input
        // gathered during hitstop, freeze or an earlier locked state.
        return result.Match.RecognizedFrame == frame - 1 &&
            result.Match.ButtonFrame == result.Match.RecognizedFrame &&
            result.HasHelperClock &&
            definition.Commands.Any(command => command.CommandId == result.Match.CommandId && command.MatchHeldMotion) &&
            recognition.Presses.Any(press => press.Frame == result.Match.ButtonFrame && !press.PressedWhileActionLocked);
    }

    private static FighterActionTick? TryRecoveryStart(RecoveryBufferedInput pending, FighterDefinition definition,
        ref RecognitionState recognition, RelativeInput input, int frame, FixedPoint centerDistance,
        FixedPoint bodyDistance, bool opponentGroundedNonHitstun, int activeProjectiles, int power, int max,
        int? actionBufferFrames,bool useLiveMovementDirection)
    {
        switch (pending.Kind)
        {
            case RecoveryInputKind.Run when !pending.ForwardReleased && input.Forward && !input.Down:
                return new FighterActionTick(FighterLogicState.Running, null, 0, recognition, null);
            case RecoveryInputKind.BackDash when !input.Down:
                return new FighterActionTick(FighterLogicState.BackDash, null, 0, recognition, null);
            case RecoveryInputKind.Jump:
            case RecoveryInputKind.HyperJump:
            case RecoveryInputKind.ForwardHyperJump:
            case RecoveryInputKind.BackHyperJump:
                return new FighterActionTick(FighterLogicState.PreJump, null, definition.Movement.PreJumpFrames,
                    recognition.WithActualJumpEntry(frame), null, JumpHyper: pending.Kind != RecoveryInputKind.Jump,
                    BufferedJumpHorizontal: pending.Kind == RecoveryInputKind.ForwardHyperJump ? 1 :
                        pending.Kind == RecoveryInputKind.BackHyperJump ? -1 : pending.Horizontal);
            case RecoveryInputKind.Command when pending.Command is { } result:
                CommandMatch match = result.Match;
                if(!recognition.CanUseThisStep(match.CommandId))return null;
                MoveAllowedStates posture = pending.Crouching ? MoveAllowedStates.Crouching : MoveAllowedStates.Standing;
                bool legalReservation = definition.ReservedGroundCommand(match.CommandId) is not { } reservation ||
                    AllowsReservation(recognition, reservation, result, bodyDistance, opponentGroundedNonHitstun);
                string selectedCommand = useLiveMovementDirection
                    ? DirectionalMovement.DodgeCommand(definition,match.CommandId,input,pending.Horizontal)
                    : match.CommandId;
                MoveDefinition? move = legalReservation ? EligibleGroundMove(definition, selectedCommand, posture,
                    duringRun: false, activeProjectiles, power, max, centerDistance, bodyDistance, out _) : null;
                if (selectedCommand != match.CommandId && move is not null && !DirectionalMovement.IsDodge(definition,move))
                    move = null;
                if (move is null && pending.SameThrowButton is { } sameButton)
                {
                    match = sameButton.Match;
                    move = EligibleGroundMove(definition, match.CommandId, posture, duringRun: false,
                        activeProjectiles, power, max, centerDistance, bodyDistance, out _);
                }
                // The saved slot must not outlive the displayed per-move window. Look up the current
                // frozen clock when available; expired helper results cannot keep a stale age of zero.
                int age = Math.Max(0, frame - match.RecognizedFrame);
                foreach (var current in recognition.CandidatesThisStep)
                    if (current.Match.RecognizedFrame == match.RecognizedFrame && current.Match.CommandId == match.CommandId)
                    {
                        age = current.ActionAge(frame);
                        break;
                    }
                if (move is null || !DirectionalMovement.CanQueue(definition,move,actionBufferFrames,age,useLiveMovementDirection))
                    return null;
                if (recognition.CandidatesThisStep.Any(candidate => !candidate.Consumed &&
                    candidate.Match.RecognizedFrame == match.RecognizedFrame))
                    recognition = recognition.WithStartedMoveInputConsumed(match.RecognizedFrame);
                return StartMove(move, recognition, match, frame);
            default:
                return null;
        }
    }

    internal static FighterActionTick StartFollowUp(MoveDefinition move, RecognitionState recognition, int frame) =>
        new(move.RecoveryOnly ? FighterLogicState.Recovery : move.StartupFrames == 0
                ? FighterLogicState.Active : FighterLogicState.Startup, move.MoveId,
            move.RecoveryOnly ? move.RecoveryFrames : move.StartupFrames == 0 ? move.ActiveFrames : move.StartupFrames,
            recognition, ConsumedMatch: null, MoveStartedFrame: frame);

    private static FighterActionTick StartMove(MoveDefinition move, RecognitionState recognition,
        CommandMatch match, int frame) => new(move.RecoveryOnly ? FighterLogicState.Recovery : FighterLogicState.Startup, move.MoveId,
        move.RecoveryOnly ? move.RecoveryFrames : move.StartupFrames,
        recognition, match, MoveStartedFrame: frame, MoveElapsedFrames: 0);

    private static MoveDefinition? EligibleGroundMove(FighterDefinition definition, string commandId,
        MoveAllowedStates required, bool duringRun, int activeProjectiles, int power,
        int maxModeRemainingFrames, FixedPoint opponentDistance, FixedPoint opponentBodyDistance, out bool eligiblePosture)
    {
        eligiblePosture = false;
        foreach (MoveDefinition move in MoveCandidates(definition, commandId, maxModeRemainingFrames))
        {
            if (move.GuardCancel is not null)
                continue;
            // Native State -1 does not allow ordinary throws from the run cancel list.
            if (duringRun && move.Throws.Count > 0 || (move.AllowedFrom & required) == 0)
                continue;
            if (move.RequiresNoActiveProjectiles && activeProjectiles > 0)
                continue;
            if (move.MaxMode is { } maxMode && (power < maxMode.PowerCost || maxModeRemainingFrames > 0))
                continue;
            if (move.RequiresMaxMode && maxModeRemainingFrames == 0)
                continue;
            int cost = maxModeRemainingFrames > 0 && move.PowerCostInMaxMode is { } inMaxCost
                ? inMaxCost : move.PowerCost;
            if (cost > power || (move.RequiresNoMaxMode && maxModeRemainingFrames > 0))
                continue;
            eligiblePosture = true;
            if (move.CanStartAtDistance(opponentDistance, opponentBodyDistance))
                return move;
        }
        return null;
    }

    /// <summary>
    /// 当前帧是否处于<b>任一取消窗口</b>内（只判窗口帧数与阶段，不含确认与指令缓冲条件）。
    /// 供表现层只读显示使用——与 <see cref="TryCancel"/> 共用同一个窗口谓词与同一个时间基准
    /// （<see cref="FighterState.MoveElapsedFrames"/>，D96），不产生第二套规则。
    /// </summary>
    public static bool IsInCancelWindow(FighterState fighter, FighterDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (!fighter.IsInMove || fighter.MoveId is null || fighter.MoveStartedFrame < 0)
            return false;

        MoveDefinition? move = definition.FindMoveById(fighter.MoveId);
        if (move is null || move.Cancels.Count == 0)
            return false;

        int elapsed = fighter.MoveElapsedFrames;
        foreach (CancelDefinition cancel in move.Cancels)
        {
            if (IsWindowOpen(cancel, fighter.LogicState==FighterLogicState.AirAttack &&
                move.SourceProgram?.UsesAirPhysics==true ? AirCancelPhase(move,elapsed) : fighter.LogicState, elapsed))
                return true;
        }

        return false;
    }

    private static FighterLogicState AirCancelPhase(MoveDefinition move,int tick) =>
        tick<move.StartupFrames ? FighterLogicState.Startup :
        tick-move.StartupFrames<move.ActiveFrames ? FighterLogicState.Active : FighterLogicState.Recovery;

    /// <summary>取消窗口谓词（帧数 + 阶段；确认与缓冲另判）。</summary>
    private static bool IsWindowOpen(CancelDefinition cancel, FighterLogicState state, int elapsed) =>
        elapsed >= cancel.WindowFirstFrame
        && elapsed <= cancel.WindowLastFrame
        && cancel.AllowsPhase(state);

    /// <summary>
    /// 尝试取消（阶段 07B，D91）。返回 null 表示本帧不能取消（不动任何状态）。
    ///
    /// <para><b>判定顺序（全部满足才成立）</b>：① 来源招式配置了取消规则；
    /// ② 经过帧数在窗口内；③ 帧开始状态属于允许阶段（Active/Recovery）；
    /// ④ 确认条件满足（命中/防御确认必须来自<b>更早</b>帧的同一攻击实例，或规则允许空挥）；
    /// ⑤ 识别缓冲中存在<b>未消费</b>的、正好映射到目标招式的指令。</para>
    ///
    /// <para><b>选择顺序</b>：取消规则按配置顺序，缓冲按 D60 的识别顺序——
    /// 第一个满足全部条件的组合胜出并被消费，其余缓冲结果保持原样（不消费、不破坏）。
    /// 每帧至多取消一次（本函数返回后 Tick 立即结束），因此不存在同帧连锁取消。</para>
    /// </summary>
    /// <summary>取消目标的能量与 MAX 门禁：与普通选招使用同一规则，防止免费取消超必杀。</summary>
    private static bool CanStartTarget(MoveDefinition target, int power, int maxModeRemainingFrames)
    {
        if (target.MaxMode is { } maxMode &&
            (power < maxMode.PowerCost || maxModeRemainingFrames > 0))
            return false;
        if (target.RequiresMaxMode && maxModeRemainingFrames == 0)
            return false;
        int effectiveCost = maxModeRemainingFrames > 0 && target.PowerCostInMaxMode is { } inMaxCost
            ? inMaxCost : target.PowerCost;
        if (effectiveCost > 0 && power < effectiveCost)
            return false;
        return !(target.RequiresNoMaxMode && maxModeRemainingFrames > 0);
    }

    private static FighterActionTick? TryCancel(
        FighterLogicState state,
        MoveDefinition move,
        FighterDefinition definition,
        ref RecognitionState recognition,
        RelativeInput input,
        int frame,
        int moveStartedFrame,
        int moveElapsedFrames,
        int hitConfirmFrame,
        int blockConfirmFrame,
        FixedPoint opponentDistance,
        FixedPoint opponentBodyDistance,
        bool opponentGroundedNonHitstun,
        int? lastContactMoveTick,
        ReversalConfirmation? reversed,
        int activeProjectiles,
        int power,
        int maxModeRemainingFrames, bool airborneOnly=false)
    {
        if ((move.Cancels.Count == 0 && move.ReservedCancels.Count == 0) || moveStartedFrame < 0)
            return null;

        // 窗口时间基准 = 动作有效经过帧数（D96），不是全局帧差。
        int elapsed = moveElapsedFrames;
        if (elapsed < 0)
            return null;

        if (definition.UseCommandPriority)
            return TryPriorityCancel(state, move, definition, ref recognition, input, frame, moveStartedFrame,
                elapsed, hitConfirmFrame, blockConfirmFrame, opponentDistance, opponentBodyDistance,
                opponentGroundedNonHitstun, lastContactMoveTick, reversed, activeProjectiles,
                power, maxModeRemainingFrames, airborneOnly);

        HashSet<int>? rejectedStandingInputs = null;
        foreach (CancelDefinition cancel in move.Cancels)
        {
            if (!IsWindowOpen(cancel, state, elapsed) || !cancel.AllowsDistance(opponentBodyDistance))
                continue;
            if (!cancel.ConfirmSatisfied(frame, hitConfirmFrame, blockConfirmFrame, moveStartedFrame,
                elapsed, lastContactMoveTick, reversed))
                continue;

            MoveDefinition? target = definition.FindMoveById(cancel.TargetMoveId);
            if (target is null || (airborneOnly && (target.AllowedFrom & MoveAllowedStates.Airborne)==0) ||
                (target.RequiresNoActiveProjectiles && activeProjectiles > 0) ||
                !target.CanStartAtDistance(opponentDistance, opponentBodyDistance) ||
                !CanStartTarget(target, power, maxModeRemainingFrames))
                continue;
            if (target.AllowedFrom == MoveAllowedStates.Crouching && !input.Down)
                continue;

            foreach (BufferedResult result in recognition.CandidatesThisStep)
            {
                if (result.Consumed)
                    continue;
                // 别名命令（如 246+C）复用目标指令的招式表；按招式表匹配而不是命令名。
                if (!MatchesCancelCommand(definition,target,cancel,result.Match.CommandId,maxModeRemainingFrames))
                    continue;
                if (cancel.RequireFreshMotion &&
                    !recognition.HasFreshMotion(result.Match, definition.FindCommandById(result.Match.CommandId), moveStartedFrame))
                    continue;
                if (cancel.MaximumInputAge is { } age &&
                    (result.Match.ButtonFrame < 0 || result.EffectiveInputAge(frame) > age))
                    continue;
                if (cancel.StandingInputOnly && input.Down)
                {
                    (rejectedStandingInputs ??= new HashSet<int>()).Add(result.Match.RecognizedFrame);
                    continue;
                }

                // 取消成功：旧招式被中断，目标招式作为<b>新的独立攻击实例</b>发动
                // （MoveStartedFrame = 当帧，不继承旧实例的命中/防御确认与重复命中标记）。
                return new FighterActionTick(
                    FighterLogicState.Startup,
                    target.MoveId,
                    target.StartupFrames,
                    recognition.WithStartedMoveInputConsumed(result.Match.RecognizedFrame),
                    result.Match,
                    MoveStartedFrame: frame,
                    MoveElapsedFrames: 0);
            }
        }

        // The eligible input belongs to the down-direction branch. Releasing down must not replay it.
        if (rejectedStandingInputs is not null)
            foreach (int recognizedFrame in rejectedStandingInputs)
                recognition = recognition.WithResultConsumed(recognizedFrame);

        return null;
    }

    // 待机与两条取消路径共用同一份候选；MAX 单键入口只在 MAX 计时有效时追加。
    // 这里只做指令映射，不替代来源招式的取消窗口、接触、目标资格和能量检查。
    private static IEnumerable<MoveDefinition> MoveCandidates(FighterDefinition definition,
        string commandId, int maxModeRemainingFrames, bool airborneOnly=false)
    {
        var moves = definition.FindMoves(commandId);
        if (maxModeRemainingFrames <= 0)
            return moves;
        var extra = definition.FindMaxModeMoves(commandId);
        return extra.Count == 0 ? moves : moves.Concat(extra);
    }

    private static IEnumerable<BufferedResult> CommandCandidates(RecognitionState recognition, FighterDefinition definition) =>
        definition.UseCommandPriority
            ? recognition.CandidatesThisStep.OrderByDescending(result => result.Match.Priority)
                .ThenByDescending(result => result.Match.SequenceLength)
                .ThenBy(result => result.Match.CommandId, StringComparer.Ordinal)
                .ThenByDescending(result => result.Match.RecognizedFrame)
            : recognition.CandidatesThisStep;

    private static FighterActionTick? TryPriorityCancel(FighterLogicState state, MoveDefinition move,
        FighterDefinition definition, ref RecognitionState recognition, RelativeInput input, int frame,
        int moveStartedFrame, int elapsed, int hitConfirmFrame, int blockConfirmFrame,
        FixedPoint opponentDistance, FixedPoint opponentBodyDistance, bool opponentGroundedNonHitstun,
        int? lastContactMoveTick, ReversalConfirmation? reversed, int activeProjectiles,
        int power, int maxModeRemainingFrames, bool airborneOnly=false)
    {
        HashSet<int>? rejectedStandingInputs = null;
        foreach (BufferedResult result in CommandCandidates(recognition, definition))
        {
            if (result.Consumed)
                continue;
            CommandMatch match = result.Match;
            bool freshMotion = recognition.HasFreshMotion(match, definition.FindCommandById(match.CommandId), moveStartedFrame);
            if (!airborneOnly && definition.ReservedGroundCommand(match.CommandId) is { } reservation &&
                AllowsReservation(recognition, reservation, result, opponentBodyDistance, opponentGroundedNonHitstun) &&
                move.ReservedCancels.Any(rule => rule.CommandId == match.CommandId && rule.IsOpen(state, elapsed) &&
                    (!rule.RequireFreshMotion || freshMotion) &&
                    rule.ConfirmSatisfied(frame, hitConfirmFrame, blockConfirmFrame, moveStartedFrame,
                        elapsed, lastContactMoveTick, reversed)))
            {
                IReadOnlyList<MoveDefinition> reservedTargets = definition.FindMoves(match.CommandId)
                    .Where(move => move.GuardCancel is null).ToArray();
                if (reservedTargets.Count == 0)
                {
                    // 延期占位：占用输入后原动作继续运行。
                    if (rejectedStandingInputs is not null)
                        ConsumeRejected(ref recognition, rejectedStandingInputs, match.RecognizedFrame);
                    recognition = recognition.WithResultConsumed(match.RecognizedFrame);
                    return null;
                }
                // 阶段 28：真实保留目标（State 300）作为新的独立攻击实例发动——
                // 旧实例当帧尚未提交的接触与位移步进不再结算，已结算结果不重复。
                // Loaded reservations are real cancel targets, not permission to
                // bypass ordinary target resource, distance, posture or projectile gates.
                // An ineligible target leaves the buffered command pending.
                MoveDefinition? reservedTarget = reservedTargets.FirstOrDefault(target =>
                    (!target.RequiresNoActiveProjectiles || activeProjectiles == 0) &&
                    target.CanStartAtDistance(opponentDistance, opponentBodyDistance) &&
                    CanStartTarget(target, power, maxModeRemainingFrames) &&
                    (target.AllowedFrom != MoveAllowedStates.Crouching || input.Down));
                if (reservedTarget is null)
                    continue;
                if (rejectedStandingInputs is not null)
                    ConsumeRejected(ref recognition, rejectedStandingInputs, match.RecognizedFrame);
                return new FighterActionTick(FighterLogicState.Startup, reservedTarget.MoveId,
                    reservedTarget.StartupFrames, recognition.WithStartedMoveInputConsumed(match.RecognizedFrame),
                    match, MoveStartedFrame: frame, MoveElapsedFrames: 0);
            }
            foreach (CancelDefinition cancel in move.Cancels)
            {
                if (!IsWindowOpen(cancel, state, elapsed) || !cancel.AllowsDistance(opponentBodyDistance) ||
                    !cancel.ConfirmSatisfied(frame, hitConfirmFrame, blockConfirmFrame, moveStartedFrame,
                        elapsed, lastContactMoveTick, reversed))
                    continue;
                MoveDefinition? target = definition.FindMoveById(cancel.TargetMoveId);
                if (target?.GuardCancel is not null)
                    continue;
                if (target is null || (airborneOnly && (target.AllowedFrom & MoveAllowedStates.Airborne)==0) ||
                    (target.RequiresNoActiveProjectiles && activeProjectiles > 0) ||
                    !target.CanStartAtDistance(opponentDistance, opponentBodyDistance) ||
                    !CanStartTarget(target, power, maxModeRemainingFrames))
                    continue;
                if (!MatchesCancelCommand(definition,target,cancel,match.CommandId,maxModeRemainingFrames))
                    continue;
                if (target.AllowedFrom == MoveAllowedStates.Crouching && !input.Down)
                    continue;
                if (cancel.RequireFreshMotion &&
                    !recognition.HasFreshMotion(match, definition.FindCommandById(match.CommandId), moveStartedFrame))
                    continue;
                if (cancel.MaximumInputAge is { } age &&
                    (match.ButtonFrame < 0 || result.EffectiveInputAge(frame) > age))
                    continue;
                if (cancel.StandingInputOnly && input.Down)
                {
                    (rejectedStandingInputs ??= new HashSet<int>()).Add(match.RecognizedFrame);
                    continue;
                }

                if (rejectedStandingInputs is not null)
                    ConsumeRejected(ref recognition, rejectedStandingInputs, match.RecognizedFrame);
                RecognitionState consumed = cancel.RetainBufferedMotionHelper
                    ? recognition.WithMotionHelperRetained(match)
                    : recognition.WithStartedMoveInputConsumed(match.RecognizedFrame);
                return new FighterActionTick(FighterLogicState.Startup, target.MoveId, target.StartupFrames,
                    consumed, match, MoveStartedFrame: frame, MoveElapsedFrames: 0);
            }
        }

        if (rejectedStandingInputs is not null)
            ConsumeRejected(ref recognition, rejectedStandingInputs);
        return null;
    }

    private static bool MatchesCancelCommand(FighterDefinition definition,MoveDefinition target,
        CancelDefinition cancel,string commandId,int maxModeRemainingFrames)
    {
        // IsFollowUp still blocks ordinary neutral command selection. Only a
        // proved, explicit ordered input edge may address a route-only body.
        if (target.IsFollowUp && (cancel.OrderedSourceRoute || definition.Sequence != null))
            return commandId==target.CommandId ||
                definition.Commands.Any(c=>c.CommandId==commandId && c.AliasOf==target.CommandId);
        return MoveCandidates(definition,commandId,maxModeRemainingFrames).Any(m=>m.MoveId==target.MoveId);
    }

    private static void ConsumeRejected(ref RecognitionState recognition, HashSet<int> rejectedFrames, int exceptFrame = -1)
    {
        foreach (int rejected in rejectedFrames)
            if (rejected != exceptFrame)
                recognition = recognition.WithResultConsumed(rejected);
    }

    private static FighterActionTick? TryGuardCancel(FighterDefinition definition, ref RecognitionState recognition,
        int frame, int power, int logicStateTicks)
    {
        foreach (BufferedResult result in CommandCandidates(recognition, definition))
        {
            if (result.Consumed)
                continue;
            CommandMatch match = result.Match;
            foreach (MoveDefinition move in definition.FindMoves(match.CommandId))
            {
                if (move.GuardCancel is not { } guardCancel ||
                    logicStateTicks < guardCancel.MinimumBlockstunTicks ||
                    power < guardCancel.PowerCost)
                    continue;
                recognition = recognition.WithStartedMoveInputConsumed(match.RecognizedFrame);
                return new FighterActionTick(
                    FighterLogicState.Startup,
                    move.MoveId,
                    move.StartupFrames,
                    recognition,
                    match,
                    MoveStartedFrame: frame,
                    MoveElapsedFrames: 0,
                    PowerCost: guardCancel.PowerCost);
            }
        }
        return null;
    }

    private static bool AllowsReservation(RecognitionState recognition, CommandDefinition reservation,
        BufferedResult input, FixedPoint opponentBodyDistance, bool opponentGroundedNonHitstun) =>
        recognition.AllowsReservation(reservation, input) &&
        (reservation.GroundReservationTarget?.Allows(opponentBodyDistance, opponentGroundedNonHitstun) ?? true);

    /// <summary>是否处于招式阶段（Startup/Active/Recovery）。</summary>
    private static bool IsInMove(FighterLogicState state) =>
        state is FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.Recovery;
}
