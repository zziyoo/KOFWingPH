namespace NewKOF.BattleCore.Combat;

/// <summary>
/// 原版 <c>movecontact</c> 分支（E5）：本招式确认命中/被防御后切换到后续招式。
/// 典型用法是 Buster Wolf：State 3250 冲撞接触后进入 3255 爆炸；挥空则自然收招。
/// </summary>
public sealed class MoveContactTransition
{
    public MoveContactTransition(string targetMoveId, int earliestTick = 0, int latestTick = int.MaxValue)
    {
        if (string.IsNullOrWhiteSpace(targetMoveId))
            throw new ArgumentException("后续招式 ID 不能为空。", nameof(targetMoveId));
        if (earliestTick < 0 || latestTick < earliestTick)
            throw new ArgumentOutOfRangeException(nameof(earliestTick), "接触分支窗口非法。");
        TargetMoveId = targetMoveId;
        EarliestTick = earliestTick;
        LatestTick = latestTick;
    }

    public string TargetMoveId { get; }
    public int EarliestTick { get; }
    public int LatestTick { get; }
}
