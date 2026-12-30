using System.Security.Cryptography;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;
using static NewKOF.AiPolicies.RewardTerm;

namespace NewKOF.AiPolicies.Tests;

public sealed partial class RecordingEvaluationTests : IDisposable
{
    private readonly string _temp = Directory.CreateTempSubdirectory("nkmr-audit-").FullName;
    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private const string Segment = "SegmentedStrike";
    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
    private static RecordingProfile Profile(string first = Segment, string second = Segment, int wins = 1,
        int seconds = 1) => new(new(first, second, RecordingProfile.Tower, "", 15731, wins, 2 * wins - 1, seconds, 7));

    // Drive the actual live input buffer, then serialize with the game writer.
    private static LocalMatchFile Play(RecordingProfile profile, Func<int, int, FrameInput> keys,
        List<ReflectionStudy.Frame>? trace = null, params int[] opening)
    {
        var timeline = new LocalMatchTimeline(profile.Header);
        MatchSession match = null!;
        match = profile.Session(frame =>
        {
            var step = match.CurrentRound!.LastCommittedStep!;
            timeline.Observe(frame, match.RoundInputBuffer.LastInput!.Value, match.State, step.Input);
            trace?.Add(new(frame.StateBefore, step));
        });
        while (match.State.Phase != MatchPhase.MatchFinished)
        {
            if (match.State.Phase == MatchPhase.BetweenRounds) match.StartNextRound();
            var session = match.CurrentRound!;
            int round = match.State.RoundNumber;
            int count = opening.ElementAtOrDefault(round - 1);
            var intro = Enumerable.Range(0, count).Select(i => new FrameInput(i, Down, Down)).ToArray();
            timeline.BeginRound(round, intro);
            session.Scheduler.Pause();
            session.PrimeOpeningInputs(intro, match.RoundInputBuffer);
            session.Scheduler.Resume();
            while (match.State.IsRoundLive)
            {
                var input = keys(round, session.CurrentState.Frame - count);
                match.RoundInputBuffer.Sample(input.Player1, input.Player2);
                Assert.Equal(1, match.Advance(FixedStepScheduler.FixedStepSeconds));
            }
        }
        return Assert.IsType<LocalMatchFile>(timeline.Completed);
    }

    private string Save(LocalMatchFile file)
    {
        string dir = Path.Combine(_temp, Path.GetRandomFileName());
        file.Save(dir);
        return Assert.Single(Directory.GetFiles(dir, "*.nkmr"));
    }

    private static FrameInput Swap(int i, InputBits attack, InputBits other, int seat) =>
        seat == 0 ? new(i, attack, other) : new(i, other, attack);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ConfirmedReflectionHasOneOwnerAcrossCorrectionAndRepeatedEvaluation(int caster)
    {
        var profile = Profile("Audit0", "Audit1");
        var trace = new List<ReflectionStudy.Frame>();
        var tape = Play(profile, (_, i) => Swap(i, i == 0 ? LightKick : None,
            i == 4 ? HeavyPunch : None, caster), trace);
        var reflect = Assert.Single(trace.SelectMany(t => t.Step.Events), e => e.Type == BattleEventType.ProjectileReflected);
        Assert.Equal(1 - caster, reflect.SourceFighterId);
        var (corrected, replayed, duplicates) = LateInputs.Exercise(new(profile.Roster, trace), 4, 1 - caster);
        Assert.Equal((8, 8), (replayed, duplicates));
        var replay = Play(profile, (_, i) => corrected.Frames[i].Step.Input);
        string path = Save(tape);
        var game = RecordingEvaluation.Open(path);
        var second = RecordingEvaluation.Open(Save(replay));
        Assert.Equal(game.Evaluate().Rewards.EvaluationSha256, second.Evaluate().Rewards.EvaluationSha256);
        Assert.Equal(60, game.Samples(caster).Count());
        var facts = game.Ledger.Facts;
        var debit = Assert.Single(facts, f => f.Term == ReturnDamage);
        Assert.Equal((1 - caster, 60), (debit.Seat, debit.Units));
        Assert.True(debit.Frame > reflect.Frame);
        var loss = Assert.Single(facts, f => f.Term == Taken);
        Assert.Equal((caster, debit.Frame, 60), (loss.Seat, loss.Frame, loss.Units));
        Assert.Equal(1 - caster, Assert.Single(facts, f => f.Term == OwnershipChanges).Seat);
        Assert.DoesNotContain(facts, f => f.Term == OrdinaryDamage);
        var report = game.Evaluate().Rewards;
        Assert.Equal((0L, 0L), (report.P1.Score, report.P2.Score));
        var paid = game.Evaluate(new((ReturnDamage, 2), (Taken, -1))).Rewards;
        Assert.Equal(caster == 0 ? (-60L, 120L) : (120L, -60L), (paid.P1.Score, paid.P2.Score));
        Assert.Equal(report.EvidenceSha256, paid.EvidenceSha256);
        Assert.NotEqual(report.EvaluationSha256, paid.EvaluationSha256);
        Assert.Equal(report.EvaluationSha256, game.Evaluate().Rewards.EvaluationSha256);
        Assert.Equal(Hash(File.ReadAllBytes(path)), game.Ledger.Source.Sha256);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ContactGroupsAndHistoryRespectEachRoundAndSeat(int firstSeat)
    {
        var trace = new List<ReflectionStudy.Frame>();
        var tape = Play(Profile(wins: 2, seconds: 2), (round, i) =>
        {
            if (i < 25) return new(i, Right, Left);
            int actor = round == 2 ? 1 - firstSeat : firstSeat;
            var forward = actor == 0 ? Right : Left;
            var attack = i switch { 30 or 31 => Down, 32 => forward, 33 => forward | LightPunch, _ => None };
            return Swap(i, attack, i == 36 ? forward : None, actor);
        }, trace, 0, 2, 11);
        var game = RecordingEvaluation.Open(Save(tape));
        var report = game.Evaluate();
        Assert.Equal(3, report.Rounds.Count);
        Assert.Equal(new[] { 0, 2, 11 }, report.Rounds.Select(r => r.OpeningInputs));
        Assert.Equal(13, game.OpeningInputs.Count);
        Assert.Equal(360, report.Rewards.Frames);
        Assert.Equal(3, game.Ledger.Facts.Count(f => f.Term == Guards));
        Assert.Equal(3, game.Ledger.Facts.Count(f => f.Term == HitContacts));
        Assert.Equal(3, game.Ledger.Facts.Count(f => f.Term == OrdinaryDamage && f.Units == 17));
        Assert.Contains(trace, t => t.Step.State.Fighters.Any(f => f.SettledContactSegments.HasValue));
        foreach (int seat in new[] { 0, 1 })
        {
            var rows = game.Samples(seat).ToArray();
            Assert.Equal(360, rows.Length);
            Assert.Equal(rows.Length, rows.DistinctBy(s => (s.FileSha256, s.Before.Round, s.Before.Frame, s.Seat)).Count());
            Assert.Equal(new[] { 0, 2, 11 }, rows.Where(r => r.Before.Timer == 120).Select(r => r.Before.Frame));
            Assert.Equal(3, rows.Count(r => r.RoundEnded));
            Assert.Same(rows[^1], Assert.Single(rows, r => r.MatchEnded));
            Assert.Equal(game.Ledger.Facts.Where(f => f.Seat == seat), rows.SelectMany(r => r.Facts));
            for (int j = 0; j < rows.Length; ++j)
            {
                var row = rows[j];
                var real = trace[j];
                Assert.Null(row.PlayerActionLabel);
                Assert.Equal(seat, row.Seat);
                Assert.Equal(real.Step.Input.ForPlayer(seat), row.Submitted);
                Assert.Equal(real.Before.Frame, row.Before.Frame);
                Assert.Equal(Hash(BattleCheckpoint.Write(real.Before)), row.StateBeforeSha256);
                Assert.Equal(Hash(BattleCheckpoint.Write(real.Step.State)), row.StateAfterSha256);
                Assert.Equal(real.Step.State.Fighter(seat).Health, row.After.Self.Health);
                Assert.Equal(row.Before.Round, row.After.Round);
                Assert.Equal(row.Before.Frame + 1, row.After.Frame);
                if (!row.RoundEnded) Assert.Equal(row.After, rows[j + 1].Before);
                else if (!row.MatchEnded)
                {
                    Assert.Equal(row.After.Self.Power, rows[j + 1].Before.Self.Power);
                    Assert.Equal(row.After.Self.Wins, rows[j + 1].Before.Self.Wins);
                    Assert.Equal(1000, rows[j + 1].Before.Self.Health);
                }
            }
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => game.Samples(2).ToArray());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void KnockoutOutroKeepsBothWorldLevelsAndTheSingleTerminalCommit(int winner)
    {
        var tape = Play(Profile(seconds: 20), (_, i) =>
            i < 25 ? new(i, Right, Left) : Swap(i, i % 14 == 0 ? LightKick : Down, Down, winner), null, 11);
        var game = RecordingEvaluation.Open(Save(tape));
        var data = game.Samples(winner).ToArray();
        var result = Assert.Single(game.Evaluate().Rounds);
        Assert.Equal("Knockout", result.Reason);
        Assert.True(result.MaskedFrames > 0);
        Assert.Contains(data, r => r.InOutro && r.Submitted != None && r.Effective == None);
        Assert.Equal(winner, Assert.Single(game.Ledger.Facts, f => f.Term == Knockouts).Seat);
        Assert.Equal(1000, game.Ledger.Facts.Where(f => f.Term == Taken && f.Seat != winner).Sum(f => f.Units));
        Assert.Single(data, s => s.RoundEnded && s.MatchEnded);
        Assert.Equal(data.Length, data.SelectMany(s => s.Facts).Count(f => f.Term is UnfrozenFrames or FrozenFrames));
        Assert.Equal(data.Length, tape.Rounds[0].Frames.Length);
    }

    [Fact]
    public void OpeningHistorySupportsCommandEdgesButNeverCreatesPlayerLabels()
    {
        var profile = Profile("Audit0", "Audit1");
        var tape = Play(profile, (_, i) => new(i, i == 0 ? LightKick : None,
            i == 4 ? HeavyPunch : None), null, 11);
        var game = RecordingEvaluation.Open(Save(tape));
        Assert.Equal(11, game.OpeningInputs.Count);
        Assert.Equal(60, game.Evaluate().Rewards.Frames);
        Assert.Equal(60, Assert.Single(game.Ledger.Facts, f => f.Term == ReturnDamage).Units);
        Assert.All(game.Ledger.Facts, fact => Assert.True(fact.Frame >= 11));
        Assert.All(game.Samples(1), row => Assert.Null(row.PlayerActionLabel));
        Assert.Null(game.Ledger.Source.PolicySeed);
        Assert.Null(game.Ledger.Source.ExchangeVersion);
        Assert.Equal("unavailable", game.Evaluate().ConfirmationHistory);
    }

    [Fact]
    public void WholeFileIsRequiredEvenWhenResealedAndAValidPrefixExists()
    {
        var file = Play(Profile(wins: 2), (_, i) => FrameInput.Empty(i), null, 11, 2, 0);
        Assert.Equal("Draw", RecordingEvaluation.Open(Save(file)).Evaluate().Outcome);
        void Reject(LocalMatchFile bad) => Assert.Throws<InvalidDataException>(() => RecordingEvaluation.Open(Save(bad)));
        Reject(file with { Rounds = file.Rounds[..^1] });
        foreach (var wrong in new[]
        {
            file.Header with { Stage = "unrecognized" }, file.Header with { Player1 = "private" },
            file.Header with { Player2 = "Kai" }, file.Header with { DamageSeed = 0 },
            file.Header with { ActionBuffer = null }, file.Header with { Seconds = 20 }
        }) Reject(file with { Header = wrong });
        var final = file.Rounds[^1];
        Reject(file with { Rounds = [..file.Rounds[..^1], final with { Frames = final.Frames[..^1] }] });
        var extra = new LocalMatchFrame(FrameInput.Empty(final.Frames.Length), new byte[32]);
        Reject(file with { Rounds = [..file.Rounds[..^1], final with { Frames = [..final.Frames, extra] }] });
        file.Rounds[0].Opening[0] = FrameInput.Empty(0);
        Reject(file);
        file.Rounds[0].Opening[0] = new(0, Down, Down);
        final.Frames[^1].Digest[0] ^= 1;
        Reject(file);
    }

    [Fact]
    public void DuplicateFrameInvalidVersionAndIllegalInputAreNotNewSamples()
    {
        var file = Play(Profile(), (_, i) => FrameInput.Empty(i));
        string path = Save(file);
        var valid = File.ReadAllBytes(path);
        int firstFrame = valid.Length - 32 - 40 * file.Rounds.Single().Frames.Length;
        void Reject(byte[] bad)
        {
            File.WriteAllBytes(path, bad);
            Assert.Throws<InvalidDataException>(() => RecordingEvaluation.Open(path));
            Assert.Equal(bad, File.ReadAllBytes(path));
        }
        Reject(valid[..^1]);
        Reject([.. valid, 0]);
        foreach (int pos in new[] { 0, 4, 8, 12, 16, firstFrame + 40, firstFrame + 5, firstFrame + 7 })
        {
            var bad = valid.ToArray();
            bad[pos] ^= (byte)(pos == firstFrame + 40 ? 1 : 2);
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Reject(bad);
        }
        Assert.Throws<ArgumentException>(() => RecordingEvaluation.Open("https://example.invalid/demo.nkmr"));
        Assert.Throws<ArgumentException>(() => RecordingEvaluation.Open("//host/demo.nkmr"));
    }
}
