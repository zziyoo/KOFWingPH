using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>SEQ3 first decides whether to initiate an attack, then selects a compatible plan.
/// The duration head applies only to single-chord attacks. All other plans retain TML2 timing.</summary>
public static class SequencePolicy
{
    public const int Inputs = TemporalPolicy.Inputs + 22, Hidden = TemporalPolicy.Hidden;
    public const int Edge = TemporalPolicy.Outputs, Duration = Edge + 2, Outputs = Duration + 3;
    public const int HiddenBias = Inputs * Hidden, OutputWeights = HiddenBias + Hidden;
    public const int OutputBias = OutputWeights + Hidden * Outputs, WeightCount = OutputBias + Outputs;
    public const string ObservationSchema = TemporalPolicy.ObservationSchema +
        ";S3:two-own-rises[LP,HP,LK,HK,age/48,hold/8];range-tents(30:20:170)/25;closing;falling";
    public const string ActionSchema = TemporalPolicy.ActionSchema +
        ";S3:plan|attack(quiet,press);primitive-button-hold=1,2,5+release;sample-logit-scale=1.4";
    public static bool PrimitivePress(int a) => a < 144 && a % 16 != 0;
    public static bool Attack(int a) => a >= 144 ? a != 153 : PrimitivePress(a);
    public static int Bucket(int frames) => frames <= 1 ? 0 : frames <= 3 ? 1 : 2;
    public static int Frames(int bucket) => bucket switch
    {
        0 => 1, 1 => 2, 2 => 5, _ => throw new ArgumentOutOfRangeException(nameof(bucket))
    };

    public static InputBits[] Execute(int action, bool right, int interval, int hold)
    {
        if (!PrimitivePress(action)) return TemporalPolicy.Execute(action, right, interval);
        if (hold is not (1 or 2 or 5) || interval is < 1 or > 32) throw new ArgumentOutOfRangeException();
        var chord = PolicyActions.Decode(action / 16, action % 16);
        var result = new InputBits[Math.Max(interval, hold + 1)];
        result.AsSpan(0, hold).Fill(chord);
        result.AsSpan(hold).Fill(chord & (InputBits)15);
        return result;
    }

    public static void Forward(ReadOnlySpan<float> weights, ReadOnlySpan<float> input,
        Span<float> hidden, Span<float> p, bool sample = false)
    {
        if (weights.Length != WeightCount || input.Length != Inputs || hidden.Length != Hidden || p.Length != Outputs)
            throw new ArgumentException("Sequence network shape mismatch.");
        ForwardHeads(weights, input, hidden, p, sample ? 1.4f : 1);
    }

    internal static void ForwardHeads(ReadOnlySpan<float> weights, ReadOnlySpan<float> input,
        Span<float> hidden, Span<float> p, float scale)
    {
        int bias = input.Length * Hidden, output = bias + Hidden;
        for (int i = 0; i < Hidden; i++)
            hidden[i] = MathF.Tanh(weights[bias + i] + TemporalPolicy.Dot(input, weights[(i * input.Length)..]));
        for (int i = 0; i < Outputs; i++)
            p[i] = (weights[output + Hidden * Outputs + i] + TemporalPolicy.Dot(hidden, weights[(output + i * Hidden)..]))
                * scale;
        TemporalPolicy.Normalize(p[Edge..Duration]);
        TemporalPolicy.Normalize(p[Duration..]);
        Span<float> peaks = stackalloc float[2] { float.NegativeInfinity, float.NegativeInfinity };
        Span<float> sums = stackalloc float[2] { 0, 0 };
        for (int i = 0; i < Edge; i++)
        {
            int k = Attack(i) ? 1 : 0;
            peaks[k] = Math.Max(peaks[k], p[i]);
        }
        for (int i = 0; i < Edge; i++)
        {
            int k = Attack(i) ? 1 : 0;
            sums[k] += p[i] = MathF.Exp(p[i] - peaks[k]);
        }
        for (int i = 0; i < Edge; i++) p[i] /= sums[Attack(i) ? 1 : 0];
    }

    // Convert conditional plan probabilities to their joint mass before drawing one physical plan.
    public static void Joint(Span<float> p)
    {
        for (int i = 0; i < Edge; i++) p[i] *= p[Edge + (Attack(i) ? 1 : 0)];
    }

    public static int Sample(ReadOnlySpan<float> p, ref uint random)
    {
        double draw = (random = AiRandom.Next(random)) / 4294967296d;
        int last = 0;
        for (int i = 0; i < p.Length; i++)
        {
            if (p[i] > 0) last = i;
            if ((draw -= p[i]) < 0) return i;
        }
        return last;
    }
}

/// <summary>Read only the previous committed self chord. Never derive features from a
/// pending plan, its target duration or future keys in a recording.</summary>
public sealed class SequenceMemory
{
    private struct Press
    {
        public int Buttons, Age, Hold;
        public void Write(Span<float> dst)
        {
            if (Age is 0 or > 48) return;
            for (int i = 0; i < 4; i++) dst[i] = (Buttons >> i) & 1;
            dst[4] = Age / 48f;
            dst[5] = Math.Min(8, Hold) / 8f;
        }
    }

    private Press _last, _older;
    private int _previous;

    public void Advance(ReadOnlySpan<float> raw)
    {
        int buttons = 0;
        for (int i = 0; i < 4; i++) if (raw[62 + i] > 0) buttons |= 1 << i;
        if (_older.Age != 0) _older.Age++;
        if (_last.Age != 0) _last.Age++;
        if ((buttons & ~_previous) != 0)
        {
            _older = _last;
            _last = new Press { Buttons = buttons, Hold = 1, Age = 1 };
        }
        else if (buttons != 0 && buttons == _previous) _last.Hold++;
        _previous = buttons;
    }

    public float[] Extend(ReadOnlySpan<float> seen)
    {
        if (seen.Length != TemporalPolicy.Inputs) throw new ArgumentException("Expected delayed TML2 view.");
        var result = new float[SequencePolicy.Inputs];
        seen.CopyTo(result);
        var extra = result.AsSpan(TemporalPolicy.Inputs);
        _last.Write(extra);
        _older.Write(extra[6..]);
        for (int i = 0; i < 8; i++)
            extra[12 + i] = Math.Max(0, 1 - MathF.Abs(320 * seen[1] - (30 + i * 20)) / 25);
        extra[20] = Math.Clamp(-MathF.Sign(seen[0]) * seen[35] * 3, -1, 1);
        extra[21] = Math.Clamp(-seen[36] * 2, -1, 1);
        return result;
    }
}
