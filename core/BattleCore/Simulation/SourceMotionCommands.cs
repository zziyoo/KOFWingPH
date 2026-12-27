using System.Text.Json.Serialization;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

/// <summary>
/// Human, unpaused UDLR + Start subset of the pinned CMD. Each key-controlled
/// entity owns a clock. Sample before actionPrepare, including on empty frames.
/// </summary>
public sealed record SourceMotionCommands
{
    private const int StartBit = 1 << 10; // Ikemen UDLRabcxyzsdwm, different from InputBits.Start.
    private const int DoubleTapTime = 10; // CMD 309, 315
    private const int LongJumpTime = 18; // CMD 320

    // Signed raw and relative key ages. Zero only at reset, first release is -1.
    [JsonInclude] public int U { get; private init; }
    [JsonInclude] public int D { get; private init; }
    [JsonInclude] public int L { get; private init; }
    [JsonInclude] public int R { get; private init; }
    [JsonInclude] public int N { get; private init; }
    [JsonInclude] public int B { get; private init; }
    [JsonInclude] public int F { get; private init; }
    [JsonInclude] public int S { get; private init; }

    // Remaining inclusive deadlines. In a live tap window the axis is either
    // still held (await release) or neutral (await second press).
    [JsonInclude] public int ForwardWindow { get; private init; }
    [JsonInclude] public int BackWindow { get; private init; }
    [JsonInclude] public int DownWindow { get; private init; }
    [JsonInclude] public bool FF { get; private init; }
    [JsonInclude] public bool BB { get; private init; }
    [JsonInclude] public bool LongJump { get; private init; }

    private static int Age(int old, bool held) =>
        held ? old > 0 ? checked(old + 1) : 1 : old < 0 ? checked(old - 1) : -1;

    // A simple cardinal needs the other three directions released. Releasing
    // one leg of a diagonal can therefore generate a fresh cardinal edge.
    private bool DirectionEdge => U is 1 or -1 || D is 1 or -1 || B is 1 or -1 || F is 1 or -1;
    private bool Vertical => U > 0 || D > 0;
    private bool Horizontal => B > 0 || F > 0;

    public SourceMotionCommands Sample(int raw, int facing)
    {
        if ((raw & ~(15 | StartBit)) != 0) throw new ArgumentOutOfRangeException(nameof(raw));
        if (facing is not (1 or -1)) throw new ArgumentOutOfRangeException(nameof(facing));

        // The H host uses SOCDResolution=4. Resolve opposite vertical inputs
        // to neutral before calling the ordinary resolver (which favors up).
        var bits = (InputBits)(raw & ((raw & 3) == 3 ? 12 : 15));
        var keys = DirectionResolver.Resolve(bits, (Facing)facing);
        var next = new SourceMotionCommands {
            U = Age(U, keys.Up), D = Age(D, keys.Down),
            L = Age(L, facing == 1 ? keys.Back : keys.Forward),
            R = Age(R, facing == 1 ? keys.Forward : keys.Back),
            N = Age(N, !(keys.Up || keys.Down || keys.Forward || keys.Back)),
            B = Age(B, keys.Back), F = Age(F, keys.Forward),
            S = Age(S, (raw & StartBit) != 0)
        };

        // input.go AutoGreaterExpand + GreaterCheckFail turn X,X into
        // X, >~X, >X. Only neutral can separate pure taps in this domain.
        // Intervening directions and either Start edge defeat '>', but the
        // reverse step scan still admits a new first press on that frame.
        (int remaining, bool completed) Tap(int window, bool held)
        {
            bool pure = held && !next.Vertical;
            bool legal = next.S is not (1 or -1) && (pure || next.N > 0);
            if (pure && next.DirectionEdge) {
                if (window > 0 && legal) return (0, true);
                return (DoubleTapTime, false);
            }
            return (legal && window > 0 ? window - 1 : 0, false);
        }

        var forward = Tap(ForwardWindow, keys.Forward);
        var back = Tap(BackWindow, keys.Back);
        // D, $U accepts any up diagonal at the second step. Unlike FF, BB,
        // there is no '>' restriction on changes in the intervening frames.
        bool jump = DownWindow > 0 && keys.Up && next.DirectionEdge;
        return next with {
            ForwardWindow = forward.remaining, FF = forward.completed,
            BackWindow = back.remaining, BB = back.completed,
            DownWindow = next.Active("down") ? LongJumpTime : jump ? 0 : Math.Max(0, DownWindow - 1),
            LongJump = jump
        };
    }

    // All reachable command buffers last one tick here. AI0..AI50 require
    // multiple steps at time=0. Every other omitted CMD variant requires an
    // attack button, excluded by Sample. Blank common variants never match.
    public bool Active(string name) => name switch {
        "FF" => FF, "BB" => BB, "longjump" => LongJump,
        "start" => S == 1,
        "holdfwd" => F > 0, "holdback" => B > 0, "holdup" => U > 0, "holddown" => D > 0,
        "fwd" => F > 0 && !Vertical && DirectionEdge,
        "back" => B > 0 && !Vertical && DirectionEdge,
        "up" => U > 0 && !Horizontal && DirectionEdge,
        "down" => D > 0 && !Horizontal && DirectionEdge,
        _ => false
    };

    private static readonly string[] CommandNames = [
        "BB", "FF", "back", "down", "fwd", "holdback", "holddown", "holdfwd",
        "holdup", "longjump", "start", "up"
    ];

    public string[] Names() => CommandNames.Where(Active).ToArray();
}
