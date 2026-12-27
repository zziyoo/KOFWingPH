using System.Diagnostics;
using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

namespace AdaptiveLab;

internal sealed record Bot(string Name, ModelPackage? Network = null,
    AiDifficulty Difficulty = AiDifficulty.Normal, AiTactic Tactic = AiTactic.Balanced,
    int Drill = -1, bool RetimedLegacy = false)
{
    public static readonly Bot Teacher = new("teacher", Drill: 0);
    public static Bot Exercise(int drill) => new($"drill{drill}", Drill: drill);
    public static readonly Bot Rule = new("rule");
    public static readonly Bot Offense = new("rush", null, AiDifficulty.Hard, AiTactic.Offensive);
    public static readonly Bot Guard = new("guard", null, AiDifficulty.Easy, AiTactic.Defensive);
    public static readonly Bot Gate = new("gate", null, AiDifficulty.Normal, AiTactic.Defensive);
}

// A small reproducible demonstration controller. It sees exactly the same delayed projection as the student.
internal sealed class Pilot
{
    private readonly Bot _bot;
    private readonly int _seat;
    private readonly ReactionWindow _delay = new();
    private readonly AiController? _controller;
    private AiPolicyState? _brain;
    private uint _random;
    private readonly TemporalController? _policy;
    public PolicyDecision? Decision => _policy?.Decision;

    public Pilot(Bot bot, int seat, uint seed, FightRoster roster)
    {
        (_bot, _seat, _random) = (bot, seat, seed);
        if (bot.Drill >= 0 || bot.Network != null && (!bot.Network.IsLegacy || bot.RetimedLegacy))
            _policy = new TemporalController(bot.Network, bot.Difficulty, seed, bot.Drill);
        else if (bot.Network == null)
        {
            _controller = new AiController(AiDifficultyProfile.For(bot.Difficulty), bot.Tactic);
            _brain = new AiPolicyState(0, seed, roster.Fighter(seat).FighterId) { Player = seat };
        }
    }

    public float[]? Seen => _delay.Seen;

    public InputBits Act(TrainingArena arena, float[] view)
    {
        if (_policy != null) return Vision.Mirror(_policy.Tick(view), _seat);
        if (_controller != null)
        {
            var choice = _controller.Decide(new AiObservation(arena.State, arena.Roster, _seat), _brain!);
            _brain = choice.State;
            return choice.Bits;
        }
        var seen = Seen;
        _delay.Commit(view);
        if (seen == null) return InputBits.None;
        // The original M1 clock is also the live v1 clock.
        var action = PolicyActions.Sample(_bot.Network!, seen, ref _random);
        return Vision.Mirror(action, _seat);
    }
}

internal readonly record struct Sample(float[] View, InputBits Keys, float Reward = 0);

internal sealed class Round
{
    public required CombatMetrics Metrics;
    public CombatMetrics? OpponentMetrics;
    public int CloseFrames;
    public readonly List<PolicyDecision> Decisions = new();
    public readonly List<int> DecisionFrames = new();
    public readonly List<float> Returns = new();
    public readonly List<float> ContactReturns = new();
    public int Frames, Damage, Taken, Attacking, Defending, Outcome, HeldFrames, MultiButton, ButtonFrames;
    public bool Timeout;
    public DuelReplay? Replay;
    public float Reward;
    public readonly Dictionary<string, int> Moves = new();
    public readonly List<Sample> Steps = new();
}

internal sealed record Trial(Bot Subject, Bot Opponent, int Seat, uint Seed,
    ArenaStage Stage, bool Learn = false, LocalRecorder? Capture = null, bool RecordReplay = false,
    bool Diagnose = false, bool TraceDecisions = false);

internal sealed class Matches(FightRoster roster, int workers, int seconds)
{
    public FightRoster Roster => roster;
    public long Frames { get; private set; }
    public TimeSpan Elapsed { get; private set; }
    public Round[] Play(Trial[] trials)
    {
        var results = new Round[trials.Length];
        var sw = Stopwatch.StartNew();
        Parallel.For(0, trials.Length, new ParallelOptions { MaxDegreeOfParallelism = workers },
            i => results[i] = Fight(trials[i]));
        Elapsed += sw.Elapsed;
        Frames += results.Sum(x => x.Frames);
        return results;
    }

    private Round Fight(Trial trial)
    {
        int seat = trial.Seat;
        var arena = new TrainingArena(roster, seconds, trial.Stage);
        arena.Reset(trial.Seed);
        var subject = new Pilot(trial.Subject, seat, trial.Seed ^ 0xBAC5397Du, roster);
        var rival = new Pilot(trial.Opponent, 1 - seat, trial.Seed ^ 0xA511E9B3u, roster);
        bool trace = trial.Learn && trial.TraceDecisions;
        var round = new Round { Metrics = new CombatMetrics(roster, seat, trace) };
        if (trial.Diagnose) round.OpponentMetrics = new CombatMetrics(roster, 1 - seat);
        // Pair every shared decision with the legacy four-frame FIFO and the
        // actual first chord. Never charge M1 extra visits for long sequences.
        var legacy = trial.Learn && trial.Subject.Drill == TimingTeacher.Teacher ? new ReactionWindow() : null;
        InputBits previous = InputBits.None;
        while (!arena.Done)
        {
            var before = arena.State;
            var view = arena.Observe(seat);
            var seen = subject.Seen;
            var a = subject.Act(arena, view);
            var b = rival.Act(arena, arena.Observe(1 - seat));
            int misses = round.Metrics.GroundWhiffs;
            float reward = seat == 0 ? arena.Step(a, b) : -arena.Step(b, a);
            round.Metrics.Add(before, a, arena.State, arena.Events);
            round.OpponentMetrics?.Add(before, b, arena.State, arena.Events);
            if (view[1] * 320 < 75) round.CloseFrames++;
            if (trial.Learn && subject.Decision is { } decision)
            {
                round.Decisions.Add(decision);
                if (trace) round.DecisionFrames.Add(before.Frame);
                round.Returns.Add(0);
                if (trial.Subject.Drill == FollowTeacher.Teacher) round.ContactReturns.Add(0);
                if (legacy != null)
                {
                    round.Steps.Add(new Sample(legacy.Seen!, Vision.Mirror(a, seat)));
                    round.ContactReturns.Add(0);
                }
            }
            legacy?.Commit(view);
            if (round.ContactReturns.Count > 0)
            {
                // Training-only alternative. Equal terminal weight for every result.
                // Charge each resolved ground miss once, capped at .15 per round.
                float Lost(int i) => (float)(before.Fighter(i).Health - arena.State.Fighter(i).Health)
                    / before.Fighter(i).MaxHealth;
                int penalty = Math.Min(10, round.Metrics.GroundWhiffs) - Math.Min(10, misses);
                int win = !arena.Done || arena.Winner < 0 ? 0 : arena.Winner == seat ? 1 : -1;
                round.ContactReturns[^1] += win + .5f * (Lost(1 - seat) - Lost(seat)) - .015f * penalty;
            }
            if (round.Returns.Count > 0) round.Returns[^1] += reward;
            trial.Capture?.Record(before.Frame, view, a, roster.Fighter(1 - seat).FighterId);
            if (trial.Learn && seen != null) round.Steps.Add(new Sample(seen, Vision.Mirror(a, seat), reward));
            round.Reward += reward;
            round.Frames++;
            if (a != InputBits.None && a == previous) round.HeldFrames++;
            previous = a;
            if ((int)a >= 16) round.ButtonFrames++;
            if (System.Numerics.BitOperations.PopCount((uint)a >> 4) > 1) round.MultiButton++;
            var self = arena.State.Fighter(seat);
            if (self.IsInMove) round.Attacking++;
            if (self.LogicState is FighterLogicState.Blockstun or FighterLogicState.AirBlockstun) round.Defending++;
            if (self.MoveId is { } move && self.MoveStartedFrame != before.Fighter(seat).MoveStartedFrame)
                round.Moves[move] = round.Moves.GetValueOrDefault(move) + 1;
        }
        round.Outcome = arena.Winner < 0 ? 0 : arena.Winner == seat ? 1 : -1;
        round.Timeout = arena.State.Round.IsTimeOver;
        int Loss(int index) => arena.State.Fighter(index).MaxHealth - arena.State.Fighter(index).Health;
        round.Taken = Loss(seat);
        round.Damage = Loss(1 - seat);
        if (trial.RecordReplay) round.Replay = DuelReplay.Capture(arena, seconds);
        return round;
    }

    public static object Summary(Round[] rounds)
    {
        double frames = rounds.Sum(r => r.Frames);
        int commands = rounds.Sum(r => r.Metrics.CommandAttempts);
        int starts = rounds.Sum(r => r.Metrics.CommandStarts);
        int releases = rounds.Sum(r => r.Metrics.Releases);
        var moves = rounds.SelectMany(r => r.Moves).GroupBy(m => m.Key)
            .Select(g => (Id: g.Key, Count: g.Sum(m => m.Value)))
            .OrderByDescending(m => m.Count).ThenBy(m => m.Id, StringComparer.Ordinal).ToArray();
        var diversity = CombatMetrics.MoveDiversity(moves.Select(m => m.Count).ToArray());
        object Takeoffs(string distance)
        {
            var buckets = rounds.Select(r => r.Metrics.Takeoffs[distance]).ToArray();
            return new
            {
                jumps = buckets.Sum(b => b.Jumps), jumpIns = buckets.Sum(b => b.JumpIns),
                repeatJumpIns = buckets.Sum(b => b.RepeatJumpIns), attacks = buckets.Sum(b => b.Attacks),
                whiffs = buckets.Sum(b => b.Whiffs)
            };
        }
        Dictionary<string, int> Breakdown(Func<CombatMetrics, IReadOnlyDictionary<string, int>> read) =>
            rounds.SelectMany(r => read(r.Metrics)).GroupBy(p => p.Key)
                .OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Sum(p => p.Value));
        object Follow(Func<CombatMetrics, CombatMetrics.FollowCounts> read) => new
        {
            Opportunities = rounds.Sum(r => read(r.Metrics).Opportunities),
            Starts = rounds.Sum(r => read(r.Metrics).Starts),
            CommandStarts = rounds.Sum(r => read(r.Metrics).CommandStarts),
            CommandHits = rounds.Sum(r => read(r.Metrics).CommandHits),
            Hits = rounds.Sum(r => read(r.Metrics).Hits)
        };
        object Air(Func<CombatMetrics, CombatMetrics.AirCounts> read) => new
        {
            Opportunities = rounds.Sum(r => read(r.Metrics).Opportunities),
            Hits = rounds.Sum(r => read(r.Metrics).Hits)
        };
        return new
        {
            ownJumps = rounds.Sum(r => r.Metrics.OwnJumps), shortHops = rounds.Sum(r => r.Metrics.ShortHops),
            takeoffs = new { near = Takeoffs("near"), mid = Takeoffs("mid"), far = Takeoffs("far") },
            jumpIns = rounds.Sum(r => r.Metrics.JumpIns), repeatJumpIns = rounds.Sum(r => r.Metrics.RepeatJumpIns),
            quickRepeatJumpIns = rounds.Sum(r => r.Metrics.QuickRepeatJumpIns),
            airWhiffs = rounds.Sum(r => r.Metrics.AirWhiffs), landings = rounds.Sum(r => r.Metrics.Landings),
            landingRecoveries = rounds.Sum(r => r.Metrics.LandingRecoveries),
            landingRecoveryFrames = rounds.Sum(r => r.Metrics.LandingRecoveryFrames),
            landingPunishes = rounds.Sum(r => r.Metrics.LandingPunishes),
            shortWalks = rounds.Sum(r => r.Metrics.ShortWalks), walkFrames = rounds.Sum(r => r.Metrics.WalkFrames),
            lowGuardFrames = rounds.Sum(r => r.Metrics.LowGuardFrames), lowGuardRuns = rounds.Sum(r => r.Metrics.LowGuardRuns),
            longLowGuards = rounds.Sum(r => r.Metrics.LongLowGuards),
            maxLowGuardFrames = rounds.Max(r => r.Metrics.MaxLowGuardFrames), lowBlocks = rounds.Sum(r => r.Metrics.LowBlocks),
            throwAttempts = rounds.Sum(r => r.Metrics.ThrowAttempts), throwHits = rounds.Sum(r => r.Metrics.ThrowHits),
            throwDamage = rounds.Sum(r => r.Metrics.ThrowDamage), connected = rounds.Sum(r => r.Metrics.Connected),
            blockedAttacks = rounds.Sum(r => r.Metrics.BlockedAttacks),
            damagingAttacks = rounds.Sum(r => r.Metrics.DamagingAttacks),
            hitDamage = rounds.Sum(r => r.Metrics.HitDamage), chipDamage = rounds.Sum(r => r.Metrics.ChipDamage),
            commandFailures = commands - starts, failureContexts = Breakdown(m => m.FailureContexts),
            failedCommands = Breakdown(m => m.FailedCommands),
            pressEdges = rounds.Sum(r => r.Metrics.PressEdges), unusedPressEdges = rounds.Sum(r => r.Metrics.UnusedPressEdges),
            pendingPressEdges = rounds.Sum(r => r.Metrics.PendingPressEdges),
            cancels = rounds.Sum(r => r.Metrics.Cancels), guardCancels = rounds.Sum(r => r.Metrics.GuardCancels),
            stops = rounds.Sum(r => r.Metrics.Stops), pokes = rounds.Sum(r => r.Metrics.Pokes),
            presses = rounds.Sum(r => r.Metrics.Presses), releases,
            shortHolds = rounds.Sum(r => r.Metrics.ShortHolds), longHolds = rounds.Sum(r => r.Metrics.LongHolds),
            meanHoldFrames = releases == 0 ? (double?)null : rounds.Sum(r => r.Metrics.ReleasedHoldFrames) / (double)releases,
            moveKinds = moves.Length, moveEntropyBits = diversity.EntropyBits, effectiveMoveKinds = diversity.EffectiveKinds,
            topMoveShare = moves.Length == 0 ? (double?)null : (double)moves[0].Count / moves.Sum(m => m.Count),
            commands, starts, completion = commands == 0 ? (double?)null : (double)starts / commands,
            blocks = rounds.Sum(r => r.Metrics.Blocks), hits = rounds.Sum(r => r.Metrics.Hits),
            normalCombos = rounds.Sum(r => r.Metrics.NormalCombos), combos = rounds.Sum(r => r.Metrics.Combos),
            antiAirs = rounds.Sum(r => r.Metrics.AntiAirs), jumps = rounds.Sum(r => r.Metrics.AntiAirOpportunities),
            afterHit = Follow(m => m.AfterHit), afterBlock = Follow(m => m.AfterBlock),
            afterWhiff = Follow(m => m.AfterWhiff), airEarly = Air(m => m.AirEarly),
            airOnTime = Air(m => m.AirOnTime), airLate = Air(m => m.AirLate), airNoPress = Air(m => m.AirNoPress),
            effective = rounds.Sum(r => r.Metrics.EffectiveAttacks), attacks = rounds.Sum(r => r.Metrics.Attacks),
            whiffs = rounds.Sum(r => r.Metrics.Whiffs), closeRate = rounds.Sum(r => r.CloseFrames) / frames,
            net = rounds.Average(r => r.Damage - r.Taken), timeoutRate = rounds.Average(r => r.Timeout ? 1d : 0d),
            games = rounds.Length, frames, wins = rounds.Count(r => r.Outcome > 0), draws = rounds.Count(r => r.Outcome == 0),
            winRate = rounds.Average(r => r.Outcome > 0 ? 1d : 0d), timeouts = rounds.Count(r => r.Timeout),
            dealt = rounds.Average(r => r.Damage), taken = rounds.Average(r => r.Taken),
            heldRate = rounds.Sum(r => r.HeldFrames) / frames, buttonRate = rounds.Sum(r => r.ButtonFrames) / frames,
            multiButtonRate = rounds.Sum(r => r.MultiButton) / frames,
            attackRate = rounds.Sum(r => r.Attacking) / frames, guardRate = rounds.Sum(r => r.Defending) / frames,
            movesPer1000 = moves.ToDictionary(m => m.Id, m => m.Count * 1000d / frames)
        };
    }
}
