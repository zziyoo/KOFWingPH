using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>Per-round adapter over the live input pipeline. No weights are reloaded mid-round.</summary>
public sealed class AdaptiveSource : IInputSource
{
    private readonly Func<BattleState> _state;
    private readonly IInputSource _original;
    private readonly ModelPackage?[] _models;
    private readonly LocalRecorder? _recorder;
    private readonly string? _rival;
    private readonly TemporalController?[] _controllers = new TemporalController?[2];
    private readonly ReactionWindow[] _legacy = [new(), new()];
    private readonly uint[] _random;
    private readonly Queue<BattleState> _history = new();
    private readonly float[][] _views = new float[2][];
    private FrameInput? _prepared, _last;
    private FrameInput _human;
    private BattleState? _before;

    public AdaptiveSource(Func<BattleState> state, FightRoster roster, IInputSource original,
        ModelPackage? p1, ModelPackage? p2, LocalRecorder? recorder, uint seed = 12345,
        AiDifficulty difficulty = AiDifficulty.Normal)
    {
        _state = state;
        _original = original;
        _models = [p1, p2];
        _random = [seed, seed ^ 0xA511E9B3u];
        for (int i = 0; i < 2; i++)
            if (_models[i] is { } m && m.FighterId != roster.Fighter(i).FighterId)
                throw new ArgumentException("Incompatible model seat.");
            else if (_models[i] is { IsLegacy: false } policy)
                _controllers[i] = new TemporalController(policy, difficulty, AiRandom.DeriveSeed(seed, i, 0, 0));
        if (recorder != null)
        {
            if (_models[recorder.Seat] != null || recorder.FighterId != roster.Fighter(recorder.Seat).FighterId)
                throw new ArgumentException("Recording requires a compatible human seat.");
            _rival = roster.Fighter(1 - recorder.Seat).FighterId;
        }
        _recorder = recorder;
    }

    public FrameInput Prepare(int frame)
    {
        if (_prepared is { } ready)
            return ready.Frame == frame ? ready : throw new InvalidOperationException("Pending frame.");
        _before = _state();
        if (_before.Frame != frame || (_last is { } prev && prev.Frame + 1 != frame))
            throw new InvalidOperationException("Frame out of order.");
        _human = _original.Prepare(frame);
        InputBits PrepareSeat(int seat)
        {
            if (_models[seat] == null && _recorder?.Seat != seat) return _human.ForPlayer(seat);
            _views[seat] = Vision.Read(_before, seat, _last?.ForPlayer(seat) ?? InputBits.None,
                _history.Count == 4 ? _history.Peek() : null);
            // Prepared input is cached through retries. No further tick can occur before Commit.
            if (_models[seat] is { IsLegacy: true } m1)
                return _legacy[seat].Seen is { } seen
                    ? Vision.Mirror(PolicyActions.Sample(m1, seen, ref _random[seat]), seat)
                    : InputBits.None;
            return _controllers[seat] is { } controller
                ? Vision.Mirror(controller.Tick(_views[seat]), seat) : _human.ForPlayer(seat);
        }
        return (_prepared = new FrameInput(frame, PrepareSeat(0), PrepareSeat(1))).Value;
    }

    public void Commit(FrameInput input)
    {
        if (_prepared != input) throw new InvalidOperationException("Mismatched committed frame.");
        _original.Commit(_human);
        for (int seat = 0; seat < 2; seat++)
            if (_models[seat]?.IsLegacy == true) _legacy[seat].Commit(_views[seat]);
        if (_history.Count == 4) _history.Dequeue();
        _history.Enqueue(_before!);
        _recorder?.Record(input.Frame, _views[_recorder.Seat], input.ForPlayer(_recorder.Seat), _rival!);
        _last = input;
        _prepared = null;
    }
}
