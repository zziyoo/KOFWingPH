using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.AiExchange;

/// <summary>Opt-in offline duels only. No subscription to the game, devices, or training slots.</summary>
public static class Exchange
{
    public static VerifiedMatch Generate(Duel duel, uint seed) => Run(Setup.Create(duel, seed), null);

    /// <summary>Consume full committed world-space FrameInputs with their one-based round.
    /// Input must begin at R1 F0 and end exactly at match completion.</summary>
    public static VerifiedMatch Record(Duel duel, IEnumerable<CommittedInput> inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        return Run(Setup.Create(duel, null), inputs);
    }

    /// <summary>Explicit local recording. Bind a fresh two-seat input transaction on each round.</summary>
    public static VerifiedMatch Capture(Duel duel, Func<int, IInputSource> sourceForRound)
    {
        ArgumentNullException.ThrowIfNull(sourceForRound);
        return Run(Setup.Create(duel, null), null, local: (match, _) => sourceForRound(match.State.RoundNumber));
    }

    // Lab policies replay as committed actions, never as the built-in v1 teacher pair.
    internal static VerifiedMatch Play(Duel duel, Func<MatchSession, FightRoster, AiInputSource> bind,
        Action<MatchEvent>? observe = null) =>
        Run(Setup.Create(duel, null), null, local: bind, observe: observe);

    private sealed class LocalInput(IInputSource source) : IInputSource
    {
        public FrameInput Prepare(int frame)
        {
            var input = source.Prepare(frame);
            if (input.Frame != frame || !Allowed(input, false))
                throw new InvalidDataException($"Invalid local input at F{frame}.");
            return input;
        }

        public void Commit(FrameInput input) => source.Commit(input);
    }

    private static bool Allowed(FrameInput input, bool ai) =>
        ((int)(input.Player1 | input.Player2) & ~(ai ? 0xff : 0x1ff)) == 0;

    public static VerifiedMatch Import(ReadOnlySpan<byte> data)
    {
        var (setup, rows, footer) = Wire.Decode(data);
        var game = Run(setup, rows.Select(r => new CommittedInput(r.Round, r.Input)), rows);
        if (game.Result != footer.Result) throw new InvalidDataException("Incorrect final result.");
        return game;
    }

    private static AiInputSource Policies(Func<BattleState> state, FightRoster roster, InputBuffer buffer,
        uint seed, int round, AiInputSource? snapshot = null) => new(state, roster, buffer,
            new AiController(AiDifficultyProfile.For(AiDifficulty.Hard), AiTactic.Offensive),
            new AiController(AiDifficultyProfile.For(AiDifficulty.Expert), AiTactic.Defensive),
            AiRandom.DeriveSeed(seed, 0, round, 0), snapshot?.PolicyState(0), snapshot?.PolicyState(1),
            phase: "1v1", scope: round);

    private static VerifiedMatch Run(Setup setup, IEnumerable<CommittedInput>? recorded,
        IReadOnlyList<FrameRow>? expected = null, Func<MatchSession, FightRoster, IInputSource>? local = null,
        Action<MatchEvent>? observe = null)
    {
        var header = setup.Header;
        var steps = new List<Step>();
        var match = new MatchSession(setup.Rules, (_, _) => setup.Roster, eventsCommitted: observe);
        match.SelectFighters(header.P1.Id, header.P2.Id);
        match.StartMatch();
        using var tape = recorded?.GetEnumerator();
        int events = 0, restores = 0, restoredFrames = 0;
        while (match.State.IsRoundLive)
        {
            int round = match.State.RoundNumber;
            var ai = header.Seed is uint seed
                ? Policies(() => match.CurrentBattleState!, setup.Roster, match.RoundInputBuffer, seed, round)
                : null;
            IInputSource? live = local == null ? ai :
                new LocalInput(local(match, setup.Roster) ?? throw new InvalidDataException("Missing local input source."));
            RestoredRound? restored = null;
            var roundSession = match.CurrentRound!;
            while (match.State.IsRoundLive)
            {
                var state = roundSession.CurrentState;
                int f = state.Frame;
                if (f >= setup.Rules.RoundTimerFrames) throw new InvalidDataException("Round limit exceeded.");
                var before = Views.From(state, match.State);
                // Snapshots are generated here from local state, never supplied by an exchange.
                if (f == 60 || f > 0 && f % 300 == 0)
                {
                    restored = new RestoredRound(setup, match, ai);
                    restores++;
                }

                if (tape == null)
                    match.StepExact(1, live!);
                else
                {
                    if (!tape.MoveNext()) throw new InvalidDataException($"Missing R{round} F{f}.");
                    var sample = tape.Current;
                    var input = sample.Input;
                    if (sample.Round != round || input.Frame != f || !Allowed(input, ai != null))
                        throw new InvalidDataException($"Invalid input or sequence at R{round} F{f}.");
                    // A synthetic file must also reproduce the claimed seed and policies.
                    // The replay itself is always driven by the actual recorded bits.
                    if (ai != null && ai.Prepare(f) != input)
                        throw new InvalidDataException($"AI decision differs at R{round} F{f}.");
                    match.StepExact(1, _ => input);
                    ai?.Commit(input);
                }

                var committed = roundSession.LastCommittedStep!;
                if (!match.IsFrameSyncIntact || committed.FrameBefore != f || committed.FrameAfter != f + 1 ||
                    ai != null && ai.LastInput != committed.Input)
                    throw new InvalidDataException($"Uncommitted input at R{round} F{f}.");
                byte[] checkpoint = BattleCheckpoint.Write(committed.State);
                var row = new FrameRow(round, committed.Input, before, committed.Events.Count,
                    Wire.Hash(checkpoint), Wire.Hash(Wire.Json(committed.Events)));
                if (expected != null && expected[steps.Count] != row)
                    throw new InvalidDataException($"Feature, event or state mismatch at R{round} F{f}.");
                if (restored != null)
                {
                    restored.Check(committed, checkpoint, ai);
                    restoredFrames++;
                }
                events += row.Events;
                steps.Add(new(row, Views.From(committed.State, match.State),
                    match.State.CurrentRoundReason, match.State.Outcome));
            }
            if (match.State.Phase == MatchPhase.BetweenRounds) match.StartNextRound();
        }

        if (tape?.MoveNext() == true) throw new InvalidDataException("Extra input after terminal frame.");
        var end = match.State;
        if (end.Phase != MatchPhase.MatchFinished) throw new InvalidDataException("Incomplete match.");
        return new(header, steps.ToArray(), new(end.RoundsPlayed, end.P1Wins, end.P2Wins,
            end.Outcome, steps.Count, events, restores, restoredFrames));
    }

    // Independent round suffix, including the AI's immutable decision history and PRNG.
    // The main MatchSession remains the only owner of cross-round transitions and scoring.
    private sealed class RestoredRound
    {
        private readonly BattleSession _battle;
        private readonly AiInputSource? _ai;

        public RestoredRound(Setup setup, MatchSession match, AiInputSource? snapshot)
        {
            int round = match.State.RoundNumber;
            byte[] bytes = BattleCheckpoint.Write(match.CurrentBattleState!);
            var state = BattleCheckpoint.Read(bytes);
            if (!bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(state)))
                throw new InvalidDataException("Noncanonical local checkpoint.");
            _battle = new BattleSession(state, simulation: new BattleSimulation(setup.Roster,
                winnerRoundNumber: round, sourceMatch: match.CurrentSourceRound));
            if (setup.Header.Seed is uint seed)
                _ai = Policies(() => _battle.CurrentState, setup.Roster, new InputBuffer(), seed, round, snapshot);
        }

        public void Check(BattleStepResult original, ReadOnlySpan<byte> bytes, AiInputSource? primary)
        {
            if (_ai == null) _battle.StepExact(1, inputProvider: _ => original.Input);
            else _battle.StepExact(1, inputSource: _ai);
            var step = _battle.LastCommittedStep!;
            if (!_battle.IsFrameSyncIntact || original.Input != step.Input ||
                !step.Events.SequenceEqual(original.Events) || !bytes.SequenceEqual(BattleCheckpoint.Write(step.State)))
                throw new InvalidDataException($"Restored battle differs at F{step.FrameBefore}.");
            if (_ai != null)
                for (int seat = 0; seat < 2; seat++)
                    if (!_ai.PolicyState(seat)!.ContentEquals(primary!.PolicyState(seat)!))
                        throw new InvalidDataException($"Restored policy differs at F{step.FrameBefore}.");
        }
    }
}
