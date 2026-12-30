using NewKOF.BattleCore.Input;

namespace NewKOF.AiPolicies;

internal sealed class ActionMetrics
{
    private long _total, _exact, _teacherNonNeutral, _predictedNonNeutral, _bothNonNeutral, _nonNeutralExact;
    private readonly Dictionary<string, BinaryCounts> _bits = new(StringComparer.Ordinal)
    {
        ["Up"] = new(InputBits.Up),
        ["Down"] = new(InputBits.Down),
        ["Left"] = new(InputBits.Left),
        ["Right"] = new(InputBits.Right),
        ["LP"] = new(InputBits.LightPunch),
        ["HP"] = new(InputBits.HeavyPunch),
        ["LK"] = new(InputBits.LightKick),
        ["HK"] = new(InputBits.HeavyKick)
    };
    private readonly BinaryCounts _anyAttack = new(DirectionResolver.AttackButtons);

    public void Add(InputBits expected, InputBits predicted)
    {
        if (((int)(expected | predicted) & ~0xff) != 0)
            throw new InvalidDataException("Expected two eight-bit AI actions.");

        _total++;
        if (expected != InputBits.None) _teacherNonNeutral++;
        if (predicted != InputBits.None) _predictedNonNeutral++;
        if (expected != InputBits.None && predicted != InputBits.None) _bothNonNeutral++;
        if (expected == predicted)
        {
            _exact++;
            if (expected != InputBits.None) _nonNeutralExact++;
        }
        foreach (var counts in _bits.Values) counts.Add(expected, predicted);
        _anyAttack.Add(expected, predicted);
    }

    private static decimal? Rate(long numerator, long denominator) =>
        denominator == 0 ? null : Math.Round((decimal)numerator / denominator, 6, MidpointRounding.AwayFromZero);

    public object Report() => new
    {
        total = _total,
        exact = _exact,
        accuracy = Rate(_exact, _total),
        teacherNonNeutral = _teacherNonNeutral,
        predictedNonNeutral = _predictedNonNeutral,
        bothNonNeutral = _bothNonNeutral,
        // An exact non-neutral mask belongs to all three subsets, so the numerator is shared.
        nonNeutralExact = _nonNeutralExact,
        teacherNonNeutralAccuracy = Rate(_nonNeutralExact, _teacherNonNeutral),
        predictedNonNeutralAccuracy = Rate(_nonNeutralExact, _predictedNonNeutral),
        bothNonNeutralAccuracy = Rate(_nonNeutralExact, _bothNonNeutral),
        bits = _bits.ToDictionary(pair => pair.Key, pair => pair.Value.Report(), StringComparer.Ordinal),
        anyAttack = _anyAttack.Report()
    };

    private sealed class BinaryCounts(InputBits mask)
    {
        private long _tp, _fp, _fn, _tn;

        public void Add(InputBits expected, InputBits predicted)
        {
            bool actual = (expected & mask) != 0;
            bool positive = (predicted & mask) != 0;
            if (actual && positive) _tp++;
            else if (positive) _fp++;
            else if (actual) _fn++;
            else _tn++;
        }

        public object Report() => new
        {
            tp = _tp, fp = _fp, fn = _fn, tn = _tn,
            precision = Rate(_tp, _tp + _fp),
            recall = Rate(_tp, _tp + _fn),
            falsePositiveRate = Rate(_fp, _fp + _tn)
        };
    }
}
