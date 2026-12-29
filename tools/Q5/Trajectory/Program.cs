using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.O2;

// The original P report calls 20 the default. Q5's unmodified O2 roster
// must run with zero rise. Keep P's field names only inside its comparison.
if (args.Length is not (3 or 4))
    throw new ArgumentException("Trajectory <repo> <record.bin> [P-replay.json] <new-report.json>");
var root = Path.GetFullPath(args[0]);
var reference = args.Length == 4 ? args[2] : Path.Combine(root, "docs/guard-counter-airtech/replay.json");
string evidence = File.ReadAllText(reference).ReplaceLineEndings("\n");
string pSha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(evidence)));
if (pSha != "3B92C8B5ADE74A2FDFCD9A5AA21E8A6CD171FF34A00471DD4013D5A4A5583123")
    throw new InvalidDataException("Expected P 7130432f trajectory evidence (LF).");
var expected = JsonNode.Parse(evidence)!;
using var tape = new BinaryReader(File.OpenRead(args[1]));
var baselineSha256 = Convert.ToHexString(SHA256.HashData(tape.BaseStream));
if (baselineSha256 != (string?)expected["summary"]!["baselineSha256"])
    throw new InvalidDataException("Unexpected O2 roster tape.");
tape.BaseStream.Position = 0;

var data = Path.Combine(root, "data");
using var roster = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(data, "roster.json")));
var fighters = roster.RootElement.GetProperty("characters").EnumerateArray()
    .Select(c => Path.Combine(root, c.GetProperty("fighterPath").GetString()!["res://".Length..]))
    .Concat(Directory.GetFiles(Path.Combine(data, "fighters"), "*.json").Order(StringComparer.Ordinal))
    .Select(Load).ToArray();

static (FighterDefinition Zero, FighterDefinition Raised) Load(string path)
{
    var text = File.ReadAllText(path);
    var zero = FighterDataLoader.LoadDocument(text, path).Definition;
    var edited = JsonNode.Parse(text)!;
    var movement = edited["movement"]!.AsObject();
    if (movement.ContainsKey("automaticAirTechRise") || zero.Movement.AutomaticAirTechRise != 0)
        throw new InvalidDataException($"Expected the unconfigured zero-rise O2 roster for {zero.FighterId}.");
    movement.Add("automaticAirTechRise", new JsonObject { ["numerator"] = 20, ["denominator"] = 1 });
    var raised = FighterDataLoader.LoadDocument(edited.ToJsonString(), path).Definition;
    if (raised.Movement.AutomaticAirTechRise != 20)
        throw new InvalidDataException($"Explicit rise was ignored for {zero.FighterId}.");
    return (zero, raised);
}

int exact = 0, prefix = 0, p1 = 0, p2 = 0;
var rounds = new List<object>();
var firstDifferences = new List<object>();
// Ordered Hit / ProjectileHit streams on 2899adfc, including non-counters.
// The only live differences are the four verified MAX interruptions per path.
var zero = new Totals(
    "7E6C1200A7DB6075CE9F2A2D8FD81543FDE65086E70FED8A33A19E9B4B04F148",
    "5B1BD85876BF28A065050B75B757762E47F8F50A15D0B4038DD4C63D9C8D4384");
var raised = new Totals(
    "7DBD2B7B28C00A0F5645D7BF4E1CC3CB26D68D2D945C4DAD31ABCE3521846466",
    "BE83D051CF0BD116276F06F311A66F7C8C13803EC123792CAB680814DA40D635");
foreach (bool playerRules in new[] { false, true })
foreach (var first in fighters)
foreach (var second in fighters)
{
    string label = $"{first.Zero.FighterId}/{second.Zero.FighterId}/playerRules={playerRules}";
    if (tape.ReadString() != label) throw new InvalidDataException(label);
    var original = new Duel(first.Zero, second.Zero, playerRules, zero, label);
    var lifted = new Duel(first.Raised, second.Raised, playerRules, raised, label);
    int? firstTech = null, firstDifference = null, firstAiDifference = null;
    var differences = new List<object>();
    while (!original.Finished || !lifted.Finished)
    {
        var before = lifted.State;
        var a = original.Next();
        var b = lifted.Next();
        if (a != null)
        {
            var input = new FrameInput(a.FrameBefore, (InputBits)tape.ReadUInt16(), (InputBits)tape.ReadUInt16());
            if (a.Input != input || !original.Hash.AsSpan().SequenceEqual(tape.ReadBytes(32)))
                throw new InvalidDataException($"O2 input or step mismatch {label} F{a.FrameBefore}.");
        }
        if (a == null || b == null)
        {
            if (firstDifference == null) throw new InvalidDataException($"Premature finish {label}.");
            continue;
        }
        if (a.Input != b.Input) firstAiDifference ??= a.FrameBefore;
        if (firstDifference != null) continue;
        if (firstAiDifference != null || !a.Events.SequenceEqual(b.Events))
            throw new InvalidDataException($"Input or event changed before the fork {label} F{a.FrameBefore}.");
        bool Entered(int seat) => before.Fighter(seat).RecoveryAfterHit.AutomaticAirTechTicks == 0 &&
            b.State.Fighter(seat).RecoveryAfterHit.AutomaticAirTechTicks == 1;
        if (Entered(0) || Entered(1)) firstTech ??= a.FrameBefore;
        if (original.Hash.AsSpan().SequenceEqual(lifted.Hash))
        {
            prefix++;
            continue;
        }
        if (!playerRules || firstTech != a.FrameBefore)
            throw new InvalidDataException($"Unexpected first difference {label} F{a.FrameBefore}.");

        // Change only the diagnostic JSON copy. Neither simulator receives
        // adjusted state, recorded inputs, or the other side's AI decisions.
        var adjusted = JsonSerializer.SerializeToNode(b, lifted.Options)!;
        var states = adjusted["<State>k__BackingField"]!["<Fighters>k__BackingField"]!;
        for (int seat = 0; seat < 2; seat++)
        {
            if (!Entered(seat)) continue;
            var oldVy = a.State.Fighter(seat).VelocityY.RawValue;
            var f = b.State.Fighter(seat);
            var newVy = f.VelocityY.RawValue;
            if (oldVy == newVy) continue;
            if (newVy <= 0) throw new InvalidDataException($"No rise {label} F{a.FrameBefore}.");
            if (seat == 0) p1++; else p2++;
            differences.Add(new { seat = seat + 1, oldVy, newVy,
                y = f.PositionY.RawValue, hitstop = f.HitstopRemainingFrames });
            states[seat]!["<VelocityY>k__BackingField"]!["<RawValue>k__BackingField"] = oldVy;
        }
        var corrected = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(adjusted));
        if (differences.Count == 0 || !original.Hash.AsSpan().SequenceEqual(corrected))
            throw new InvalidDataException($"First difference beyond vertical velocity {label} F{a.FrameBefore}.");
        firstDifference = a.FrameBefore;
    }
    string category = firstDifference == null ? "exact" : "automatic-air-tech-velocity-only";
    var row = new { label, category, firstTech, firstDifference, differences, firstAiDifference,
        baselineFrames = original.State.Frame, defaultFrames = lifted.State.Frame,
        baselineEnd = original.State.Round.Reason.ToString(), defaultEnd = lifted.State.Round.Reason.ToString() };
    rounds.Add(row);
    if (firstDifference == null) exact++;
    else firstDifferences.Add(row);
}
if (tape.BaseStream.Position != tape.BaseStream.Length) throw new InvalidDataException("Unconsumed O2 tape.");
var summary = new { baselineSha256, fighters = fighters.Length, rounds = rounds.Count, exact,
    automaticRise = firstDifferences.Count, mismatchedP1 = p1, mismatchedP2 = p2,
    verifiedDefaultPrefixFrames = prefix, verifiedO2PathFrames = zero.Frames, defaultFrames = raised.Frames,
    defaultCounterEvents = raised.HistoricalCounters };
if (!JsonNode.DeepEquals(expected["summary"], JsonSerializer.SerializeToNode(summary)) ||
    !JsonNode.DeepEquals(expected["firstDifferences"], JsonSerializer.SerializeToNode(firstDifferences)))
    throw new InvalidDataException($"P trajectory differs: {JsonSerializer.Serialize(new { summary, firstDifferences })}");
// Q6 pins every byte of the Q5 file, including P's definition of Active. Keep
// both inventories visible and independently check the live one on both paths.
var live = new { zeroRise = zero.LiveReport(), explicitRise = raised.LiveReport() };
var options = new JsonSerializerOptions { WriteIndented = true };
using var output = File.Open(args[^1], FileMode.CreateNew, FileAccess.Write);
using var current = File.Open(args[^1] + ".live.json", FileMode.CreateNew, FileAccess.Write);
JsonSerializer.Serialize(current, live, options);
JsonSerializer.Serialize(output, new { pEvidenceSha256Lf = pSha, summary, firstDifferences,
    zeroRise = zero.HistoricalReport(0), explicitRise = raised.HistoricalReport(20), rounds }, options);
Console.WriteLine($"Live counters and MAX interruptions: {args[^1]}.live.json");
Console.WriteLine(JsonSerializer.Serialize(summary));

sealed class Duel
{
    private readonly BattleSimulation simulation;
    private readonly AiInputSource ai;
    private readonly Totals totals;
    private readonly string label;
    public JsonSerializerOptions Options { get; }
    public BattleState State { get; private set; }
    public bool Finished => State.Round.IsFinished;
    public byte[] Hash { get; private set; } = [];

    public Duel(FighterDefinition a, FighterDefinition b, bool playerRules, Totals totals, string label)
    {
        this.totals = totals;
        this.label = label;
        var pair = new FightRoster(a, b, usePlayerRecoveryRules: playerRules);
        Options = ReplayV29.ForRoster(pair);
        simulation = new BattleSimulation(pair, playRoundEndOutro: playerRules);
        var initial = BattleState.CreateDefault();
        State = new BattleState(0, initial.Fighters, initial.StateVersion,
            roundTimerRemainingFrames: 99 * BattleCoreInfo.LogicFrameRate);
        var expert = AiDifficultyProfile.For(AiDifficulty.Expert);
        ai = new AiInputSource(() => State, pair, new InputBuffer(), new AiController(expert, AiTactic.Offensive),
            new AiController(expert), playerRules ? 42u : 7u);
    }

    public BattleStepResult? Next()
    {
        if (Finished) return null;
        if (State.Frame >= 12000) throw new InvalidDataException("Missing terminal frame.");
        var input = ai.Prepare(State.Frame);
        var step = simulation.Step(State, input);
        ai.Commit(input);
        totals.Record(label, State, step);
        State = step.State;
        Hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(step, Options));
        return step;
    }
}

sealed class Totals(string expectedHistory, string expectedLive)
{
    public int Frames { get; private set; }
    public SortedDictionary<string, int> HistoricalCounters { get; } = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, int> live = new(StringComparer.Ordinal);
    private readonly List<object> interruptedMax = new();
    private readonly StringBuilder historicalHits = new(), liveHits = new();
    private readonly SortedDictionary<string, int> events = new(StringComparer.Ordinal);

    public void Record(string label, BattleState before, BattleStepResult step)
    {
        Frames++;
        foreach (var e in step.Events)
        {
            string kind = e.Type.ToString();
            events[kind] = events.GetValueOrDefault(kind) + 1;
            if (e.Type is not (BattleEventType.Hit or BattleEventType.ProjectileHit))
            {
                if (e.CounterHit) throw new InvalidDataException($"Counter on {kind} {label} F{e.Frame}.");
                continue;
            }
            if (e.CounterPhase is not (CounterHitPhase.None or CounterHitPhase.Startup or CounterHitPhase.Active) ||
                e.SourceFighterId is not (0 or 1) || e.TargetFighterId != 1 - e.SourceFighterId)
                throw new InvalidDataException($"Invalid counter metadata {label} F{e.Frame}.");

            var target = before.Fighter(e.TargetFighterId);
            var oldPhase = e.CounterPhase;
            // In the frozen roster an unarmed MAX is vulnerable after the flash.
            // Only the historical witness counts hits strictly inside its Active
            // phase. Check the actual pre-contact pose, never adjust a simulation
            // event or infer missing hits by subtracting the expected totals.
            if (e.Type == BattleEventType.Hit && target is
                { MoveId: "TerryMaxActivate750", LogicState: FighterLogicState.Active,
                  PhaseRemainingFrames: > 1, HitstopRemainingFrames: 0 })
            {
                if (e.CounterHit)
                    throw new InvalidDataException($"Counter on MAX activation {label} F{e.Frame}.");
                interruptedMax.Add(new { label, e.Frame, e.EventId, e.SourceFighterId, e.MoveId, e.Amount,
                    previousMoveTick = target.MoveElapsedFrames });
                oldPhase = CounterHitPhase.Active;
            }
            // Include identity and victim pose so even a same-seat, same-phase
            // swap between two contacts cannot hide behind the aggregate totals.
            string row = FormattableString.Invariant(
                $"{label}|{e.Frame}|{e.EventId}|{e.SourceFighterId}|{kind}|{e.Amount}|{e.MoveId}|{target.MoveId}|{target.LogicState}|{target.MoveElapsedFrames}|");
            liveHits.Append(row).Append(e.CounterPhase).Append('\n');
            historicalHits.Append(row).Append(oldPhase).Append('\n');
            Count(live, e.CounterPhase);
            Count(HistoricalCounters, oldPhase);

            void Count(SortedDictionary<string, int> counts, CounterHitPhase phase)
            {
                if (phase == CounterHitPhase.None) return;
                string key = $"{kind}.{phase}.P{1 + e.SourceFighterId}";
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }
        }
    }

    public object LiveReport()
    {
        static string Digest(StringBuilder rows) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rows.ToString())));
        string historicalSha256 = Digest(historicalHits), liveSha256 = Digest(liveHits);
        if (historicalSha256 != expectedHistory || liveSha256 != expectedLive || interruptedMax.Count != 4)
            throw new InvalidDataException($"Unexpected hit stream: {historicalSha256}/{liveSha256}, MAX: {JsonSerializer.Serialize(interruptedMax)}");
        return new { counters = live.Values.Sum(), counterEvents = live, historicalSha256, liveSha256, interruptedMax };
    }

    public object HistoricalReport(int rise) => new { rise, frames = Frames, events = events.Values.Sum(),
        eventsByType = events, counters = HistoricalCounters.Values.Sum(), counterEvents = HistoricalCounters };
}
