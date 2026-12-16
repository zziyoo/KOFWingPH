using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Training;

/// <summary>
/// Drives the practice dummy with the formal R14 AI policy through ordinary inputs.
/// Two-phase Prepare/Commit keeps the policy snapshot deterministic when a simulation
/// transaction is retried or discarded.
/// </summary>
public sealed class TrainingDummyAiDriver
{
    private readonly AiController _controller;
    private readonly string _fighterId;
    private readonly int _player;
    private AiPolicyState _state;
    private AiPolicyState? _candidate;
    private int _pendingFrame = -1;
    private InputBits _pendingBits;

    public TrainingDummyAiDriver(AiDifficulty difficulty, AiTactic tactic, int player,
        int startFrame, string fighterId, uint seed = 0x5EED1234u)
    {
        if (!Enum.IsDefined(difficulty)) throw new ArgumentOutOfRangeException(nameof(difficulty));
        if (!Enum.IsDefined(tactic)) throw new ArgumentOutOfRangeException(nameof(tactic));
        if (startFrame < 0) throw new ArgumentOutOfRangeException(nameof(startFrame));
        if (string.IsNullOrWhiteSpace(fighterId)) throw new ArgumentException("Fighter id required.", nameof(fighterId));
        if (player is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(player));
        _controller = new AiController(AiDifficultyProfile.For(difficulty), tactic);
        _fighterId = fighterId;
        _player = player;
        _state = new AiPolicyState(startFrame, seed, fighterId);
    }

    public string Action => _state.Action;
    public string? TargetMove => _state.TargetMove;
    public int NextFrame => _state.NextFrame;

    public InputBits Prepare(BattleState state, FightRoster roster)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(roster);
        if (state.Frame == _pendingFrame) return _pendingBits;
        if (_state.NextFrame != state.Frame || !string.Equals(_fighterId, roster.Fighter(_player).FighterId, StringComparison.Ordinal))
            throw new InvalidOperationException("Dummy AI snapshot does not match the current frame/fighter.");
        AiDecision decision = _controller.Decide(new AiObservation(state, roster, _player, "Training"), _state);
        _candidate = decision.State;
        _pendingFrame = state.Frame;
        _pendingBits = decision.Bits;
        return _pendingBits;
    }

    public void Commit()
    {
        if (_candidate is null)
            throw new InvalidOperationException("No prepared dummy AI frame.");
        _state = _candidate;
        _candidate = null;
        _pendingFrame = -1;
    }

    public void DiscardPrepared()
    {
        _candidate = null;
        _pendingFrame = -1;
    }
}
