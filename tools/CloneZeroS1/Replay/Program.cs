using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Simulation;

if (args.Length != 4) throw new ArgumentException("S0 image, S1 image, inputs JSON and private output.gz required.");
var intro = SourceIntroProgram.Link(File.ReadAllBytes(args[0]), true);
var program = SourceMotionProgram.Link(File.ReadAllBytes(args[1]), intro, hidden: true);
byte[] keys = File.ReadAllBytes(args[2]);
var cases = JsonSerializer.Deserialize<Dictionary<string, int[]>>(keys)!;
using var output = new GZipStream(File.Create(args[3]), CompressionLevel.Fastest);
var results = new List<object>();

static int Bits(float x) => BitConverter.SingleToInt32Bits(x);
static int Mirror(int m) => (m & ~12) | ((m & 4) << 1) | ((m & 8) >> 1);
static int[] Ages(SourceMotionCommands c) => [c.U, c.D, c.L, c.R, c.F, c.B, c.N, c.S];

static object[] Point(IntroRoot r, int facing, int seat) =>
    [r.Number, r.Time, r.Ctrl, facing, r.Air.Number, r.Air.Element, r.Air.Age,
     r.Air.AnimTime, seat, seat, r.Air.DrawElement, r.Previous, r.Pending];

static object Snapshot(MotionMoment m) => new {
    Root = Point(m.Root, m.Facing, m.Seat), m.Random.Seed, m.Integers, m.Floats, m.Sys,
    Kind = new[] { m.Kind, "I", m.Physics },
    Motion = new[] { Bits(m.X), Bits(m.Y), Bits(m.Vx), Bits(m.Vy) },
    Helpers = m.Helpers.Select(h => new object[] { h.Id, h.Instance,
        Point(new(h.State, 0, h.Time, false, false, h.Air), h.Facing, m.Seat),
        h.V59 is int value ? new Dictionary<int,int>{{59, value}} : new Dictionary<int,int>(), new {} }),
    Explods = m.Helpers.SelectMany(h => h.Effects.Select(e => new[] { e.Id, e.OwnerId, e.ScaleX, e.Time }))
};

static byte[] Project(string name, int seat, int t, int mask, MotionTick tick)
{
    var clocks = new Dictionary<int, SourceMotionCommands> { [0] = tick.End.Commands };
    foreach (var h in tick.Pre.Helpers)
        if (h.Commands != null) clocks[h.Id] = h.Commands.Sample(mask, h.Facing);
    var cmd = clocks.ToDictionary(x => x.Key, x => x.Value.Names());
    var ages = clocks.ToDictionary(x => x.Key, x => Ages(x.Value));
    var windows = clocks.ToDictionary(x => x.Key, x => {
        var c = x.Value;
        return new[] { c.ForwardWindow, c.ForwardWindow == 0 ? 0 : c.F > 0 ? 1 : 2,
                       c.BackWindow, c.BackWindow == 0 ? 0 : c.B > 0 ? 1 : 2, c.DownWindow };
    });
    if (t >= 0 && (tick.NegativeScans[0] != 117 || tick.NegativeScans[1] != 88 ||
        tick.NegativeScans[2] != (tick.Sites.FirstOrDefault(s => s.Site.StartsWith("CMD@"))?.Site switch {
            "CMD@678" => 9, "CMD@688" => 10, "CMD@698" => 11, _ => 42 })))
        throw new Exception("Broken negative-state prefix.");
    return JsonSerializer.SerializeToUtf8Bytes(new {
        name, seat, t, f = tick.Pre.Frame, mask, cmd, ages, windows,
        pre = Snapshot(tick.Pre), end = Snapshot(tick.End),
        sites = tick.Sites.Select(s => new object?[] { s.Id, s.Site, s.State, s.Time, s.V59 }),
        requests = tick.Requests
    });
}

void Check(string name, int seat, int[] inputs)
{
    var session = program.Open(seat, frame => {
        output.Write(Project(name, seat, -1, 0, frame));
        output.WriteByte(10);
    });
    var saves = new List<byte[]> { session.Save() };
    var ticks = new List<byte[]>();
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    hash.AppendData(saves[0]);
    int t = 0;
    try {
        for (; t < inputs.Length; t++) {
            var frame = session.Step(inputs[t]);
            var row = Project(name, seat, t, inputs[t], frame);
            output.Write(row);
            output.WriteByte(10);
            ticks.Add(JsonSerializer.SerializeToUtf8Bytes(frame));
            saves.Add(session.Save());
            hash.AppendData(ticks[^1]);
            hash.AppendData(saves[^1]);
        }
        var restored = program.Open(seat);
        int replayed = 0;
        for (int i = 0; i < saves.Count; i++) {
            restored.Restore(saves[i]);
            if (!restored.Save().SequenceEqual(saves[i])) throw new Exception($"Load mismatch at {i}");
            for (t = i; t < inputs.Length; t++) {
                var next = restored.Step(inputs[t]);
                if (!JsonSerializer.SerializeToUtf8Bytes(next).SequenceEqual(ticks[t]) ||
                    !restored.Save().SequenceEqual(saves[t+1])) throw new Exception($"Suffix mismatch after {i}");
                replayed++;
            }
        }
        results.Add(new { name, seat, frames = inputs.Length, cuts = saves.Count, replayed,
            stateEventsSha256 = Convert.ToHexString(hash.GetHashAndReset()) });
    } catch (Exception e) { throw new Exception($"{name} P{seat+1}, t{t}", e); }
}

foreach (var (name, inputs) in cases) {
    Check(name, 0, inputs);
    Check(name, 1, inputs.Select(Mirror).ToArray());
}
Console.WriteLine(JsonSerializer.Serialize(new { image = SourceMotionProgram.ImageSha256,
    casesSha256 = Convert.ToHexString(SHA256.HashData(keys)), results }));
