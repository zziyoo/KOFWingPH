using System.Text.Json;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.BattleCore.Input.InputBits;

if (args.Length != 3 || args[2] is not ("on" or "off"))
    throw new ArgumentException("Expected source-root output.jsonl on|off");

var path = Path.Combine(args[0], "data/characters/terry98-mvp-d-default/default.fighter.json");
var fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
var roster = new FightRoster(fighter, fighter, usePlayerRecoveryRules: true);
using var output = File.Create(args[1]);
void Record<T>(T value)
{
#if O2_Q_STATE
    output.Write(JsonSerializer.SerializeToUtf8Bytes(value, NewKOF.O2.ReplayV29.Trace));
#else
    output.Write(JsonSerializer.SerializeToUtf8Bytes(value));
#endif
    output.WriteByte((byte)'\n');
}

var clock = args[2] == "on" ? new CombatVisualClock(CombatVisualPlan.Parse(JsonSerializer.Serialize(new
{
    version = 1,
    rules = new[] { "TerryStandLightPunch200", "TerryStandLightPunch205",
        "TerryPowerWave1020", "TerryPowerGeyser3020", "TerryStandHeavyPunch210" }.Select(move => new
    {
        fighter = fighter.FighterId, move,
        @event = move.StartsWith("TerryPower") ? "ProjectileHit" : move.EndsWith("210") ? "MoveStarted" : "Hit",
        time = 24, add = new[] {26,5,0}, mul = new[] {332,182,74}, sinadd = new[] {22,12,5,12},
        color = 42, invertall = false, flame = "ember"
    }),
    direction = new { koSlow = true, focus = true, dim = true, halo = true }
}))) : null;

int scope = 0;
foreach (string scene in new[] { "hit", "guard", "mirror", "repeat", "wave", "wave_guard", "super", "ko", "next" })
{
    scope++;
    var sim = new BattleSimulation(roster, playRoundEndOutro: true);
    bool guard = scene.EndsWith("guard"), mirror = scene == "mirror";
    int x = scene.StartsWith("wave") ? 38 : scene == "super" ? 48 : 22;
    var state = new BattleState(0,
        [FighterState.Create(0, 1000, -x, Facing.Right) with { Power = scene == "super" ? 1000 : 0 },
         FighterState.Create(1, 1000, x, Facing.Left) with { Health = scene == "ko" ? 1 : 1000 }],
        BattleState.CurrentStateVersion, roundTimerRemainingFrames: 3600);
    Record(new { scene, scope, state });
    int hitstop = 0, super = 0, lag = 0;
    var ages = new List<int>();
    var events = new List<BattleEvent>();
    for (int i = 0; i < 180 && !state.Round.IsFinished; i++)
    {
        InputBits attack = (scene, i) switch
        {
            ("wave" or "wave_guard", 0) or ("super", 4) => Down,
            ("wave" or "wave_guard", 1) => Down | Right,
            ("super", 5) => Left,
            ("wave" or "wave_guard", 2) or ("super", 6) => Right | LightPunch,
            ("super", 0) => None,
            (_, 0) => LightPunch,
            ("repeat", 21 or 43) => LightPunch,
            _ => None
        };
        var defense = guard ? Right : scene == "super" && i == 0 ? HeavyPunch : None;
        var input = new FrameInput(i, mirror ? None : attack, mirror ? attack : defense);
        var result = sim.Step(state, input);
        if (clock != null)
        {
            var frame = new PresentationFrame(scope, i, state, result.State, result.Events, result.EventAnchors);
            if (!clock.Confirm(frame) || clock.Confirm(frame))
                throw new InvalidOperationException($"Confirmation was lost or accepted twice in {scene} {i}.");
            while (clock.Next(out var pose))
            {
                clock.Project(pose, fighter.FighterId, fighter.FighterId, maxPaused: false);
                if (clock.Sample(mirror ? 1 : 0) != null)
                    throw new InvalidOperationException($"Unexpected attacker tint in {scene} {i}.");
                if (clock.Sample(mirror ? 0 : 1) is { } tint) ages.Add(tint.Age);
            }
            lag = Math.Max(lag, clock.Pending);
        }
        state = result.State;
        Record(new { scope, result.Input, state, result.Events });
        events.AddRange(result.Events);
        if (state.SuperPause.IsActive) super++;
        if (state.Fighters.Any(f => f.HitstopRemainingFrames > 0)) hitstop++;
    }
    int Count(BattleEventType type) => events.Count(e => e.Type == type);
    bool reached = scene switch
    {
        "guard" => Count(BattleEventType.Blocked) == 1,
        "repeat" => Count(BattleEventType.Hit) == 2,
        "wave_guard" => Count(BattleEventType.ProjectileBlocked) == 1,
        "wave" => Count(BattleEventType.ProjectileHit) == 1,
        "super" => super == 28 && Count(BattleEventType.ProjectileHit) == 1,
        "ko" => Count(BattleEventType.Knockout) == 1 && state.Round.IsFinished,
        _ => Count(BattleEventType.Hit) == 1 && hitstop == 13
    };
    if (!reached) throw new InvalidOperationException($"Missed replay coverage in {scene}.");
    if (clock != null)
    {
        // A sequence records the samples actually presented, including repeated
        // ages when paused. Re-triggering replaces the previous sample.
        IEnumerable<int> Range(int n) => Enumerable.Range(0, n);
        bool pass = scene switch
        {
            "guard" or "wave_guard" => ages.Count == 0,
            "repeat" => ages.SequenceEqual(Range(21).Concat(Range(24))),
            "ko" => lag == 6 && ages.SequenceEqual(Range(19)) && clock.Pending == 0,
            // Scripted pause holds every third frame from 33, including age 23.
            "wave" => ages.SequenceEqual(Range(14).Concat([13,14,15,15,16,17,17,18,19,19,20,21,21,22,23,23])),
            // P2 own move starts on frame 2. P1 freezes P2 on 7..34. The next hit replaces it.
            "super" => ages.SequenceEqual(Range(5).Concat(Enumerable.Repeat(4, 28))
                .Concat(Enumerable.Range(5, 13)).Concat(Range(24))),
            _ => ages.SequenceEqual(Range(24))
        };
        if (!pass) throw new InvalidOperationException($"Unexpected {scene} samples {string.Join(',', ages)}.");
    }
    Console.WriteLine($"{scene}: frames={state.Frame} hitstop={hitstop} super={super} samples={ages.Count} lag={lag} " +
        string.Join(" ", events.Select(e => $"{e.Frame}:{e.Type}:{e.MoveId}")));
}

// The real presentation clock and plan need no renderer. This test never parses
// blend settings. Reject them explicitly so a test cannot silently mock a draw.
namespace NewKOF
{
    static class BlendEffect
    {
        internal static int Parse(string _) => throw new NotSupportedException("Use the Godot blend test.");
    }
}
