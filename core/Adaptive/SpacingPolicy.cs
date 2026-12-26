namespace NewKOF.BattleCore.Adaptive;

/// <summary>Same physical plans and timing as SEQ3. Increase confidence within
/// the conditional heads without imposing an action mask or forcing a move.</summary>
public static class SpacingPolicy
{
    public const int Inputs = SequencePolicy.Inputs + 8, Hidden = SequencePolicy.Hidden,
        Outputs = SequencePolicy.Outputs;
    public const int HiddenBias = Inputs * Hidden, OutputWeights = HiddenBias + Hidden;
    public const int OutputBias = OutputWeights + Hidden * Outputs, WeightCount = OutputBias + Outputs;
    public const string ObservationSchema = SequencePolicy.ObservationSchema +
        ";S4:seenCrouch/60;selfRiseRecency180;landRecency30;forwardHeld/12;" +
        "selfMoveEndRecency24;seenGuardRecency60;airIntercept18/160;seenEarlyAttack15";
    public const string ActionSchema = SequencePolicy.ActionSchema + ";S4:override-sample-logit-scale=1.8";

    public static void Forward(ReadOnlySpan<float> weights, ReadOnlySpan<float> input,
        Span<float> hidden, Span<float> p, bool sample = false)
    {
        if (weights.Length != WeightCount || input.Length != Inputs || hidden.Length != Hidden || p.Length != Outputs)
            throw new ArgumentException("Spacing network shape mismatch.");
        SequencePolicy.ForwardHeads(weights, input, hidden, p, sample ? 1.8f : 1);
    }
}

/// <summary>Advance on every observed frame, including during long plans.
/// Only uses delayed opponent poses. A visible crouch cannot establish a guard input.
/// Floor transitions include launches and recoveries, not just voluntary jumps.</summary>
public sealed class SpacingMemory
{
    private int _crouch, _rise, _land, _forward, _release, _guard;
    private bool _above, _moving;

    public void Advance(ReadOnlySpan<float> seen)
    {
        if (seen.Length != TemporalPolicy.Inputs) throw new ArgumentException("Expected delayed TML2 view.");
        bool air = seen[12] > 0, move = seen[13] > 0;
        _crouch = seen[27] > 0 ? Math.Min(60, _crouch + 1) : 0;
        _rise = air && !_above ? 180 : Math.Max(0, _rise - 1);
        _land = !air && _above ? 30 : Math.Max(0, _land - 1);
        _forward = seen[seen[6] >= 0 ? 61 : 60] > 0 ? Math.Min(12, _forward + 1) : 0;
        _release = _moving && !move ? 24 : Math.Max(0, _release - 1);
        _guard = seen[32] > 0 ? 60 : Math.Max(0, _guard - 1);
        _above = air;
        _moving = move;
    }

    public float[] Extend(ReadOnlySpan<float> view)
    {
        if (view.Length != SequencePolicy.Inputs) throw new ArgumentException("Expected SEQ3 view.");
        var x = new float[SpacingPolicy.Inputs];
        view.CopyTo(x);
        x[112] = _crouch / 60f;
        x[113] = _rise / 180f;
        x[114] = _land / 30f;
        x[115] = _forward / 12f;
        x[116] = _release / 24f;
        x[117] = _guard / 60f;
        float projected = view[0] * 320 + 18 * Math.Clamp(view[35] * 12, -5, 5);
        x[118] = view[29] > 0 ? Math.Min(1, MathF.Abs(projected) / 160) : 0;
        x[119] = view[30] > 0 && view[34] < .25f ? 1 : 0;
        return x;
    }
}
