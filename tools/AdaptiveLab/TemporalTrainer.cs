using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.Input;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;

namespace AdaptiveLab;

internal sealed record DecisionScore(int Decisions, int AttackEdges, int ExactEdges, double Exact,
    double MacroRecall, double EdgeRecall, double EdgePrecision, int Motions, int ExactMotions,
    Dictionary<string, double> Recall, int RisingEdges, int PredictedEdges, int MatchedEdges);

internal sealed class TemporalTrainer
{
    private readonly float[] _w, _grad = new float[WeightCount], _m = new float[WeightCount], _v = new float[WeightCount];
    private readonly ModelPackage _parent;
    private readonly bool _factorized, _history;
    public int Updates { get; private set; }

    public TemporalTrainer(ModelPackage parent, bool factorized = false, bool history = true)
    {
        if (!parent.IsTemporal) throw new ArgumentException("A v2 policy is required.");
        (_parent, _w, _factorized, _history) = (parent, parent.Weights.ToArray(), factorized, history);
        if (!history)
            for (int i = 0; i < Hidden; i++) _w.AsSpan(i * Inputs + Vision.Size, Inputs - Vision.Size).Clear();
    }

    public static ModelPackage Initial(string id, string mode, RulesFingerprint rules, int cadence, int reaction)
    {
        float[] w = new float[WeightCount];
        var rng = new Random(901);
        for (int i = 0; i < HiddenBias; i++) w[i] = (rng.NextSingle() * 2 - 1) * .15f;
        for (int i = OutputWeights; i < OutputBias; i++) w[i] = (rng.NextSingle() * 2 - 1) * .15f;
        return new(id, mode, 0, TrainingKind.Initial, w, cadence, reaction, rules);
    }

    public ModelPackage Snapshot(TrainingKind kind) => new(_parent.FighterId, _parent.Mode,
        _parent.Generation + 1, kind, _w, _parent.Cadence, _parent.Reaction, _parent.Rules!);

    // A label is the input plan at the decision boundary. Motion predictions include their attack edge.
    private static bool Attack(int a) => a >= 144 ? a != 153 : a % 16 != 0;
    private static bool Motion(int a) => a is >= 144 and <= 149 or 152 or 154;
    private static string Category(int a, float facing)
    {
        if (a >= Outputs) return "invalid";
        if (Motion(a)) return "motion";
        if (a is 150 or 151) return "link";
        if (Attack(a)) return "normal";
        if (a == 153) return "approach";
        var keys = PolicyActions.Decode(a / 16, 0);
        if ((keys & InputBits.Up) != 0) return "jump";
        if ((keys & (facing > 0 ? InputBits.Left : InputBits.Right)) != 0) return "cover";
        return (keys & (InputBits.Left | InputBits.Right)) != 0 ? "approach" : "wait";
    }

    public DecisionScore Score(PolicyDecision[] data)
    {
        int rising = 0, proposed = 0, equal = 0;
        int exact = 0, edges = 0, predicted = 0, correct = 0, motions = 0, matched = 0;
        var counts = new Dictionary<string, int>();
        var hits = new Dictionary<string, int>();
        Span<float> h = stackalloc float[Hidden], p = stackalloc float[Outputs];
        foreach (var row in data)
        {
            Forward(_w, row.View, h, p, _factorized);
            int a = _factorized ? Max(p[..10]) * 16 + Max(p[10..26]) : Max(p);
            // Compare the button transitions and full physical chord at equal offsets.
            // A two-hit plan contributes two edges, a held button only one.
            var target = Execute(row.Action, row.View[6] > 0, 6);
            InputBits[] guess = a < Outputs ? Execute(a, row.View[6] > 0, 6) : [];
            InputBits t0 = InputBits.None;
            for (int k = 0; k < 4; k++)
                if (row.View[62 + k] > 0) t0 |= (InputBits)(16 << k);
            InputBits g0 = t0;
            for (int k = 0; k < Math.Max(target.Length, guess.Length); k++)
            {
                InputBits t = k < target.Length ? target[k] : InputBits.None;
                InputBits g = k < guess.Length ? guess[k] : InputBits.None;
                bool te = ((int)(t & ~t0) & 0xf0) != 0, ge = ((int)(g & ~g0) & 0xf0) != 0;
                if (te) rising++;
                if (ge) proposed++;
                if (te && ge && t == g) equal++;
                t0 = t;
                g0 = g;
            }
            string label = Category(row.Action, row.View[6]);
            counts[label] = counts.GetValueOrDefault(label) + 1;
            if (label == Category(a, row.View[6])) hits[label] = hits.GetValueOrDefault(label) + 1;
            if (Attack(a)) predicted++;
            if (Attack(row.Action)) edges++;
            if (Motion(row.Action)) motions++;
            if (a == row.Action)
            {
                exact++;
                if (Attack(a)) correct++;
                if (Motion(a)) matched++;
            }
        }
        var recall = counts.ToDictionary(x => x.Key, x => (double)hits.GetValueOrDefault(x.Key) / x.Value);
        return new(data.Length, edges, correct, (double)exact / data.Length, recall.Values.Average(),
            (double)correct / Math.Max(1, edges), (double)correct / Math.Max(1, predicted), motions, matched, recall, rising, proposed, equal);

        static int Max(ReadOnlySpan<float> p)
        {
            int best = 0;
            for (int i = 1; i < p.Length; i++) if (p[i] > p[best]) best = i;
            return best;
        }
    }

    public void Fit(PolicyDecision[] data, PolicyDecision[] valid, int epochs, int weight)
    {
        var shuffled = data.ToArray();
        var rng = new Random(465);
        double best = -1;
        float[] selected = [];
        for (int epoch = 0; epoch < epochs; epoch++)
        {
            rng.Shuffle(shuffled);
            for (int i = 0; i < shuffled.Length; i += 128)
            {
                int count = Math.Min(128, shuffled.Length - i);
                foreach (var d in shuffled.AsSpan(i, count))
                    Accumulate(d, Attack(d.Action) ? weight : 1, false);
                Update(count, .004f);
            }
            var s = Score(valid);
            double metric = s.MacroRecall + 2 * s.EdgeRecall * s.EdgePrecision / Math.Max(.001, s.EdgeRecall + s.EdgePrecision);
            if (metric > best) { best = metric; selected = _w.ToArray(); }
        }
        selected.CopyTo(_w, 0);
    }

    // Full-episode Monte Carlo returns. The optional clipped surrogate reuses exactly the same
    // on-policy actions for three epochs. No discount for losing later, reward for meter or action count.
    public void Improve(Round[] batch, bool clipped)
    {
        float total = batch.Sum(e => e.Reward);
        int count = batch.Sum(e => e.Decisions.Count);
        for (int epoch = 0; epoch < (clipped ? 3 : 1); epoch++)
        {
            foreach (var e in batch)
            {
                float baseline = (total - e.Reward) / (batch.Length - 1);
                float future = 0;
                for (int i = e.Decisions.Count - 1; i >= 0; i--)
                {
                    future += e.Returns[i];
                    Accumulate(e.Decisions[i], future - baseline, clipped);
                }
            }
            Update(count, clipped ? .0009f : .002f);
        }
    }

    private void Accumulate(PolicyDecision row, float factor, bool clipped)
    {
        Span<float> h = stackalloc float[Hidden], p = stackalloc float[Outputs], delta = stackalloc float[Hidden];
        Forward(_w, row.View, h, p, _factorized);
        if (clipped)
        {
            float ratio = p[row.Action] / Math.Max(1e-12f, row.Probability);
            if (factor > 0 && ratio > 1.2f || factor < 0 && ratio < .8f) return;
            factor *= ratio;
        }
        if (_factorized) { p[row.Action / 16]--; p[10 + row.Action % 16]--; }
        else p[row.Action]--;
        delta.Clear();
        for (int i = 0; i < (_factorized ? 26 : Outputs); i++)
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
            for (int j = 0; j < (_history ? Inputs : Vision.Size); j++)
                _grad[i * Inputs + j] += error * row.View[j];
        }
    }

    private void Update(int count, float rate)
    {
        if (count == 0) throw new InvalidOperationException("No decision samples.");
        Updates++;
        float a = 1 - MathF.Pow(.9f, Updates), b = 1 - MathF.Pow(.999f, Updates);
        for (int i = 0; i < WeightCount; i++)
        {
            float g = _grad[i] / count;
            _m[i] = .9f * _m[i] + .1f * g;
            _v[i] = .999f * _v[i] + .001f * g * g;
            _w[i] -= rate * (_m[i] / a) / (MathF.Sqrt(_v[i] / b) + 1e-8f);
            _grad[i] = 0;
        }
    }
}
