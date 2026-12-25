using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Commands;

/// <summary>Optional root and helper clocks for a recognized command.</summary>
public sealed record CommandBufferPolicy
{
    public CommandBufferPolicy(bool preserveDuringHitPause, int helperTicks, int helperHeldDecay, int helperReleasedDecay,
        bool helperRunsDuringGlobalPause = false)
    {
        if (helperTicks is < 0 or > 120)
            throw new ArgumentOutOfRangeException(nameof(helperTicks));
        if (helperHeldDecay is < 1 or > 120)
            throw new ArgumentOutOfRangeException(nameof(helperHeldDecay));
        if (helperReleasedDecay is < 1 or > 120)
            throw new ArgumentOutOfRangeException(nameof(helperReleasedDecay));
        PreserveDuringHitPause = preserveDuringHitPause;
        HelperTicks = helperTicks;
        HelperHeldDecay = helperHeldDecay;
        HelperReleasedDecay = helperReleasedDecay;
        HelperRunsDuringGlobalPause = helperRunsDuringGlobalPause;
    }

    public bool PreserveDuringHitPause { get; }
    public int HelperTicks { get; }
    public int HelperHeldDecay { get; }
    public int HelperReleasedDecay { get; }
    public bool HelperRunsDuringGlobalPause { get; }
}

/// <summary>Target eligibility for a deferred ground command, sampled at consumption.</summary>
public sealed record GroundReservationTarget(FixedPoint MaximumBodyDistance, bool RequiresGroundedNonHitstun)
{
    internal bool Allows(FixedPoint distance, bool groundedNonHitstun) =>
        distance <= MaximumBodyDistance && (!RequiresGroundedNonHitstun || groundedNonHitstun);
}

/// <summary>
/// 一条可识别的指令定义 —— <b>纯数据</b>，不含任何识别流程。
///
/// <para>
/// 新增指令只需往 <see cref="CommandRecognizer"/> 传入新的定义，
/// <b>不需要修改识别器核心逻辑</b>（无 per-move 的 if/else 硬编码）。
/// </para>
///
/// <para><b>字段语义</b></para>
/// <list type="table">
/// <item><term><see cref="DirectionSequence"/></term>
///       <description>按时间顺序的<b>相对朝向</b>方向序列。相邻元素必须不同；
///       同一方向按住多帧只算一个元素（识别器按「方向变化」压缩历史）。</description></item>
/// <item><term><see cref="RequiredButtons"/></term>
///       <description>完成指令所需的攻击键（可多选，必须<b>同一帧</b>全部按下）。
///       <see cref="InputBits.None"/> 表示纯方向指令（如 →→）。</description></item>
/// <item><term><see cref="MaxSequenceFrames"/></term>
///       <description>从<b>第一个方向进入帧</b>到<b>最后一个方向进入帧</b>的最大跨度。
///       超过即视为超时，不再匹配。<b>仅约束普通方向指令</b>；蓄力指令的保持时长
///       不受它约束（否则长蓄力反而失效），其超时由释放窗口与按键容差承担（D51）。</description></item>
/// <item><term><see cref="ButtonToleranceFrames"/></term>
///       <description>按键边沿与「最后一个方向进入帧」之间允许的帧差（提前或延后均可）。
///       0 表示必须同帧。</description></item>
/// <item><term><see cref="Priority"/></term>
///       <description>同一帧多条指令都匹配时的<b>第一排序键</b>（大者优先）。</description></item>
/// <item><term><see cref="BufferLifetimeFrames"/></term>
///       <description>识别结果在 <see cref="CommandRecognizer.BufferedMatches"/> 中保留的
///       逻辑帧数（供招式系统消费，本阶段只做展示/测试）。</description></item>
/// </list>
///
/// <para><b>为什么是 class 而不是 record：</b>方向序列是可变数组的只读包装，
/// record 的自动值相等会退化成引用比较，容易让人误以为两条定义「值相等」。</para>
/// </summary>
public sealed class CommandDefinition
{
    /// <summary>构造并校验一条指令定义。</summary>
    /// <param name="commandId">唯一标识（如 <c>236A</c>）；同一个识别器内不得重复。</param>
    /// <param name="directionSequence">相对朝向方向序列，不能为空。</param>
    /// <param name="requiredButtons">所需攻击键；<see cref="InputBits.None"/> = 纯方向指令。</param>
    /// <param name="maxSequenceFrames">方向序列首尾最大跨度（逻辑帧），不能为负。</param>
    /// <param name="buttonToleranceFrames">按键与末方向的最大帧差，不能为负。</param>
    /// <param name="priority">冲突时的优先键，大者优先。</param>
    /// <param name="bufferLifetimeFrames">识别结果保留帧数，不能为负。</param>
    /// <param name="chargeHoldFrames">
    /// 蓄力保持帧数：方向序列<b>第一个元素</b>必须被连续保持的最少逻辑帧数。
    /// 0 表示普通指令（无蓄力）。例如 [4]6A（后蓄前）设 &gt; 0 表示「后」需保持该帧数。
    /// 蓄力指令的保持时长<b>不受</b> <see cref="maxSequenceFrames"/> 约束（超时语义分离，见 D51）。
    /// </param>
    /// <param name="chargeReleaseToleranceFrames">
    /// 蓄力释放窗口（逻辑帧）：离开蓄力方向后，序列<b>最后一个方向</b>允许进入的最晚帧差。
    /// 期间只容忍<b>中立</b>与序列尾部方向；出现无关方向立即失效（D52）。
    /// 仅 <paramref name="chargeHoldFrames"/> &gt; 0 时有意义，默认
    /// <see cref="CommandCatalog.DefaultChargeReleaseToleranceFrames"/>。
    /// </param>
    /// <param name="matchHeldMotion">Match a button with held motion history; the opt-in keyboard policy may use the declared button tolerance.</param>
    /// <param name="bufferPolicy">Optional independent root and helper clocks.</param>
    /// <param name="aliasOf">可选：本指令是另一条指令的别名入口，识别后复用目标指令的招式表。
    /// 用于同一招式接受多种终结按键（如 246+A 与 246+C）。</param>
    /// <param name="neutralGapFrames">方向序列内部允许被 Neutral 打断的总帧数预算（0 = 严格相邻）。
    /// 仅对复杂指令启用；历史配置保持 0。</param>
    /// <param name="neutralGapEntries">方向序列内部允许跳过的 Neutral 条目数上限。</param>
    /// <exception cref="ArgumentException">ID 为空 / 序列为空 / 含非攻击键位 /
    /// 蓄力指令序列不足 2 个元素。</exception>
    /// <exception cref="ArgumentOutOfRangeException">帧数参数为负。</exception>
    public CommandDefinition(
        string commandId,
        IEnumerable<CommandDirection> directionSequence,
        InputBits requiredButtons = InputBits.None,
        int maxSequenceFrames = 20,
        int buttonToleranceFrames = 3,
        int priority = 0,
        int bufferLifetimeFrames = 8,
        int chargeHoldFrames = 0,
        int chargeReleaseToleranceFrames = CommandCatalog.DefaultChargeReleaseToleranceFrames,
        bool matchHeldMotion = false,
        CommandBufferPolicy? bufferPolicy = null,
        bool reserveGroundInput = false,
        bool matchCompletedMotion = false,
        bool reserveOnEdgeDirection = false,
        GroundReservationTarget? groundReservationTarget = null,
        bool matchInitialCardinalRelease = false,
        bool matchHeldDirection = false,
        string? aliasOf = null,
        int neutralGapFrames = 0,
        int neutralGapEntries = 0,
        bool exactButtons = false,
        bool matchHeldChord = false,
        int chordWindowFrames = 0,
        int transitionGapFrames = 0,
        int transitionGapEntries = 0,
        int rollingChordFrames = 0,
        bool keyboardOverlapDirections = false,
        int keyboardNeutralGapFrames = 0,
    bool keyboardWing246 = false, bool chargeDownDiagonals = false, bool keyboardWing426 = false)
    {
        if (string.IsNullOrWhiteSpace(commandId))
            throw new ArgumentException("指令 ID 不能为空。", nameof(commandId));
        ArgumentNullException.ThrowIfNull(directionSequence);

        CommandDirection[] sequence = directionSequence.ToArray();

        // 空序列 = 裸按键指令（D56）：无方向要求，仅按键边沿帧触发——
        // 必须带攻击键，否则无法触发。非空序列维持 03B 的相邻不同约束。
        if (sequence.Length == 0 && requiredButtons == InputBits.None)
            throw new ArgumentException(
                "方向序列不能为空；不带方向的裸按键指令必须声明攻击键。", nameof(directionSequence));

        // 每个元素必须是合法枚举值；相邻元素不得相同（识别器按「方向变化」
        // 压缩历史，相同相邻方向在定义里是冗余/错误，直接拒绝）。
        for (int i = 0; i < sequence.Length; i++)
        {
            if (!Enum.IsDefined(sequence[i]))
                throw new ArgumentOutOfRangeException(
                    nameof(directionSequence), sequence[i], $"第 {i} 个方向不是合法的 {nameof(CommandDirection)} 值。");

            if (i > 0 && sequence[i] == sequence[i - 1])
                throw new ArgumentException(
                    $"方向序列相邻元素不能相同（第 {i - 1} 与第 {i} 个都是 {sequence[i]}）。",
                    nameof(directionSequence));
        }

        InputBits nonAttack = requiredButtons & ~(DirectionResolver.AttackButtons | InputBits.Taunt);
        if ((requiredButtons & InputBits.Taunt) != 0 &&
            (requiredButtons != InputBits.Taunt || sequence.Length != 0))
            throw new ArgumentException("Taunt must be a separate nondirectional action.", nameof(requiredButtons));
        if (nonAttack != InputBits.None)
            throw new ArgumentException(
                $"RequiredButtons 只能包含攻击键，收到非攻击位：{nonAttack}。", nameof(requiredButtons));

        if (maxSequenceFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(maxSequenceFrames), maxSequenceFrames,
                "最大序列跨度不能为负。");
        if (buttonToleranceFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(buttonToleranceFrames), buttonToleranceFrames,
                "按键容差不能为负。");
        if (bufferLifetimeFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(bufferLifetimeFrames), bufferLifetimeFrames,
                "缓冲有效期不能为负。");
        if (chargeHoldFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(chargeHoldFrames), chargeHoldFrames,
                "蓄力保持帧数不能为负。");
        if (chargeReleaseToleranceFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(chargeReleaseToleranceFrames), chargeReleaseToleranceFrames,
                "蓄力释放窗口不能为负。");

        // 蓄力语义 = 「保持蓄力方向 → 释放 → 释放方向进入」；序列只有 1 个元素时
        // 不存在「释放方向」，蓄力匹配无定义。直接在构造期拒绝（D52）。
        if (chargeHoldFrames > 0 && sequence.Length < 2)
            throw new ArgumentException(
                "蓄力指令的方向序列至少需要 2 个元素（蓄力方向 + 释放方向）。",
                nameof(directionSequence));

        if (matchHeldMotion && (sequence.Length < 2 || requiredButtons == InputBits.None ||
            chargeHoldFrames != 0 || (buttonToleranceFrames != 0 && !keyboardOverlapDirections) || sequence.Contains(CommandDirection.Neutral)))
            throw new ArgumentException("Held motions require a button and non-neutral directions; button tolerance requires the keyboard policy, and charge is not supported.",
                nameof(matchHeldMotion));
        if (matchCompletedMotion && !matchHeldMotion)
            throw new ArgumentException("A completed motion uses the held-motion direction parser.", nameof(matchCompletedMotion));
        if (matchInitialCardinalRelease && (!matchHeldMotion || sequence[0] is not
            (CommandDirection.Forward or CommandDirection.Back or CommandDirection.Up or CommandDirection.Down)))
            throw new ArgumentException("A cardinal release requires a held motion starting with a cardinal direction.",
                nameof(matchInitialCardinalRelease));
        if (matchHeldDirection && (sequence.Length != 1 || requiredButtons == InputBits.None ||
            chargeHoldFrames != 0 || sequence[0] == CommandDirection.Neutral))
            throw new ArgumentException(
                "Held-direction commands require exactly one non-neutral direction and a button.",
                nameof(matchHeldDirection));
        if (bufferPolicy is { HelperTicks: > 0 } && requiredButtons == InputBits.None)
            throw new ArgumentException("A helper command buffer requires attack buttons.", nameof(bufferPolicy));
        if (reserveOnEdgeDirection && (!reserveGroundInput || matchHeldMotion || bufferPolicy is not { HelperTicks: > 0 }))
            throw new ArgumentException("An edge-direction reservation requires a directional ground reservation with a helper clock.",
                nameof(reserveOnEdgeDirection));
        if (groundReservationTarget is not null &&
            (!reserveGroundInput || groundReservationTarget.MaximumBodyDistance < FixedPoint.Zero))
            throw new ArgumentException("Target eligibility requires a ground reservation and nonnegative body distance.",
                nameof(groundReservationTarget));
        if (reserveGroundInput && !matchHeldMotion &&
            (sequence.Length == 0 || sequence.Distinct().Count() != sequence.Length || requiredButtons == InputBits.None ||
             buttonToleranceFrames != 0 || chargeHoldFrames != 0))
            throw new ArgumentException("保留的地面指令需要一组不重复的相对方向和当帧按键边沿。", nameof(reserveGroundInput));

        if (aliasOf is not null && string.IsNullOrWhiteSpace(aliasOf))
            throw new ArgumentException("指令别名不能是空白字符串。", nameof(aliasOf));
        if (aliasOf is not null && string.Equals(aliasOf, commandId, StringComparison.Ordinal))
            throw new ArgumentException("指令不能以自身为别名。", nameof(aliasOf));
        if (neutralGapFrames < 0 || neutralGapFrames > 120)
            throw new ArgumentOutOfRangeException(nameof(neutralGapFrames), neutralGapFrames,
                "Neutral 间隔预算必须在 0..120 帧内。");
        if (neutralGapEntries is < 0 or > 8)
            throw new ArgumentOutOfRangeException(nameof(neutralGapEntries), neutralGapEntries,
                "Neutral 间隔条目上限必须在 0..8 内。");
        if ((neutralGapFrames == 0) != (neutralGapEntries == 0))
            throw new ArgumentException("Neutral 间隔预算与条目上限必须同时为 0 或同时为正。",
                nameof(neutralGapFrames));
        if (neutralGapFrames > 0 &&
            (sequence.Length == 0 || matchHeldMotion || matchHeldDirection || chargeHoldFrames > 0))
            throw new ArgumentException("Neutral 间隔容错仅用于普通方向序列指令。", nameof(neutralGapFrames));

        if ((exactButtons || matchHeldChord) && requiredButtons == InputBits.None)
            throw new ArgumentException("精确按键/按住组合仅用于带攻击键的指令。", nameof(exactButtons));
        // 精确按键可用于方向指令（R9：区分 AC/BD 组合与单键超必杀入口）；
        // 「按住组合」仍只用于裸按键指令。
        if (matchHeldChord && sequence.Length != 0)
            throw new ArgumentException("按住组合仅用于裸按键指令。", nameof(matchHeldChord));
        if (chordWindowFrames is < 0 or > 8)
            throw new ArgumentOutOfRangeException(nameof(chordWindowFrames), chordWindowFrames,
                "组合等待窗口必须在 0..8 帧内。");
        if (chordWindowFrames > 0 && sequence.Length != 0)
            throw new ArgumentException("组合等待窗口仅用于裸按键指令。", nameof(chordWindowFrames));
        if (rollingChordFrames is < 0 or > 8)
            throw new ArgumentOutOfRangeException(nameof(rollingChordFrames), rollingChordFrames,
                "滚动组合窗口必须在 0..8 帧内。");
        if (rollingChordFrames > 0 && sequence.Length != 0)
            throw new ArgumentException("滚动组合窗口仅用于裸按键指令。", nameof(rollingChordFrames));
        if (transitionGapFrames is < 0 or > 120)
            throw new ArgumentOutOfRangeException(nameof(transitionGapFrames), transitionGapFrames,
                "过渡方向预算必须在 0..120 帧内。");
        if (transitionGapEntries is < 0 or > 8)
            throw new ArgumentOutOfRangeException(nameof(transitionGapEntries), transitionGapEntries,
                "过渡方向条目上限必须在 0..8 内。");
        if ((transitionGapFrames == 0) != (transitionGapEntries == 0))
            throw new ArgumentException("过渡方向预算与条目上限必须同时为 0 或同时为正。",
                nameof(transitionGapFrames));
        if (transitionGapFrames > 0 &&
            (sequence.Length == 0 || (matchHeldMotion && !keyboardOverlapDirections) || matchHeldDirection || chargeHoldFrames > 0))
            throw new ArgumentException("过渡方向容错仅用于普通方向序列指令。", nameof(transitionGapFrames));

        CommandId = commandId;
        AliasOf = aliasOf;
        if (keyboardOverlapDirections && chargeHoldFrames > 0)
            throw new ArgumentException("Keyboard overlap history cannot be used for charge commands.");
        KeyboardOverlapDirections = keyboardOverlapDirections;
        if (keyboardNeutralGapFrames is < 0 or > 120)
            throw new ArgumentOutOfRangeException(nameof(keyboardNeutralGapFrames));
        if (keyboardNeutralGapFrames > 0 && (!keyboardOverlapDirections || matchHeldMotion || chargeHoldFrames > 0 ||
            sequence.Length < 2 || sequence.Contains(CommandDirection.Neutral) || maxSequenceFrames <= 1))
            throw new ArgumentException("Per-step neutral gaps require an opted-in keyboard motion.", nameof(keyboardNeutralGapFrames));
        KeyboardNeutralGapFrames = keyboardNeutralGapFrames;
        if (keyboardWing246 && (!keyboardOverlapDirections || matchHeldMotion || matchHeldDirection ||
                reserveGroundInput || chargeHoldFrames > 0 || requiredButtons == InputBits.None ||
                sequence.Length != 3 || sequence[0] != CommandDirection.Down ||
                sequence[1] != CommandDirection.Back || sequence[2] != CommandDirection.Forward))
            throw new ArgumentException("Wing 246 edges require an opted-in Down/Back/Forward attack motion.", nameof(keyboardWing246));
        KeyboardWing246 = keyboardWing246;
        if (keyboardWing426 && (!keyboardOverlapDirections || matchHeldMotion || matchHeldDirection ||
                reserveGroundInput || chargeHoldFrames > 0 || !exactButtons ||
                requiredButtons is not (InputBits.LightKick or InputBits.HeavyKick) ||
                sequence.Length != 3 || sequence[0] != CommandDirection.Back ||
                sequence[1] != CommandDirection.Down || sequence[2] != CommandDirection.Forward))
            throw new ArgumentException("Wing 426 edges require an exact opted-in Back/Down/Forward kick alias.", nameof(keyboardWing426));
        KeyboardWing426 = keyboardWing426;
        NeutralGapFrames = neutralGapFrames;
        NeutralGapEntries = neutralGapEntries;
        ExactButtons = exactButtons;
        MatchHeldChord = matchHeldChord;
        ChordWindowFrames = chordWindowFrames;
        RollingChordFrames = rollingChordFrames;
        TransitionGapFrames = transitionGapFrames;
        TransitionGapEntries = transitionGapEntries;
        DirectionSequence = Array.AsReadOnly(sequence);
        RequiredButtons = requiredButtons;
        MaxSequenceFrames = maxSequenceFrames;
        ButtonToleranceFrames = buttonToleranceFrames;
        Priority = priority;
        BufferLifetimeFrames = bufferLifetimeFrames;
        if (chargeDownDiagonals && (chargeHoldFrames == 0 || sequence[0] != CommandDirection.Down))
            throw new ArgumentException("Only down charges can include the down diagonals.", nameof(chargeDownDiagonals));
        ChargeDownDiagonals = chargeDownDiagonals;
        ChargeHoldFrames = chargeHoldFrames;
        ChargeReleaseToleranceFrames = chargeReleaseToleranceFrames;
        MatchHeldMotion = matchHeldMotion;
        MatchHeldDirection = matchHeldDirection;
        BufferPolicy = bufferPolicy;
        ReserveGroundInput = reserveGroundInput;
        MatchCompletedMotion = matchCompletedMotion;
        ReserveOnEdgeDirection = reserveOnEdgeDirection;
        GroundReservationTarget = groundReservationTarget;
        MatchInitialCardinalRelease = matchInitialCardinalRelease;
    }

    /// <summary>唯一标识，如 <c>236A</c>。</summary>
    public string CommandId { get; }

    /// <summary>别名入口指向的目标指令 ID；null = 普通指令。招式表按目标指令解析。</summary>
    public string? AliasOf { get; }

    /// <summary>方向序列内部允许被 Neutral 打断的总帧数预算；0 = 严格相邻（历史合同）。</summary>
    public bool KeyboardOverlapDirections { get; }

    public int NeutralGapFrames { get; }

    /// <summary>方向序列内部允许跳过的 Neutral 条目数上限。</summary>
    public int NeutralGapEntries { get; }

    /// <summary>Opted-in buffered keyboard motions budget neutral frames independently between matched
    /// elements. Zero retains the historical cumulative budget; total motion timeout is unchanged.</summary>
    public int KeyboardNeutralGapFrames { get; }

    /// <summary>Try Wing's 246 and 2426 key-down sequences as a fallback to the directional trace.</summary>
    public bool KeyboardWing246 { get; }
    public bool KeyboardWing426 { get; }

    /// <summary>裸按键指令要求按下边沿的按键集合恰好等于 <see cref="RequiredButtons"/>（禁止超集匹配）。</summary>
    public bool ExactButtons { get; }

    /// <summary>裸按键指令按当前按住集合匹配（允许组合键跨帧陆续按下）。</summary>
    public bool MatchHeldChord { get; }

    /// <summary>组合等待窗口：最近一次攻击键按下后至少经过该帧数才允许匹配（给更长组合让路）。</summary>
    public int ChordWindowFrames { get; }

    /// <summary>
    /// 滚动组合窗口：窗口内出现全部所需按键的<b>按下边沿</b>即可完成组合，
    /// 不要求这些按键在同一帧同时按住。用于真实键盘无法同时保持三键（按键冲突）
    /// 时仍能通过快速依次点按 A→B→C 完成 ABC。0 = 历史严格行为。
    /// </summary>
    public int RollingChordFrames { get; }

    /// <summary>方向元素之间允许跳过的过渡方向总帧数预算；0 = 不容忍过渡方向。</summary>
    public int TransitionGapFrames { get; }

    /// <summary>方向元素之间允许跳过的过渡方向条目数上限。</summary>
    public int TransitionGapEntries { get; }

    /// <summary>按时间排序的方向序列。保留指令将其解释为消费时允许的相对方向集合。</summary>
    public IReadOnlyList<CommandDirection> DirectionSequence { get; }

    /// <summary>需要同一帧按下的攻击键；<see cref="InputBits.None"/> 表示纯方向指令。</summary>
    public InputBits RequiredButtons { get; }

    /// <summary>方向序列首尾最大跨度（逻辑帧）。</summary>
    public int MaxSequenceFrames { get; }

    /// <summary>按键边沿相对末方向进入帧的最大提前/延后帧数。</summary>
    public int ButtonToleranceFrames { get; }

    /// <summary>冲突排序第一键：大者优先。</summary>
    public int Priority { get; }

    /// <summary>识别结果在缓冲中的保留帧数。</summary>
    public int BufferLifetimeFrames { get; }

    /// <summary>
    /// 蓄力保持帧数：方向序列第一个元素必须被连续保持的最少逻辑帧数。
    /// 0 表示普通指令（无蓄力）。例如 [4]6A 的「后」需保持该帧数。
    /// 蓄力只认<b>纯方向</b>（斜方向不计入），见 <see cref="CommandRecognizer"/> 的匹配规则。
    /// </summary>
    public int ChargeHoldFrames { get; }
    public bool ChargeDownDiagonals { get; }

    /// <summary>
    /// 蓄力释放窗口（逻辑帧）：离开蓄力方向后（含中立帧），序列<b>最后一个方向</b>
    /// 进入帧与「释放开始帧」的最大帧差。窗口内只容忍中立与序列尾部方向，
    /// 出现无关方向立即失效；蓄力不足 <see cref="ChargeHoldFrames"/> 不能靠窗口补足（D52）。
    /// </summary>
    public int ChargeReleaseToleranceFrames { get; }

    public bool MatchHeldMotion { get; }
    public bool MatchHeldDirection { get; }
    public CommandBufferPolicy? BufferPolicy { get; }
    public bool ReserveGroundInput { get; }
    public bool MatchCompletedMotion { get; }
    /// <summary>Allows the motion's initial released cardinal direction to come from a diagonal hold.</summary>
    public bool MatchInitialCardinalRelease { get; }
    /// <summary>Latch directions and button edges separately for the root and qualify the helper on the physical edge.</summary>
    public bool ReserveOnEdgeDirection { get; }

    public GroundReservationTarget? GroundReservationTarget { get; }
}
