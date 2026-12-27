using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.Netplay;

// Read-only, one round. No replay callbacks, no gameplay event sinks, no simulation clock changes.
// A match is an observed action of the requested kind, not proof of command recognition.
internal sealed class InputFeedbackTrace(int round, int seat, BattleState initial, string fallback = "unsourced")
{
    private const int SearchFrames = 8;

    internal readonly record struct Pose(FighterLogicState Logic, string? Move, int Start, int Tick,
        long X, long Y, Facing Facing)
    {
        public static Pose From(in FighterState f) => new(f.LogicState, f.MoveId, f.MoveStartedFrame,
            f.MoveElapsedFrames, f.PositionX.RawValue, f.PositionY.RawValue, f.Facing);
    }

    internal readonly record struct Press(int Id, string Source, double At);

    internal sealed class Edge(int sample, int target, InputBits bits, InputBits pressed,
        string kind, double at, Press? received, string source)
    {
        public readonly int Sample = sample, Target = target;
        public readonly InputBits Bits = bits, Pressed = pressed;
        public readonly string Kind = kind;
        public readonly double At = at;
        public readonly string Source = received?.Source ?? source;
        public readonly int? EventId = received?.Id;
        public readonly double? EventAt = received?.At;
        public readonly double? EventToSample = at - received?.At;
        public double? EventToPost => EventToSample + Post;
        public int Until = target + SearchFrames;
        public int? DrawFrame;
        public string? Clip;
        public Pose Shown;
        public bool? Speculative, Corrected;
        public double? Draw, Post, Confirm;
    }

    public readonly int Round = round;
    public readonly List<Edge> Edges = [];
    public int PredictedKo { get; private set; }
    public int RevokedKo { get; private set; }
    private RoundOutroState? _preview;
    private Pose _last = Pose.From(initial.Fighter(seat));
    private InputBits _bits;
    private Edge? _post;
    private readonly Press?[] _press = new Press?[16];
    private int _eventId;

    public void Input(InputBits rising, double ms, string source = "unsourced")
    {
        if (rising == InputBits.None) return;
        var press = new Press(++_eventId, source, ms);
        for (int i = 0; i < _press.Length; i++)
            if (((int)rising & (1 << i)) != 0) _press[i] ??= press;
    }

    public void Sample(int frame, int target, InputBits bits, double ms)
    {
        InputBits pressed = bits & ~_bits;
        if (bits != _bits)
        {
            // Do not attribute a movement after release to an earlier directional tap.
            for (int i = Edges.Count - 1; i >= 0 && target - Edges[i].Target < SearchFrames; i--)
                if (Edges[i].Kind != "attack") Edges[i].Until = Math.Min(target, Edges[i].Until);
            _bits = bits;
        }
        if (pressed != InputBits.None)
        {
            var (kind, mask) = Classify(pressed, bits);
            Press? received = null;
            for (int i = 0; i < _press.Length; i++)
                if (((int)mask & (1 << i)) != 0 && _press[i] is Press candidate &&
                    (received is null || candidate.Id < received.Value.Id))
                    received = candidate;
            Edges.Add(new Edge(frame, target, bits, pressed, kind, ms, received, fallback));
        }
        Array.Clear(_press);
    }

    private static (string, InputBits) Classify(InputBits pressed, InputBits bits)
    {
        InputBits attack = pressed & (DirectionResolver.AttackButtons | InputBits.Taunt);
        if (attack != 0) return ("attack", attack);
        if ((pressed & InputBits.Up) != 0) return ("jump", InputBits.Up);
        if ((pressed & InputBits.Down) != 0 && (bits & InputBits.Up) == 0) return ("crouch", InputBits.Down);
        return bits switch
        {
            InputBits.Right => ("right", InputBits.Right),
            InputBits.Left => ("left", InputBits.Left),
            _ => ("other", pressed)
        };
    }

    private static bool Matches(string kind, in Pose prior, in Pose now, in FighterState fighter)
    {
        bool walking = fighter.LogicState is FighterLogicState.Running or FighterLogicState.BackDash ||
            (fighter.LogicState == FighterLogicState.Standing && fighter.Movement.ForwardHeld != fighter.Movement.BackHeld);
        return kind switch
        {
            "attack" => fighter.IsInMove && now.Move != null && now.Start != prior.Start,
            "jump" => now.Logic is FighterLogicState.PreJump or FighterLogicState.Airborne &&
                prior.Logic is not (FighterLogicState.PreJump or FighterLogicState.Airborne),
            "crouch" => now.Logic == FighterLogicState.Crouching && prior.Logic != now.Logic,
            "right" => walking && now.X > prior.X,
            "left" => walking && now.X < prior.X,
            _ => false
        };
    }

    public void Draw(BattleState state, int confirmedFrame, string? clip, double ms)
    {
        int frame = state.Frame - 1;
        var fighter = state.Fighter(seat);
        var now = Pose.From(fighter);
        _post = null;
        ObserveKo(state.RoundOutro, confirmedFrame);
        for (int i = Edges.Count - 1; i >= 0 && frame - Edges[i].Target < SearchFrames; i--)
        {
            Edge e = Edges[i];
            if (frame < e.Target || frame >= e.Until || (e.Kind == "attack" && e.Target > now.Start)) continue;
            if (!Matches(e.Kind, _last, now, fighter)) continue;
            // Never credit one onset twice, even after a rollback or a repeated draw.
            if (e.DrawFrame == null && clip is not (null or "" or "-"))
            {
                e.DrawFrame = frame;
                e.Clip = clip;
                e.Shown = now;
                e.Draw = ms - e.At;
                e.Speculative = frame > confirmedFrame;
                if (frame <= confirmedFrame) e.Corrected = false;
                _post = e;
            }
            break;
        }
        _last = now;
    }

    public void PostDraw(double ms)
    {
        if (_post is not null) _post.Post = ms - _post.At;
        _post = null;
    }

    public void Confirm(BattleState state, double ms)
    {
        int frame = state.Frame - 1;
        for (int i = Edges.Count - 1; i >= 0 && frame - Edges[i].Target < SearchFrames; i--)
        {
            Edge e = Edges[i];
            if (e.Target == frame) e.Confirm = ms - e.At;
            if (e.DrawFrame == frame) e.Corrected = e.Shown != Pose.From(state.Fighter(seat));
        }
        if (_preview?.StartFrame == frame)
        {
            if (!SameKo(_preview, state.RoundOutro)) RevokedKo++;
            _preview = null;
        }
    }

    private static bool SameKo(RoundOutroState a, RoundOutroState b) =>
        a.StartFrame == b.StartFrame && a.Outcome == b.Outcome;

    private void ObserveKo(RoundOutroState outro, int confirmedFrame)
    {
        if (_preview != null && !SameKo(_preview, outro))
        {
            RevokedKo++;
            _preview = null;
        }
        if (_preview == null && outro.IsActive && outro.StartFrame > confirmedFrame)
        {
            PredictedKo++;
            _preview = outro;
        }
    }
}
