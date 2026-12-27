using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.CloneZeroS2;

/// <summary>Private 1v1 session. Decisions are computed before the engine initializes
/// the selected state. The input channel accepts physical masks only.</summary>
public sealed class HiddenDuel : IDisposable
{
    readonly Process host;
    readonly SourceMotionProgram program;
    readonly string?[] slots = new string?[8];
    public int Frame { get; private set; }
    public bool Done { get; private set; }
    public long Queries { get; private set; }
    public long Contacts { get; private set; }
    public long Reactions { get; private set; }
    public string[] Orders { get; private set; } = [];
    public string? Current { get; private set; }
    public bool Hidden => true;
    static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static string FileHash(string path) => Hash(File.ReadAllBytes(path));

    public static HiddenDuel Open(string root, bool hidden, bool keyboard = false)
    {
        if (!hidden) throw new InvalidOperationException("Private candidate only.");
        root = Path.GetFullPath(root);
        var intro = SourceIntroProgram.Link(File.ReadAllBytes(Path.Combine(root, "../s0-final/entry.json")), hidden);
        var program = SourceMotionProgram.Link(File.ReadAllBytes(Path.Combine(root, "../s1/entry.json")), intro, hidden);
        var receipt = JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(Path.Combine(root, "private.json")));
        var folder = Path.Combine(root, "candidate");
        var binary = Path.Combine(folder, "duel.exe");
        var build = receipt.GetProperty("candidate");
        if (!receipt.GetProperty("hidden").GetBoolean() || !build.GetProperty("candidate").GetBoolean() ||
            receipt.GetProperty("baseline").GetString() != "17784d671ab818b47595d0e64998bc080a5a3be1" ||
            receipt.GetProperty("archive").GetString() != "1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4" ||
            build.GetProperty("engine").GetString() != "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0" ||
            build.GetProperty("binary").GetString() != FileHash(binary))
            throw new InvalidDataException("Invalid private build.");
        foreach (var item in receipt.GetProperty("assets").EnumerateObject())
            if (FileHash(Path.Combine(folder, item.Name)) != item.Value.GetString())
                throw new InvalidDataException($"Asset changed: {item.Name}");

        File.Copy(Path.Combine(folder,"probe.ini"), Path.Combine(folder,"run.ini"), true);
        var psi = new ProcessStartInfo(binary) {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder,
            RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8,
        };
        psi.Environment.Remove("S0_FIXTURES");
        psi.Environment["ZERO_PLAY"] = keyboard ? "1" : "0";
        psi.Environment["SDL_AUDIODRIVER"] = "dummy";
        psi.Environment["GOMAXPROCS"] = "2";
        const string fighter = "zero/Zero2k0Boss.def";
        foreach (string s in new[] {"-p1",fighter,"-p1.color","1","-p2",fighter,"-p2.color","1",
            "-fight","data/round.def","-config","run.ini","-s","stages/duel.def","-time","99",
            "-rounds","2","-windowed","-nojoy","-nosound"}) psi.ArgumentList.Add(s);
        if (!keyboard) psi.ArgumentList.Add("-speedtest");
        var session = new HiddenDuel(Process.Start(psi)!, program);
        try {
            var loaded = JsonSerializer.Deserialize<JsonElement>(session.Read()).GetProperty("Loaded");
            var hashes = receipt.GetProperty("orders").EnumerateObject().ToDictionary(x => x.Value.GetString()!, x => x.Name);
            session.Orders = loaded.EnumerateArray().Select(rows => hashes[Hash(Encoding.UTF8.GetBytes(rows.GetRawText()))]).ToArray();
            if (session.Orders.Length != 2) throw new InvalidDataException("Expected two original seats.");
            return session;
        }
        catch { session.Dispose(); throw; }
    }

    HiddenDuel(Process process, SourceMotionProgram source) => (host, program) = (process, source);

    string Read() => host.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30))
        .GetAwaiter().GetResult() ?? throw new EndOfStreamException("Duel closed.");

    internal int[] Keyboard()
    {
        host.StandardInput.WriteLine("keys 0 0");
        return JsonSerializer.Deserialize<int[]>(Read())!;
    }

    internal void CheckBindings()
    {
        for (int i=0; i<130; i++) Step(0,0);
        host.StandardInput.WriteLine("testkeys 0 0");
        var keys = JsonSerializer.Deserialize<int[][]>(Read())!;
        int[] wanted = [1,2,4,8,16,32,128,256,1024];
        Save(0);
        for (int side=0; side<2; side++) {
            for (int i=0; i<wanted.Length; i++) {
                var pair = keys[side*9+i];
                if (pair[side]!=wanted[i] || pair[1-side]!=0)
                    throw new InvalidDataException($"SDL mapping P{side+1} key {i}.");
            }
            var punch = keys[side*9+6];
            Step(punch[0],punch[1]);
            for (int i=0; i<20; i++) Step(0,0);
            using var doc = JsonDocument.Parse(Current!);
            var fighters = doc.RootElement.GetProperty("Roots");
            if (fighters[1-side].GetProperty("Life").GetInt32()!=1444 ||
                fighters[side].GetProperty("Power").GetInt32()!=62)
                throw new InvalidDataException($"SDL punch P{side+1}.");
            Restore(0);
        }
    }

    public string Step(int p1, int p2)
    {
        if (Done) throw new InvalidOperationException("Match finished.");
        if (((p1 | p2) & ~1471) != 0) throw new ArgumentOutOfRangeException("Mask");
        host.StandardInput.WriteLine($"step {p1} {p2}");
        while (true) {
            string row = Read();
            using var packet = JsonDocument.Parse(row);
            var result = packet.RootElement;
            if (result.TryGetProperty("Contact", out var hit)) {
                var contact = program.Resolve(hit.Deserialize<BattleContact>()!);
                Contacts++;
                host.StandardInput.WriteLine($"{contact.Matched} {contact.Blocked} {contact.Amount}");
                continue;
            }
            if (result.TryGetProperty("Reaction", out var reaction)) {
                int state = program.React(reaction.Deserialize<BattleReaction>()!);
                Reactions++;
                host.StandardInput.WriteLine(state);
                continue;
            }
            if (result.TryGetProperty("Query", out var request)) {
                var decision = program.Decide(request.Deserialize<BattleQuery>()!);
                Queries++;
                host.StandardInput.WriteLine($"{decision.State} {decision.Line} {(decision.Allowed ? "true" : "false")}");
                continue;
            }
            var input = result.GetProperty("Input");
            if (result.GetProperty("Frame").GetInt32() != Frame + 1 ||
                input[0].GetInt32() != p1 || input[1].GetInt32() != p2)
                throw new InvalidDataException("Unexpected frame or physical input.");
            Frame++;
            Done = result.GetProperty("Done").GetBoolean();
            Current = result.GetProperty("End").GetRawText();
            return row;
        }
    }

    // Slots belong to this live session. Retain an equality check only.
    // The host saves live GameState objects and restores them in-place.
    public string Save(int slot)
    {
        if (slot is < 0 or >= 8 || Current == null) throw new InvalidOperationException("No frame or invalid slot.");
        host.StandardInput.WriteLine($"save {slot} 0");
        string row = Read();
        using var packet = JsonDocument.Parse(row);
        var state = packet.RootElement;
        if (state.GetProperty("Frame").GetInt32() != Frame || state.GetProperty("Done").GetBoolean() != Done ||
            state.GetProperty("End").GetRawText() != Current)
            throw new InvalidDataException("Saving changed the frame.");
        slots[slot] = Hash(Encoding.UTF8.GetBytes(row));
        return row;
    }

    public string Restore(int slot)
    {
        if (slot is < 0 or >= 8 || slots[slot] == null) throw new InvalidOperationException("Checkpoint unavailable.");
        host.StandardInput.WriteLine($"load {slot} 0");
        string row = Read();
        if (Hash(Encoding.UTF8.GetBytes(row)) != slots[slot]) throw new InvalidDataException("Restored state diverged.");
        using var packet = JsonDocument.Parse(row);
        Frame = packet.RootElement.GetProperty("Frame").GetInt32();
        Done = packet.RootElement.GetProperty("Done").GetBoolean();
        Current = packet.RootElement.GetProperty("End").GetRawText();
        return row;
    }

    public void Dispose()
    {
        if (!host.HasExited) {
            try { host.StandardInput.WriteLine("quit 0 0"); } catch (IOException) { }
            if (!host.WaitForExit(2000)) host.Kill(entireProcessTree: true);
        }
        host.Dispose();
    }
}
