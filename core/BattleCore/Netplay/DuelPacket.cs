using System.Buffers.Binary;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Netplay;

public enum DuelTransport : byte { Reliable, Redundant }
public enum DuelOp : byte { Hello = 1, Manifest, Ready, Open, Input, Hash, Seal, Leave, InputBundle, HashRequest, HashCopy }

/// <summary>Fixed lengths, little endian, no object deserialization. Round is a connection-wide
/// counter, even across rematches. Only the host proposes an arena.</summary>
public readonly record struct DuelPacket(DuelOp Op, int Round = 0, int Frame = 0, ulong Value = 0,
    byte[]? Digest = null, DuelTransport Transport = DuelTransport.Reliable)
{
    public const int GameBuild = unchecked((int)0xBED21023);
    public const byte WireVersion = 3;
    public const int MaxBytes = 37;
    public const int MaxRound = 250;
    public const int BundleSize = 4;
    public int Seat => (byte)Value;
    public int Form => (byte)(Value >> 8);
    public int Arena => (byte)(Value >> 16);
    public int Delay => (byte)(Value >> 24);
    public int Window => (byte)(Value >> 32);

    public static DuelPacket Hello(int seat, int form, int arena, int delay, int window,
        DuelTransport transport = DuelTransport.Reliable)
    {
        if (seat is < 0 or > 1 || form is < 0 or > 2 || arena is < 0 or > 1 ||
            delay is < 0 or > RollbackSession.MaxInputDelay || window is < 1 or > RollbackSession.MaxWindow)
            throw new ArgumentOutOfRangeException(nameof(seat), "Invalid room configuration.");
        if (!Enum.IsDefined(transport)) throw new ArgumentOutOfRangeException(nameof(transport));
        ulong fields = (byte)seat | ((ulong)form << 8) | ((ulong)(seat == 0 ? arena : 255) << 16)
            | ((ulong)delay << 24) | ((ulong)window << 32)
            | ((ulong)BattleCoreInfo.CoreVersion << 40) | ((ulong)BattleState.CurrentStateVersion << 48)
            | ((ulong)RollbackCheckpoint.ProtocolVersion << 56);
        return new(DuelOp.Hello, Frame: GameBuild, Value: fields, Transport: transport);
    }

    private static int Length(DuelOp op) => op switch
    {
        DuelOp.Hello => 18,
        DuelOp.Hash or DuelOp.InputBundle or DuelOp.HashCopy => 17,
        DuelOp.HashRequest => 9,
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
            else if (Op != DuelOp.HashRequest)
                BinaryPrimitives.WriteUInt64LittleEndian(packet.AsSpan(9), Value);
            if (Op == DuelOp.Hello) packet[17] = (byte)Transport;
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
        bool inRound = op is DuelOp.Open or DuelOp.Input or DuelOp.InputBundle or DuelOp.Hash or
            DuelOp.HashRequest or DuelOp.HashCopy or DuelOp.Seal;
        if (data.Length != Length(op) || (inRound ? round is < 1 or > MaxRound : round != 0))
            throw new InvalidDataException("Invalid message size, type or round.");
        if (data.Length == 5) return new(op);
        if (data.Length == MaxBytes) return new(op, round, Digest: data[5..].ToArray());
        int frame = BinaryPrimitives.ReadInt32LittleEndian(data[5..]);
        if (op != DuelOp.Hello && (frame is < 0 or > RollbackSession.MaxFrame))
            throw new InvalidDataException("Invalid frame.");
        if (op == DuelOp.HashRequest) return new(op, round, frame);
        ulong value = op == DuelOp.Input ? BinaryPrimitives.ReadUInt16LittleEndian(data[9..])
            : BinaryPrimitives.ReadUInt64LittleEndian(data[9..]);
        var message = new DuelPacket(op, round, frame, value);
        if (op == DuelOp.Hello)
        {
            if (frame != GameBuild || (byte)(value >> 40) != BattleCoreInfo.CoreVersion ||
                (byte)(value >> 48) != BattleState.CurrentStateVersion ||
                (byte)(value >> 56) != RollbackCheckpoint.ProtocolVersion)
                throw new InvalidDataException("Incompatible game, Core or snapshot version.");
            if (message.Seat > 1 || message.Form > 2 || (message.Seat == 0 ? message.Arena > 1 : message.Arena != 255)
                || message.Delay > RollbackSession.MaxInputDelay || message.Window is < 1 or > RollbackSession.MaxWindow)
                throw new InvalidDataException("Invalid seat, selection or prediction settings.");
            var transport = (DuelTransport)data[17];
            if (!Enum.IsDefined(transport)) throw new InvalidDataException("Invalid transport mode.");
            return message with { Transport = transport };
        }
        if (op is DuelOp.Input or DuelOp.InputBundle)
        {
            int count = op == DuelOp.InputBundle ? BundleSize : 1;
            for (int age = 0; age < count; age++)
            {
                var bits = (InputBits)(ushort)(value >> (16 * age));
                if ((bits & ~RollbackSession.AllowedInputs) != 0 || (age > frame && bits != 0))
                    throw new InvalidDataException("Invalid frame or input mask.");
            }
        }
        return message;
    }
}
