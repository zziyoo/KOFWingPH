using Godot;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Netplay;

namespace NewKOF.Netplay;

public sealed partial class FriendRoom
{
    private InputFeedbackTrace? _feedbackTrace;
    private StreamWriter? _feedbackFile;
    private readonly List<InputFeedbackTrace.Edge> _feedbackEdges = [];
    private int _predictedKo, _revokedKo;
    private bool _keyProbe, _pushingKey;
    private int _probeFrame;
    private InputBits _probeBits;
    private static readonly (InputBits Bit, Key Code)[] ProbeKeys =
    [
        (InputBits.Up, Key.W), (InputBits.Down, Key.S), (InputBits.Left, Key.A), (InputBits.Right, Key.D),
        (InputBits.LightPunch, Key.J), (InputBits.HeavyPunch, Key.K),
        (InputBits.LightKick, Key.U), (InputBits.HeavyKick, Key.I)
    ];

    private void BeginFeedback()
    {
        _keyProbe = _args.Contains("--net-key-probe");
        if (_keyProbe && (!Demo || _out == null || !_args.Contains("--net-trace") || _ip.Text.Trim() != "127.0.0.1"))
            throw new ArgumentException("Key probe requires loopback, --net-auto, --net-proof and --net-trace.");
        _probeFrame = -1;
        _probeBits = InputBits.None;
        if (_out == null || !_args.Contains("--net-trace")) return;
        if (_feedbackFile == null)
        {
            _feedbackFile = new StreamWriter(Path.Combine(_out, "feedback.csv"));
            _feedbackFile.WriteLine("round,sample,target,bits,pressed,kind,drawFrame,clip,move,speculative,sampleToDrawMs,sampleToPostDrawMs,sampleToConfirmMs,eventToSampleMs,eventToPostDrawMs,corrected,source,eventId,eventMs,sampleMs,postMs");
        }
        FlushFeedbackRound();
        _feedbackTrace = new InputFeedbackTrace(_round, Seat, _session.CurrentState,
            Demo && !_keyProbe ? "script" : "unsourced");
        _session.Confirmed += ConfirmFeedback;
    }

    // Synchronous viewport events only, never system-wide keys. One transition
    // per requested change, including a key that arrives during a window stall.
    private void ProbeKeyboard(int frame)
    {
        if (!_keyProbe || frame <= _probeFrame || _session.CurrentState.Round.IsFinished) return;
        _probeFrame = frame;
        var next = TerryDemo.Input(frame + _local.Delay, Seat);
        var changes = next ^ _probeBits;
        _probeBits = next;
        if (changes == InputBits.None) return;
        _pushingKey = true;
        try
        {
            foreach (var (bit, code) in ProbeKeys)
            {
                if ((changes & bit) == 0) continue;
                using var key = new InputEventKey
                {
                    Keycode = code, PhysicalKeycode = code, Pressed = (next & bit) != 0
                };
                GetViewport().PushInput(key, true);
            }
        }
        finally { _pushingKey = false; }
    }

    private void ValidateProbeBits(int frame, InputBits bits)
    {
        if (_keyProbe && (frame != _probeFrame || bits != _probeBits))
            throw new InvalidDataException($"Key probe mismatch R{_round} F{frame}: expected {_probeBits}, got {bits}. Check P1 keyboard bindings.");
    }

    private void HandleRoomInput(InputEvent input)
    {
        if (_keyProbe && !_pushingKey) return;
        if (_feedbackTrace == null || (Demo && !_keyProbe))
        {
            _keys?.Handle(input);
            return;
        }
        double now = Now * 1000;
        InputBits before = _input.HeldBy(0);
        if (_keys?.Handle(input) == true)
            _feedbackTrace.Input(_input.HeldBy(0) & ~before, now, input switch
            {
                InputEventKey => _keyProbe ? "key-probe" : "keyboard",
                InputEventJoypadButton => "pad-button",
                InputEventJoypadMotion => "pad-axis",
                _ => "unsourced"
            });
    }

    private void SampleFeedback(int frame, int target, InputBits bits) =>
        _feedbackTrace?.Sample(frame, target, bits, Now * 1000);

    private void ConfirmFeedback(RollbackConfirmation c) =>
        _feedbackTrace?.Confirm(c.Step.State, Now * 1000);

    private void DrawFeedback() =>
        _feedbackTrace?.Draw(_session.CurrentState, _session.ConfirmedFrame, _scene.NetworkClip(Seat), Now * 1000);

    private void PostDrawFeedback() => _feedbackTrace?.PostDraw(Now * 1000);

    private void FlushFeedbackRound()
    {
        if (_feedbackTrace is not { } trace) return;
        _feedbackEdges.AddRange(trace.Edges);
        _predictedKo += trace.PredictedKo;
        _revokedKo += trace.RevokedKo;
        static int? Flag(bool? value) => value == null ? null : value.Value ? 1 : 0;
        static string Csv(string? text) => text == null ? "" : "\"" + text.Replace("\"", "\"\"") + "\"";
        foreach (var e in trace.Edges)
            _feedbackFile!.WriteLine(FormattableString.Invariant(
                $"{trace.Round},{e.Sample},{e.Target},{(ushort)e.Bits},{(ushort)e.Pressed},{e.Kind},{e.DrawFrame},{Csv(e.Clip)},{Csv(e.Shown.Move)},{Flag(e.Speculative)},{e.Draw:F3},{e.Post:F3},{e.Confirm:F3},{e.EventToSample:F3},{e.EventToPost:F3},{Flag(e.Corrected)},{e.Source},{e.EventId},{e.EventAt:F3},{e.At:F3},{e.At + e.Post:F3}"));
        _feedbackFile!.Flush();
        _feedbackTrace = null;
    }

    private object? FeedbackStats()
    {
        if (_feedbackFile == null) return null;
        FlushFeedbackRound();
        var all = _feedbackEdges;
        object Times(Func<InputFeedbackTrace.Edge, double?> get) =>
            Stats(all.Select(get).OfType<double>().ToList(), time: false);
        return new
        {
            edges = all.Count, unmatched = all.Count(e => e.DrawFrame == null),
            speculative = all.Count(e => e.Speculative == true), corrected = all.Count(e => e.Corrected == true),
            predictedKo = _predictedKo, revokedKo = _revokedKo,
            sampleToDrawMs = Times(e => e.Draw), sampleToPostDrawMs = Times(e => e.Post),
            sampleToConfirmMs = Times(e => e.Confirm), eventToSampleMs = Times(e => e.EventToSample),
            eventToPostDrawMs = Times(e => e.EventToPost)
        };
    }

    private void EndFeedback()
    {
        FlushFeedbackRound();
        _feedbackFile?.Dispose();
        _feedbackFile = null;
    }
}
