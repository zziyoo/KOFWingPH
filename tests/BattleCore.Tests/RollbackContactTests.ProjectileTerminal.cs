using System.Security.Cryptography;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class RollbackContactTests
{
    // Replay the same R1 input pairs as RunRound. Here only the hash channel
    // is impaired. Drive a fresh session per fault, never inject a terminal
    // state or reuse the previous attempt's verification receipts.
    private sealed class TerminalPeer
    {
        public readonly DuelChannels Link;
        public readonly RollbackSession Session;
        public readonly List<DuelPacket> Hashes = [], Requests = [], Copies = [], Seals = [];
        public int Published;

        public TerminalPeer(int seat, IReadOnlyList<Entry> rows, Func<Action<PresentationFrame>, MatchSession> create)
        {
            var match = create(frame => Assert.Equal(Published++, frame.LogicFrame));
            match.StartMatch();
            Session = match.CurrentRound!.StartRollback(seat, Delay, Window);
            Link = new DuelChannels(DuelTransport.Redundant, (channel, packet) =>
            {
                if (packet.Op is DuelOp.Input or DuelOp.InputBundle or DuelOp.Hello or DuelOp.Open) return;
                Assert.Equal(packet.Op is DuelOp.Hash or DuelOp.Seal ? DuelChannels.Control : DuelChannels.Inputs, channel);
                var list = packet.Op switch
                {
                    DuelOp.Hash => Hashes,
                    DuelOp.HashRequest => Requests,
                    DuelOp.HashCopy => Copies,
                    DuelOp.Seal => Seals,
                    _ => throw new InvalidDataException()
                };
                list.Add(DuelPacket.Decode(packet.Encode()));
            });
            Link.Send(DuelPacket.Hello(seat, 0, 0, Delay, Window, DuelTransport.Redundant), 0);
            var open = new DuelPacket(DuelOp.Open, 1, Digest: new byte[32]);
            Link.OpenRound(open, Session);
            Assert.True(Link.Receive(DuelChannels.Control, open, _ => true));
            Session.Confirmed += c =>
            {
                var row = rows[c.Frame];
                Assert.Equal(Hashes.Count, c.Frame);
                Assert.Equal(row.Hash, c.Hash);
                Assert.Equal(row.Submitted, c.Input);
                Assert.Equal(row.Step.Events, c.Step.Events);
                Assert.Equal(row.Step.ProjectileRemovals, c.Step.ProjectileRemovals);
                Link.Send(new(DuelOp.Hash, 1, c.Frame, c.Hash), 0);
            };
        }

        public void Advance(IReadOnlyList<Entry> rows, int frame)
        {
            int seat = Session.LocalSeat;
            Assert.True(Session.ReceiveInput(frame, rows[frame].Submitted.ForPlayer(1-seat)), Session.Error);
            int sample = frame + Delay;
            var bits = sample < rows.Count ? rows[sample].Submitted.ForPlayer(seat) : InputBits.None;
            Assert.True(Session.TryAdvance(bits), Session.Error);
            Link.Send(new(DuelOp.Input, 1, sample, (ushort)bits), 0);
        }

        public bool Receive(DuelPacket packet) => Link.Receive(
            packet.Op is DuelOp.Hash or DuelOp.Seal ? DuelChannels.Control : DuelChannels.Inputs, packet,
            msg => msg.Op == DuelOp.Seal
                ? Assert.Single(Seals).Digest!.AsSpan().SequenceEqual(msg.Digest)
                : msg.Op == DuelOp.Hash && Session.ReceiveHash(msg.Frame, msg.Value));

        // Mirror the playing-phase gate in FriendRoom.TrySeal. This is a
        // test-local checkpoint digest, not a Godot room manifest.
        public bool TrySeal(long ms)
        {
            if (Seals.Count != 0 || Session.Error != null || !Session.ConfirmedState.Round.IsFinished ||
                Session.ConfirmedFrame != Session.VerifiedFrame || Link.ReliableHashFrame != Session.ConfirmedFrame)
                return false;
            byte[] digest = SHA256.HashData(BattleCheckpoint.Write(Session.ConfirmedState));
            Link.Send(new(DuelOp.Seal, 1, Digest: digest), ms);
            return true;
        }
    }

    private static void CheckProjectileTerminal(IReadOnlyList<Entry> rows,
        Func<Action<PresentationFrame>, MatchSession> create, int seat)
    {
        int last = rows.Count - 1;
        int first = last - 14;
        Assert.True(first > 0 && rows[last].Step.State.Round.IsFinished);
        foreach (var fault in new[] { (DuelOp?)null, DuelOp.HashCopy, DuelOp.Hash })
        {
            var a = new TerminalPeer(seat, rows, create);
            var b = new TerminalPeer(1-seat, rows, create);
            for (int f = 0; f <= last; f++)
            {
                if (f == last)
                {
                    Assert.False(a.Session.ConfirmedState.Round.IsFinished);
                    a.Link.Repair(0, 30);
                    a.Link.Repair(200, 30);
                    Assert.Empty(a.Requests); // the live 14-frame gap is too short
                }
                a.Advance(rows, f);
                b.Advance(rows, f);
                if (f < first) Assert.True(a.Receive(b.Hashes[f]));
                if (f != last || fault == null) Assert.True(b.Receive(a.Hashes[f]));
            }
            // A sealed responder can still answer the missing suffix. In the
            // fault runs withhold the reverse final hash so neither peer seals.
            Assert.Equal(fault == null, b.TrySeal(201));
            a.Link.Repair(201, 30);
            a.Link.Repair(300, 30);
            Assert.Empty(a.Requests);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                int ms = 301 + 100 * attempt;
                a.Link.Repair(ms, 30);
                Assert.Equal(attempt+1, a.Requests.Count);
                var req = a.Requests[^1];
                Assert.Equal(attempt == 0 ? first : last, req.Frame);
                Assert.True(b.Receive(req));
                Assert.True(b.Receive(req));
                b.Link.Repair(ms, 30);
                Assert.Equal(15 + attempt, b.Copies.Count);
                Assert.Equal(b.Hashes[last] with { Op = DuelOp.HashCopy }, b.Copies[^1]);
                if (attempt == 0)
                {
                    // Drop the final copy twice. The other copies arrive in
                    // reverse order and duplicates must not fill a hole.
                    for (int i = 13; i >= 0; i--)
                    {
                        Assert.True(a.Receive(b.Copies[i]));
                        Assert.True(a.Receive(b.Copies[i]));
                        Assert.Equal(i == 0 ? last-1 : first-1, a.Link.VerifiedHashFrame);
                    }
                }
                a.Link.Repair(ms+99, 30);
                Assert.Equal(attempt+1, a.Requests.Count);
            }
            a.Link.Repair(900, 30);
            Assert.Equal(3, a.Requests.Count);
            var copy = b.Copies[^1];
            if (fault == DuelOp.HashCopy)
            {
                Assert.False(a.Receive(copy with { Value = copy.Value ^ 1 }));
                Assert.Contains($"Desync at frame {last}:", a.Session.Error);
                Assert.Equal(last-1, a.Link.VerifiedHashFrame);
            }
            else
            {
                Assert.True(a.Receive(copy));
                Assert.True(a.Receive(copy));
                Assert.Equal(last, a.Link.VerifiedHashFrame);
                Assert.Equal(first-1, a.Link.ReliableHashFrame);
                for (int f = first; f < last; f++)
                {
                    Assert.False(a.TrySeal(901));
                    Assert.True(a.Receive(b.Hashes[f]));
                }
                Assert.False(a.TrySeal(902));
                var original = b.Hashes[last];
                if (fault == DuelOp.Hash)
                {
                    Assert.Throws<InvalidDataException>(() => a.Receive(original with { Value = original.Value ^ 1 }));
                    Assert.Equal(last-1, a.Link.ReliableHashFrame);
                }
                else
                {
                    Assert.True(a.Receive(original));
                    Assert.True(a.TrySeal(903));
                    Assert.True(a.Receive(Assert.Single(b.Seals)));
                    Assert.True(b.Receive(Assert.Single(a.Seals)));
                }
            }
            foreach (var peer in new[] { a, b })
            {
                Assert.False(peer.TrySeal(904));
                Assert.Equal(fault == null ? 1 : 0, peer.Seals.Count);
                Assert.Equal(rows.Count, peer.Published);
                Assert.Equal(rows.Count, peer.Hashes.Count);
                Assert.Equal(rows[last].Hash, RollbackCheckpoint.ComputeHash(peer.Session.ConfirmedState));
            }
        }
    }
}
