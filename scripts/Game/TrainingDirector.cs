using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.Game;

public enum DummyStance
{
    Stand,
    Crouch,
    Jump,
    WalkToward,
    WalkAway,
    Manual,
}

public enum DummyGuard
{
    Never,
    Always,
    AfterFirstHit,
}

/// <summary>
/// Practice dummy policy. It produces ordinary <see cref="InputBits"/> for the second
/// seat; the authoritative simulation sees a normal input source and still performs all
/// command recognition, movement, guarding, hitstun and damage itself.
/// </summary>
public sealed class TrainingDirector
{
    private int _lastHealth = int.MaxValue;
    private bool _hasBeenHit;

    public DummyStance Stance { get; set; } = DummyStance.Stand;
    public DummyGuard Guard { get; set; } = DummyGuard.Never;

    public bool HasBeenHit => _hasBeenHit;

    public void Reset()
    {
        _lastHealth = int.MaxValue;
        _hasBeenHit = false;
    }

    public InputBits Build(BattleState state, InputBits manual)
    {
        FighterState dummy = state.Fighter(1);
        if (_lastHealth == int.MaxValue)
            _lastHealth = dummy.Health;
        else if (dummy.Health < _lastHealth)
            _hasBeenHit = true;
        _lastHealth = dummy.Health;

        if (Stance == DummyStance.Manual)
            return manual;

        InputBits bits = InputBits.None;
        bool guard = Guard == DummyGuard.Always || Guard == DummyGuard.AfterFirstHit && _hasBeenHit;
        bool grounded = dummy.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching or
            FighterLogicState.Blockstun;
        if (!grounded)
            return bits;

        InputBits forward = dummy.Facing == Facing.Right ? InputBits.Right : InputBits.Left;
        InputBits back = dummy.Facing == Facing.Right ? InputBits.Left : InputBits.Right;

        if (guard)
        {
            bits |= back;
            if (Stance == DummyStance.Crouch)
                bits |= InputBits.Down;
            return bits;
        }

        switch (Stance)
        {
            case DummyStance.Crouch:
                bits |= InputBits.Down;
                break;
            case DummyStance.Jump:
                // Pulse the jump edge instead of holding Up forever.
                if (state.Frame % 36 < 3)
                    bits |= InputBits.Up;
                break;
            case DummyStance.WalkToward:
                bits |= forward;
                break;
            case DummyStance.WalkAway:
                bits |= back;
                break;
        }
        return bits;
    }

    public static string StanceName(DummyStance stance) => stance switch
    {
        DummyStance.Stand => L10n.T("stance.stand"),
        DummyStance.Crouch => L10n.T("stance.crouch"),
        DummyStance.Jump => L10n.T("stance.jump"),
        DummyStance.WalkToward => L10n.T("stance.walkToward"),
        DummyStance.WalkAway => L10n.T("stance.walkAway"),
        _ => L10n.T("stance.manual"),
    };

    public static string GuardName(DummyGuard guard) => guard switch
    {
        DummyGuard.AfterFirstHit => L10n.T("guard.afterFirstHit"),
        DummyGuard.Always => L10n.T("guard.always"),
        _ => L10n.T("guard.never"),
    };
}

/// <summary>Two-phase input source that replaces only the dummy seat after sampling.</summary>
public sealed class TrainingInputSource : IInputSource
{
    private readonly InputBuffer _base;
    private readonly TrainingDirector _director;
    private readonly Func<BattleState?> _state;
    private readonly List<FrameInput> _history = new();
    private FrameInput _baseInput;
    private FrameInput _effective;

    public TrainingInputSource(InputBuffer baseBuffer, TrainingDirector director,
        Func<BattleState?> state)
    {
        _base = baseBuffer;
        _director = director;
        _state = state;
    }

    public FrameInput LastEffective => _effective;
    public IReadOnlyList<FrameInput> History => _history;

    public FrameInput Prepare(int frame)
    {
        _baseInput = _base.Prepare(frame);
        BattleState? state = _state();
        InputBits dummy = state is null
            ? _baseInput.Player2
            : _director.Build(state, _baseInput.Player2);
        _effective = new FrameInput(frame, _baseInput.Player1, dummy);
        return _effective;
    }

    public void Commit(FrameInput input)
    {
        if (input != _effective)
            throw new InvalidOperationException("Committed training input does not match the prepared frame.");
        _base.Commit(_baseInput);
        _history.Add(input);
        if (_history.Count > 240)
            _history.RemoveRange(0, _history.Count - 240);
    }
}
