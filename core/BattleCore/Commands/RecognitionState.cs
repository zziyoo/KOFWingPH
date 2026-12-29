using System.Collections.ObjectModel;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Commands;

/// <summary>压缩后的方向条目：只在方向变化时产生；<see cref="EndFrame"/> 记录该方向持续到的最后一帧。</summary>
public readonly record struct DirectionEntry(int Frame, CommandDirection Direction, int EndFrame);

/// <summary>一次按键按下边沿记录；<see cref="Consumed"/> 保证同一次按下不重复触发（不可变值，消费 = 替换）。
/// <see cref="Held"/> 记录边沿时的按住集合；<see cref="UsedByMove"/> 区分玩家键盘策略中的
/// 候选认领与最终出招消费。实际出招使用过的边沿不能再完成新方向序列。</summary>
public readonly record struct PressRecord(int Frame, InputBits Bits, bool Consumed, InputBits Held = InputBits.None,
    bool UsedByMove = false, bool PressedDuringMaxActivation = false, bool PressedWhileActionLocked = false, bool PressedWhileAirActionLocked = false, bool SampledWithActionBuffer = false, bool PreventNewChord = false);

/// <summary>
/// 缓冲中的一条识别结果及其消费状态（不可变值类型）。<see cref="Match"/> 本身不可变；
/// <see cref="Consumed"/> 表示该结果已被招式系统取走（每条结果最多消费一次，D60）。
/// 相等包括可改变后续选招的时钟。启用 CMD 候选时，同一识别帧可有多个互斥候选。
/// </summary>
public readonly partial struct BufferedResult
{
    public BufferedResult(CommandMatch match, bool consumed)
        : this(match, consumed, null, 0, 0, 0, InputBits.None)
    {
    }

    private BufferedResult(CommandMatch match, bool consumed, CommandBufferPolicy? policy,
        int rootTicks, int helperTicks, int inputAge, InputBits buttons, bool helperActive = false,
        int superPauseCredit = 0, bool waitingForThaw = false, bool heldForMaxActivation = false,
        bool immediateOnly = false, int dedupeThroughFrame = -1)
    {
        Match = match;
        Consumed = consumed;
        Policy = policy;
        RootTicks = rootTicks;
        HelperTicks = helperTicks;
        InputAge = inputAge;
        Buttons = buttons;
        HelperActive = helperActive;
        SuperPauseCredit = superPauseCredit;
        WaitingForThaw = waitingForThaw;
        HeldForMaxActivation = heldForMaxActivation;
        ImmediateOnly = immediateOnly;
        DedupeThroughFrame = dedupeThroughFrame;
    }

    /// <summary>识别结果（不可变）。</summary>
    public CommandMatch Match { get; }

    /// <summary>是否已被消费（每条结果最多一次）。</summary>
    public bool Consumed { get; }

    private CommandBufferPolicy? Policy { get; }
    private int RootTicks { get; }
    private int HelperTicks { get; }

    /// <summary>
    /// 有效输入年龄（帧）：启用缓冲策略的命令从识别帧起按「非 HitStop 帧」累计；
    /// <c>preserveDuringHitPause</c> 的命令在停顿期间不增长，使取消规则的
    /// <c>maximumInputAge</c> 与指令缓冲使用同一时间基准。无策略的历史命令
    /// 继续使用 <c>frame - ButtonFrame</c>（见 FighterStateMachine）。
    /// </summary>
    internal int InputAge { get; }

    internal bool HasScopedClock => Policy is not null;

    // Compare move-specific eligibility on the same thaw-adjusted clock as the ordinary result.
    // Command helper ticks govern parsing/cancels; they never grant pre-input to an unconfigured move.
    internal int ActionAge(int frame) => HasScopedClock ? InputAge :
        Math.Max(0, frame - Match.RecognizedFrame - SuperPauseCredit);

    internal int EffectiveInputAge(int frame) => HasScopedClock
        ? InputAge : Math.Max(0, frame - Match.ButtonFrame - SuperPauseCredit);

    // Only a fresh button-based result completed in SuperPause gets this credit.
    // Its original recognition, button and motion timestamps remain available to arbitration.
    private int SuperPauseCredit { get; }
    private bool WaitingForThaw { get; }
    private bool HeldForMaxActivation { get; }
    private bool ImmediateOnly { get; }
    private int DedupeThroughFrame { get; }

    private InputBits Buttons { get; }
    private bool HelperActive { get; }
    internal bool HasRootClock => RootTicks > 0;
    internal bool HasHelperClock => HelperTicks > 0 || HelperActive;

    internal static BufferedResult UnscopedRecognition(CommandMatch match, bool inSuperPause,
        bool inMaxActivationPause = false, int? actionBufferFrames = null, int dedupeThroughFrame = -1)
    {
        if (actionBufferFrames is int frames)
            match = match.WithActionBufferFrames(frames);
        if (actionBufferFrames == 0)
            return new BufferedResult(match, false, null, 0, 0, 0, InputBits.None,
                immediateOnly: true, dedupeThroughFrame: dedupeThroughFrame);
        bool hold = (inSuperPause || inMaxActivationPause) && match.ButtonFrame >= 0;
        return new BufferedResult(match, false, null, 0, 0, 0, InputBits.None,
            superPauseCredit: hold ? 1 : 0, waitingForThaw: hold && inSuperPause,
            heldForMaxActivation: hold && inMaxActivationPause, dedupeThroughFrame: dedupeThroughFrame);
    }

    internal static BufferedResult Recognized(CommandMatch match, CommandDefinition definition, bool inHitPause,
        bool globalPaused, bool qualifiesForHelper, int frame, bool inSuperPause = false,
        bool inMaxActivationPause = false, int? actionBufferFrames = null)
    {
        if (definition.BufferPolicy is not { } policy || actionBufferFrames == 0)
            return UnscopedRecognition(match, inSuperPause, inMaxActivationPause, actionBufferFrames,
                DuplicateGuard(match, definition, actionBufferFrames));

        // A root command completed during HitPause receives one extra tick on thaw.
        int root = checked(definition.BufferLifetimeFrames + 1 +
            (inMaxActivationPause || inHitPause && policy.PreserveDuringHitPause ? 1 : 0));
        int helper = !qualifiesForHelper || (globalPaused && !policy.HelperRunsDuringGlobalPause)
            ? 0 : Math.Max(0, policy.HelperTicks - policy.HelperHeldDecay);
        int age = match.ButtonFrame >= 0 ? Math.Max(0, frame - match.ButtonFrame) : 0;
        return new BufferedResult(match, false, policy, root, helper, age, definition.RequiredButtons,
            heldForMaxActivation: inMaxActivationPause);
    }

    internal static int DuplicateGuard(CommandMatch match, CommandDefinition definition, int? actionBufferFrames) =>
        actionBufferFrames.HasValue && match.ButtonFrame >= 0
            ? checked(match.ButtonFrame + Math.Max(definition.ChordWindowFrames, definition.RollingChordFrames)) : -1;

    internal BufferedResult AdvanceClock(InputBits held, bool inHitPause, bool globalPaused,
        bool inMaxActivationPause = false, bool keepMaxActivationInputs = false)
    {
        if (ImmediateOnly)
            return this;
        if ((inMaxActivationPause || keepMaxActivationInputs && HeldForMaxActivation) && !Consumed)
        {
            // Keep both pre-existing results and genuine edges completed during MAX;
            // MAX's own recovery can retain them without reopening consumed edges.
            return new BufferedResult(Match, false, Policy, RootTicks > 0 ? Math.Max(RootTicks, 2) : 0,
                HelperTicks, InputAge, Buttons, HelperActive, SuperPauseCredit + (Policy is null ? 1 : 0),
                WaitingForThaw, heldForMaxActivation: true, dedupeThroughFrame: DedupeThroughFrame);
        }
        if (Policy is not { } policy)
        {
            if (!WaitingForThaw)
                return HeldForMaxActivation
                    ? new BufferedResult(Match, Consumed, null, 0, 0, 0, InputBits.None,
                        superPauseCredit: SuperPauseCredit, dedupeThroughFrame: DedupeThroughFrame)
                    : this;
            // The SuperPause branch also sets inHitPause, as does any remaining actual hitstop
            // on thaw. Once an actionable tick arrives, normal buffer aging resumes permanently.
            return new BufferedResult(Match, Consumed, null, 0, 0, 0, InputBits.None,
                superPauseCredit: SuperPauseCredit + (inHitPause ? 1 : 0), waitingForThaw: inHitPause,
                dedupeThroughFrame: DedupeThroughFrame);
        }

        int root = inHitPause && policy.PreserveDuringHitPause ? RootTicks : Math.Max(0, RootTicks - 1);
        int age = InputAge + (inHitPause && policy.PreserveDuringHitPause ? 0 : 1);
        int decay = (held & Buttons) == Buttons ? policy.HelperHeldDecay : policy.HelperReleasedDecay;
        int helper = globalPaused && !policy.HelperRunsDuringGlobalPause ? HelperTicks : Math.Max(0, HelperTicks - decay);
        return new BufferedResult(Match, Consumed, policy, root, helper, age, Buttons, HelperTicks > 0);
    }

    internal bool IsExpiredAt(int frame) => Policy is null ? Match.IsExpiredAt(frame - SuperPauseCredit) : RootTicks == 0 && !HelperActive;
    internal bool IsDuplicateGuardAt(int frame) => frame <= DedupeThroughFrame;

    internal BufferedResult WithoutRootClock() =>
        new(Match, Consumed, Policy, 0, HelperTicks, InputAge, Buttons, HelperActive);
    internal BufferedResult RetainHelperOrConsume() => Policy is { HelperTicks: > 0 } && HelperTicks > 0
        ? new(Match, Consumed, Policy, 0, HelperTicks, InputAge, Buttons, helperActive: true)
        : Consume();
    internal BufferedResult Consume() =>
        new(Match, true, Policy, RootTicks, HelperTicks, InputAge, Buttons, HelperActive,
            SuperPauseCredit, WaitingForThaw, HeldForMaxActivation, ImmediateOnly, DedupeThroughFrame);
    internal BufferedResult WithAirInputUnlocked(bool? value = true) =>
        new(Match.WithAirInputUnlocked(value), Consumed, Policy, RootTicks, HelperTicks, InputAge, Buttons, HelperActive,
            SuperPauseCredit, WaitingForThaw, HeldForMaxActivation, ImmediateOnly, DedupeThroughFrame);


    public bool Equals(BufferedResult other) =>
        Consumed == other.Consumed &&
        Match.RecognizedFrame == other.Match.RecognizedFrame &&
        Match.AirInputUnlocked == other.Match.AirInputUnlocked &&
        string.Equals(Match.CommandId, other.Match.CommandId, StringComparison.Ordinal) &&
        Policy == other.Policy && RootTicks == other.RootTicks && HelperTicks == other.HelperTicks &&
        InputAge == other.InputAge && Buttons == other.Buttons && HelperActive == other.HelperActive &&
        SuperPauseCredit == other.SuperPauseCredit && WaitingForThaw == other.WaitingForThaw &&
        HeldForMaxActivation == other.HeldForMaxActivation && ImmediateOnly == other.ImmediateOnly &&
        DedupeThroughFrame == other.DedupeThroughFrame;

    public override bool Equals(object? obj) => obj is BufferedResult other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Match.CommandId);
        hash.Add(Match.RecognizedFrame);
        hash.Add(Match.AirInputUnlocked);
        hash.Add(Consumed);
        hash.Add(Policy);
        hash.Add(RootTicks);
        hash.Add(HelperTicks);
        hash.Add(InputAge);
        hash.Add(Buttons);
        hash.Add(HelperActive);
        hash.Add(SuperPauseCredit);
        hash.Add(WaitingForThaw);
        hash.Add(HeldForMaxActivation);
        hash.Add(ImmediateOnly);
        hash.Add(DedupeThroughFrame);
        return hash.ToHashCode();
    }

    public static bool operator ==(BufferedResult left, BufferedResult right) => left.Equals(right);

    public static bool operator !=(BufferedResult left, BufferedResult right) => !left.Equals(right);
}

/// <summary>
/// 单条蓄力指令的「释放挂起」快照（D51/D52/D54）：离开蓄力方向瞬间记录的蓄力量与
/// 释放开始帧。每条蓄力指令一个槽位（按定义索引对齐）；挂起不按时间自行过期——
/// 匹配时用「末方向进入帧 ∈ [ReleasedAtFrame, ReleasedAtFrame + 释放窗口]」判定。
/// </summary>
public readonly record struct ChargePending(bool HasPending, int AmountHeld, int ReleasedAtFrame)
{
    public static readonly ChargePending Cleared = default;
}

/// <summary>
/// 单名玩家的指令识别<b>状态快照</b>（不可变）+ 纯函数推进。
///
/// <para>
/// 阶段 04（D55）把识别从「提交后观察者里的可变对象」改为<b>权威状态的一部分</b>：
/// 状态随 <c>FighterState</c> 进入快照，<see cref="Advance"/> 输入旧状态与本帧输入、
/// 返回全新状态——同初态同输入必得同结果，旧快照 + 后续输入可完整重放。
/// 识别规则（方向压缩、蓄力 D49/D51/D52/D54、按键边沿匹配、冲突裁决 D40、
/// 手势消费 D43/D47、蓄力一次性 D53）与 03B 完全一致，只是数据结构由可变列表
/// 换成不可变数组（每帧小数组的写时复制，成本可忽略）。</para>
///
/// <para><b>帧号契约</b>：首次允许任意非负帧（快照恢复），此后严格逐帧连续；
/// 非法帧在返回任何新状态前抛出（纯函数天然无半提交）。</para>
///
/// <para><b>内存上界</b>：方向条目 ≤ <see cref="MaxDirectionEntries"/>，按键/缓冲/消费标记
/// 按时间窗裁剪；蓄力槽位 = 指令数，不随时长增长。</para>
///
/// <para><b>集合所有权（D61）</b>：五个公开集合（Directions/Presses/Buffer/
/// ConsumedEndFrames/ChargePendings）在构造点一律包装为单实例
/// <see cref="ReadOnlyCollection{T}"/>——强转 <c>List{T}</c>/<c>T[]</c> 得 null，
/// <c>IList{T}</c>/非泛型 <c>IList</c> 写操作抛 <see cref="NotSupportedException"/>
/// 且不生效。内部构造仍用可变 List（高效流程保留），只在快照落定点包装一次；
/// 新旧状态各自持有独立包装（不共享可写底层），只读包装之间共享是安全的。</para>
///
/// <para><b>结构化相等</b>：重写了 <c>Equals</c>——两个内容相同的状态相等，
/// 因此携带识别状态的 <c>FighterState</c> 在跨实例确定性比较中仍然成立。</para>
/// </summary>
public sealed partial class RecognitionState
{
    private readonly record struct HeldGroundDirections(bool Forward, bool Down, bool Frozen)
    {
        internal HeldGroundDirections Advance(RelativeInput input, bool inHitPause) =>
            new(input.Forward || (Frozen && Forward), input.Down || (Frozen && Down), inHitPause);

        internal CommandDirection Resolve(CommandDirection actual) => (Forward, Down) switch
        {
            (true, true) => CommandDirection.DownForward,
            (true, false) => CommandDirection.Forward,
            (false, true) when actual is CommandDirection.Back or CommandDirection.DownBack => CommandDirection.DownBack,
            (false, true) => CommandDirection.Down,
            _ => actual,
        };
    }

    /// <summary>方向条目数量上限（兜底，防极端抖动输入下无界增长）。</summary>
    private const int MaxDirectionEntries = 64;

    private const int Wing246EdgeGapFrames = 12; // Wing's 200 ms edge gap at 60 logic ticks/s.
    private const int Wing246EarlyButtonFrames = 2; // Wing's short attack-aggregation window.
    private const int MaxKeyboardEdges = 6;
    private const int Wing426EdgeGapFrames = 12;
    private const int Wing426EarlyKickFrames = 2;
    private readonly record struct KeyboardEdge(int Frame, CommandDirection Direction, bool Overlap);

    /// <summary>未观察过的初始状态（无任何历史；蓄力槽位在首次推进时按指令数补齐）。
    /// 共享实例被多角色/多对局使用，因此与常规状态一样是只读包装（D61）。</summary>
    public static RecognitionState Empty { get; } = new(
        lastObservedFrame: -1,
        heldAttacks: InputBits.None,
        directions: new ReadOnlyCollection<DirectionEntry>(Array.Empty<DirectionEntry>()),
        presses: new ReadOnlyCollection<PressRecord>(Array.Empty<PressRecord>()),
        buffer: new ReadOnlyCollection<BufferedResult>(Array.Empty<BufferedResult>()),
        consumedEndFrames: new ReadOnlyCollection<int>(Array.Empty<int>()),
        chargePendings: new ReadOnlyCollection<ChargePending>(Array.Empty<ChargePending>()),
        last: null);

    private RecognitionState(
        int lastObservedFrame,
        InputBits heldAttacks,
        IReadOnlyList<DirectionEntry> directions,
        IReadOnlyList<PressRecord> presses,
        IReadOnlyList<BufferedResult> buffer,
        IReadOnlyList<int> consumedEndFrames,
        IReadOnlyList<ChargePending> chargePendings,
        CommandMatch? last,
        HeldGroundDirections heldReservationDirections = default,
        InputBits physicalDirections = InputBits.None,
        IReadOnlyList<DirectionEntry>? keyboardDirections = null,
        InputBits resolvedPhysicalDirections = InputBits.None,
        IReadOnlyList<KeyboardEdge>? keyboardEdges = null)
    {
        LastObservedFrame = lastObservedFrame;
        HeldAttacks = heldAttacks;
        Directions = directions;
        Presses = presses;
        Buffer = buffer;
        ConsumedEndFrames = consumedEndFrames;
        ChargePendings = chargePendings;
        Last = last;
        ReservationDirections = heldReservationDirections;
        PhysicalDirections = physicalDirections;
        ResolvedPhysicalDirections = resolvedPhysicalDirections;
        KeyboardDirections = keyboardDirections ?? Array.AsReadOnly(Array.Empty<DirectionEntry>());
        KeyboardEdges = keyboardEdges ?? Array.Empty<KeyboardEdge>();
    }

    /// <summary>最后一次观察的逻辑帧号（-1 = 尚未观察）。</summary>
    public int LastObservedFrame { get; }

    /// <summary>上一帧的攻击键按住状态（用于按下边沿判定）。</summary>
    public InputBits HeldAttacks { get; }

    public InputBits PhysicalDirections { get; }
    public InputBits ResolvedPhysicalDirections { get; }
    public IReadOnlyList<DirectionEntry> KeyboardDirections { get; }
    private IReadOnlyList<KeyboardEdge> KeyboardEdges { get; }

    /// <summary>按「变化」压缩的方向历史（只读）。</summary>
    public IReadOnlyList<DirectionEntry> Directions { get; }

    /// <summary>最近的按键按下边沿（只读）。</summary>
    public IReadOnlyList<PressRecord> Presses { get; }

    /// <summary>识别结果缓冲（含消费标记；过期结果在下一帧 Advance 时移除）。</summary>
    public IReadOnlyList<BufferedResult> Buffer { get; }

    /// <summary>已被胜者占用的方向手势末方向帧号（D43/D47）。</summary>
    public IReadOnlyList<int> ConsumedEndFrames { get; }

    /// <summary>每条指令的蓄力释放挂起槽位（按指令定义索引对齐）。</summary>
    public IReadOnlyList<ChargePending> ChargePendings { get; }

    /// <summary>最近一次识别到的指令（HUD 显示用；不参与消费语义）。</summary>
    public CommandMatch? Last { get; }

    private HeldGroundDirections ReservationDirections { get; }

    internal bool AllowsReservation(CommandDefinition definition, BufferedResult result)
    {
        CommandDirection current = Directions[^1].Direction;
        if (!definition.ReserveOnEdgeDirection)
            return definition.MatchHeldMotion || definition.DirectionSequence.Contains(current);
        return result.HasHelperClock || (result.HasRootClock &&
            definition.DirectionSequence.Contains(ReservationDirections.Resolve(current)));
    }

    /// <summary>
    /// 推进一帧：解析方向、更新蓄力挂起、记录按键边沿、裁剪历史、匹配并裁决，
    /// 返回全新状态；传入状态不受影响。
    /// </summary>
    /// <param name="bits">本帧原始输入位。</param>
    /// <param name="facing">本帧开始时的朝向（D46：输入按当帧开始朝向解析）。</param>
    /// <param name="frame">本逻辑帧号（必须严格逐帧连续）。</param>
    /// <param name="playerIndex">玩家索引（0/1，进入识别结果的 PlayerIndex）。</param>
    /// <param name="definitions">该角色的指令表（来自角色配置，不属于状态）。</param>
    /// <param name="useCommandPriority">Retain concurrent candidates for state-dependent CMD selection.</param>
    /// <param name="inHitPause">Keep root clocks for commands whose policy permits it.</param>
    /// <param name="globalPaused">Suspend helper controllers while root input remains observable.</param>
    /// <param name="inSuperPause">Keep fresh button commands through a super freeze without advancing their action.</param>
    /// <param name="inMaxActivationPause">Retain existing and new button results during the MAX cut-in.</param>
    /// <param name="keepMaxActivationInputs">During a resulting action lock, keep only results or edges protected by the cut-in.</param>
    /// <param name="actionBufferFrames">Optional ordinary post-recognition window. Does not alter matching.</param>
    public RecognitionState Advance(
        InputBits bits,
        Facing facing,
        int frame,
        int playerIndex,
        IReadOnlyList<CommandDefinition> definitions,
        bool useCommandPriority = false,
        bool inHitPause = false,
        bool globalPaused = false,
        bool inSuperPause = false,
        bool inMaxActivationPause = false,
        bool keepMaxActivationInputs = false,
        int? actionBufferFrames = null,
        bool actionInputLocked = false,
        bool airActionInputLocked = false,
        bool sourceHistory = false)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        if (actionBufferFrames is < 0 or > ActionBufferOptions.MaximumFrames)
            throw new ArgumentOutOfRangeException(nameof(actionBufferFrames));
        if (frame < 0)
            throw new ArgumentOutOfRangeException(nameof(frame), frame, "逻辑帧号不能为负。");
        if (LastObservedFrame >= 0 && frame != LastObservedFrame + 1)
        {
            throw new InvalidOperationException(
                $"指令识别要求帧号严格逐帧连续：上一帧 {LastObservedFrame}，收到 {frame}（期望 {LastObservedFrame + 1}）。");
        }

        // 工作副本：逻辑与 03B 的可变实现一致，帧末转为不可变快照。
        var directions = new List<DirectionEntry>(Directions);
        var presses = new List<PressRecord>(Presses);
        var buffer = new List<BufferedResult>(Buffer);
        var consumedEndFrames = new List<int>(ConsumedEndFrames);
        var pendings = ChargePendings.Count == definitions.Count
            ? new List<ChargePending>(ChargePendings)
            : new List<ChargePending>(Enumerable.Repeat(ChargePending.Cleared, definitions.Count));

        // 1) 方向：只在「变化」时追加条目（按住不重复计数），
        //    否则实时更新最后一个条目的持续结束帧。
        RelativeInput relative = DirectionResolver.Resolve(bits, facing);
        CommandDirection direction = ToCommandDirection(relative);
        // The root's held directions and attack edge have independent clocks during HitPause.
        // Only an actual same-frame combination arms the separate helper clock.
        HeldGroundDirections reservationDirections = definitions.Any(definition => definition.ReserveOnEdgeDirection)
            ? ReservationDirections.Advance(relative, inHitPause) : default;
        CommandDirection rootDirection = reservationDirections.Resolve(direction);
        CommandDirection helperDirection = new HeldGroundDirections(relative.Forward, relative.Down, false).Resolve(direction);
        bool directionChanged = directions.Count == 0 || directions[^1].Direction != direction;
        if (directionChanged)
            directions.Add(new DirectionEntry(frame, direction, frame));
        else
            directions[^1] = directions[^1] with { EndFrame = frame };

        // Opt-in player command history. Movement/guard and charge keep SOCD history.
        bool keyboardPolicy = definitions.Any(d => d.KeyboardOverlapDirections);
        InputBits wing426Kicks = definitions.Where(d => d.KeyboardWing426)
            .Aggregate(InputBits.None, (mask, d) => mask | d.RequiredButtons);
        InputBits physical = keyboardPolicy ? bits & (InputBits.Left | InputBits.Right | InputBits.Up | InputBits.Down) : InputBits.None;
        var keyboardDirections = new List<DirectionEntry>(KeyboardDirections);
        var keyboardEdges = KeyboardEdges;
        InputBits resolved = physical;
        if (keyboardPolicy)
        {
            InputBits pressedDirections = physical & ~PhysicalDirections;
            if (pressedDirections != InputBits.None && (definitions.Any(d => d.KeyboardWing246) || wing426Kicks != InputBits.None))
            {
                // Wing records independently pressed cardinal keys, not the held diagonal or
                // a release restoring the opposite key. Do not guess order inside one tick.
                var edge = pressedDirections switch
                {
                    InputBits.Down => CommandDirection.Down,
                    InputBits.Left => facing == Facing.Left ? CommandDirection.Forward : CommandDirection.Back,
                    InputBits.Right => facing == Facing.Left ? CommandDirection.Back : CommandDirection.Forward,
                    _ => CommandDirection.Neutral, // Up or ambiguous simultaneous directional presses break the tail.
                };
                keyboardEdges = Array.AsReadOnly(KeyboardEdges.TakeLast(MaxKeyboardEdges - 1)
                    .Append(new KeyboardEdge(frame, edge, (physical & ~pressedDirections) != InputBits.None)).ToArray());
            }
            ResolveOpposites(InputBits.Left, InputBits.Right);
            ResolveOpposites(InputBits.Down, InputBits.Up);
            var commandDirection = ToCommandDirection(DirectionResolver.Resolve(resolved, facing));
            if (keyboardDirections.Count == 0 || keyboardDirections[^1].Direction != commandDirection)
                keyboardDirections.Add(new DirectionEntry(frame, commandDirection, frame));
            else
                keyboardDirections[^1] = keyboardDirections[^1] with { EndFrame = frame };
            while (keyboardDirections.Count > MaxDirectionEntries)
                keyboardDirections.RemoveAt(0);

            void ResolveOpposites(InputBits a, InputBits b)
            {
                if ((physical & (a | b)) != (a | b)) return;
                var edge = pressedDirections & (a | b);
                if (edge == a) resolved &= ~b;
                else if (edge == b) resolved &= ~a;
                else
                {
                    // Keep the last winner while both remain held; simultaneous initial edges neutralize.
                    resolved &= ~(a | b);
                    if (edge == InputBits.None)
                        resolved |= ResolvedPhysicalDirections & (a | b);
                }
            }
        }

        // 1b) 蓄力释放挂起（D51/D52/D54）：在方向历史更新后、裁剪前更新。
        UpdateChargeStates(pendings, definitions, directions, frame, direction, directionChanged);

        // 2) 按键：只认按下边沿（本帧有、上帧无）。
        InputBits attacks = bits & (DirectionResolver.AttackButtons | InputBits.Taunt);
        if ((attacks & InputBits.Taunt) != 0 && !definitions.Any(d => d.RequiredButtons == InputBits.Taunt))
            attacks &= DirectionResolver.AttackButtons;
        InputBits pressed = attacks & ~HeldAttacks;
        InputBits heldForPress = attacks;
        if ((attacks & DirectionResolver.AttackButtons) != 0)
        {
            // A simultaneous attack wins. Keep the actual taunt level in the snapshot so
            // releasing the attack while taunt remains held cannot create a new taunt edge.
            pressed &= DirectionResolver.AttackButtons;
            heldForPress &= DirectionResolver.AttackButtons;
        }
        if (pressed != InputBits.None)
            presses.Add(new PressRecord(frame, pressed, false, heldForPress,
                PressedDuringMaxActivation: inMaxActivationPause,
                PressedWhileActionLocked: actionInputLocked,
                PressedWhileAirActionLocked: airActionInputLocked,
                SampledWithActionBuffer: actionBufferFrames.HasValue));

        // 3) 裁剪过旧历史（内存上界；被裁条目已不可能参与任何匹配）。
        Prune(directions, presses, consumedEndFrames, definitions, frame);

        // Scoped root/helper clocks are independent. Other results only shift expiry if captured in SuperPause.
        for (int i = 0; i < buffer.Count; i++)
            buffer[i] = buffer[i].AdvanceClock(attacks, inHitPause, globalPaused, inMaxActivationPause, keepMaxActivationInputs);
        // Keep expired short/zero-window matches only as consumed parser tombstones until
        // their authored chord edge could no longer be matched. They can never start a move.
        for (int i = buffer.Count - 1; i >= 0; i--)
        {
            if (!buffer[i].IsExpiredAt(frame))
                continue;
            if (buffer[i].IsDuplicateGuardAt(frame))
                buffer[i] = buffer[i].Consume();
            else
                buffer.RemoveAt(i);
        }

        // Source simulations have a separate history contract. Their legacy
        // snapshots compact a redundant denial after pruning. Ordinary command
        // history must retain the sampled false value, including in Last.
        var lastObserved = Last;
        if (sourceHistory)
        {
            bool RedundantDenial(CommandMatch command) => command.AirInputUnlocked == false &&
                command.RecognizedFrame < frame && !presses.Any(p => p.Frame == command.ButtonFrame);
            for (int i = 0; i < buffer.Count; i++)
                if (RedundantDenial(buffer[i].Match))
                    buffer[i] = buffer[i].WithAirInputUnlocked(null);
            if (Last != null && RedundantDenial(Last))
                lastObserved = Last.WithAirInputUnlocked(null);
        }

        bool HoldCutInEdge(CommandMatch match) => inMaxActivationPause ||
            keepMaxActivationInputs && presses.Any(press => press.Frame == match.ButtonFrame && press.PressedDuringMaxActivation);

        // 5) 同帧所有指令一起评估，再按稳定优先级取唯一胜者（D40/D47/D53）。
        CommandMatch? best = null;
        CommandDefinition? bestDefinition = null;
        int bestEndFrame = -1;
        var candidatePressIndexes = new List<int>();
        var deferredConsumedPresses = new HashSet<int>();
        var candidateChargeIndexes = new List<int>();
        List<(CommandMatch Match, CommandDefinition Definition, int EndFrame)>? candidates =
            useCommandPriority ? new() : null;
        for (int definitionIndex = 0; definitionIndex < definitions.Count; definitionIndex++)
        {
            CommandDefinition definition = definitions[definitionIndex];
            if (!TryMatch(pendings, consumedEndFrames, definitionIndex, definition, definition.KeyboardOverlapDirections ? keyboardDirections : directions, presses, buffer,
                    deferredConsumedPresses, attacks, rootDirection, inHitPause, keyboardEdges, wing426Kicks, actionBufferFrames.HasValue,
                    frame, playerIndex, out CommandMatch? match, out int pressIndex, out int endFrame))
                continue;

            if (match.ButtonFrame >= 0 && presses.FirstOrDefault(p =>
                    p.Frame == match.ButtonFrame && p.SampledWithActionBuffer) is { SampledWithActionBuffer: true } origin)
                match = match.WithAirInputUnlocked(!origin.PressedWhileAirActionLocked);
            if (pressIndex >= 0)
                candidatePressIndexes.Add(pressIndex);
            if (definition.ChargeHoldFrames > 0)
                candidateChargeIndexes.Add(definitionIndex);
            candidates?.Add((match, definition, endFrame));

            if (best is null || IsBetterThan(match, best))
            {
                best = match;
                bestDefinition = definition;
                bestEndFrame = endFrame;
            }
        }

        // E5 组合独占：同一帧存在更长的精确组合（如 ABC）时，不再保留其子集
        // 裸键候选（AB/单键），避免爆气条件不满足时退化成闪避或普通技。
        if (candidates is { Count: > 1 })
        {
            // R9：该独占只针对裸按键组合（ABC vs AB/单键）。方向指令中的 AC/BD 是
            // 可选的 MAX 入口，能量不足时仍需保留同方向的单键普通版候选。
            candidates.RemoveAll(candidate => candidates.Any(other =>
                other.Definition.DirectionSequence.Count == 0 &&
                candidate.Definition.DirectionSequence.Count == 0 &&
                !string.Equals(other.Definition.CommandId, candidate.Definition.CommandId, StringComparison.Ordinal) &&
                other.Definition.ExactButtons &&
                other.Definition.RequiredButtons != candidate.Definition.RequiredButtons &&
                (other.Definition.RequiredButtons & candidate.Definition.RequiredButtons) ==
                candidate.Definition.RequiredButtons));
        }

        // 候选识别期间不修改按键集合：所有本帧应消费的边沿在仲裁前后统一提交，
        // 避免索引偏移、候选顺序依赖与重复消费（P2）。
        foreach (int pressIndex in deferredConsumedPresses)
            presses[pressIndex] = presses[pressIndex] with { Consumed = true };
        foreach (int pressIndex in candidatePressIndexes)
            presses[pressIndex] = presses[pressIndex] with { Consumed = true };

        if (best is null)
        {
            return new RecognitionState(frame, attacks,
                new ReadOnlyCollection<DirectionEntry>(directions),
                new ReadOnlyCollection<PressRecord>(presses),
                new ReadOnlyCollection<BufferedResult>(buffer),
                new ReadOnlyCollection<int>(consumedEndFrames),
                new ReadOnlyCollection<ChargePending>(pendings),
                lastObserved, reservationDirections, physical, new ReadOnlyCollection<DirectionEntry>(keyboardDirections), resolved, keyboardEdges);
        }

        // 蓄力是一次性资源（D53）：产生过候选的蓄力指令其释放挂起立即作废。
        foreach (int definitionIndex in candidateChargeIndexes)
            pendings[definitionIndex] = ChargePending.Cleared;

        if (candidates is null)
        {
            // Legacy D43/D47 consumes a gesture immediately and retains its one winning command.
            if (bestEndFrame >= 0)
                consumedEndFrames.Add(bestEndFrame);
            int? frames = ActionBufferOptions.EffectiveFrames(bestDefinition!, actionBufferFrames);
            buffer.Add(BufferedResult.UnscopedRecognition(best, inSuperPause, HoldCutInEdge(best), frames,
                BufferedResult.DuplicateGuard(best, bestDefinition!, frames)));
        }
        else
        {
            foreach (var candidate in candidates)
            {
                bool qualifiesForHelper = !candidate.Definition.ReserveOnEdgeDirection ||
                    candidate.Definition.DirectionSequence.Contains(helperDirection);
                // A root-only recognition leaves any independently captured helper edge available.
                if (candidate.Definition.BufferPolicy is not null)
                {
                    for (int i = buffer.Count - 1; i >= 0; i--)
                    {
                        if (!string.Equals(buffer[i].Match.CommandId, candidate.Match.CommandId, StringComparison.Ordinal))
                            continue;
                        BufferedResult helper = buffer[i].WithoutRootClock();
                        if (((globalPaused && !candidate.Definition.BufferPolicy.HelperRunsDuringGlobalPause) ||
                             !qualifiesForHelper) && !helper.IsExpiredAt(frame))
                            buffer[i] = helper;
                        else
                            buffer.RemoveAt(i);
                    }
                }
                if (candidate.EndFrame >= 0 && !consumedEndFrames.Contains(candidate.EndFrame))
                    consumedEndFrames.Add(candidate.EndFrame);
                buffer.Add(BufferedResult.Recognized(candidate.Match, candidate.Definition, inHitPause, globalPaused,
                    qualifiesForHelper, frame, inSuperPause, HoldCutInEdge(candidate.Match),
                    ActionBufferOptions.EffectiveFrames(candidate.Definition, actionBufferFrames)));
            }
        }

        return new RecognitionState(frame, attacks,
            new ReadOnlyCollection<DirectionEntry>(directions),
            new ReadOnlyCollection<PressRecord>(presses),
            new ReadOnlyCollection<BufferedResult>(buffer),
            new ReadOnlyCollection<int>(consumedEndFrames),
            new ReadOnlyCollection<ChargePending>(pendings),
            ActionBufferOptions.EffectiveFrames(bestDefinition!, actionBufferFrames) is int framesForBest
                ? best.WithActionBufferFrames(framesForBest) : best,
            reservationDirections, physical, new ReadOnlyCollection<DirectionEntry>(keyboardDirections), resolved, keyboardEdges);
    }

    /// <summary>
    /// 把缓冲中指定识别帧的所有<b>未消费</b>候选标记为已消费，返回全新状态（D60）。
    /// 结果不存在或已被消费时抛出——消费请求必须显式失败，不得静默重复。
    /// </summary>
    public RecognitionState WithResultConsumed(int recognizedFrame) => ConsumeResults(recognizedFrame, null);

    // An explicitly rejected queued gesture cannot reappear after the keyboard's aggregation
    // window as a fresh command on the same button. Other physical edges stay distinguishable.
    internal RecognitionState WithClosedActionInputConsumed(CommandMatch rejected) =>
        ConsumeResults(rejected.RecognizedFrame, null, closedButtonFrame: rejected.ButtonFrame);

    internal RecognitionState WithStartedMoveInputConsumed(int recognizedFrame) =>
        ConsumeResults(recognizedFrame, null, startedMove: true);

    internal RecognitionState WithMotionHelperRetained(CommandMatch chosen) =>
        ConsumeResults(chosen.RecognizedFrame, chosen, startedMove: true);

    private RecognitionState ConsumeResults(int recognizedFrame, CommandMatch? retainSiblingHelpers, bool startedMove = false,
        int closedButtonFrame = -1)
    {
        int index = -1;
        for (int i = 0; i < Buffer.Count; i++)
        {
            if (!Buffer[i].Consumed && Buffer[i].Match.RecognizedFrame == recognizedFrame)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            throw new InvalidOperationException(
                $"识别帧 {recognizedFrame} 的结果不存在或已被消费，不能再次消费。");
        }

        var buffer = new BufferedResult[Buffer.Count];
        for (int i = 0; i < Buffer.Count; i++)
            buffer[i] = Buffer[i];
        for (int i = index; i < buffer.Length; i++)
            if (!buffer[i].Consumed && buffer[i].Match.RecognizedFrame == recognizedFrame)
                buffer[i] = retainSiblingHelpers is { } chosen && buffer[i].Match.CommandId != chosen.CommandId &&
                    buffer[i].Match.ButtonFrame == chosen.ButtonFrame && buffer[i].Match.DirectionFrames.Count > 0
                    ? buffer[i].RetainHelperOrConsume() : buffer[i].Consume();

        // Keyboard candidates may share a pending edge during the attack aggregation window.
        // Actual move consumption is final, including across snapshot restore.
        IReadOnlyList<PressRecord> presses = Presses;
        if (closedButtonFrame >= 0 || KeyboardDirections.Count > 0 ||
            startedMove && Presses.Any(press => press.SampledWithActionBuffer))
        {
            int lastButton = buffer.Where(result => result.Match.RecognizedFrame == recognizedFrame)
                .Max(result => result.Match.ButtonFrame);
            presses = new ReadOnlyCollection<PressRecord>(Presses.Select(press =>
            {
                if (press.Frame == closedButtonFrame)
                    return press with { Consumed = true, UsedByMove = true, PreventNewChord = true };
                return press.Frame <= lastButton && closedButtonFrame < 0
                    ? press with { Consumed = true, UsedByMove = true,
                        PreventNewChord = press.PreventNewChord || (startedMove && press.SampledWithActionBuffer) }
                    : press;
            }).ToArray());
        }
        return new RecognitionState(LastObservedFrame, HeldAttacks, Directions, presses,
            new ReadOnlyCollection<BufferedResult>(buffer), ConsumedEndFrames, ChargePendings, Last, ReservationDirections, PhysicalDirections, KeyboardDirections, ResolvedPhysicalDirections, KeyboardEdges);
    }

    // Held-motion matches record the release boundary of the first step,
    // not the physical entry frame. A retained 6 from 6A therefore cannot
    // count as a newly started 623 motion merely because it was released later.
    internal bool HasFreshMotion(CommandMatch match, CommandDefinition? command, int moveStartedFrame)
    {
        if (command is null) return false;
        if (command.ChargeHoldFrames > 0 || match.SequenceLength <= 1) return true;
        if (match.SequenceStartFrame <= moveStartedFrame) return false;
        if (!command.MatchHeldMotion) return true;
        var history = command.KeyboardOverlapDirections ? KeyboardDirections : Directions;
        return history.Any(entry => entry.EndFrame == match.SequenceStartFrame - 1 &&
            entry.Frame > moveStartedFrame);
    }

    // A same-frame attack edge belongs to the jump only after the ordinary
    // state machine actually accepts PreJump. Merely holding Up during a
    // blocked/locked ground action does not authorize later air input.
    internal RecognitionState WithActualJumpEntry(int frame)
    {
        if (!Presses.Any(p => p.Frame == frame && p.SampledWithActionBuffer)) return this;
        var presses = Presses.Select(p => p.Frame == frame && p.SampledWithActionBuffer
            ? p with { PressedWhileAirActionLocked = false } : p).ToArray();
        var buffer = Buffer.Select(r => !r.Consumed && r.Match.ButtonFrame == frame
            ? r.WithAirInputUnlocked() : r).ToArray();
        var last = Last?.ButtonFrame == frame ? Last.WithAirInputUnlocked(true) : Last;
        return new RecognitionState(LastObservedFrame, HeldAttacks, Directions, Array.AsReadOnly(presses),
            Array.AsReadOnly(buffer), ConsumedEndFrames, ChargePendings, last, ReservationDirections,
            PhysicalDirections, KeyboardDirections, ResolvedPhysicalDirections, KeyboardEdges);
    }

    internal bool IsDelayedAction(CommandMatch match, int frame, bool air = false) =>
        air
            // Provenance is attached to the recognized result, so expiry of
            // the shorter physical-edge history cannot turn locked into free.
            ? match.AirInputUnlocked is bool unlocked ? !unlocked :
                Presses.Any(press => press.Frame == match.ButtonFrame && press.PressedWhileAirActionLocked) ||
                    (match.RecognizedFrame < frame && !Presses.Any(press => press.Frame == match.ButtonFrame &&
                        !press.PressedWhileAirActionLocked))
            : match.RecognizedFrame < frame || Presses.Any(press => press.Frame == match.ButtonFrame &&
                press.PressedWhileActionLocked);

    // During a forced ground lock there is no voluntary recovery slot. Retire older
    // queued actions as soon as a newer one completes, before any helper can expire.
    // Compare physical buttons, not the later frame a chord window resolves on.
    internal RecognitionState KeepLatestLockedGroundAction(FighterLogicState state, FighterDefinition definition,
        int? frames)
    {
        if (frames is null or 0 || Buffer.Count < 2 || Last?.RecognizedFrame != LastObservedFrame ||
            state is not (FighterLogicState.Hitstun or FighterLogicState.Blockstun or FighterLogicState.Knockdown or
                FighterLogicState.Wakeup or FighterLogicState.Standing or FighterLogicState.Crouching) ||
            !Presses.Any(p => p.PressedWhileActionLocked && p.Frame == Last.ButtonFrame))
            return this;

        bool AllowsQueue(BufferedResult result)
        {
            if (result.Consumed || result.Match.ButtonFrame < 0) return false;
            string id = result.Match.CommandId;
            if (definition.ReservedGroundCommand(id) is { } reserved && !AllowsReservation(reserved, result))
                return false;
            bool GroundMove(MoveDefinition move) => (move.AllowedFrom & MoveAllowedStates.GroundIdle) != 0 &&
                ActionBufferOptions.CanQueue(move, frames);
            return definition.FindMoves(id).Any(GroundMove) || definition.FindMaxModeMoves(id).Any(GroundMove);
        }

        // A bare button decoded late is not a second gesture. An unqueued
        // motion (246C) cannot evict a queued kick via its delayed C, either.
        // A contextual throw still allows the normal if the opponent is out of range.
        bool SameButtonMotion(CommandMatch button, BufferedResult prior) =>
            !prior.Consumed && prior.Match.ButtonFrame == button.ButtonFrame && prior.Match.SequenceLength > 1 &&
            prior.Match.RecognizedFrame < button.RecognizedFrame && prior.Match.Priority > button.Priority &&
            definition.ReservedGroundCommand(prior.Match.CommandId)?.GroundReservationTarget is null &&
            definition.FindCommandById(prior.Match.CommandId)?.RequiredButtons ==
            definition.FindCommandById(button.CommandId)?.RequiredButtons;

        int latest = -1;
        var queued = new List<(int Index, bool Delayed)>();
        for (int i = 0; i < Buffer.Count; ++i)
        {
            if (!AllowsQueue(Buffer[i])) continue;
            var match = Buffer[i].Match;
            bool delayed = match.SequenceLength == 0 && Buffer.Any(prior => SameButtonMotion(match, prior));
            // Leave an unqueued motion's fallback to normal CMD arbitration.
            // It neither advances the queue nor owns a queued button to retire.
            if (delayed && !Buffer.Any(prior => SameButtonMotion(match, prior) && AllowsQueue(prior))) continue;
            queued.Add((i, delayed));
            if (!delayed) latest = Math.Max(latest, match.ButtonFrame);
        }
        if (queued.Count < 2 || latest < 0) return this;

        BufferedResult[]? updated = null;
        foreach (var (i, delayed) in queued)
        {
            var candidate = Buffer[i];
            if (!delayed && candidate.Match.ButtonFrame == latest) continue;
            updated ??= Buffer.ToArray();
            updated[i] = candidate.Consume();
        }
        return updated is null ? this : ReplaceStepBuffer(Array.AsReadOnly(updated));
    }

    // Once a voluntary action ends or is interrupted its earlier alternatives must not
    // leak through the ordinary queue. Keep consumed entries for parser edge deduplication.
    internal RecognitionState DiscardActionAlternatives(int frame, bool includeCurrentFrame = false)
    {
        var discarded = Buffer.Where(result => !result.Consumed &&
            (IsDelayedAction(result.Match, frame) || includeCurrentFrame)).ToArray();
        if (discarded.Length == 0)
            return this;
        var edges = new HashSet<int>(discarded.Select(result => result.Match.ButtonFrame));
        var buffer = Buffer.Select(result => !result.Consumed &&
            (IsDelayedAction(result.Match, frame) || includeCurrentFrame) ? result.Consume() : result).ToArray();
        var presses = Presses.Select(press => edges.Contains(press.Frame)
            ? press with { Consumed = true, UsedByMove = true, PreventNewChord = press.SampledWithActionBuffer }
            : press).ToArray();
        return new RecognitionState(LastObservedFrame, HeldAttacks, Directions, Array.AsReadOnly(presses),
            Array.AsReadOnly(buffer), ConsumedEndFrames, ChargePendings, Last, ReservationDirections,
            PhysicalDirections, KeyboardDirections, ResolvedPhysicalDirections, KeyboardEdges);
    }

    internal RecognitionState WithReservedGroundInputConsumed(int recognizedFrame, int frame)
    {
        RecognitionState chosen = WithResultConsumed(recognizedFrame);
        return frame != recognizedFrame && Buffer.Any(result => !result.Consumed && result.Match.RecognizedFrame == frame)
            ? chosen.WithResultConsumed(frame) : chosen;
    }

    // A successful tech also spends its V2 physical edges. Delayed and rolling
    // chords can otherwise recognize them again after the result queue is cleared.
    internal RecognitionState WithTechInputConsumed(InputBits buttons)
    {
        var presses = Presses.Select(press => press.SampledWithActionBuffer && (press.Bits & buttons) != 0
            ? press with { Consumed = true, UsedByMove = true, PreventNewChord = true } : press).ToArray();
        return new RecognitionState(LastObservedFrame, HeldAttacks, Directions, Array.AsReadOnly(presses),
            Empty.Buffer, ConsumedEndFrames, ChargePendings, Last, ReservationDirections,
            PhysicalDirections, KeyboardDirections, ResolvedPhysicalDirections, KeyboardEdges);
    }

    // Object alternatives exist only inside the normal eligibility/priority decision;
    // they are not physically recognized commands, and must never enter the committed queue.
    internal RecognitionState WithStepObjectCandidates(IReadOnlyList<BufferedResult> choices) =>
        choices.Count==0 ? this : ReplaceStepBuffer(Array.AsReadOnly(Buffer.Concat(choices).ToArray()));

    internal RecognitionState WithoutStepObjectCandidates(IReadOnlyList<BufferedResult> choices) =>
        choices.Count==0 ? this : ReplaceStepBuffer(Array.AsReadOnly(Buffer.Where(r=>
            !choices.Any(c=>ReferenceEquals(c.Match,r.Match))).ToArray()));

    // Eligibility is a view over recognition, never an input edge, stored buffer or snapshot.
    private Func<string,bool>? _stepCommandGate;
    internal bool CanUseThisStep(string id)=>_stepCommandGate?.Invoke(id)??true;
    internal IEnumerable<BufferedResult> CandidatesThisStep=>_stepCommandGate is null ? Buffer : Buffer.Where(r=>CanUseThisStep(r.Match.CommandId));
    internal RecognitionState WithStepGate(Func<string,bool>? gate){
        if(gate is null && _stepCommandGate is null)return this;
        var view=ReplaceStepBuffer(Buffer);view._stepCommandGate=gate;return view;
    }
    private RecognitionState ReplaceStepBuffer(IReadOnlyList<BufferedResult> buffer) =>
        new(LastObservedFrame,HeldAttacks,Directions,Presses,buffer,ConsumedEndFrames,
            ChargePendings,Last,ReservationDirections,PhysicalDirections,KeyboardDirections,ResolvedPhysicalDirections,KeyboardEdges);

    /// <summary>丢弃全部识别结果缓冲（回合终局演出期间禁止再启动新招式）。</summary>
    internal RecognitionState WithoutBufferedResults() => new(LastObservedFrame, HeldAttacks, Directions, Presses,
        new ReadOnlyCollection<BufferedResult>(Array.Empty<BufferedResult>()),
        ConsumedEndFrames, ChargePendings, Last, ReservationDirections, PhysicalDirections, KeyboardDirections, ResolvedPhysicalDirections, KeyboardEdges);

    /// <summary>
    /// 更新每条蓄力指令的「释放挂起」状态（D51/D52/D54，规则与 03B 一致）：
    /// 1) 当前方向 == 蓄力方向 → 挂起作废、重新计数；
    /// 2) 本帧刚离开蓄力方向 → 进入中立或尾段方向则快照挂起，进入无关方向则立即失效；
    /// 3) 挂起期间出现无关方向 → 立即失效。
    /// </summary>
    private static void UpdateChargeStates(
        List<ChargePending> pendings,
        IReadOnlyList<CommandDefinition> definitions,
        List<DirectionEntry> directions,
        int frame,
        CommandDirection current,
        bool directionChanged)
    {
        for (int definitionIndex = 0; definitionIndex < definitions.Count; definitionIndex++)
        {
            CommandDefinition definition = definitions[definitionIndex];
            if (definition.ChargeHoldFrames <= 0)
                continue; // 非蓄力指令没有蓄力进度。

            ChargePending pending = pendings[definitionIndex];
            CommandDirection chargeDirection = definition.DirectionSequence[0];

            bool Charges(CommandDirection value) => value == chargeDirection ||
                definition.ChargeDownDiagonals && value is CommandDirection.DownBack or CommandDirection.DownForward;

            if (Charges(current))
            {
                // 正在（重新）保持蓄力方向：挂起作废，重新计数。
                pendings[definitionIndex] = ChargePending.Cleared;
                continue;
            }

            if (directionChanged && directions.Count >= 2 &&
                Charges(directions[^2].Direction))
            {
                // 本帧刚从蓄力方向离开：进入中立（含 SOCD 中立）或尾段方向 → 释放挂起；
                // 直接进入无关方向 → 蓄力立即失效（不产生挂起，明确规则）。
                if (current == CommandDirection.Neutral || IsTailDirection(definition, current))
                {
                    int heldIndex = directions.Count - 2;
                    while (heldIndex > 0 && Charges(directions[heldIndex - 1].Direction))
                        heldIndex--;
                    pendings[definitionIndex] = new ChargePending(
                        HasPending: true,
                        AmountHeld: frame - directions[heldIndex].Frame,
                        ReleasedAtFrame: frame);
                }
                else
                {
                    pendings[definitionIndex] = ChargePending.Cleared;
                }

                continue;
            }

            if (pending.HasPending && current != CommandDirection.Neutral &&
                !IsTailDirection(definition, current))
            {
                // 释放窗口内出现无关方向 → 立即失效（明确规则，不允许蒙混）。
                pendings[definitionIndex] = ChargePending.Cleared;
            }
        }
    }

    /// <summary><paramref name="direction"/> 是否在该指令方向序列的尾部（第 2 个及以后元素）中。</summary>
    private static bool IsTailDirection(CommandDefinition definition, CommandDirection direction)
    {
        IReadOnlyList<CommandDirection> sequence = definition.DirectionSequence;
        for (int i = 1; i < sequence.Count; i++)
        {
            if (sequence[i] == direction)
                return true;
        }

        return false;
    }

    /// <summary>
    /// 尝试匹配一条指令（规则与 03B 一致，含 D54 下界）。
    /// 返回匹配结果、所用按键边沿的工作副本索引（-1 = 纯方向指令）与末方向帧号。
    /// </summary>
    private static bool TryMatch(
        IReadOnlyList<ChargePending> pendings,
        IReadOnlyList<int> consumedEndFrames,
        int definitionIndex,
        CommandDefinition definition,
        List<DirectionEntry> directions,
        List<PressRecord> presses,
        List<BufferedResult> buffer,
        HashSet<int> deferredConsumedPresses,
        InputBits heldAttacks,
        CommandDirection rootDirection,
        bool inHitPause,
        IReadOnlyList<KeyboardEdge> keyboardEdges,
        InputBits wing426Kicks,
        bool rejectStartedEdges,
        int frame,
        int playerIndex,
        out CommandMatch match,
        out int pressIndex,
        out int matchedEndFrame)
    {
        match = null!;
        pressIndex = -1;
        matchedEndFrame = -1;

        IReadOnlyList<CommandDirection> sequence = definition.DirectionSequence;

        if (definition.ReserveGroundInput && !definition.MatchHeldMotion)
        {
            // The original CMD gate (x + holdfwd + !holddown, or the latched frozen direction)
            // decides candidate creation; the helper latch extends it at consumption time in
            // AllowsReservation. Deferred placeholders without the edge flag keep the
            // immediate direction gate below.
            if (definition.ReserveOnEdgeDirection
                ? !inHitPause && !sequence.Contains(rootDirection)
                : definition.BufferLifetimeFrames == 0 && definition.BufferPolicy is null &&
                  !sequence.Contains(directions[^1].Direction))
                return false;
            pressIndex = FindPressIndex(presses, definition.RequiredButtons, frame, tolerance: 0, directional: sequence.Count > 0);
            if (pressIndex < 0)
                return false;
            // A held direction qualifies on each new edge without consuming the motion history.
            match = CreateMatch(definition, playerIndex, frame, frame, directions, 0, 0, presses[pressIndex].Frame);
            return true;
        }

        // 裸按键指令（D56）：空方向序列 + 攻击键——不依赖方向历史，
        // 仅当帧的未消费按键边沿可完成（旧边沿已被消费或按容差裁剪）。
        if (sequence.Count == 0)
        {
            // 滚动组合（实机按键冲突）：窗口内出现全部所需按键的按下边沿即可，
            // 不要求三键在同一帧同时按住；用于无法物理保持 A+B+C 的键盘。
            if (definition.RollingChordFrames > 0 &&
                TryMatchRollingChord(presses, definition, frame, rejectStartedEdges, out int rollingButtonFrame,
                    out List<int> rollingIndexes) &&
                !buffer.Any(result =>
                    string.Equals(result.Match.CommandId, definition.CommandId, StringComparison.Ordinal) &&
                    result.Match.ButtonFrame == rollingButtonFrame))
            {
                match = CreateMatch(definition, playerIndex, frame, sequenceStartFrame: frame,
                    directions, endIndex: 0, matchElementCount: 0, rollingButtonFrame);
                // 不删除/不立即改标记：统一在候选仲裁后提交消费，避免索引偏移与顺序依赖。
                foreach (int index in rollingIndexes)
                    deferredConsumedPresses.Add(index);
                pressIndex = -1;
                matchedEndFrame = -1;
                return true;
            }
            // E5 组合窗口：最近一次攻击键按下后先等待若干帧，让更长的组合（ABC）
            // 有机会在本键被单键/双键指令抢走之前完成。0 = 立即匹配（历史行为）。
            if (definition.ChordWindowFrames > 0 && presses.Count > 0 &&
                frame - presses[^1].Frame < definition.ChordWindowFrames)
                return false;

            int barePressIndex;
            bool windowed = definition.ChordWindowFrames > 0;
            if (definition.MatchHeldChord)
            {
                // 按住组合：用边沿发生时的按住集合判断组合是否成立；
                // 窗口内已经松开也能完成，避免点按 AB/ABC 被释放抢先。
                barePressIndex = FindChordEdge(presses, definition.RequiredButtons, heldAttacks, frame,
                    definition.ChordWindowFrames, ignoreConsumed: windowed,
                    exact: definition.ExactButtons, rejectUsedByMove: rejectStartedEdges);
            }
            else
            {
                // 组合窗口内的按下边沿仍然有效（窗口 = 允许的最大帧距）。
                barePressIndex = FindPressIndex(presses, definition.RequiredButtons, frame,
                    tolerance: definition.ChordWindowFrames, exact: definition.ExactButtons,
                    ignoreConsumed: windowed, rejectReusedAction: rejectStartedEdges);
            }
            // While a genuine independently pressed 4 -> 2 prefix is
            // still open, defer only the exact single kick's bare fallback
            // for at most two ticks. The old physical edge is kept; do not
            // manufacture a new button if the 6 never arrives.
            bool wingKick = definition.RequiredButtons is (InputBits.LightKick or InputBits.HeavyKick) &&
                (wing426Kicks & definition.RequiredButtons) != 0 && definition.ExactButtons && !definition.MatchHeldChord;
            if (wingKick && barePressIndex < 0 && !windowed)
            {
                // A throw candidate may have recognized D without starting a move.
                // That parser-consumed edge must still permit the ordinary fallback.
                barePressIndex = presses.FindLastIndex(p => frame - p.Frame == Wing426EarlyKickFrames &&
                    p.Bits == definition.RequiredButtons && !p.UsedByMove && !p.PreventNewChord &&
                    IsWing426PrefixKick(p, keyboardEdges, wing426Kicks) &&
                    !keyboardEdges.Any(e => e.Frame > p.Frame && e.Direction == CommandDirection.Forward));
            }
            if (barePressIndex < 0)
                return false;
            if (wingKick && frame - presses[barePressIndex].Frame < Wing426EarlyKickFrames &&
                IsWing426PrefixKick(presses[barePressIndex], keyboardEdges, wing426Kicks) &&
                !keyboardEdges.Any(e => e.Frame > presses[barePressIndex].Frame && e.Direction == CommandDirection.Forward))
                return false;
            // 等待窗口结束的命令可以复用已被占位/单键消费的边沿；同一边沿只能
            // 完成一次该命令，因此用已识别缓冲去重，并在命中后移除边沿。
            int bareButtonFrame = presses[barePressIndex].Frame;
            if (windowed && buffer.Any(result =>
                    string.Equals(result.Match.CommandId, definition.CommandId, StringComparison.Ordinal) &&
                    result.Match.ButtonFrame == bareButtonFrame))
                return false;

            match = CreateMatch(definition, playerIndex, frame, sequenceStartFrame: frame,
                directions, endIndex: 0, matchElementCount: 0, bareButtonFrame);
            if (windowed)
            {
                deferredConsumedPresses.Add(barePressIndex);
                pressIndex = -1;
            }
            else
            {
                pressIndex = barePressIndex;
            }
            matchedEndFrame = -1; // 裸按键没有方向手势；按键边沿消费已防止重复触发。
            return true;
        }

        if (definition.MatchHeldMotion)
            return TryMatchHeldMotion(definition, directions, presses, consumedEndFrames, frame, playerIndex,
                out match, out pressIndex, out matchedEndFrame);

        if (definition.MatchHeldDirection)
        {
            if (directions[^1].Direction != sequence[0])
                return false;
            int heldPress = FindPressIndex(presses, definition.RequiredButtons, frame, tolerance: 0, directional: true);
            if (heldPress < 0)
                return false;
            match = CreateMatch(definition, playerIndex, frame, directions[^1].Frame, directions,
                directions.Count - 1, 1, presses[heldPress].Frame);
            pressIndex = heldPress;
            matchedEndFrame = directions[^1].Frame;
            return true;
        }

        // 蓄力指令（D51）：蓄力方向来自释放挂起状态（与历史条目解耦），
        // 历史只需容纳「尾段」（第 2 个及以后元素）；普通指令需要完整序列。
        bool isCharge = definition.ChargeHoldFrames > 0;
        int matchElementCount = isCharge ? sequence.Count - 1 : sequence.Count;
        // 从最近的方向条目向前尝试：末方向不必是「当前方向」——
        // 允许在容差窗口内稍早完成（D39）。
        for (int endIndex = directions.Count - 1; endIndex >= matchElementCount - 1; endIndex--)
        {
            int endFrame = directions[endIndex].Frame;

            // 帧号随索引递增：更早的条目只会离当前帧更远，可以直接停。
            if (frame - endFrame > definition.ButtonToleranceFrames)
                break;

            // 已被其他指令消费过的方向手势，不能再被本指令借来匹配（D43/D47）。
            if (consumedEndFrames.Contains(endFrame))
                continue;

            int[]? matchedFrames = null;
            int startFrame;
            if (isCharge)
            {
                // 蓄力检查（D51/D52/D54）：蓄力量与释放窗口来自释放挂起状态。
                // 保持时长不受 MaxSequenceFrames 约束；蓄力不足不能靠释放窗口补足；
                // 尾段必须属于本次释放之后（下界），窗口已过不得匹配（上界）。
                ChargePending pending = pendings[definitionIndex];
                if (!pending.HasPending)
                    continue;
                if (pending.AmountHeld < definition.ChargeHoldFrames)
                    continue;
                if (endFrame < pending.ReleasedAtFrame)
                    continue;
                if (endFrame - pending.ReleasedAtFrame > definition.ChargeReleaseToleranceFrames)
                    continue;

                // 蓄力起始帧 = 释放帧 − 蓄力量（即使起始条目已被裁剪也可还原）。
                startFrame = pending.ReleasedAtFrame - pending.AmountHeld;
            }
            else
            {
                // E5：正式玩家配置可允许方向之间短暂 Neutral（预算按指令配置）。
                // 0 预算时与历史严格相邻合同完全一致。
                if (!TryMatchDirections(directions, endIndex, sequence, matchElementCount,
                        definition.KeyboardNeutralGapFrames > 0 ? definition.KeyboardNeutralGapFrames : definition.NeutralGapFrames,
                        definition.KeyboardNeutralGapFrames > 0 ? Math.Max(1, definition.NeutralGapEntries) : definition.NeutralGapEntries,
                        definition.TransitionGapFrames, definition.TransitionGapEntries,
                        out int startIndex, out _, out _, out matchedFrames,
                        keyboardTransitions: definition.KeyboardOverlapDirections,
                        perStepNeutralBudget: definition.KeyboardNeutralGapFrames > 0))
                    continue;
                startFrame = directions[startIndex].Frame;

                // 首尾跨度超时——仅普通方向指令（D51：蓄力不适用）。
                if (endFrame - startFrame > definition.MaxSequenceFrames)
                    continue;
            }

            // 蓄力 = 尾段、普通 = 完整序列：必须在压缩历史中连续且顺序一致。
            if (isCharge && !MatchesEndingAt(directions, endIndex, sequence, matchElementCount))
                continue;

            // 纯方向指令：只在末方向进入的那一帧触发，避免按住重复触发。
            if (definition.RequiredButtons == InputBits.None)
            {
                if (endFrame != frame)
                    continue;

                match = CreateMatch(definition, playerIndex, frame, startFrame, directions,
                    endIndex, matchElementCount, buttonFrame: -1, matchedFrames);
                matchedEndFrame = endFrame;
                return true;
            }

            int foundPressIndex = FindPressIndex(presses, definition.RequiredButtons, endFrame,
                definition.ButtonToleranceFrames, exact: definition.ExactButtons, directional: true);
            if (foundPressIndex < 0)
                continue;

            match = CreateMatch(definition, playerIndex, frame, startFrame, directions,
                endIndex, matchElementCount, presses[foundPressIndex].Frame, matchedFrames);
            pressIndex = foundPressIndex;
            matchedEndFrame = endFrame;
            return true;
        }

        return definition.KeyboardWing246 &&
            TryMatchWing246(definition, keyboardEdges, presses, consumedEndFrames, frame, playerIndex,
                out match, out pressIndex, out matchedEndFrame) ||
            definition.KeyboardWing426 &&
            TryMatchWing426(definition, keyboardEdges, directions, presses, consumedEndFrames, frame, playerIndex,
                out match, out pressIndex, out matchedEndFrame);
    }

    private static bool IsWing426PrefixKick(PressRecord press, IReadOnlyList<KeyboardEdge> edges, InputBits enabled)
    {
        if (press.Bits is not (InputBits.LightKick or InputBits.HeavyKick) ||
            (enabled & press.Bits) == 0 || press.Held != press.Bits)
            return false;

        int index = edges.Count - 1;
        while (index >= 0 && edges[index].Frame > press.Frame)
            index--;
        return index >= 1 && edges[index - 1].Direction == CommandDirection.Back &&
            edges[index].Direction == CommandDirection.Down &&
            edges[index].Frame - edges[index - 1].Frame <= Wing426EdgeGapFrames &&
            press.Frame - edges[index].Frame <= Wing426EdgeGapFrames;
    }

    private static bool TryMatchWing426(CommandDefinition definition, IReadOnlyList<KeyboardEdge> edges,
        IReadOnlyList<DirectionEntry> directions, List<PressRecord> presses, IReadOnlyList<int> consumedEndFrames,
        int frame, int playerIndex, out CommandMatch match, out int pressIndex, out int matchedEndFrame)
    {
        match = null!;
        pressIndex = -1;
        matchedEndFrame = -1;
        if (edges.Count < 3)
            return false;

        var back = edges[^3];
        var down = edges[^2];
        var forward = edges[^1];
        if (back.Direction != CommandDirection.Back || down.Direction != CommandDirection.Down ||
            forward.Direction != CommandDirection.Forward || !(back.Overlap || down.Overlap || forward.Overlap) ||
            down.Frame - back.Frame > Wing426EdgeGapFrames || forward.Frame - down.Frame > Wing426EdgeGapFrames)
            return false;

        // The raw F edge may occur while Down/Back are still held. The
        // final clean forward transition (if any) is also a valid short
        // button anchor, but the entire gesture remains bounded.
        int anchor = forward.Frame;
        var final = directions.LastOrDefault(d => d.Frame >= forward.Frame && d.Direction == CommandDirection.Forward);
        if (final.Direction == CommandDirection.Forward && final.Frame >= forward.Frame)
            anchor = final.Frame;
        if (anchor - back.Frame > definition.MaxSequenceFrames || frame - anchor > definition.ButtonToleranceFrames ||
            consumedEndFrames.Contains(forward.Frame) || consumedEndFrames.Contains(anchor))
            return false;

        int button = FindPressIndex(presses, definition.RequiredButtons, anchor, definition.ButtonToleranceFrames,
            exact: true, ignoreConsumed: true, rejectUsedByMove: true, directional: true,
            earliest: Math.Max(down.Frame, forward.Frame - Wing426EarlyKickFrames));
        if (button < 0 || presses[button].Held != definition.RequiredButtons)
            return false;

        pressIndex = button;
        matchedEndFrame = forward.Frame;
        match = new CommandMatch(definition.CommandId, playerIndex, frame, back.Frame, forward.Frame,
            presses[button].Frame, definition.Priority, 3, checked(frame + definition.BufferLifetimeFrames),
            [back.Frame, down.Frame, forward.Frame]);
        return true;
    }

    private static bool TryMatchWing246(CommandDefinition definition, IReadOnlyList<KeyboardEdge> edges,
        List<PressRecord> presses, IReadOnlyList<int> consumedEndFrames, int frame, int playerIndex,
        out CommandMatch match, out int pressIndex, out int matchedEndFrame)
    {
        match = null!;
        pressIndex = -1;
        matchedEndFrame = -1;
        if (edges.Count < 3 || edges[^1].Direction != CommandDirection.Forward)
            return false;

        int end = edges[^1].Frame;
        if (frame - end > definition.ButtonToleranceFrames || consumedEndFrames.Contains(end))
            return false;
        int back = edges.Count - 2;
        if (edges[back].Direction == CommandDirection.Down)
            back--; // Wing also maps the strict edge tail 2→4→2→6.
        int start = back - 1;
        if (start < 0 || edges[back].Direction != CommandDirection.Back ||
            edges[start].Direction != CommandDirection.Down || end - edges[start].Frame > definition.MaxSequenceFrames)
            return false;
        // Clean 246 uses the existing parser and its exact neutral/transition budgets.
        // This alternative is only for hidden cardinal edges or Wing's distinct 2426 tail.
        if (back == edges.Count - 2 && !edges[start].Overlap && !edges[back].Overlap && !edges[^1].Overlap)
            return false;
        for (int i = start + 1; i < edges.Count; i++)
            if (edges[i].Frame - edges[i - 1].Frame > Wing246EdgeGapFrames)
                return false;

        // Recover a pending early press, but never reuse a button that already started another move.
        // The initiating attack cannot be reused as the new super's button.
        int button = FindPressIndex(presses, definition.RequiredButtons, end, definition.ButtonToleranceFrames,
            exact: definition.ExactButtons, ignoreConsumed: true, rejectUsedByMove: true, directional: true,
            earliest: Math.Max(edges[back].Frame, end - Wing246EarlyButtonFrames));
        if (button < 0)
            return false;

        pressIndex = button;
        matchedEndFrame = end;
        int[] frames = edges.Skip(start).Select(edge => edge.Frame).ToArray();
        match = new CommandMatch(definition.CommandId, playerIndex, frame, frames[0], end, presses[button].Frame,
            definition.Priority, frames.Length, checked(frame + definition.BufferLifetimeFrames), frames);
        return true;
    }

    private static bool TryMatchHeldMotion(CommandDefinition definition, List<DirectionEntry> directions,
        List<PressRecord> presses, IReadOnlyList<int> consumedEndFrames, int frame, int playerIndex,
        out CommandMatch match, out int pressIndex, out int matchedEndFrame)
    {
        match = null!;
        matchedEndFrame = -1;
        pressIndex = FindPressIndex(presses, definition.RequiredButtons, frame,
            tolerance: definition.KeyboardOverlapDirections ? definition.ButtonToleranceFrames : 0,
            exact: definition.ExactButtons, ignoreConsumed: definition.KeyboardOverlapDirections,
            rejectUsedByMove: definition.KeyboardOverlapDirections, directional: true);
        IReadOnlyList<CommandDirection> sequence = definition.DirectionSequence;
        if (pressIndex < 0)
            return false;

        var matched = new int[sequence.Count];
        for (int end = directions.Count - 1; end >= 0; end--)
        {
            if (frame - directions[end].Frame > definition.MaxSequenceFrames)
                break;
            if (directions[end].Direction == sequence[^1] &&
                MatchHeldDirections(directions, sequence, end, matched, definition))
            {
                // The newest completed motion owns the button, including when it was already used.
                if (frame - matched[0] > definition.MaxSequenceFrames || consumedEndFrames.Contains(matched[^1]))
                    return false;
                matchedEndFrame = matched[^1];
                match = new CommandMatch(definition.CommandId, playerIndex, frame, matched[0], matchedEndFrame, presses[pressIndex].Frame,
                    definition.Priority, matched.Length, checked(frame + definition.BufferLifetimeFrames), matched);
                return true;
            }
            // A separate button step can finish a prior motion after intervening directions.
            if (!definition.MatchCompletedMotion)
                break;
        }
        return false;
    }

    private static bool MatchHeldDirections(List<DirectionEntry> directions, IReadOnlyList<CommandDirection> sequence,
        int cursor, int[] matched, CommandDefinition definition)
    {
        if (MatchStrictHeldDirections(directions, sequence, cursor, matched, definition.MatchInitialCardinalRelease))
            return true;
        if (!definition.KeyboardOverlapDirections || !TryMatchDirections(directions, cursor, sequence, sequence.Count,
                definition.NeutralGapFrames, definition.NeutralGapEntries,
                definition.TransitionGapFrames, definition.TransitionGapEntries,
                out int start, out _, out _, out var frames, keyboardTransitions: true,
                initialCardinalRelease: definition.MatchInitialCardinalRelease))
            return false;
        Array.Copy(frames!, matched, matched.Length);
        matched[0] = directions[start].EndFrame + 1;
        return true;
    }

    private static bool MatchStrictHeldDirections(List<DirectionEntry> directions, IReadOnlyList<CommandDirection> sequence,
        int cursor, int[] matched, bool matchInitialCardinalRelease)
    {
        for (int element = sequence.Count - 1; element >= 0; element--)
        {
            while (cursor >= 0 && directions[cursor].Direction == CommandDirection.Neutral)
                cursor--;
            if (cursor < 0)
                return false;
            DirectionEntry direction = directions[cursor--];
            bool initialRelease = element == 0 && matchInitialCardinalRelease;
            if (direction.Direction != sequence[element] &&
                !(initialRelease && IncludesCardinal(direction.Direction, sequence[element])))
                return false;
            // The first source step is a release. Its timer starts when the held interval ends.
            matched[element] = element == 0 ? direction.EndFrame + 1 : direction.Frame;
        }
        return true;
    }

    private static bool IncludesCardinal(CommandDirection held, CommandDirection cardinal) => cardinal switch
    {
        CommandDirection.Forward => held is CommandDirection.DownForward or CommandDirection.UpForward,
        CommandDirection.Back => held is CommandDirection.DownBack or CommandDirection.UpBack,
        CommandDirection.Down => held is CommandDirection.DownForward or CommandDirection.DownBack,
        CommandDirection.Up => held is CommandDirection.UpForward or CommandDirection.UpBack,
        _ => false,
    };

    /// <summary>检查压缩历史的 <paramref name="endIndex"/> 结尾是否恰好等于序列的最后
    /// <paramref name="elementCount"/> 个元素（蓄力 = 尾段，普通 = 完整序列）。</summary>
    private static bool MatchesEndingAt(
        List<DirectionEntry> directions,
        int endIndex,
        IReadOnlyList<CommandDirection> sequence,
        int elementCount)
    {
        for (int k = 0; k < elementCount; k++)
        {
            if (directions[endIndex - k].Direction != sequence[sequence.Count - 1 - k])
                return false;
        }

        return true;
    }

    /// <summary>
    /// 普通方向序列匹配（E5 容错）：允许在序列元素之间跳过 Neutral 条目，
    /// 历史配置按整段累计预算；显式玩家策略按每对相邻元素预算，整招总时限仍由外层检查。
    /// 预算为 0 时等价于严格相邻；输出的跳过帧/条目数仍是累计审计值。
    /// 输出最旧元素的索引、跳过的条目/帧数，以及各元素的进入帧（旧 → 新）。
    /// </summary>
    private static bool TryMatchDirections(
        List<DirectionEntry> directions,
        int endIndex,
        IReadOnlyList<CommandDirection> sequence,
        int elementCount,
        int gapFrames,
        int gapEntries,
        int transitionFrames,
        int transitionEntries,
        out int startIndex,
        out int skippedEntries,
        out int skippedFrames,
        out int[]? matchedFrames,
        bool keyboardTransitions = false, bool initialCardinalRelease = false,
        bool perStepNeutralBudget = false)
    {
        startIndex = endIndex;
        skippedEntries = 0;
        skippedFrames = 0;
        matchedFrames = null;
        int cursor = endIndex;
        int transitionEntryCount = 0;
        int transitionFrameCount = 0;
        var frames = new int[elementCount];

        for (int k = 0; k < elementCount; k++)
        {
            int stepSkippedFrames = 0;
            int stepSkippedEntries = 0;
            int element = sequence.Count - 1 - k;
            bool Matches(CommandDirection direction) => direction == sequence[element] ||
                (element == 0 && initialCardinalRelease && IncludesCardinal(direction, sequence[element]));
            // 只允许元素之间的间隔（k > 0）；末元素必须直接命中，
            // 否则由外层 endIndex 继续向前尝试（既有的按键容差窗口）。
            if (k > 0 && (gapEntries > 0 || transitionEntries > 0))
            {
                while (cursor >= 0 && !Matches(directions[cursor].Direction))
                {
                    DirectionEntry skipped = directions[cursor];
                    int length = skipped.EndFrame - skipped.Frame + 1;
                    if (skipped.Direction == CommandDirection.Neutral)
                    {
                        // Neutral 间隔有独立预算，历史配置（0）完全不允许跳过。
                        if (gapEntries == 0 || (perStepNeutralBudget ? stepSkippedEntries : skippedEntries) >= gapEntries)
                            return false;
                        if ((perStepNeutralBudget ? stepSkippedFrames : skippedFrames) + length > gapFrames)
                            return false;
                        skippedFrames += length;
                        skippedEntries++;
                        stepSkippedFrames += length;
                        stepSkippedEntries++;
                    }
                    else
                    {
                        // 过渡方向（不属于序列的额外方向条目）有独立预算。
                        // 序列内方向出现在错误位置时立即拒绝，不消耗预算。
                        bool bridge = keyboardTransitions && k > 0 &&
                            IncludesCardinal(skipped.Direction, sequence[element]) &&
                            IncludesCardinal(skipped.Direction, sequence[element + 1]);
                        if (transitionEntries == 0 || transitionEntryCount >= transitionEntries ||
                            (sequence.Contains(skipped.Direction) && !bridge))
                            return false;
                        if (transitionFrameCount + length > transitionFrames)
                            return false;
                        transitionFrameCount += length;
                        transitionEntryCount++;
                    }
                    cursor--;
                }
            }

            if (cursor < 0 || !Matches(directions[cursor].Direction))
                return false;
            frames[elementCount - 1 - k] = directions[cursor].Frame;
            startIndex = cursor;
            cursor--;
        }

        matchedFrames = frames;
        return true;
    }

    /// <summary>
    /// 在未消费的按键边沿中找一条能完成指令的：必须<b>同一帧</b>包含全部所需按键，
    /// 且与末方向帧的差值在容差内。多个候选时取<b>离末方向最近</b>的；
    /// 并列则取更晚的一帧（确定性规则）。返回工作副本索引（-1 = 无候选）。
    /// </summary>
    private static int FindPressIndex(
        List<PressRecord> presses,
        InputBits requiredButtons,
        int endFrame,
        int tolerance,
        bool exact = false,
        bool ignoreConsumed = false,
        bool rejectUsedByMove = false,
        int earliest = 0,
        bool rejectReusedAction = false,
        bool directional = false)
    {
        int bestIndex = -1;
        int bestDistance = int.MaxValue;
        const InputBits cdChord = InputBits.HeavyPunch | InputBits.HeavyKick;

        for (int i = 0; i < presses.Count; i++)
        {
            PressRecord press = presses[i];
            if (press.Frame < earliest || (press.Consumed && !ignoreConsumed) ||
                (rejectUsedByMove && press.UsedByMove) || (rejectReusedAction && press.PreventNewChord))
                continue;
            // Motion commands never let a C+D chord stand in for lone C/D (24CD != 24C, 3CD != 3C).
            // Bare-button non-exact fallbacks (e.g. 2CD -> crouching C when CD is not reserved) keep legacy rules.
            if (directional && (press.Bits & cdChord) == cdChord && (requiredButtons & cdChord) != cdChord)
                continue;
            if (exact ? press.Bits != requiredButtons : (press.Bits & requiredButtons) != requiredButtons)
                continue;

            int distance = Math.Abs(press.Frame - endFrame);
            if (distance > tolerance)
                continue;

            if (distance < bestDistance ||
                (distance == bestDistance && bestIndex >= 0 && press.Frame > presses[bestIndex].Frame))
            {
                bestIndex = i;
                bestDistance = distance;
            }
        }

        return bestIndex;
    }

    /// <summary>
    /// 滚动组合：窗口内的未消费按下边沿合并后覆盖全部所需按键即可成立。
    /// 不要求这些按键在同一帧同时按住，因此真实键盘无法保持三键时仍可依次点按。
    /// <see cref="CommandDefinition.ExactButtons"/> 时合并集合必须恰好等于所需按键。
    /// </summary>
    private static bool TryMatchRollingChord(List<PressRecord> presses, CommandDefinition definition,
        int frame, bool rejectStartedEdges, out int buttonFrame, out List<int> indexes)
    {
        buttonFrame = -1;
        indexes = new List<int>();
        InputBits union = InputBits.None;
        for (int i = 0; i < presses.Count; i++)
        {
            PressRecord press = presses[i];
            // 与窗口命令一致：空中单键等即时指令可能先占位消费边沿，滚动组合仍可复用。
            if (frame - press.Frame > definition.RollingChordFrames || (rejectStartedEdges && press.PreventNewChord))
                continue;
            InputBits bits = press.Bits & DirectionResolver.AttackButtons;
            if (bits == InputBits.None)
                continue;
            union |= bits;
            indexes.Add(i);
            if (press.Frame > buttonFrame)
                buttonFrame = press.Frame;
        }

        if ((union & definition.RequiredButtons) != definition.RequiredButtons)
            return false;
        if (definition.ExactButtons && union != definition.RequiredButtons)
            return false;
        return indexes.Count > 0;
    }

    /// <summary>按住组合的边沿：边沿发生时的按住集合覆盖所需按钮（同一次按住只触发一次）。</summary>
    private static int FindChordEdge(List<PressRecord> presses, InputBits requiredButtons,
        InputBits heldAttacks, int frame, int window,
        bool ignoreConsumed = false, bool exact = false, bool rejectUsedByMove = false)
    {
        // 当前仍按住更长的组合（例如 ABC）时，子集组合（AB）不得从更早的子集边沿成立，
        // 否则爆气条件不满足会错误回落成闪避。松开后的点按仍由边沿快照容忍。
        if (exact && (heldAttacks & DirectionResolver.AttackButtons & ~requiredButtons) != InputBits.None)
            return -1;

        for (int i = presses.Count - 1; i >= 0; i--)
        {
            PressRecord press = presses[i];
            if ((press.Consumed && !ignoreConsumed) || (rejectUsedByMove && press.PreventNewChord))
                continue;
            if (frame - press.Frame > window)
                continue;
            InputBits held = press.Held == InputBits.None ? press.Bits : press.Held;
            if ((held & requiredButtons) != requiredButtons)
                continue;
            if (exact && (held & DirectionResolver.AttackButtons) != requiredButtons)
                continue;
            return i;
        }
        return -1;
    }

    private static CommandMatch CreateMatch(
        CommandDefinition definition,
        int playerIndex,
        int recognizedFrame,
        int sequenceStartFrame,
        List<DirectionEntry> directions,
        int endIndex,
        int matchElementCount,
        int buttonFrame,
        int[]? matchedFrames = null)
    {
        bool isCharge = definition.ChargeHoldFrames > 0;
        int directionFrameCount = isCharge ? matchElementCount + 1 : matchElementCount;

        // 蓄力：首帧 = 蓄力方向进入帧（从挂起状态还原），其后是尾段各元素进入帧；
        // 普通：逐元素进入帧（可跳过 Neutral 间隔）；裸按键（D56）：无方向元素。
        var directionFrames = new int[directionFrameCount];
        if (matchedFrames is not null)
        {
            Array.Copy(matchedFrames, directionFrames, matchElementCount);
        }
        else
        {
            for (int k = 0; k < matchElementCount; k++)
                directionFrames[directionFrameCount - 1 - k] = directions[endIndex - k].Frame;
        }
        if (isCharge)
            directionFrames[0] = sequenceStartFrame;

        return new CommandMatch(
            definition.CommandId,
            playerIndex,
            recognizedFrame,
            sequenceStartFrame,
            sequenceEndFrame: directionFrameCount > 0 ? directionFrames[^1] : buttonFrame,
            buttonFrame,
            definition.Priority,
            sequenceLength: definition.DirectionSequence.Count,
            expiresAtFrame: recognizedFrame + definition.BufferLifetimeFrames,
            directionFrames);
    }

    /// <summary>稳定冲突裁决：优先级降序 → 序列长度降序 → 指令 ID 序数升序（D40）。</summary>
    private static bool IsBetterThan(CommandMatch candidate, CommandMatch current)
    {
        if (candidate.Priority != current.Priority)
            return candidate.Priority > current.Priority;

        if (candidate.SequenceLength != current.SequenceLength)
            return candidate.SequenceLength > current.SequenceLength;

        return string.CompareOrdinal(candidate.CommandId, current.CommandId) < 0;
    }

    /// <summary>裁剪过旧历史，保证内存上界；被裁掉的条目已不可能参与任何匹配。</summary>
    private static void Prune(
        List<DirectionEntry> directions,
        List<PressRecord> presses,
        List<int> consumedEndFrames,
        IReadOnlyList<CommandDefinition> definitions,
        int frame)
    {
        int maxSequenceFrames = definitions.Count == 0
            ? 0
            : definitions.Max(d => d.MaxSequenceFrames);
        int maxButtonTolerance = definitions.Count == 0
            ? 0
            : definitions.Max(d => Math.Max(d.ButtonToleranceFrames,
                Math.Max(d.RollingChordFrames, d.ChordWindowFrames)));
        int oldestUsefulFrame = frame - maxSequenceFrames - maxButtonTolerance;
        bool includesHeldMotion = definitions.Any(definition => definition.MatchHeldMotion);

        // 至少保留最后一个条目：它是「当前方向」，也是下一次变化判断的基准。
        while (directions.Count > 1 &&
            (includesHeldMotion ? (long)directions[0].EndFrame + 1 : directions[0].Frame) < oldestUsefulFrame)
            directions.RemoveAt(0);

        while (directions.Count > MaxDirectionEntries)
            directions.RemoveAt(0);

        while (presses.Count > 0 && frame - presses[0].Frame > maxButtonTolerance)
            presses.RemoveAt(0);

        // 已消费手势的帧号随方向条目一并淘汰，避免无限增长。
        consumedEndFrames.RemoveAll(endFrame => endFrame < oldestUsefulFrame);
    }

    /// <summary>把 SOCD 解析后的相对输入映射到九宫格方向。</summary>
    private static CommandDirection ToCommandDirection(RelativeInput input)
    {
        if (input.Up)
            return input.Forward ? CommandDirection.UpForward
                : input.Back ? CommandDirection.UpBack
                : CommandDirection.Up;

        if (input.Down)
            return input.Forward ? CommandDirection.DownForward
                : input.Back ? CommandDirection.DownBack
                : CommandDirection.Down;

        return input.Forward ? CommandDirection.Forward
            : input.Back ? CommandDirection.Back
            : CommandDirection.Neutral;
    }

    /// <summary>结构化相等：同内容的状态相等（跨实例确定性比较依赖这一点）。</summary>
    public bool Equals(RecognitionState? other) =>
        other is not null &&
        LastObservedFrame == other.LastObservedFrame &&
        HeldAttacks == other.HeldAttacks &&
        PhysicalDirections == other.PhysicalDirections && ResolvedPhysicalDirections == other.ResolvedPhysicalDirections &&
        KeyboardDirections.SequenceEqual(other.KeyboardDirections) && KeyboardEdges.SequenceEqual(other.KeyboardEdges) &&
        ReservationDirections == other.ReservationDirections &&
        Directions.SequenceEqual(other.Directions) &&
        Presses.SequenceEqual(other.Presses) &&
        Buffer.SequenceEqual(other.Buffer) &&
        ConsumedEndFrames.SequenceEqual(other.ConsumedEndFrames) &&
        ChargePendings.SequenceEqual(other.ChargePendings) &&
        SameKey(Last, other.Last);

    public override bool Equals(object? obj) => Equals(obj as RecognitionState);

    public override int GetHashCode() =>
        HashCode.Combine(LastObservedFrame, HeldAttacks, Directions.Count,
            Buffer.Count, ConsumedEndFrames.Count, ReservationDirections);

    /// <summary>识别结果按语义键比较（CommandId + 识别帧）；缓冲内识别帧唯一。</summary>
    private static bool SameKey(CommandMatch? a, CommandMatch? b) =>
        (a is null && b is null) ||
        (a is not null && b is not null &&
         a.RecognizedFrame == b.RecognizedFrame &&
         a.AirInputUnlocked == b.AirInputUnlocked &&
         string.Equals(a.CommandId, b.CommandId, StringComparison.Ordinal));
}
