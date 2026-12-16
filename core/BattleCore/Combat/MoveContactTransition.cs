namespace NewKOF.BattleCore.Combat;

/// <summary>
/// 原版 <c>movecontact</c> 分支（E5）：本招式确认命中/被防御后切换到后续招式。
/// 可显式配置在首段挥空时仍进入同一独立后续招式；未配置则维持原版自然收招。
/// </summary>
public sealed class MoveContactTransition
{
    public MoveContactTransition(string targetMoveId, int earliestTick = 0, int latestTick = int.MaxValue,
        int? whiffTick = null)
    {
        if (string.IsNullOrWhiteSpace(targetMoveId))
            throw new ArgumentException("后续招式 ID 不能为空。", nameof(targetMoveId));
        if (earliestTick < 0 || latestTick < earliestTick)
            throw new ArgumentOutOfRangeException(nameof(earliestTick), "接触分支窗口非法。");
        if (whiffTick is { } whiff && whiff < earliestTick)
            throw new ArgumentOutOfRangeException(nameof(whiffTick), "挥空后续不能先于接触窗口。");
        TargetMoveId = targetMoveId;
        EarliestTick = earliestTick;
        LatestTick = latestTick;
        WhiffTick = whiffTick;
    }

    public string TargetMoveId { get; }
    public int EarliestTick { get; }
    public int LatestTick { get; }
    public int? WhiffTick { get; }

    internal bool IsReady(int tick, bool contacted) => contacted
        ? tick >= EarliestTick && tick <= LatestTick
        : tick == WhiffTick;
}
