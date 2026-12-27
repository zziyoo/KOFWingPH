using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

/// <summary>Inputs owned by the host at round reset. Carry only retained integer slots.
/// The second round starts after the KO, not at the end of the previous opening.</summary>
public sealed record SourceIntroHost(int Seat, SourceRandomState Random, int CtrlTime = 4,
    string Peer = "Peer", int Round = 1, int NextId = 58,
    ImmutableSortedDictionary<int, int>? Retained = null);

public readonly record struct IntroAir(int Number, int Tick, int Element, int Age, int AnimTime, int DrawElement);
public sealed record IntroHelper(int Id, int Instance, int Time, IntroAir Air);
public sealed record IntroRoot(int Number, int Previous, int Time, bool Pending, bool Ctrl, IntroAir Air);
public sealed record IntroMoment(int Frame, int Round, int Seat, int Facing, int Phase, int Intro,
    bool AssertIntro, IntroRoot Root, SourceRandomState Random, ImmutableSortedDictionary<int, int> Integers,
    ImmutableSortedDictionary<int, int> Floats, ImmutableArray<IntroHelper> Helpers);
public sealed record IntroEvent(string Site, IntroRoot Before);
public sealed record IntroTick(IntroMoment Pre, IntroMoment End, ImmutableArray<IntroEvent> Events);

/// <summary>Hidden single-root entry for a pinned, stationary, human vs. idle peer opening.
/// The caller can take Current before processing the first controllable action.
/// This program does not install a fighter, command route or visual resources.</summary>
public sealed partial class SourceIntroProgram
{
    public const string ImageSha256 = "97F93620195B5CACB3259DDCB89B4D6B6D80616DF6FD2594E6672F9F934F37B8";
    private sealed record Expr(string Kind, string Value, Expr[] Args);
    private sealed record Row(string Site, Expr Guard, string Op, int? Arg, int? Slot, Expr? Value);
    private sealed record Definition(string Site, int? Anim, int? Ctrl, Row[] Rows);
    private sealed record Image(int Version, bool Hidden, Dictionary<int, Definition> States,
        Dictionary<int, int[]> Air, Dictionary<int, int> Helpers, int Life);
    private readonly Image _image;
    private SourceIntroProgram(Image image) => _image = image;

    public static SourceIntroProgram Link(ReadOnlySpan<byte> image, bool hidden)
    {
        if (!hidden || image.Length != 176788 ||
            Convert.ToHexString(SHA256.HashData(image)) != ImageSha256)
            throw new InvalidDataException("Expected the exact private S0 opening program.");
        var program = JsonSerializer.Deserialize<Image>(image, new JsonSerializerOptions {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase, MaxDepth = 192
        });
        return program is { Version: 1, Hidden: true } ? new(program)
            : throw new InvalidDataException("Invalid S0 image.");
    }

    public Session Open(SourceIntroHost host) => new(this, host);

    public sealed partial class Session
    {
        private readonly SourceIntroProgram _program;
        private Image Image => _program._image;
        private readonly SourceIntroHost _host;
        private int Phase(int intro) => intro > _host.CtrlTime + 1 ? 0 : intro > 0 ? 1 : 2;

        public IntroMoment Current { get; private set; }
        public bool Complete { get; private set; }

        internal Session(SourceIntroProgram program, SourceIntroHost host)
        {
            _program = program;
            _host = host;
            host.Random.Validate();
            if (host.Seat is not (0 or 1) || host.CtrlTime is not (4 or 5) ||
                host.Peer is not ("Peer" or "Maxima") || host.Round is not (1 or 2) ||
                host.Peer != "Peer" && host.CtrlTime != 4 ||
                host.Round == 1 && (host.Retained != null || host.NextId != 58) ||
                host.Round == 2 && (host.Peer != "Peer" || host.CtrlTime != 4 || host.NextId != 60 ||
                    host.Retained is not { } bank || !bank.Keys.SequenceEqual([2, 5, 8, 9, 10, 12, 13, 14]) ||
                    bank.Any(p => p.Value != (p.Key == 8 ? 1 : 0))))
                throw new ArgumentException("Unsupported source opening host.", nameof(host));

            // H arena: start.waittime=30. The host ticks before character actions.
            var root = new IntroRoot(5900, 0, 0, true, false, First(0));
            var empty = ImmutableSortedDictionary<int, int>.Empty;
            Current = new(0, host.Round, host.Seat, host.Seat == 0 ? 1 : -1,
                0, 30 + host.CtrlTime, false, root, host.Random, host.Retained ?? empty, empty, []);
        }

        private IntroAir First(int number) => new(number, 0, 1, 0, -Image.Air[number].Sum(), 1);

        private IntroAir Advance(IntroAir air)
        {
            int[] ticks = Image.Air[air.Number];
            int element = air.Element, age = air.Age + 1;
            if (age == ticks[element - 1]) {
                element = element % ticks.Length + 1;
                age = 0;
            }
            // AnimTime reaches zero with the *next* element already selected.
            // drawidx describes the element sampled before this increment.
            int total = ticks.Sum();
            int tick = (air.Tick == total ? 0 : air.Tick) + 1;
            return new(air.Number, tick, element, age, tick - total, air.Element);
        }

        private static IntroRoot Request(IntroRoot root, int number) =>
            new(number, root.Number, 0, true, root.Ctrl, root.Air);

        private IntroMoment Prepare(IntroMoment end)
        {
            int intro = end.Intro;
            // AssertSpecial(Intro) from the previous action holds the host.
            // One callfight tick elapses without stepping the control timer.
            bool held = intro == _host.CtrlTime + 1 && end.AssertIntro;
            bool callingFight = intro == _host.CtrlTime && !_callElapsed;
            if (!held && !callingFight) intro--;
            _callElapsed = end.Intro == _host.CtrlTime;
            var root = end.Root;
            if (intro == 0) {
                if (root.Number != 0) root = Request(root, 0);
                root = root with { Ctrl = true };
            }
            return end with { Frame = end.Frame + 1, Intro = intro, Phase = Phase(intro),
                              Root = root, AssertIntro = false };
        }

        private bool _callElapsed;

        public IntroTick Step()
        {
            if (Complete) throw new InvalidOperationException("The first controllable action already ran.");
            var pre = Current;
            var work = new ActionFrame(this, pre);
            for (int negative = -3; negative < 0; negative++) work.Execute(negative);
            for (int depth = 0; ; depth++) {
                if (depth > 8) throw new InvalidDataException("Opening state change loop.");
                var root = work.Root;
                if (root.Pending) {
                    var state = Image.States[root.Number];
                    // No anim property means inherit, including state 0.
                    work.Root = root with {
                        Air = state.Anim is int n ? First(n) : root.Air,
                        Ctrl = state.Ctrl is int flag ? flag != 0 : root.Ctrl,
                        Pending = false
                    };
                }
                if (!work.Execute(root.Number)) break;
            }
            var end = work.Finish();
            Complete = pre.Root.Ctrl;
            Current = Complete ? end : Prepare(end);
            return new(pre, end, work.Events.ToImmutable());
        }

        private sealed record Checkpoint(string ImageId, SourceIntroHost Host, IntroMoment Moment,
            bool CallElapsed, bool Complete);

        public byte[] Save() => JsonSerializer.SerializeToUtf8Bytes(
            new Checkpoint(ImageSha256, _host, Current, _callElapsed, Complete));

        public void Restore(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length > 8192) throw new InvalidDataException("Oversized S0 checkpoint.");
            var saved = JsonSerializer.Deserialize<Checkpoint>(bytes);
            if (saved?.Moment is not { Frame: >= 0 and <= 480 } m)
                throw new InvalidDataException("Invalid S0 checkpoint.");
            // Validate the complete canonical state against the same program
            // and trusted reset inputs. No native samples or replay tape.
            var check = _program.Open(_host);
            int target = m.Frame + (saved.Complete ? 1 : 0);
            for (int i = 0; i < target && !check.Complete; i++) check.Step();
            if (!bytes.SequenceEqual(check.Save()))
                throw new InvalidDataException("Unreachable or foreign S0 checkpoint.");
            Current = m;
            _callElapsed = saved.CallElapsed;
            Complete = saved.Complete;
        }
    }
}
