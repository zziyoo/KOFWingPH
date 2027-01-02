using System.Runtime.CompilerServices;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using Xunit.Abstractions;

namespace NewKOF.BattleCore.Tests;

public sealed class RollbackMatrixTests(ITestOutputHelper output)
{
    private static readonly string[] Modes = ["default", "mode2", "mode1"];

    private static string FighterId(string mode) => mode switch
    {
        "default" => "TerryStrongRisingTackle",
        "mode2" => "TerryStrongRisingTackleMode2",
        "mode1" => "TerryStrongRisingTackleMode1",
        _ => throw new ArgumentException(nameof(mode))
    };

    private sealed record Duel(string P1, string P2, int Wall)
    {
        public MatchState NewMatch() =>
            MatchState.NotStarted(MatchRules.CreateDefault(), FighterId(P1), FighterId(P2));

        public BattleSimulation Simulation([CallerFilePath] string testSource = "")
        {
            FighterDefinition Load(string mode)
            {
                string path = Path.Combine(Path.GetDirectoryName(testSource)!, "../../data/characters",
                    $"terry98-mvp-d-{mode}", $"{mode}.fighter.json");
                var fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
                Assert.Equal(FighterId(mode), fighter.FighterId);
                return fighter;
            }
            return new BattleSimulation(new FightRoster(Load(P1), Load(P2), usePlayerRecoveryRules: true),
                StageDefinition.CreatePlayerArena(-Wall, Wall, 60, scroll: true), playRoundEndOutro: true);
        }
    }

    private static BattleState Initial(MatchState match, BattleState? previous)
    {
        FighterState Start(int seat) => FighterState.Create(seat, 1000, seat == 0 ? -70 : 70,
            seat == 0 ? Facing.Right : Facing.Left) with
        {
            Power = previous?.Fighter(seat).Power ?? 0,
            DamageScript = DamageScriptState.FromSeed(DamageScriptState.DefaultSeed, seat)
        };
        return new(0, [Start(0), Start(1)], BattleState.CurrentStateVersion,
            roundTimerRemainingFrames: match.RemainingTimeFrames);
    }

    // The baseline never enters RollbackSession and has no prediction or transport.
    private sealed record Proof(FrameInput Input, ulong Hash, IReadOnlyList<BattleEvent> Events);

    private static (List<Proof> Frames, BattleState Final) Offline(Duel duel, MatchState match, BattleState? previous)
    {
        var sim = duel.Simulation();
        bool standard = duel.P1 == "default";
        bool rb2 = duel.P1 == "mode1";
        var state = Initial(match, previous);
        var frames = new List<Proof>();
        while (!state.Round.IsFinished && state.Frame < 1350)
        {
            int frame = state.Frame;
            var input = new FrameInput(frame, TerryDemo.Input(frame, 0), TerryDemo.Input(frame, 1));
            var step = sim.Step(state, input);
            if (frame == 15) // Real cancel from the previous move, with no idle tick.
            {
                Assert.Equal("TerryBackKnuckle300", state.Fighter(0).MoveId);
                Assert.Equal(standard ? "TerryPowerWave1000" : "TerryPowerWave1050", step.State.Fighter(0).MoveId);
            }
            state = step.State;
            frames.Add(new(input, RollbackCheckpoint.ComputeHash(state), step.Events));
            switch (frame)
            {
                case 111:
                    Assert.True(state.Fighter(0).HitstopRemainingFrames > 0);
                    break;
                case 196:
                    Assert.NotNull(state.ThrowLock);
                    break;
                case 441:
                    Assert.True(state.Fighter(0).PositionX > state.Fighter(1).PositionX);
                    Assert.Equal(Facing.Left, state.Fighter(0).Facing);
                    Assert.Equal(Facing.Right, state.Fighter(1).Facing);
                    break;
                case 1005 when !rb2:
                    Assert.True(state.SuperPause.IsActive);
                    break;
                case 1080 when !rb2:
                case 1264 when rb2:
                    Assert.True(state.RoundOutro.IsActive);
                    break;
            }
        }
        void Event(int frame, BattleEventType type, int seat) =>
            Assert.Contains(frames[frame].Events, e => e.Type == type && e.SourceFighterId == seat);

        Assert.Equal(rb2 ? 1301 : 1150, frames.Count);
        Event(standard ? 35 : 37, BattleEventType.ProjectileBlocked, 0);
        Event(111, BattleEventType.Blocked, 0);
        Event(196, BattleEventType.ThrowHit, 0);
        Event(218, BattleEventType.ThrowDamage, 0);
        Event(224, BattleEventType.ThrowRelease, 0);
        Event(326, BattleEventType.Hit, 1);
        Event(standard ? 866 : 867, BattleEventType.ProjectileHit, 0);
        Event(rb2 ? 1009 : 1040, BattleEventType.Hit, 0);
        Event(rb2 ? 1032 : 1079, BattleEventType.Hit, 0);
        Event(frames.Count - 1, BattleEventType.Knockout, 0);
        Event(frames.Count - 1, BattleEventType.RoundEnded, 0);
        Assert.Equal(RoundOutcome.P1Win, state.Round.Outcome);
        Assert.Equal(RoundEndReason.Knockout, state.Round.Reason);
        return (frames, state);
    }

    private readonly record struct Packet(int To, byte[] Body);

    // One-way delays in virtual ticks. Sequence numbers break ties deterministically.
    // A dropped packet never reaches the receiver. Keep its sender copy for a timed retry,
    // modelling a reliable link without pretending that this test runs an ENet socket.
    private sealed class Link(int round, int delay, int jitter, int duplicateEvery, int lossEvery, bool outage)
    {
        private readonly PriorityQueue<Packet, (int Tick, int Order)> _flight = new();
        private readonly Queue<(int Tick, Packet Data)> _retry = new();
        private readonly int[,] _highest = new int[2, 2];
        private readonly HashSet<(int Seat, DuelOp Op, int Frame)> _received = new();
        private int _sequence;
        private int _tick;
        public int Dropped, Duplicates, Reordered, Retries, Bytes;

        public void Send(int to, DuelOp op, int frame, ulong value) =>
            Transmit(new Packet(to, new DuelPacket(op, round, frame, value).Encode()));

        private void Transmit(Packet packet)
        {
            Bytes += packet.Body.Length;
            int n = ++_sequence;
            if ((outage && _tick is >= 996 and < 1024) || (lossEvery > 0 && n % lossEvery == 0))
            {
                Dropped++;
                _retry.Enqueue((_tick + 11, packet));
                return;
            }
            int due = _tick + delay + (n * 37 % (jitter + 1));
            _flight.Enqueue(packet, (due, n));
            if (duplicateEvery > 0 && n % duplicateEvery == 0)
            {
                Duplicates++;
                _flight.Enqueue(packet, (due + 2, n));
            }
        }

        public void Poll(int tick, RollbackSession[] peers)
        {
            _tick = tick;
            while (_retry.TryPeek(out var item) && item.Tick <= tick)
            {
                _retry.Dequeue();
                Retries++;
                Transmit(item.Data);
            }

            while (_flight.TryPeek(out var packet, out var due) && due.Tick <= tick)
            {
                _flight.Dequeue();
                var peer = peers[packet.To];
                var message = DuelPacket.Decode(packet.Body);
                Assert.Equal(round, message.Round);
                ref int highest = ref _highest[packet.To, message.Op == DuelOp.Hash ? 1 : 0];
                if (_received.Add((packet.To, message.Op, message.Frame)) && message.Frame < highest)
                    Reordered++;
                highest = Math.Max(highest, message.Frame);
                bool ok = message.Op switch
                {
                    DuelOp.Hash => peer.ReceiveHash(message.Frame, message.Value),
                    DuelOp.Input => peer.ReceiveInput(message.Frame, (InputBits)message.Value),
                    _ => throw new InvalidOperationException()
                };
                Assert.True(ok, peer.Error);
            }
        }
    }

    [Theory]
    [InlineData(2, 8, 1, 0, 0, 0, false)]
    [InlineData(0, 8, 3, 0, 0, 0, false)]
    [InlineData(1, 8, 2, 5, 7, 0, false)]
    [InlineData(2, 8, 2, 5, 7, 13, false)]
    [InlineData(2, 6, 3, 0, 0, 0, true)]
    public void TwoRoundsMatchEveryOfflineFrame(int inputDelay, int window, int delay, int jitter,
        int duplicateEvery, int lossEvery, bool outage) =>
        Play(new("default", "default", 380), inputDelay, window, delay, jitter, duplicateEvery, lossEvery, outage);

    public static IEnumerable<object[]> Selections() =>
        from p1 in Modes
        from p2 in Modes
        from wall in new[] { 380, 340 }
        where wall != 380 || p1 != "default" || p2 != "default" // Already in the network matrix
        select new object[] { p1, p2, wall };

    [Theory]
    [MemberData(nameof(Selections))]
    public void OtherPlayableTerrySelections(string p1, string p2, int wall) =>
        Play(new(p1, p2, wall), inputDelay: 1, window: 8, delay: 2, jitter: 5,
            duplicateEvery: 7, lossEvery: 0, outage: false);

    private void Play(Duel duel, int inputDelay, int window, int delay, int jitter,
        int duplicateEvery, int lossEvery, bool outage)
    {
        MatchState[] scores = [duel.NewMatch(), duel.NewMatch()];
        BattleState?[] final = new BattleState?[2];
        HashSet<(int Round, int Event)>[] effects = [new(), new()];
        bool trace = Environment.GetEnvironmentVariable("NEWKOF_ROLLBACK_TRACE") == "1";
        var offline = duel.NewMatch();
        BattleState? previous = null;
        for (int round = 1; round <= 2; round++)
        {
            offline = offline.StartRound();
            var baseline = Offline(duel, offline, previous);
            previous = baseline.Final;
            offline = offline.RecordRoundResult(previous.Round.Outcome, previous.Round.Reason);

            var link = new Link(round, delay, jitter, duplicateEvery, lossEvery, outage);
            var peers = new RollbackSession[2];
            List<RollbackTiming>[] samples = [new(), new()];
            List<RollbackBatch>[] batches = [new(), new()];
            int[] confirmed = [0, 0];
            int[] waits = [0, 0];
            for (int i = 0; i < 2; i++)
            {
                int seat = i;
                scores[seat] = scores[seat].StartRound();
                peers[seat] = new RollbackSession(duel.Simulation(), Initial(scores[seat], final[seat]),
                    seat, inputDelay, window, requirePeerHashes: true);
                peers[seat].Replayed += samples[seat].Add;
                peers[seat].ReplayedBatch += batches[seat].Add;
                peers[seat].Confirmed += c =>
                {
                    Assert.Equal(confirmed[seat]++, c.Frame);
                    var expected = baseline.Frames[c.Frame];
                    Assert.Equal(expected.Input, c.Input);
                    Assert.Equal(expected.Hash, c.Hash);
                    Assert.Equal(expected.Events, c.Step.Events);
                    foreach (var e in c.Step.Events)
                        Assert.True(effects[seat].Add((round, e.EventId)), "Duplicate presentation event");
                    link.Send(1 - seat, DuelOp.Hash, c.Frame, c.Hash);
                };
            }
            Assert.NotSame(peers[0].CurrentState, peers[1].CurrentState);
            int ticks = 0;
            for (; ticks < 10000; ticks++)
            {
                link.Poll(ticks, peers);
                if (peers.All(p => p.ConfirmedState.Round.IsFinished && p.VerifiedFrame == p.ConfirmedFrame))
                    break;
                foreach (var peer in peers)
                {
                    int seat = peer.LocalSeat;
                    if (!peer.CanAdvance)
                    {
                        Assert.Null(peer.Error);
                        if (peer.IsWaiting) waits[seat]++;
                        continue;
                    }
                    int target = peer.NextFrame + peer.InputDelay;
                    var input = TerryDemo.Input(target, seat);
                    Assert.True(peer.TryAdvance(input), peer.Error);
                    link.Send(1 - seat, DuelOp.Input, target, (ushort)input);
                }
            }

            Assert.True(ticks < 10000, "Timed out waiting for verified KO");
            if (jitter > 0) Assert.True(link.Reordered > 0);
            if (duplicateEvery > 0) Assert.True(link.Duplicates > 0);
            if (lossEvery > 0 || outage) Assert.True(link.Dropped > 0 && link.Retries > 0);
            if (outage) Assert.All(waits, count => Assert.True(count >= 20));

            output.WriteLine($"R{round} frames={baseline.Frames.Count} hash={baseline.Frames[^1].Hash:X16} " +
                $"ticks={ticks} bytes={link.Bytes} dropped={link.Dropped} retries={link.Retries} " +
                $"duplicates={link.Duplicates} reordered={link.Reordered}");
            foreach (var peer in peers)
            {
                int seat = peer.LocalSeat;
                Assert.Equal(baseline.Frames.Count, confirmed[seat]);
                Assert.Equal(baseline.Frames.Count - 1, peer.VerifiedFrame);
                Assert.InRange(peer.MaxRollbackLength, delay > inputDelay ? 1 : 0, window);
                if (delay + jitter <= inputDelay) Assert.Equal(0, peer.RollbackCount);
                var end = final[seat] = peer.ConfirmedState;
                scores[seat] = scores[seat].RecordRoundResult(end.Round.Outcome, end.Round.Reason);
                Assert.Equal(offline.Phase, scores[seat].Phase);
                Assert.Equal(offline.Outcome, scores[seat].Outcome);
                Assert.Equal(round, scores[seat].P1Wins);
                Assert.Equal(0, scores[seat].P2Wins);
                var timings = samples[seat];
                Assert.Equal(peer.ReplayedFrames, timings.Count);
                Assert.Equal(peer.RollbackCount, batches[seat].Count);
                Assert.Equal(peer.ReplayedFrames, batches[seat].Sum(b => b.Length));
                if (trace)
                    foreach (var b in batches[seat])
                        output.WriteLine(FormattableString.Invariant($"R{round} P{seat + 1} start={b.StartFrame} length={b.Length} batchMs={b.Milliseconds:F6} bytes={b.AllocatedBytes} pauseMs={b.PauseMilliseconds:F6} jitMs={b.JitMilliseconds:F6}"));
                if (trace)
                    foreach (var t in timings)
                        output.WriteLine($"R{round} P{seat + 1} replayFrame={t.Frame} us={t.Milliseconds * 1000:F2}");
                int index = (int)Math.Ceiling(timings.Count * 0.95) - 1;
                double p95 = index < 0 ? 0 : timings.Select(t => t.Milliseconds).Order().ElementAt(index);
                output.WriteLine($"P{seat + 1} rollbacks={peer.RollbackCount} replayed={peer.ReplayedFrames} " +
                    $"max={peer.MaxRollbackLength} waits={waits[seat]} events={effects[seat].Count} " +
                    $"meanUs={peer.ReplayMilliseconds * 1000 / Math.Max(1, peer.ReplayedFrames):F2} " +
                    $"p95Us={p95 * 1000:F2} maxUs={peer.MaxReplayFrameMilliseconds * 1000:F2}");
            }
        }
        Assert.Equal(MatchOutcome.P1Win, offline.Outcome);
    }
}
