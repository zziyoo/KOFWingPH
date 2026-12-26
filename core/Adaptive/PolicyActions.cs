using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.AI;
using static NewKOF.BattleCore.Adaptive.ModelPackage;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>Canonical P1 coordinates. No move IDs, forced commands or auto-cancels.</summary>
public static class PolicyActions
{
    public const int Delay = 4;
    public const int Directions = 9;
    public const string Schema = "v1:seat-relative;delay4;60Hz;dir=0,1,2,4,5,6,8,9,10;chord=(LP,HP,LK,HK)<<4;sample-softmax";
    private static ReadOnlySpan<byte> Masks => [0,1,2,4,5,6,8,9,10];

    public static InputBits Decode(int direction, int chord)
    {
        if ((uint)direction >= Directions || (uint)chord >= 16) throw new ArgumentOutOfRangeException();
        return (InputBits)(Masks[direction] | chord << 4);
    }

    public static bool TryEncode(InputBits canonical, out int direction, out int chord)
    {
        direction = Masks.IndexOf((byte)((int)canonical & 15));
        chord = (int)canonical >> 4;
        return direction >= 0 && chord < 16;
    }

    public const int HiddenBias = Vision.Size * Hidden;
    public const int OutputWeights = HiddenBias + Hidden;
    public const int OutputBias = OutputWeights + Hidden * Outputs;

    public static void Forward(ReadOnlySpan<float> weights, ReadOnlySpan<float> observation,
        Span<float> hidden, Span<float> probabilities)
    {
        if (weights.Length != WeightCount || observation.Length != Vision.Size ||
            hidden.Length != Hidden || probabilities.Length != Outputs) throw new ArgumentException("Network shape mismatch.");
        for (int i = 0; i < Hidden; i++)
        {
            float sum = weights[HiddenBias + i];
            for (int j = 0; j < Vision.Size; j++)
                sum += weights[i * Vision.Size + j] * observation[j];
            hidden[i] = MathF.Tanh(sum);
        }
        for (int i = 0; i < Outputs; i++)
        {
            float sum = weights[OutputBias + i];
            for (int j = 0; j < Hidden; j++)
                sum += weights[OutputWeights + i * Hidden + j] * hidden[j];
            probabilities[i] = sum;
        }
        Softmax(probabilities[..Directions]);
        Softmax(probabilities[Directions..]);
    }

    private static void Softmax(Span<float> values)
    {
        float max = float.NegativeInfinity, total = 0;
        foreach (float value in values) max = Math.Max(value, max);
        for (int i = 0; i < values.Length; i++) total += values[i] = MathF.Exp(values[i] - max);
        for (int i = 0; i < values.Length; i++) values[i] /= total;
    }

    private static int Pick(ReadOnlySpan<float> probabilities, ref uint random)
    {
        random = AiRandom.Next(random);
        double draw = random / 4294967296.0;
        for (int i = 0; i < probabilities.Length - 1; i++)
            if ((draw -= probabilities[i]) < 0) return i;
        return probabilities.Length - 1;
    }

    // Randomness belongs to the caller's sampler and never enters the feature vector.
    public static InputBits Sample(ModelPackage package, ReadOnlySpan<float> observation, ref uint random)
    {
        Span<float> hidden = stackalloc float[Hidden];
        Span<float> p = stackalloc float[Outputs];
        Forward(package.Weights, observation, hidden, p);
        return Decode(Pick(p[..Directions], ref random), Pick(p[Directions..], ref random));
    }
}

/// <summary>A FIFO of committed observations. Reading or retrying a frame never advances time.</summary>
public sealed class ReactionWindow
{
    private readonly Queue<float[]> _frames = new();
    public float[]? Seen => _frames.Count == PolicyActions.Delay ? _frames.Peek() : null;
    public void Commit(float[] observation)
    {
        if (observation.Length != Vision.Size) throw new ArgumentException(nameof(observation));
        if (Seen != null) _frames.Dequeue();
        _frames.Enqueue(observation);
    }
}
