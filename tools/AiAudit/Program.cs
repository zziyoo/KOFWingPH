using System.Diagnostics;
using System.Text.Json;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace AiAudit;

internal sealed record FighterDef(string Key, FighterDefinition Definition);

internal sealed class SeatStats
{
    public int Decisions;
    public int InvalidCommands;
    public int InsufficientSuperAttempts;
    public int AttackActionsStarted;
    public int AttackActionsContacted;
    public int Hits;
    public int DamageDealt;
    public int BlocksCaused;
    public int SuperActions;
    public int SuperHits;
    public int SuperBlocked;
    public int MaxActivations;
    public int GuardDecisions;
    public int ApproachDecisions;
    public int RetreatDecisions;
    public int RunDecisions;
    public int ComboAttempts;
    public int ComboLanded;
    public int ComboHits;
    public int MaxCombo;
    public int HitSequences;
    public int MultiHitSequences;
    public int ProjectileActions;
    public List<string> InvalidSamples = new();
    public readonly Dictionary<string, int> MoveStarts = new(StringComparer.Ordinal);
    public readonly Dictionary<string, int> Actions = new(StringComparer.Ordinal);
}

internal sealed class PendingAction
{
    public required int Seat;
    public required string MoveId;
    public required int Frame;
    public required bool IsProjectile;
    public required bool IsThrow;
    public required bool IsSuper;
    public required bool IsMaxActivation;
    public required int Cost;
    public bool Contacted;
    public bool Hit;
    public bool Blocked;
}

internal sealed class PendingCommand
{
    public required int Seat;
    public required string MoveId;
    public required int Frame;
    public required int PlanFrames;
    public required bool IsSuper;
    public required bool Insufficient;
    public bool Accepted;
    public bool Interrupted;
    public bool IsCombo;
}

internal sealed class CustomScenario
{
    public required string Name;
    public required int Frames;
    public required bool KnockedOut;
    public required double ElapsedMs;
    public required long AllocatedBytes;
    public required SeatStats[] Seats;
    public required int TotalHits;
    public required int TotalBlocks;
    public required int TotalDamage;
}

internal sealed class ScenarioResult
{
    public required string Name;
    public required int Frames;
    public required int Rounds;
    public required bool Finished;
    public required bool KnockedOut;
    public required double ElapsedMs;
    public required long AllocatedBytes;
    public required SeatStats[] Seats;
}

internal static partial class Program
{
    private sealed record Config(AiDifficulty Difficulty, AiTactic Tactic);

    private static int Main(string[] args)
    {
        string root = Directory.GetCurrentDirectory();
        string output = Path.Combine(root, "build", "ai-audit.json");
        string suite = "core";
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--root" && i + 1 < args.Length) root = Path.GetFullPath(args[++i]);
            else if (args[i] == "--out" && i + 1 < args.Length) output = Path.GetFullPath(args[++i]);
            else if (args[i] == "--suite" && i + 1 < args.Length) suite = args[++i];
        }

        var fighters = LoadFighters(root);
        var scenarios = BuildScenarios(suite, fighters);
        var results = new List<ScenarioResult>();
        long totalAllocBefore = GC.GetAllocatedBytesForCurrentThread();
        foreach (var (name, first, second, cfg1, cfg2, seed, roundSeconds) in scenarios)
        {
            var result = RunScenario(name, first, second, cfg1, cfg2, seed, roundSeconds);
            results.Add(result);
        }
        long totalAlloc = GC.GetAllocatedBytesForCurrentThread() - totalAllocBefore;

        var aggregate = Aggregate(results);
        var custom = RunCustomSuite(fighters, suite);
        var report = new
        {
            suite,
            scenarioCount = results.Count,
            totalFrames = results.Sum(r => r.Frames),
            totalAllocatedBytes = totalAlloc,
            aggregate,
            scenarios = results,
            custom
        };
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        File.WriteAllText(output, JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            IncludeFields = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        }));
        Console.WriteLine($"wrote {output}: {results.Count} scenarios, {results.Sum(r => r.Frames)} frames, {totalAlloc / 1048576.0:0.0} MB allocated");
        Console.WriteLine(JsonSerializer.Serialize(aggregate, new JsonSerializerOptions { WriteIndented = false, IncludeFields = true }));
        return 0;
    }

    private static Dictionary<string, FighterDef> LoadFighters(string root)
    {
        FighterDef Load(string path, string key)
        {
            string full = Path.Combine(root, path);
            var result = FighterDataLoader.LoadDocument(File.ReadAllText(full), path);
            return new FighterDef(key, result.Definition);
        }
        return new Dictionary<string, FighterDef>(StringComparer.Ordinal)
        {
            ["Kai"] = Load("data/fighters/Kai.json", "Kai"),
            ["Rei"] = Load("data/fighters/Rei.json", "Rei"),
            ["Terry"] = Load("data/characters/terry98-mvp-d-default/default.fighter.json", "Terry"),
            ["TerryMode2"] = Load("data/characters/terry98-mvp-d-mode2/mode2.fighter.json", "TerryMode2"),
        };
    }

    private static int PlanFrames(FighterDefinition def, string moveId)
    {
        var move = def.FindMoveById(moveId);
        if (move is null) return 1;
        var command = def.Commands.FirstOrDefault(c => c.CommandId == move.CommandId);
        if (command is null) return 1;
        var plan = AiCommandPlanner.Plan(command);
        int last = 0;
        for (int i = 0; i < plan.Count; i++)
            if ((plan[i].Buttons & NewKOF.BattleCore.Input.DirectionResolver.AttackButtons) != 0) last = i;
        return Math.Max(1, last + 1);
    }

    private static List<(string Name, FighterDef First, FighterDef Second, Config FirstConfig, Config SecondConfig, uint Seed, int RoundSeconds)> BuildScenarios(
        string suite, Dictionary<string, FighterDef> fighters)
    {
        var list = new List<(string, FighterDef, FighterDef, Config, Config, uint, int)>();
        var configs = new List<Config>();
        foreach (AiDifficulty d in Enum.GetValues<AiDifficulty>())
        foreach (AiTactic t in Enum.GetValues<AiTactic>())
            configs.Add(new Config(d, t));

        void Mirror(string key, IEnumerable<Config> subset, uint[] seeds)
        {
            var f = fighters[key];
            foreach (var cfg in subset)
            foreach (uint seed in seeds)
                list.Add(($"{key}-mirror-{cfg.Difficulty}-{cfg.Tactic}-s{seed}", f, f, cfg, cfg, seed, 15));
        }
        void Cross(string name, string a, string b, Config ca, Config cb, uint seed)
            => list.Add(($"{name}-{a}-{ca.Difficulty}-{ca.Tactic}-vs-{b}-{cb.Difficulty}-{cb.Tactic}-s{seed}",
                fighters[a], fighters[b], ca, cb, seed, 15));

        if (suite == "quick")
        {
            Mirror("Kai", configs.Where(c => c.Tactic == AiTactic.Balanced), new uint[] { 7 });
            Mirror("Terry", configs.Where(c => c.Difficulty == AiDifficulty.Expert), new uint[] { 7 });
            return list;
        }

        uint[] baseSeeds = { 7, 42 };
        Mirror("Kai", configs, baseSeeds);
        Mirror("Terry", configs, baseSeeds);
        Mirror("TerryMode2", configs.Where(c => c.Difficulty is AiDifficulty.Normal or AiDifficulty.Expert && c.Tactic == AiTactic.Balanced), new uint[] { 7 });
        foreach (uint seed in baseSeeds)
        {
            Cross("cross", "Kai", "Rei", new Config(AiDifficulty.Hard, AiTactic.Balanced), new Config(AiDifficulty.Expert, AiTactic.Offensive), seed);
            Cross("cross", "Kai", "Rei", new Config(AiDifficulty.Normal, AiTactic.Defensive), new Config(AiDifficulty.Normal, AiTactic.Balanced), seed);
            Cross("cross", "Terry", "Kai", new Config(AiDifficulty.Hard, AiTactic.Balanced), new Config(AiDifficulty.Hard, AiTactic.Balanced), seed);
            Cross("cross", "Terry", "Kai", new Config(AiDifficulty.Expert, AiTactic.Offensive), new Config(AiDifficulty.Expert, AiTactic.Defensive), seed);
            Cross("cross", "Terry", "TerryMode2", new Config(AiDifficulty.Normal, AiTactic.Balanced), new Config(AiDifficulty.Normal, AiTactic.Balanced), seed);
        }
        return list;
    }

    private static ScenarioResult RunScenario(string name, FighterDef first, FighterDef second,
        Config cfg1, Config cfg2, uint seed, int roundSeconds)
    {
        var stats = new[] { new SeatStats(), new SeatStats() };
        var events = new List<BattleEvent>();
        var pendingActions = new List<PendingAction>();
        var pendingCommands = new List<PendingCommand>();
        var comboPending = new List<(int Seat, int Frame, string MoveId, bool Landed)>();
        var prevPolicy = new AiPolicyState?[2];
        var prevAction = new[] { "", "" };
        int frames = 0, rounds = 0;
        bool knockedOut = false;
        var sw = Stopwatch.StartNew();
        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        MatchSession match = null!;
        FightRoster RosterFor(string? a, string? b) => new(first.Definition, second.Definition);

        void OnFrame(PresentationFrame frame)
        {
            frames++;
            foreach (BattleEvent evt in frame.Events)
            {
                events.Add(evt);
                int seat = evt.SourceFighterId is 0 or 1 ? evt.SourceFighterId : -1;
                if (seat < 0) continue;
                var st = stats[seat];
                switch (evt.Type)
                {
                    case BattleEventType.MoveStarted:
                    {
                        if (evt.MoveId is not { } mid) break;
                        st.MoveStarts[mid] = st.MoveStarts.GetValueOrDefault(mid) + 1;
                        var move = (seat == 0 ? first : second).Definition.FindMoveById(mid);
                        bool isMax = move?.MaxMode is not null;
                        bool isSuper = move is not null && (move.PowerCost > 0 || move.RequiresMaxMode || move.SuperPause is not null);
                        bool isProjectile = move?.Projectiles.Count > 0;
                        bool isThrow = move?.Throws.Count > 0;
                        bool isAttack = move is not null && (move.Attacks.Count > 0 || isProjectile || isThrow || isMax);
                        if (isAttack)
                        {
                            st.AttackActionsStarted++;
                            if (isProjectile) st.ProjectileActions++;
                        }
                        if (isMax) st.MaxActivations++;
                        if (isSuper) st.SuperActions++;
                        int cost = move is null ? 0 : (move.PowerCost > 0 ? move.PowerCost : move.MaxMode?.PowerCost ?? 0);
                        pendingActions.Add(new PendingAction
                        {
                            Seat = seat, MoveId = mid, Frame = frame.LogicFrame, IsProjectile = isProjectile,
                            IsThrow = isThrow, IsSuper = isSuper, IsMaxActivation = isMax, Cost = cost
                        });
                        // Resolve matching pending decision command.
                        for (int i = pendingCommands.Count - 1; i >= 0; i--)
                        {
                            var pc = pendingCommands[i];
                            if (pc.Seat == seat && pc.MoveId == mid && frame.LogicFrame - pc.Frame <= 40)
                            {
                                pc.Accepted = true;
                                break;
                            }
                        }
                        break;
                    }
                    case BattleEventType.Hit:
                    case BattleEventType.ProjectileHit:
                    case BattleEventType.ThrowHit:
                    {
                        st.Hits++;
                        st.DamageDealt += evt.Amount;
                        bool projectileEvent = evt.Type == BattleEventType.ProjectileHit;
                        PendingAction? matchAction = null;
                        if (!projectileEvent && evt.MoveId is { } hitMove)
                        {
                            for (int i = pendingActions.Count - 1; i >= 0; i--)
                            {
                                var pa = pendingActions[i];
                                if (pa.Seat == seat && pa.MoveId == hitMove && !pa.Contacted)
                                { matchAction = pa; break; }
                            }
                        }
                        if (matchAction is null)
                        {
                            for (int i = pendingActions.Count - 1; i >= 0; i--)
                            {
                                var pa = pendingActions[i];
                                if (pa.Seat != seat || pa.Contacted) continue;
                                if (projectileEvent && !pa.IsProjectile) continue;
                                if (evt.Type == BattleEventType.ThrowHit && !pa.IsThrow) continue;
                                if (!projectileEvent && evt.Type != BattleEventType.ThrowHit && pa.IsThrow) continue;
                                if (frame.LogicFrame - pa.Frame > 260) continue;
                                matchAction = pa; break;
                            }
                        }
                        if (matchAction is not null)
                        {
                            matchAction.Contacted = true;
                            if (!matchAction.Hit) st.AttackActionsContacted++;
                            matchAction.Hit = true;
                            if (matchAction.IsSuper) st.SuperHits++;
                        }
                        // Combo attempts: any hit by this seat shortly after a Combo decision.
                        for (int i = 0; i < comboPending.Count; i++)
                        {
                            var cp = comboPending[i];
                            if (!cp.Landed && cp.Seat == seat && frame.LogicFrame - cp.Frame <= 90)
                                comboPending[i] = cp with { Landed = true };
                        }
                        // Combo count from authoritative defender state.
                        int defender = 1 - seat;
                        int count = frame.StateAfter.Fighter(defender).Combo.Count;
                        if (count >= 2)
                        {
                            st.ComboHits++;
                            if (count > st.MaxCombo) st.MaxCombo = count;
                            if (count == 2) st.MultiHitSequences++;
                        }
                        else if (count == 1)
                        {
                            st.HitSequences++;
                        }
                        break;
                    }
                    case BattleEventType.Blocked:
                    case BattleEventType.ProjectileBlocked:
                    {
                        st.BlocksCaused++;
                        bool projectileEvent = evt.Type == BattleEventType.ProjectileBlocked;
                        for (int i = pendingActions.Count - 1; i >= 0; i--)
                        {
                            var pa = pendingActions[i];
                            if (pa.Seat != seat || pa.Contacted) continue;
                            if (projectileEvent && !pa.IsProjectile) continue;
                            if (frame.LogicFrame - pa.Frame > 260) continue;
                            pa.Contacted = true;
                            pa.Blocked = true;
                            st.AttackActionsContacted++;
                            if (pa.IsSuper) st.SuperBlocked++;
                            break;
                        }
                        break;
                    }
                    case BattleEventType.Knockout:
                    case BattleEventType.DoubleKnockout:
                        knockedOut = true;
                        break;
                }
            }
        }

        match = new MatchSession(new MatchRules(roundTimeSeconds: roundSeconds), RosterFor, framePresented: OnFrame);
        match.SelectFighters(first.Definition.FighterId, second.Definition.FighterId);
        match.StartMatch();
        rounds = Math.Max(rounds, match.State.RoundNumber);
        const int maxFrames = 30000;
        while (match.State.Phase != MatchPhase.MatchFinished && frames < maxFrames)
        {
            var roster = new FightRoster(first.Definition, second.Definition);
            var source = new AiInputSource(() => match.CurrentBattleState!, roster, match.RoundInputBuffer,
                new AiController(AiDifficultyProfile.For(cfg1.Difficulty), cfg1.Tactic),
                new AiController(AiDifficultyProfile.For(cfg2.Difficulty), cfg2.Tactic),
                AiRandom.DeriveSeed(seed, 0, match.State.RoundNumber, 0), scope: match.State.RoundNumber);
            prevPolicy[0] = null; prevPolicy[1] = null;
            prevAction[0] = ""; prevAction[1] = "";
            while (match.State.IsRoundLive && frames < maxFrames)
            {
                var preState = match.CurrentBattleState!;
                match.StepExact(1, source);
                frames++;
                for (int seat = 0; seat < 2; seat++)
                {
                    var pol = source.PolicyState(seat);
                    if (pol is null) continue;
                    if (pol.TargetMove is { } target)
                    {
                        var prev = prevPolicy[seat];
                        bool isNew = prev is null || prev.TargetMove != target || prev.Action != pol.Action &&
                            pol.Action == "Combo";
                        if (prev is null || prev.TargetMove != target)
                        {
                            stats[seat].Decisions++;
                            stats[seat].Actions[pol.Action] = stats[seat].Actions.GetValueOrDefault(pol.Action) + 1;
                            var def = seat == 0 ? first.Definition : second.Definition;
                            var mv = def.FindMoveById(target);
                            bool isSuper = mv is not null && (mv.PowerCost > 0 || mv.RequiresMaxMode || mv.SuperPause is not null);
                            var selfState = preState.Fighter(seat);
                            bool maxActive = selfState.MaxModeRemainingFrames > 0;
                            int cost = mv is null ? 0 : (mv.MaxMode is { } mx ? mx.PowerCost :
                                (maxActive && mv.PowerCostInMaxMode is { } c ? c : mv.PowerCost));
                            bool insufficient = mv is not null && (
                                (mv.MaxMode is not null && (maxActive || selfState.Power < mv.MaxMode.PowerCost)) ||
                                (mv.RequiresMaxMode && !maxActive) ||
                                (mv.RequiresNoMaxMode && maxActive) ||
                                (mv.MaxMode is null && cost > selfState.Power));
                            if (insufficient) stats[seat].InsufficientSuperAttempts++;
                            pendingCommands.Add(new PendingCommand
                            {
                                Seat = seat, MoveId = target, Frame = preState.Frame,
                                PlanFrames = PlanFrames(def, target), IsSuper = isSuper,
                                Insufficient = insufficient, IsCombo = pol.Action == "Combo"
                            });
                            if (pol.Action == "Combo")
                            {
                                stats[seat].ComboAttempts++;
                                comboPending.Add((seat, preState.Frame, target, false));
                            }
                        }
                        prevPolicy[seat] = pol;
                    }
                    else
                    {
                        prevPolicy[seat] = pol;
                    }
                    if (pol.Action != prevAction[seat])
                    {
                        prevAction[seat] = pol.Action;
                        var st = stats[seat];
                        switch (pol.Action)
                        {
                            case "Guard": st.GuardDecisions++; break;
                            case "Approach": st.ApproachDecisions++; break;
                            case "Reposition":
                            case "Retreat": st.RetreatDecisions++; break;
                            case "Run": st.RunDecisions++; break;
                        }
                    }
                }
            }
            if (match.State.Phase == MatchPhase.BetweenRounds)
            {
                rounds++;
                match.StartNextRound();
            }
        }
        sw.Stop();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - allocBefore;

        // Finalize pending commands that never started.
        foreach (var pc in pendingCommands)
            if (!pc.Accepted)
            {
                int deadline = pc.Frame + pc.PlanFrames + 4;
                bool interrupted = events.Any(e => e.TargetFighterId == pc.Seat &&
                    e.Type is BattleEventType.Hit or BattleEventType.ProjectileHit or BattleEventType.ThrowHit or BattleEventType.ThrowTech &&
                    e.Frame >= pc.Frame && e.Frame <= deadline);
                bool roundEndedEarly = frames < deadline;
                if (interrupted || roundEndedEarly) { pc.Interrupted = true; continue; }
                stats[pc.Seat].InvalidCommands++;
                if (stats[pc.Seat].InvalidSamples.Count < 12)
                    stats[pc.Seat].InvalidSamples.Add($"{pc.MoveId}@{pc.Frame}:{(pc.IsCombo ? "combo" : "decision")}:insufficient={pc.Insufficient}:plan={pc.PlanFrames}");
            }
        foreach (var cp in comboPending)
            if (cp.Landed) stats[cp.Seat].ComboLanded++;
        foreach (var pa in pendingActions)
        {
            if (pa.Contacted && !pa.Hit && !pa.Blocked)
                continue;
        }
        // Per-seat breakdown including action counts already recorded at decision transitions.
        return new ScenarioResult
        {
            Name = name, Frames = frames, Rounds = match.State.RoundNumber, Finished = match.State.Phase == MatchPhase.MatchFinished,
            KnockedOut = knockedOut, ElapsedMs = sw.Elapsed.TotalMilliseconds, AllocatedBytes = allocated, Seats = stats
        };
    }

    private static object Aggregate(List<ScenarioResult> results)
    {
        int frames = results.Sum(r => r.Frames);
        int finished = results.Count(r => r.Finished);
        int ko = results.Count(r => r.KnockedOut);
        int hits = results.Sum(r => r.Seats.Sum(s => s.Hits));
        int blocks = results.Sum(r => r.Seats.Sum(s => s.BlocksCaused));
        int actions = results.Sum(r => r.Seats.Sum(s => s.AttackActionsStarted));
        int contacted = results.Sum(r => r.Seats.Sum(s => s.AttackActionsContacted));
        int decisions = results.Sum(r => r.Seats.Sum(s => s.Decisions));
        int invalid = results.Sum(r => r.Seats.Sum(s => s.InvalidCommands));
        int insufficient = results.Sum(r => r.Seats.Sum(s => s.InsufficientSuperAttempts));
        int superActions = results.Sum(r => r.Seats.Sum(s => s.SuperActions));
        int superHits = results.Sum(r => r.Seats.Sum(s => s.SuperHits));
        int superBlocked = results.Sum(r => r.Seats.Sum(s => s.SuperBlocked));
        int maxActivations = results.Sum(r => r.Seats.Sum(s => s.MaxActivations));
        int comboAttempts = results.Sum(r => r.Seats.Sum(s => s.ComboAttempts));
        int comboLanded = results.Sum(r => r.Seats.Sum(s => s.ComboLanded));
        int comboHits = results.Sum(r => r.Seats.Sum(s => s.ComboHits));
        int multiHitSeqs = results.Sum(r => r.Seats.Sum(s => s.MultiHitSequences));
        int hitSeqs = results.Sum(r => r.Seats.Sum(s => s.HitSequences));
        int damage = results.Sum(r => r.Seats.Sum(s => s.DamageDealt));
        int guard = results.Sum(r => r.Seats.Sum(s => s.GuardDecisions));
        int approach = results.Sum(r => r.Seats.Sum(s => s.ApproachDecisions));
        int retreat = results.Sum(r => r.Seats.Sum(s => s.RetreatDecisions));
        double pow = frames / 1000.0;
        return new
        {
            frames,
            finishedScenarios = finished,
            koScenarios = ko,
            koRate = results.Count == 0 ? 0 : (double)ko / results.Count,
            totalHits = hits,
            hitsPer1000Frames = pow == 0 ? 0 : hits / pow,
            totalBlocks = blocks,
            blocksPer1000Frames = pow == 0 ? 0 : blocks / pow,
            totalAttackActions = actions,
            contacted,
            whiffRate = actions == 0 ? 0 : 1.0 - (double)contacted / actions,
            whiffsPer1000Frames = pow == 0 ? 0 : (actions - contacted) / pow,
            decisions,
            invalidCommands = invalid,
            invalidPer1000Decisions = decisions == 0 ? 0 : 1000.0 * invalid / decisions,
            insufficientSuperAttempts = insufficient,
            superActions,
            superHits,
            superBlocked,
            superHitRate = superActions == 0 ? 0 : (double)superHits / superActions,
            superWasteRate = superActions == 0 ? 0 : (double)(superActions - superHits) / superActions,
            maxActivations,
            comboAttempts,
            comboLanded,
            comboCompletionRate = comboAttempts == 0 ? 0 : (double)comboLanded / comboAttempts,
            comboHits,
            multiHitSequences = multiHitSeqs,
            hitSequences = hitSeqs,
            multiHitSequenceRate = hitSeqs == 0 ? 0 : (double)multiHitSeqs / hitSeqs,
            damageDealt = damage,
            guardDecisions = guard,
            approachDecisions = approach,
            retreatDecisions = retreat,
            elapsedMs = results.Sum(r => r.ElapsedMs),
            allocatedMb = results.Sum(r => r.AllocatedBytes) / 1048576.0,
            msPer1000Frames = frames == 0 ? 0 : results.Sum(r => r.ElapsedMs) / (frames / 1000.0),
            kbPer1000Frames = frames == 0 ? 0 : results.Sum(r => r.AllocatedBytes) / 1048.576 / frames,
        };
    }
}
