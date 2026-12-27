using NewKOF.BattleCore.Input;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>Shared demonstrations only. Never invoked for a model. Wait through
/// doubtful jump angles, take a step through low guard, avoid the long blind link.</summary>
public static class TimingTeacher
{
    public const int Teacher = 13;
    public static int Decide(ReadOnlySpan<float> x, ref uint random, out int hold)
    {
        if (x.Length != TimingPolicy.Inputs) throw new ArgumentException("Expected TIM5 view.");
        hold = 2;
        var forward = x[6] > 0 ? Right : Left;
        var back = forward == Right ? Left : Right;
        int high = Encode(back), low = Encode(Down | back), walk = Encode(forward);
        if (x[120] == 0)
            return SpacingTeacher.Decide(x, SpacingTeacher.Teacher, ref random, out hold);

        float gap = x[1] * 320;
        if (x[125] > 0)
        {
            // Get underneath distant approaches. A late uppercut risks a
            // crossover or landing punish. Do not chase a departing jump.
            if (x[126] > .8f) return walk;
            if (x[130] > 0 || x[129] == 0) return high;
            if (x[128] == 0 && x[127] == 0) return high;
            return 149; // 623C
        }
        if (x[38] > 0 && MathF.Abs(x[39]) * 320 < 165)
            return SpacingTeacher.Decide(x, SpacingTeacher.Teacher, ref random, out hold);
        if (x[119] > 0 && gap < 130 || x[94] * 48 is > 0 and <= 10) return low;
        if (x[121] == 0) return gap > 38 ? walk : low;
        if (x[122] > 0) return Encode(forward | HeavyPunch);
        if (x[124] > 0) return gap > 125 ? 153 : walk;
        if (gap > 105)
            return SpacingTeacher.Decide(x, SpacingTeacher.Teacher, ref random, out hold);

        // A newly landed opponent can already have left the floor again.
        // Prefer short single checks over 5C followed by a blind 214A.
        if (x[131] > 0) return gap > 73 ? walk : high;
        if (x[30] > 0 && gap < 57) return 152;
        if (x[8] >= 1f / 3 && x[123] > 0 && x[30] == 0) return 154;
        if (x[123] == 0) return walk;
        if (gap < 56) return 150; // 5A, release, 3C
        if (x[67] + x[79] + x[92] > 0) return walk;
        if (x[115] >= 1 && x[30] == 0) return 0;
        hold = 1;
        return Encode(LightKick);
    }
}
