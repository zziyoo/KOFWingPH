using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Netplay.DuelChannels;

namespace NewKOF.BattleCore.Tests;

// Simulated clock, real D2/W8 sessions, confirmation callbacks and encoded packets.
// Timer expiry gives exact terminal indices without changing game or character data.
public sealed class DuelTerminalTests
{
    private sealed class Peer
    {
        public readonly RollbackSession Session;
        public readonly DuelChannels Link;
        public readonly List<DuelPacket> Hashes = [], Requests = [], Copies = [];
        public int Ends;
        private static DuelPacket Open(int round) => new(DuelOp.Open, round, Digest: new byte[32]);

        public Peer(int seat, int length)
        {
            var start = new BattleState(0, BattleState.CreateDefault().Fighters,
                BattleState.CurrentStateVersion, roundTimerRemainingFrames: length);
            Session = new RollbackSession(new BattleSimulation(), start, seat, 2, 8, requirePeerHashes: true);
            Link = new DuelChannels(DuelTransport.Redundant, (channel, msg) =>
            {
                if (msg.Op is DuelOp.HashCopy or DuelOp.HashRequest)
                {
                    Assert.Equal(Inputs, channel);
                    (msg.Op == DuelOp.HashCopy ? Copies : Requests).Add(DuelPacket.Decode(msg.Encode()));
                }
                if (msg.Op == DuelOp.Hash)
                {
                    Assert.Equal(Control, channel);
                    Hashes.Add(DuelPacket.Decode(msg.Encode()));
                }
            });
            Link.Send(DuelPacket.Hello(seat, 0, 0, 2, 8, DuelTransport.Redundant), 0);
            Link.OpenRound(Open(1), Session);
            Assert.True(Link.Receive(Control, Open(1), _ => true));
            Session.Confirmed += c =>
            {
                Assert.Equal(Hashes.Count, c.Frame);
                Link.Send(new(DuelOp.Hash, 1, c.Frame, c.Hash), 0);
                Ends += c.Step.Events.Count(e => e.Type == BattleEventType.RoundEnded);
            };
        }

        public void Advance(int count, bool predictLast = false)
        {
            for (int i = 0; i < count; i++)
            {
                int f = Session.NextFrame;
                if (f >= 2 && (!predictLast || i < count - 1)) Assert.True(Session.ReceiveInput(f, 0));
                Assert.True(Session.TryAdvance(0), Session.Error);
                Link.Send(new(DuelOp.Input, 1, f + 2), 0);
            }
        }

        public bool Receive(DuelPacket msg) =>
            Link.Receive(msg.Op == DuelOp.Hash ? Control : Inputs, msg,
                p => p.Op == DuelOp.Hash && Session.ReceiveHash(p.Frame, p.Value));

        public void Poll(long ms) => Link.Repair(ms, 30);
        public void DeliverOriginals(Peer other)
        {
            foreach (var h in other.Hashes.Skip(Link.ReliableHashFrame + 1)) Assert.True(Receive(h));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LastOriginalNotGeneratedAtFirstRequest(int seat)
    {
        var a = new Peer(seat, 16);
        var b = new Peer(1-seat, 16);
        a.Advance(16);
        b.Advance(15);
        a.Poll(0);
        Assert.True(b.Receive(Assert.Single(a.Requests)));
        b.Poll(0);
        Assert.Equal(15, b.Copies.Count);
        foreach (var c in b.Copies.AsEnumerable().Reverse())
        {
            Assert.True(a.Receive(c));
            Assert.True(a.Receive(c));
        }
        Assert.Equal(14, a.Session.VerifiedFrame);
        Assert.Equal(-1, a.Link.ReliableHashFrame);
        for (int ms = 1; ms < 100; ms++) a.Poll(ms);
        Assert.Single(a.Requests);
        a.Poll(100);
        Assert.Equal(new[] { 0, 15 }, a.Requests.Select(q => q.Frame));
        // Still not generated: no value is invented, no future response is queued.
        Assert.True(b.Receive(a.Requests.Last()));
        b.Poll(100);
        Assert.Equal(15, b.Copies.Count);
        b.Advance(1);
        b.Poll(199);
        a.Poll(199);
        Assert.Equal(15, b.Copies.Count);
        Assert.Equal(2, a.Requests.Count);
        a.Poll(200);
        Assert.Equal(3, a.Requests.Count);
        for (int n = 0; n < 20; n++)
        {
            Assert.True(b.Receive(a.Requests.Last()));
            b.Poll(200);
        }
        Assert.Equal(16, b.Copies.Count);
        var last = b.Copies.Last();
        Assert.Equal(b.Hashes.Last() with { Op = DuelOp.HashCopy }, last);
        Assert.True(a.Receive(last));
        Assert.True(a.Receive(last));
        Assert.Equal(15, a.Session.VerifiedFrame);
        Assert.Equal(-1, a.Link.ReliableHashFrame);
        a.Poll(4999);
        Assert.Equal(3, a.Requests.Count);
        a.DeliverOriginals(b);
        Assert.Equal(15, a.Link.ReliableHashFrame);
        Assert.Equal(16, a.Hashes.Count);
        Assert.Equal(1, a.Ends);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(15)]
    public void OnlyConfirmedTailAfterGraceAndOnlyThreeAttempts(int length)
    {
        var p = new Peer(0, length);
        p.Advance(length);
        Assert.True(p.Session.ConfirmedState.Round.IsFinished);
        p.Poll(0);
        p.Poll(99);
        Assert.Empty(p.Requests);
        for (int ms = 100; ms <= 1000; ms++) p.Poll(ms);
        Assert.Equal(new[] { 0, 0, 0 }, p.Requests.Select(q => q.Frame));
        Assert.Throws<InvalidDataException>(() => p.Receive(new(DuelOp.HashCopy, 1, length, 0)));
        Assert.Equal(-1, p.Session.VerifiedFrame);
        p.DeliverOriginals(p);
        Assert.Equal(length-1, p.Session.VerifiedFrame);
        Assert.Equal(1, p.Ends);
    }

    [Fact]
    public void TerminalSlotCannotReplaceAnUnmatchedReceiptAt128()
    {
        var p = new Peer(0, 129);
        for (int batch = 0; batch < 8; batch++)
        {
            p.Advance(16);
            p.Poll(batch * 100);
            foreach (var h in p.Hashes.Skip(batch * 16))
                Assert.True(p.Receive(h with { Op = DuelOp.HashCopy }));
        }
        Assert.Equal(127, p.Session.VerifiedFrame);
        Assert.Equal(-1, p.Link.ReliableHashFrame);
        p.Advance(1);
        p.Poll(900);
        p.Poll(1100);
        Assert.Equal(8, p.Requests.Count);
        var final = p.Hashes.Last() with { Op = DuelOp.HashCopy };
        Assert.Throws<InvalidDataException>(() => p.Receive(final));
        Assert.True(p.Receive(p.Hashes.First()));
        p.Poll(1200);
        p.Poll(1300);
        Assert.Equal(128, p.Requests[8].Frame);
        Assert.True(p.Receive(final));
        Assert.Equal(0, p.Link.ReliableHashFrame);
        p.DeliverOriginals(p);
        Assert.Equal(128, p.Link.ReliableHashFrame);
        Assert.Equal(128, p.Session.VerifiedFrame);
    }

    [Fact]
    public void QueuedReplyKeepsItsCooldownWhenOriginalsSealTheRoundInTheSamePoll()
    {
        var p = new Peer(1, 5);
        p.Advance(5);
        var req = new DuelPacket(DuelOp.HashRequest, 1, 4);
        Assert.True(p.Receive(req));
        p.Poll(0);
        var reply = Assert.Single(p.Copies);
        Assert.True(p.Receive(req));
        p.DeliverOriginals(p);
        p.Link.Send(new(DuelOp.Seal, 1, Digest: new byte[32]), 99);
        p.Poll(99);
        Assert.Single(p.Copies);
        p.Poll(100);
        Assert.Equal(new[] { reply, reply }, p.Copies);
        Assert.Empty(p.Requests);
        Assert.Equal(1, p.Ends);
    }

    [Fact]
    public void SealedReplyBudgetAndPendingRequestDoNotCrossRounds()
    {
        var p = new Peer(0, 5);
        p.Advance(5);
        p.DeliverOriginals(p);
        p.Link.Send(new(DuelOp.Seal, 1, Digest: new byte[32]), 0);
        var req = new DuelPacket(DuelOp.HashRequest, 1, 4);
        for (int ms = 0; ms < 400; ms++)
        {
            Assert.True(p.Receive(req));
            p.Poll(ms);
            Assert.Equal(Math.Min(3, 1 + ms / 100), p.Copies.Count);
        }
        Assert.True(p.Receive(req));
        var open = new DuelPacket(DuelOp.Open, 2, Digest: new byte[32]);
        p.Link.OpenRound(open, new Peer(0, 5).Session);
        Assert.True(p.Link.Receive(Control, open, _ => true));
        Assert.True(p.Receive(req));
        p.Poll(500);
        Assert.Equal(3, p.Copies.Count);
        Assert.Equal(-1, p.Link.ReliableHashFrame);
        Assert.Equal(-1, p.Link.VerifiedHashFrame);
    }

    [Fact]
    public void NoRequestsForLiveOrSpeculativeEndOrPromptOriginal()
    {
        var p = new Peer(0, 5);
        p.Advance(4);
        p.Poll(0);
        p.Poll(200);
        p.Advance(1, predictLast: true);
        Assert.True(p.Session.CurrentState.Round.IsFinished);
        Assert.False(p.Session.ConfirmedState.Round.IsFinished);
        p.Poll(300);
        p.Poll(600);
        Assert.True(p.Session.ReceiveInput(4, 0));
        p.Poll(700);
        p.DeliverOriginals(p);
        p.Poll(999);
        Assert.Empty(p.Requests);
        Assert.Equal(1, p.Ends);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BadTerminalCopyOrDisagreeingOriginalFailsClosed(bool badOriginal)
    {
        var p = new Peer(1, 5);
        p.Advance(5);
        foreach (var h in p.Hashes.Take(4)) Assert.True(p.Receive(h));
        p.Poll(500);
        p.Poll(600);
        Assert.Equal(4, Assert.Single(p.Requests).Frame);
        var good = p.Hashes.Last();
        var wrong = good with { Value = good.Value ^ 1 };
        if (badOriginal)
        {
            Assert.True(p.Receive(good with { Op = DuelOp.HashCopy }));
            Assert.Throws<InvalidDataException>(() => p.Receive(wrong with { Op = DuelOp.HashCopy }));
            Assert.Throws<InvalidDataException>(() => p.Receive(wrong));
        }
        else
        {
            Assert.False(p.Receive(wrong with { Op = DuelOp.HashCopy }));
            Assert.Contains("Desync at frame 4", p.Session.Error);
            Assert.Equal(3, p.Session.VerifiedFrame);
        }
        Assert.Equal(3, p.Link.ReliableHashFrame);
        Assert.Equal(1, p.Ends);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void OneSidedLossAllowsOnlyReadOnlyTailRepliesUntilBothSeals(int seat)
    {
        var a = new Peer(seat, 18);
        var b = new Peer(1-seat, 18);
        a.Advance(18);
        b.Advance(18);
        b.DeliverOriginals(a);
        foreach (var h in b.Hashes.Take(17)) Assert.True(a.Receive(h));
        a.Poll(0);
        a.Poll(100);
        var req = Assert.Single(a.Requests);
        Assert.Equal(17, req.Frame);
        var seal = new DuelPacket(DuelOp.Seal, 1, Digest: new byte[32]);
        b.Link.Send(seal, 101);
        Assert.True(b.Receive(req with { Frame = 0 })); // outside the last batch
        b.Poll(105);
        Assert.Empty(b.Copies);
        for (int n = 0; n < 10; n++)
        {
            Assert.True(b.Receive(req));
            b.Poll(110);
        }
        Assert.True(a.Receive(Assert.Single(b.Copies)));
        Assert.Equal(17, a.Session.VerifiedFrame);
        Assert.Equal(16, a.Link.ReliableHashFrame);
        Assert.Empty(b.Requests);
        a.DeliverOriginals(b);
        Assert.True(b.Link.Receive(Control, seal, _ => true));
        Assert.True(b.Receive(req));
        b.Poll(999);
        Assert.Single(b.Copies);
        Assert.Equal(18, b.Hashes.Count);
        Assert.Equal(1, b.Ends);
    }
}
