using System.Runtime.CompilerServices;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class RollbackSessionTests
{
    private static RollbackSession New(int seat = 0, int delay = 0, int window = 8, bool verify = false) =>
        new(new BattleSimulation(), BattleState.CreateDefault(), seat, delay, window, verify);

    [Theory]
    [InlineData(-1, 2, 8)]
    [InlineData(2, 2, 8)]
    [InlineData(0, -1, 8)]
    [InlineData(0, 9, 8)]
    [InlineData(0, 2, 0)]
    [InlineData(0, 2, 25)]
    public void RejectsInvalidConfiguration(int seat, int delay, int window) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => New(seat, delay, window));

    [Fact]
    public void ExactWindowStallThenReorderedCorrectionReplaysWithOriginalLocalInput()
    {
        var session = New(seat: 1, delay: 2, window: 4);
        var confirmed = new List<RollbackConfirmation>();
        var timings = new List<RollbackTiming>();
        session.Confirmed += confirmed.Add;
        session.Replayed += timings.Add;
        InputBits[] local = [Up, HeavyKick, Down, Left, Right, Taunt];
        InputBits[] remote = [None, None, Right, Right, Left, None];
        Assert.True(session.ReceiveInput(4, Left));
        for (int i = 0; i < local.Length; i++)
        {
            Assert.True(session.TryAdvance(local[i]));
            if (i == 3)
                Assert.Equal(BattleState.CreateDefault().Fighter(0).PositionX,
                    session.CurrentState.Fighter(0).PositionX); // frame 4 cannot affect frames 0..3
        }
        Assert.Equal(1, session.ConfirmedFrame);
        Assert.True(session.IsWaiting);
        var stalled = session.CurrentState;
        for (int i = 0; i < 40; i++) Assert.False(session.TryAdvance(LightKick));
        Assert.Same(stalled, session.CurrentState);

        Assert.True(session.ReceiveInput(2, Right));
        Assert.Equal(4, session.LastRollbackLength);
        Assert.True(session.CanAdvance);
        Assert.True(session.ReceiveInput(3, Right)); // predicted from corrected frame 2
        Assert.Equal(4, session.ConfirmedFrame);
        Assert.True(session.ReceiveInput(5, None));
        Assert.True(session.ReceiveInput(5, None));
        Assert.Equal(2, session.RollbackCount);
        Assert.Equal(5, session.ReplayedFrames);
        Assert.Equal(new[] { 2, 3, 4, 5, 5 }, timings.Select(t => t.Frame));
        Assert.Equal(session.ReplayMilliseconds, timings.Sum(t => t.Milliseconds));
        Assert.Equal(6, confirmed.Count);

        var sim = new BattleSimulation();
        var state = BattleState.CreateDefault();
        for (int i = 0; i < confirmed.Count; i++)
        {
            var input = new FrameInput(i, remote[i], i < 2 ? None : local[i - 2]);
            state = sim.Step(state, input).State;
            Assert.Equal(input, confirmed[i].Input);
            Assert.Equal(i, confirmed[i].Before.Frame);
            Assert.Equal(RollbackCheckpoint.ComputeHash(state), confirmed[i].Hash);
        }
        Assert.Same(session.ConfirmedState, session.CurrentState);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(8, 24)]
    public void RingsWrapAndCorrectionsStillMatchEveryOfflineFrame(int delay, int window)
    {
        var session = New(delay: delay, window: window, verify: true);
        var offline = new BattleSimulation();
        var state = BattleState.CreateDefault();
        int seen = 0;
        InputBits Local(int frame) => frame < delay ? None : (frame % 3 == 0 ? Right : HeavyPunch);
        InputBits Remote(int frame) => frame < delay ? None : (frame % 2 == 0 ? Left : Down);
        session.Confirmed += c =>
        {
            Assert.Equal(seen, c.Frame);
            var input = new FrameInput(seen, Local(seen), Remote(seen));
            state = offline.Step(state, input).State;
            Assert.Equal(RollbackCheckpoint.ComputeHash(state), c.Hash);
            seen++;
        };
        for (int i = 0; i < 600; i++)
        {
            Assert.True(session.TryAdvance(Local(i + delay)));
            Assert.True(session.ReceiveInput(i, Remote(i)));
            ulong hash = RollbackCheckpoint.ComputeHash(state);
            Assert.True(session.ReceiveHash(i, hash));
            Assert.True(session.ReceiveHash(i, hash));
            Assert.True(session.ReceiveInput(i, Remote(i)));
            Assert.True(session.ReceiveInput(0, Remote(0)));
            Assert.Equal(i, session.VerifiedFrame);
        }
        Assert.Equal(600, seen);
        Assert.Null(session.Error);
    }

    [Fact]
    public void HashGapPausesBeforeOverwriteAndResumesOnLateReceipt()
    {
        var session = New(verify: true);
        var hashes = new List<ulong>();
        session.Confirmed += c => hashes.Add(c.Hash);
        for (int i = 0; i < RollbackSession.History; i++)
        {
            Assert.True(session.ReceiveInput(i, None));
            Assert.True(session.TryAdvance(None));
            if (i > 0) Assert.True(session.ReceiveHash(i, hashes[i]));
        }
        Assert.Equal(-1, session.VerifiedFrame);
        Assert.True(session.IsWaiting);
        Assert.False(session.TryAdvance(Right));
        Assert.True(session.ReceiveHash(0, hashes[0]));
        Assert.Equal(session.ConfirmedFrame, session.VerifiedFrame);
        Assert.True(session.TryAdvance(None));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HashMismatchStopsAndNamesFrameAndBothHashes(bool hashFirst)
    {
        var session = New();
        Assert.True(session.TryAdvance(None));
        ulong hash = RollbackCheckpoint.ComputeHash(session.CurrentState);
        if (hashFirst)
        {
            Assert.True(session.ReceiveHash(0, hash ^ 1));
            Assert.False(session.ReceiveInput(0, None));
        }
        else
        {
            Assert.True(session.ReceiveInput(0, None));
            Assert.False(session.ReceiveHash(0, hash ^ 1));
        }
        Assert.Contains("frame 0", session.Error);
        Assert.Contains(hash.ToString("X16"), session.Error);
        Assert.Contains((hash ^ 1).ToString("X16"), session.Error);
        Assert.False(session.TryAdvance(None));
        Assert.False(session.ReceiveHash(0, hash));
        Assert.Equal(-1, session.VerifiedFrame);
    }

    [Fact]
    public void InvalidPacketsAndConflictingDuplicatesEndTheRound()
    {
        Assert.False(New().ReceiveInput(-1, None));
        Assert.False(New().ReceiveHash(int.MaxValue, 0));
        Assert.False(New().ReceiveInput(RollbackSession.MaxLead + 1, None));
        Assert.False(New().ReceiveInput(0, (InputBits)512));
        Assert.False(New().TryAdvance((InputBits)32768));
        Assert.False(New(delay: 1).ReceiveInput(0, Up));

        var session = New();
        Assert.True(session.ReceiveInput(0, Left | Right | Down | Up));
        Assert.True(session.TryAdvance(None)); // SOCD is resolved by Core as in offline play
        Assert.False(session.ReceiveInput(0, None));
        Assert.NotNull(session.Error);
        Assert.False(session.CanAdvance);

        session = New();
        Assert.True(session.ReceiveHash(2, 1));
        Assert.False(session.ReceiveHash(2, 2));
        Assert.NotNull(session.Error);
    }

    [Fact]
    public void LateTerryGuardErasesSpeculativeKnockoutAndNeverReplaysEffects()
    {
        var session = TerrySession(0);
        var events = new List<BattleEvent>();
        session.Confirmed += c => events.AddRange(c.Step.Events);
        Assert.True(session.TryAdvance(LightPunch));
        while (session.CanAdvance) Assert.True(session.TryAdvance(None));
        Assert.True(session.CurrentState.Round.IsFinished);
        Assert.True(session.IsWaiting);
        Assert.Empty(events);

        int contact = session.NextFrame - 1;
        for (int i = 0; i < contact; i++) Assert.True(session.ReceiveInput(i, None));
        Assert.True(session.ReceiveInput(contact, Right));
        Assert.True(session.ReceiveInput(contact, Right));
        Assert.True(session.CanAdvance);
        Assert.False(session.CurrentState.Round.IsFinished);
        Assert.Single(events, e => e.Type == BattleEventType.Blocked);
        Assert.DoesNotContain(events, e => e.Type is BattleEventType.Knockout or BattleEventType.Hit);
        Assert.Equal(events.Count, events.Select(e => e.EventId).Distinct().Count());
    }

    [Fact]
    public void DelayedTerryAttackTruncatesSpeculativeSuffixAtRealKnockout()
    {
        var session = TerrySession(1);
        var confirmed = new List<RollbackConfirmation>();
        session.Confirmed += confirmed.Add;
        for (int i = 0; i < 8; i++) Assert.True(session.TryAdvance(None));
        Assert.True(session.ReceiveInput(0, LightPunch));
        Assert.True(session.CurrentState.Round.IsFinished);
        Assert.InRange(session.NextFrame, 2, 7);
        for (int i = 7; i > 0; i--) Assert.True(session.ReceiveInput(i, None));
        Assert.True(session.ConfirmedState.Round.IsFinished);
        Assert.Equal(session.NextFrame, confirmed.Count);
        Assert.Single(confirmed.SelectMany(c => c.Step.Events), e => e.Type == BattleEventType.RoundEnded);
        Assert.False(session.CanAdvance);
        Assert.False(session.IsWaiting);
    }

    [Fact]
    public void RewoundKnockoutIsCorrectedWithoutResamplingTheAlreadySentTail()
    {
        var session = TerrySession(1);
        var confirmations = new List<RollbackConfirmation>();
        session.Confirmed += confirmations.Add;
        InputBits[] sent = [None, None, None, None, None, Right, None, None, Down, HeavyKick];
        foreach (var bits in sent) Assert.True(session.TryAdvance(bits));
        Assert.False(session.CurrentState.Round.IsFinished);

        // A jab starting on frame 2 catches the defender after guard was released.
        Assert.True(session.ReceiveInput(2, LightPunch));
        Assert.True(session.IsWaiting);
        Assert.True(session.CurrentState.Round.IsFinished);
        Assert.InRange(session.NextFrame, 3, sent.Length - 1);
        Assert.False(session.TryAdvance(Taunt));
        for (int i = sent.Length - 1; i > 2; i--) Assert.True(session.ReceiveInput(i, None));
        Assert.True(session.ReceiveInput(1, LightPunch));
        // Actual button edge was on frame 0, so the same jab was guarded on frame 5.
        Assert.True(session.ReceiveInput(0, LightPunch));
        Assert.True(session.CanAdvance);
        Assert.Equal(sent.Length, session.NextFrame);
        Assert.Equal(sent, confirmations.Select(c => c.Input.Player2));
        var events = confirmations.SelectMany(c => c.Step.Events).ToArray();
        Assert.Single(events, e => e.Type == BattleEventType.Blocked);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.RoundEnded);
    }

    [Fact]
    public void ObserverCannotReenterOrCauseTheSameFrameToBePublishedTwice()
    {
        var session = New(delay: 2);
        int count = 0;
        session.Confirmed += c =>
        {
            count++;
            session.ReceiveInput(c.Frame + 2, None);
        };
        Assert.Throws<InvalidOperationException>(() => session.TryAdvance(None));
        Assert.Equal(0, session.ConfirmedFrame);
        Assert.False(session.TryAdvance(None));
        Assert.False(session.ReceiveInput(0, None));
        Assert.Equal(1, count);
        Assert.NotNull(session.Error);
    }

    [Fact]
    public void BurstReplaysOnlyEarliestIncorrectSuffixAndPublishesEveryPairOnce()
    {
        var session = New(window: 24, verify: true);
        var batches = new List<RollbackBatch>();
        var confirmations = new List<RollbackConfirmation>();
        session.Confirmed += confirmations.Add;
        session.ReplayedBatch += batches.Add;
        var expected = BattleState.CreateDefault();
        var sim = new BattleSimulation();
        var samples = new List<RemoteSample>();
        for (int i = 0; i < 24; i++)
        {
            var bits = i < 2 ? None : i % 2 == 0 ? Up : Left;
            samples.Add(new(i, bits));
            expected = sim.Step(expected, new(i, Right, bits)).State;
            Assert.True(session.TryAdvance(Right));
            Assert.True(session.ReceiveHash(i, RollbackCheckpoint.ComputeHash(expected)));
        }
        Assert.True(session.IsWaiting);
        samples.Reverse();
        Assert.True(session.ReceiveInputs([.. samples, .. samples]));
        var batch = Assert.Single(batches);
        Assert.Equal(2, batch.StartFrame);
        Assert.Equal(22, batch.Length);
        Assert.Equal(23, session.VerifiedFrame);
        Assert.Equal(Enumerable.Range(0, 24), confirmations.Select(c => c.Frame));
        Assert.Equal(RollbackCheckpoint.ComputeHash(expected), confirmations[^1].Hash);
        Assert.True(session.CanAdvance);
    }

    [Fact]
    public void BurstWithConflictingDuplicateStopsBeforePublishing()
    {
        var session = New();
        Assert.True(session.TryAdvance(None));
        Assert.False(session.ReceiveInputs([new(0, Up), new(0, Left)]));
        Assert.Equal(-1, session.ConfirmedFrame);
        Assert.Equal(0, session.RollbackCount);
        Assert.False(session.CanAdvance);
    }

    [Fact]
    public void PlayerPathCommitsOnlyLocalContiguousStepsAndReusesTheResolvedState()
    {
        int published = 0;
        var battle = new BattleSession(frameCommitted: (_, _) => published++);
        var session = battle.StartRollback(0, 0, 8);
        Assert.True(session.TryAdvance(Right));
        Assert.True(session.TryAdvance(Up));
        Assert.Equal(0, published);
        Assert.Equal(0, battle.Scheduler.TotalSteps);
        Assert.True(session.ReceiveInputs([new(1, Left), new(0, Down)]));
        Assert.Equal(2, published);
        Assert.Equal(2, battle.Scheduler.TotalSteps);
        Assert.Same(session.ConfirmedState, battle.CurrentState);
        Assert.Same(session.ConfirmedState, battle.LastCommittedStep!.State);
        Assert.True(battle.IsFrameSyncIntact);
        Assert.Throws<InvalidOperationException>(() => battle.StartRollback(0, 0, 8));
        battle.StepExact(1); // mixing an offline advance into this round violates continuity
        Assert.True(session.TryAdvance(HeavyKick));
        Assert.Throws<InvalidOperationException>(() => session.ReceiveInput(2, None));
        Assert.Equal(3, published);
        Assert.False(session.CanAdvance);
    }

    [Fact]
    public void FailedPlayerObserverCannotCommitAgain()
    {
        var battle = new BattleSession(eventsCommitted: (_, _, _) => throw new IOException());
        var session = battle.StartRollback(0, 0, 8);
        Assert.True(session.TryAdvance(None));
        Assert.Throws<IOException>(() => session.ReceiveInput(0, None));
        Assert.True(battle.IsFaulted);
        Assert.False(session.TryAdvance(None));
        Assert.Equal(1, battle.Scheduler.TotalSteps);
        Assert.True(battle.IsFrameSyncIntact);
    }

    private static RollbackSession TerrySession(int seat, [CallerFilePath] string source = "")
    {
        var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!,
            "../../data/characters/terry98-mvp-d-default/default.fighter.json"));
        var terry = FighterDataLoader.Load(File.ReadAllText(path), path);
        var sim = new BattleSimulation(new FightRoster(terry, terry, usePlayerRecoveryRules: true));
        var initial = new BattleState(0, [
            FighterState.Create(0, 1000, -20, Facing.Right),
            FighterState.Create(1, 1000, 20, Facing.Left) with { Health = 1 }
        ], BattleState.CurrentStateVersion);
        return new RollbackSession(sim, initial, seat, inputDelay: 0, maxRollback: 12);
    }
}
