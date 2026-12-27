using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>
/// Evaluation partners only. Both receive the same delayed, seat-relative spacing
/// view, cadence, input jitter and physical plan executor as the learner.
/// </summary>
public static class HoldoutTeacher
{
    public const int GuardBreakout = 20, FeintJump = 21;
    public const int Inputs = SpacingPolicy.Inputs;
    private const int HeavyWave = 145, LightUpper = 148, Dash = 153;

    public static int Decide(ReadOnlySpan<float> view, int drill, ref uint random, out int hold)
    {
        if (view.Length < Inputs) throw new ArgumentException("Missing spacing history.", nameof(view));
        if (drill is not (GuardBreakout or FeintJump)) throw new ArgumentOutOfRangeException(nameof(drill));

        hold = 2;
        InputBits forward = view[6] >= 0 ? Right : Left;
        InputBits back = forward == Right ? Left : Right;
        int walk = Encode(forward), high = Encode(back), low = Encode(Down | back);
        float gap = view[1] * 320;
        bool jumping = view[29] > 0 && view[31] == 0;
        bool inMove = view[30] > 0;
        bool fresh = inMove && view[34] * 60 < 16;
        bool shot = view[38] > 0 && MathF.Abs(view[39]) * 320 < 145;
        bool recovering = view[31] + view[32] + view[33] > 0;
        if (view[14] + view[15] + view[16] > 0)
            return jumping || view[12] > 0 ? high : low;
        if (view[13] > 0) return 0;

        int roll = (int)((random = AiRandom.Next(random)) % 100);
        if (view[12] > 0)
        {
            // Outside range, keep the jump empty. Skip recent buttons and landing.
            if (drill == GuardBreakout || view[19] >= 0 || view[5] * 240 < 24 ||
                gap > 90 || view[20] + view[67] + view[79] > 0) return 0;
            hold = 5;
            return roll < 42 ? Encode(HeavyKick) : Encode(LightKick);
        }
        if (view[114] > .8f) return low;
        if (jumping)
        {
            if (gap > 151) return walk;
            if (drill == GuardBreakout && view[118] * 160 < 49 && view[36] > -.4f)
                return LightUpper;
            return high;
        }

        if (drill == GuardBreakout)
        {
            // Stay grounded. After an observed block or the end of a visible attack,
            // take a short turn, even if that risks mistiming the response.
            if (shot || fresh && gap < 127) return low;
            if (recovering) return gap > 75 ? walk : low;
            bool blockedRecently = view[69] + view[81] > 0;
            bool sawRelease = !inMove && view[71] + view[83] > 0;
            if (blockedRecently || sawRelease)
            {
                if (gap < 43) return Encode(back | HeavyKick);
                if (gap < 72) return Encode(Down | LightKick);
                if (gap < 100) return Encode(Down | HeavyKick);
                return walk;
            }
            if (gap > 169) return view[41] == 0 && roll < 32 ? HeavyWave : walk;
            if (gap < 57 && roll < 38) return Encode(Down | LightPunch);
            if (gap > 93 && roll < 29) return walk;
            return low;
        }

        // Mix advancing jumps with empty backsteps, vertical hops and grounded
        // checks. Wait at least 90 observed ticks between voluntary takeoffs.
        bool canJump = view[113] < .5f;
        if (shot) return canJump && gap > 85 ? Encode(Up | forward) : low;
        if (fresh && gap < 104) return low;
        if (recovering) return gap > 60 ? walk : high;
        if (gap > 186) return roll < 50 ? Dash : walk;
        if (gap < 55) return canJump && roll < 33 ? Encode(Up) : Encode(LightPunch);
        bool steppedBack = view[back == Left ? 60 : 61] > 0 && view[59] == 0;
        if (canJump && roll < (steppedBack ? 74 : 35)) return Encode(Up | forward);
        if (!steppedBack && roll >= 76) return high;
        if (gap > 89) return walk;
        hold = 1;
        return roll < 54 ? Encode(Down | LightKick) : Encode(LightKick);
    }
}
