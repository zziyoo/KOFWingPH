using System.Diagnostics;
using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

namespace AdaptiveLab;

internal sealed record Bot(string Name, ModelPackage? Network = null,
    AiDifficulty Difficulty = AiDifficulty.Normal, AiTactic Tactic = AiTactic.Balanced)
{
    public static readonly Bot Teacher = new("teacher");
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
    private readonly Queue<InputBits> _plan = new();

    public Pilot(Bot bot, int seat, uint seed, FightRoster roster)
    {
        (_bot, _seat, _random) = (bot, seat, seed);
        if (bot.Network == null && bot != Bot.Teacher)
        {
            _controller = new AiController(AiDifficultyProfile.For(bot.Difficulty), bot.Tactic);
            _brain = new AiPolicyState(0, seed, roster.Fighter(seat).FighterId) { Player = seat };
        }
    }

    public float[]? Seen => _delay.Seen;

    public InputBits Act(TrainingArena arena, float[] view)
    {
        if (_controller != null)
        {
            var choice = _controller.Decide(new AiObservation(arena.State, arena.Roster, _seat), _brain!);
            _brain = choice.State;
            return choice.Bits;
        }
        var seen = Seen;
        _delay.Commit(view);
        if (seen == null) return InputBits.None;
        var action = _bot.Network == null ? Demonstrate(seen) : PolicyActions.Sample(_bot.Network, seen, ref _random);
        return Vision.Mirror(action, _seat);
    }

    private InputBits Demonstrate(float[] seen)
    {
        if (_plan.TryDequeue(out var next)) return next;
        var forward = seen[0] >= 0 ? InputBits.Right : InputBits.Left;
        var back = Vision.Mirror(forward, 1);
        int roll = (int)((_random = AiRandom.Next(_random)) % 100);
        float distance = seen[1] * 320;
        if ((seen[30] > 0 && distance < 100 || seen[38] > 0) && roll < 68)
            return back | (roll < 45 ? InputBits.Down : InputBits.None);
        if (seen[13] > 0 || seen[14] > 0) return InputBits.None;
        if (distance > 75 && roll < 94) return forward;
        if (distance > 75 || roll < 15)
        {
            _plan.Enqueue(InputBits.Down | forward);
            _plan.Enqueue(forward | InputBits.LightPunch);
            _plan.Enqueue(InputBits.None);
            return InputBits.Down;
        }
        _plan.Enqueue(InputBits.None);
        _plan.Enqueue(InputBits.None);
        return roll switch
        {
            < 44 => InputBits.LightPunch,
            < 63 => InputBits.Down | InputBits.LightKick,
            < 89 => InputBits.HeavyKick,
            _ => InputBits.HeavyKick | InputBits.HeavyPunch
        };
    }
}

internal readonly record struct Sample(float[] View, InputBits Keys, float Reward = 0);

internal sealed class Round
{
    public int Frames, Damage, Taken, Attacking, Defending, Outcome, HeldFrames, MultiButton, ButtonFrames;
    public bool Timeout;
    public DuelReplay? Replay;
    public float Reward;
    public readonly Dictionary<string, int> Moves = new();
    public readonly List<Sample> Steps = new();
}

internal sealed record Trial(Bot Subject, Bot Opponent, int Seat, uint Seed,
    ArenaStage Stage, bool Learn = false, LocalRecorder? Capture = null, bool RecordReplay = false);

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
        var round = new Round();
        InputBits previous = InputBits.None;
        while (!arena.Done)
        {
            var before = arena.State;
            var view = arena.Observe(seat);
            var seen = subject.Seen;
            var a = subject.Act(arena, view);
            var b = rival.Act(arena, arena.Observe(1 - seat));
            float reward = seat == 0 ? arena.Step(a, b) : -arena.Step(b, a);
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
        return new
        {
            games = rounds.Length, frames, wins = rounds.Count(r => r.Outcome > 0), draws = rounds.Count(r => r.Outcome == 0),
            winRate = rounds.Average(r => r.Outcome > 0 ? 1d : 0d), timeouts = rounds.Count(r => r.Timeout),
            dealt = rounds.Average(r => r.Damage), taken = rounds.Average(r => r.Taken),
            heldRate = rounds.Sum(r => r.HeldFrames) / frames, buttonRate = rounds.Sum(r => r.ButtonFrames) / frames,
            multiButtonRate = rounds.Sum(r => r.MultiButton) / frames,
            attackRate = rounds.Sum(r => r.Attacking) / frames, guardRate = rounds.Sum(r => r.Defending) / frames,
            movesPer1000 = rounds.SelectMany(r => r.Moves).GroupBy(m => m.Key)
                .OrderByDescending(g => g.Sum(m => m.Value)).ToDictionary(g => g.Key, g => g.Sum(m => m.Value) * 1000 / frames)
        };
    }
}
