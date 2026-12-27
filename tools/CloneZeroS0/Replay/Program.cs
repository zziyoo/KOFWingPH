using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if (args.Length != 2) throw new ArgumentException("Expected private program and output JSONL paths.");
byte[] image = File.ReadAllBytes(args[0]);
var program = SourceIntroProgram.Link(image, hidden: true);
using var output = File.Create(args[1]);
var tests = new List<string>();
var runs = new List<object>();

void Reject<T>(string name, Action attempt) where T : Exception
{
    try { attempt(); }
    catch (T) { tests.Add(name); return; }
    throw new Exception($"Accepted {name}");
}

var seed = SourceRandomState.Begin(191702);
Reject<InvalidDataException>("visible", () => SourceIntroProgram.Link(image, hidden: false));
var edited = (byte[])image.Clone();
edited[edited.Length / 2] ^= 1;
Reject<InvalidDataException>("modified image", () => SourceIntroProgram.Link(edited, hidden: true));
Reject<ArgumentException>("seat", () => program.Open(new(2, seed)));
Reject<ArgumentException>("unverified peer", () => program.Open(new(0, seed, Peer: "Other")));
Reject<ArgumentException>("clock", () => program.Open(new(0, seed, 0)));
Reject<ArgumentException>("missing carry", () => program.Open(new(0, seed, Round: 2)));
Reject<ArgumentException>("forged random", () => program.Open(new(0, seed with { Draws = 1 })));

static object[] Point(IntroRoot root, int seat, int facing)
{
    var air = root.Air;
    return [root.Number, root.Time, root.Ctrl, facing, air.Number, air.Element,
        air.Age, air.AnimTime, seat, seat, air.DrawElement, root.Previous, root.Pending];
}

static object Snapshot(IntroMoment m)
{
    return new {
        m.Round, m.Phase, m.Intro, m.Random.Seed, m.Integers, m.Floats, m.AssertIntro,
        Root = Point(m.Root, m.Seat, m.Facing),
        Helpers = m.Helpers.Select(h => new[] { h.Id, h.Instance, h.Id, h.Time, m.Facing,
            h.Air.Number, h.Air.Element, h.Air.Age, h.Air.AnimTime })
    };
}

// External reset inputs only. A KO and the wait for F4 are not simulated by S0.
// The seed cursor is carried from the host, never reset from the action clock.
SourceIntroHost Host(string mode, int seat, int epoch)
{
    if (epoch == 1)
        return new(seat, seed, mode == "clock" ? 5 : 4, mode == "special" ? "Maxima" : "Peer");
    var random = new SourceRandomFrame(seed);
    int draws = mode == "restart" ? 202 : 366;
    for (int i = 0; i < draws; i++) random.Next();
    if (mode == "restart") return new(seat, random.State);
    var carry = new[] { 2, 5, 8, 9, 10, 12, 13, 14 }.ToImmutableSortedDictionary(x => x, x => x == 8 ? 1 : 0);
    return new(seat, random.State, Round: 2, NextId: 60, Retained: carry);
}

void Verify(string mode, int seat, int epoch)
{
    var host = Host(mode, seat, epoch);
    var session = program.Open(host);
    var saves = new List<byte[]>();
    var ticks = new List<byte[]>();
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    while (!session.Complete) {
        var save = session.Save();
        saves.Add(save);
        hash.AppendData(save);
        var t = session.Step();
        var bytes = JsonSerializer.SerializeToUtf8Bytes(t);
        ticks.Add(bytes);
        hash.AppendData(bytes);
        output.Write(JsonSerializer.SerializeToUtf8Bytes(new {
            Mode = mode, Seat = seat, Epoch = epoch, t.Pre.Frame,
            Pre = Snapshot(t.Pre), End = Snapshot(t.End),
            Sites = t.Events.Select(e => new { e.Site, Root = Point(e.Before, seat, t.Pre.Facing) })
        }));
        output.WriteByte(10);
        if (ticks.Count > 480) throw new Exception("No Ctrl");
    }
    saves.Add(session.Save());
    hash.AppendData(saves[^1]);
    string label = $"{mode}/{seat}/{epoch}";
    Reject<InvalidOperationException>(label + "/past boundary", () => session.Step());
    var restored = program.Open(host);
    // Restore every pre-action cut, including Ctrl, and check both the entire
    // next event stream and the next canonical checkpoint. Also replay full
    // suffixes at state, element, intro and control boundaries.
    int suffixes = 0;
    for (int i = 0; i < saves.Count; i++) {
        restored.Restore(saves[i]);
        if (!restored.Save().SequenceEqual(saves[i])) throw new Exception($"{label} restore {i}");
        if (i == ticks.Count) continue;
        var m = restored.Current;
        bool full = m.Root.Air.Age == 0 || m.Root.Pending || m.Root.Ctrl || m.Root.Time <= 1 ||
                    m.Intro <= host.CtrlTime || m.Root.Air.AnimTime == -1 || m.Frame == 29;
        if (full) suffixes++;
        for (int j = i; j < (full ? ticks.Count : i + 1); j++) {
            if (!JsonSerializer.SerializeToUtf8Bytes(restored.Step()).SequenceEqual(ticks[j]) ||
                !restored.Save().SequenceEqual(saves[j+1]))
                throw new Exception($"{label} drift after {i} at {j}");
        }
    }
    Reject<InvalidDataException>(label + "/other seat",
        () => program.Open(host with { Seat = 1-seat }).Restore(saves[0]));
    var last = restored.Save();
    foreach (var path in new[] { "Root.Time", "Root.Ctrl", "Root.Pending", "Root.Air.Element", "Root.Air.AnimTime",
                                 "Root.Air.DrawElement", "Facing", "Random.Seed", "Integers.8", "Intro" }) {
        var node = JsonNode.Parse(saves[^2])!;
        var parts = path.Split('.');
        var owner = parts[..^1].Aggregate(node["Moment"]!, (n, k) => n[k]!);
        var field = parts[^1];
        var v = owner[field]!;
        if (field is "Ctrl" or "Pending") owner[field] = !v.GetValue<bool>();
        else owner[field] = v.GetValue<int>() + 1;
        Reject<InvalidDataException>(label + "/" + path,
            () => restored.Restore(JsonSerializer.SerializeToUtf8Bytes(node)));
        if (!last.SequenceEqual(restored.Save())) throw new Exception("Non-atomic rejection");
    }
    runs.Add(new { mode, seat, epoch, ctrl = ticks.Count - 1, cuts = saves.Count, suffixes,
        stateAndEventsSha256 = Convert.ToHexString(hash.GetHashAndReset()) });
}

foreach (string mode in new[] { "restart", "round", "clock", "special", "start", "foreign" })
    for (int seat = 0; seat < 2; seat++)
        for (int epoch = 1; epoch <= (mode is "restart" or "round" ? 2 : 1); epoch++)
            Verify(mode, seat, epoch);
Console.WriteLine(JsonSerializer.Serialize(new { image = SourceIntroProgram.ImageSha256, runs,
    refused = tests.Count, refusalDigest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(tests))) },
    new JsonSerializerOptions { WriteIndented = true }));
