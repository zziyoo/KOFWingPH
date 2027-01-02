using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using Xunit.Abstractions;
using static NewKOF.BattleCore.Netplay.DuelChannels;

namespace NewKOF.BattleCore.Tests;

public sealed partial class DuelVerificationTests(ITestOutputHelper output)
{
    private static DuelPacket Open(int round = 1) => new(DuelOp.Open, round, Digest: new byte[32]);

    [Theory]
    [InlineData(0, false, 1, false)]
    [InlineData(2, false, 1, false)]
    [InlineData(2, true, 4, false)]
    [InlineData(4, true, 5, false)]
    [InlineData(8, false, 2, false)]
    [InlineData(2, false, 1, true)]
    public void HeldReliableSuffix(int delay, bool both, int transit, bool loseCopies)
        => ExerciseHeld(delay, both, transit, loseCopies, lateRequest: false);

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void RequestAfterTheGuardStillFindsTheOldestConfirmedHash(int delay)
        => ExerciseHeld(delay, both: false, transit: 1, loseCopies: false, lateRequest: true);

    [Theory]
    [InlineData(115)]
    [InlineData(128)]
    [InlineData(129)]
    public void TruncatedLastReplyDoesNotWasteTheRemainingReceipts(int firstLost)
        => ExerciseHeld(2, both: false, transit: 1, loseCopies: false, lateRequest: false, firstLost: firstLost);

    [Theory]
    [InlineData(0, 115)]
    [InlineData(2, 115)]
    [InlineData(2, 128)]
    [InlineData(2, 129)]
    [InlineData(8, 129)]
    public void OverlappingRequestAfterTheGuardRecoversOnlyTheLiveTail(int delay, int firstLost)
        => ExerciseHeld(delay, both: false, transit: 1, loseCopies: false, lateRequest: false,
            firstLost: firstLost, lateTail: true);

    private void ExerciseHeld(int delay, bool both, int transit, bool loseCopies, bool lateRequest,
        int? firstLost = null, bool lateTail = false)
    {
        const int frames = 312, allowRequest = 145;
        int restoreAt = lateTail ? 270 : 200;
        int release = lateTail ? 310 : firstLost.HasValue ? 252 : lateRequest ? 180 : 139;
        int tick = 0, seq = 0, requests = 0, copies = 0;
        var stalls = new int[2];
        var wire = new PriorityQueue<(int To, int Channel, DuelPacket Packet), (int Due, int Order)>();
        var hashes = new[] { new List<ulong>(), new List<ulong>() };
        var sessions = new RollbackSession[2];
        var channels = new DuelChannels[2];
        long Now() => tick * 1000L / 60;
        void Queue(int from, int channel, DuelPacket packet)
        {
            if (packet.Op is DuelOp.Hello or DuelOp.Open) return;
            int due = tick + transit;
            // Block the ordered suffix starting at F2, including repairs.
            if (channel == Control && (both || from == 0) && packet.Frame >= 2)
                due = Math.Max(due, release);
            if (packet.Op == DuelOp.HashRequest && (++requests == 1 || lateRequest && tick < allowRequest)) return;
            if (packet.Op == DuelOp.HashCopy)
            {
                if (++copies == 1 || loseCopies) return;
                if (firstLost is int lost && tick < restoreAt && packet.Frame >= lost) return;
                if (copies % 3 == 0) due += 2;
                if (copies % 5 == 0) wire.Enqueue((1-from, channel, packet), (due+3, seq++));
            }
            wire.Enqueue((1-from, channel, DuelPacket.Decode(packet.Encode())), (due, seq++));
        }
        for (int seat = 0; seat < 2; seat++)
        {
            int i = seat;
            var link = channels[i] = new DuelChannels(DuelTransport.Redundant, (c, p) => Queue(i, c, p));
            var session = sessions[i] = new RollbackSession(new BattleSimulation(), BattleState.CreateDefault(),
                i, delay, 8, requirePeerHashes: true);
            link.Send(DuelPacket.Hello(i, 0, 0, delay, 8, DuelTransport.Redundant), 0);
            link.OpenRound(Open(), session);
            link.Receive(Control, Open(), _ => true);
            session.Confirmed += c =>
            {
                Assert.Equal(hashes[i].Count, c.Frame);
                hashes[i].Add(c.Hash);
                link.Send(new(DuelOp.Hash, 1, c.Frame, c.Hash), Now());
            };
        }
        for (; tick < frames + 100; tick++)
        {
            if (tick == restoreAt && firstLost is int lost)
            {
                Assert.Equal(1, channels[1].ReliableHashFrame);
                Assert.Equal(lost - 1, sessions[1].VerifiedFrame);
                if (lateTail)
                {
                    // The last request starts at F114. Only [lost,129]
                    // of that batch can still be retained by this sender.
                    Assert.Equal(lost + 128, sessions[1].NextFrame);
                    Assert.Equal(lost + 127 + delay, sessions[0].ConfirmedFrame);
                    Assert.False(sessions[1].CanAdvance);
                }
            }
            if (lateRequest && tick == allowRequest)
            {
                // P2 has exhausted its 128 receipts at F2. Its last input
                // sampled at F129 lets P1 confirm through F129 + D.
                Assert.Equal(130, sessions[1].NextFrame);
                Assert.Equal(129, sessions[1].ConfirmedFrame);
                Assert.Equal(1, sessions[1].VerifiedFrame);
                Assert.Equal(129 + delay, sessions[0].ConfirmedFrame);
                Assert.False(sessions[1].CanAdvance);
                Assert.Equal(0, copies);
            }
            if (tick == release)
            {
                Assert.Equal(1, channels[1].ReliableHashFrame);
                if (firstLost.HasValue)
                {
                    output.WriteLine($"missing={firstLost} verified={sessions[1].VerifiedFrame} next={sessions[1].NextFrame} stalls={stalls[1]}");
                    Assert.Equal(129, sessions[1].VerifiedFrame);
                    Assert.Equal(Math.Min(258, release), sessions[1].NextFrame);
                    Assert.Equal(Math.Max(0, release - 258), stalls[1]);
                }
                if (lateRequest)
                {
                    // The first copy is also lost. A subsequent retry must
                    // resolve F2 and resume play before ch0 finally catches up.
                    output.WriteLine($"D{delay}: next={sessions[1].NextFrame} verified={sessions[1].VerifiedFrame} copies={copies} stalls={stalls[1]}");
                    Assert.True(sessions[1].NextFrame > 130, "Stuck until reliable F2 despite reachable copies.");
                    Assert.True(sessions[1].VerifiedFrame >= 17);
                    Assert.InRange(stalls[1], 15, 31);
                }
                if (loseCopies)
                {
                    Assert.Equal(1, sessions[1].VerifiedFrame);
                    Assert.Equal(130, sessions[1].NextFrame);
                    Assert.Equal(129, sessions[1].ConfirmedFrame);
                    Assert.True(sessions[1].IsWaiting);
                    Assert.Equal(9, stalls[1]); // Ticks 130..138, with no prediction gap.
                }
                else if (!lateRequest && !firstLost.HasValue)
                {
                    // F2 is still withheld. Completing F130..138 requires matching
                    // at least F2..10, before draining any of the held originals.
                    Assert.Equal(139, sessions[1].NextFrame);
                    Assert.InRange(sessions[1].VerifiedFrame, 10, sessions[1].ConfirmedFrame);
                    Assert.Equal(0, stalls[1]);
                }
                output.WriteLine($"before release tick={tick} P2 next={sessions[1].NextFrame} " +
                    $"confirmed={sessions[1].ConfirmedFrame} verified={sessions[1].VerifiedFrame} " +
                    $"reliable={channels[1].ReliableHashFrame} guardTicks={stalls[1]}");
            }
            while (wire.TryPeek(out var item, out var due) && due.Due <= tick)
            {
                wire.Dequeue();
                var s = sessions[item.To];
                Assert.True(channels[item.To].Receive(item.Channel, item.Packet, p => p.Op switch
                {
                    DuelOp.Hash => s.ReceiveHash(p.Frame, p.Value),
                    DuelOp.Input => s.ReceiveInput(p.Frame, (InputBits)p.Value),
                    _ => throw new InvalidOperationException()
                }), s.Error);
            }
            for (int i = 0; i < 2; i++)
            {
                var s = sessions[i];
                Assert.InRange(s.NextFrame - (s.VerifiedFrame + 1), 0, 128);
                if (s.NextFrame < frames)
                {
                    int target = s.NextFrame + delay;
                    var bits = TerryDemo.Input(target, i);
                    if (s.TryAdvance(bits))
                        channels[i].Send(new(DuelOp.Input, 1, target, (ushort)bits), Now());
                    else if (s.NextFrame - (s.VerifiedFrame+1) == 128) stalls[i]++;
                }
                channels[i].Repair(Now(), 90);
            }
        }
        Assert.All(sessions, s => Assert.Equal(frames - 1, s.VerifiedFrame));
        Assert.All(channels, c => Assert.Equal(frames - 1, c.ReliableHashFrame));
        Assert.Equal(hashes[0], hashes[1]);
        output.WriteLine($"waits={stalls[0]}/{stalls[1]} copies={copies} requests={requests}");
        if (loseCopies) Assert.Equal(9, stalls[1]);
        else if (!lateRequest && !lateTail) Assert.Equal(0, stalls.Sum());
    }

    // One real confirmation stream with manually scheduled peer receipts.
    private sealed class Peer
    {
        public readonly RollbackSession Session;
        public readonly DuelChannels Link;
        public readonly List<DuelPacket> Sent = [];
        public readonly List<ulong> Hashes = [];

        public Peer(DuelTransport transport = DuelTransport.Redundant, int delay = 0)
        {
            Session = new(new BattleSimulation(), BattleState.CreateDefault(), 0, delay, requirePeerHashes: true);
            Link = new DuelChannels(transport, (channel, p) =>
            {
                if (p.Op is DuelOp.HashRequest or DuelOp.HashCopy) Assert.Equal(Inputs, channel);
                Sent.Add(p);
            });
            Link.Send(DuelPacket.Hello(0, 0, 0, delay, 8, transport), 0);
            Link.OpenRound(Open(), Session);
            Link.Receive(Control, Open(), _ => true);
            Session.Confirmed += c =>
            {
                Hashes.Add(c.Hash);
                Link.Send(new(DuelOp.Hash, 1, c.Frame, c.Hash), c.Frame * 17);
            };
        }

        public void Advance(int count)
        {
            for (int i = 0; i < count; i++)
            {
                int f = Session.NextFrame;
                if (f >= Session.InputDelay) Assert.True(Session.ReceiveInput(f, 0));
                Assert.True(Session.TryAdvance(0));
                Link.Send(new(DuelOp.Input, 1, f + Session.InputDelay), f * 17);
                Link.Repair(f * 17, 30);
            }
        }

        public bool Receive(int channel, DuelPacket packet) => Link.Receive(channel, packet,
            h => h.Op == DuelOp.Hash && Session.ReceiveHash(h.Frame, h.Value));
        public bool Copy(int frame) => Receive(Inputs, new(DuelOp.HashCopy, 1, frame, Hashes[frame]));
        public bool Original(int frame) => Receive(Control, new(DuelOp.Hash, 1, frame, Hashes[frame]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void DelayedSenderRetainsExactlyTheReachableSuffixAcrossWraps(int delay)
    {
        const int oldest = 277;
        int n = oldest + 128 + delay;
        var p = new Peer(delay: delay);
        for (int f = 0; f < n; f++)
        {
            p.Advance(1);
            Assert.True(p.Original(f)); // Only the opposite direction has a reliable gap.
        }
        void Request(int f) => Assert.True(p.Receive(Inputs, new(DuelOp.HashRequest, 1, f)));
        void Expect(int f, int count)
        {
            var replies = p.Sent.Where(x => x.Op == DuelOp.HashCopy).ToArray();
            Assert.Equal(Enumerable.Range(f, count), replies.Select(x => x.Frame));
            Assert.All(replies, x => Assert.Equal(p.Hashes[x.Frame], x.Value));
            p.Sent.Clear();
        }

        int now = (n-1)*17 + 1;
        Request(oldest);
        p.Link.Repair(now, 30);
        Expect(oldest, 16);
        Request(oldest); // Still present when queued, overwritten before the next eligible flush.
        p.Advance(1);
        Assert.True(p.Original(n));
        p.Link.Repair(now + 100, 30);
        Expect(oldest + 1, 15);
        Request(oldest - 15); // Entire batch already expired at receipt.
        p.Link.Repair(now + 200, 30);
        Expect(oldest, 0);
        Request(oldest+1);
        p.Link.Repair(now + 300, 30);
        Expect(oldest+1, 16);
        Request(n);
        p.Link.Repair(now + 400, 30);
        Expect(n, 1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(8)]
    public void PendingOverlapSurvivesExpiryBetweenReceiveAndFlush(int delay)
    {
        // With D2 the last full answer was at F238. Another request for
        // F114-129 arrives at F241, while still rate limited. F244 replaces
        // F114 before the next eligible flush, leaving F115-129 available.
        const int first = 114;
        int wrap = first + RollbackSession.History + delay;
        var p = new Peer(delay: delay);
        void Advance()
        {
            p.Advance(1);
            Assert.True(p.Original(p.Session.NextFrame - 1));
        }
        void Repeat() => Assert.True(p.Receive(Inputs, new(DuelOp.HashRequest, 1, first)));
        void CheckCopies(int start)
        {
            var copies = p.Sent.Where(x => x.Op == DuelOp.HashCopy).ToArray();
            Assert.Equal(Enumerable.Range(start, first + 16 - start), copies.Select(x => x.Frame));
            Assert.All(copies, x => Assert.Equal(p.Hashes[x.Frame], x.Value));
            p.Sent.Clear();
        }

        for (int f = 0; f <= wrap - 6; f++) Advance();
        int sentAt = (wrap - 6) * 17;
        Repeat();
        p.Link.Repair(sentAt, 30);
        CheckCopies(first);
        for (int f = 0; f < 3; f++) Advance();
        Repeat();
        Advance();
        Advance();
        p.Link.Repair(sentAt + 99, 30);
        Assert.DoesNotContain(p.Sent, x => x.Op == DuelOp.HashCopy);
        Advance(); // +102 ms. No new request arrived.
        Assert.Equal(wrap, p.Session.ConfirmedFrame);
        CheckCopies(first + 1);
        Repeat();
        p.Link.Repair(sentAt + 201, 30);
        Assert.DoesNotContain(p.Sent, x => x.Op == DuelOp.HashCopy);
        p.Link.Repair(sentAt + 202, 30);
        CheckCopies(first + 1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(8)]
    public void LiveSuffixCannotExtendPastTheRequestedBatch(int delay)
    {
        const int oldest = 277;
        var p = new Peer(delay: delay);
        int n = oldest + 128 + delay;
        for (int f = 0; f < n; f++)
        {
            p.Advance(1);
            Assert.True(p.Original(f));
        }
        for (int offset = 1; offset <= 15; offset++)
        {
            p.Sent.Clear();
            // Include a later-arriving older request. It must not replace
            // the newer request or extend it into unrequested receipts.
            Assert.True(p.Receive(Inputs, new(DuelOp.HashRequest, 1, oldest - offset)));
            Assert.True(p.Receive(Inputs, new(DuelOp.HashRequest, 1, oldest - offset - 1)));
            p.Link.Repair(n * 17 + offset * 100, 30);
            var copies = p.Sent.Where(x => x.Op == DuelOp.HashCopy).ToArray();
            Assert.Equal(Enumerable.Range(oldest, 16 - offset), copies.Select(x => x.Frame));
            Assert.All(copies, x => Assert.Equal(p.Hashes[x.Frame], x.Value));
        }
    }

    [Fact]
    public void PendingCopyCannotBeReplacedOrHideAnExpiredOriginalMismatch()
    {
        var p = new Peer();
        p.Advance(16);
        for (int f = 15; f >= 0; f--) Assert.True(p.Copy(f));
        Assert.Equal(15, p.Session.VerifiedFrame);
        Assert.Equal(-1, p.Link.ReliableHashFrame);
        Assert.True(p.Copy(0));
        p.Advance(128);
        Assert.False(p.Session.CanAdvance);
        Assert.Equal(144, p.Hashes.Count);
        // F0 is now beyond the session's receipt history. The transport
        // must still reject a disagreement with the exact copy it consumed.
        Assert.Throws<InvalidDataException>(() =>
            p.Receive(Control, new(DuelOp.Hash, 1, 0, p.Hashes[0] ^ 1)));
        Assert.Equal(-1, p.Link.ReliableHashFrame);
    }

    [Fact]
    public void UnorderedCopiesNeverVerifyAcrossAHoleOrPublishTwice()
    {
        var p = new Peer();
        p.Advance(15);
        Assert.DoesNotContain(p.Sent, x => x.Op == DuelOp.HashRequest);
        p.Advance(1);
        Assert.Single(p.Sent, x => x.Op == DuelOp.HashRequest);
        for (int f = 15; f > 0; f--) Assert.True(p.Copy(f));
        Assert.Equal(-1, p.Session.VerifiedFrame);
        Assert.True(p.Original(0));
        Assert.Equal(15, p.Session.VerifiedFrame);
        for (int f = 1; f < 16; f++) Assert.True(p.Original(f));
        Assert.Equal(15, p.Link.ReliableHashFrame);
        Assert.True(p.Copy(1));
        Assert.Equal(16, p.Hashes.Count);
    }

    [Fact]
    public void NoAliasOrOverwritingWhenReliableChannelRemainsBlocked()
    {
        var p = new Peer();
        for (int block = 0; block < 8; block++)
        {
            p.Advance(16);
            for (int f = 0; f < 16; f++) Assert.True(p.Copy(block * 16 + f));
        }
        p.Advance(128);
        Assert.Equal(127, p.Session.VerifiedFrame);
        Assert.False(p.Session.CanAdvance);
        Assert.DoesNotContain(p.Sent, x => x.Op == DuelOp.HashRequest && x.Frame >= 128);
        Assert.Throws<InvalidDataException>(() => p.Copy(128));
        for (int f = 0; f < 256; f++) Assert.True(p.Original(f));
        Assert.Equal(255, p.Session.VerifiedFrame);
        Assert.Equal(255, p.Link.ReliableHashFrame);
        Assert.True(p.Session.CanAdvance);
    }

    [Theory]
    [MemberData(nameof(PartialReplies))]
    public void RetryOverlapsOnlyTheTailOfTheCurrentReceiptWindow(int delivered)
    {
        var p = new Peer(delay: 2);
        p.Advance(2);
        Assert.True(p.Original(0));
        Assert.True(p.Original(1));
        for (int block = 0; block < 8; block++)
        {
            p.Advance(16);
            int count = block == 7 ? delivered : 16;
            for (int offset = 0; offset < count; offset++)
                Assert.True(p.Copy(2 + 16 * block + offset));
        }
        Assert.Equal(113 + delivered, p.Session.VerifiedFrame);
        p.Sent.Clear();
        p.Advance(16);
        var retries = p.Sent.Where(x => x.Op == DuelOp.HashRequest).ToArray();
        Assert.InRange(retries.Length, 1, 3);
        Assert.All(retries, r => Assert.Equal(114, r.Frame));
        Assert.Throws<InvalidDataException>(() => p.Copy(130));
        for (int f = 129; f >= 114; f--)
        {
            Assert.True(p.Copy(f));
            Assert.Equal(f > 114 + delivered ? 113 + delivered : 129, p.Session.VerifiedFrame);
        }
        p.Sent.Clear();
        p.Advance(112);
        Assert.False(p.Session.CanAdvance); // Exactly 128 unverified after F129.
        Assert.DoesNotContain(p.Sent, x => x.Op == DuelOp.HashRequest);
        for (int f = 2; f < 258; f++) Assert.True(p.Original(f));
        Assert.Equal(257, p.Link.ReliableHashFrame);
        Assert.Equal(257, p.Session.VerifiedFrame);
        Assert.Equal(258, p.Hashes.Count);
    }

    public static IEnumerable<object[]> PartialReplies() =>
        Enumerable.Range(1, 15).Select(n => new object[] { n });

    [Fact]
    public void ConflictsAndDiscontinuitiesFailClosed()
    {
        var p = new Peer();
        p.Advance(16);
        Assert.Throws<InvalidDataException>(() => p.Original(1));
        Assert.True(p.Copy(1));
        Assert.Throws<InvalidDataException>(() =>
            p.Receive(Inputs, new(DuelOp.HashCopy, 1, 1, p.Hashes[1] ^ 1)));
        Assert.False(p.Receive(Inputs, new(DuelOp.HashCopy, 1, 0, p.Hashes[0] ^ 1)));
        Assert.Contains("Desync", p.Session.Error);
        Assert.False(p.Session.CanAdvance);
    }

    [Fact]
    public void RequestsAreRateLimitedAndCanNeverReadAWrappedHash()
    {
        var p = new Peer();
        p.Advance(128);
        for (int n = 0; n < 100; n++)
            Assert.True(p.Receive(Inputs, new(DuelOp.HashRequest, 1, 0)));
        Assert.True(p.Original(0));
        p.Advance(1); // Slot 0 now contains F128, before the pending reply was flushed.
        var live = p.Sent.Where(x => x.Op == DuelOp.HashCopy).ToArray();
        Assert.Equal(Enumerable.Range(1, 15), live.Select(x => x.Frame));
        Assert.All(live, x => Assert.Equal(p.Hashes[x.Frame], x.Value));
        p.Sent.Clear();
        Assert.True(p.Receive(Inputs, new(DuelOp.HashRequest, 1, 1)));
        p.Link.Repair(2300, 30);
        for (int n = 0; n < 100; n++)
        {
            Assert.True(p.Receive(Inputs, new(DuelOp.HashRequest, 1, 1)));
            p.Link.Repair(2301, 30);
        }
        var copies = p.Sent.Where(x => x.Op == DuelOp.HashCopy).ToArray();
        Assert.Equal(Enumerable.Range(1, 16), copies.Select(x => x.Frame));
        Assert.All(copies, x => Assert.Equal(p.Hashes[x.Frame], x.Value));
        Assert.Equal(0, p.Session.VerifiedFrame);
    }

    [Theory]
    [InlineData(DuelOp.HashRequest)]
    [InlineData(DuelOp.HashCopy)]
    public void CopiesCannotCrossChannelsOrRounds(DuelOp op)
    {
        var p = new Peer();
        var packet = new DuelPacket(op, 1, 0);
        Assert.Throws<InvalidOperationException>(() => p.Link.Send(packet, 0));
        Assert.Throws<InvalidDataException>(() => p.Receive(Control, packet));
        Assert.Throws<InvalidDataException>(() => p.Receive(Inputs, packet with { Round = 2 }));
        Assert.Throws<InvalidDataException>(() => p.Receive(Inputs, packet with { Frame = 65 }));
        Assert.Throws<InvalidDataException>(() => new Peer(DuelTransport.Reliable).Receive(Inputs, packet));
        if (op == DuelOp.HashCopy) Assert.Throws<InvalidDataException>(() => p.Receive(Inputs, packet));
        p.Link.Send(new(DuelOp.Seal, 1, Digest: new byte[32]), 0);
        Assert.True(p.Receive(Inputs, packet));
        p.Link.OpenRound(Open(2), p.Session);
        Assert.True(p.Receive(Inputs, packet));
        Assert.True(p.Receive(Inputs, packet with { Round = 2 })); // Overtook Open.
        Assert.True(p.Link.Receive(Control, Open(2), _ => true));
        Assert.Equal(-1, p.Session.VerifiedFrame);
        Assert.Equal(-1, p.Link.ReliableHashFrame);
    }
}
