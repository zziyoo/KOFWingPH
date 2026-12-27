using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if (args is ["dash", var dashRevision, var dashReceipts, var dashDocs, var dashDestination])
{
    DashProbe(dashRevision, dashReceipts, dashDocs, dashDestination);
    return;
}
if (args is ["repeat", var revision, var receipts, var evidence, var repeatDestination])
{
    RepeatProbe(revision, receipts, evidence, repeatDestination);
    return;
}
if (args is ["normal",var normalImage,var normalReceipts,var destination])
{
    var normalRows=JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(normalReceipts));
    if(normalRows.GetProperty("image").GetString()!=normalImage)
        throw new InvalidDataException("Unverified normal image.");
    var result=new List<object>();
    var seen=new HashSet<(string,int)>();
    foreach(var row in normalRows.GetProperty("rows").EnumerateArray())
    {
        var receipt=row.GetProperty("debit");
        var name=row.GetProperty("name").GetString()!;
        int a=row.GetProperty("issuer").GetInt32(), b=row.GetProperty("receiver").GetInt32();
        int request=receipt.GetProperty("Request").GetInt32();
        int before=receipt.GetProperty("Before").GetInt32();
        int frame=receipt.GetProperty("Frame").GetInt32();
        int contact=row.GetProperty("acquired").GetInt32();
        int native=Native(request,receipt.GetProperty("Defense").GetSingle(),false);
        Check(a==1-b && request==-187 && frame==contact+50 && seen.Add((name,a)), "normal identity");
        var neutral=Roster(a,1,1).SettleAttackDamage(a,b,before,native);
        Check(neutral.AppliedDamage==receipt.GetProperty("Damage").GetInt32(),"normal neutral");
        // One restored event is the same logical operation. K2 itself is
        // stateless, so guard before entering it. Scale the pre-cap integer.
        var ledger=new HashSet<(int,int,int,int,int,int)>();
        int balance=before, calls=0;
        var roster=Roster(a,1.25m,.5m);
        for(int replay=0;replay<2;replay++)
        {
            if(!ledger.Add((1,contact,a,b,0,0))) continue;
            balance=roster.SettleAttackDamage(a,b,balance,native).HealthAfter;
            calls++;
        }
        int expected=Math.Min(before,(native*5+4)/8);
        Check(calls==1 && balance==before-expected,"one scale then life cap");
        result.Add(new {name,a,b,frame,before,native,neutral=neutral.AppliedDamage,
            scaled=before-balance,balance,calls});
    }
    Check(seen.Contains(("near",0)) && seen.Contains(("near",1)),"both seats required");
    File.WriteAllText(destination,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true})+"\n");
    return;
}
if (args.Length != 3) throw new ArgumentException("Expected a revision, output and F5 receipt path.");
var rows = new List<object>();
var throws = new List<object>();
var rejected = new List<string>();
foreach (int attacker in new[] { 0, 1 })
{
    // Source-shaped inputs stop at the pre-cap native integer.
    float Defense(float m) => 100f * (1f / m) / 100f;
    Test("full", 1500, -221, Defense(1), true, 1, 1, 221, 221, 1279);
    Test("low", 200, -221, Defense(.52f), true, 1, 1, 115, 115, 85);
    Test("exactKo", 115, -221, Defense(.52f), true, 1, 1, 115, 115, 0);
    Test("overkill", 1, -221, Defense(.24f), true, 1, 1, 53, 53, 0);

    // Original boundary cases. None grants a new source route.
    Test("half", 150, -100, 1, true, .5m, 1, 100, 50, 100);
    Test("minimum", 2, -1, 1, true, .1m, .1m, 1, 1, 1);
    Test("tie", 200, -100, 1, true, 1.25m, .5m, 100, 63, 137);
    Test("jointRound", 500, -101, 1, true, 1.5m, 1.5m, 101, 227, 273);
    Test("nativeFirst", 150, -105, 2, true, 2, 1, 53, 106, 44);
    Test("saturate", 30, -int.MaxValue, 1, true, 10, 10, int.MaxValue, int.MaxValue, 0);
    Test("reserveLast", 1, -100, 1, false, 1, 1, 100, 100, 1);
    Test("reserveOne", 2, -100, 1, false, 1, 1, 100, 100, 1);
    Test("reserveNeutral", 60, -100, 1, false, 1, 1, 100, 100, 1);
    Test("scaleBeforeCap", 60, -100, 1, false, .5m, 1, 100, 50, 10);

    void Test(string id, int before, int request, float defense, bool kill, decimal outgoing,
        decimal incoming, int expectedNative, int expectedScaled, int expectedAfter)
    {
        int defender = 1 - attacker;
        int nativeDamage = Native(request, defense, absolute: false);
        var roster = Roster(attacker, outgoing, incoming);
        // Scale is observed independently. Only Settle receives the native integer.
        int scaled = roster.ScaleAttackDamage(attacker, defender, nativeDamage);
        int reserve = kill ? 0 : 1;
        int budget = before - reserve;
        var settlement = roster.SettleAttackDamage(attacker, defender, budget, nativeDamage);
        int applied = settlement.AppliedDamage;
        int after = settlement.HealthAfter + reserve;
        Check((nativeDamage, scaled, after, applied) ==
            (expectedNative, expectedScaled, expectedAfter, before - expectedAfter), id);
        rows.Add(new { id, attacker, defender, before, request, defense, kill, absolute = false,
            nativeDamage, outgoing, incoming, scaled, budget, applied, after, lethal = after == 0 });
    }
    throws.Add(Timeline(attacker));
}

var api = Roster(0, .5m, 1);
Check(api.SettleAttackDamage(0, 1, 20, 0) == (20, 0), "zero native");
Check(api.SettleAttackDamage(0, 0, 200, 100) == (100, 100), "self is unscaled");
var first = api.SettleAttackDamage(0, 1, 200, 100);
var second = api.SettleAttackDamage(0, 1, first.HealthAfter, 100);
Check((first.HealthAfter, second.HealthAfter) == (150, 100), "stateless API");
Reject("k2.signed", () => api.SettleAttackDamage(0, 1, 1500, -221));
Reject("k2.invalidLife", () => api.SettleAttackDamage(0, 1, -1, 1));
Reject("k2.wrongSeat", () => api.SettleAttackDamage(0, 2, 10, 1));
Reject("k2.lowMultiplier", () => Roster(0, .099999m, 1));
Reject("k2.highMultiplier", () => Roster(0, 1, 10.000001m));
Reject("k2.precision", () => Roster(0, .1111111m, 1));
Reject("probe.absolute", () => Native(-100, 1, true));
Reject("probe.healing", () => Native(100, 1, false));
Reject("probe.zeroRequest", () => Native(0, 1, false));
Reject("probe.invalidDefense", () => Native(-100, 0, false));

void Reject(string name, Action action)
{
    try { action(); }
    catch (ArgumentOutOfRangeException) { rejected.Add(name); return; }
    throw new InvalidOperationException($"Unexpected acceptance: {name}");
}

var report = new { k2 = args[0], probeAdapted = rows, k2Simulation = throws,
    f5Receipts = FromF5(args[2]),
    k2DirectRepeat = new[] { 200, first.HealthAfter, second.HealthAfter }, rejected };
var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
File.WriteAllText(args[1], json.Replace("\r\n", "\n") + "\n");
Console.WriteLine($"PASS {rows.Count} settlements, {throws.Count} timelines, {rejected.Count} guards. {args[1]}");

static void Check(bool ok, string name)
{
    if (!ok) throw new InvalidOperationException(name);
}

// F9 ST export contains paired life edges, not an uncapped request or a
// second receipt. Only the two observed nonlethal bands are checked here.
static void DashProbe(string revision, string receipts, string docs, string destination)
{
    static JsonElement Read(string file) => JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(file));
    var input = Read(receipts);
    var f6 = Read(Path.Combine(docs, "replay.json"));
    var templates = Read(Path.Combine(docs, "dash.json")).GetProperty("batchBothSeats");
    Check(input.GetProperty("image").GetString() == f6.GetProperty("imageSha256").GetString()!.ToUpperInvariant()
        && templates.GetArrayLength() == 4, "dash image or templates");
    var prior = f6.GetProperty("sessions").EnumerateArray().SelectMany(r => r.GetProperty("cycles").EnumerateArray())
        .Select(r => r.GetProperty("payment")).Where(r => r[1].GetInt32() is 1500 or 1279 && r[3].GetSingle() == 1)
        .Select(r => (r[1].GetInt32(), r[4].GetInt32())).ToHashSet();
    // F6 Route.Hit in this pinned image. DashComparison checks native HitID
    // against each Core acquisition but does not re-export the raw column.
    const int hitId = 1500;
    var matches = input.GetProperty("matches").EnumerateArray().ToArray();
    Check(matches.Length == 8, "incomplete dash matrix");
    int calls = 0, duplicates = 0, reacquired = 0;
    var result = new List<object>();
    foreach (var template in templates.EnumerateArray())
    foreach (int issuer in new[] { 0, 1 })
    {
        int edge = template.GetProperty("firstActive").GetInt32(), tap = template.GetProperty("tap").GetInt32();
        string name = $"dash-{edge}-{tap-292}-{issuer}";
        var match = matches.Single(r => r.GetProperty("name").GetString() == name);
        int receiver = 1-issuer;
        bool inside = template.GetProperty("inRange").GetBoolean();
        int count = inside ? 2 : 1;
        int attempts = inside ? template.GetProperty("activeIndex").GetInt32() : 3;
        var active = match.GetProperty("active");
        Check(match.GetProperty("issuer").GetInt32() == issuer && match.GetProperty("tap").GetInt32() == tap &&
            active.GetArrayLength() == attempts && match.GetProperty("operations").GetProperty("payments").GetInt32() == count,
            "dash template");
        for (int i = 0; i < attempts; i++)
        {
            var attempt = active[i];
            Check(attempt.GetProperty("t").GetInt32() == edge+i && attempt.GetProperty("elementAge").GetInt32() == i &&
                attempt.GetProperty("gap").GetDouble() == template.GetProperty("gap").GetDouble() &&
                attempt.GetProperty("immune").GetBoolean() == (edge+i < 375) &&
                attempt.GetProperty("acquired").GetBoolean() == (inside && edge+i == 375), "dash active window");
        }
        var contacts = match.GetProperty("contacts");
        var debits = match.GetProperty("debits");
        Check(contacts.GetArrayLength() == count && debits.GetArrayLength() == count, "dash payment count");
        var edges = match.GetProperty("receiverEdges").EnumerateArray().ToDictionary(r => r[0].GetInt32());
        var ledger = new HashSet<(int Contact, int Issuer, int Receiver, int Hit)>();
        int life = 1500;
        for (int i = 0; i < count; i++)
        {
            int contact = contacts[i].GetInt32(), frame = debits[i].GetInt32();
            var start = edges[contact];
            var paid = edges[frame];
            Check(contact == (i == 0 ? 94 : template.GetProperty("hit").GetInt32()) && frame == contact+102 &&
                start[1].GetInt32() == issuer && paid[1].GetInt32() == issuer &&
                start[2].GetInt32() == 1502 && paid[2].GetInt32() == 1502 &&
                start[3].GetInt32() == 0 && paid[3].GetInt32() == 102, "dash borrowed clock");
            int before = start[4].GetInt32(), after = paid[4].GetInt32(), damage = before-after;
            Check(before == life && after > 0 && prior.Contains((before, damage)), "dash paired loss");
            life = after;
            var neutral = Roster(issuer, 1m, 1m).SettleAttackDamage(issuer, receiver, before, damage);
            Check(neutral.HealthAfter == after && neutral.AppliedDamage == damage, "dash neutral");
            for (int pass = 0; pass < 2; pass++)
            {
                bool fresh = ledger.Add((contact, issuer, receiver, hitId));
                Check(fresh == (pass == 0), "dash duplicate on wrong pass");
                if (!fresh) { duplicates++; continue; }
                var scaled = Roster(issuer, 1.25m, .5m).SettleAttackDamage(issuer, receiver, before, damage);
                calls++;
                Check(scaled.AppliedDamage == (damage*5+4)/8 && scaled.HealthAfter == before-scaled.AppliedDamage,
                    "dash scale once");
                if (i != 0) reacquired++;
                result.Add(new { name, issuer, receiver, contact, hitId, frame, before, after, damage,
                    scaled = scaled.AppliedDamage, balance = scaled.HealthAfter });
            }
        }
        Check(match.GetProperty("life").GetInt32() == life, "unaccounted dash damage");
    }
    Check((calls, duplicates, reacquired) == (12, 12, 4), "dash totals");
    var report = new { k2 = revision, independentBefore = true, outgoing = 1.25m, incoming = .5m,
        pairs = matches.Length, calls, duplicateKeys = duplicates, reacquired, result };
    File.WriteAllText(destination, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }) + "\n");
}

// The F9 export carries both the live debit and the result of advancing a
// restored session. Reject missing transactions before calling K2 at all.
static void RepeatProbe(string revision, string receipts, string evidence, string destination)
{
    var export = JsonNode.Parse(File.ReadAllBytes(receipts))!;
    var observed = JsonNode.Parse(File.ReadAllBytes(evidence))!;
    var expected = observed["bothSeats"]!.AsObject();

    void Validate(JsonNode input)
    {
        Check(JsonNode.DeepEquals(input["image"], observed["imageSha256"]), "F9 image");
        var seats = new HashSet<(string, int)>();
        int payments = 0;
        foreach (var row in input["rows"]!.AsArray())
        {
            var name = row!["name"]!.GetValue<string>();
            int a = row["issuer"]!.GetValue<int>(), b = row["receiver"]!.GetValue<int>();
            Check(a is 0 or 1 && b == 1-a && expected.ContainsKey(name) && seats.Add((name, a)), "F9 identity");
            var facts = expected[name]!["cycles"]!.AsArray();
            var entries = row["settlements"]!.AsArray();
            Check(facts.Count == entries.Count, "F9 missing or extra payment");
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i]!;
                var fact = facts[i]!;
                var debit = entry["debit"]!;
                int round = entry["round"]!.GetValue<int>();
                // The two-round observer counts continuously. The second
                // round first becomes playable at its absolute tick 709.
                int offset = round == 2 ? 709 : 0;
                int contact = entry["contact"]!.GetValue<int>();
                int frame = debit["Frame"]!.GetValue<int>();
                int before = debit["Before"]!.GetValue<int>();
                int damage = debit["Damage"]!.GetValue<int>();
                Check(round == fact["round"]!.GetValue<int>() && contact == fact["hit"]!.GetValue<int>() - offset &&
                      frame == fact["paid"]!.GetValue<int>() - offset && frame == contact+50 &&
                      entry["hitId"]!.GetValue<int>() == fact["hitId"]!.GetValue<int>(), "F9 acquisition");
                // Only the three defense bands observed in the paired F9 inputs.
                float rate = before switch
                {
                    >= 1000 => 1f,
                    >= 111 and < 222 => .52f,
                    >= 10 and < 111 => .48f,
                    _ => 0
                };
                float defense = debit["Defense"]!.GetValue<float>();
                int request = debit["Request"]!.GetValue<int>();
                Check(before == fact["before"]!.GetValue<int>() && request == -187 && rate > 0 &&
                      defense == 100f * (1f / rate) / 100f && damage == fact["loss"]!.GetValue<int>() &&
                      before-damage == fact["after"]!.GetValue<int>() &&
                      Math.Min(before, Native(request, defense, false)) == damage, "F9 unscaled payment");
                Check(JsonNode.DeepEquals(debit, entry["restored"]), "F9 replay differs");
                payments++;
            }
        }
        Check(seats.Count == expected.Count*2 && seats.Count == 24 && payments == 52, "F9 incomplete matrix");
    }

    Validate(export);
    var rejected = new List<string>();
    void Tamper(string label, string reason, Action<JsonArray> edit)
    {
        var copy = export.DeepClone();
        var trials = copy["rows"]!.AsArray();
        var rematch = trials.Single(r => r!["name"]!.GetValue<string>() == "rematch" &&
            r["issuer"]!.GetValue<int>() == 0)!;
        edit(rematch["settlements"]!.AsArray());
        try { Validate(copy); }
        catch (InvalidOperationException ex) when (ex.Message == reason) { rejected.Add(label); return; }
        throw new InvalidOperationException("Accepted modified F9 receipt");
    }
    Tamper("missing", "F9 missing or extra payment", s => s.RemoveAt(1));
    Tamper("duplicate", "F9 missing or extra payment", s => s.Add(s[1]!.DeepClone()));
    Tamper("oldRound", "F9 acquisition", s => s[2]!["round"] = 1);
    Tamper("oldContact", "F9 acquisition", s => s[1]!["contact"] = 51);
    Tamper("wrongId", "F9 acquisition", s => s[1]!["hitId"] = 1);
    Tamper("scaledInput", "F9 unscaled payment", s => s[0]!["debit"]!["Damage"] = 61);
    Tamper("changedDefense", "F9 unscaled payment", s => s[0]!["debit"]!["Defense"] = 1f);
    Tamper("changedReplay", "F9 replay differs", s => s[1]!["restored"]!["Damage"] = 0);

    int calls = 0, replays = 0, newRounds = 0, recaptures = 0;
    var result = new List<object>();
    foreach (var row in export["rows"]!.AsArray().OrderBy(r => r!["name"]!.GetValue<string>(), StringComparer.Ordinal)
                 .ThenBy(r => r!["issuer"]!.GetValue<int>()))
    {
        var name = row!["name"]!.GetValue<string>();
        int issuer = row["issuer"]!.GetValue<int>(), receiver = row["receiver"]!.GetValue<int>();
        var roster = Roster(issuer, 1.25m, .5m);
        var ledger = new Dictionary<(int Round, int Contact, int Issuer, int Receiver, int Hit, int Op), JsonNode>();
        var trials = new List<object>();
        foreach (var entry in row["settlements"]!.AsArray())
        {
            int round = entry!["round"]!.GetValue<int>(), contact = entry["contact"]!.GetValue<int>();
            int hitId = entry["hitId"]!.GetValue<int>();
            var key = (round, contact, issuer, receiver, hitId, 0);
            if (ledger.ContainsKey((round-1, contact, issuer, receiver, hitId, 0))) newRounds++;
            if (ledger.Keys.Any(k => k.Round == round && k.Hit == hitId && k.Contact != contact)) recaptures++;
            foreach (string source in new[] { "debit", "restored" })
            {
                // K2 is stateless. The ledger spans every round of this
                // one match and discards only a proven identical replay.
                var debit = entry[source]!;
                bool fresh = ledger.TryAdd(key, debit);
                Check(fresh == (source == "debit"), "F9 duplicate on wrong pass");
                if (!fresh)
                {
                    Check(JsonNode.DeepEquals(ledger[key], debit), "F9 conflicting duplicate");
                    replays++;
                    continue;
                }
                int before = debit["Before"]!.GetValue<int>();
                int native = Native(debit["Request"]!.GetValue<int>(), debit["Defense"]!.GetValue<float>(), false);
                var settled = roster.SettleAttackDamage(issuer, receiver, before, native);
                int expectedDamage = Math.Min(before, (native*5+4)/8);
                Check(settled.AppliedDamage == expectedDamage && settled.HealthAfter == before-expectedDamage,
                    "F9 scale or life cap");
                calls++;
                trials.Add(new { round, contact, hitId, before, native, scaled = settled.AppliedDamage,
                    balance = settled.HealthAfter });
            }
        }
        result.Add(new { name, issuer, receiver, trials });
    }
    Check((calls, replays, newRounds, recaptures) == (52, 52, 4, 26), "F9 ledger coverage");
    var report = new { k2 = revision, independentBefore = true, outgoing = 1.25m, incoming = .5m,
        calls, replays, newRounds, recaptures, rejected, result };
    File.WriteAllText(destination, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }) + "\n");
}

// Consume only the exported numeric facts from F5. No source or assembly
// from either simulator crosses the boundary. The ledger is probe-local.
static List<object> FromF5(string path)
{
    var matches = JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(path)).GetProperty("matches");
    var result = new List<object>();
    foreach (var match in matches.EnumerateArray())
    {
        string name = match.GetProperty("name").GetString()!;
        var debited = new HashSet<(int Round, int Acquisition, int Issuer, int Receiver, int HitId, int Op)>();
        foreach (var edge in match.GetProperty("edges").EnumerateArray())
        {
            var row = edge.GetProperty("payment");
            if (row.ValueKind == JsonValueKind.Null) continue;
            var g = row.GetProperty("Contact");
            int issuer = g.GetProperty("Issuer").GetInt32();
            int receiver = g.GetProperty("Receiver").GetInt32();
            int before = g.GetProperty("Before").GetInt32();
            int frame = row.GetProperty("Frame").GetInt32();
            int native = row.GetProperty("NativeDamage").GetInt32();
            int reserve = row.GetProperty("Kill").GetBoolean() ? 0 : 1;
            var key = (g.GetProperty("Round").GetInt32(), g.GetProperty("Frame").GetInt32(),
                issuer, receiver, g.GetProperty("HitId").GetInt32(), row.GetProperty("Operation").GetInt32());
            Check(frame == edge.GetProperty("frame").GetInt32() && issuer == 1-receiver &&
                native == Native(row.GetProperty("Request").GetInt32(),
                    row.GetProperty("Defense").GetInt32() / 100f, false), "F5 source amount");
            Check(debited.Add(key), "duplicate F5 receipt in export");
            var normal = Roster(issuer, 1, 1).SettleAttackDamage(issuer, receiver, before - reserve, native);
            Check(normal.AppliedDamage == row.GetProperty("Applied").GetInt32() &&
                normal.HealthAfter + reserve == row.GetProperty("After").GetInt32() &&
                normal.HealthAfter + reserve == edge.GetProperty("life")[receiver].GetInt32(), "neutral F5/K2");
            var half = Roster(issuer, .5m, 1).SettleAttackDamage(issuer, receiver, before - reserve, native);
            Check(half.AppliedDamage == Math.Min(before - reserve, (native+1)/2) &&
                !debited.Add(key), "one scale and one logical payment");
            result.Add(new { name, frame, issuer, receiver, before, native, reserve,
                normal = normal.AppliedDamage, half = half.AppliedDamage });
        }
        Check(debited.Count == match.GetProperty("payments").GetInt32(), "missing payment receipts");
    }
    Check(matches.GetArrayLength() == 10 && result.Count == 12, "incomplete F5 pair matrix");
    return result;
}

// Test-only adapter for a negative, non-absolute request. No source evaluator is present in K2.
static int Native(int request, float defense, bool absolute)
{
    if (absolute || request >= 0 || !float.IsFinite(defense) || defense <= 0)
        throw new ArgumentOutOfRangeException(nameof(request));
    double amount = Math.Clamp(-(double)request / defense, 1, int.MaxValue);
    return (int)Math.Round(amount, MidpointRounding.AwayFromZero);
}

static FightRoster Roster(int attacker, decimal outgoing, decimal incoming, MoveDefinition? move = null)
{
    DynamicDamageRules Rules(DamageRatio defense) =>
        new(DamageRatio.One, DamageRatio.One, defense, DamageRatio.One, 0, 0);
    // Deliberately different reverse multipliers detect a mistaken seat.
    var a = new FighterDefinition("Copper", move is null ? [] : [new CommandDefinition("Palm", [], InputBits.LightPunch)],
        move is null ? [] : [move], damageRules: Rules(DamageRatio.One),
        outgoingDamageMultiplier: outgoing, incomingDamageMultiplier: 3m);
    var b = new FighterDefinition("Marble", [], [], damageRules: Rules(new(13, 25)),
        outgoingDamageMultiplier: 4m, incomingDamageMultiplier: incoming);
    return attacker == 0 ? new(a, b) : new(b, a);
}

static object Timeline(int attacker)
{
    int defender = 1 - attacker;
    var timeline = new ThrowTimeline(6, 0, [new ThrowBindSegment(0, 5, 38, 0)],
        [new ThrowDamageEvent(2, new(221, 221, false, false)),
         new ThrowDamageEvent(4, new(100, 100, false, false))],
        new ThrowRelease(2, 5, 1, 3, 2), "Lock", "Drop", "Palm");
    var roster = Roster(attacker, 1.25m, .5m, new MoveDefinition("Loop", "Palm", 1, 1, 10,
        throws: [new ThrowDefinition("Circle", 64, techable: false, timeline: timeline)]));

    BattleStepResult[] Run(int life, bool protect, int count)
    {
        var fighters = new[] { FighterState.Create(0, 1500, -26, Facing.Right),
            FighterState.Create(1, 1500, 26, Facing.Left) };
        fighters[defender] = fighters[defender] with { Health = life };
        var state = new BattleState(0, fighters, BattleState.CurrentStateVersion);
        var sim = new BattleSimulation(roster, training: protect ? new TrainingRules { PreventKnockout = true } : null);
        var steps = new List<BattleStepResult>();
        for (int i = 0; i < count; ++i)
        {
            var key = i == 0 ? InputBits.LightPunch : InputBits.None;
            var pad = attacker == 0 ? new FrameInput(i, key, 0) : new FrameInput(i, 0, key);
            var step = sim.Step(state, pad);
            steps.Add(step);
            state = step.State;
        }
        return steps.ToArray();
    }

    var steps = Run(200, false, 10);
    var events = steps.SelectMany(s => s.Events).ToArray();
    var debits = events.Where(e => e.Type == BattleEventType.ThrowDamage).ToArray();
    Check(events.Single(e => e.Type == BattleEventType.ThrowHit).Amount == 0 &&
        events.Count(e => e.Type == BattleEventType.ThrowRelease) == 1 &&
        debits.All(e => e.SourceFighterId == attacker && e.TargetFighterId == defender) &&
        debits.Select(e => e.Amount).SequenceEqual([72, 33]) &&
        steps[3].State.ThrowLock?.DamageMask == 1 && steps[5].State.ThrowLock?.DamageMask == 3 &&
        steps[7].State.ThrowLock == null && steps[^1].State.Fighter(defender).Health == 95, "timeline");

    int comparisons = 0;
    foreach (var cut in steps[..^1])
    {
        var s = cut.State;
        var copy = new BattleState(s.Frame, s.Fighters, s.StateVersion, s.Round, throwLock: s.ThrowLock);
        var replay = new BattleSimulation(roster);
        foreach (var expected in steps[s.Frame..])
        {
            var actual = replay.Step(copy, expected.Input);
            copy = actual.State;
            Check(copy.Frame == expected.State.Frame && copy.Fighters.SequenceEqual(expected.State.Fighters) &&
                copy.ThrowLock == expected.State.ThrowLock && copy.Round == expected.State.Round &&
                actual.Events.SequenceEqual(expected.Events), $"restore {s.Frame}, frame {copy.Frame}");
            comparisons++;
        }
    }

    // Diagnostic only. A raw K2 ThrowLock validates the bit range, not payment history.
    int Revisit(int mask)
    {
        var paid = steps[3].State;
        var prior = new BattleState(paid.Frame, paid.Fighters, paid.StateVersion,
            throwLock: paid.ThrowLock! with { Tick = 1, DamageMask = mask });
        var next = new BattleSimulation(roster).Step(prior, FrameInput.Empty(prior.Frame));
        return next.Events.Where(e => e.Type == BattleEventType.ThrowDamage).Sum(e => e.Amount);
    }
    int retainedMask = Revisit(1), clearedMask = Revisit(0);
    Check(retainedMask == 0 && clearedMask == 72, "mask boundary");

    int lethal = Run(2, false, 4)[^1].State.Fighter(defender).Health;
    var protect = Run(2, true, 4)[^1];
    int reported = protect.Events.Single(e => e.Type == BattleEventType.ThrowDamage).Amount;
    int protectedLife = protect.State.Fighter(defender).Health;
    Check((lethal, reported, protectedLife) == (0, 2, 1), "training vs no-kill");

    return new { attacker, defender, outgoing = 1.25m, incoming = .5m, defenseRatio = "13/25",
        frames = steps.Select(s => new { frame = s.FrameBefore, tick = s.State.ThrowLock?.Tick,
            mask = s.State.ThrowLock?.DamageMask, life = s.State.Fighter(defender).Health,
            events = s.Events.Where(e => e.Type is BattleEventType.ThrowHit or BattleEventType.ThrowDamage or
                BattleEventType.ThrowRelease).Select(e => new { type = e.Type.ToString(), amount = e.Amount }) }),
        restoredCuts = steps.Length - 1, comparisons, revisit = new { retainedMask, clearedMask },
        lifeTwo = new { after = lethal, trainingEvent = reported, trainingAfter = protectedLife } };
}
