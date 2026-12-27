using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed record MotionMoment(int Seat, int Frame, int Facing, IntroRoot Root, string Kind,
    string Physics, float X, float Y, float Vx, float Vy, SourceRandomState Random,
    ImmutableSortedDictionary<int, int> Integers, ImmutableSortedDictionary<int, int> Floats,
    ImmutableSortedDictionary<int, int> Sys, SourceMotionCommands Commands,
    ImmutableArray<MotionHelper> Helpers, bool NoWalk, bool NoAirGuard, int FrontEdge = 0);

public sealed record MotionSite(int Id, string Site, int State, int Time, int? V59);
public sealed record MotionTick(MotionMoment Pre, MotionMoment End, ImmutableArray<MotionSite> Sites,
    ImmutableArray<int> Requests, ImmutableArray<int> NegativeScans);

/// <summary>Human motion on the first-round blank stage. One source root and an idle peer.
/// Physical UDLR + Start are sampled once before basic actions on each controllable tick.</summary>
public sealed partial class SourceMotionProgram
{
    public const string ImageSha256 = "29F8DBADE6D26A379CDEACBB0BCE3DE6D98D4E79A33185AC1136E943314F241A";
    internal sealed record Expr(string Kind, string Value, Expr[] Args);
    internal sealed record Row(string Site, string Op, Expr Guard, int? Slot, Expr? Value,
        int? Ctrl, Expr? X, Expr? Y, string? Kind, string? Physics, string Flag);
    private sealed record Body(string? Kind, string? Physics, int? Ctrl, int? Anim, bool Reset, Row[] Rows);
    private sealed record Air(int[] Ticks, int Loop)
    {
        public int Total { get; } = Ticks[^1] < 0 ? -1 : Ticks.Sum();
        public int Start { get; } = Ticks.Take(Loop).Sum();
    }
    private sealed record Image(int Version, bool Hidden, Dictionary<int, Body> States,
        Dictionary<int, Air> Air, Dictionary<string, float> Constants, HelperProgram Helpers);
    private readonly Image _image;
    private readonly SourceIntroProgram _intro;
    private SourceMotionProgram(Image image, SourceIntroProgram intro) => (_image, _intro) = (image, intro);

    public static SourceMotionProgram Link(ReadOnlySpan<byte> image, SourceIntroProgram intro, bool hidden)
    {
        ArgumentNullException.ThrowIfNull(intro);
        if (!hidden || image.Length != 1205660 || Convert.ToHexString(SHA256.HashData(image)) != ImageSha256)
            throw new InvalidDataException("Expected the exact private S1 program.");
        var data = JsonSerializer.Deserialize<Image>(image, new JsonSerializerOptions {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase, MaxDepth = 256
        });
        return data is { Version: 1, Hidden: true } ? new(data, intro)
            : throw new InvalidDataException("Invalid S1 program.");
    }

    public Session Open(int seat, Action<MotionTick>? observeOpening = null)
    {
        var opening = _intro.Open(new(seat, SourceRandomState.Begin(191702)));
        var clock = new SourceMotionCommands();
        ImmutableArray<MotionHelper> helpers = [];
        MotionMoment Moment(IntroMoment m, int index) => new(seat, index, m.Facing, m.Root,
            "S", m.Root.Number == 0 ? "S" : "N", -95 * m.Facing, 0, 0, 0, m.Random, m.Integers,
            m.Floats, ImmutableSortedDictionary<int, int>.Empty, clock, helpers, false, index != 0);

        while (!opening.Current.Root.Ctrl) {
            var before = Moment(opening.Current, opening.Current.Frame);
            clock = clock.Sample(0, opening.Current.Facing);
            var tick = opening.Step();
            var m = tick.End;
            var sites = ImmutableArray.CreateBuilder<MotionSite>();
            foreach (var e in tick.Events)
                sites.Add(new(0, e.Site, e.Before.Number, e.Before.Time, null));
            if (m.Helpers.Length != helpers.Length) helpers = Spawn(m);
            helpers = StepHelpers(helpers, clock, 0, seat, m.Root.Number, m.Integers,
                (id, site, v59) => sites.Add(new(id, site, id, m.Frame, v59)), m.Phase);
            if (!helpers.Select(h => new IntroHelper(h.Id, h.Instance, h.Time, h.Air)).SequenceEqual(m.Helpers))
                throw new InvalidDataException("S1 helper clocks diverged from the S0 opening.");
            observeOpening?.Invoke(new(before, Moment(m, m.Frame + 1), sites.ToImmutable(),
                before.Root.Number == m.Root.Number ? [] : [m.Root.Number], []));
        }
        return new(this, Moment(opening.Current, opening.Current.Frame));
    }

    public sealed class Session
    {
        private readonly SourceMotionProgram _program;
        internal Session(SourceMotionProgram program, MotionMoment first) =>
            (_program, Current) = (program, first);
        public MotionMoment Current { get; private set; }

        public MotionTick Step(int raw)
        {
            var work = new ActionFrame(_program, Current, raw);
            var result = work.Run();
            Current = result.End;
            return result;
        }

        private sealed record Saved(string Image, MotionMoment Moment);

        // The checksum detects accidental corruption of a local save. No input
        // history, oracle or caller-owned mutable buffers are retained.
        private static byte[] Encode(MotionMoment m)
        {
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new Saved(ImageSha256, m));
            return [..SHA256.HashData(payload), ..payload];
        }
        public byte[] Save() => Encode(Current);

        public void Restore(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length is < 33 or > 16384 ||
                !SHA256.HashData(bytes[32..]).AsSpan().SequenceEqual(bytes[..32]))
                throw new InvalidDataException("Damaged motion checkpoint.");
            var save = JsonSerializer.Deserialize<Saved>(bytes[32..]);
            if (save is not { Image: ImageSha256, Moment: { } m } || m.Seat != Current.Seat ||
                m.Facing != 1 - 2 * m.Seat || m.Frame < 123 ||
                m.Root is not { Number: >= 0, Pending: false, Time: > 0 } ||
                !_program._image.States.ContainsKey(m.Root.Number) ||
                !_program._image.Air.ContainsKey(m.Root.Air.Number) ||
                m.Commands == null || m.Integers == null || m.Floats == null || m.Sys == null ||
                !ValidHelpers(m) || !_program.ValidRoot(m) || !bytes.SequenceEqual(Encode(m)))
                throw new InvalidDataException("Foreign or noncanonical motion checkpoint.");
            try { m.Random.Validate(); }
            catch (ArgumentException e) { throw new InvalidDataException("Invalid random cursor.", e); }
            Current = m;
        }
    }

    private bool ValidRoot(MotionMoment m)
    {
        var r = m.Root;
        var keys = m.Commands;
        if (m.Random.InitialSeed != 191702 || m.Random.Draws != m.Frame ||
            r.Time > m.Frame - 123 + 7 || !m.NoAirGuard || m.FrontEdge is not (0 or 5) ||
            95 - m.X * m.Facing is < 30 or > 290 ||
            m.Floats.Count != 1 || m.Floats.GetValueOrDefault(1) != 1 ||
            m.Integers.GetValueOrDefault(8) != 1 ||
            new[] { 9, 12, 13, 14 }.Any(k => !m.Integers.TryGetValue(k, out int value) || value != 0) ||
            m.Integers.Any(p => p.Key is not (3 or 4 or 8 or 9 or 12 or 13 or 14) || p.Value is not (0 or 1)) ||
            m.Sys.Any(p => p.Key != 1 || p.Value is < -1 or > 1) ||
            keys.L != (m.Facing == 1 ? keys.B : keys.F) || keys.R != (m.Facing == 1 ? keys.F : keys.B) ||
            keys.ForwardWindow is < 0 or > 10 || keys.BackWindow is < 0 or > 10 ||
            keys.DownWindow is < 0 or > 18 || keys.F > 0 && keys.B > 0 || keys.U > 0 && keys.D > 0 ||
            (keys.N > 0) != (keys.F < 0 && keys.B < 0 && keys.U < 0 && keys.D < 0) ||
            new[] { keys.U, keys.D, keys.L, keys.R, keys.S, keys.N }.Any(k => k == 0 || k < -m.Frame || k > m.Frame))
            return false;

        var body = _image.States[r.Number];
        bool airborne = r.Number == 105 && r.Time > _image.Air[105].Ticks[0];
        if (m.Kind != (airborne ? "A" : body.Kind) || m.Physics != (airborne ? "N" : body.Physics))
            return false;
        bool ctrl = r.Number switch {
            101 or 106 => r.Air.AnimTime == 0,
            52 => r.Time >= 2,
            _ => body.Ctrl != 0
        };
        bool air = r.Number switch {
            20 => r.Air.Number is 20 or 21,
            50 => r.Air.Number == (m.Integers.GetValueOrDefault(4) == 1 ? 44 : 41),
            _ => r.Air.Number == (body.Anim ?? 0)
        };
        if (!air || ctrl != r.Ctrl) return false;
        // Recompute a single AIR period, not the input history. At the loop
        // boundary DrawElement still refers to the previous sample.
        var data = _image.Air[r.Air.Number];
        int t = r.Air.Tick;
        if (t <= 0 || t > m.Frame || data.Total >= 0 && t > data.Total) return false;
        int remaining = t;
        for (int i = 0; i < data.Ticks.Length; i++) {
            int duration = data.Ticks[i];
            if (duration < 0 || remaining < duration)
                return r.Air == new IntroAir(r.Air.Number, t, i + 1, remaining, t - data.Total,
                    remaining == 0 ? i : i + 1);
            remaining -= duration;
        }
        return r.Air == new IntroAir(r.Air.Number, t, data.Loop + 1, 0, 0, data.Ticks.Length);
    }

    private IntroAir First(int number) => new(number, 0, 1, 0, -_image.Air[number].Total, 1);
    private IntroAir Advance(IntroAir a)
    {
        var body = _image.Air[a.Number];
        int elem = a.Element, age = a.Age + 1;
        if (age == body.Ticks[elem - 1]) {
            elem = elem == body.Ticks.Length ? body.Loop + 1 : elem + 1;
            age = 0;
        }
        int tick = (a.Tick == body.Total ? body.Start : a.Tick) + 1;
        return new(a.Number, tick, elem, age, tick - body.Total, a.Element);
    }

    // The independent KeyCtrl=1 helper runs the same -1 predicates with
    // its own state, command buffer, Ctrl and variables.
    private void HelperCommands(SourceMotionCommands clock, MotionHelper helper, int phase)
    {
        var guard = new Conditions(_image, clock, helper, phase);
        foreach (var row in _image.States[-1].Rows)
            if (guard.Eval(row.Guard) != 0)
                throw new InvalidDataException($"Unexpected helper transition at {row.Site}.");
    }
}
