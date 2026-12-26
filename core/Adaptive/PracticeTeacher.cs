using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using static NewKOF.BattleCore.Input.InputBits;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>
/// Synthetic demonstrations (6), a cautious counterpuncher (7), and jump-in practice (8).
/// Only receives the delayed view. Facing and directions are in canonical seat coordinates.
/// Returns the same physical controls and finite input sequences available to the learner.
/// </summary>
public static class PracticeTeacher
{
    private const int Wave = 144, Rush = 147, Upper = 149, JabKick = 151,
        StrongCancel = 152, Run = 153, DoubleWave = 154;

    public static int Decide(ReadOnlySpan<float> view, int drill, ref uint random, out int hold)
    {
        if (view.Length < Inputs) throw new ArgumentException("Missing temporal history.", nameof(view));
        if (drill is < 6 or > 9) throw new ArgumentOutOfRangeException(nameof(drill));
        hold = 2;
        var forward = view[6] >= 0 ? Right : Left;
        var back = forward == Right ? Left : Right;
        bool air = view[12] > 0, airborneRival = view[29] > 0;
        float distance = view[1] * 320;
        bool attacking = view[30] > 0;
        bool jumpThreat = airborneRival && (!attacking || view[34] * 60 < 14);
        int cover = Encode(air || jumpThreat ? back : Down | back);
        int walk = Encode(forward), jump = Encode(Up | forward);

        if (view[14] > 0 || view[15] > 0 || view[16] > 0) return cover;
        if (view[13] > 0) return 0; // Release after committing, including failed attacks.
        // Evaluation-only opponent. Alternate patient low guard with jump-ins and
        // sweep a visible recovery. Never included in demonstrations or validation.
        if (drill == 9)
        {
            if (air) return distance < 105 && view[19] <= .1f ? Encode(LightKick) : 0;
            if (jumpThreat) return distance < 80 ? Upper : cover;
            if (attacking && distance < 97) return view[34] * 60 < 18 ? cover : Encode(Down | HeavyKick);
            if (distance > 170) return walk;
            random = AiRandom.Next(random);
            if (random % 10 < 6) return cover;
            return distance < 56 ? StrongCancel : jump;
        }
        if (air)
        {
            // Approach on the way up. Strike once on descent, never mash through landing.
            if (view[19] > 0 || distance > 92 || view[20] > 0 || view[67] > 0) return 0;
            hold = 5;
            return Encode(HeavyKick);
        }
        if (drill == 8)
        {
            if (distance > 175) return walk;
            return distance < 54 ? Encode(Up) : jump;
        }

        if (view[58] > 0) return jump;

        bool shot = view[38] > 0 && MathF.Abs(view[39]) * 320 < 165;
        bool floored = view[33] > 0 || airborneRival && view[31] > 0;
        if (floored) return distance > 52 ? walk : cover;
        if (jumpThreat)
        {
            // Project visible horizontal travel through a normal reaction and startup.
            // Resolve a crossover using the facing observed now, never future positions.
            float speed = Math.Clamp(view[35] * 12, -5, 5);
            float intercept = MathF.Abs(view[0] * 320 + speed * 18);
            if (intercept > 105) return walk;
            if (view[36] < -.47f || intercept > 78) return cover;
            return Upper;
        }
        if (shot) return drill == 6 && distance > 108 ? jump : cover;
        if (attacking && view[34] * 60 < 15 && distance < 132) return cover;

        if (drill == 7)
        {
            if (distance > 158) return view[41] == 0 ? Wave : walk;
            if (attacking || view[71] > 0 || view[69] > 0)
                return distance < 58 ? StrongCancel : distance < 111 ? Encode(Down | HeavyKick) : Rush;
            random = AiRandom.Next(random);
            if (random % 4 != 0) return cover;
            return distance < 42 ? Encode(forward | HeavyPunch) :
                distance > 103 ? walk : Encode(LightKick);
        }

        // Deterministic labels for the student. The common controller adds observation
        // noise, decision jitter and occasional mistakes independently of this policy.
        if (distance > 210) return view[41] == 0 ? Wave : Run;
        if ((view[27] > 0 && distance > 68) || (view[32] > 0 && distance > 90))
            return distance > 124 ? Run : walk;
        if (attacking && distance < 70) return Upper;
        if ((view[28] > 0 && distance > 112) || (view[35] * view[6] > .09f && distance > 85)) return Rush;
        if (distance >= 116) return jump;
        if (distance > 74)
        {
            // One-tick probe, then close the gap against a visible block instead of
            // repeating the same button. The previous six/twelve ticks include recovery.
            if (view[32] > 0 || view[67] > 0 || view[79] > 0) return walk;
            hold = 1;
            return Encode(LightKick);
        }
        if (distance < 41 && view[31] == 0 && !airborneRival) return Encode(forward | HeavyPunch);
        if (view[8] >= 1f / 3 && !attacking) return DoubleWave;
        if (distance < 54) return StrongCancel;
        if (view[32] > 0 || view[73] > 0) return walk;
        return JabKick;
    }
}
