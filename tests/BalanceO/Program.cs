using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.BattleCore.Input.InputBits;

// Exercise the same loaded move and neutral start as CombatReplay's wave scene.
// Inject only one multiplier at a time into private, in-memory JSON strings.
if (args.Length != 1) throw new ArgumentException("BalanceO <repo>");
var path = Path.Combine(args[0], "data/characters/terry98-mvp-d-default/default.fighter.json");
var text = File.ReadAllText(path);
FighterDefinition Read(string key, string? token)
{
    var input = token is null ? text : text.Insert(text.IndexOf('{') + 1, $"\"{key}\":{token},");
    return FighterDataLoader.Load(input, path);
}

const string outgoing = "outgoingDamageMultiplier", incoming = "incomingDamageMultiplier";
var outcomes = new List<object>();
foreach (var (output, input, expected) in new (string?, string?, int)[]
{
    (null, null, 92), ("1.0", "1.0", 92), ("1.1", "0.9", 91),
    ("0.1", "10", 92), ("10", "0.1", 92), ("0.1", "0.1", 1), ("10", "10", 1000)
})
foreach (int seat in new[] { 0, 1 })
{
    var attacker = Read(outgoing, output);
    var defender = Read(incoming, input);
    var pair = new FightRoster(seat == 0 ? attacker : defender, seat == 0 ? defender : attacker,
        usePlayerRecoveryRules: true);
    var simulation = new BattleSimulation(pair, playRoundEndOutro: true);
    var state = new BattleState(0, [FighterState.Create(0, 1000, -38, Facing.Right),
        FighterState.Create(1, 1000, 38, Facing.Left)], BattleState.CurrentStateVersion,
        roundTimerRemainingFrames: 3600);
    int hits = 0;
    for (int frame = 0; frame < 60 && !state.Round.IsFinished; frame++)
    {
        var forward = seat == 0 ? Right : Left;
        var bits = frame switch { 0 => Down, 1 => Down | forward, 2 => forward | LightPunch, _ => None };
        var result = simulation.Step(state, new FrameInput(frame, seat == 0 ? bits : None, seat == 1 ? bits : None));
        state = result.State;
        foreach (var e in result.Events.Where(e => e.Type == BattleEventType.ProjectileHit))
        {
            hits++;
            if (e.MoveId != "TerryPowerWave1020" || e.Frame != 18 || e.SourceFighterId != seat ||
                e.TargetFighterId != 1 - seat || e.Amount != expected || state.Fighter(1-seat).Health != 1000-expected)
                throw new InvalidDataException($"Unexpected hit, P{seat+1} {output} x {input} expected {expected}, got {e}");
            outcomes.Add(new { source = seat + 1, output, input, e.Frame, e.Amount, hp = state.Fighter(1-seat).Health });
        }
    }
    if (hits != 1 || state.Fighter(seat).Health != 1000 || state.Fighter(1-seat).Health != 1000-expected)
        throw new InvalidDataException("Unexpected hit count or final HP.");
}

var rejected = new List<object>();
foreach (var field in new[] { outgoing, incoming })
foreach (var token in new[] { "-1", "0", "0.099999", "10.000001", "1.0000001", "2147.483647" })
{
    try { Read(field, token); throw new InvalidDataException($"Accepted {field} = {token}"); }
    catch (FighterDataException e) when (e.FieldPath == field) { rejected.Add(new { field, token }); }
}
Console.WriteLine(JsonSerializer.Serialize(new { move = "TerryPowerWave1020", outcomes, rejected },
    new JsonSerializerOptions { WriteIndented = true }));
