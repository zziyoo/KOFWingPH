using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.Input;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;

namespace AdaptiveLab;

internal sealed record DecisionScore(int Decisions, int AttackEdges, int ExactEdges, double Exact,
    double MacroRecall, double EdgeRecall, double EdgePrecision, int Motions, int ExactMotions,
    Dictionary<string, double> Recall, int RisingEdges, int PredictedEdges, int MatchedEdges,
    Dictionary<string, int> Support, int TruePositivePlans, int PredictedPlans,
    int PrimitivePresses, int ExactWithDuration, int[] HoldSupport, int[] MatchedHolds, int FirstChord);

internal sealed class TemporalTrainer
{
    private readonly float[] _w, _grad, _m, _v;
    private readonly int _inputs, _outputs, _hiddenBias, _outputWeights, _outputBias;
    private readonly ModelPackage _parent;
    private readonly bool _factorized, _history;
    private bool Conditional => _parent.EvaluationOnly || _parent.IsSequence;
    public int Updates { get; private set; }
    public int SelectedEpoch { get; private set; }
    private float[]? _mean;
    public int AveragedEpochs { get; private set; }

    public ModelPackage AverageClone(TrainingKind kind = TrainingKind.Clone)
    {
        if (_mean == null) throw new InvalidOperationException("No averaged clone.");
        if (_parent.IsFollow) return FollowSnapshot(_mean, kind);
        if (_parent.IsTiming) return TimingSnapshot(_mean, kind);
        if (_parent.IsSpacing) return SpacingSnapshot(_mean);
        return ModelPackage.CreateSequence(_parent.FighterId, _parent.Mode, _parent.Generation + 1,
            TrainingKind.Clone, _mean, _parent.Cadence, _parent.Reaction, _parent.Rules!);
    }

    public TemporalTrainer(ModelPackage parent, bool factorized = false, bool history = true)
    {
        if (parent.IsLegacy || !parent.IsTemporal && (factorized || !history))
            throw new ArgumentException("Expected temporal policy. Ablations require TML2.");
        (_parent, _w, _factorized, _history) = (parent, parent.Weights.ToArray(), factorized, history);
        _grad = new float[_w.Length];
        _m = new float[_w.Length];
        _v = new float[_w.Length];
        _inputs = parent.IsFollow ? FollowPolicy.Inputs : parent.IsTiming ? TimingPolicy.Inputs : parent.IsSpacing ? SpacingPolicy.Inputs
            : parent.IsSequence ? SequencePolicy.Inputs : Inputs;
        _outputs = Conditional ? SequencePolicy.Outputs : Outputs;
        _hiddenBias = Hidden * _inputs;
        _outputWeights = _hiddenBias + Hidden;
        _outputBias = _outputWeights + Hidden * _outputs;
        if (!history)
            for (int i = 0; i < Hidden; i++) _w.AsSpan(i * Inputs + Vision.Size, Inputs - Vision.Size).Clear();
    }

    public static ModelPackage Initial(string id, string mode, RulesFingerprint rules, int cadence, int reaction,
        bool sequence = false, int seed = 901)
    {
        float[] w = new float[WeightCount];
        var rng = new Random(seed);
        for (int i = 0; i < HiddenBias; i++) w[i] = (rng.NextSingle() * 2 - 1) * .15f;
        for (int i = OutputWeights; i < OutputBias; i++) w[i] = (rng.NextSingle() * 2 - 1) * .15f;
        if (!sequence) return new(id, mode, 0, TrainingKind.Initial, w, cadence, reaction, rules);
        // Start with identical shared weights. Only the extra inputs and two new heads differ.
        var extended = new float[SequencePolicy.WeightCount];
        for (int i = 0; i < Hidden; i++)
        {
            w.AsSpan(i * Inputs, Inputs).CopyTo(extended.AsSpan(i * SequencePolicy.Inputs));
            for (int j = Inputs; j < SequencePolicy.Inputs; j++)
                extended[i * SequencePolicy.Inputs + j] = (rng.NextSingle() * 2 - 1) * .15f;
        }
        w.AsSpan(OutputWeights, Hidden * Outputs).CopyTo(extended.AsSpan(SequencePolicy.OutputWeights));
        return ModelPackage.CreateSequence(id, mode, 0, TrainingKind.Initial, extended, cadence, reaction, rules);
    }

    public static ModelPackage SpacingInitial(string id, string mode, RulesFingerprint rules, int seed = 901)
    {
        // Zero the extra columns. All shared weights are exactly the M3 initialization.
        var old = Initial(id, mode, rules, 0, 0, true, seed).Weights;
        var w = new float[SpacingPolicy.WeightCount];
        for (int i = 0; i < Hidden; i++)
            old.Slice(i * SequencePolicy.Inputs, SequencePolicy.Inputs).CopyTo(w.AsSpan(i * SpacingPolicy.Inputs));
        old[SequencePolicy.HiddenBias..].CopyTo(w.AsSpan(SpacingPolicy.HiddenBias));
        return ModelPackage.CreateSpacing(id, mode, 0, TrainingKind.Initial, w, 0, 0, rules);
    }

    private ModelPackage SpacingSnapshot(float[] weights) => ModelPackage.CreateSpacing(
        _parent.FighterId, _parent.Mode, _parent.Generation + 1, TrainingKind.Clone, weights,
        _parent.Cadence, _parent.Reaction, _parent.Rules!);

    public static ModelPackage TimingInitial(string id, string mode, RulesFingerprint rules, int seed = 901)
    {
        var old = SpacingInitial(id, mode, rules, seed).Weights;
        var w = new float[TimingPolicy.WeightCount];
        for (int i = 0; i < Hidden; i++)
            old.Slice(i * SpacingPolicy.Inputs, SpacingPolicy.Inputs).CopyTo(w.AsSpan(i * TimingPolicy.Inputs));
        old[SpacingPolicy.HiddenBias..].CopyTo(w.AsSpan(TimingPolicy.HiddenBias));
        return ModelPackage.CreateTiming(id, mode, 0, TrainingKind.Initial, w, 0, 0, rules);
    }

    public static ModelPackage FollowInitial(string id, string mode, RulesFingerprint rules, int seed)
    {
        var old = TimingInitial(id, mode, rules, seed).Weights;
        var w = new float[FollowPolicy.WeightCount];
        for (int i = 0; i < Hidden; i++)
            old.Slice(i * TimingPolicy.Inputs, TimingPolicy.Inputs).CopyTo(w.AsSpan(i * FollowPolicy.Inputs));
        old[TimingPolicy.HiddenBias..].CopyTo(w.AsSpan(FollowPolicy.HiddenBias));
        return ModelPackage.CreateFollow(id, mode, 0, TrainingKind.Initial, w, rules);
    }

    private ModelPackage FollowSnapshot(float[] weights, TrainingKind kind) => ModelPackage.CreateFollow(
        _parent.FighterId, _parent.Mode, _parent.Generation + 1, kind, weights, _parent.Rules!);

    private ModelPackage TimingSnapshot(float[] weights, TrainingKind kind) => ModelPackage.CreateTiming(
        _parent.FighterId, _parent.Mode, _parent.Generation + 1, kind, weights,
        _parent.Cadence, _parent.Reaction, _parent.Rules!);

    private void ConditionalForward(float[] view, Span<float> hidden, Span<float> p, bool sample)
    {
        if (_parent.IsFollow) FollowPolicy.Forward(_w, view, hidden, p, sample);
        else if (_parent.IsTiming) TimingPolicy.Forward(_w, view.AsSpan(0, TimingPolicy.Inputs), hidden, p, sample);
        else if (_parent.IsSpacing) SpacingPolicy.Forward(_w, view.AsSpan(0, SpacingPolicy.Inputs), hidden, p, sample);
        else SequencePolicy.Forward(_w, view.AsSpan(0, SequencePolicy.Inputs), hidden, p, sample);
    }

    public ModelPackage Snapshot(TrainingKind kind) => _parent.IsFollow ? FollowSnapshot(_w, kind)
        : _parent.IsTiming ? TimingSnapshot(_w, kind)
        : _parent.IsSpacing ? SpacingSnapshot(_w) : _parent.IsSequence
        ? ModelPackage.CreateSequence(_parent.FighterId, _parent.Mode, _parent.Generation + 1, kind,
            _w, _parent.Cadence, _parent.Reaction, _parent.Rules!)
        : new(_parent.FighterId, _parent.Mode, _parent.Generation + 1, kind, _w,
            _parent.Cadence, _parent.Reaction, _parent.Rules!);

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
        int positives = 0, presses = 0, durations = 0, first = 0;
        var support = new int[3];
        var holds = new int[3];
        Span<float> h = stackalloc float[Hidden], p = stackalloc float[_outputs];
        foreach (var row in data)
        {
            int hold = 2;
            if (Conditional)
            {
                ConditionalForward(row.View, h, p, true);
                SequencePolicy.Joint(p);
                hold = SequencePolicy.Frames(Max(p[SequencePolicy.Duration..]));
            }
            else Forward(_w, row.View.AsSpan(0, Inputs), h, p, _factorized);
            int a = _factorized ? Max(p[..10]) * 16 + Max(p[10..26]) : Max(p[..Outputs]);
            if (Attack(row.Action) && Attack(a)) positives++;
            if (SequencePolicy.PrimitivePress(row.Action))
            {
                presses++;
                int bucket = SequencePolicy.Bucket(row.Hold);
                support[bucket]++;
                if (row.Action == a && hold == row.Hold) { durations++; holds[bucket]++; }
            }
            // Compare the button transitions and full physical chord at equal offsets.
            // A two-hit plan contributes two edges, a held button only one.
            var target = SequencePolicy.Execute(row.Action, row.View[6] > 0, 6, row.Hold);
            InputBits[] guess = a < Outputs ? SequencePolicy.Execute(a, row.View[6] > 0, 6, hold) : [];
            if (guess.Length > 0 && guess[0] == target[0]) first++;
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
            (double)correct / Math.Max(1, edges), (double)correct / Math.Max(1, predicted), motions, matched, recall,
            rising, proposed, equal, counts, positives, predicted, presses, durations, support, holds, first);

        static int Max(ReadOnlySpan<float> p)
        {
            int best = 0;
            for (int i = 1; i < p.Length; i++) if (p[i] > p[best]) best = i;
            return best;
        }
    }

    public void Fit(PolicyDecision[] data, PolicyDecision[] valid, int epochs, int weight,
        IReadOnlyDictionary<PolicyDecision, float>? advantages = null, int batchSize = 128, int shuffleSeed = 465)
    {
        var shuffled = data.ToArray();
        var rng = new Random(shuffleSeed);
        double best = -1;
        float[] selected = [];
        for (int epoch = 0; epoch < epochs; epoch++)
        {
            rng.Shuffle(shuffled);
            for (int i = 0; i < shuffled.Length; i += batchSize)
            {
                int count = Math.Min(batchSize, shuffled.Length - i);
                foreach (var d in shuffled.AsSpan(i, count))
                {
                    float scale = Attack(d.Action) ? weight : 1;
                    if (Conditional)
                    {
                        if (_parent.EvaluationOnly)
                        {
                            // Fit decisions at the boundary between walking, releasing and checking
                            // the opponent. Do not give one action higher odds than its alternatives.
                            var x = d.View;
                            if (x[12] + x[13] + x[14] + x[15] + x[16] == 0 &&
                                (x[1] * 320 <= 110 || x[29] > 0 || x[112] >= .2f)) scale *= 1.5f;
                        }
                        else if (d.Action < 144 && (PolicyActions.Decode(d.Action / 16, 0) & InputBits.Up) != 0) scale *= 2;
                        if (advantages != null && epoch >= epochs / 2) scale *= advantages[d];
                    }
                    Accumulate(d, scale, false);
                }
                Update(count, .004f);
            }
            // A second clone from the same trajectory. No extra visits or selection on rollout results.
            if (Conditional && (advantages == null || _parent.IsTiming || _parent.IsFollow) && epoch >= 2 * epochs / 3)
            {
                _mean ??= new float[_w.Length];
                AveragedEpochs++;
                for (int i = 0; i < _w.Length; i++) _mean[i] += (_w[i] - _mean[i]) / AveragedEpochs;
            }
            var s = Score(valid);
            double metric = s.MacroRecall + 2 * s.EdgeRecall * s.EdgePrecision / Math.Max(.001, s.EdgeRecall + s.EdgePrecision);
            if (Conditional)
                metric = s.MacroRecall + 2d * s.MatchedEdges / Math.Max(1, s.RisingEdges + s.PredictedEdges)
                    + .2 * s.ExactWithDuration / Math.Max(1, s.PrimitivePresses);
            if (advantages != null && epoch < epochs / 2) continue;
            if (metric > best) { best = metric; selected = _w.ToArray(); SelectedEpoch = epoch + 1; }
        }
        selected.CopyTo(_w, 0);
    }

    // Full-episode Monte Carlo returns. The optional clipped surrogate reuses exactly the same
    // on-policy actions for three epochs. No discount for losing later, reward for meter or action count.
    public void Improve(Round[] batch, bool clipped)
    {
        if (Conditional) throw new ArgumentException("Use sequence or spacing for offline training.");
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
        Span<float> h = stackalloc float[Hidden], p = stackalloc float[_outputs], delta = stackalloc float[Hidden];
        if (Conditional)
        {
            ConditionalForward(row.View, h, p, false);
            bool press = Attack(row.Action);
            // Cross-entropy of the chosen branch only. Balance plan identity without
            // rewarding false positives in the binary attack classifier.
            for (int i = 0; i < Outputs; i++)
                if (Attack(i) != press) p[i] = 0;
            p[SequencePolicy.Edge + (press ? 1 : 0)]--;
            if (SequencePolicy.PrimitivePress(row.Action))
                p[SequencePolicy.Duration + SequencePolicy.Bucket(row.Hold)]--;
            else p[SequencePolicy.Duration..].Clear();
        }
        else Forward(_w, row.View.AsSpan(0, Inputs), h, p, _factorized);
        if (clipped)
        {
            float ratio = p[row.Action] / Math.Max(1e-12f, row.Probability);
            if (factor > 0 && ratio > 1.2f || factor < 0 && ratio < .8f) return;
            factor *= ratio;
        }
        if (_factorized) { p[row.Action / 16]--; p[10 + row.Action % 16]--; }
        else p[row.Action]--;
        delta.Clear();
        for (int i = 0; i < (_factorized ? 26 : _outputs); i++)
        {
            float error = factor * p[i];
            if (Conditional && i < Outputs && Attack(row.Action)) error *= 2;
            _grad[_outputBias + i] += error;
            int start = _outputWeights + i * Hidden;
            for (int j = 0; j < Hidden; j++)
            {
                _grad[start + j] += error * h[j];
                delta[j] += _w[start + j] * error;
            }
        }
        for (int i = 0; i < Hidden; i++)
        {
            float error = delta[i] * (1 - h[i] * h[i]);
            _grad[_hiddenBias + i] += error;
            for (int j = 0; j < (_history ? _inputs : Vision.Size); j++)
                _grad[i * _inputs + j] += error * row.View[j];
        }
    }

    private void Update(int count, float rate)
    {
        if (count == 0) throw new InvalidOperationException("No decision samples.");
        Updates++;
        float a = 1 - MathF.Pow(.9f, Updates), b = 1 - MathF.Pow(.999f, Updates);
        for (int i = 0; i < _w.Length; i++)
        {
            float g = _grad[i] / count;
            _m[i] = .9f * _m[i] + .1f * g;
            _v[i] = .999f * _v[i] + .001f * g * g;
            _w[i] -= rate * (_m[i] / a) / (MathF.Sqrt(_v[i] / b) + 1e-8f);
            _grad[i] = 0;
        }
    }
}
