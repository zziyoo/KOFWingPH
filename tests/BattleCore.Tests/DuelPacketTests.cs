using System.Buffers.Binary;
using NewKOF.BattleCore.Netplay;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class DuelPacketTests
{
    private static readonly byte[] Digest = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();

    private static IEnumerable<DuelPacket> Examples()
    {
        yield return DuelPacket.Hello(0, 2, 1, 8, 24);
        yield return new(DuelOp.Manifest, Digest: Digest);
        yield return new(DuelOp.Ready);
        yield return new(DuelOp.Open, 1, Digest: Digest);
        yield return new(DuelOp.Input, 5, 0x030201, 0x1FF);
        yield return new(DuelOp.Hash, 5, 1_000_000, 0xFEDCBA9876543210);
        yield return new(DuelOp.Seal, 5, Digest: Digest);
        yield return new(DuelOp.Leave);
        yield return new(DuelOp.InputBundle, 250, 0x030201, 0x0100_0080_0040_0008);
        yield return new(DuelOp.HashRequest, 4, 2);
        yield return new(DuelOp.HashCopy, 4, 2, 0x0123456789ABCDEF);
    }

    [Fact]
    public void WireThreeUsesExactLittleEndianVectorsAndCopiesDigests()
    {
        string hex = Convert.ToHexString(Digest);
        string[] expected =
        [
            "4E4B0301002210D2BE0002010818171E0200", "4E4B030200" + hex,
            "4E4B030300", "4E4B030401" + hex, "4E4B03050501020300FF01",
            "4E4B03060540420F001032547698BADCFE", "4E4B030705" + hex, "4E4B030800",
            "4E4B0309FA010203000800400080000001", "4E4B030A0402000000", "4E4B030B0402000000EFCDAB8967452301"
        ];
        Assert.Equal(Enum.GetValues<DuelOp>(), Examples().Select(p => p.Op));
        foreach (var packet in Examples())
        {
            byte[] encoded = packet.Encode();
            Assert.Equal(expected[(byte)packet.Op - 1], Convert.ToHexString(encoded));
            DuelPacket decoded = DuelPacket.Decode(encoded);
            Array.Clear(encoded);
            Assert.Equal(packet with { Digest = null }, decoded with { Digest = null });
            Assert.Equal(packet.Digest, decoded.Digest);
        }
    }

    [Fact]
    public void EveryMessageRequiresExactlyItsOwnLengthAndRoundDomain()
    {
        foreach (var packet in Examples())
        {
            byte[] encoded = packet.Encode();
            for (int n = 0; n < encoded.Length; n++)
                Reject(encoded[..n]);
            Reject([.. encoded, 0]);
            Reject([.. encoded, .. new byte[1024]]);

            foreach (byte round in new byte[] { 0, 1, 2, 3, 4, 5, 6, 249, 250, 251, 255 })
            {
                encoded[4] = round;
                bool valid = packet.Round == 0 ? round == 0 : round is >= 1 and <= DuelPacket.MaxRound;
                if (valid) Assert.Equal(round, DuelPacket.Decode(encoded).Round);
                else Reject(encoded);
            }
        }
    }

    [Fact]
    public void RejectsBadMagicUnknownTypesAndEveryIncompatibleVersionField()
    {
        Reject(Convert.FromHexString("4E4B0201002210D2BE0002010818171D0100")); // L6
        Reject(Convert.FromHexString("4E4B0201002210D2BE0002010818171E0200")); // L7
        byte[] hello = DuelPacket.Hello(0, 0, 0, 0, 1).Encode();
        // Magic, wire, all four game build bytes, Core, BattleState and checkpoint.
        foreach (int offset in new[] { 0, 1, 2, 5, 6, 7, 8, 14, 15, 16 })
        {
            hello[offset] ^= 1;
            Reject(hello);
            hello[offset] ^= 1;
        }
        byte[] ready = new DuelPacket(DuelOp.Ready).Encode();
        for (int op = 0; op <= byte.MaxValue; op++)
        {
            if (Enum.IsDefined((DuelOp)op)) continue;
            ready[3] = (byte)op;
            Reject(ready);
        }
    }

    [Fact]
    public void HelloLimitsSelectionsAndOnlyHostMayNameAnArena()
    {
        for (int seat = 0; seat < 2; seat++)
        for (int form = 0; form < 3; form++)
        for (int arena = 0; arena < 2; arena++)
        {
            var hello = DuelPacket.Hello(seat, form, arena, 0, 1);
            var decoded = DuelPacket.Decode(hello.Encode());
            Assert.Equal((seat, form, seat == 0 ? arena : 255, 0, 1),
                (decoded.Seat, decoded.Form, decoded.Arena, decoded.Delay, decoded.Window));
        }

        foreach (var (seat, offset, value) in new[]
        {
            (0, 9, 2), (0, 9, 255), (0, 10, 3), (1, 10, 255),
            (0, 11, 2), (0, 11, 255), (1, 11, 0), (1, 11, 1), (1, 11, 254),
            (0, 12, 9), (1, 12, 255), (0, 13, 0), (1, 13, 25), (0, 13, 255)
        })
        {
            byte[] invalid = DuelPacket.Hello(seat, 0, 0, 0, 1).Encode();
            invalid[offset] = (byte)value;
            Reject(invalid);
        }
    }

    [Theory]
    [InlineData(DuelOp.Input)]
    [InlineData(DuelOp.Hash)]
    [InlineData(DuelOp.HashRequest)]
    [InlineData(DuelOp.HashCopy)]
    [InlineData(DuelOp.InputBundle)]
    public void FrameBoundsDoNotWrap(DuelOp op)
    {
        byte[] packet = new DuelPacket(op, 1).Encode();
        foreach (int frame in new[] { int.MinValue, -1, 0, RollbackSession.MaxFrame,
                     RollbackSession.MaxFrame + 1, int.MaxValue })
        {
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(5), frame);
            if (frame is >= 0 and <= RollbackSession.MaxFrame)
                Assert.Equal(frame, DuelPacket.Decode(packet).Frame);
            else Reject(packet);
        }
    }

    [Fact]
    public void PreservesPhysicalCombinationsForCoreDirectionResolutionAndRejectsReservedBits()
    {
        byte[] packet = new DuelPacket(DuelOp.Input, 1).Encode();
        for (ushort mask = 0; mask <= 0x1FF; mask++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(9), mask);
            Assert.Equal((ulong)mask, DuelPacket.Decode(packet).Value);
        }
        for (int bit = 9; bit < 16; bit++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(9), (ushort)(1 << bit | 0x1FF));
            Reject(packet);
        }
        Assert.Equal(ulong.MaxValue, DuelPacket.Decode(new DuelPacket(DuelOp.Hash, 1,
            Value: ulong.MaxValue).Encode()).Value);
    }

    [Fact]
    public void InvalidLocalHelloAndNonSha256PayloadsAreRejectedBeforeSend()
    {
        foreach (var (seat, form, arena, delay, window) in new[]
        {
            (-1,0,0,0,1), (2,0,0,0,1), (0,-1,0,0,1), (0,3,0,0,1), (0,0,-1,0,1),
            (0,0,2,0,1), (0,0,0,-1,1), (0,0,0,9,1), (0,0,0,0,0), (0,0,0,0,25)
        })
            Assert.Throws<ArgumentOutOfRangeException>(() => DuelPacket.Hello(seat, form, arena, delay, window));
        foreach (var packet in Examples().Where(p => p.Digest is not null))
        foreach (var digest in new byte[]?[] { null, [], new byte[31], new byte[33] })
            Assert.Throws<ArgumentException>(() => (packet with { Digest = digest }).Encode());
    }

    private static void Reject(byte[] packet) =>
        Assert.Throws<InvalidDataException>(() => DuelPacket.Decode(packet));
}
