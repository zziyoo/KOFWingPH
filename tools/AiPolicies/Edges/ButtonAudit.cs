using NewKOF.BattleCore.Input;

namespace NewKOF.AiPolicies;

/// <summary>One seat's committed inputs. Frame zero starts a fresh trajectory within the same totals.</summary>
internal sealed class ButtonAudit
{
    private long _nextFrame;
    private InputBits _previous;
    private int? _lastRise;
    private long _frames, _attackFrames, _risingFrames, _shortGapFrames, _multiButtonFrames;
    private long _lp, _hp, _lk, _hk;

    public static InputBits Rising(InputBits previous, InputBits current) =>
        current & ~previous & DirectionResolver.AttackButtons;

    public void Add(int frame, InputBits bits)
    {
        if (frame != 0 && frame != _nextFrame)
            throw new InvalidDataException("Expected frame zero or the next consecutive frame.");
        // Validate the action before changing history, including on a rejected frame zero.
        _ = Features.Orient(bits, facing: 1);
        if (frame == 0)
        {
            _previous = InputBits.None;
            _lastRise = null;
        }

        InputBits rising = Rising(_previous, bits);
        _previous = bits;
        _nextFrame = (long)frame + 1;
        _frames++;
        int attacks = (int)(bits & DirectionResolver.AttackButtons);
        if (attacks == 0) return;
        _attackFrames++;
        if ((attacks & (attacks - 1)) != 0) _multiButtonFrames++;
        if (rising == InputBits.None) return;

        // A chord is one rising frame. Compare consecutive rising frames across all four buttons.
        _risingFrames++;
        if (_lastRise is int last && frame - last < 6) _shortGapFrames++;
        _lastRise = frame;
        if ((rising & InputBits.LightPunch) != 0) _lp++;
        if ((rising & InputBits.HeavyPunch) != 0) _hp++;
        if ((rising & InputBits.LightKick) != 0) _lk++;
        if ((rising & InputBits.HeavyKick) != 0) _hk++;
    }

    public object Report() => new
    {
        frames = _frames,
        attackFrames = _attackFrames,
        risingFrames = _risingFrames,
        heldFrames = _attackFrames - _risingFrames,
        shortGapFrames = _shortGapFrames,
        multiButtonFrames = _multiButtonFrames,
        risingByButton = new Dictionary<string, long>
        {
            ["LP"] = _lp, ["HP"] = _hp, ["LK"] = _lk, ["HK"] = _hk
        }
    };
}
