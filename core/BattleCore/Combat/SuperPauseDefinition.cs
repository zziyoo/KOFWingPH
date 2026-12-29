namespace NewKOF.BattleCore.Combat;

/// <summary>
/// 超必杀发动停顿（原版 <c>SuperPause</c>）。
///
/// <para>固定原版 3000/3010 使用 <c>time = 28, movetime = 28, darken = 0,
/// p2defmul = 1.0</c>：对手冻结 28 个逻辑帧，发起方在同样的 28 帧内可以继续
/// 推进动作。E2 只实现时间/移动合同；屏幕变暗、闪白与音效归表现阶段。</para>
/// </summary>
public sealed class SuperPauseDefinition
{
    public const int MaxFrames = 120;

    public SuperPauseDefinition(int timeFrames, int moveTimeFrames, int endCommandBufferFrames=0)
    {
        if (timeFrames is < 1 or > MaxFrames)
            throw new ArgumentOutOfRangeException(nameof(timeFrames), timeFrames,
                $"SuperPause 时长必须在 1..{MaxFrames} 帧内。");
        if (moveTimeFrames < 0 || moveTimeFrames > timeFrames)
            throw new ArgumentOutOfRangeException(nameof(moveTimeFrames), moveTimeFrames,
                "SuperPause 可动帧数必须在 0..time 内。");

        if(endCommandBufferFrames<0 || endCommandBufferFrames>timeFrames)throw new ArgumentOutOfRangeException(nameof(endCommandBufferFrames));
        EndCommandBufferFrames=endCommandBufferFrames;
        TimeFrames = timeFrames;
        MoveTimeFrames = moveTimeFrames;
    }

    /// <summary>对手冻结帧数。</summary>
    public int TimeFrames { get; }
    public int EndCommandBufferFrames {get;}

    /// <summary>发起方在停顿内可推进的帧数（0 = 双方都冻结）。</summary>
    public int MoveTimeFrames { get; }
}
