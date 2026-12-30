using System.Text.Json.Serialization;
using NewKOF.AiExchange;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;

namespace NewKOF.AiPolicies;

public sealed record RecordingSetup(string P1, string P1Sha256, string P2, string P2Sha256, string Stage,
    int Wins, int MaxRounds, int Seconds, int? ActionBuffer);
public sealed record RoundSummary(int Round, int OpeningInputs, int Frames, int MaskedFrames,
    int Restores, int P1Wins, int P2Wins, string Reason, string LastWitness);
public sealed record PrioritySummary(int Version, int Clashes, int Reflections, string Sha256);
public sealed record RecordingReport(RecordingSetup Setup, IReadOnlyList<RoundSummary> Rounds,
    string Outcome, RewardReport Rewards)
{
    public int Version => 1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PrioritySummary? Priority { get; internal init; }
    public int RecordingVersion => LocalMatchFile.Schema;
    public string InputSource => "local-1v1/submitted-world-bits";
    public string Profile => Setup.Stage == RecordingProfile.Tower ? "public-examples/v1" : "public-priority/v1";
    public string ConfirmationHistory => "unavailable";
    public string ActorIdentity => "unknown";
}

// One seat of one verified commit. Neither a submitted level nor a resolved
// engine move identifies a player's action label. Never adapt this to a
// labeled IImitationSource by silently substituting either field.
public sealed record RecordingSample(string FileSha256, int Seat, Observation Before, Observation After,
    InputBits Submitted, InputBits Effective, bool InOutro, RoundEndReason Reason, MatchOutcome Outcome,
    string StateBeforeSha256, string StateAfterSha256, string WitnessSha256, IReadOnlyList<RewardFact> Facts)
{
    public IReadOnlyList<PriorityFact> Priority { get; internal init; } = Array.Empty<PriorityFact>();
    public string? PlayerActionLabel => null;
    public bool RoundEnded => Reason != RoundEndReason.None;
    public bool MatchEnded => Outcome != MatchOutcome.None;
}

/// <summary>Read a single explicitly selected local NKMR. No prediction, directory or external label input.</summary>
public sealed class RecordingEvaluation
{
    private sealed record Tick(int Round, FrameInput Submitted, FrameInput Effective, Views Before, Views After,
        bool InOutro, RoundEndReason Reason, MatchOutcome Outcome, string Pre, string Post, string Witness, PriorityFact[] Priority);

    private readonly Tick[] _ticks;
    private readonly RecordingReport _report;
    public RewardLedger Ledger { get; }
    public IReadOnlyList<CommittedInput> OpeningInputs { get; }
    public RecordingReport Evaluate(RewardWeights? weights = null) =>
        weights == null ? _report : _report with { Rewards = Ledger.Evaluate(weights) };

    private RecordingEvaluation(RecordingProfile profile, List<Tick> ticks, List<CommittedInput> openings,
        List<RoundSummary> rounds, RewardLedger ledger)
    {
        _ticks = ticks.ToArray();
        Ledger = ledger;
        OpeningInputs = openings.AsReadOnly();
        var h = profile.Header;
        PrioritySummary? priority = null;
        if (profile.UsesPriority)
        {
            var facts = _ticks.SelectMany(t => t.Priority.Select(f => new { t.Round, Fact = f })).ToArray();
            int clashes = facts.Count(x => x.Fact.Type == BattleEventType.ProjectileClash && x.Fact.Seat == 0);
            int turns = facts.Count(x => x.Fact.Type == BattleEventType.ProjectileReflected);
            priority = new(1, clashes, turns, Wire.Hash(Wire.Json(new { Version = 1, ledger.Source, facts })));
        }
        _report = new(new(h.Player1, profile.FirstHash, h.Player2, profile.SecondHash, h.Stage,
            h.Wins, h.MaxRounds, h.Seconds, h.ActionBuffer), rounds.AsReadOnly(),
            _ticks[^1].Outcome.ToString(), Ledger.Evaluate()) { Priority = priority };
    }

    public IEnumerable<RecordingSample> Samples(int seat)
    {
        if (seat is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(seat));
        int index = 0;
        foreach (var t in _ticks)
        {
            int frame = t.Submitted.Frame;
            var facts = new List<RewardFact>();
            while (index < Ledger.Facts.Count)
            {
                var fact = Ledger.Facts[index];
                if (fact.Round != t.Round || fact.Frame != frame) break;
                if (fact.Seat == seat) facts.Add(fact);
                index++;
            }
            yield return new(Ledger.Source.Sha256, seat, t.Before.For(seat, t.Round, frame),
                t.After.For(seat, t.Round, frame + 1), t.Submitted.ForPlayer(seat), t.Effective.ForPlayer(seat),
                t.InOutro, t.Reason, t.Outcome, t.Pre, t.Post, t.Witness, facts.AsReadOnly())
            {
                Priority = t.Priority.Length == 0 ? Array.Empty<PriorityFact>() :
                    Array.AsReadOnly(t.Priority.Where(f => f.Seat == seat).ToArray())
            };
        }
    }

    public static RecordingEvaluation Open(string path)
    {
        string local = AiExchange.Program.Local(path);
        var file = LocalMatchFile.Load(Path.GetDirectoryName(local) ?? throw new ArgumentException(),
            Path.GetFileName(local), out string sha);
        return FromLoaded(file, sha);
    }

    internal static RecordingEvaluation FromLoaded(LocalMatchFile file, string sha)
    {
        var profile = new RecordingProfile(file.Header);
        if (profile.Header != file.Header) throw new InvalidDataException("Configuration mismatch.");
        try { return Verify(file, sha, profile); }
        catch (InvalidOperationException ex) { throw new InvalidDataException("Invalid replay transition.", ex); }
    }

    private static RecordingEvaluation Verify(LocalMatchFile file, string sha, RecordingProfile profile)
    {
        var h = file.Header;
        var builder = new RewardBuilder();
        builder.BeginRecording(new("NKMR", "local-1v1/v1", sha, h.Configuration, null, h.DamageSeed,
            null, BattleState.CurrentStateVersion));
        var timeline = new LocalMatchTimeline(h, file);
        var ticks = new List<Tick>();
        var openings = new List<CommittedInput>();
        var rounds = new List<RoundSummary>();
        var flags = new SortedDictionary<string, int>(StringComparer.Ordinal);
        MatchSession match = null!;
        byte[]? witness = null;
        match = profile.Session(frame =>
        {
            if (witness != null || timeline.LastInput is not { } submitted)
                throw new InvalidDataException("Expected one submitted input.");
            witness = timeline.Observe(frame, submitted, match.State, match.CurrentRound!.LastCommittedStep!.Input);
        });

        foreach (var (saved, round) in file.Rounds.Select((r, i) => (r, i + 1)))
        {
            if (round > 1) match.StartNextRound();
            var session = match.CurrentRound!;
            var credit = new CreditRound(profile);
            timeline.BeginRound(round, saved.Opening);
            session.Scheduler.Pause();
            session.PrimeOpeningInputs(saved.Opening, match.RoundInputBuffer);
            builder.PrimeRound(credit, round, saved.Opening);
            openings.AddRange(saved.Opening.Select(x => new CommittedInput(round, x)));
            var simulation = new BattleSimulation(profile.Roster, profile.Stage, playRoundEndOutro: true,
                winnerRoundNumber: round, sourceMatch: match.CurrentSourceRound);
            BattleState? shadow = null;
            int masked = 0, restores = 0;
            string pre = Wire.Hash(BattleCheckpoint.Write(session.CurrentState));
            var views = Views.From(session.CurrentState, match.State);
            foreach (var row in saved.Frames)
            {
                var before = session.CurrentState;
                if (shadow == null || before.Frame % 300 == 0 || before.Projectiles.Any(p => p.ReflectionCount > 0))
                {
                    shadow = BattleCheckpoint.Read(BattleCheckpoint.Write(before));
                    restores++;
                }
                witness = null;
                match.StepExact(1, timeline);
                if (witness == null || !match.IsFrameSyncIntact || timeline.LastInput != row.Input)
                    throw new InvalidDataException("Missing verified commit.");
                var step = session.LastCommittedStep!;
                var check = simulation.Step(shadow, row.Input);
                CreditAudit.CheckShadow(step, check);
                if (!step.Contacts.SequenceEqual(check.Contacts) ||
                    !step.ObjectContacts.SequenceEqual(check.ObjectContacts) ||
                    !step.TargetAcquisitions.SequenceEqual(check.TargetAcquisitions))
                    throw new InvalidDataException("Checkpoint contact divergence.");
                shadow = check.State;
                builder.Commit(credit, round, before, step, match.State.Outcome);
                if (row.Input != step.Input) masked++;
                var after = Views.From(step.State, match.State);
                string post = Wire.Hash(BattleCheckpoint.Write(step.State));
                ticks.Add(new(round, row.Input, step.Input, views, after, before.RoundOutro.IsActive,
                    step.State.Round.Reason, match.State.Outcome, pre, post, Convert.ToHexString(witness),
                    credit.PriorityFacts.ToArray()));
                (pre, views) = (post, after);
            }
            if (timeline.RemainingInRound != 0 || match.State.RoundsPlayed != round ||
                !session.CurrentState.Round.IsFinished)
                throw new InvalidDataException("Incomplete round.");
            rounds.Add(new(round, saved.Opening.Length, saved.Frames.Length, masked, restores,
                match.State.P1Wins, match.State.P2Wins, match.State.CurrentRoundReason.ToString(), ticks[^1].Witness));
            foreach (var (key, count) in credit.Flags) flags[key] = flags.GetValueOrDefault(key) + count;
        }
        if (match.State.Phase != MatchPhase.MatchFinished || ticks.Count != timeline.Total ||
            ticks.Count != file.Rounds.Sum(r => r.Frames.Length))
            throw new InvalidDataException("Incomplete recording.");
        return new(profile, ticks, openings, rounds, builder.Finish(flags));
    }
}
