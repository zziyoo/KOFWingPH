namespace NewKOF.BattleCore.Adaptive;

/// <summary>Explainable affordances, not command eligibility. All distances and
/// flight estimates are deliberately approximate and use only the delayed view.
/// They never mask an input or consult hitboxes, command buffers or frame data.</summary>
public static class TimingPolicy
{
    public const int Inputs = SpacingPolicy.Inputs + 12, Hidden = SpacingPolicy.Hidden,
        Outputs = SpacingPolicy.Outputs;
    public const int HiddenBias = Inputs * Hidden, OutputWeights = HiddenBias + Hidden;
    public const int OutputBias = OutputWeights + Hidden * Outputs, WeightCount = OutputBias + Outputs;
    public const string ObservationSchema = SpacingPolicy.ObservationSchema +
        ";T5:freeFloor,seenFree,throw40,check78,approachGuard,airSeen,airLead21/120," +
        "airClosing,earlyRise,upperBand[-5,54],lateFall,justSawLanding";
    public const string ActionSchema = SpacingPolicy.ActionSchema;

    public static float[] Extend(ReadOnlySpan<float> view)
    {
        if (view.Length != SpacingPolicy.Inputs) throw new ArgumentException("Expected SPC4 view.");
        var x = new float[Inputs];
        view.CopyTo(x);
        bool free = x[12] + x[13] + x[14] + x[15] + x[16] == 0 && x[114] <= .8f;
        bool target = x[29] + x[31] + x[32] + x[33] == 0;
        bool air = x[29] > 0 && x[31] + x[33] == 0;
        float gap = x[1] * 320;
        float speed = x[6] * Math.Clamp(x[35] * 12, -5, 5);
        float lead = x[6] * x[0] * 320 + 21 * speed;
        x[120] = free ? 1 : 0;
        x[121] = target ? 1 : 0;
        x[122] = free && target && gap <= 40 ? 1 : 0;
        x[123] = free && target && gap <= 78 ? 1 : 0;
        x[124] = free && target && (x[112] >= .2f || x[117] > .5f) ? 1 : 0;
        x[125] = air ? 1 : 0;
        x[126] = air ? Math.Clamp(lead / 120, -1, 1) : 0;
        x[127] = air && speed < -1 ? 1 : 0;
        x[128] = air && x[36] > .15f ? 1 : 0;
        x[129] = free && air && lead is >= -5 and <= 54 ? 1 : 0;
        x[130] = air && (x[36] < -.28f || x[30] > 0 && x[34] * 60 >= 12) ? 1 : 0;
        x[131] = target && (x[70] + x[82] > 0) ? 1 : 0;
        return x;
    }

    public static void Forward(ReadOnlySpan<float> weights, ReadOnlySpan<float> input,
        Span<float> hidden, Span<float> p, bool sample = false)
    {
        if (weights.Length != WeightCount || input.Length != Inputs || hidden.Length != Hidden || p.Length != Outputs)
            throw new ArgumentException("Timing network shape mismatch.");
        SequencePolicy.ForwardHeads(weights, input, hidden, p, sample ? 1.8f : 1);
    }
}
