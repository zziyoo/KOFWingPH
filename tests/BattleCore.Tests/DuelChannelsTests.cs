using System.Runtime.CompilerServices;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Netplay;
using Xunit;
using Xunit.Abstractions;
using static NewKOF.BattleCore.Netplay.DuelChannels;

namespace NewKOF.BattleCore.Tests;

public sealed class DuelChannelsTests(ITestOutputHelper output)
{
    private static readonly byte[] Digest = new byte[32];
    private static DuelPacket Open(int round = 1) => new(DuelOp.Open, round, Digest: Digest);
    private static DuelPacket Hello(DuelTransport transport, int delay = 0, int window = 8) =>
        DuelPacket.Hello(0, 0, 0, delay, window, transport);

    private sealed class Endpoint
    {
        public readonly List<(int Channel, DuelPacket Packet)> Sent = [];
        public readonly List<DuelPacket> Delivered = [];
        public readonly DuelChannels Link;

        public Endpoint(DuelTransport mode = DuelTransport.Redundant, int delay = 0, bool opened = true,
            int window = 8, Func<int, bool>? prioritize = null, Func<int, int, bool>? recover = null)
        {
            Link = new DuelChannels(mode, (channel, packet) =>
                Sent.Add((channel, DuelPacket.Decode(packet.Encode()))))
                { CanPrioritizeRefresh = prioritize, RecoverRetiredRefresh = recover };
            Link.Send(Hello(mode, delay, window), 0);
            Link.Send(Open(), 0);
            if (opened) Receive(Control, Open());
            Sent.Clear();
            Delivered.Clear();
        }

        public void Sample(int frame, ulong value, long now = 0) =>
            Link.Send(new(DuelOp.Input, 1, frame, value), now);

        public void Receive(int channel, DuelPacket packet) =>
            Assert.True(Link.Receive(channel, DuelPacket.Decode(packet.Encode()), p => { Delivered.Add(p); return true; }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    public void RefreshCoversOldestHoleAfterInitialBurstDuringProgress(int delay)
    {
        const int gap = 769;
        var sender = new Endpoint(delay: delay);
        var hits = new List<int>();
        for (int f = delay; f <= gap + 14; f++)
        {
            // As in L6 R6, ack 768 at +6 samples. No later hash reaches the sender.
            long now = f * 1000L / 60;
            if (f - 7 >= delay && f - 7 < gap)
                sender.Receive(Control, new(DuelOp.Hash, 1, f - 7));
            sender.Sent.Clear();
            sender.Sample(f, (ushort)(f & 255), now);
            sender.Link.Repair(now, 130);
            Assert.InRange(sender.Sent.Count(p => p.Channel == Inputs), 1, 2);
            foreach (var (channel, packet) in sender.Sent)
            {
                int age = packet.Frame - gap;
                if (channel != Inputs || age is < 0 or >= DuelPacket.BundleSize) continue;
                Assert.Equal((ushort)(gap & 255), (ushort)(packet.Value >> (16 * age)));
                hits.Add(f - gap);
            }
        }
        output.WriteLine($"F769 coverage by offset: {string.Join(",", hits)}");
        Assert.Contains(hits, offset => offset is >= 7 and <= 12);
        Assert.Equal(0, sender.Link.RepairsSent);
    }

    [Fact]
    public void TransportNegotiatedBeforePlayingAndEachOpcodeHasOneChannel()
    {
        var split = new Endpoint();
        var original = new Endpoint(DuelTransport.Reliable);
        Assert.Equal(DuelTransport.Redundant, DuelPacket.Decode(Hello(DuelTransport.Redundant).Encode()).Transport);
        Assert.Throws<InvalidDataException>(() => split.Receive(Control, Hello(DuelTransport.Reliable)));
        Assert.Throws<InvalidDataException>(() => original.Receive(Control, Hello(DuelTransport.Redundant)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Hello((DuelTransport)2));
        byte[] bytes = Hello(DuelTransport.Redundant).Encode();
        bytes[^1] = 2;
        Assert.Throws<InvalidDataException>(() => DuelPacket.Decode(bytes));

        var batch = new DuelPacket(DuelOp.InputBundle, 1, 0, 3);
        Assert.Throws<InvalidDataException>(() => original.Receive(Inputs, batch));
        Assert.Throws<InvalidDataException>(() => split.Receive(Control, batch));
        Assert.Throws<InvalidDataException>(() => split.Receive(Inputs, new(DuelOp.Hash, 1)));
        Assert.Throws<InvalidDataException>(() => split.Receive(Inputs, new(DuelOp.Input, 1)));
        original.Sample(0, 1);
        original.Link.Repair(2000, 30);
        Assert.Equal((Control, new DuelPacket(DuelOp.Input, 1, 0, 1)), Assert.Single(original.Sent));
    }

    [Fact]
    public void BundlePreservesPhysicalBitsAndCoversThreeConsecutiveLosses()
    {
        var sender = new Endpoint(delay: 2);
        var receiver = new Endpoint(delay: 2);
        for (int f = 2; f <= 5; f++) sender.Sample(f, (ulong)(f * 100));
        var last = sender.Sent[^1];
        Assert.Equal(Inputs, last.Channel);
        Assert.Equal(DuelOp.InputBundle, last.Packet.Op);
        Assert.Equal(17, last.Packet.Encode().Length);
        receiver.Receive(last.Channel, last.Packet);
        Assert.Equal(new[] { 2, 3, 4, 5 }, receiver.Delivered.Select(p => p.Frame));
        Assert.Equal(new ulong[] { 200, 300, 400, 500 }, receiver.Delivered.Select(p => p.Value));
        receiver.Receive(Inputs, sender.Sent[0].Packet);
        Assert.Equal(2, receiver.Delivered[^1].Frame);
        sender.Sample(5, 500);
        Assert.Equal(last, sender.Sent[^1]);
        Assert.Throws<InvalidOperationException>(() => sender.Sample(5, 499));
        Assert.Throws<InvalidOperationException>(() => sender.Sample(7, 1));
        Assert.Equal(5, sender.Link.UnreliableSent);
    }

    [Fact]
    public void DeliverySeparatesFirstCopyRepairAndStaleOverlapWithoutFiltering()
    {
        var link = new Endpoint(delay: 2);
        for (int f = 2; f <= 5; f++) link.Sample(f, 0);
        var last = link.Sent[^1].Packet;
        link.Receive(Inputs, last); // first inputs 2..5, including three older slots
        link.Receive(Inputs, link.Sent[0].Packet);
        link.Receive(Inputs, last);
        link.Receive(Control, new(DuelOp.Input, 1, 6));
        link.Receive(Control, new(DuelOp.Input, 1, 5));
        link.Receive(Inputs, new(DuelOp.InputBundle, 1, 6));
        link.Receive(Control, new(DuelOp.Hash, 1, 1));
        var d = link.Link.Delivery;
        Assert.Equal(5, d.FreshInputs);
        Assert.Equal(3, d.CopyFirst);
        Assert.Equal(1, d.RepairFirst);
        Assert.Equal(1, d.DuplicateRepairs);
        Assert.Equal(10, d.DuplicateInputs);
        Assert.Equal(2, d.LateInputs); // four samples, frames 2 and 3 already simulated
        Assert.Equal(2, d.MaxLateFrames);
        Assert.Equal(2, d.MaxHashLagFrames);
        Assert.Equal(1, d.OutOfOrderBundles);
        Assert.Equal(3, d.MaxReorderFrames);
        Assert.Equal(1, d.DuplicateBundles);
        Assert.Equal(15, link.Delivered.Count(p => p.Op == DuelOp.Input));
        // Observing a repeated frame must not hide a conflict from RollbackSession.
        link.Receive(Control, new(DuelOp.Input, 1, 6, 1));
        Assert.Equal(1UL, link.Delivered[^1].Value);
        Assert.Equal(5, d.FreshInputs);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    public void MidRoundHoleRecoversWithoutWaitingForReliableChannel(int delay)
    {
        const int missing = 553;
        var sender = new Endpoint(delay: delay);
        var receiver = new Endpoint(delay: delay);
        int recoveredAt = -1;
        for (int frame = delay; frame <= missing + 8; frame++)
        {
            sender.Sent.Clear();
            long ms = frame * 1000L / 60;
            receiver.Sample(frame, 0, ms); // both peers keep sampling until the window fills
            sender.Sample(frame, (ulong)(frame % 64), ms);
            sender.Link.Repair(ms, 120);
            if (frame < missing)
            {
                sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, frame));
                receiver.Receive(Control, new DuelPacket(DuelOp.Hash, 1, frame));
            }
            if (frame >= missing && frame < missing + 5) continue; // all channel-1 copies in burst
            foreach (var packet in sender.Sent.Where(x => x.Channel == Inputs))
                receiver.Receive(Inputs, packet.Packet);
            if (receiver.Delivered.Any(x => x.Frame == missing))
            {
                recoveredAt = frame;
                break;
            }
            receiver.Delivered.Clear();
        }
        Assert.InRange(recoveredAt, missing + 5, missing + 7);
        Assert.Equal(0, sender.Link.RepairsSent);
        Assert.All(receiver.Delivered, p => Assert.Equal((ulong)(p.Frame % 64), p.Value));
    }

    [Fact]
    public void BackToBackSixAndFourStepFlushesDoNotSkipTheOldestUnacknowledgedBlock()
    {
        var link = new Endpoint(delay: 4);
        for (int i = 4; i <= 246; i++)
        {
            link.Sample(i, (ulong)i, 0);
            link.Receive(Control, new DuelPacket(DuelOp.Hash, 1, i));
            link.Link.Repair(0, 120);
        }
        // R1 P2 of the first jitter D4 trial. Simulate the 152 ms draw gap
        // and lose the burst carrying F248; neither flush ends on an odd frame.
        for (int i = 247; i <= 252; i++) link.Sample(i, (ulong)i, 152);
        link.Link.Repair(152, 120);
        for (int i = 253; i <= 256; i++) link.Sample(i, (ulong)i, 163);
        link.Link.Repair(163, 120);
        link.Receive(Control, new DuelPacket(DuelOp.Hash, 1, 247));
        link.Sent.Clear();
        for (int i = 257; i <= 260; i++)
        {
            int now = 185 + 17 * (i - 257);
            link.Sample(i, (ulong)i, now);
            link.Link.Repair(now, 120);
        }
        var copies = link.Sent.Where(p => p.Channel == Inputs && p.Packet.Frame is >= 248 and <= 251).ToArray();
        Assert.Equal(new[] { 249, 251 }, copies.Select(p => p.Packet.Frame));
        foreach (var (_, packet) in copies)
            Assert.Equal(248, (ushort)(packet.Value >> ((packet.Frame - 248) * 16)));
        Assert.Equal(0, link.Link.RepairsSent);
    }

    [Theory]
    [InlineData(0, 200, 215, 270)]
    [InlineData(2, 1074, 1093, 392)]
    [InlineData(4, 1074, 1093, 392)]
    [InlineData(8, 1074, 1093, 392)]
    public void FirstStationaryRefreshCanRecoverTheHoleBehindABusyInterleave(
        int delay, int missing, int newest, int stalledAt)
    {
        var sender = new Endpoint(delay: delay);
        var receiver = new Endpoint(delay: delay);
        int frame = delay;
        void SampleThrough(int last, int now)
        {
            for (; frame <= last; frame++) sender.Sample(frame, (ushort)(frame & 255), now);
        }
        void Ack(int through) => sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, through));

        // Start with pending interleaved copies two blocks behind the gap.
        for (int f = delay; f <= missing - 7; f++)
        {
            SampleThrough(f, 0);
            Ack(f);
            receiver.Sample(f, 0);
            receiver.Receive(Control, new DuelPacket(DuelOp.Hash, 1, f));
        }
        receiver.Delivered.Clear();
        SampleThrough(missing - 1, 500);
        sender.Link.Repair(500, 120);
        sender.Link.Repair(540, 120);
        Ack(missing - 5);
        sender.Sent.Clear();
        void Flush(int offset, int at)
        {
            SampleThrough(missing + offset, 600 + at);
            sender.Link.Repair(600 + at, 120);
        }
        if (missing == 1074)
        {
            // R4 D2: 4 + 3 + 4 + 5 + 4 samples in five slow updates.
            Flush(3, 0);
            Flush(6, 55);
            Ack(missing - 1);
            Flush(10, 127);
            Flush(15, 215);
            Flush(19, 310);
        }
        else
        {
            // R1 D0: ACK F199 arrived before the first five samples.
            Ack(missing - 1);
            Flush(4, 0);
            Flush(9, 118);
            Flush(15, 233);
        }
        Assert.Equal(newest + 1, frame);
        bool Covers(DuelPacket p) => p.Op == DuelOp.InputBundle &&
            p.Frame >= missing && p.Frame < missing + DuelPacket.BundleSize;
        Assert.Equal(new[] { missing, missing + 1, missing + 2, missing + 3, missing + 1, missing + 3 },
            sender.Sent.Where(x => Covers(x.Packet)).Select(x => x.Packet.Frame));

        // Lose all six copies. The other seat now needs this input to leave
        // W8, but this sender also stopped sampling. Ordered repairs may be late.
        int Refresh(int at)
        {
            sender.Sent.Clear();
            sender.Link.Repair(600 + at, 120);
            var message = Assert.Single(sender.Sent, x => x.Channel == Inputs).Packet;
            receiver.Receive(Inputs, message);
            return message.Frame;
        }
        Assert.Equal(missing + 3, Refresh(stalledAt));
        Assert.Equal(Enumerable.Range(missing, 4).Select(f => new DuelPacket(
            DuelOp.Input, 1, f, (ushort)(f & 255))), receiver.Delivered);
        // Preserve the displaced refresh, and give the rest of the queue its turn.
        int displaced = missing == 1074 ? missing + 7 : missing + 5;
        Assert.Equal(displaced, Refresh(stalledAt + 80));
        Assert.Equal(displaced + 2, Refresh(stalledAt + 160));
        Assert.True(sender.Link.RepairsSent > 0);
    }

    [Theory]
    [InlineData(false, 1077, 1081)]
    [InlineData(true, 1081, 1077)]
    public void RetiredRefreshLeavesTheNextStationaryTurnAvailableAtF1074(bool aware, int first, int second)
    {
        // Native D2/W8, four inputs per slow update. The first six
        // covers of F1074 are lost. The next unsequenced group (#1285)
        // is retired locally (counter 23 -> 30, limit 24). #1286 passes.
        int limit = 32, counter = 8;
        var offered = new List<int>();
        var sender = new Endpoint(delay: 2, prioritize: end =>
        {
            offered.Add(end);
            return !aware || FriendThrottle.Predict(limit, counter, 0) != false;
        });
        var sent = new List<int>();
        var repairs = new List<int>();
        int f = 2;
        void Ack(int through) => sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, through));
        void Sample(int end, int now)
        {
            for (; f <= end; f++) sender.Sample(f, (ushort)(f & 255), now);
        }
        void Flush(int now, int rtt = 59)
        {
            sender.Link.Repair(now, rtt);
            foreach (var (channel, packet) in sender.Sent)
            {
                if (channel == Control) { repairs.Add(packet.Frame); continue; }
                Assert.Equal(DuelOp.InputBundle, packet.Op);
                for (int i = 0; i < 4; i++)
                    Assert.Equal((ushort)((packet.Frame - i) & 255), (ushort)(packet.Value >> (16 * i)));
                sent.Add(packet.Frame);
            }
            sender.Sent.Clear();
        }
        for (; f <= 1061; f++) { sender.Sample(f, (ushort)(f & 255)); Ack(f); }
        Sample(1065, 0);
        Sample(1069, 67);
        Sample(1073, 133);
        sender.Sent.Clear();
        Flush(133);
        sent.Clear();
        for (int i = 0; i < 5; i++)
        {
            if (i < 3) Ack(1065 + 4 * i);
            int now = 200 + (i * 200 + 1) / 3;
            Sample(1077 + 4 * i, now);
            Flush(now);
            counter = (counter + 5 * 7) % 32;
        }
        Assert.Equal(25, sent.Count);
        Assert.Equal(new[] { 1074, 1075, 1076, 1077, 1075, 1077 },
            sent.Where(end => end is >= 1074 and <= 1077));
        Assert.Equal(23, counter);
        sent.Clear();
        limit = 24;
        Flush(544, 68);
        counter = 30;
        limit = 32;
        foreach (int now in new[] { 598, 665, 731, 798, 865, 934, 998, 1072, 1131, 1198 })
            Flush(now, 64);

        // Same eleven refreshes, second one reaches the gap 600 ms earlier.
        Assert.Equal(new[] { first, second, 1083, 1085, 1087, 1089, 1093, 1089, 1085, 1081, 1077 }, sent);
        Assert.Equal(Enumerable.Repeat(1077, aware ? 2 : 1), offered);
        Assert.Equal(Enumerable.Range(1074, 20), repairs);
    }

    [Theory]
    [InlineData(false, 263, 265, 267)]
    [InlineData(true, 259, 263, 265)]
    public void RetiredWhileAdvancingAtF256(bool enabled, int first, int second, int third)
    {
        // D4/W8, R1. P2 still samples after all six covers of F256
        // retire locally. At +234 ms a due interleave can now pass.
        var coverage = new FriendThrottle();
        var borrowed = new List<(int End, int Displaced)>();
        int cap = 32, before = 0, ahead = 0;
        var sender = new Endpoint(delay: 4, recover: (end, displaced) =>
        {
            if (!enabled || !coverage.AllRetired(end) || FriendThrottle.Predict(cap, before, ahead) != true)
                return false;
            borrowed.Add((end, displaced));
            return true;
        });
        int f = 4;
        void Ack(int through) => sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, through));
        for (; f < 241; f++) { sender.Sample(f, (ushort)f); Ack(f); }
        for (; f < 245; f++) sender.Sample(f, (ushort)f);
        sender.Sent.Clear();
        var covers = new List<int>();
        var repairs = new List<int>();
        int counter = 7;
        void Tick(int at, int through, int expected, int limit, int after, int rtt)
        {
            int now = 205 + at;
            int queued = through - f + 1;
            (cap, before, ahead) = (limit, counter, queued);
            for (; f <= through; f++) sender.Sample(f, (ushort)(f & 255), now);
            sender.Link.Repair(now, rtt);
            var groups = sender.Sent.Where(x => x.Channel == Inputs).Select(x => x.Packet).ToList();
            Assert.Equal(queued + (expected >= 0 ? 1 : 0), groups.Count);
            if (expected >= 0) Assert.Equal(expected, groups[^1].Frame);
            bool dropped = false;
            foreach (var packet in groups)
            {
                if (!dropped) { counter = (counter + 7) % 32; dropped = counter > limit; }
                coverage.Submitted(packet.Frame, !dropped);
                for (int k = 0; k < 4; k++)
                    Assert.Equal((ushort)((packet.Frame - k) & 255), (ushort)(packet.Value >> (16 * k)));
                if (packet.Frame is >= 256 and <= 259)
                    covers.Add(dropped ? -packet.Frame : packet.Frame);
            }
            Assert.Equal(after, counter);
            repairs.AddRange(sender.Sent.Where(x => x.Channel == Control).Select(x => x.Packet.Frame));
            sender.Sent.Clear();
        }
        // Rounded flush offsets, final sample, refresh end, throttle,
        // post-Flush counter and RTT from consecutive R1 updates.
        Tick(-161, 248, 241, 32, 10, 141);
        Ack(241);
        Tick(-132, 250, 243, 32, 31, 141);
        Ack(245);
        Tick(-74, 253, 247, 32, 27, 127);
        Tick(-45, 255, 249, 32, 16, 123);
        Ack(247);
        Tick(0, 257, 251, 22, 23, 177);
        Ack(253);
        Tick(112, 263, 255, 11, 30, 274);
        Tick(119, 265, 257, 11, 12, 274);
        Tick(128, 265, -1, 11, 12, 274);
        Ack(255);
        Tick(155, 266, 259, 11, 19, 274);
        Tick(187, 268, 261, 11, 26, 254);
        Assert.Equal(new[] { -256, -257, -258, -259, -257, -259 }, covers);
        Tick(234, 271, first, 31, 22, 157);
        Tick(386, 276, second, 31, 0, 189);
        Tick(564, 279, third, 30, 28, 254);
        Tick(660, 279, 259, 30, 3, 254);
        Assert.Equal(Enumerable.Repeat((259, 263), enabled ? 1 : 0), borrowed);
        Assert.Equal(Enumerable.Repeat(259, enabled ? 2 : 1), covers.Skip(6));
        Assert.Equal(new[] { 256, 257 }, repairs);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(null)]
    public void OnlyKnownLocalDropsAreRetiredAndOnePossibleForwardIsEnough(bool? allowed)
    {
        int size = RollbackSession.History + RollbackSession.MaxInputDelay;
        var coverage = new FriendThrottle();
        for (int frame = 0; frame < 4; frame++)
        {
            Assert.False(coverage.AllRetired(3));
            coverage.Submitted(frame, false);
        }
        Assert.True(coverage.AllRetired(3));
        coverage.Submitted(2, allowed);
        coverage.Submitted(2, false);
        Assert.False(coverage.AllRetired(3));
        for (int frame = size; frame < size + 4; frame++) coverage.Submitted(frame, false);
        Assert.True(coverage.AllRetired(size + 3));
        Assert.False(coverage.AllRetired(3));
        coverage.Open();
        Assert.False(coverage.AllRetired(size + 3));
    }

    [Theory]
    [InlineData(8, 0, true)]
    [InlineData(8, 1, false)]
    [InlineData(4, 0, false)]
    public void RecoveryRequiresAPossibleHoleBeforeReliableHandoff(int window, int repair, bool borrow)
    {
        int offers = 0;
        var sender = new Endpoint(window: window, recover: (_, _) => { offers++; return true; });
        // Each advancing flush is due one interleave. Cursor reaches F5
        // after F1 and F3. A reliable handoff or N > 2W rules out priority.
        for (int f = 0; f < 7; f++) sender.Sample(f, (ushort)f);
        sender.Link.Repair(40, 300);
        sender.Sample(7, 7, 50);
        sender.Link.Repair(50 + repair * 100, repair == 1 ? 0 : 300);
        sender.Sent.Clear();
        sender.Sample(8, 8, 160);
        sender.Sample(9, 9, 160);
        sender.Link.Repair(160, 300);
        Assert.Equal(borrow ? 1 : 0, offers);
        Assert.Equal(new[] { 8, 9, borrow ? 3 : 5 }, sender.Sent.Select(x => x.Packet.Frame));
        Assert.Equal(repair * 7, sender.Link.RepairsSent);
        sender.Sent.Clear();
        sender.Sample(10, 10, 200);
        sender.Sample(11, 11, 200);
        sender.Link.Repair(200, 300);
        Assert.Equal(borrow ? 1 : 0, offers);
        Assert.Equal(new[] { 10, 11, borrow ? 5 : 7 }, sender.Sent.Select(x => x.Packet.Frame));
    }

    [Fact]
    public void QueueHintIncludesEveryEarlierCopyAndFallsBackOnUnknownStatistics()
    {
        // The counter need only equal the limit to pass, even at zero.
        Assert.True(FriendThrottle.Predict(0, 25, 0));
        Assert.True(FriendThrottle.Predict(30, 23, 0));
        Assert.True(FriendThrottle.Predict(31, 24, 17));
        Assert.False(FriendThrottle.Predict(24, 16, 1)); // 23 then 30
        Assert.False(FriendThrottle.Predict(24, 23, 1)); // 30 retires the suffix before 5
        Assert.False(FriendThrottle.Predict(0, 25, 1));
        Assert.Null(FriendThrottle.Predict(-1, 20, 0));
        Assert.Null(FriendThrottle.Predict(33, 0, 0));
        Assert.Null(FriendThrottle.Predict(0, 32, 0));
        Assert.Null(FriendThrottle.Predict(0, 0, int.MaxValue));
    }

    private static Endpoint StoppedAtGap(int gap, Func<int, bool> prioritize)
    {
        var sender = new Endpoint(delay: 2, prioritize: prioritize);
        for (int f = 2; f < gap + 20; f++)
        {
            sender.Sample(f, (ushort)(f & 255), f * 17L);
            if (f < gap) sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, f));
            sender.Link.Repair(f * 17L, 300);
        }
        return sender;
    }

    [Fact]
    public void DeferredSweepKeepsMovingAtZeroThrottle()
    {
        // R1 F484: the first four stopped refreshes see a limit of zero.
        // The fifth finally passes (counter 2, limit 2) in normal sweep order.
        int counter = 31, limit = 0, offers = 0;
        var sender = StoppedAtGap(484, end =>
        {
            Assert.Equal(487, end);
            offers++;
            return FriendThrottle.Predict(limit, counter, 0) != false;
        });
        for (int i = 0; i < 5; i++)
        {
            if (i == 4) limit = 2;
            sender.Sent.Clear();
            sender.Link.Repair(503 * 17L + 100 + i * 25, 300);
            Assert.Equal(503 - 4 * i, Assert.Single(sender.Sent).Packet.Frame);
            counter = (counter + 7) % 32;
            Assert.Equal(i == 4, counter <= limit);
        }
        Assert.Equal(4, offers);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeferredSweepUsesOnlyDueTurnsAndRechecksARealAck(bool ack)
    {
        int offered = 0;
        var sender = StoppedAtGap(886, end =>
        {
            Assert.Equal(889, end);
            return ++offered > 1;
        });
        void Check(int ms, int? end)
        {
            sender.Sent.Clear();
            sender.Link.Repair(905 * 17L + ms, 300);
            if (end == null) Assert.Empty(sender.Sent);
            else Assert.Equal(end, Assert.Single(sender.Sent).Packet.Frame);
        }
        Check(100, 905);
        if (ack) sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, 886));
        Check(124, null);
        Check(125, ack ? 901 : 889);
        Check(150, ack ? 897 : 901);
        Assert.Equal(ack ? 1 : 2, offered);
        Assert.Equal(0, sender.Link.RepairsSent);
    }

    [Fact]
    public void StationaryRetrySharesTheBudgetAndResumesBothCursors()
    {
        var sender = new Endpoint();
        for (int i = 0; i < 24; i++) sender.Sample(i, (ulong)i, i == 23 ? 32 : 0);

        int Refresh(long now)
        {
            sender.Sent.Clear();
            sender.Link.Repair(now, 0);
            var item = Assert.Single(sender.Sent, x => x.Channel == Inputs);
            return item.Packet.Frame;
        }

        Assert.Equal(1, Refresh(32));
        Assert.Equal(3, Refresh(33)); // the regular interleave already covers F0
        Assert.Equal(5, Refresh(56)); // less than 25 ms since the last new sample
        Assert.Equal(3, Refresh(82)); // first eligible stationary turn
        sender.Sample(24, 24, 83);
        Assert.Equal(7, Refresh(83)); // displaced copy
        Assert.Equal(9, Refresh(108)); // too soon for another oldest retry
        Assert.Equal(3, Refresh(148));
        Assert.Equal(11, Refresh(248));
        Assert.Equal(13, Refresh(348)); // no second retry at this stop
        sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, 6));
        Assert.Equal(15, Refresh(448));
        sender.Sample(25, 25, 449);
        Assert.Equal(17, Refresh(449));
        Assert.Equal(10, Refresh(474)); // cover F7–10 after progress and an ACK
        Assert.Equal(19, Refresh(575));
        Assert.Equal(21, Refresh(675));
        Assert.Equal(25, Refresh(775)); // original newest-first sweep still follows
        Assert.Equal(26, sender.Link.RepairsSent);
    }

    [Fact]
    public void StationaryRetryNeverReadsAReusedOldestSample()
    {
        const int capacity = RollbackSession.History + RollbackSession.MaxInputDelay;
        // Exercise the transport alone after the reliable handoff. The live
        // room's 128-frame guard normally stops advancement before this point.
        // With the ring full, the first safe four-sample block ends at F3.
        foreach (bool stopped in new[] { false, true })
        {
            var sender = new Endpoint();
            for (int i = 0; i < capacity; i++)
                sender.Sample(i, (ulong)i, !stopped && i == capacity - 1 ? 150 : 0);

            void Check(int now, int end)
            {
                sender.Sent.Clear();
                sender.Link.Repair(now, 0);
                var copy = Assert.Single(sender.Sent, item => item.Channel == Inputs).Packet;
                Assert.Equal(end, copy.Frame);
                for (int age = 0; age < 4; age++)
                    Assert.Equal((ushort)(end - age), (ushort)(copy.Value >> (age * 16)));
            }
            Check(150, 3);
            Check(151, stopped ? 3 : 5);
            sender.Sample(capacity, capacity, 152); // overwrites F0
            Check(200, stopped ? 5 : 7);
            Check(230, stopped ? 7 : 9); // never retry F0 at this stop
            Assert.DoesNotContain(sender.Sent, item => item.Packet.Frame == 0);
        }
    }

    [Fact]
    public void StationaryRetryCoversEveryRingPositionAndBothInterleaveParities()
    {
        const int capacity = RollbackSession.History + RollbackSession.MaxInputDelay;
        foreach (int delay in new[] { 0, 2, 4, 8 })
        {
            var sender = new Endpoint(delay: delay);
            // 13 is coprime to 136. Each turn has six, five, then two new
            // samples, two regular interleaves and a stationary refresh.
            for (int i = 0; i < capacity; i++)
            {
                int gap = delay + i * 13;
                long start = i * 300L;
                for (int k = 0; k < 13; k++)
                {
                    long now = start + (k < 6 ? 0 : k < 11 ? 90 : 180);
                    sender.Sample(gap + k, (ushort)((gap + k) & 255), now);
                    if (k is 5 or 10 or 12) sender.Link.Repair(now, 300);
                }
                sender.Sent.Clear();
                sender.Link.Repair(start + 205, 300);
                var retry = Assert.Single(sender.Sent);
                Assert.Equal(Inputs, retry.Channel);
                Assert.Equal(gap + 3, retry.Packet.Frame);
                for (int age = 0; age < 4; age++)
                    Assert.Equal((ushort)((gap + 3 - age) & 255), (ushort)(retry.Packet.Value >> (age * 16)));
                sender.Sent.Clear();
                sender.Link.Repair(start + 230, 300);
                Assert.Equal(gap + (i % 2 == 0 ? 5 : 4), Assert.Single(sender.Sent).Packet.Frame);
                sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, gap + 12));
            }
            Assert.Equal(0, sender.Link.RepairsSent);
        }
    }

    private static Endpoint BacklogAfterSlowUpdates()
    {
        var sender = new Endpoint();
        for (int f = 0; f < 16; f++)
        {
            long now = f < 6 ? 0 : f < 11 ? 90 : 180;
            sender.Sample(f, (ulong)f, now);
            if (f is 5 or 10 or 15) sender.Link.Repair(now, 300);
        }
        sender.Sent.Clear();
        return sender;
    }

    [Theory]
    [InlineData(16)]
    [InlineData(17)]
    public void StationaryRetryStillRunsWhenPollingReturnsToSixtyHz(int gapMs)
    {
        var sender = BacklogAfterSlowUpdates();
        // No new sample. A regular interleave in the first poll must not
        // restart the 25 ms clock that measures lack of sampling progress.
        sender.Link.Repair(180 + gapMs, 300);
        Assert.Equal(5, Assert.Single(sender.Sent).Packet.Frame);
        sender.Sent.Clear();
        sender.Link.Repair(180 + 2 * gapMs, 300);
        Assert.Equal(3, Assert.Single(sender.Sent).Packet.Frame);
        sender.Sent.Clear();
        sender.Link.Repair(180 + 3 * gapMs, 300);
        Assert.Equal(7, Assert.Single(sender.Sent).Packet.Frame);
    }

    [Fact]
    public void StationaryRetryPreservesTheSweepDeadlineAfterAnAck()
    {
        var sender = BacklogAfterSlowUpdates();
        sender.Link.Repair(210, 300);
        Assert.Equal(3, Assert.Single(sender.Sent).Packet.Frame);
        // The ACK now removes the displaced interleave. The idle sweep
        // should keep the same 25 ms spacing as after a regular interleave.
        sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, 12));
        sender.Sent.Clear();
        sender.Link.Repair(234, 300);
        Assert.Empty(sender.Sent);
        sender.Link.Repair(235, 300);
        Assert.Equal(15, Assert.Single(sender.Sent).Packet.Frame);
    }

    [Theory]
    [InlineData(885, 889)]
    [InlineData(877, 889)]
    [InlineData(886, 905)]
    public void StoppedSweepCanReachF886BeforeReliableFallback(int ack, int expected)
    {
        // Native D2 jitter R4. F886 is missing on the far side at next=894.
        // The sender eventually stops at next=904, with inputs through F905.
        var sender = new Endpoint(delay: 2);
        void Ack(int through) => sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, through));
        int f = 2;
        void SampleThrough(int last, int now)
        {
            for (; f <= last; f++) sender.Sample(f, (ushort)(f & 255), now);
        }
        void Flush(int at, int? end, int through = -1)
        {
            SampleThrough(through, at);
            sender.Sent.Clear();
            sender.Link.Repair(at, 300);
            var refreshes = sender.Sent.Where(p => p.Channel == Inputs).ToArray();
            if (!end.HasValue) { Assert.Empty(refreshes); return; }
            var copy = Assert.Single(refreshes).Packet;
            Assert.Equal(end.Value, copy.Frame);
            for (int age = 0; age < 4; age++)
                Assert.Equal((ushort)((copy.Frame - age) & 255), (ushort)(copy.Value >> (16 * age)));
        }

        // The oldest outstanding interleaves are F871, F873 and F875.
        for (; f <= 870; f++) { sender.Sample(f, (ushort)(f & 255)); Ack(f); }
        SampleThrough(881, 400);
        SampleThrough(882, 499);
        Flush(500, 871);
        Flush(501, 873);
        Flush(502, 875);
        Flush(600, 877, 888);
        Flush(601, 879, 890);
        Flush(616, 881, 891);
        Flush(635, 883, 893);
        Flush(649, 885, 894);
        Flush(666, 887, 895);
        Ack(877);
        Flush(683, 889, 896);
        Flush(699, 891, 897);
        Flush(716, 893, 898);
        Flush(733, 895, 899);
        Flush(750, 881, 900);
        Flush(766, 897, 901);
        Flush(783, null, 902);
        Flush(799, 899, 903);
        Flush(815, null, 904);
        Flush(833, 901, 905);
        Flush(849, null);

        // All six early covers lost. The next interleave is no longer due.
        // A stale ACK cannot move the retry behind the first possible gap.
        // Once F886 itself is ACKed, keep the regular newest-first order.
        Ack(ack);
        Flush(866, expected);
        Flush(890, null);
        Flush(891, expected == 889 ? 905 : 901);
        Flush(916, expected == 889 ? 901 : 897);
        Flush(1016, expected == 889 ? 897 : 893);
        Assert.Equal(ack == 877 ? 4 : 0, sender.Link.RepairsSent);
    }

    [Fact]
    public void StoppedSweepRespectsBothNegotiatedWindowsAndTheUnacknowledgedRing()
    {
        foreach (int window in new[] { 1, 4, 6, 8, 13, 24 })
        foreach (int delay in new[] { 0, 1, 2, 4, 8 })
        {
            var sender = new Endpoint(delay: delay, window: window);
            const int gap = 287;
            int span = 2 * (window + delay);
            int last = gap + span - 1;
            for (int frame = delay; frame <= last; frame++)
            {
                sender.Sample(frame, (ushort)(frame & 255), frame * 17L);
                if (frame < gap) sender.Receive(Control, new DuelPacket(DuelOp.Hash, 1, frame));
                sender.Link.Repair(frame * 17L, 300);
            }

            void Check(int ms, int end)
            {
                sender.Sent.Clear();
                sender.Link.Repair(last * 17L + ms, 300);
                var copy = Assert.Single(sender.Sent, item => item.Channel == Inputs).Packet;
                Assert.Equal(end, copy.Frame);
                for (int age = 0; age < 4; age++)
                    Assert.Equal((ushort)((end - age) & 255), (ushort)(copy.Value >> (age * 16)));
            }

            // The first eligible turn must not move the sweep or imply an ACK.
            Check(100, span > 8 ? gap + 3 : last);
            Check(125, span > 8 || span <= 4 ? last : last - 4);
            Check(1200, span > 8 ? last - 4 : last);
            for (int i = 1; i <= 8; i++)
            {
                sender.Sent.Clear();
                sender.Link.Repair(last * 17L + 1200 + i, 300);
                Assert.DoesNotContain(sender.Sent, item => item.Channel == Inputs);
                Assert.InRange(sender.Sent.Count, 0, 8);
            }
            Assert.Equal(span, sender.Link.RepairsSent);
        }
    }


    [Fact]
    public void StoppedSweepCanBorrowALaterTurnAfterTheOldestCooldown()
    {
        var sender = new Endpoint(delay: 1);
        for (int f = 1; f <= 18; f++)
        {
            sender.Sample(f, (ulong)f, f * 17);
            sender.Link.Repair(f * 17, 300);
        }

        // F17 already covered F1. After another 17+25 ms the retry is
        // still rate-limited. At 17+50 ms it can displace the second turn.
        sender.Sent.Clear();
        for (int i = 1; i <= 6; i++) sender.Link.Repair(18 * 17 + i * 25, 300);
        Assert.Equal(new[] { 18, 4, 14, 10, 6, 2 }, sender.Sent.Select(p => p.Packet.Frame));
        Assert.Equal(0, sender.Link.RepairsSent);
    }

    [Fact]
    public void PausedSweepIsBoundedAndReliableHandoffDoesNotStopCopies()
    {
        var link = new Endpoint(delay: 2);
        for (int f = 2; f <= 11; f++)
        {
            link.Sample(f, (ulong)f, f * 16);
            link.Link.Repair(f * 16, 120);
        }
        link.Sent.Clear();
        link.Link.Repair(177, 120);
        Assert.Empty(link.Sent);
        foreach (long time in new long[] { 400, 401, 425, 426, 450 })
            link.Link.Repair(time, 0);
        Assert.Equal(new[] { 11, 7, 3 }, link.Sent.Where(p => p.Channel == Inputs).Select(p => p.Packet.Frame));
        Assert.Equal(10, link.Link.RepairsSent);
        link.Receive(Control, new DuelPacket(DuelOp.Hash, 1, 11));
        link.Sent.Clear();
        link.Link.Repair(500, 0);
        Assert.Empty(link.Sent);
        link.Link.Send(new DuelPacket(DuelOp.Seal, 1, Digest: Digest), 501);
        link.Link.Repair(1000, 0);
        Assert.Single(link.Sent);
    }

    [Fact]
    public void RepairAgeMeasuresTimeUntilSubmissionToReliableChannel()
    {
        var endpoint = new Endpoint();
        endpoint.Sample(0, 1, 100);
        endpoint.Sample(1, 2, 120);
        endpoint.Sample(2, 3, 150);
        endpoint.Link.Repair(230, 0); // ages 130, 110, 80
        endpoint.Link.Repair(260, 0); // last is now 110
        endpoint.Link.Repair(970, 0);
        Assert.Equal(3, endpoint.Link.RepairsSent);
        var d = endpoint.Link.Delivery;
        Assert.Equal(3, d.MaxPendingRepairs);
        Assert.Equal(2, d.MaxRepairBurst);
        Assert.Equal(130L, d.RepairAgeMaxMs);
        Assert.Equal(350d / 3, d.RepairAgeMeanMs);
    }

    [Fact]
    public void OldCopiesCannotEvictCurrentStampsAndNewRoundsReuseFrameZero()
    {
        var endpoint = new Endpoint();
        int ring = RollbackSession.History + RollbackSession.MaxLead + 1;
        for (int frame = 0; frame <= ring; frame++)
        {
            endpoint.Sample(frame, 0);
            endpoint.Receive(Inputs, endpoint.Sent[^1].Packet);
            endpoint.Receive(Control, new(DuelOp.Hash, 1, frame));
        }
        endpoint.Receive(Inputs, endpoint.Sent[0].Packet);
        endpoint.Receive(Inputs, endpoint.Sent[^1].Packet);
        var d = endpoint.Link.Delivery;
        Assert.Equal(ring + 1, d.FreshInputs);
        Assert.Equal(1, d.ExpiredInputs);
        Assert.Equal(1, d.DuplicateBundles);
        Assert.Equal(0, d.OutOfOrderBundles);

        endpoint.Link.Send(new(DuelOp.Seal, 1, Digest: Digest), 50);
        endpoint.Link.Send(Open(2), 100);
        endpoint.Receive(Inputs, endpoint.Sent[0].Packet); // old round
        endpoint.Receive(Inputs, new(DuelOp.InputBundle, 2, 0));
        Assert.Equal(ring + 1, d.FreshInputs); // not published until the agreed Open
        endpoint.Receive(Control, Open(2));
        Assert.Equal(ring + 2, d.FreshInputs);
        Assert.Equal(1, endpoint.Link.StaleBundles);
        Assert.Equal(1, d.DuplicateBundles);
        Assert.Equal(0, d.OutOfOrderBundles);
    }

    [Fact]
    public void OrderedModeDoesNotCountOrdinaryInputAsAnApplicationRepair()
    {
        var endpoint = new Endpoint(DuelTransport.Reliable, delay: 4);
        for (int frame = 4; frame <= 8; frame++) endpoint.Sample(frame, 0);
        endpoint.Receive(Control, endpoint.Sent[0].Packet);
        var d = endpoint.Link.Delivery;
        Assert.Equal(1, d.FreshInputs);
        Assert.Equal(1, d.MaxLateFrames);
        Assert.Equal(0, d.RepairFirst);
        Assert.Equal(0, d.MaxPendingRepairs);
        Assert.Equal(0d, d.RepairAgeMeanMs);
    }

    [Fact]
    public void BundleChecksEveryMaskAndNeutralPaddingBeforeDelivery()
    {
        var endpoint = new Endpoint(delay: 2);
        for (int age = 0; age < DuelPacket.BundleSize; age++)
        {
            var illegal = new DuelPacket(DuelOp.InputBundle, 1, 7, 0x200UL << (age * 16));
            Assert.Throws<InvalidDataException>(() => endpoint.Receive(Inputs, illegal));
        }
        foreach (var message in new DuelPacket[]
        {
            new(DuelOp.InputBundle, 1, 1),
            new(DuelOp.InputBundle, 1, 2, 0x10001),
            new(DuelOp.InputBundle, 1, 0, 0x10000),
            new(DuelOp.InputBundle, 1, RollbackSession.MaxLead + 1),
            new(DuelOp.InputBundle, 2, 2)
        }) Assert.Throws<InvalidDataException>(() => endpoint.Receive(Inputs, message));
        Assert.Empty(endpoint.Delivered);
    }

    [Fact]
    public void MissingTailWithoutLaterSamplesGetsOneReliableRepairPerUnacknowledgedFrame()
    {
        var endpoint = new Endpoint();
        for (int f = 0; f < 20; f++) endpoint.Sample(f, (ulong)f, 100);
        endpoint.Receive(Control, new(DuelOp.Hash, 1, 16, 123));
        endpoint.Link.Repair(299, 80); // threshold = 200 ms
        Assert.Equal(0, endpoint.Link.RepairsSent);
        endpoint.Link.Repair(300, 80);
        endpoint.Link.Repair(1000, 80);
        Assert.Equal(3, endpoint.Link.RepairsSent);
        var repairs = endpoint.Sent.Where(item => item.Channel == Control).ToArray();
        Assert.Equal(new[] { 17, 18, 19 }, repairs.Select(p => p.Packet.Frame));
        foreach (var (channel, packet) in repairs)
        {
            Assert.Equal(new DuelPacket(DuelOp.Input, 1, packet.Frame, (ulong)packet.Frame), packet);
            endpoint.Receive(channel, packet);
        }
        Assert.Equal(3, endpoint.Link.RepairsReceived);
    }

    [Fact]
    public void IntentionalDelayDoesNotForceReliableResendAtZeroRtt()
    {
        var endpoint = new Endpoint(delay: 8);
        endpoint.Sample(8, 2);
        endpoint.Link.Repair(134, 0);
        Assert.DoesNotContain(endpoint.Sent, p => p.Channel == Control);
        endpoint.Receive(Control, new(DuelOp.Hash, 1, 8));
        endpoint.Link.Repair(500, 0);
        Assert.Equal(0, endpoint.Link.RepairsSent);
    }

    [Fact]
    public void ExcessiveGapCannotOverwritePendingSamplesAndRepairBudgetIsBounded()
    {
        var endpoint = new Endpoint(delay: 8);
        int end = 8 + RollbackSession.History + RollbackSession.MaxInputDelay;
        for (int i = 8; i < end; i++) endpoint.Sample(i, (ulong)i);
        Assert.Throws<InvalidOperationException>(() => endpoint.Sample(end, 4));
        endpoint.Link.Repair(1000, 0);
        Assert.Equal(8, endpoint.Link.RepairsSent);
        endpoint.Sample(end, 4);
        Assert.Single(endpoint.Sent, packet => packet.Packet.Op == DuelOp.Input
            && packet.Packet.Frame == 8 && packet.Packet.Value == 8);
    }

    [Fact]
    public void LateBundlesCannotEnterNextRoundAndEarlyOnesWaitForOpen()
    {
        var endpoint = new Endpoint(opened: false);
        DuelPacket first = new(DuelOp.InputBundle, 1, 0, 1);
        endpoint.Receive(Inputs, first);
        endpoint.Receive(Inputs, first);
        Assert.Empty(endpoint.Delivered);
        Assert.Throws<InvalidDataException>(() => endpoint.Receive(Inputs, first with { Value = 2 }));
        endpoint.Receive(Control, Open());
        Assert.Equal(new[] { DuelOp.Open, DuelOp.Input }, endpoint.Delivered.Select(p => p.Op));
        endpoint.Sample(0, 7);
        endpoint.Link.Send(new(DuelOp.Seal, 1, Digest: Digest), 50);
        endpoint.Receive(Inputs, first);
        endpoint.Link.Repair(3000, 0);
        Assert.Equal(0, endpoint.Link.RepairsSent);
        for (int round = 2; round <= DuelPacket.MaxRound; round++)
        {
            endpoint.Link.Send(Open(round), round * 100L);
            endpoint.Receive(Inputs, first);
            endpoint.Receive(Inputs, first with { Round = round, Value = (ulong)round });
            endpoint.Receive(Control, Open(round));
            Assert.Equal(new DuelPacket(DuelOp.Input, round, 0, (ulong)round), endpoint.Delivered[^1]);
            endpoint.Link.Send(new(DuelOp.Seal, round, Digest: Digest), round * 100L + 50);
        }
        Assert.Equal(DuelPacket.MaxRound, endpoint.Link.StaleBundles);
        Assert.Equal(DuelPacket.MaxRound + 1, endpoint.Link.BufferedBundles);
        Assert.Throws<InvalidOperationException>(() => endpoint.Link.Send(Open(1), 0));
        Assert.Throws<InvalidOperationException>(() => endpoint.Link.Send(Open(251), 0));
    }

    [Fact]
    public void OrderedHeadOfLineWaitAndSplitRecoveryUseTheSameFaultSchedule()
    {
        var reliable = Run(DuelTransport.Reliable);
        var split = Run(DuelTransport.Redundant);
        Assert.True(reliable.Stalls > split.Stalls);
        Assert.True(split.Repairs > 0);
        Assert.Equal(0, reliable.Repairs);
    }

    private static BattleSimulation Terry([CallerFilePath] string source = "")
    {
        string path = Path.Combine(Path.GetDirectoryName(source)!,
            "../../data/characters/terry98-mvp-d-default/default.fighter.json");
        var terry = FighterDataLoader.Load(File.ReadAllText(path), path);
        return new BattleSimulation(new FightRoster(terry, terry, usePlayerRecoveryRules: true),
            StageDefinition.CreatePlayerArena(-365, 365, 60, scroll: true), playRoundEndOutro: true);
    }

    private static BattleState Initial() => new(0, [
        FighterState.Create(0, 1000, -70, Facing.Right) with
        { DamageScript = DamageScriptState.FromSeed(DamageScriptState.DefaultSeed, 0) },
        FighterState.Create(1, 1000, 70, Facing.Left) with
        { DamageScript = DamageScriptState.FromSeed(DamageScriptState.DefaultSeed, 1) }
    ], BattleState.CurrentStateVersion, roundTimerRemainingFrames: 99 * BattleCoreInfo.LogicFrameRate);

    // Controlled application-message model, separate from ENet measurements. A reliable loss
    // delays the whole channel until retry. Unsequenced loss discards the datagram outright.
    private (int Stalls, int Repairs) Run(DuelTransport mode)
    {
        const int frames = 240;
        var pending = new PriorityQueue<(int To, int Channel, DuelPacket Packet), (int Due, int Order)>();
        int tick = 0, sequence = 0, stalls = 0, reordered = 0;
        int[] previousDue = [0, 0], newest = [-1, -1];
        long Now() => tick * 1000L / 60;

        void Queue(int seat, int channel, DuelPacket packet)
        {
            if (packet.Op is DuelOp.Hello or DuelOp.Open) return;
            var parsed = DuelPacket.Decode(packet.Encode());
            int f = packet.Frame;
            int due = tick + 1 + (f * 17 + seat * 3) % 6;
            if (packet.Op is DuelOp.Input or DuelOp.InputBundle &&
                (mode == DuelTransport.Reliable || channel == Inputs) &&
                (f is 3 or >= 38 and <= 46 or 239 || f % 29 == 16))
            {
                if (channel == Inputs) return;
                due += 18;
            }
            if (channel == Control)
            {
                if (packet.Op == DuelOp.Hash && f % 70 == 15) due += 10;
                due = previousDue[seat] = Math.Max(previousDue[seat], due);
            }
            pending.Enqueue((1 - seat, channel, parsed), (due, sequence++));
            if (channel == Inputs && f % 31 == 12)
                pending.Enqueue((1 - seat, channel, parsed), (due + 6, sequence++));
        }

        var sessions = new RollbackSession[2];
        var channels = new DuelChannels[2];
        for (int i = 0; i < 2; i++)
        {
            int seat = i;
            channels[i] = new DuelChannels(mode, (channel, packet) => Queue(seat, channel, packet));
            channels[i].Send(Hello(mode), Now());
            channels[i].Send(Open(), Now());
            channels[i].Receive(Control, Open(), _ => true);
            var offline = Terry();
            var state = Initial();
            sessions[i] = new RollbackSession(Terry(), Initial(),
                i, inputDelay: 0, requirePeerHashes: true);
            sessions[i].Confirmed += c =>
            {
                var expected = new FrameInput(c.Frame, TerryDemo.Input(c.Frame, 0), TerryDemo.Input(c.Frame, 1));
                Assert.Equal(expected, c.Input);
                state = offline.Step(state, expected).State;
                Assert.Equal(RollbackCheckpoint.ComputeHash(state), c.Hash);
                if (c.Frame == 196) Assert.NotNull(state.ThrowLock);
                channels[seat].Send(new(DuelOp.Hash, 1, c.Frame, c.Hash), Now());
            };
        }

        for (; tick < 3000 && sessions.Any(s => s.VerifiedFrame < frames - 1); tick++)
        {
            while (pending.TryPeek(out var item, out var due) && due.Due <= tick)
            {
                pending.Dequeue();
                int to = item.To;
                if (item.Packet.Op == DuelOp.InputBundle)
                {
                    if (item.Packet.Frame < newest[to]) reordered++;
                    newest[to] = Math.Max(newest[to], item.Packet.Frame);
                }
                bool ok = channels[to].Receive(item.Channel, item.Packet, p => p.Op == DuelOp.Hash
                    ? sessions[to].ReceiveHash(p.Frame, p.Value)
                    : sessions[to].ReceiveInput(p.Frame, (InputBits)p.Value));
                Assert.True(ok, sessions[to].Error);
            }
            for (int seat = 0; seat < 2; seat++)
            {
                var session = sessions[seat];
                int f = session.NextFrame;
                if (f < frames)
                {
                    InputBits bits = TerryDemo.Input(f, seat);
                    if (session.TryAdvance(bits))
                        channels[seat].Send(new(DuelOp.Input, 1, f, (ushort)bits), Now());
                    else stalls++;
                }
                channels[seat].Repair(Now(), 70);
            }
        }
        Assert.All(sessions, s => Assert.Equal(frames - 1, s.VerifiedFrame));
        if (mode == DuelTransport.Redundant) Assert.True(reordered > 0);
        int repairs = channels.Sum(c => c.RepairsSent);
        output.WriteLine($"{mode} ticks={tick} waitingSeatTicks={stalls} repairs={repairs} reordered={reordered}");
        return (stalls, repairs);
    }
}
