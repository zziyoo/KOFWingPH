namespace NewKOF.BattleCore.State;

/// <summary>
/// 权威 SuperPause 状态（MVP-E E2）：发起席、剩余冻结帧与发起方剩余可动帧。
/// <see cref="RemainingFrames"/> = 0 表示未激活；随快照携带，因此暂停期间的
/// 帧推进/回放是确定性的。
/// </summary>
public readonly record struct SuperPauseState(int Initiator, int RemainingFrames, int MovetimeRemaining)
{
    public const int MaxFrames = 120;

    /// <summary>Hit-shake allowance that lets P1 act during this pause (0 = normal frozen rules).</summary>
    public int Player1AirComboMovetime { get; init; }

    /// <summary>Hit-shake allowance that lets P2 act during this pause (0 = normal frozen rules).</summary>
    public int Player2AirComboMovetime { get; init; }

    /// <summary>是否正在冻结对手。</summary>
    public bool IsActive => RemainingFrames > 0;

    /// <summary>该席位本帧是否被 SuperPause 冻结（发起方在 movetime 用尽后同样冻结）。</summary>
    public bool Frozen(int seat) =>
        IsActive && (Initiator != seat || MovetimeRemaining <= 0) &&
        (seat == 0 ? Player1AirComboMovetime : Player2AirComboMovetime) == 0;

    internal SuperPauseState AllowAirComboMovement(int seat, int hitShakeFrames)
    {
        int frames = Math.Min(RemainingFrames, hitShakeFrames);
        return seat == 0 ? this with { Player1AirComboMovetime = frames }
            : this with { Player2AirComboMovetime = frames };
    }

    internal void Validate(bool roundFinished)
    {
        if (RemainingFrames is < 0 or > MaxFrames || MovetimeRemaining is < 0 or > MaxFrames)
            throw new ArgumentException("SuperPause 计时越界。");
        if (Player1AirComboMovetime < 0 || Player1AirComboMovetime > RemainingFrames ||
            Player2AirComboMovetime < 0 || Player2AirComboMovetime > RemainingFrames)
            throw new ArgumentException("AirCombo pause movetime exceeds the active pause.");
        if (RemainingFrames == 0)
        {
            if (MovetimeRemaining != 0)
                throw new ArgumentException("未激活的 SuperPause 不得携带可动帧。");
            return;
        }
        if (Initiator is not (0 or 1))
            throw new ArgumentException("SuperPause 发起席必须是 0 或 1。");
        if (MovetimeRemaining > RemainingFrames)
            throw new ArgumentException("SuperPause 可动帧不能超过剩余冻结帧。");
        if (roundFinished)
            throw new ArgumentException("Finished round cannot retain a SuperPause.");
    }
}
