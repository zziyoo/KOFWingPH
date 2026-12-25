namespace NewKOF.BattleCore.State;

/// <summary>
/// 权威 SuperPause 状态（MVP-E E2）：发起席、剩余冻结帧与发起方剩余可动帧。
/// <see cref="RemainingFrames"/> = 0 表示未激活；随快照携带，因此暂停期间的
/// 帧推进/回放是确定性的。
/// </summary>
public readonly record struct SuperPauseState(int Initiator, int RemainingFrames, int MovetimeRemaining)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public int EndCommandBufferFrames {get;init;}
    public const int MaxFrames = 120;

    /// <summary>是否正在冻结对手。</summary>
    public bool IsActive => RemainingFrames > 0;

    /// <summary>该席位本帧是否被 SuperPause 冻结（发起方在 movetime 用尽后同样冻结）。</summary>
    public bool Frozen(int seat) =>
        IsActive && (Initiator != seat || MovetimeRemaining <= 0);

    internal void Validate(bool roundFinished)
    {
        if(EndCommandBufferFrames is <0 or >MaxFrames || RemainingFrames==0 && EndCommandBufferFrames!=0)
            throw new ArgumentException("Invalid source superpause end-command window.");
        if (RemainingFrames is < 0 or > MaxFrames || MovetimeRemaining is < 0 or > MaxFrames)
            throw new ArgumentException("SuperPause 计时越界。");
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
