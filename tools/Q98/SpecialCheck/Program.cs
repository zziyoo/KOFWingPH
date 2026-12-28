using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Reuse this gate unchanged on the older entry by default. The optional
// newer authority also accepts the opposite owner's down-back prefix.
bool withPause = args.LastOrDefault() == "--with-pause";
if (withPause) args = args[..^1];
if (args.Length is < 2 or > 3)
    throw new ArgumentException("SpecialCheck PRIVATE_PRODUCTS PRIVATE_LOGS [--seat0 | --seat1 | --follow | filter] [--with-pause]");

bool coreOnly=args[1]=="--core-only";
if(coreOnly)Console.WriteLine("Core-only Q98 rehearsal; native comparator not run.");

string[] names =
[
    "battle", "root", "motion", "mixed", "peer", "session", "roll", "match", "knockout", "victory",
    "jump", "air", "owned_ko", "peer_victory", "commands", "normals", "crouch", "special", "grapple", "recovery"
];
if (withPause) names = [..names, "throw", "flight", "landing"];
var files = names.Select(name => File.ReadAllBytes(Path.Combine(args[0], name + ".json"))).ToArray();
var stage = new StageDefinition(-160, 160, 0, 0);
BattleSimulation Host(int z) => BattleSimulation.ForMixedOwnedBattle(withPause ?
    SourceActualNeutralProgram.ParsePauseSession(
        files[0], files[1], files[2], files[3], files[4], files[5], files[6], files[7], files[8], files[9],
        files[10], files[11], files[12], files[13], files[14], files[15], files[16], files[17], files[18],
        files[19], files[20], files[21], files[22]) :
    SourceActualNeutralProgram.ParseSpecialSession(
    files[0], files[1], files[2], files[3], files[4], files[5], files[6], files[7], files[8], files[9],
    files[10], files[11], files[12], files[13], files[14], files[15], files[16], files[17], files[18], files[19]),
    z, stage);

// The test inputs and coverage are independent of both the available log
// directory entries and the native observations. The last two cases enter
// a different receiver path. Check its first unlinked collision separately.
(string Mode, int Gap, string Guard, int RejectedState)[] cases =
[
    ("direct", 70, "none", 0), ("cancel", 70, "none", 0), ("direct", 125, "none", 0),
    ("direct", 50, "h48", 0), ("direct", 70, "h48", 0), ("cancel", 70, "h48", 0),
    ("cancel", 70, "l48", 0), ("early", 70, "none", 0), ("late", 70, "none", 0),
    ("dir", 70, "none", 0), ("direct", 100, "none", 5000), ("direct", 70, "l48", 5010)
];

static FrameInput Input(int z, string mode, string guard, int tick, bool follow)
{
    // Forward for Krizalid is back for Zero. All directional input finishes
    // before the throw can reverse either facing.
    var forward = z == 0 ? InputBits.Left : InputBits.Right;
    int edge = mode switch
    {
        "direct" => 212, "early" => 219, "cancel" or "dir" => 222, "late" => 223,
        _ => throw new ArgumentException("Unknown command mode.")
    };
    var attack = (tick - edge) switch
    {
        -3 => InputBits.Down,
        -2 => InputBits.Down | forward,
        -1 => forward,
        0 when mode != "dir" => InputBits.LightKick,
        _ => InputBits.None
    };
    if (mode != "direct" && tick == 209) attack = InputBits.LightKick;
    int start = mode == "direct" ? 212 : 209;
    var defense = InputBits.None;
    if (guard != "none" && tick >= start && tick < start + 48)
    {
        defense = forward;
        if (guard == "l48" && tick > start) defense |= InputBits.Down;
    }
    // Source Turn placed Krizalid behind Zero, reversing the initial facing.
    if (follow && tick is >=396 and <400) attack = z == 0 ? InputBits.Right : InputBits.Left;
    if (follow && tick == 402) attack = InputBits.LightPunch;
    return z == 0 ? new(tick, defense, attack) : new(tick, attack, defense);
}

static string Rejection(BattleSimulation host, BattleState before, FrameInput input)
{
    try { host.Step(before, input); }
    catch (ArgumentException ex) { return ex.Message; }
    throw new InvalidDataException("Expected the unlinked receiver to reject the special contact.");
}

static void CheckBoundary(string path, int tick, int first)
{
    string Field(int at, string field) => File.ReadLines(path)
        .Single(s => s.StartsWith($"Q80 {at} ", StringComparison.Ordinal))
        .Split(' ').Single(s => s.StartsWith(field + "=", StringComparison.Ordinal)).Split('=')[1];
    if (!Field(tick, "A").StartsWith($"{first}/0/", StringComparison.Ordinal) ||
        !Field(255, "A").StartsWith("1011/0/", StringComparison.Ordinal) || Field(272, "anim7050") != "1")
        throw new InvalidDataException("Wrong native receiver boundary.");
}

int? seatOnly = args.Length == 3 && args[2] is "--seat0" or "--seat1" ? args[2][^1] - '0' : null;
bool follow = args.Length == 3 && args[2] == "--follow";
int frames = follow ? 461 : 420;
string? filter = args.Length == 3 && seatOnly == null && !follow ? args[2] : null;
int passed = 0, rejected = 0, failures = 0, checks = 0, prefixChecks = 0, replayed = 0;
int negatives = 0, coreSounds = 0, nativeSounds = 0, soundDifferences = 0;
foreach (int z in new[] { 0, 1 })
{
    if (seatOnly.HasValue && z != seatOnly) continue;
    var simulation = Host(z);
    var replay = Host(z);
    if (filter == null && !follow)
    {
        var old = BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParseGroundNormalSession(
            files[0], files[1], files[2], files[3], files[4], files[5], files[6], files[7], files[8], files[9],
            files[10], files[11], files[12], files[13], files[14], files[15], files[16]), z, stage);
        foreach (var (writer, reader) in new[]{(old,simulation),(simulation,old)})
        {
            var snap=BattleCheckpoint.Write(writer.CreateOwnedBattleStart(-35,35,1));
            Negative.Reject(()=>reader.Step(BattleCheckpoint.Read(snap),FrameInput.Empty(0)),"wrong session");
            negatives++;
        }
        foreach (int id in new[]{17,18,19})
        {
            files[id][^1]^=1;
            try { Negative.Reject(()=>Host(z),"mutated product "+names[id]); negatives++; }
            finally { files[id][^1]^=1; }
        }
    }
    foreach (var (mode, gap, guard, first) in cases)
    {
        if (follow && (gap != 70 || guard != "none" || mode is not ("direct" or "cancel"))) continue;
        string name = $"kriz-{z}-{mode}-{gap}-{guard}";
        if (filter != null && !name.Contains(filter, StringComparison.Ordinal)) continue;
        string path = Path.Combine(args[1], name + ".log");
        int tick = 0;
        try
        {
            var native = coreOnly?null:new Native(path, z);
            var state = simulation.CreateOwnedBattleStart(-(gap / 2), gap - gap / 2, 1);
            for (; tick < frames; tick++)
            {
                var input = Input(z, mode, guard, tick, follow);
                if (first != 0 && tick == 242)
                {
                    var prior = BattleCheckpoint.Write(state);
                    string reason = Rejection(simulation, state, input);
                    if (reason != "Unlinked special hit or alternate transfer." ||
                        reason != Rejection(replay, BattleCheckpoint.Read(prior), input) ||
                        !prior.SequenceEqual(BattleCheckpoint.Write(state)))
                        throw new InvalidDataException("Non-deterministic rejection or modified source checkpoint.");
                    if(!coreOnly)CheckBoundary(path, tick, first);
                    Console.WriteLine($"rejected {name} t={tick} native={first} reason={reason}");
                    prefixChecks += native?.Checks??0;
                    rejected++;
                    break;
                }
                if (!follow && mode == "direct" && gap == 70 && guard == "none" && tick == 209)
                    negatives += Negative.CheckReverseMotion(replay, state, z, withPause);
                if (!follow && mode is ("cancel" or "direct") && gap == 70 && first == 0)
                    negatives += Negative.Check(replay, state, z, input);
                var result = simulation.Step(state, input);
                int payment = result.Events.Where(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked)
                    .Sum(e => e.Amount);
                var before = state.Fighter(z);
                var after = result.State.Fighter(z);
                if (before.Health - after.Health != payment)
                    throw new InvalidDataException("Payment event out of sync with life.");
                if (filter == null)
                {
                    var again = replay.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)), input);
                    if (!BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(again.State)) ||
                        !result.Events.SequenceEqual(again.Events))
                        throw new InvalidDataException("Replay checkpoint or event divergence.");
                    replayed++;
                }
                state = result.State;
                native?.Compare(state, result.Events);
                if (follow && tick is 396 or 402 &&
                    state.Fighter(1-z).SourceActualNeutralHost!.Root.State != (tick == 396 ? 20 : 200))
                    throw new InvalidDataException("Missing post-throw walk or far normal.");
            }
            if (first != 0) continue;
            native?.Done(frames);
            if (state.Fighters.Any(f => f.SourceActualNeutralHost!.Root.State != 0 ||
                !f.SourceActualNeutralHost.OwnedRound!.Control ||
                f.SourceActualNeutralHost.OwnedRound.Match!.Special is not { Target: -1, Bound: false }))
                throw new InvalidDataException("Incomplete return to free, controlled standing.");
            if(coreOnly)
            {
                int? expectedLife=(mode,gap,guard) switch
                {
                    ("direct",70,"none")=>1405,("direct",125,"none")=>1500,("direct",50,"h48")=>1482,("direct",70,"h48")=>1484,
                    ("cancel",70,"none") or ("early",70,"none") or ("late",70,"none")=>1370,("dir",70,"none")=>1465,_=>null
                };
                if(expectedLife.HasValue&&state.Fighter(z).Health!=expectedLife.Value)
                    throw new InvalidDataException("Frozen source endpoint life mismatch.");
            }
            passed++;
            if(native!=null)
            {
                checks += native.Checks;
                coreSounds += native.CoreSounds;
                nativeSounds += native.NativeSounds;
                soundDifferences += native.SoundDifferences;
                if (native.SoundDifferences > 0) Console.WriteLine($"snd {native.FirstSoundDifference}");
            }
        }
        catch (Exception ex)
        {
            failures++;
            Console.WriteLine($"FAIL {name} t={tick} {ex.Message} {ex.StackTrace?.Split('\n')[0]}");
        }
    }
}

Console.WriteLine($"passed={passed} failures={failures} rejected={rejected} nativeChecks={checks} " +
    $"prefixChecks={prefixChecks} negative={negatives} replay={replayed} sound={coreSounds}/{nativeSounds} differences={soundDifferences}");
int seats = seatOnly == null ? 2 : 1;
if (failures != 0 || passed + rejected == 0 || soundDifferences != 0) return 1;
if (follow) return passed == 4 && replayed == 4 * frames ? 0 : 1;
if (filter == null && (passed != 10 * seats || rejected != 2 * seats ||
                       replayed != (10 * 420 + 2 * 242) * seats)) return 1;
return 0;
