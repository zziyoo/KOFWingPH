using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if (args is not [("record" or "verify"), var image, var fragment, var folder])
    throw new ArgumentException("record|verify <compiled package> <source site> <private log folder>");
var pair = RootThrowPackage.Read(File.ReadAllBytes(image));
var site = JsonNode.Parse(File.ReadAllBytes(fragment))!.AsObject();
var op = Link(site);
var fake = site.DeepClone().AsObject();
fake["controller"]!["x"] = op.X + 1;
bool rejected = false;
try { Link(fake); } catch (InvalidDataException) { rejected = true; }
Check(rejected, "altered site accepted");

bool record = args[0] == "record";
Directory.CreateDirectory(folder);
var report = new List<object>();
foreach (var seat in new[] { 0, 1 })
{
    Run("authored", pair, seat, 3);
    foreach (bool kill in new[] { false, true })
    {
        var actor = pair.Bank(seat);
        var victim = pair.Bank(1-seat) with { Life = 2 };
        actor = actor with { Sequence = actor.Sequence with { Debit = actor.Sequence.Debit with { Kill = kill } } };
        Run(kill ? "ko" : "protect", seat == 0 ? pair with { Left = actor, Right = victim }
            : pair with { Left = victim, Right = actor }, seat, 1);
    }
    // The site is relocatable only because the controller reads a single
    // issuer-local time guard, a unique root relation and literal offsets.
    // All other states, contacts and payments stay authored by the fixture.
    var bank = pair.Bank(seat);
    Check(bank.Sequence.Bind != op, "no independent bind control");
    var installed = bank with { Sequence = bank.Sequence with { Bind = op } };
    var linked = seat == 0 ? pair with { Left = installed } : pair with { Right = installed };
    Run("linked", linked, seat, 1);
    Run("miss", linked with { Spawn = 110 }, seat, 0);
}
var summary = JsonSerializer.Serialize(new {
    siteSha256 = site["siteSha256"], sourceController = site["controller"],
    sourceRouteComplete = false, alteredSiteRejected = rejected, matches = report
}, new JsonSerializerOptions { WriteIndented = true }) + "\n";
var outPath = Path.Combine(folder, "sessions.json");
if (record) File.WriteAllText(outPath, summary);
else Check(File.ReadAllText(outPath) == summary, "recording differs");
Console.WriteLine($"{args[0]} {report.Count} sessions");

void Run(string kind, RootThrowPackage package, int initial, int casts)
{
    string name = kind + initial;
    var path = Path.Combine(folder, name + ".jsonl");
    var session = package.Open(true);
    var reload = package.Open(true);
    using var writer = record ? new StreamWriter(File.Open(path, FileMode.CreateNew, FileAccess.Write),
        new UTF8Encoding(false)) : null;
    using var reader = record ? null : File.OpenText(path);
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    int limit = casts == 3 ? 90 : 30;
    var edges = new List<object>();
    int hits = 0, payments = 0, releases = 0, bindings = 0;
    for (int t = 0; t < limit && !session.CurrentState.Round.IsFinished; t++)
    {
        int a = t == 30 ? 1-initial : initial;
        var keys = t % 30 == 0 ? InputBits.HeavyKick : InputBits.None;
        var pad = new FrameInput(t, a == 0 ? keys : 0, a == 1 ? keys : 0);
        var prior = session.CurrentState.ImportedThrow!.Body;
        session.StepExact(1, _ => pad);
        var step = session.LastCommittedStep!;
        var body = step.State.ImportedThrow!.Body;
        var bytes = BattleCheckpoint.Write(step.State);
        var sample = new Sample(pad, step.Events.ToArray(), JsonSerializer.Deserialize<JsonElement>(bytes));
        var json = JsonSerializer.Serialize(sample);
        hash.AppendData(Encoding.UTF8.GetBytes(json));
        if (record) writer!.WriteLine(json);
        else
        {
            var line = reader!.ReadLine() ?? throw new EndOfStreamException();
            Check(line == json, $"continuous replay {name}/{t}");
            var saved = JsonSerializer.Deserialize<Sample>(line)!;
            reload.StepExact(1, _ => saved.Pad);
            var checkpoint = BattleCheckpoint.Read(Encoding.UTF8.GetBytes(saved.State.GetRawText()));
            Check(bytes.SequenceEqual(BattleCheckpoint.Write(checkpoint)) &&
                bytes.SequenceEqual(BattleCheckpoint.Write(reload.CurrentState)) &&
                saved.Events.SequenceEqual(reload.LastCommittedStep!.Events), $"restored replay {name}/{t}");
            reload = package.Open(true, checkpoint);
        }
        hits += step.Events.Count(e => e.Type == BattleEventType.ThrowHit);
        payments += step.Events.Count(e => e.Type == BattleEventType.ThrowDamage);
        releases += step.Events.Count(e => e.Type == BattleEventType.ThrowRelease);
        if (body is { BindRemaining: > 0 })
        {
            bindings++;
            var g = body.Contact;
            var bind = package.Bank(g.Issuer).Sequence.Bind;
            Check(step.State.SourceTargets?.Count == 1 && step.State.SourceTargetedBy?.Count == 1 &&
                  body.Actor?.Library == g.Issuer && body.Victim?.Library == g.Issuer &&
                  body.X - g.From == (g.Issuer == 0 ? bind.X : -bind.X) && body.Y == bind.Y,
                  "binding was not executed");
            if (kind == "linked")
                Check(body.Actor?.Time == op.At && t == g.Frame + 1 && body.BindRemaining == 1,
                    "source timing changed");
        }
        if (kind == "miss") Check(body == null && step.State.SourceTargets == null, "unowned site");
        if (body?.Phase != prior?.Phase || body?.BindRemaining != prior?.BindRemaining ||
            body?.PauseRemaining != prior?.PauseRemaining || step.Events.Count > 0)
            edges.Add(new {
                frame = t, phase = body?.Phase.ToString(), issuer = body?.Contact.Issuer,
                actor = body?.Actor, receiver = body?.Victim, bound = body?.BindRemaining,
                pause = body?.PauseRemaining, targets = step.State.SourceTargets?.Count ?? 0,
                life = step.State.Fighters.Select(f => f.Health).ToArray(),
                payment = body?.Paid?.Frame == t ? body.Paid : null,
                x = step.State.Fighters.Select(f => f.PositionX.ToDouble()).ToArray(),
                y = step.State.Fighters.Select(f => f.PositionY.ToDouble()).ToArray(),
                events = step.Events.Select(e => new { kind = e.Type.ToString(), e.Amount }).ToArray()
            });
    }
    int frames = session.CurrentState.Frame;
    Check(reader?.ReadLine() == null && hits == casts && payments == casts && releases == casts &&
        (kind != "linked" || bindings == 1) && session.CurrentState.Round.IsFinished == (kind == "ko") &&
        (kind != "protect" || session.CurrentState.Fighter(1-initial).Health == 1) &&
        (kind == "ko" ? session.CurrentState.ImportedThrow!.Body?.Phase == BorrowPhase.Knockout :
                        session.CurrentState.ImportedThrow!.Body == null), name);
    report.Add(new {
        name, initial, frames, hits, payments, releases, bindings,
        destination = package.Bank(initial).Sequence.Action, bind = package.Bank(initial).Sequence.Bind,
        sha256 = Convert.ToHexString(hash.GetHashAndReset()), edges
    });
    Console.WriteLine($"{name} {frames} ticks, {hits} hits, {bindings} bound ticks");
}

static ThrowBindOp Link(JsonObject receipt)
{
    const string approved = "4f78a8dd77a92114e85a34e9a30551dd21f5d15ad71fb79d9f73a04eb1de6345";
    static JsonNode? Stable(JsonNode? value)
    {
        if (value is not JsonObject obj) return value?.DeepClone();
        var result = new JsonObject();
        foreach (var item in obj.OrderBy(p => p.Key, StringComparer.Ordinal))
            result.Add(item.Key, Stable(item.Value));
        return result;
    }
    var body = Stable(receipt)!.AsObject();
    Check((string?)body["siteSha256"] == approved && body.Remove("siteSha256"), "unexpected site");
    Check(Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(body)))
        .Equals(approved, StringComparison.OrdinalIgnoreCase), "site digest");
    var c = body["controller"]!;
    Check((int)c["id"]! == -1 && (int)c["index"]! == -1 && (int)c["persistent"]! == 1 &&
        !(bool)c["ignoreHitPause"]! && !(bool)body["runtimeComplete"]!, "unsupported binding");
    return new((int)c["triggerTime"]!, (int)c["time"]!, (int)c["x"]!, (int)c["y"]!);
}

static void Check(bool ok, string reason)
{
    if (!ok) throw new InvalidDataException(reason);
}

record Sample(FrameInput Pad, BattleEvent[] Events, JsonElement State);
