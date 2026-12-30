using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>Join the public v3 strike example to the local two-seat match file and witness.</summary>
public sealed class LocalMatchContactTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("NewKOF-contacts-").FullName;
    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private const string Example = "docs/examples/SegmentedStrike.fighter.json";
    private static readonly string Json = File.ReadAllText(Path.GetFullPath("../../../../../" + Example,
        AppContext.BaseDirectory));
    private static readonly LocalMatchHeader Header = new("SegmentedStrike", "SegmentedStrike", "test",
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Json))), 0, 2, 3, 1, null);
    private sealed record Tick(PresentationFrame Frame, BattleStepResult Step, MatchState Score, byte[] Digest);

    private static FightRoster Roster()
    {
        var fighter = FighterDataLoader.LoadDocument(Json, Example).Definition;
        return new FightRoster(fighter, fighter, usePlayerRecoveryRules: true);
    }

    private static void Sample(InputBuffer buffer, int seat, int tick, bool guardAll)
    {
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        var attack = (tick % 40) switch
        {
            0 or 1 => InputBits.Down,
            2 => forward,
            3 => forward | InputBits.LightPunch,
            _ => InputBits.None
        };
        var guard = tick == 6 || guardAll && tick is 15 or 24 ? forward : InputBits.None;
        if (seat == 0) buffer.Sample(attack, guard);
        else buffer.Sample(guard, attack);
    }

    // Live input is sampled at 60 Hz. Playback gets all inputs from the loaded file,
    // in batches, using a new session and a fresh copy of the fighter definition.
    private static LocalMatchFile Run(int firstSeat, List<Tick> trace, LocalMatchFile? file = null)
    {
        var roster = Roster();
        var timeline = new LocalMatchTimeline(Header, file);
        MatchSession match = null!;
        match = new MatchSession(new MatchRules(Header.Wins, Header.MaxRounds, Header.Seconds), (_, _) => roster,
            rules => new BattleState(0, [FighterState.Create(0, 1000, -20, Facing.Right),
                FighterState.Create(1, 1000, 20, Facing.Left)], BattleState.CurrentStateVersion,
                roundTimerRemainingFrames: rules.RoundTimerFrames),
            framePresented: frame =>
            {
                var input = file is null ? match.RoundInputBuffer.LastInput : timeline.LastInput;
                var step = match.CurrentRound!.LastCommittedStep!;
                var digest = timeline.Observe(frame, input!.Value, match.State, step.Input);
                trace.Add(new(frame, step, match.State, digest));
            });
        match.SelectFighters(Header.Player1, Header.Player2);
        match.StartMatch();
        for (int round = 1; round <= 3; ++round)
        {
            if (round > 1) match.StartNextRound();
            var battle = match.CurrentRound!;
            var opening = file?.Rounds[round - 1].Opening ??
                Enumerable.Range(0, round switch { 1 => 0, 2 => 2, _ => 11 }).Select(FrameInput.Empty).ToArray();
            timeline.BeginRound(round, opening);
            battle.Scheduler.Pause();
            battle.PrimeOpeningInputs(opening, match.RoundInputBuffer);
            battle.Scheduler.Resume();
            Assert.All(battle.CurrentState.Fighters, f => Assert.Null(f.SettledContactSegments));
            if (file is null)
            {
                for (int i = 0; i < 60; i++)
                {
                    Sample(match.RoundInputBuffer, round == 2 ? 1 - firstSeat : firstSeat, i, round == 2);
                    Assert.Equal(1, match.Advance(FixedStepScheduler.FixedStepSeconds));
                }
            }
            else
            {
                match.StepExact(60, timeline);
                Assert.Equal(0, timeline.RemainingInRound);
            }
            Assert.Equal(round, match.State.RoundsPlayed);
            Assert.True(match.IsFrameSyncIntact);
        }
        Assert.Equal(firstSeat == 0 ? (2, 1) : (1, 2), (match.State.P1Wins, match.State.P2Wins));
        Assert.Equal(MatchPhase.MatchFinished, match.State.Phase);
        Assert.Equal(180, timeline.Total);
        return file ?? Assert.IsType<LocalMatchFile>(timeline.Completed);
    }

    private LocalMatchFile SaveAndLoad(LocalMatchFile file)
    {
        file.Save(_directory);
        var loaded = LocalMatchFile.Load(_directory, Assert.Single(LocalMatchFile.List(_directory)));
        Assert.Equal(Header, loaded.Header);
        return loaded;
    }

    private static void Compare(BattleStepResult live, BattleStepResult replay)
    {
        Assert.Equal(live.Input, replay.Input);
        Assert.Equal(live.Events, replay.Events);
        Assert.Equal(live.Contacts, replay.Contacts);
        Assert.Equal(live.ContactBoxes, replay.ContactBoxes);
        Assert.Equal(BattleCheckpoint.Write(live.State), BattleCheckpoint.Write(replay.State));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ThreeRoundFileReplaysSegmentHistoryAcrossSeatChangesAndFreshExecutions(int firstSeat)
    {
        var live = new List<Tick>();
        var saved = SaveAndLoad(Run(firstSeat, live));
        var replay = new List<Tick>();
        Run(firstSeat, replay, saved);
        Assert.Equal(new[] { 0, 2, 11 }, saved.Rounds.Select(r => r.Opening.Length));
        Assert.Equal(180, replay.Count);
        for (int i = 0; i < replay.Count; i++)
        {
            Compare(live[i].Step, replay[i].Step);
            Assert.Equal(live[i].Digest, saved.Rounds[i / 60].Frames[i % 60].Digest);
            Assert.Equal(live[i].Digest, replay[i].Digest);
        }
        var settled = replay.SelectMany(t => t.Step.Events)
            .Where(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked).ToArray();
        // Round-local logic IDs include the 0, 2 and 11 input-only ticks respectively.
        int other = 1 - firstSeat;
        Assert.Equal(new[]
        {
            (6, firstSeat, BattleEventType.Blocked, 2), (15, firstSeat, BattleEventType.Hit, 17),
            (46, firstSeat, BattleEventType.Hit, 11),
            (8, other, BattleEventType.Blocked, 2), (17, other, BattleEventType.Blocked, 2),
            (26, other, BattleEventType.Blocked, 2), (48, other, BattleEventType.Hit, 11),
            (17, firstSeat, BattleEventType.Blocked, 2), (26, firstSeat, BattleEventType.Hit, 17),
            (57, firstSeat, BattleEventType.Hit, 11)
        }, settled.Select(e => (e.Frame, e.SourceFighterId, e.Type, e.Amount)));
        Assert.All(settled, e => Assert.Equal(1 - e.SourceFighterId, e.TargetFighterId));
        Assert.Equal(0x80000000u, replay[15].Step.State.Fighter(1 - firstSeat).LastHitContactGroups);
        Assert.Equal(7u, replay[60 + 24].Step.State.Fighter(firstSeat).SettledContactSegments);
        Assert.Equal(0u, replay[60 + 24].Step.State.Fighter(firstSeat).LastHitContactGroups);
        Assert.Equal(1u, replay[60 + 46].Step.State.Fighter(firstSeat).SettledContactSegments);
    }

    [Fact]
    public void CorrectingALateGuardFromSavedInputsRestoresEveryWitnessThroughTheNextAttack()
    {
        var live = new List<Tick>();
        var saved = SaveAndLoad(Run(0, live)).Rounds[0].Frames;
        var checkpoint = BattleCheckpoint.Write(live[6].Step.State);
        var speculative = BattleCheckpoint.Read(checkpoint);
        var simulation = new BattleSimulation(Roster());
        for (int i = 7; i <= 15; ++i)
        {
            var input = saved[i].Input;
            if (i == 15) input = input with { Player2 = InputBits.Right };
            speculative = simulation.Step(speculative, input).State;
        }
        Assert.Equal(996, speculative.Fighter(1).Health);
        Assert.Equal(0u, speculative.Fighter(1).LastHitContactGroups);
        Assert.Equal(981, live[15].Step.State.Fighter(1).Health);

        var corrected = BattleCheckpoint.Read(checkpoint);
        var fork = new BattleSimulation(Roster());
        for (int i = 7; i < saved.Length; ++i)
        {
            var step = fork.Step(corrected, saved[i].Input);
            Compare(live[i].Step, step);
            var frame = new PresentationFrame(1, i, corrected, step.State, step.Events);
            Assert.Equal(saved[i].Digest, LocalMatchTimeline.Digest(frame, saved[i].Input, live[i].Score, null, step.Input));
            corrected = step.State;
        }
    }

    [Fact]
    public void AValidFileChecksumCannotHideAChangedSegmentInAnOtherwiseIdenticalFrame()
    {
        var live = new List<Tick>();
        var file = Run(1, live);
        var tick = live[6];
        var wire = JsonNode.Parse(BattleCheckpoint.Write(tick.Step.State))!;
        wire["Fighters"]![0]!["State"]!["SettledContactSegments"] = 1u << 30;
        var changed = BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire));
        var frame = new PresentationFrame(1, 6, tick.Frame.StateBefore, changed, tick.Frame.Events);
        var input = tick.Step.Input;
        Assert.Equal(tick.Digest, LocalMatchTimeline.Digest(tick.Frame, input, tick.Score, null, input));
        var digest = LocalMatchTimeline.Digest(frame, input, tick.Score, null, input);
        Assert.NotEqual(tick.Digest, digest);
        file.Rounds[0].Frames[6] = new(input, digest);
        var loaded = SaveAndLoad(file);
        var accepted = new List<Tick>();
        Assert.Throws<InvalidDataException>(() => Run(1, accepted, loaded));
        Assert.Equal(6, accepted.Count);
    }

    [Fact]
    public void ARecordedBlockCannotRestoreImpossibleGroupOrSegmentHistory()
    {
        var live = new List<Tick>();
        Run(0, live);
        var checkpoint = BattleCheckpoint.Write(live[6].Step.State);
        foreach (var (field, value) in new[] { ("SettledContactSegments", 0x80000000u),
                     ("LastHitContactGroups", 3u), ("LastHitContactGroups", 0x80000001u),
                     ("LastHitContactEpoch", 1u), ("LastHitAttackStartFrame", 7u) })
        {
            var wire = JsonNode.Parse(checkpoint)!;
            wire["Fighters"]![1]!["State"]![field] = value;
            Assert.Throws<ArgumentException>("fighters", () => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));
        }
    }
}
