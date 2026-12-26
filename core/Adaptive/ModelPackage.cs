using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Adaptive;

public enum TrainingKind : byte { Initial = 0, Clone = 1, Reinforce = 2 }

/// <summary>
/// NKAI v1. A package cannot select a network, allocate tensors or supply paths.
/// Both roster labels and all tensor sizes come from the host, never the file.
/// </summary>
public sealed class ModelPackage
{
    public const int Hidden = 32, Outputs = 25;
    public const int WeightCount = (Vision.Size + 1) * Hidden + (Hidden + 1) * Outputs;
    private const int LabelSize = 64, HeaderSize = 224, DigestSize = 32;
    private const int Size = HeaderSize + sizeof(float) * WeightCount + DigestSize;
    private static readonly byte[] ObservationHash = SHA256.HashData(Encoding.UTF8.GetBytes(Vision.Schema));
    private static readonly byte[] ActionHash = SHA256.HashData(Encoding.UTF8.GetBytes(PolicyActions.Schema));
    private readonly float[] _weights;

    public string FighterId { get; }
    public string Mode { get; }
    public int Generation { get; }
    public TrainingKind Kind { get; }
    public ReadOnlySpan<float> Weights => _weights;
    public string Checksum { get; }

    public ModelPackage(string fighterId, string mode, int generation, TrainingKind kind, float[] weights)
    {
        if (weights is null || weights.Length != WeightCount)
            throw new InvalidDataException($"NKAI requires exactly {WeightCount} weights.");
        ValidateTraining(generation, kind);
        FighterId = fighterId;
        Mode = mode;
        Generation = generation;
        Kind = kind;
        _weights = (float[])weights.Clone();
        foreach (float weight in _weights)
            if (!float.IsFinite(weight) || MathF.Abs(weight) > 32f)
                throw new InvalidDataException("NKAI weights must be finite and in [-32, 32].");
        Checksum = Convert.ToHexString(Encode().AsSpan(Size - DigestSize));
    }

    private static void ValidateTraining(int generation, TrainingKind kind)
    {
        if (generation is < 0 or > 1_000_000 || !Enum.IsDefined(kind))
            throw new InvalidDataException("Unsupported NKAI training kind or generation.");
    }

    // Canonical zero padding is compared as well, leaving no optional metadata.
    private static void Label(Span<byte> field, string label)
    {
        if (string.IsNullOrWhiteSpace(label) || label.Length > LabelSize ||
            label != label.Trim() || Encoding.UTF8.GetByteCount(label) > LabelSize ||
            label.Any(c => !char.IsLetterOrDigit(c) && c is not (' ' or '-' or '_' or '.')))
            throw new InvalidDataException("Invalid NKAI fighter or mode label.");
        field.Clear();
        Encoding.UTF8.GetBytes(label, field);
    }

    private byte[] Encode()
    {
        byte[] bytes = new byte[Size];
        Span<byte> data = bytes;
        "NKAI"u8.CopyTo(data);
        BinaryPrimitives.WriteUInt16LittleEndian(data[4..], 1);
        data[6] = (byte)Kind;
        BinaryPrimitives.WriteInt32LittleEndian(data[8..], Generation);
        "MLP1"u8.CopyTo(data[12..]);
        BinaryPrimitives.WriteInt32LittleEndian(data[16..], Vision.Size);
        BinaryPrimitives.WriteInt32LittleEndian(data[20..], Hidden);
        BinaryPrimitives.WriteInt32LittleEndian(data[24..], Outputs);
        BinaryPrimitives.WriteInt32LittleEndian(data[28..], BattleState.CurrentStateVersion);
        ObservationHash.CopyTo(data[32..]);
        ActionHash.CopyTo(data[64..]);
        Label(data[96..160], FighterId);
        Label(data[160..224], Mode);
        for (int i = 0; i < WeightCount; i++)
            BinaryPrimitives.WriteSingleLittleEndian(data[(HeaderSize + 4 * i)..], _weights[i]);
        SHA256.HashData(data[..^DigestSize], data[^DigestSize..]);
        return bytes;
    }

    public static ModelPackage Load(string path, string fighterId, string mode)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (!file.CanSeek || file.Length != Size)
            throw new InvalidDataException($"Invalid NKAI size. Expected exactly {Size} bytes.");
        byte[] bytes = new byte[Size];
        file.ReadExactly(bytes);
        ReadOnlySpan<byte> data = bytes;
        if (file.ReadByte() != -1 || !data[..4].SequenceEqual("NKAI"u8) ||
            BinaryPrimitives.ReadUInt16LittleEndian(data[4..]) != 1 || data[7] != 0)
            throw new InvalidDataException("Unsupported NKAI format or version.");
        if (!SHA256.HashData(data[..^DigestSize]).AsSpan().SequenceEqual(data[^DigestSize..]))
            throw new InvalidDataException("NKAI checksum mismatch.");
        if (!data[12..16].SequenceEqual("MLP1"u8) ||
            BinaryPrimitives.ReadInt32LittleEndian(data[16..]) != Vision.Size ||
            BinaryPrimitives.ReadInt32LittleEndian(data[20..]) != Hidden ||
            BinaryPrimitives.ReadInt32LittleEndian(data[24..]) != Outputs)
            throw new InvalidDataException("Incompatible NKAI architecture or dimensions.");
        if (BinaryPrimitives.ReadInt32LittleEndian(data[28..]) != BattleState.CurrentStateVersion ||
            !data[32..64].SequenceEqual(ObservationHash) || !data[64..96].SequenceEqual(ActionHash))
            throw new InvalidDataException("Incompatible NKAI battle, observation or action schema.");
        Span<byte> expected = stackalloc byte[2 * LabelSize];
        Label(expected[..LabelSize], fighterId);
        Label(expected[LabelSize..], mode);
        if (!data[96..224].SequenceEqual(expected))
            throw new InvalidDataException("NKAI package is for a different fighter or mode.");

        int generation = BinaryPrimitives.ReadInt32LittleEndian(data[8..]);
        var kind = (TrainingKind)data[6];
        ValidateTraining(generation, kind);
        float[] weights = new float[WeightCount];
        for (int i = 0; i < WeightCount; i++)
            weights[i] = BinaryPrimitives.ReadSingleLittleEndian(data[(HeaderSize + 4 * i)..]);
        return new ModelPackage(fighterId, mode, generation, kind, weights);
    }

    /// <summary>Only explicit export writes. Replace the destination after the whole file is closed.</summary>
    public void Save(string path)
    {
        string destination = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream)
            {
                stream.Write(Encode());
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }
}
