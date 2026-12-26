using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.Authoring;

/// <summary>
/// 出招表用的有效取消帧汇总：把规则的「经过帧窗口 + 阶段过滤」换算为
/// 与起手/判定帧一致的 1-based 招式帧区间（F1 为动作第一帧），并合并重叠区间。
/// </summary>
[Flags]
public enum CancelWindowCondition { None=0, Whiff=1, Hit=2, Block=4, Reversal=8 }

public static class MoveCancelSummary
{
    public static IReadOnlyList<MoveFrameWindow> EffectiveWindows(MoveDefinition move)
    {
        ArgumentNullException.ThrowIfNull(move);
        int total = checked(move.StartupFrames + move.ActiveFrames + move.RecoveryFrames);
        if (total <= 0) return Array.Empty<MoveFrameWindow>();
        var spans = new List<MoveFrameWindow>();
        foreach (CancelDefinition rule in move.Cancels)
            AddPhaseSpans(spans, rule.WindowFirstFrame, rule.WindowLastFrame, rule.Phases, move, total);
        foreach (ReservedCancelDefinition rule in move.ReservedCancels)
            AddPhaseSpans(spans, rule.WindowFirstFrame, rule.WindowLastFrame, rule.Phases, move, total);
        return MoveFrameData.Merge(spans);
    }

    /// <summary>Display only loaded destinations. Conditions are alternative gates per rule,
    /// not evidence that contact, resources or the input have already been satisfied.</summary>
    public static IReadOnlyList<MoveFrameWindow> AvailableWindows(FighterDefinition fighter, MoveDefinition move,
        CancelWindowCondition conditions)
    {
        int total = move.TotalFrames;
        var spans = new List<MoveFrameWindow>();
        bool Includes(bool whiff, bool hit, bool block, bool reversal) =>
            (whiff && conditions.HasFlag(CancelWindowCondition.Whiff)) ||
            (!whiff && hit && conditions.HasFlag(CancelWindowCondition.Hit)) ||
            (!whiff && block && conditions.HasFlag(CancelWindowCondition.Block)) ||
            (!whiff && reversal && conditions.HasFlag(CancelWindowCondition.Reversal));
        foreach (CancelDefinition rule in move.Cancels)
            if (fighter.FindMoveById(rule.TargetMoveId) is { GuardCancel: null } &&
                Includes(rule.AllowWhiff || rule.RequiresWhiff, rule.RequiresHitConfirm,
                    rule.RequiresBlockConfirm, rule.RequiresReversalConfirm))
                AddPhaseSpans(spans, rule.WindowFirstFrame, rule.WindowLastFrame, rule.Phases, move, total);
        foreach (ReservedCancelDefinition rule in move.ReservedCancels)
            if (fighter.UseCommandPriority && fighter.FindCancelMoves(rule.CommandId).Any(target => target.GuardCancel is null) &&
                Includes(!rule.RequiresHitConfirm && !rule.RequiresBlockConfirm && !rule.RequiresReversalConfirm,
                    rule.RequiresHitConfirm, rule.RequiresBlockConfirm, rule.RequiresReversalConfirm))
                AddPhaseSpans(spans, rule.WindowFirstFrame, rule.WindowLastFrame, rule.Phases, move, total);
        // The source may return control before the nominal animation end.
        int end = move.ControlReturnsOnFinalFrame ? total : Math.Min(total, move.ControlReturnsAt ?? total);
        return MoveFrameData.Merge(spans.Where(w => w.First <= end).Select(w => new MoveFrameWindow(w.First, Math.Min(w.Last,end))));
    }

    public static bool CoversWholeMove(MoveDefinition move, IReadOnlyList<MoveFrameWindow> windows)
    {
        int total = move.StartupFrames + move.ActiveFrames + move.RecoveryFrames;
        return windows.Count == 1 && windows[0].First == 1 && windows[0].Last == total;
    }

    private static void AddPhaseSpans(List<MoveFrameWindow> output, int first, int last,
        MoveCancelPhases phases, MoveDefinition move, int total)
    {
        AddRange(output, first, last, 0, move.StartupFrames - 1, phases, MoveCancelPhases.Startup);
        AddRange(output, first, last, move.StartupFrames, move.StartupFrames + move.ActiveFrames - 1, phases, MoveCancelPhases.Active);
        AddRange(output, first, last, move.StartupFrames + move.ActiveFrames, total - 1, phases, MoveCancelPhases.Recovery);
    }

    private static void AddRange(List<MoveFrameWindow> output, int first, int last, int phaseFirst, int phaseLast,
        MoveCancelPhases phases, MoveCancelPhases flag)
    {
        if ((phases & flag) == 0) return;
        int lo = Math.Max(first, phaseFirst);
        int hi = Math.Min(last, phaseLast);
        if (hi >= lo)
            output.Add(new MoveFrameWindow(lo + 1, hi + 1));
    }
}
