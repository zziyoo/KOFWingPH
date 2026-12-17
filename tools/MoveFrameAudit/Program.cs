using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

string root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
string output = Path.GetFullPath(args.Length > 1 ? args[1] : "build/r17q/frames");
Directory.CreateDirectory(output);
var json = new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
var summaries = new List<object>();
int moves = 0, samples = 0, runtimeSamples = 0;
foreach (string mode in new[] { "default", "mode2" })
{
    string path = Path.Combine(root, "data/characters", $"terry98-mvp-d-{mode}", $"{mode}.fighter.json");
    var fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
    var roster = new FightRoster(fighter, fighter);
    foreach (var row in MoveListBuilder.BuildRows(roster, 0))
    {
        var move = row.Move;
        if (row.FrameData.RecoveryUntilLanding)
        {
            var scenarios = new List<object>();
            foreach (int height in new[] { 24, 80, 160 })
            {
                var simAir = new BattleSimulation(roster, new StageDefinition(-10000, 10000, 0, 32));
                var actorAir = FighterState.Create(0, 1000, -8000, Facing.Right) with {
                    LogicState = FighterLogicState.AirAttack, MoveId = move.MoveId, MoveStartedFrame = 0,
                    MoveElapsedFrames = 0, PhaseRemainingFrames = 1, PositionY = height, JumpKind = JumpKind.HighJump,
                    Power = 3000 };
                var airState = new BattleState(0, [actorAir, FighterState.Create(1, 1000, 8000, Facing.Left)], BattleState.CurrentStateVersion);
                var frames = new List<object>();
                for (int frame = 1; frame < 200 && airState.Fighter(0).LogicState != FighterLogicState.Standing; frame++)
                {
                    var f = airState.Fighter(0);
                    bool actual = FighterBoxes.GetActiveHitboxes(f, fighter).Count > 0;
                    bool configured = f.LogicState == FighterLogicState.AirAttack && row.FrameData.StrikeWindows
                        .Any(w => f.MoveElapsedFrames + 1 >= w.First && f.MoveElapsedFrames + 1 <= w.Last);
                    if (actual != configured) throw new InvalidOperationException($"Air frame mismatch {move.MoveId}/{height}/{frame}");
                    frames.Add(new { frame, f.LogicState, f.MoveElapsedFrames, active = actual, y = f.PositionY.ToDouble() });
                    airState = simAir.Step(airState, FrameInput.Empty(airState.Frame)).State;
                }
                if (airState.Fighter(0).LogicState != FighterLogicState.Standing) throw new InvalidOperationException("Air recovery did not finish");
                scenarios.Add(new { height, controlFrame = frames.Count + 1, frames });
                runtimeSamples += frames.Count;
            }
            File.WriteAllText(Path.Combine(output, $"{mode}-{move.MoveId}.json"), JsonSerializer.Serialize(new {
                mode, move.MoveId, data = row.FrameData, row.ActionBufferFrames, scenarios }, json));
            summaries.Add(new { mode, move.MoveId, row.StartupFrames, row.ActiveFrames, recovery = "until landing recovery ends",
                row.ActionBufferFrames, scenarios = scenarios.Count, verified = true });
            moves++;
            continue;
        }
        var chains = MoveChainFrames.Build(fighter, move);
        var whiff = chains.Single(c => c.Outcome == "whiff");
        // Real BattleSimulation, wide physical stage and no contacts. Keep production config untouched.
        var sim = new BattleSimulation(roster, new StageDefinition(-10000, 10000, 0, 32));
        var actor = FighterState.Create(0, 1000, -8000, Facing.Right) with {
            LogicState = FighterLogicState.Startup, MoveId = move.MoveId, MoveStartedFrame = 0,
            MoveElapsedFrames = 0, PhaseRemainingFrames = move.StartupFrames, Power = 3000,
            MaxModeRemainingFrames = move.RequiresMaxMode ? 1200 : 0,
            PositionY = 0, JumpKind = JumpKind.None
        };
        var state = new BattleState(0, [actor, FighterState.Create(1, 1000, 8000, Facing.Left)], BattleState.CurrentStateVersion);
        var runtime = new List<object>();
        var effective = new List<(string?, int, FighterLogicState)>();
        for (int tick = 0; tick < 1000 && state.Fighter(0).IsInMove; tick++)
        {
            var f = state.Fighter(0);
            var key = (f.MoveId, f.MoveElapsedFrames, f.LogicState);
            if (effective.Count == 0 || effective[^1] != key) effective.Add(key);
            var result = sim.Step(state, FrameInput.Empty(state.Frame));
            runtime.Add(new { frame = tick + 1, f.MoveId, moveTick = f.MoveElapsedFrames, f.LogicState,
                f.PhaseRemainingFrames, f.HitstopRemainingFrames, frozen = state.ScriptedPause.IsActive || state.SuperPause.Frozen(0),
                x = f.PositionX.ToDouble(), y = f.PositionY.ToDouble(),
                events = result.Events.Select(e => new { e.Type, e.MoveId, e.Frame }).ToArray() });
            state = result.State;
        }
        var expected = whiff.Samples.Select(s => ((string?)s.MoveId, s.MoveTick, s.Phase)).ToArray();
        if (!effective.SequenceEqual(expected))
            throw new InvalidOperationException($"Real state progression differs from frame trace: {mode}/{move.MoveId} {effective.Count}/{expected.Length}");
        if (state.Fighter(0).IsInMove) throw new InvalidOperationException("Nonterminating move");
        if (row.FrameData.HasOffense)
        {
            var rootSamples = whiff.Samples.TakeWhile(s => s.MoveId == move.MoveId).ToArray();
            var actual = rootSamples.Where(s => s.Strike || s.Grab || s.Emission).Select(s => s.Frame).ToArray();
            var configured = row.FrameData.StrikeWindows.Concat(row.FrameData.ThrowWindows).Concat(row.FrameData.EmissionWindows)
                .SelectMany(w => Enumerable.Range(w.First, w.Last - w.First + 1)).Distinct().Order().Where(f => f <= rootSamples.Length).ToArray();
            if (!actual.SequenceEqual(configured)) throw new InvalidOperationException("Window mismatch");
        }
        var contactRuntime = new List<object>();
        foreach (bool guard in new[] { false, true })
        {
            var contactSim = new BattleSimulation(roster);
            var contactState = new BattleState(0, [actor with { PositionX = -20 },
                FighterState.Create(1, 1000, 20, Facing.Left)], BattleState.CurrentStateVersion);
            var contactSamples = new List<object>();
            var contacts = new List<string>();
            for (int tick = 0; tick < 1000 && contactState.Fighter(0).IsInMove; tick++)
            {
                var f = contactState.Fighter(0);
                var step = contactSim.Step(contactState, new FrameInput(contactState.Frame, InputBits.None,
                    guard ? InputBits.Right : InputBits.None));
                var events = step.Events.Select(e => new { e.Frame, e.Type, e.MoveId, e.SourceFighterId, e.TargetFighterId }).ToArray();
                contacts.AddRange(step.Events.Where(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked
                    or BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked or BattleEventType.ThrowHit)
                    .Select(e => e.Type.ToString()));
                contactSamples.Add(new { frame = tick + 1, f.MoveId, f.MoveElapsedFrames, f.LogicState,
                    f.HitstopRemainingFrames, health = step.State.Fighters.Select(x => x.Health).ToArray(), events });
                contactState = step.State;
            }
            contactRuntime.Add(new { guardAttempt = guard, contacts, ticks = contactSamples.Count,
                ended = !contactState.Fighter(0).IsInMove, samples = contactSamples });
            runtimeSamples += contactSamples.Count;
        }
        File.WriteAllText(Path.Combine(output, $"{mode}-{move.MoveId}.json"), JsonSerializer.Serialize(new {
            mode, move.MoveId, statePhases = new[] { move.StartupFrames, move.ActiveFrames, move.RecoveryFrames },
            data = row.FrameData, row.ActionBufferFrames, chains, runtime, contactRuntime
        }, json));
        summaries.Add(new { mode, move.MoveId, row.StartupFrames, row.ActiveFrames, row.RecoveryFrames,
            row.ActionBufferFrames, row.FrameData, whiffChainTotal = whiff.TotalFrames,
            whiffChainRecovery = whiff.RecoveryFrames,
            contactChains = chains.Where(c => c.Outcome == "contact").Select(c => new { c.ContactTick, c.TotalFrames, c.RecoveryFrames }),
            runtimeWallTicks = runtime.Count, effectiveTicks = effective.Count, verified = true });
        moves++; samples += chains.Sum(c => c.Samples.Count); runtimeSamples += runtime.Count;
    }
}
File.WriteAllText(Path.Combine(output, "summary.json"), JsonSerializer.Serialize(new { moves, samples, runtimeSamples, summaries }, json));
Console.WriteLine($"Verified {moves} moves, {samples} effective chain samples, {runtimeSamples} BattleSimulation ticks.");
