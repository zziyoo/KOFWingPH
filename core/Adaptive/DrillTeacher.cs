using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>
/// Demonstrations and sparse sparring partners. The caller supplies the same seat-relative
/// visible observation and timing as the student. No fighter identifiers or move lookups.
/// </summary>
public static class DrillTeacher
{
    public const int ActionCount = 155;
    private const int WaveA = 144, WaveC = 145, BackA = 146, BackC = 147,
        UpperA = 148, UpperC = 149, JabUpper = 150, JabKick = 151,
        StrongBack = 152, Dash = 153, DoubleWave = 154;

    /// <summary>
    /// Input plans, not guaranteed moves. Facing is sampled once when committing to the
    /// sequence. Cross-ups, whiffs, interruptions and resource limits still apply.
    /// </summary>
    public static InputBits[] Sequence(int action, bool facingRight)
    {
        InputBits f = facingRight ? Right : Left;
        InputBits b = facingRight ? Left : Right;
        InputBits punch = (action & 1) == 0 ? LightPunch : HeavyPunch;
        return action switch
        {
            WaveA or WaveC => [Down, Down | f, f | punch, f | punch, None, None],
            BackA or BackC => [Down, Down | b, b | punch, b | punch, None, None],
            UpperA or UpperC => [f, Down, Down | f | punch, Down | f | punch, None, None],
            JabUpper => Link(LightPunch, 10, [Down | f | HeavyPunch, Down | f | HeavyPunch, None, None]),
            JabKick => Link(LightPunch, 19, [LightKick, LightKick, None, None]),
            StrongBack => Link(HeavyPunch, 20, Sequence(BackA, facingRight)),
            Dash => [f, None, f, f, f, f, f, f, f, f, f, f],
            DoubleWave => [Down, Down | f, f, Down, Down | f, f | LightPunch, f | LightPunch, None, None],
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

        // Fixed timings include releases and a neutral gap, never a wait for a hidden cancel window.
        static InputBits[] Link(InputBits button, int delay, InputBits[] second)
        {
            var sequence = new InputBits[delay + second.Length];
            sequence[0] = sequence[1] = button;
            second.CopyTo(sequence, delay);
            return sequence;
        }
    }

    private static int Press(InputBits keys)
    {
        if (!PolicyActions.TryEncode(keys, out int direction, out int chord))
            throw new ArgumentException("Illegal demonstration chord.", nameof(keys));
        return direction * 16 + chord;
    }

    /// <summary>0 demonstrates. Partners 1–5 teach guarding, anti-air, approach,
    /// normal links and motion inputs respectively.</summary>
    public static int Decide(ReadOnlySpan<float> view, int drill, ref uint random)
    {
        if (view.Length < Vision.Size) throw new ArgumentException("Incomplete observation.", nameof(view));
        if (drill is < 0 or > 5) throw new ArgumentOutOfRangeException(nameof(drill));
        random = AiRandom.Next(random);
        int roll = (int)(random % 100);
        bool right = view[6] > 0;
        InputBits forward = right ? Right : Left;
        InputBits back = right ? Left : Right;
        float range = view[1] * 320;
        bool air = view[12] > 0, opponentAir = view[29] > 0;
        bool opponentAttacking = view[30] > 0;
        bool closeShot = view[38] > 0 && MathF.Abs(view[39]) * 320 < 148;
        int walk = Press(forward), jump = Press(forward | Up);
        int cover = Press(opponentAir || air ? back : back | Down);

        if (view[14] > 0 || view[15] > 0 || view[16] > 0)
            return drill == 0 ? cover : 0;
        if (view[13] > 0) return 0;
        if (air)
        {
            if (range < 102 && view[19] <= 0)
                return Press(roll < 70 ? HeavyKick : LightKick);
            return Press(forward);
        }

        // Keep each exercise focused. A partner leaves recovery gaps so a beginner
        // can react; drills never alter health, starting position, or timing rules.
        switch (drill)
        {
            case 1:
                if (range > 112) return roll < 22 ? jump : walk;
                if (range > 85) return roll < 50 ? Press(HeavyKick) : walk;
                return roll < 38 ? Press(Down | HeavyKick) : roll < 75 ? Press(HeavyPunch) : Press(LightKick);
            case 2:
                return range > 170 ? walk : range < 50 && roll < 50 ? Press(Up) : jump;
            case 3:
                if (range < 88) return roll < 75 ? Press(back) : Press(LightKick);
                if (view[41] > 0 || roll < 28) return range < 175 ? Press(back) : 0;
                return roll < 63 ? WaveA : WaveC;
            case 4:
                if (range > 48) return walk;
                return roll < 65 ? 0 : Press(HeavyPunch | HeavyKick);
            case 5:
                if (range > 145) return roll < 40 ? WaveA : walk;
                if (range < 55) return roll < 60 ? Press(back) : Press(HeavyKick);
                return roll < 38 ? 0 : roll < 72 ? Press(HeavyKick) : BackA;
        }

        if (closeShot) return range > 105 && roll < 26 ? jump : cover;
        if (view[33] > 0 || (opponentAir && view[31] > 0))
            return range > 48 ? walk : cover;
        if (opponentAir && view[36] > -.55f)
        {
            // Use the visible last four ticks to lead the approach. Waiting until the
            // delayed image itself enters punching distance is too late for a jump-in.
            float approach = Math.Clamp(-MathF.Sign(view[0]) * view[35] * 12, 0, 5);
            float intercept = range - approach * 15;
            if (intercept < 62 && roll < 86)
                return roll < 28 ? UpperA : UpperC;
            if (intercept < 109) return cover;
            return walk;
        }
        if (opponentAttacking && range < 122 && view[34] * 60 < 17 && roll < 91) return cover;
        if (view[8] >= 1f / 3 && range < 78 && roll < 25) return DoubleWave;
        if (range > 122)
        {
            bool walking = view[right ? 61 : 60] > 0;
            if (!walking && view[41] == 0 && roll < 37) return roll < 18 ? WaveA : WaveC;
            if (roll < 55 && range < 210) return BackC;
            return roll < 75 && view[11] == 0 ? Dash : walk;
        }
        if (range > 75)
            return roll < 32 ? Press(LightKick) : roll < 51 ? Press(HeavyKick) : roll < 76 ? BackA : walk;
        if (view[32] > 0 && range < 44) return Press(forward | HeavyPunch);
        if (range < 59 && roll < 40) return StrongBack;
        return roll < 52 ? JabUpper : roll < 72 ? JabKick
            : roll < 86 ? Press(Down | LightKick) : Press(Down | HeavyKick);
    }
}
