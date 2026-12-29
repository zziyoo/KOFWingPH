using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using NewKOF.BattleCore;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if (args.Length is not (2 or 3))
    throw new ArgumentException("RosterReplay <repo> <output> [baseline]");

var data = Path.Combine(args[0], "data");
using var roster = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "roster.json")));
var fighters = roster.RootElement.GetProperty("characters").EnumerateArray()
    .Select(c => Path.Combine(args[0], c.GetProperty("fighterPath").GetString()!["res://".Length..]))
    .Concat(Directory.GetFiles(Path.Combine(data, "fighters"), "*.json").Order(StringComparer.Ordinal))
    .Select(path => FighterDataLoader.LoadDocument(File.ReadAllText(path), path).Definition).ToArray();
if (fighters.Length == 0) throw new InvalidDataException("Empty roster");

#if !O2_Q_STATE
// Include stored state, including private command clocks and provenance. Exclude
// derived getters. This same-runtime comparison is not a portable save format.
var resolver = new DefaultJsonTypeInfoResolver();
resolver.Modifiers.Add(info =>
{
    if (info.Kind != JsonTypeInfoKind.Object || info.Type.Assembly != typeof(BattleState).Assembly) return;
    info.Properties.Clear();
    const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    foreach (var field in info.Type.GetFields(flags).OrderBy(f => f.Name, StringComparer.Ordinal))
    {
        var property = info.CreateJsonPropertyInfo(field.FieldType, field.Name);
        property.Get = field.GetValue;
        info.Properties.Add(property);
    }
});
var options = new JsonSerializerOptions { TypeInfoResolver = resolver };
#endif
using var baseline = args.Length == 3 ? new BinaryReader(File.OpenRead(args[2])) : null;
using var output = new BinaryWriter(File.Open(args[1], FileMode.CreateNew, FileAccess.Write));
int rounds = 0, frames = 0;
var events = new SortedDictionary<BattleEventType, int>();
var expert = AiDifficultyProfile.For(AiDifficulty.Expert);
foreach (var playerRules in new[] { false, true })
foreach (var first in fighters)
foreach (var second in fighters)
{
    var label = $"{first.FighterId}/{second.FighterId}/playerRules={playerRules}";
    if (baseline != null && baseline.ReadString() != label) throw new InvalidDataException(label);
    output.Write(label);
    var pair = new FightRoster(first, second, usePlayerRecoveryRules: playerRules);
#if O2_Q_STATE
    // Reject active extensions even when recording a fresh v29 tape.
    var options = NewKOF.O2.ReplayV29.ForRoster(pair);
#endif
    var simulation = new BattleSimulation(pair, playRoundEndOutro: playerRules);
    var initial = BattleState.CreateDefault();
    var state = new BattleState(0, initial.Fighters, initial.StateVersion,
        roundTimerRemainingFrames: 99 * BattleCoreInfo.LogicFrameRate);
    var ai = new AiInputSource(() => state, pair, new InputBuffer(),
        new AiController(expert, AiTactic.Offensive), new AiController(expert), playerRules ? 42u : 7u);
    while (!state.Round.IsFinished)
    {
        if (state.Frame >= 12000) throw new InvalidDataException($"No terminal frame in {label}");
        var input = ai.Prepare(state.Frame);
        if (baseline != null)
        {
            var recorded = new FrameInput(state.Frame, (InputBits)baseline.ReadUInt16(), (InputBits)baseline.ReadUInt16());
            if (input != recorded) throw new InvalidDataException($"AI input mismatch {label} frame {state.Frame}");
            input = recorded;
        }
        var result = simulation.Step(state, input);
        ai.Commit(input);
        var hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(result, options));
        if (baseline != null && !hash.SequenceEqual(baseline.ReadBytes(hash.Length)))
            throw new InvalidDataException($"Step mismatch {label} frame {state.Frame}");
        output.Write((ushort)input.Player1);
        output.Write((ushort)input.Player2);
        output.Write(hash);
        foreach (var ev in result.Events) events[ev.Type] = events.GetValueOrDefault(ev.Type) + 1;
        state = result.State;
        frames++;
    }
    Console.WriteLine($"{++rounds} {label} {state.Frame} frames {state.Round.Reason}");
}
if (baseline != null && baseline.BaseStream.Position != baseline.BaseStream.Length)
    throw new InvalidDataException("Unconsumed baseline frames");
Console.WriteLine($"{fighters.Length} fighters, {rounds} rounds, {frames} frames");
Console.WriteLine(JsonSerializer.Serialize(events));
