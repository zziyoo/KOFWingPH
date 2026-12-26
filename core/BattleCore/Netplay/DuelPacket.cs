using System.Buffers.Binary;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Netplay;

public enum DuelOp : byte { Hello = 1, Manifest, Ready, Open, Input, Hash, Seal, Leave }

/// <summary>One reliable ENet message. Fixed lengths, little endian, no object deserialization.
/// The host proposes one of two arenas. Each endpoint proposes only its own Terry form.</summary>
public readonly record struct DuelPacket(DuelOp Op, int Round = 0, int Frame = 0, ulong Value = 0,
    byte[]? Digest = null)
{
    public const int GameBuild = 0x28363a10;
    public const byte WireVersion = 1;
    public const int MaxBytes = 37;
    public int Seat => (byte)Value;
    public int Form => (byte)(Value >> 8);
    public int Arena => (byte)(Value >> 16);
    public int Delay => (byte)(Value >> 24);
    public int Window => (byte)(Value >> 32);

    public static DuelPacket Hello(int seat, int form, int arena, int delay, int window)
    {
        if (seat is < 0 or > 1 || form is < 0 or > 2 || arena is < 0 or > 1 ||
            delay is < 0 or > RollbackSession.MaxInputDelay || window is < 1 or > RollbackSession.MaxWindow)
            throw new ArgumentOutOfRangeException(nameof(seat), "Invalid room configuration.");
        ulong fields = (byte)seat | ((ulong)form << 8) | ((ulong)(seat == 0 ? arena : 255) << 16)
            | ((ulong)delay << 24) | ((ulong)window << 32)
            | ((ulong)BattleCoreInfo.CoreVersion << 40) | ((ulong)BattleState.CurrentStateVersion << 48)
            | ((ulong)BattleCheckpoint.ProtocolVersion << 56);
        return new(DuelOp.Hello, Frame: GameBuild, Value: fields);
    }

    private static int Length(DuelOp op) => op switch
    {
        DuelOp.Hello or DuelOp.Hash => 17,
        DuelOp.Input => 11,
        DuelOp.Manifest or DuelOp.Open or DuelOp.Seal => MaxBytes,
        DuelOp.Ready or DuelOp.Leave => 5,
        _ => 0
    };

    public byte[] Encode()
    {
        if (Length(Op) == 0) throw new ArgumentException("Unknown opcode.");
        byte[] packet = new byte[Length(Op)];
        packet[0] = (byte)'N';
        packet[1] = (byte)'K';
        packet[2] = WireVersion;
        packet[3] = (byte)Op;
        packet[4] = checked((byte)Round);
        if (packet.Length == MaxBytes)
        {
            if (Digest?.Length != 32) throw new ArgumentException("Expected SHA-256.");
            Digest.CopyTo(packet, 5);
        }
        else if (packet.Length > 5)
        {
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(5), Frame);
            if (Op == DuelOp.Input)
                BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(9), checked((ushort)Value));
            else
                BinaryPrimitives.WriteUInt64LittleEndian(packet.AsSpan(9), Value);
        }
        return packet;
    }

    public static DuelPacket Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length is < 5 or > MaxBytes || data[0] != 'N' || data[1] != 'K')
            throw new InvalidDataException("Malformed packet.");
        if (data[2] != WireVersion) throw new InvalidDataException("Incompatible wire version.");
        var op = (DuelOp)data[3];
        int round = data[4];
        bool inRound = op is DuelOp.Open or DuelOp.Input or DuelOp.Hash or DuelOp.Seal;
        if (data.Length != Length(op) || (inRound ? round is < 1 or > 5 : round != 0))
            throw new InvalidDataException("Invalid message size, type or round.");
        if (data.Length == 5) return new(op);
        if (data.Length == MaxBytes) return new(op, round, Digest: data[5..].ToArray());
        int frame = BinaryPrimitives.ReadInt32LittleEndian(data[5..]);
        ulong value = op == DuelOp.Input ? BinaryPrimitives.ReadUInt16LittleEndian(data[9..])
            : BinaryPrimitives.ReadUInt64LittleEndian(data[9..]);
        var message = new DuelPacket(op, round, frame, value);
        if (op == DuelOp.Hello)
        {
            if (frame != GameBuild || (byte)(value >> 40) != BattleCoreInfo.CoreVersion ||
                (byte)(value >> 48) != BattleState.CurrentStateVersion ||
                (byte)(value >> 56) != BattleCheckpoint.ProtocolVersion)
                throw new InvalidDataException("Incompatible game, Core or snapshot version.");
            if (message.Seat > 1 || message.Form > 2 || (message.Seat == 0 ? message.Arena > 1 : message.Arena != 255)
                || message.Delay > RollbackSession.MaxInputDelay || message.Window is < 1 or > RollbackSession.MaxWindow)
                throw new InvalidDataException("Invalid seat, selection or prediction settings.");
        }
        else if (frame is < 0 or > RollbackSession.MaxFrame ||
                (op == DuelOp.Input && ((InputBits)value & ~RollbackSession.AllowedInputs) != 0))
            throw new InvalidDataException("Invalid frame or input mask.");
        return message;
    }
}
