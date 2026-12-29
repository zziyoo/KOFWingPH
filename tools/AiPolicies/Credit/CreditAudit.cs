using NewKOF.AiExchange;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.AiPolicies;

internal sealed class CreditReport
{
    public int Version => 1;
    public int Frames { get; internal set; }
    public int Rounds { get; internal set; }
    public int Restores { get; internal set; }
    public int InFlightRestores { get; internal set; }
    public int Clashes { get; internal set; }
    public int Replacements { get; internal set; }
    public SeatCredit[] Seats { get; } = [new(), new()];
    public SortedDictionary<string, int> Flags { get; } = new(StringComparer.Ordinal);
}

internal static class CreditAudit
{
    public static CreditReport Load(string path) => Read(ReadLocal(path, Wire.MaxBytes));

    internal static byte[] ReadLocal(string path, int limit)
    {
        using var file = File.OpenRead(AiExchange.Program.Local(path));
        if (file.Length <= 0 || file.Length > limit) throw new InvalidDataException();
        byte[] bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1) throw new InvalidDataException();
        return bytes;
    }

    internal static CreditReport Read(byte[] data, RewardBuilder? rewards = null)
    {
        // Run the existing reader first, including synthetic policy, expiry, terminal
        // score, state, event and canonical input checks. Never accept sidecar events.
        var game = Exchange.Import(data);
        if (!data.AsSpan().SequenceEqual(game.Encode())) throw new InvalidDataException();
        return Replay(data, null, rewards);
    }

    internal static void CheckShadow(BattleStepResult committed, BattleStepResult shadow)
    {
        // Box and anchor provenance is not serialized in v1 event hashes.
        if (committed.Input != shadow.Input || !committed.Events.SequenceEqual(shadow.Events) ||
            !committed.ContactBoxes.SequenceEqual(shadow.ContactBoxes) ||
            !committed.EventAnchors.SequenceEqual(shadow.EventAnchors) ||
            !BattleCheckpoint.Write(committed.State).AsSpan().SequenceEqual(BattleCheckpoint.Write(shadow.State)))
            throw new InvalidDataException("Credit evidence changed after checkpoint restore.");
    }

    private static CreditReport Replay(byte[] data, BlockTrace[]? traces, RewardBuilder? rewards = null)
    {
        var (setup, rows, footer) = Wire.Decode(data);
        rewards?.BeginExchange(setup.Header, data);
        var match = new MatchSession(setup.Rules, (_, _) => setup.Roster);
        match.SelectFighters(setup.Header.P1.Id, setup.Header.P2.Id);
        match.StartMatch();
        var report = new CreditReport();
        while (match.State.IsRoundLive)
        {
            int round = match.State.RoundNumber;
            var ledger = new CreditRound(setup.Roster, traces?.Single(t => t.Round == round), report.Seats, reflections: rewards != null);
            var session = match.CurrentRound!;
            var simulation = new BattleSimulation(setup.Roster, winnerRoundNumber: round,
                sourceMatch: match.CurrentSourceRound);
            BattleState? shadow = null;
            bool spawned = false;
            while (match.State.IsRoundLive)
            {
                var before = session.CurrentState;
                var row = rows[report.Frames];
                if (row.Round != round || row.Input.Frame != before.Frame) throw new InvalidDataException();
                if (shadow == null || spawned || before.Frame == 60 || before.Frame % 300 == 0)
                {
                    shadow = BattleCheckpoint.Read(BattleCheckpoint.Write(before));
                    report.Restores++;
                    if (shadow.Projectiles.Count > 0) report.InFlightRestores++;
                }
                match.StepExact(1, _ => row.Input);
                var step = session.LastCommittedStep!;
                if (!match.IsFrameSyncIntact || step.Input != row.Input ||
                    Wire.Hash(BattleCheckpoint.Write(step.State)) != row.StateSha256 ||
                    Wire.Hash(Wire.Json(step.Events)) != row.EventSha256)
                    throw new InvalidDataException("Audit replay diverged.");
                var check = simulation.Step(shadow, row.Input);
                CheckShadow(step, check);
                shadow = check.State;
                // Only the validated primary transition is allowed to affect rewards.
                if (rewards == null) ledger.Push(before, step);
                else rewards.Commit(ledger, round, before, step, match.State.Outcome);
                spawned = step.State.NextProjectileId != before.NextProjectileId;
                report.Frames++;
            }
            report.Rounds++;
            report.Clashes += ledger.Clashes;
            report.Replacements += ledger.Replacements;
            foreach (var (reason, n) in ledger.Flags) report.Flags[reason] = report.Flags.GetValueOrDefault(reason) + n;
            if (match.State.Phase == MatchPhase.BetweenRounds) match.StartNextRound();
        }
        if (report.Frames != rows.Count || report.Rounds != footer.Result.Rounds ||
            match.State.Outcome != footer.Result.Outcome || match.State.Phase != MatchPhase.MatchFinished ||
            report.Seats.Any(s => s.UnresolvedDamage < 0 || s.BlockDamage > s.CommandDamage ||
                s.CommandDamage > s.MoveDamage))
            throw new InvalidDataException("Incomplete audit.");
        return report;
    }

    // Four pre-update v3 rollouts, not a training or evaluation sweep. This is
    // the only entry that owns both an identified policy and its exact decisions.
    internal static object Control()
    {
        var model = new EdgeModel();
        var initial = EdgeFile.Encode(model);
        var reports = new List<object>();
        const int epsilon = 45;
        foreach (var fighter in EdgePlan.Fighters)
            for (int seat = 0; seat < 2; seat++)
            {
                var f = EdgePlan.Lesson(0, fighter, seat);
                var (game, history) = EdgeArena.Play(f, "curriculum", model, epsilon: epsilon);
                var traces = game.Reinforcement(seat).GroupBy(t => t.Observation.Round)
                    .Select(g => BlockTrace.Replay(f, model, epsilon, g.Key, g)).ToArray();
                // EdgeArena.Play already round-tripped this match through Arena.Verify.
                var audit = Replay(game.Encode(), traces);
                var legacy = new Curriculum();
                var old = legacy.Read(model, f, epsilon, game, history);
                var rewards = traces.SelectMany(t => t.Rewards.OrderBy(p => p.Key).Select(p => p.Value)).ToArray();
                if (traces.Any(t => t.OriginalReward != t.TotalReward) ||
                    old.Count != rewards.Length || legacy.TotalReward != rewards.Sum() ||
                    !initial.AsSpan().SequenceEqual(EdgeFile.Encode(model)))
                    throw new InvalidDataException("Reward or policy changed.");
                reports.Add(new
                {
                    f.Seed, fighter, seat = seat + 1, audit, blocks = rewards.Length,
                    originalReward = legacy.TotalReward, adjustedReward = rewards.Sum(),
                    legacyDamage = legacy.AcrossBlocks, legacyTransfer = legacy.Transferred,
                    exactDamage = traces.Sum(t => t.CrossBlockDamage), exactTransfer = traces.Sum(t => t.Transferred),
                    differentBlocks = old.Where((b, i) => b.Reward != rewards[i]).Count()
                });
            }
        return new { version = 1, epsilon, reports };
    }
}
