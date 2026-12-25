using System.Text.Json.Serialization;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.State;

public readonly record struct WinnerBranchState(string Branch,int RandomState,int Draws,InputBits HeldButtons);

/// <summary>
/// 权威<b>终局演出状态</b>（MVP-E5-r8）：KO 成立后、回合正式结算前的可重放窗口。
///
/// <para>该状态属于 <see cref="BattleState"/> 快照：相同 BattleState + 相同后续输入，
/// 无论使用哪个 <c>BattleSimulation</c> 实例，都必须在同一逻辑帧结束回合。
/// 演出年龄由权威帧号与 <see cref="StartFrame"/> 推导，不使用模拟器实例字段。</para>
///
/// <para>不变式：仅当回合仍进行中时可激活；结果只允许 P1Win/P2Win/DoubleKO（另有显式选择器的非平超时），
/// 原因与结果自洽；<see cref="MaxFrames"/> ≥ 1。</para>
/// </summary>
public sealed record RoundOutroState
{
    [System.Text.Json.Serialization.JsonConstructor]
    private RoundOutroState(int startFrame, RoundOutcome outcome, RoundEndReason reason, int maxFrames,int? winnerTick=null,WinnerBranchState? winnerBranch=null,int? selectorRound=null,int? knockoutWaitSourceId=null,Combat.SourceRoundExitClock? sourceExit=null)
    {
        StartFrame = startFrame;
        Outcome = outcome;
        Reason = reason;
        MaxFrames = maxFrames;
        WinnerTick = winnerTick;
        WinnerBranch = winnerBranch;
        SelectorRound = selectorRound;
        KnockoutWaitSourceId = knockoutWaitSourceId;
        SourceExit=sourceExit;
    }

    /// <summary>未进入终局演出（默认值）。</summary>
    public static RoundOutroState None { get; } =
        new(-1, RoundOutcome.None, RoundEndReason.None, 0);

    /// <summary>KO 成立帧（首次检测到体力归零的逻辑帧）；未激活为 -1。</summary>
    public int StartFrame { get; }

    /// <summary>已经由最终体力决定的回合结果（KO / DoubleKO）。</summary>
    public RoundOutcome Outcome { get; }

    /// <summary>终局原因（Knockout / DoubleKO）。</summary>
    public RoundEndReason Reason { get; }

    /// <summary>最大演出逻辑帧数（含 KO 成立帧）。</summary>
    public int MaxFrames { get; }

    public bool IsActive => StartFrame >= 0;

    // Separate non-frozen win-phase time. Old snapshots omit this field.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? WinnerTick { get; }

    [System.Text.Json.Serialization.JsonIgnore]
    internal int? WinnerSeat => Outcome switch { RoundOutcome.P1Win => 0, RoundOutcome.P2Win => 1, _ => null };

    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public WinnerBranchState? WinnerBranch { get; }

    // Captured at the authoritative result, before wait/selector entry. Without it a
    // fresh simulator restoring a later round's pending outcome could start the round-one stream.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? SelectorRound { get; }

    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? KnockoutWaitSourceId { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Combat.SourceRoundExitClock? SourceExit {get;}
    internal RoundOutroState WithSourceExit(Combat.SourceRoundExitClock value)=>new(StartFrame,Outcome,Reason,MaxFrames,WinnerTick,WinnerBranch,SelectorRound,KnockoutWaitSourceId,value);
    internal static RoundOutroState StartVerdict(int frame,RoundOutcome outcome,RoundEndReason reason,int maxFrames)=>new(frame,outcome,reason,maxFrames);

    [JsonIgnore]
    internal bool SelectorDomain => SelectorRound.HasValue || WinnerBranch.HasValue || Reason==RoundEndReason.TimeOver && SourceExit is null;

    internal RoundOutroState WithWinnerTick(int tick,WinnerBranchState? branch=null) =>
        new(StartFrame,Outcome,Reason,MaxFrames,tick,branch??WinnerBranch,SelectorRound,sourceExit:SourceExit);

    internal RoundOutroState WithSelectorRound(int round)=>
        new(StartFrame,Outcome,Reason,MaxFrames,WinnerTick,WinnerBranch,round,KnockoutWaitSourceId,SourceExit);

    internal RoundOutroState WithKnockoutWait(int? sourceId)=>
        new(StartFrame,Outcome,Reason,MaxFrames,WinnerTick,WinnerBranch,SelectorRound,sourceId,SourceExit);

    internal static RoundOutroState StartTimeoutWinner(int frame,RoundOutcome outcome,int maxFrames,int round)=>
        outcome is RoundOutcome.P1Win or RoundOutcome.P2Win && frame>=0 && maxFrames>0
        ? new(frame,outcome,RoundEndReason.TimeOver,maxFrames,selectorRound:round)
        : throw new ArgumentException("A settled timeout winner requires an actual unequal result.");

    /// <summary>演出年龄（当前帧 − KO 成立帧）；未激活为 0。</summary>
    public int AgeAt(int frame) => IsActive ? frame - StartFrame : 0;

    /// <summary>是否已达到最大演出时长（含起点，语义与旧 240 帧上限一致）。</summary>
    public bool ExpiredAt(int frame) => IsActive && frame - StartFrame >= MaxFrames;

    /// <summary>由 KO 结果创建终局演出状态。</summary>
    /// <exception cref="ArgumentOutOfRangeException">结果/原因/时长非法。</exception>
    public static RoundOutroState Start(int frame, RoundOutcome outcome, int maxFrames)
    {
        RoundEndReason reason = outcome switch
        {
            RoundOutcome.P1Win or RoundOutcome.P2Win => RoundEndReason.Knockout,
            RoundOutcome.DoubleKO => RoundEndReason.DoubleKO,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome,
                "终局演出只允许 KO / DoubleKO 结果。"),
        };
        if (frame < 0)
            throw new ArgumentOutOfRangeException(nameof(frame), frame, "KO 成立帧不能为负。");
        if (maxFrames < 1)
            throw new ArgumentOutOfRangeException(nameof(maxFrames), maxFrames, "终局演出时长必须 ≥ 1。");
        return new RoundOutroState(frame, outcome, reason, maxFrames);
    }

    /// <summary>校验不变式（BattleState 构造期调用）。</summary>
    public void Validate(int frame, RoundState round, int stateVersion)
    {
        if (WinnerTick is int tick && (!IsActive || WinnerSeat is null || tick<0 ||
                tick>(SourceExit is not null?Combat.SourceRoundExitPolicy.MaximumContentTicks:Combat.SourceObjectSpawnRule.MaxWinnerFrames) || tick>=AgeAt(frame) ||
                stateVersion is not (BattleState.SourceExplodsVersion or BattleState.SourceObjectPhasesVersion) && stateVersion!=(SelectorDomain?BattleState.WinnerSelectorStateVersion:BattleState.WinnerOutroStateVersion)))
            throw new InvalidOperationException("Invalid winner presentation checkpoint clock.");
        if(WinnerBranch.HasValue!=(WinnerTick.HasValue&&SelectorDomain) ||
            SelectorDomain && (!IsActive || WinnerSeat is null || stateVersion is not (BattleState.WinnerSelectorStateVersion or BattleState.SourceExplodsVersion or BattleState.SourceObjectPhasesVersion) ||
                SelectorRound is not (>=1 and <=Match.MatchRules.MaxRoundsAllowed)))
            throw new InvalidOperationException("Invalid winner selector checkpoint phase.");
        if(KnockoutWaitSourceId is int helper && (helper<=0 || !IsActive || WinnerTick.HasValue ||
                !SelectorDomain || Reason!=RoundEndReason.Knockout || WinnerSeat is null))
            throw new InvalidOperationException("Invalid KO helper wait checkpoint.");
        if(SourceExit is {} clock){
            if(!IsActive || stateVersion!=BattleState.SourceObjectPhasesVersion)throw new ArgumentException("Source exit requires its opted-in round phase model.");
            clock.Validate(frame,StartFrame);
        }
        if (!IsActive)
            return;
        if (stateVersion < BattleState.RoundOutroStateVersion)
            throw new InvalidOperationException(
                $"终局演出状态需要快照版本 {BattleState.RoundOutroStateVersion}。");
        if (round.IsFinished)
            throw new InvalidOperationException("已结束的回合不能保留终局演出状态。");
        if (StartFrame > frame)
            throw new InvalidOperationException(
                $"终局演出起点 {StartFrame} 不能晚于当前帧 {frame}。");
        if (MaxFrames < 1)
            throw new InvalidOperationException("终局演出时长必须 ≥ 1。");
        if (Outcome is not (RoundOutcome.P1Win or RoundOutcome.P2Win or RoundOutcome.DoubleKO) && !(Outcome==RoundOutcome.Draw && SourceExit is not null))
            throw new InvalidOperationException($"终局演出结果非法：{Outcome}。");
        RoundState.ValidateOutcomeReasonPair(Outcome, Reason);
    }
}
