using System.Globalization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length is < 3 or > 5 ||
    args.Length == 4 && args[3] is not ("--seat0" or "--seat1" or "--boundary") ||
    args.Length == 5 && args[3] != "--single")
    throw new ArgumentException("PauseCheck PRIVATE_PRODUCTS Q98_ZERO_LOGS Q105_LOGS [--seat0 | --seat1 | --boundary | --single LOG]");
bool coreOnly=args[1]=="--core-only"&&args[2]=="--core-only";
if(coreOnly)Console.WriteLine("Core-only Q105 rehearsal; native and projectile-log comparators not run.");
string? single = args.Length == 5 ? args[4] : null;
bool boundary = args.Length == 4 && args[3] == "--boundary" ||
    single != null && (single.Contains("-direct-") || single.Contains("-repeat-"));
int? seatOnly = args.Length == 4 && !boundary ? args[3][^1] - '0' : null;
string[] names =
[
    "battle", "root", "motion", "mixed", "peer", "session", "roll", "match", "knockout", "victory",
    "jump", "air", "owned_ko", "peer_victory", "commands", "normals", "crouch", "special", "grapple",
    "recovery", "throw", "flight", "landing"
];
var files = names.Select(name => File.ReadAllBytes(Path.Combine(args[0], name + ".json"))).ToArray();
var stage = new StageDefinition(-160, 160, 0, 0);
BattleSimulation Host(int z) => BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParsePauseSession(
    files[0], files[1], files[2], files[3], files[4], files[5], files[6], files[7], files[8], files[9],
    files[10], files[11], files[12], files[13], files[14], files[15], files[16], files[17], files[18], files[19],
    files[20], files[21], files[22]), z, stage);

int SessionChecks(int z, BattleSimulation simulation)
{
    var old = BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParseSpecialSession(
        files[0], files[1], files[2], files[3], files[4], files[5], files[6], files[7], files[8], files[9],
        files[10], files[11], files[12], files[13], files[14], files[15], files[16], files[17], files[18], files[19]),
        z, stage);
    int count = 0;
    foreach (var (writer, reader) in new[] { (old, simulation), (simulation, old) })
    {
        var snap = BattleCheckpoint.Write(writer.CreateOwnedBattleStart(-35, 35, 1));
        Negative.Reject(() => reader.Step(BattleCheckpoint.Read(snap), FrameInput.Empty(0)), "wrong session");
        count++;
    }
    foreach (int id in new[] { 20, 21, 22 })
    {
        files[id][^1] ^= 1;
        try { Negative.Reject(() => Host(z), "mutated product " + names[id]); count++; }
        finally { files[id][^1] ^= 1; }
    }
    return count;
}

// Do not infer the command stream, horizon or supported cases from the trace.
// "probe" is the original unmodified Q98 native fixture, with its global
// action block enabled. Its separate legacy control does not execute Pause.
(string Mode, int Gap, int Edge, int Frames)[] cases =
[
    ("probe", 70, 212, 525), ("probe", 125, 212, 320),
    ("alias", 70, 212, 525), ("alias", 125, 212, 320),
    ("follow", 70, 212, 590), ("follow", 125, 212, 385), ("busy", 70, 212, 525),
    ("x", 40, 213, 526), ("x", 70, 213, 526), ("x", 125, 213, 320), ("x", 70, 215, 528),
    ("x", 70, 216, 536), ("x", 125, 216, 320)
];

if (boundary) cases =
[
    ("direct", 102, 212, 525), ("direct", 103, 212, 320),
    ("repeat", 102, 212, 581), ("repeat", 103, 212, 376)
];

static FrameInput Input(int z, string mode, int gap, int edge, int tick)
{
    var back = z == 0 ? InputBits.Left : InputBits.Right;
    InputBits Motion(int end) => (tick - end) switch
    {
        -3 => InputBits.Down,
        -2 => InputBits.Down | back,
        -1 => back,
        0 => mode == "alias" ? InputBits.HeavyKick : InputBits.LightKick,
        _ => InputBits.None
    };
    var a = mode == "x" && tick == 209 ? InputBits.LightPunch : Motion(edge);
    var d = InputBits.None;
    if (mode == "busy" && tick is >= 403 and <= 406) a = d = Motion(406);
    if (mode is "follow" or "repeat")
    {
        int offset = tick - (gap is 70 or 102 ? 525 : 320);
        if (offset is >= 0 and < 4) a = back;
        if (offset == 6 || offset == 31 && mode == "repeat") a = InputBits.LightPunch;
    }
    return z == 0 ? new(tick, a, d) : new(tick, d, a);
}

var air = new AirChecks(files[20], files[21], files[22]);
int passed = 0, failures = 0, checks = 0, replayed = 0;
int negatives = 0, frames = 0, sounds = 0, pauses = 0, frozen = 0, projectiles = 0;
if (single == null && !boundary&&!coreOnly)
{
    ProjectileCheck.Check(Path.Combine(args[2], "..", "projectile.log"));
    projectiles = 72;
}
foreach (int z in new[] { 0, 1 })
{
    if (seatOnly.HasValue && z != seatOnly) continue;
    if (single != null && !Path.GetFileName(single).StartsWith($"zero-{z}-", StringComparison.Ordinal)) continue;
    var simulation = Host(z);
    var replay = single == null ? Host(z) : simulation;
    if (single == null) negatives += SessionChecks(z, simulation);
    foreach (var (mode, gap, edge, length) in cases)
    {
        string name = $"zero-{z}-{mode}-{gap}-{(mode == "x" ? edge.ToString() : "none")}";
        if (single != null && Path.GetFileNameWithoutExtension(single) != name) continue;
        string path = single ?? Path.Combine(mode == "probe" ? args[1] : args[2], name + ".log");
        int tick = 0;
        try
        {
            var native = coreOnly?null:new Native(path,z,air,length,mode!="probe");
            var state = simulation.CreateOwnedBattleStart(-(gap / 2), gap - gap / 2, 1);
            for (; tick < length; tick++)
            {
                var input = Input(z, mode, gap, edge, tick);
                if (single == null && mode == "probe") negatives += Negative.Check(replay, state, z, input);
                var result = simulation.Step(state, input);
                native?.Compare(state,result.State,result.Events);
                if(coreOnly)
                {
                    var a=result.State.Fighter(z).SourceActualNeutralHost!.OwnedRound!.Match!;
                    var b=result.State.Fighter(1-z).SourceActualNeutralHost!.OwnedRound!.Match!;
                    var pause=a.Clock.Pause!;
                    if(pause!=b.Clock.Pause||result.Events.Count(e=>e.ActualAux is {Kind:"pause"})!=(pause.Buffer<0?1:0))
                        throw new InvalidDataException("Core-only shared pause request divergence.");
                }
                if (single == null)
                {
                    var again = replay.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)), input);
                    if (!BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(again.State)) ||
                        !result.Events.SequenceEqual(again.Events))
                        throw new InvalidDataException("Replay checkpoint or event divergence.");
                    replayed++;
                }
                state = result.State;
                if (mode is "follow" or "repeat")
                {
                    int offset = tick - (gap is 70 or 102 ? 525 : 320);
                    if ((offset is 0 or 6 || offset == 31 && mode == "repeat") &&
                        state.Fighter(z).SourceActualNeutralHost!.Root.State != (offset == 0 ? 20 : 200))
                        throw new InvalidDataException("Missing subsequent walk or normal.");
                }
            }
            int entry = edge == 216 ? (gap == 70 ? 223 : 219) : edge;
            bool hit=gap is not (125 or 103);
            native?.Done(entry,hit);
            var match=state.Fighter(z).SourceActualNeutralHost!.OwnedRound!.Match!;
            var receiver=state.Fighter(1-z).SourceActualNeutralHost!.OwnedRound!.Match!;
            var rec=match.Capture!.Receipt!;
            var clock=match.Clock.Pause!;
            if(coreOnly&&(rec.Entry!=entry||rec.Activation!=entry+40||
               rec.Acquired!=(hit?entry+40:-1)||rec.Paid!=(hit?entry+142:-1)||rec.Damage!=(hit?221:0)||
               rec.Released!=(hit?entry+192:-1)||receiver.Capture!.Landing!=(hit?entry+238:-1)||rec.Returned<0||
               clock.Requests!=(hit?6:0)||clock.Frozen!=(hit?12:0)))
                throw new InvalidDataException($"Core-only frozen receipt mismatch: {rec}; landing={receiver.Capture!.Landing}, requests={clock.Requests}, frozen={clock.Frozen}");
            if (state.Fighters.Any(f => f.SourceActualNeutralHost!.Root.State != 0 ||
                !f.SourceActualNeutralHost.OwnedRound!.Control ||
                f.SourceActualNeutralHost.OwnedRound.Match!.Special is not { Target: -1, Bound: false }))
                throw new InvalidDataException("Incomplete return to controlled idle.");
            passed++;
            checks += native?.Checks??0;
            frames += length;
            sounds += native?.Sounds??0;
            pauses += native?.Requests??clock.Requests;
            frozen += native?.Frozen??clock.Frozen;
            Console.WriteLine($"passed {name} frames={length} checks={native?.Checks??0} sound={native?.Sounds??0} pauses={native?.Requests??clock.Requests} frozen={native?.Frozen??clock.Frozen}");
        }
        catch (Exception ex)
        {
            failures++;
            Console.WriteLine($"FAIL {name} t={tick} {ex.Message} {(single == null ? ex.StackTrace?.Split('\n')[0] : ex.StackTrace)}");
        }
    }
}
Console.WriteLine($"passed={passed} failures={failures} frames={frames} nativeChecks={checks} " +
    $"negatives={negatives} replay={replayed} sounds={sounds} pauses={pauses} frozen={frozen} projectile={projectiles}");
if (failures != 0 || passed == 0) return 1;
if (single != null) return passed == 1 ? 0 : 1;
int seats = seatOnly == null ? 2 : 1;
return passed == cases.Length * seats && frames == cases.Sum(c => c.Frames) * seats &&
       replayed == frames && negatives >= 5 * seats ? 0 : 1;
