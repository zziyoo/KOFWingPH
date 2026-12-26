using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>
/// Demonstrate spacing from the delayed view and committed self inputs. LowCounter
/// and BaitRush are held-out opponents, excluded from demonstrations and fitting.
/// The same 155 physical plans, decision clock and reaction delay apply to all three.
/// </summary>
public static class SpacingTeacher
{
    public const int Teacher = 10, LowCounter = 11, BaitRush = 12;
    public const int Inputs = SpacingPolicy.Inputs;
    private const int Wave = 144, ShortRush = 146, Rush = 147, Upper = 149,
        JabUpper = 150, JabKick = 151, StrongCancel = 152, Run = 153, DoubleWave = 154;

    public static int Decide(ReadOnlySpan<float> view, int drill, ref uint random, out int hold)
    {
        if (view.Length < Inputs) throw new ArgumentException("Missing spacing history.", nameof(view));
        if (drill is < Teacher or > BaitRush) throw new ArgumentOutOfRangeException(nameof(drill));
        hold = 2;
        InputBits forward = view[6] >= 0 ? Right : Left;
        InputBits back = forward == Right ? Left : Right;
        int walk = Encode(forward), high = Encode(back), low = Encode(Down | back);
        float gap = view[1] * 320;
        bool opponentAir = view[29] > 0;
        bool onFloor = view[33] > 0 || opponentAir && view[31] > 0;
        bool attacking = view[30] > 0;
        float elapsed = view[34] * 60;

        if (view[14] > 0 || view[15] > 0 || view[16] > 0)
            return view[12] > 0 || opponentAir ? high : low;
        if (view[13] > 0) return 0; // Finish the committed plan and release.
        if (view[12] > 0)
        {
            // Avoid early swings over a crouching opponent and late presses at touchdown.
            float height = view[5] * 240;
            if (onFloor || view[19] >= 0 || height is < 27 or > 72 || gap > 82 ||
                view[20] > 0 || view[67] > 0 || view[79] > 0) return 0;
            hold = 5;
            return Encode(HeavyKick);
        }

        bool justLanded = view[114] > .8f;
        if (opponentAir && !onFloor)
        {
            // Estimate signed approach through reaction and startup. Do not turn an
            // already crossed or late jump into a backwards uppercut attempt.
            float velocity = Math.Clamp(view[35] * 12, -5, 5);
            float intercept = view[6] * (view[0] * 320 + velocity * 20);
            if (intercept > 108) return walk;
            if (justLanded || intercept is < -8 or > 67 || view[36] < -.42f ||
                attacking && elapsed >= 16) return high;
            return Upper;
        }
        if (justLanded) return low;
        if (onFloor) return gap > 48 ? walk : low;
        bool canJump = drill == Teacher && view[113] == 0 && view[114] == 0 && view[94] == 0;
        if (view[38] > 0 && MathF.Abs(view[39]) * 320 < 165)
            return canJump && gap is >= 112 and <= 180 ? Encode(Up | forward) : low;
        if (attacking && elapsed < 16 && gap < 130) return low;

        if (drill == LowCounter)
        {
            // Stay grounded. Sweep a visible recovery, or check a close approach
            // with a low kick. Occasionally step in behind a projectile.
            if (gap > 164) return view[41] > 0 ? walk : Wave;
            if (attacking || view[71] > 0 || view[69] > 0)
                return gap < 53 ? StrongCancel : gap < 102 ? Encode(Down | HeavyKick) : low;
            if (gap < 49 || view[28] > 0 && gap < 72) return Encode(Down | LightKick);
            random = AiRandom.Next(random);
            if (random % 6 != 0) return low;
            return gap > 80 ? walk : Encode(Down | LightPunch);
        }
        if (drill == BaitRush)
        {
            // Draw a commitment with one backward step, then reverse into a dash,
            // a moving punch, or a close link. Alternate throw button on contact.
            if (gap <= 40 && view[31] == 0 && view[32] == 0) return Encode(forward | HeavyKick);
            if (gap < 63) return JabUpper;
            if (gap > 145) return Run;
            if (attacking || view[71] > 0) return ShortRush;
            if (view[back == Left ? 60 : 61] > 0) return gap > 101 ? Run : ShortRush;
            return view[115] > .5f ? Encode(HeavyKick) : high;
        }

        // A short press without a visible start can occur during landing or a
        // failed command. Give it a clean release before choosing a new attack.
        if (view[94] > 0 && view[94] * 48 <= 10) return low;
        if (view[31] > 0 || view[32] > 0)
            return gap > 40 ? walk : low; // No throw into visible hit/block stun.
        if (gap <= 40) return Encode(forward | HeavyPunch);
        bool lowStance = view[27] > 0;
        bool patient = view[112] >= .2f; // Twelve visible ticks, not a hidden guard flag.
        if (patient || view[117] > .5f)
            return gap > 138 ? Run : walk;
        if (gap > 192) return view[41] == 0 && view[94] == 0 ? Wave : Run;
        if (view[35] * view[6] > .11f && gap > 85) return Rush;
        if (attacking && gap < 61) return StrongCancel;
        if (gap > 105)
        {
            // Walk through the old automatic jump-in range. Take off only in a
            // narrow band from neutral, never as a repeat during the history window.
            if (canJump && !lowStance && !attacking && view[115] < .33f && gap is >= 144 and <= 178)
                return Encode(Up | forward);
            return walk;
        }
        if (gap < 54) return StrongCancel;
        if (view[8] >= 1f / 3 && gap < 82 && !attacking) return DoubleWave;
        if (gap < 69 && !lowStance) return JabKick;

        // At the same range, break off after a probe or a sustained walk instead
        // of pressing repeatedly. If the opponent holds low, walk into throw range.
        if (view[67] > 0 || view[79] > 0 || view[92] > 0) return walk;
        if (view[115] >= 1 && !attacking) return 0;
        hold = 1;
        return Encode(LightKick);
    }
}
