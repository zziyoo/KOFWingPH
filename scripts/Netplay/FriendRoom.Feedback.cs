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

    private void BeginFeedback()
    {
        if (_out == null || !_args.Contains("--net-trace")) return;
        if (_feedbackFile == null)
        {
            _feedbackFile = new StreamWriter(Path.Combine(_out, "feedback.csv"));
            _feedbackFile.WriteLine("round,sample,target,bits,pressed,kind,drawFrame,clip,move,speculative,sampleToDrawMs,sampleToPostDrawMs,sampleToConfirmMs,eventToSampleMs,eventToPostDrawMs,corrected");
        }
        FlushFeedbackRound();
        _feedbackTrace = new InputFeedbackTrace(_round, Seat, _session.CurrentState);
        _session.Confirmed += ConfirmFeedback;
    }

    private void HandleRoomInput(InputEvent input)
    {
        if (_feedbackTrace == null || Demo)
        {
            _keys?.Handle(input);
            return;
        }
        double now = Now * 1000;
        InputBits before = _input.HeldBy(0);
        if (_keys?.Handle(input) == true) _feedbackTrace.Input(_input.HeldBy(0) & ~before, now);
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
                $"{trace.Round},{e.Sample},{e.Target},{(ushort)e.Bits},{(ushort)e.Pressed},{e.Kind},{e.DrawFrame},{Csv(e.Clip)},{Csv(e.Shown.Move)},{Flag(e.Speculative)},{e.Draw:F3},{e.Post:F3},{e.Confirm:F3},{e.EventToSample:F3},{e.EventToPost:F3},{Flag(e.Corrected)}"));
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
