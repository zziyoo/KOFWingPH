using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>
/// Evaluation partners only. All receive the same delayed, seat-relative spacing
/// view, cadence, input jitter and physical plan executor as the learner.
/// </summary>
public static class HoldoutTeacher
{
    public const int GuardBreakout = 20, FeintJump = 21, LowReversal = 22, StaggerJump = 23;
    public const int Inputs = SpacingPolicy.Inputs;
    private const int HeavyWave = 145, ShortRush = 146, LightUpper = 148, Dash = 153;

    public static int Decide(ReadOnlySpan<float> view, int drill, ref uint random, out int hold)
    {
        if (view.Length < Inputs) throw new ArgumentException("Missing spacing history.", nameof(view));
        if (drill is not (GuardBreakout or FeintJump or LowReversal or StaggerJump))
            throw new ArgumentOutOfRangeException(nameof(drill));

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
            if (drill == LowReversal) return high;
            if (drill == StaggerJump)
            {
                // A short rising check, a late heavy button, or an empty landing.
                // Skip a repeat when a committed button was seen in the last 30 ticks.
                if (gap > 78 || view[5] * 240 < 22 || view[94] * 48 is > 0 and <= 30) return 0;
                if (view[19] > 0)
                {
                    hold = 1;
                    return roll < 32 ? Encode(LightPunch) : 0;
                }
                return roll < 38 ? 0 : Encode(HeavyPunch);
            }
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

        if (drill == LowReversal)
        {
            // Prefer low guard. A previous visible self block, not an enemy key
            // or a remaining stun timer, prompts an attempted 623A or 214A.
            if (shot || fresh && gap < 119) return low;
            if (recovering) return gap > 58 ? walk : low;
            if (view[69] + view[81] > 0 && gap < 109)
                return gap < 51 ? LightUpper : ShortRush;
            if (gap < 40) return Encode(forward | HeavyKick);
            if (gap > 156 || view[112] >= .3f) return walk;
            if (view[110] > .2f && gap < 82) return Encode(Down | LightKick);
            if (!inMove && view[71] > 0 && gap < 93) return Encode(Down | HeavyPunch);
            return roll < 12 ? walk : low;
        }

        if (drill == StaggerJump)
        {
            // Vary takeoff after a visible self crouch or an advancing step.
            // A recent lift (including being launched) delays the next attempt.
            if (recovering) return gap > 60 ? walk : low;
            if (fresh && gap < 95) return low;
            if (gap > 178) return walk;
            if (view[113] <= .65f && gap >= 57)
            {
                if (shot || view[10] > 0 || view[115] >= .75f || roll < 29)
                    return Encode(Up | forward);
                return roll < 65 ? low : walk;
            }
            if (shot) return low;
            if (gap < 42) return Encode(forward | HeavyPunch);
            return gap < 70 ? Encode(Down | LightPunch) : walk;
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
