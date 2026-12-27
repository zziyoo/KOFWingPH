using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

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
