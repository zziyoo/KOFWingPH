using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>
/// One deterministic 1v1 round, one arena per worker. Only the host can inspect State and Seed.
/// A learned policy receives Observe(seat) and returns physical buttons. No training cheats or setters.
/// </summary>
public sealed partial class TrainingArena
{
    private readonly BattleSimulation _simulation;
    private readonly MatchRules _rules;
    private readonly BattleState?[] _history = new BattleState?[4];
    private readonly List<FrameInput> _inputs = new();
    private readonly bool[] _unconnectedStrike = new bool[2];
    private readonly int[] _whiffs = new int[2];

    public FightRoster Roster => _simulation.Roster;
    public ArenaStage Stage { get; }
    public uint Seed { get; private set; }
    public BattleState State { get; private set; } = null!;
    public bool Done => State.Round.IsFinished;
    public int Winner => State.Round.WinnerFighterId ?? -1;
    public IReadOnlyList<FrameInput> Inputs { get; }
    public IReadOnlyList<BattleEvent> Events { get; private set; } = Array.Empty<BattleEvent>();

    public TrainingArena(FightRoster roster, int seconds = 30, ArenaStage? stage = null)
    {
        ArgumentNullException.ThrowIfNull(roster);
        Stage = stage ?? ArenaStage.Galaxy;
        _rules = new MatchRules(roundsToWin: 1, maxRounds: 1, roundTimeSeconds: seconds);
        _simulation = new BattleSimulation(roster, Stage.Bounds);
        Inputs = _inputs.AsReadOnly();
        Reset(DamageScriptState.DefaultSeed);
    }

    public void Reset(uint seed)
    {
        FighterState Player(int seat)
        {
            var initial = FighterState.Create(seat, 1000, 0, seat == 0 ? Facing.Right : Facing.Left);
            return initial with
            {
                PositionX = seat == 0 ? -Stage.StartHalfDistance : Stage.StartHalfDistance,
                DamageScript = Roster.Fighter(seat).DamageRules == null ? default : DamageScriptState.FromSeed(seed, seat)
            };
        }

        Seed = seed;
        State = new BattleState(0, [Player(0), Player(1)], BattleState.CurrentStateVersion,
            roundTimerRemainingFrames: _rules.RoundTimerFrames);
        Array.Clear(_history);
        Array.Clear(_whiffs);
        Array.Clear(_unconnectedStrike);
        _inputs.Clear();
        Events = Array.Empty<BattleEvent>();
    }

    public float[] Observe(int seat) => Vision.Read(State, seat,
        _inputs.Count == 0 ? InputBits.None : _inputs[^1].ForPlayer(seat), _history[State.Frame % 4]);

    /// <summary>Absolute screen directions. Returns the P1 reward, P2 receives its negative.</summary>
    public float Step(InputBits p1, InputBits p2)
    {
        if (Done) throw new InvalidOperationException("Round is complete. Reset before stepping.");
        if (!Vision.IsLegal(p1)) throw new ArgumentOutOfRangeException(nameof(p1));
        if (!Vision.IsLegal(p2)) throw new ArgumentOutOfRangeException(nameof(p2));

        var before = State;
        var input = new FrameInput(before.Frame, p1, p2);
        var result = _simulation.Step(before, input);
        _history[before.Frame % 4] = before;
        _inputs.Add(input);
        State = result.State;
        Events = result.Events;

        // Only real health loss counts. A hit, block, throw or projectile event need not mean
        // damage, and summing event amounts would also double-count some timeline effects.
        float Loss(int seat) =>
            (float)(before.Fighter(seat).Health - State.Fighter(seat).Health) / before.Fighter(seat).MaxHealth;
        float damage = .25f * (Loss(1) - Loss(0));
        float misses = .001f * (Whiff(before, 1) - Whiff(before, 0));
        float outcome = Winner switch { 0 => 1, 1 => -1, _ => 0 };
        return damage + misses + outcome * (State.Round.IsTimeOver ? .95f : 1);
    }

    // Charge at most once per active melee strike that ends without hit or block. Projectiles can
    // land well after the move ends and throws can resolve later, so neither counts as a missed strike.
    private int Whiff(BattleState before, int seat)
    {
        bool ended = before.Fighter(seat).IsInMove &&
            before.Fighter(seat).MoveStartedFrame != State.Fighter(seat).MoveStartedFrame;
        bool missed = ended && _unconnectedStrike[seat];
        if (ended) _unconnectedStrike[seat] = false;
        foreach (var e in Events)
        {
            if (e.SourceFighterId != seat) continue;
            if (e.Type == BattleEventType.AttackActive) _unconnectedStrike[seat] = true;
            if (e.Type is BattleEventType.Hit or BattleEventType.Blocked)
            {
                _unconnectedStrike[seat] = false;
                if (before.Fighter(seat).MoveId == e.MoveId) missed = false;
            }
        }
        if (!State.Fighter(seat).IsInMove)
        {
            missed |= _unconnectedStrike[seat];
            _unconnectedStrike[seat] = false;
        }
        return missed && ++_whiffs[seat] <= 20 ? 1 : 0;
    }

    /// <summary>Replay the committed input prefix with the same immutable roster, arena and RNG seed.</summary>
    public TrainingArena Replay()
    {
        var copy = new TrainingArena(Roster, _rules.RoundTimeSeconds, Stage);
        copy.Reset(Seed);
        foreach (var frame in Inputs) copy.Step(frame.Player1, frame.Player2);
        return copy;
    }
}
