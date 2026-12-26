using NewKOF.BattleCore.Adaptive;
using static NewKOF.BattleCore.Adaptive.ModelPackage;
using static NewKOF.BattleCore.Adaptive.PolicyActions;

namespace AdaptiveLab;

internal sealed record Accuracy(int Frames, int AttackFrames, int AttackMatches, double Exact, double Direction, double Chord, double AttackExact);

/// <summary>Offline optimization only. A round always receives an immutable snapshot.</summary>
internal sealed class Trainer
{
    private readonly float[] _w, _grad = new float[WeightCount], _m = new float[WeightCount], _v = new float[WeightCount];
    private readonly ModelPackage _parent;
    public int Updates { get; private set; }

    public Trainer(ModelPackage parent) => (_parent, _w) = (parent, parent.Weights.ToArray());

    public static ModelPackage Initial(string id, string mode)
    {
        var w = new float[WeightCount];
        var rng = new Random(901);
        for (int i = 0; i < HiddenBias; i++) w[i] = (rng.NextSingle() * 2 - 1) * .2f;
        for (int i = OutputWeights; i < OutputBias; i++) w[i] = (rng.NextSingle() * 2 - 1) * .2f;
        return new ModelPackage(id, mode, 0, TrainingKind.Initial, w);
    }

    public ModelPackage Snapshot(TrainingKind kind) =>
        new(_parent.FighterId, _parent.Mode, _parent.Generation + 1, kind, _w);

    public static Accuracy Score(ModelPackage model, Sample[] data)
    {
        int exact = 0, directions = 0, chords = 0, attack = 0, attackExact = 0;
        Span<float> h = stackalloc float[Hidden], p = stackalloc float[Outputs];
        foreach (var row in data)
        {
            Forward(model.Weights, row.View, h, p);
            TryEncode(row.Keys, out int d, out int c);
            bool dir = MaxIndex(p[..Directions]) == d;
            bool chord = MaxIndex(p[Directions..]) == c;
            if (dir) directions++;
            if (chord) chords++;
            if (dir && chord) exact++;
            if (c != 0) { attack++; if (dir && chord) attackExact++; }
        }
        double n = data.Length;
        return new(data.Length, attack, attackExact, exact / n, directions / n, chords / n, (double)attackExact / Math.Max(attack, 1));

        static int MaxIndex(ReadOnlySpan<float> a)
        {
            int best = 0;
            for (int i = 1; i < a.Length; i++) if (a[i] > a[best]) best = i;
            return best;
        }
    }

    public ModelPackage Clone(Sample[] train, Sample[] validation, int epochs, int attackWeight)
    {
        var shuffle = new Random(465);
        double best = -1;
        ModelPackage? selected = null;
        for (int epoch = 0; epoch < epochs; epoch++)
        {
            shuffle.Shuffle(train);
            for (int i = 0; i < train.Length; i += 128)
            {
                int n = Math.Min(128, train.Length - i);
                for (int j = i; j < i + n; j++) Accumulate(train[j], (int)train[j].Keys >= 16 ? attackWeight : 1);
                Update(n, .003f);
            }
            var candidate = Snapshot(TrainingKind.Clone);
            var accuracy = Score(candidate, validation);
            double score = accuracy.Exact + .25 * accuracy.AttackExact;
            if (score > best) { best = score; selected = candidate; }
        }
        return selected!;
    }

    // One on-policy update per completed batch. Baseline uses other episodes only.
    // No discount: losing later must not make a loss look better.
    public void Reinforce(Round[] episodes, bool rewardToGo)
    {
        float total = episodes.Sum(e => e.Reward);
        foreach (var episode in episodes)
        {
            float baseline = (total - episode.Reward) / (episodes.Length - 1);
            float future = 0;
            for (int i = episode.Steps.Count - 1; i >= 0; i--)
            {
                var step = episode.Steps[i];
                future += step.Reward;
                Accumulate(step, (rewardToGo ? future : episode.Reward) - baseline);
            }
        }
        Update(episodes.Sum(e => e.Steps.Count), .004f);
    }

    // Gradient of the two categorical cross-entropies, scaled by the observed advantage for RL.
    private void Accumulate(Sample row, float factor)
    {
        Span<float> h = stackalloc float[Hidden], p = stackalloc float[Outputs];
        Forward(_w, row.View, h, p);
        if (!TryEncode(row.Keys, out int dir, out int chord)) throw new InvalidDataException("Unknown buttons.");
        p[dir] -= 1;
        p[Directions + chord] -= 1;
        Span<float> delta = stackalloc float[Hidden];
        delta.Clear();
        for (int i = 0; i < Outputs; i++)
        {
            float error = factor * p[i];
            _grad[OutputBias + i] += error;
            int start = OutputWeights + i * Hidden;
            for (int j = 0; j < Hidden; j++)
            {
                _grad[start + j] += error * h[j];
                delta[j] += _w[start + j] * error;
            }
        }
        for (int i = 0; i < Hidden; i++)
        {
            float error = delta[i] * (1 - h[i] * h[i]);
            _grad[HiddenBias + i] += error;
            for (int j = 0; j < Vision.Size; j++)
                _grad[i * Vision.Size + j] += error * row.View[j];
        }
    }

    private void Update(int batchSize, float rate)
    {
        if (batchSize == 0) throw new InvalidOperationException("Empty batch.");
        Updates++;
        float a = 1 - MathF.Pow(.9f, Updates), b = 1 - MathF.Pow(.999f, Updates);
        for (int i = 0; i < WeightCount; i++)
        {
            float g = _grad[i] / batchSize;
            _m[i] = .9f * _m[i] + .1f * g;
            _v[i] = .999f * _v[i] + .001f * g * g;
            _w[i] -= rate * (_m[i] / a) / (MathF.Sqrt(_v[i] / b) + 1e-8f);
            _grad[i] = 0;
        }
    }
}
