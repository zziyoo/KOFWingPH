using static NewKOF.BattleCore.Adaptive.TemporalPolicy;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>Independent press and follow-up decisions. No precommitted 5C-214A
/// chain, hit event, opponent button, command or cancel query.</summary>
public static class FollowTeacher
{
    public const int Teacher = 14;
    public static int Decide(ReadOnlySpan<float> x, ref uint random, out int hold)
    {
        if (x.Length != FollowPolicy.Inputs) throw new ArgumentException("Expected FLW6 view.");
        hold = 2;
        var forward = x[6] > 0 ? Right : Left;
        var back = forward == Right ? Left : Right;
        int walk = Encode(forward), low = Encode(Down | back), high = Encode(back);
        float gap = x[1] * 320;
        if (x[140] > 0 && gap <= 105 && x[33] == 0) return 146; // New 214A, facing sampled again.
        if (x[141] > 0) return x[120] > 0 && gap > 65 && x[30] == 0 ? walk : low;
        if (x[120] == 0 || x[125] > 0 || x[38] > 0 && MathF.Abs(x[39]) * 320 < 165)
            return TimingTeacher.Decide(x[..TimingPolicy.Inputs], ref random, out hold);
        if (x[119] > 0 && gap < 130 || x[94] * 48 is > 0 and <= 10) return low;
        if (x[135] > 0) return gap > 72 ? walk : low;
        if (x[142] > 0) return x[30] > 0 ? low : gap > 47 ? walk : high;
        if (x[121] == 0) return gap > 38 ? walk : low;
        if (x[122] > 0) return Encode(forward | HeavyPunch);
        // Probe once as a crouching opponent comes within reach. After a visible
        // block, close the distance instead of repeating the same challenge.
        if (x[27] > 0 && x[117] <= .5f && gap <= 54) return Encode(HeavyPunch);
        if (x[124] > 0) return gap > 125 ? 153 : walk;
        if (gap > 105) return TimingTeacher.Decide(x[..TimingPolicy.Inputs], ref random, out hold);
        if (x[131] > 0) return gap > 73 ? walk : high;
        if (x[8] >= 1f / 3 && x[123] > 0 && x[30] == 0) return 154;
        if (x[143] > 0) return Encode(HeavyPunch);
        if (x[123] == 0 || x[67] + x[79] + x[92] > 0) return walk;
        if (x[115] >= 1 && x[30] == 0) return 0;
        hold = 1;
        return Encode(LightKick);
    }
}
