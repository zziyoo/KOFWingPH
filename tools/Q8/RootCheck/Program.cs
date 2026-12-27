using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if (args.Length != 1) throw new ArgumentException("RootCheck <archive.py output>");
static void Check(bool ok, string what)
{
    if (!ok) throw new InvalidOperationException(what);
}
string Read(string id) => File.ReadAllText(Path.Combine(args[0], id, "out", "fighter.json"));
var actors = new[] { "Amber", "Slate" }.Select(id => FighterDataLoader.LoadDocument(Read(id), id).Definition).ToArray();
InputBits[] buttons = [InputBits.LightPunch, InputBits.HeavyKick];
int[] actions = [310, 817], periods = [3, 5], durations = [6, 8], damages = [13, 19];
int steps = 0, restores = 0, entries = 0, returns = 0, frozen = 0, hits = 0, rejected = 0;
BattleState Start(int distance) => new(0, [FighterState.Create(0, 1000, -distance, Facing.Right),
    FighterState.Create(1, 1000, distance, Facing.Left)], BattleState.CurrentStateVersion);
BattleSimulation Simulation(int first) => new(new FightRoster(actors[first], actors[1-first]),
    new StageDefinition(-640, 640, 0, 1));

for (int first = 0; first < 2; first++)
for (int seat = 0; seat < 2; seat++)
foreach (bool near in new[] { false, true })
{
    var sim = Simulation(first);
    int id = first ^ seat;
    var state = Start(near ? 20 : 160);
    bool sawMove = false, returned = false, reentered = false;
    int elapsed = 0;
    for (int t = 0; t < 36; t++)
    {
        var before = state.Fighter(seat);
        // Wrong button, then valid start. Probe locked input and the exact
        // final boundary, then make an independent fresh command after idle.
        bool boundary = before.MoveId != null && before.MoveElapsedFrames == durations[id] - 1;
        var bits = t == 1 ? buttons[1-id] : t is 3 or 5 or 22 || boundary ? buttons[id] : InputBits.None;
        var input = new FrameInput(state.Frame, seat == 0 ? bits : 0, seat == 1 ? bits : 0);
        var next = sim.Step(state, input).State;
        var again = Simulation(first).Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)), input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(again)), "restore drift");
        steps++; restores++;
        var f = next.Fighter(seat);
        if (f.MoveId != null)
        {
            if (before.MoveId == null)
            {
                Check(t is 3 or 22, $"unowned input start {t}");
                entries++;
                elapsed = 0;
                reentered |= returned;
            }
            if (before.HitstopRemainingFrames > 0) frozen++;
            else elapsed++;
            Check(f.MoveId == actors[id].FighterId + "State" + actions[id] && f.SourceNeutral == null &&
                  f.SourceAction != null && f.MoveElapsedFrames == elapsed - 1, "action clock / owner drift");
            sawMove = true;
        }
        else
        {
            var idle = f.SourceNeutral ?? throw new InvalidOperationException($"no common state {t}");
            Check(idle.State == 0 && idle.Animation == 0 &&
                  idle.AnimationTick == (idle.Ticks - 1) % periods[id] &&
                  idle.AirControlTick == idle.AnimationTick + 1, "wrong common AIR or cursor");
            if (before.MoveId != null)
            {
                Check(boundary && elapsed == durations[id] && idle.Ticks == 1 && idle.EntryFrame == t,
                    "return occurred without executing the common Time=0");
                returns++;
                returned = true;
            }
        }
        if (next.Fighter(1-seat).Health < state.Fighter(1-seat).Health)
        {
            Check(near && state.Fighter(1-seat).Health - next.Fighter(1-seat).Health == damages[id], "unexpected hit");
            hits++;
        }
        state = next;
    }
    Check(sawMove && returned && reentered && (state.Fighter(1-seat).Health < 1000) == near, "missing execution");
}
Check(frozen > 0 && hits > 0 && entries == 16 && returns == entries, "no contact or input proof");

void Reject(Action<JsonNode> change)
{
    var json = JsonNode.Parse(Read("Amber"))!;
    change(json);
    try { FighterDataLoader.LoadDocument(json.ToJsonString(), "negative"); }
    catch (FighterDataException) { rejected++; return; }
    throw new InvalidOperationException("invalid document admitted");
}
Reject(j => j["sourceNeutral"]!["commonOwner"] = "Slate");
Reject(j => j["sourceNeutral"]!["commonProgram"]!["blocks"]![3]![3]![0]![1]![1]![1] = "0");
Reject(j => j["sourceNeutral"]!["commonHost"] = "helper");
Reject(j => j["sourceNeutral"]!["commonProgram"]!["animations"]![0]!["durations"]![0] = 7);
Reject(j => j["sourceNeutral"]!["commonProgram"]!["state"] = 50);
Reject(j => j["moves"]![0]!["sourceProgram"]!["rootNeutralReturn"] = 1);
Reject(j => j["moves"]![0]!["excludeFromActionBuffer"] = false);
Reject(j => j["commands"]![0]!["buttons"]![0] = "HeavyKick");
Reject(j => j["sourceNeutral"] = JsonNode.Parse(Read("Slate"))!["sourceNeutral"]!.DeepClone());
var seeded = Simulation(0).Step(Start(160), FrameInput.Empty(0)).State;
try { Simulation(1).Step(BattleCheckpoint.Read(BattleCheckpoint.Write(seeded)), FrameInput.Empty(1)); }
catch (ArgumentException) { rejected++; }
Check(rejected == 10, "foreign checkpoint admitted");

int landings = 0, landingTicks = 0, landingReturns = 0, nextInputs = 0;
var landingActors = new[] { "Amber", "Slate" }.Select(id =>
    FighterDataLoader.LoadDocument(Read(id + "Landing"), id).Definition).ToArray();
for (int first = 0; first < 2; first++)
for (int seat = 0; seat < 2; seat++)
{
    BattleSimulation Make() => new(new FightRoster(landingActors[first], landingActors[1-first]),
        new StageDefinition(-640, 640, 0, 1));
    var sim = Make();
    var state = Start(160);
    int id = first ^ seat, count = 0, returnedAt = -1;
    bool jumped = false, started = false;
    for (int t = 0; t < 44; t++)
    {
        var before = state.Fighter(seat);
        var inputBits = t == 1 ? InputBits.Up : before.SourceNeutral?.State == 52
            ? count == periods[id] ? buttons[id] : InputBits.Right | InputBits.Up | InputBits.Down
            : returnedAt >= 0 && t == returnedAt + 2 ? buttons[id] : InputBits.None;
        var input = new FrameInput(t, seat == 0 ? inputBits : 0, seat == 1 ? inputBits : 0);
        var next = sim.Step(state, input).State;
        var replay = Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)), input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)), "landing restore");
        steps++; restores++;
        var after = next.Fighter(seat);
        if (after.LogicState == FighterLogicState.Airborne)
        {
            Check(after.SourceNeutral == null, "unowned air program");
            jumped = true;
        }
        if (after.SourceNeutral is { State: 52 } clock)
        {
            if (count == 0)
            {
                Check(jumped && before.LogicState == FighterLogicState.Airborne, "not a real landing");
                landings++;
            }
            count++; landingTicks++;
            Check(clock.Ticks == count && clock.Animation == 47 && clock.AnimationTick == count - 1 &&
                  clock.AirControlTick == count && after.MoveId == null && after.PositionX == before.PositionX &&
                  after.LogicState == FighterLogicState.Standing, "bad landing clock or permission");
        }
        else if (before.SourceNeutral?.State == 52)
        {
            Check(count == periods[id] && after.SourceNeutral is { State: 0, Ticks: 1, Animation: 0, AnimationTick: 0 }
                  && after.SourceNeutral.EntryFrame == t && after.MoveId == null, "bad controlled 52 -> 0 boundary");
            returnedAt = t;
            landingReturns++;
        }
        if (after.MoveId != null && !started)
        {
            Check(returnedAt > 0 && t == returnedAt + 2, "stolen or delayed landing input");
            nextInputs++; started = true;
        }
        state = next;
    }
    Check(started && count == periods[id], "missing post-landing command");
}
Check(landings == 4 && landingReturns == 4 && nextInputs == 4, "missing landing");
Console.WriteLine(JsonSerializer.Serialize(new { steps, restores, entries, returns, frozen, hits, rejected,
    landings, landingTicks, landingReturns, nextInputs }));
