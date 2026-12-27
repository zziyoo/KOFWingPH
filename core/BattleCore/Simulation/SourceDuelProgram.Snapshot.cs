using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceDuelProgram
{
    /// <summary>An immutable, host-bound copy-on-write battle checkpoint. Scene is a detached view.</summary>
    public sealed class Snapshot
    {
        private static readonly JsonSerializerOptions FingerprintOptions = new() { IncludeFields = true };
        private readonly BattleSimulation _host;
        private readonly SourceDuelProgram _program;
        private readonly World _world;
        private readonly BattleState _state;

        public bool Done => _world.Done;
        public int RoundNumber => _world.Round;
        public int Phase => Stepper.PhaseOf(_world);
        public DuelScene Scene => new Stepper(_program, _world).Scene();
        public string Fingerprint => Convert.ToHexString(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(_world, FingerprintOptions)));

        private static FighterState RootState(Actor a) =>
            new SourceDuelRoot(a.Seat, a.Id, a.Owner, a.State, a.Prev, a.Time, a.Pending, a.Ctrl,
                a.Kind, a.Move, a.Physics, a.Anim, a.AnimOwner, a.Index + 1, a.Age, a.Draw + 1, a.Clock,
                a.Facing, a.X, a.Y, a.Vx, a.Vy, a.Life, a.Power, a.Pause, a.Contact, a.Hit.Damage,
                a.Hit.Guarded, a.KO).Project();

        private Snapshot(BattleSimulation host, SourceDuelProgram program, World world)
        {
            _host = host;
            _program = program;
            _world = world;
            // Round refers to the completed round. The source KO wait and win pose are
            // still executable until the last fade frame, including between two rounds.
            var round = world.RoundOver
                ? RoundState.FromFinalHealth(RoundState.InProgress, world.Roots[0].Life, world.Roots[1].Life)
                : RoundState.InProgress;
            if (world.RoundOver && (!round.IsFinished || round.WinnerFighterId != world.Winner))
                throw new InvalidOperationException("Source round verdict disagrees with final health.");
            _state = new BattleState(world.Frame, Array.ConvertAll(world.Roots, RootState),
                BattleState.SourceDuelVersion, round, roundTimerRemainingFrames: world.Timer) {
                SourceDuel = this, SourceRandom = world.Random
            };
        }

        internal static BattleState Begin(BattleSimulation host, SourceDuelProgram program)
        {
            var world = new World();
            new Stepper(program, world).StartRound();
            return new Snapshot(host, program, world)._state;
        }

        internal BattleStepResult Advance(BattleSimulation host, BattleState state, FrameInput input)
        {
            if (host != _host || !ReferenceEquals(state, _state))
                throw new ArgumentException("Foreign or altered duel checkpoint.", nameof(state));
            if (input.Frame != state.Frame) throw new InvalidOperationException("Duel frame mismatch.");
            if (Done) throw new InvalidOperationException("The match has ended.");
            int p1 = Physical(input.Player1), p2 = Physical(input.Player2);
            var next = _world.Copy();
            var stepper = new Stepper(_program, next);
            stepper.Run(p1, p2);
            var committed = new Snapshot(host, _program, next)._state;
            return stepper.Result(input, committed);
        }
    }

    // The package maps a/b to kicks and x/y to punches. Preserve opposed directions;
    // SOCD filtering belongs to each actor's reader, after physical input translation.
    private static InputBits Normalize(int bits)
    {
        if ((bits & ~1471) != 0) throw new ArgumentOutOfRangeException(nameof(bits));
        return (InputBits)((bits & 15) | ((bits & 48) << 2) | ((bits & 384) >> 3) | ((bits & 1024) >> 1));
    }

    private static int Physical(InputBits keys)
    {
        const InputBits allowed = InputBits.Up | InputBits.Down | InputBits.Left | InputBits.Right |
            InputBits.LightPunch | InputBits.HeavyPunch | InputBits.LightKick | InputBits.HeavyKick | InputBits.Start;
        if ((keys & ~allowed) != 0) throw new ArgumentOutOfRangeException(nameof(keys));
        int bits = (int)keys;
        return (bits & 15) | ((bits & 192) >> 2) | ((bits & 48) << 3) | ((bits & 512) << 1);
    }

    public sealed class Checkpoint
    {
        internal BattleSimulation Owner { get; }
        internal BattleState State { get; }
        internal Checkpoint(BattleSimulation owner, BattleState state) => (Owner, State) = (owner, state);
        public string Fingerprint => State.SourceDuel!.Fingerprint;
    }

    /// <summary>Convenience input port. Every committed frame goes through BattleSimulation.Step.</summary>
    public sealed class Session
    {
        private readonly BattleSimulation _simulation;
        private BattleState _state;

        internal Session(SourceDuelProgram program)
        {
            _simulation = BattleSimulation.CreateSourceDuel(program, hidden: true);
            _state = _simulation.BeginSourceDuel();
        }

        public Checkpoint Save() => new(_simulation, _state);
        public void Restore(Checkpoint cut)
        {
            ArgumentNullException.ThrowIfNull(cut);
            if (cut.Owner != _simulation) throw new ArgumentException("Foreign duel checkpoint.", nameof(cut));
            _state = cut.State;
        }

        public int Frame => _state.Frame;
        public bool Done => _state.SourceDuel!.Done;
        public DuelScene Current => _state.SourceDuel!.Scene;

        public DuelFrame Step(int p1, int p2)
        {
            var input = new FrameInput(Frame, Normalize(p1), Normalize(p2));
            var result = _simulation.Step(_state, input);
            var next = result.State.SourceDuel!;
            var view = new DuelFrame(result.FrameAfter,
                [Physical(result.Input.Player1), Physical(result.Input.Player2)],
                next.Done, [.. result.SourceDuelEvents!], next.Scene);
            _state = result.State;
            return view;
        }
    }
}
