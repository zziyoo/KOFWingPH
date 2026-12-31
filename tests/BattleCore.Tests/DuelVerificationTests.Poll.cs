using NewKOF.BattleCore.Netplay;
using NewKOF.Netplay;
using Xunit;
using static NewKOF.BattleCore.Netplay.DuelChannels;

namespace NewKOF.BattleCore.Tests;

public sealed partial class DuelVerificationTests
{
    [Theory]
    [InlineData(114, 65, 68, 9, 2)]   // 179 originals, 68 repairs and nine delayed copies.
    [InlineData(129, 129, 126, 0, 2)] // Full copied ledger drained, then 130 originals.
    [InlineData(129, 129, 128, 0, 0)] // Both guards full: 128 originals and 128 repairs.
    public void MatchedReliableBacklogYieldsWithoutLosingReceipts(int copied, int received, int repairs,
        int lateCopies, int lead)
    {
        var p = new Peer(delay: 2);
        p.Advance(2);
        Assert.True(p.Original(0));
        Assert.True(p.Original(1));
        for (int start = 2; start <= copied; start += 16)
        {
            p.Advance(16);
            for (int f = start; f < start + 16 && f <= copied; f++) Assert.True(p.Copy(f));
        }
        int n = copied + 129;
        p.Advance(n - p.Session.NextFrame);
        Assert.False(p.Session.CanAdvance);
        for (int f = 2; f <= received; f++) Assert.True(p.Original(f));
        Assert.Equal(copied, p.Session.VerifiedFrame);

        // Generate the peer's correct hashes even when two frames ahead of
        // local simulation. Keep the delivery order deterministic.
        var source = new Peer(delay: 2);
        var pending = new Queue<DuelPacket>();
        int end = n + lead;
        for (int f = 0; f < end; f++)
        {
            source.Advance(1);
            Assert.True(source.Original(f));
            if (f <= received) continue;
            pending.Enqueue(new(DuelOp.Hash, 1, f, source.Hashes[f]));
            if (f >= end - repairs) pending.Enqueue(new(DuelOp.Input, 1, f));
        }
        for (int f = copied + 1; f <= copied + lateCopies; f++)
            pending.Enqueue(new(DuelOp.HashCopy, 1, f, source.Hashes[f]));
        Assert.Equal(256, pending.Count);

        var inputs = new List<RemoteSample>();
        bool Deliver(DuelPacket packet)
        {
            if (packet.Op == DuelOp.Hash) return p.Session.ReceiveHash(packet.Frame, packet.Value);
            Assert.Equal(DuelOp.Input, packet.Op);
            inputs.Add(new RemoteSample(packet.Frame, 0));
            return true;
        }
        var counts = new List<int>();
        while (pending.Count > 0)
        {
            var batch = new FriendPollBatch(p.Link, Deliver);
            int before = pending.Count;
            while (batch.Next() && pending.TryDequeue(out var msg))
                Assert.True(batch.Receive(msg.Op == DuelOp.HashCopy ? Inputs : Control, msg));
            Assert.True(p.Session.ReceiveInputs(inputs.ToArray()));
            inputs.Clear();
            counts.Add(before - pending.Count);
            Assert.InRange(counts[^1], 1, 255);
        }
        // The repair immediately following the 64th original belongs to
        // the next poll. In the first case F177-192 add 16 to poll two.
        int[] expected = repairs switch
        {
            68 => [64, 80, 112],
            126 => [123, 128, 5],
            128 => [127, 128, 1],
            _ => throw new ArgumentOutOfRangeException(nameof(repairs))
        };
        Assert.Equal(expected, counts);
        Assert.Equal(end - 1, p.Link.ReliableHashFrame);
        Assert.Equal(n - 1, p.Session.VerifiedFrame);
        Assert.Equal(repairs, p.Link.RepairsReceived);
        p.Advance(lead);
        Assert.Equal(end - 1, p.Session.VerifiedFrame);
        Assert.Equal(source.Hashes, p.Hashes);
    }

    [Theory]
    [InlineData(191, true)]
    [InlineData(191, false)]
    [InlineData(192, true)]
    [InlineData(192, false)]
    public void PollLimitWinsAtExactly256Events(int noise, bool confirmed)
    {
        var p = new Peer();
        if (confirmed) p.Advance(64);
        var batch = new FriendPollBatch(p.Link, h => p.Session.ReceiveHash(h.Frame, h.Value));
        for (int i = 0; i < noise; i++)
        {
            Assert.True(batch.Next());
            Assert.True(batch.Receive(Inputs, new(DuelOp.HashRequest, 1, 0)));
        }
        for (int i = 0; i < 64; i++)
        {
            Assert.True(batch.Next());
            Assert.True(batch.Receive(Control, new(DuelOp.Hash, 1, i, confirmed ? p.Hashes[i] : 0)));
        }
        Assert.Equal(confirmed ? 63 : -1, p.Session.VerifiedFrame);
        if (noise == 191 && confirmed)
        {
            Assert.False(batch.Next());
            return;
        }
        if (noise == 191)
        {
            Assert.True(batch.Next());
            Assert.True(batch.Receive(Inputs, new(DuelOp.HashRequest, 1, 0)));
        }
        Assert.Throws<InvalidDataException>(() => batch.Next());
    }

    [Fact]
    public void RepeatedMatchingCopiesDoNotBuyAnotherSlice()
    {
        var p = new Peer();
        p.Advance(16);
        var batch = new FriendPollBatch(p.Link, h => p.Session.ReceiveHash(h.Frame, h.Value));
        for (int i = 0; i < 256; i++)
        {
            Assert.True(batch.Next());
            Assert.True(batch.Receive(Inputs, new(DuelOp.HashCopy, 1, 0, p.Hashes[0])));
        }
        Assert.Throws<InvalidDataException>(() => batch.Next());
        Assert.Equal(-1, p.Link.ReliableHashFrame);
        Assert.Equal(0, p.Session.VerifiedFrame);
    }

    [Fact]
    public void MismatchAtSliceBoundaryStillFails()
    {
        var p = new Peer();
        p.Advance(64);
        var batch = new FriendPollBatch(p.Link, h => p.Session.ReceiveHash(h.Frame, h.Value));
        for (int i = 0; i < 64; i++)
        {
            Assert.True(batch.Next());
            ulong value = i == 63 ? p.Hashes[i] ^ 1 : p.Hashes[i];
            Assert.Equal(i != 63, batch.Receive(Control, new(DuelOp.Hash, 1, i, value)));
        }
        Assert.Equal(62, p.Session.VerifiedFrame);
        Assert.Contains("Desync", p.Session.Error);
    }
}
