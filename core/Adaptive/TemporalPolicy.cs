using System.Numerics;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>One joint distribution over controller chords and bounded sequences of those chords.</summary>
public static class TemporalPolicy
{
    public const int Inputs = Vision.Size + 24, Hidden = 48, Outputs = DrillTeacher.ActionCount;
    public const int HiddenBias = Inputs * Hidden, OutputWeights = HiddenBias + Hidden;
    public const int OutputBias = OutputWeights + Hidden * Outputs, WeightCount = OutputBias + Outputs;
    public const string ObservationSchema = Vision.Schema +
        ";T2:self-now;enemy=profile-observation+reaction;relative-to-current-self;range-error;" +
        "lags6,12:dx,selfMove,hit,guard,enemyAir,move,hit,guard,projectile,previousDown,forward,buttons";
    public const string ActionSchema = "T2:joint:dir*16+buttons,144+facing-sequences;hold2-release;profile-clock-v1;" +
        "236A,236C,214A,214C,623A,623C,5A3C,5A5B,5C214A,66,236236A";

    public static void Forward(ReadOnlySpan<float> weights, ReadOnlySpan<float> input,
        Span<float> hidden, Span<float> probabilities, bool factorizedControl = false)
    {
        if (weights.Length != WeightCount || input.Length != Inputs || hidden.Length != Hidden ||
            probabilities.Length != Outputs) throw new ArgumentException("Temporal network shape mismatch.");
        for (int i = 0; i < Hidden; i++)
            hidden[i] = MathF.Tanh(weights[HiddenBias + i] + Dot(input, weights[(i * Inputs)..]));
        int logits = factorizedControl ? 26 : Outputs;
        for (int i = 0; i < logits; i++)
        {
            probabilities[i] = weights[OutputBias + i] + Dot(hidden, weights[(OutputWeights + i * Hidden)..]);
        }
        if (factorizedControl)
        {
            Normalize(probabilities[..10]);
            Normalize(probabilities[10..26]);
            probabilities[26..].Clear();
        }
        else Normalize(probabilities);
    }

    internal static void Normalize(Span<float> p)
    {
        float peak = float.NegativeInfinity, sum = 0;
        foreach (float v in p) peak = Math.Max(peak, v);
        for (int i = 0; i < p.Length; i++) sum += p[i] = MathF.Exp(p[i] - peak);
        for (int i = 0; i < p.Length; i++) p[i] /= sum;
    }

    internal static float Dot(ReadOnlySpan<float> x, ReadOnlySpan<float> y)
    {
        int i = 0;
        var v = Vector<float>.Zero;
        for (; i <= x.Length - Vector<float>.Count; i += Vector<float>.Count)
            v += new Vector<float>(x[i..]) * new Vector<float>(y[i..]);
        float sum = Vector.Sum(v);
        for (; i < x.Length; i++) sum += x[i] * y[i];
        return sum;
    }

    public static int Encode(InputBits keys)
    {
        if (!PolicyActions.TryEncode(keys, out int dir, out int buttons))
            throw new ArgumentOutOfRangeException(nameof(keys));
        return dir * 16 + buttons;
    }

    public static InputBits[] Execute(int action, bool facingRight, int interval)
    {
        if ((uint)action >= Outputs || interval is < 1 or > 32) throw new ArgumentOutOfRangeException();
        if (action >= 144)
        {
            var sequence = DrillTeacher.Sequence(action, facingRight);
            if (sequence.Length < interval) Array.Resize(ref sequence, interval);
            return sequence;
        }
        var bits = PolicyActions.Decode(action / 16, action % 16);
        bool attack = action % 16 != 0;
        var plan = new InputBits[attack ? Math.Max(3, interval) : interval];
        Array.Fill(plan, bits);
        if (attack) plan.AsSpan(2).Fill(bits & (InputBits)15);
        return plan;
    }
}

/// <summary>Only the enemy snapshot goes through the two latency queues. No current range or projectile leak.</summary>
public sealed class TemporalMemory
{
    private readonly Queue<float[]> _sight = new(), _reaction = new();
    private readonly float[][] _history = new float[12][];
    private int _cursor;
    public int ObservationDelay { get; }
    public int ReactionDelay { get; }
    public TemporalMemory(AiDifficultyProfile profile, int reaction = 0)
    {
        ObservationDelay = profile.ObservationDelayFrames;
        ReactionDelay = reaction == 0 ? profile.ReactionDelayFrames : Math.Max(profile.ReactionDelayFrames, reaction);
    }

    public float[]? Observe(float[] now)
    {
        if (now.Length != Vision.Size) throw new ArgumentException(nameof(now));
        _sight.Enqueue(now);
        if (_sight.Count <= ObservationDelay) return null;
        _reaction.Enqueue(_sight.Dequeue());
        if (_reaction.Count <= ReactionDelay) return null;
        var old = _reaction.Dequeue();
        var seen = new float[TemporalPolicy.Inputs];
        now.CopyTo(seen, 0);
        old.AsSpan(21, 20).CopyTo(seen.AsSpan(21)); // enemy and hostile projectile
        old.AsSpan(50, 8).CopyTo(seen.AsSpan(50));  // visible move only
        seen[0] = Math.Clamp(2 * (old[21] - now[4]), -1, 1);
        seen[1] = MathF.Abs(seen[0]);
        if (old[38] > 0) seen[39] = Math.Clamp(old[39] + 2 * (old[4] - now[4]), -1, 1);
        CopyLag(_history[(_cursor + 6) % 12], seen.AsSpan(Vision.Size));
        CopyLag(_history[_cursor], seen.AsSpan(Vision.Size + 12));
        _history[_cursor] = seen;
        _cursor = (_cursor + 1) % 12;
        return seen;
    }

    private static void CopyLag(float[]? v, Span<float> dest)
    {
        if (v == null) return;
        dest[0] = v[0]; dest[1] = v[13]; dest[2] = v[14]; dest[3] = v[15];
        dest[4] = v[29]; dest[5] = v[30]; dest[6] = v[31]; dest[7] = v[32];
        dest[8] = v[38]; dest[9] = v[59]; dest[10] = v[v[6] >= 0 ? 61 : 60];
        dest[11] = v[62] + v[63] + v[64] + v[65] > 0 ? 1 : 0;
    }
}

public sealed record PolicyDecision(float[] View, int Action, float Probability, int Hold = 2);

/// <summary>Shared by live, training and evaluation. Samples only at a decision boundary; finishes the keys in order.</summary>
public sealed class TemporalController
{
    private readonly ModelPackage? _model;
    private readonly int _drill;
    private readonly AiDifficultyProfile _profile;
    private readonly TemporalMemory _memory;
    private readonly SequenceMemory? _sequence;
    private readonly SpacingMemory? _spacing;
    private readonly FollowMemory? _follow;
    private uint _random;
    private InputBits[] _plan = [];
    private int _next;
    public PolicyDecision? Decision { get; private set; }

    public TemporalController(ModelPackage? model, AiDifficulty difficulty, uint seed, int drill = 0)
    {
        _model = model;
        _drill = drill;
        _profile = AiDifficultyProfile.For(difficulty);
        _memory = new TemporalMemory(_profile, model?.Reaction ?? 0);
        if (model?.IsFollow == true || model == null && drill == FollowTeacher.Teacher)
            _follow = new(_memory.ObservationDelay + _memory.ReactionDelay);
        if (_follow != null || model is { IsSpacing: true } or { IsTiming: true } || model == null && drill >= SpacingTeacher.Teacher)
            _spacing = new();
        if (_spacing != null || model?.IsSequence == true || model == null && drill >= 6) _sequence = new();
        _random = seed;
    }

    private int Roll(int count) => (int)((_random = AiRandom.Next(_random)) % count);

    public InputBits Tick(float[] view)
    {
        Decision = null;
        var seen = _memory.Observe(view);
        _sequence?.Advance(view);
        if (seen == null) return InputBits.None;
        _spacing?.Advance(seen);
        _follow?.Advance(seen);
        if (_next < _plan.Length) return _plan[_next++];

        int cadence = _model is { Cadence: > 0 } ? _model.Cadence : _profile.DecisionIntervalFrames;
        int interval = Math.Max(1, cadence + Roll(3) - 1);
        int error = _profile.MistakeChance / 15;
        float offset = (Roll(error * 2 + 1) - error) / 320f;
        seen[0] = Math.Clamp(seen[0] + offset, -1, 1);
        seen[1] = MathF.Abs(seen[0]);
        seen[21] = Math.Clamp(seen[21] + offset / 2, -1, 1);

        int action, hold = 2;
        if (Roll(1000) < _profile.MistakeChance)
        {
            // Hesitate or misjudge spacing. Do not attribute an injected mistake to the policy gradient.
            action = TemporalPolicy.Encode(Roll(4) switch { 0 => InputBits.Left, 1 => InputBits.Right, _ => InputBits.None });
        }
        else
        {
            float probability = 1;
            if (_sequence != null)
            {
                seen = _sequence.Extend(seen);
                if (_spacing != null) seen = _spacing.Extend(seen);
                if (_follow != null || _model?.IsTiming == true || _model == null && _drill == TimingTeacher.Teacher)
                    seen = TimingPolicy.Extend(seen);
                if (_follow != null) seen = _follow.Extend(seen);
                if (_model == null)
                    action = _drill switch
                    {
                        TimingTeacher.Teacher => TimingTeacher.Decide(seen, ref _random, out hold),
                        FollowTeacher.Teacher => FollowTeacher.Decide(seen, ref _random, out hold),
                        HoldoutTeacher.GuardBreakout or HoldoutTeacher.FeintJump or
                            HoldoutTeacher.LowReversal or HoldoutTeacher.StaggerJump =>
                            HoldoutTeacher.Decide(seen, _drill, ref _random, out hold),
                        >= SpacingTeacher.Teacher => SpacingTeacher.Decide(seen, _drill, ref _random, out hold),
                        _ => PracticeTeacher.Decide(seen, _drill, ref _random, out hold)
                    };
                else
                {
                    Span<float> p = stackalloc float[SequencePolicy.Outputs];
                    Span<float> hidden = stackalloc float[SequencePolicy.Hidden];
                    if (_model.IsFollow) FollowPolicy.Forward(_model.Weights, seen, hidden, p, true);
                    else if (_model.IsTiming) TimingPolicy.Forward(_model.Weights, seen, hidden, p, true);
                    else if (_model.IsSpacing) SpacingPolicy.Forward(_model.Weights, seen, hidden, p, true);
                    else SequencePolicy.Forward(_model.Weights, seen, hidden, p, true);
                    SequencePolicy.Joint(p);
                    action = SequencePolicy.Sample(p[..SequencePolicy.Edge], ref _random);
                    probability = p[action];
                    if (SequencePolicy.PrimitivePress(action))
                    {
                        int bucket = SequencePolicy.Sample(p[SequencePolicy.Duration..], ref _random);
                        hold = SequencePolicy.Frames(bucket);
                        probability *= p[SequencePolicy.Duration + bucket];
                    }
                }
            }
            else if (_model == null) action = DrillTeacher.Decide(seen, _drill, ref _random);
            else if (_model.IsLegacy)
                action = TemporalPolicy.Encode(PolicyActions.Sample(_model, seen.AsSpan(0, Vision.Size), ref _random));
            else
            {
                Span<float> p = stackalloc float[TemporalPolicy.Outputs];
                TemporalPolicy.Forward(_model.Weights, seen, stackalloc float[TemporalPolicy.Hidden], p);
                double draw = (_random = AiRandom.Next(_random)) / 4294967296d;
                action = 0;
                while (action + 1 < p.Length && (draw -= p[action]) >= 0) action++;
                probability = p[action];
            }
            Decision = new PolicyDecision(seen, action, probability, hold);
        }
        _plan = SequencePolicy.Execute(action, seen[6] >= 0, interval, hold);
        _next = 1;
        return _plan[0];
    }
}
