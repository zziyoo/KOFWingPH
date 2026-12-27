namespace NewKOF.BattleCore.Adaptive;

/// <summary>FLW6 adds a short, fallible memory of a grounded button check.
/// Enemy poses come only from the existing sight and reaction queues.</summary>
public static class FollowPolicy
{
    public const int Inputs = TimingPolicy.Inputs + 12, Hidden = TimingPolicy.Hidden,
        Outputs = TimingPolicy.Outputs;
    public const int HiddenBias = Inputs * Hidden, OutputWeights = HiddenBias + Hidden;
    public const int OutputBias = OutputWeights + Hidden * Outputs, WeightCount = OutputBias + Outputs;
    public const string ObservationSchema = TimingPolicy.ObservationSchema +
        ";F6:ground-neutral-press-startLE5-no-shot42;age/42;HP;waiting;seenHit;seenBlock;quietDelayPlus12;" +
        "cueRecency12;recentHeavyHitAgeLE30;recentBlock;releasedQuiet;shortRange62";
    public const string ActionSchema = TimingPolicy.ActionSchema;

    public static void Forward(ReadOnlySpan<float> weights, ReadOnlySpan<float> input,
        Span<float> hidden, Span<float> p, bool sample = false)
    {
        if (weights.Length != WeightCount || input.Length != Inputs || hidden.Length != Hidden || p.Length != Outputs)
            throw new ArgumentException("Follow network shape mismatch.");
        SequencePolicy.ForwardHeads(weights, input, hidden, p, sample ? 1.8f : 1);
    }
}

public sealed class FollowMemory(int delay)
{
    private int _age, _hit, _block, _shot, _buttons;
    private bool _heavy, _started, _wasHit, _wasBlocked, _wasMoving;

    // Called every tick, even between decisions. Only accept the already-delayed projection.
    public void Advance(ReadOnlySpan<float> seen)
    {
        if (seen.Length != TemporalPolicy.Inputs) throw new ArgumentException("Expected delayed TML2 view.");
        bool hit = seen[31] > 0, block = seen[32] > 0, moving = seen[13] > 0;
        int buttons = 0;
        for (int i = 0; i < 4; i++) if (seen[62 + i] > 0) buttons |= 1 << i;
        _shot = seen[41] > 0 ? delay + 1 : Math.Max(0, _shot - 1);
        if (_age > 0 && ++_age > 42) _age = 0;
        if ((buttons & ~_buttons) != 0)
        {
            bool neutral = seen[58] + seen[59] + seen[60] + seen[61] == 0;
            _age = neutral && !_wasMoving && buttons is 1 or 2 or 4 or 8 ? 1 : 0;
            _started = false;
            _heavy = buttons == 2;
            _hit = _block = 0;
        }
        if (_shot != 0 || seen[12] + seen[14] + seen[15] + seen[16] > 0) _age = 0;
        // Ordinary recognition can show the move several ticks after button down.
        // Forget a failed press. Never ask the engine whether a key was buffered.
        if (_age > 0 && !_started)
        {
            if (_age > 5) _age = 0;
            else if (moving && !_wasMoving) _started = true;
        }
        // The first possible opponent image after the press is delay+1.
        // A pose already in progress when the press was made is not a confirmation.
        if (_started && _age > delay && _hit + _block == 0)
        {
            if (block && !_wasBlocked) _block = _age;
            else if (hit && !_wasHit) _hit = _age;
        }
        (_wasHit, _wasBlocked, _wasMoving, _buttons) = (hit, block, moving, buttons);
    }

    public float[] Extend(ReadOnlySpan<float> timing)
    {
        if (timing.Length != TimingPolicy.Inputs) throw new ArgumentException("Expected TIM5 view.");
        var x = new float[FollowPolicy.Inputs];
        timing.CopyTo(x);
        x[143] = x[123] > 0 && x[1] * 320 <= 62 ? 1 : 0;
        if (_age == 0 || !_started) return x;
        int cue = _hit + _block;
        bool quiet = cue == 0 && _age >= delay + 12;
        x[132] = 1;
        x[133] = _age / 42f;
        x[134] = _heavy ? 1 : 0;
        x[135] = cue == 0 && !quiet ? 1 : 0;
        x[136] = _hit > 0 ? 1 : 0;
        x[137] = _block > 0 ? 1 : 0;
        x[138] = quiet ? 1 : 0; // Absence of a visible reaction is never proof of a whiff.
        x[139] = cue == 0 ? 0 : Math.Max(0, 1 - (_age - cue) / 12f);
        x[140] = _heavy && _hit > 0 && x[139] > 0 && _age <= 30 ? 1 : 0;
        x[141] = _block > 0 && x[139] > 0 ? 1 : 0;
        x[142] = quiet && x[120] > 0 ? 1 : 0;
        return x;
    }
}
