using System.Linq;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Opt-in 1v1 runtime subset of Clone Zero's source State -2 var(9) air-combo latch
/// (Zero2k0_-2.cns L247-L285). Only the conditions listed here are implemented;
/// unsupported source conditions are rejected by the data loader rather than approximated.
/// </summary>
public sealed record SourceVar9Rule
{
    public SourceVar9Rule(IEnumerable<int> latchHitDefIds, IEnumerable<int> excludedHitDefIds,
        bool resetOnTargetCanAct = true, bool resetOnTargetLying = true,
        bool resetOnTargetWakeupState = true)
    {
        ArgumentNullException.ThrowIfNull(latchHitDefIds);
        ArgumentNullException.ThrowIfNull(excludedHitDefIds);
        int[] latch = Normalize(latchHitDefIds, nameof(latchHitDefIds));
        int[] excluded = Normalize(excludedHitDefIds, nameof(excludedHitDefIds));
        if (latch.Length == 0)
            throw new ArgumentException("var(9) rule requires at least one latch HitDef ID.", nameof(latchHitDefIds));
        if (latch.Any(id => Array.BinarySearch(excluded, id) >= 0))
            throw new ArgumentException("var(9) latch and excluded HitDef ID lists must be disjoint.",
                nameof(excludedHitDefIds));
        if (!resetOnTargetCanAct && !resetOnTargetLying && !resetOnTargetWakeupState)
            throw new ArgumentException("var(9) rule requires at least one supported reset condition.");
        _latch = latch;
        _excluded = excluded;
        LatchHitDefIds = Array.AsReadOnly(latch);
        ExcludedHitDefIds = Array.AsReadOnly(excluded);
        ResetOnTargetCanAct = resetOnTargetCanAct;
        ResetOnTargetLying = resetOnTargetLying;
        ResetOnTargetWakeupState = resetOnTargetWakeupState;
    }

    private readonly int[] _latch;
    private readonly int[] _excluded;

    public IReadOnlyList<int> LatchHitDefIds { get; }
    public IReadOnlyList<int> ExcludedHitDefIds { get; }
    public bool ResetOnTargetCanAct { get; }
    public bool ResetOnTargetLying { get; }
    public bool ResetOnTargetWakeupState { get; }

    public bool LatchesOnHitDefId(int receivedHitDefId) =>
        receivedHitDefId > 0 && Array.BinarySearch(_latch, receivedHitDefId) >= 0;

    public bool IsExcludedHitDefId(int receivedHitDefId) =>
        receivedHitDefId > 0 && Array.BinarySearch(_excluded, receivedHitDefId) >= 0;

    private static int[] Normalize(IEnumerable<int> ids, string name)
    {
        int[] sorted = ids.Distinct().OrderBy(id => id).ToArray();
        if (sorted.Any(id => id <= 0))
            throw new ArgumentOutOfRangeException(name, "var(9) HitDef IDs must be positive.");
        return sorted;
    }
}
