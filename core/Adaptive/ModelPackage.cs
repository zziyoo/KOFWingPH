using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Adaptive;

public enum TrainingKind : byte { Initial = 0, Clone = 1, Reinforce = 2 }

/// <summary>
/// NKAI allows exactly one compiled network per format. No file-controlled tensor
/// dimensions, paths, code or optional metadata. Every version requires local rules.
/// </summary>
public sealed class ModelPackage
{
    // V1 constants are retained for legacy inference. Each newer version has its own fixed protocol.
    public const int Hidden = 32, Outputs = 25;
    public const int WeightCount = (Vision.Size + 1) * Hidden + (Hidden + 1) * Outputs;
    private const int LabelSize = 64, DigestSize = 32;
    private sealed record Layout(ushort Version, int HeaderSize, int Count, byte[] Protocol)
    {
        public int Size => HeaderSize + sizeof(float) * Count + DigestSize;
    }

    private static readonly Layout Legacy = new(1, 224, WeightCount,
        Protocol("MLP1", Vision.Size, Hidden, Outputs, Vision.Schema, PolicyActions.Schema));
    private static readonly Layout Temporal = new(2, 296, TemporalPolicy.WeightCount,
        Protocol("TML2", TemporalPolicy.Inputs, TemporalPolicy.Hidden, TemporalPolicy.Outputs,
            TemporalPolicy.ObservationSchema, TemporalPolicy.ActionSchema));
    private static readonly Layout Sequence = new(3, 296, SequencePolicy.WeightCount,
        Protocol("SEQ3", SequencePolicy.Inputs, SequencePolicy.Hidden, SequencePolicy.Outputs,
            SequencePolicy.ObservationSchema, SequencePolicy.ActionSchema));
    private static readonly Layout Spacing = new(4, 296, SpacingPolicy.WeightCount,
        Protocol("SPC4", SpacingPolicy.Inputs, SpacingPolicy.Hidden, SpacingPolicy.Outputs,
            SpacingPolicy.ObservationSchema, SpacingPolicy.ActionSchema));
    private static readonly Layout Timing = new(5, 296, TimingPolicy.WeightCount,
        Protocol("TIM5", TimingPolicy.Inputs, TimingPolicy.Hidden, TimingPolicy.Outputs,
            TimingPolicy.ObservationSchema, TimingPolicy.ActionSchema));
    private static readonly Layout Follow = new(6, 296, FollowPolicy.WeightCount,
        Protocol("FLW6", FollowPolicy.Inputs, FollowPolicy.Hidden, FollowPolicy.Outputs,
            FollowPolicy.ObservationSchema, FollowPolicy.ActionSchema));

    // Canonical bytes for offsets [12,96). Both read and write use the very same local contract.
    private static byte[] Protocol(string architecture, int inputs, int hidden, int outputs,
        string observation, string actions)
    {
        byte[] bytes = new byte[84];
        Span<byte> signature = bytes;
        Encoding.ASCII.GetBytes(architecture, signature);
        BinaryPrimitives.WriteInt32LittleEndian(signature[4..], inputs);
        BinaryPrimitives.WriteInt32LittleEndian(signature[8..], hidden);
        BinaryPrimitives.WriteInt32LittleEndian(signature[12..], outputs);
        BinaryPrimitives.WriteInt32LittleEndian(signature[16..], BattleState.CurrentStateVersion);
        SHA256.HashData(Encoding.UTF8.GetBytes(observation), signature[20..52]);
        SHA256.HashData(Encoding.UTF8.GetBytes(actions), signature[52..84]);
        return bytes;
    }

    private readonly Layout _layout;
    private readonly float[] _weights;
    public string FighterId { get; }
    public string Mode { get; }
    public int Generation { get; }
    public TrainingKind Kind { get; }
    public ReadOnlySpan<float> Weights => _weights;
    public string Checksum { get; }
    public int Version => _layout.Version;
    public bool IsSpacing => _layout == Spacing;
    public bool IsTiming => _layout == Timing;
    public bool IsFollow => _layout == Follow;
    public bool EvaluationOnly => IsSpacing || IsTiming || IsFollow;
    public bool IsSequence => _layout == Sequence;
    public bool IsTemporal => _layout == Temporal;
    public bool IsLegacy => _layout == Legacy;
    public int Cadence { get; }
    public int Reaction { get; }
    public RulesFingerprint? Rules { get; }

    public ModelPackage(string fighterId, string mode, int generation, TrainingKind kind, float[] weights)
        : this(fighterId, mode, generation, kind, weights, Legacy, 0, 0, null) { }

    public ModelPackage(string fighterId, string mode, int generation, TrainingKind kind, float[] weights,
        int cadence, int reaction, RulesFingerprint rules)
        : this(fighterId, mode, generation, kind, weights, Temporal, cadence, reaction, rules) { }

    public static ModelPackage CreateSequence(string fighterId, string mode, int generation, TrainingKind kind,
        float[] weights, int cadence, int reaction, RulesFingerprint rules) =>
        new(fighterId, mode, generation, kind, weights, Sequence, cadence, reaction, rules);

    public static ModelPackage CreateSpacing(string fighterId, string mode, int generation, TrainingKind kind,
        float[] weights, int cadence, int reaction, RulesFingerprint rules) =>
        new(fighterId, mode, generation, kind, weights, Spacing, cadence, reaction, rules);

    public static ModelPackage CreateTiming(string fighterId, string mode, int generation, TrainingKind kind,
        float[] weights, int cadence, int reaction, RulesFingerprint rules) =>
        new(fighterId, mode, generation, kind, weights, Timing, cadence, reaction, rules);

    public static ModelPackage CreateFollow(string fighterId, string mode, int generation, TrainingKind kind,
        float[] weights, RulesFingerprint rules) =>
        new(fighterId, mode, generation, kind, weights, Follow, 0, 0, rules);

    private ModelPackage(string fighterId, string mode, int generation, TrainingKind kind, float[] weights,
        Layout layout, int cadence, int reaction, RulesFingerprint? rules)
    {
        if (weights is null || weights.Length != layout.Count)
            throw new InvalidDataException($"NKAI v{layout.Version} requires exactly {layout.Count} weights.");
        if (generation is < 0 or > 1_000_000 || !Enum.IsDefined(kind))
            throw new InvalidDataException("Unsupported NKAI training kind or generation.");
        if ((cadence, reaction) != (0, 0) && (layout == Follow || cadence is < 1 or > 24 || reaction is < 4 or > 30))
            throw new InvalidDataException("Invalid NKAI cadence or reaction delay.");
        if (layout != Legacy && (rules == null || rules.FighterId != fighterId))
            throw new InvalidDataException("Missing or mismatched NKAI local fighter fingerprint.");
        _layout = layout;
        FighterId = fighterId;
        Mode = mode;
        Generation = generation;
        Kind = kind;
        Cadence = cadence;
        Reaction = reaction;
        Rules = rules;
        _weights = (float[])weights.Clone();
        foreach (float weight in _weights)
            if (!float.IsFinite(weight) || MathF.Abs(weight) > 32f)
                throw new InvalidDataException("NKAI weights must be finite and in [-32, 32].");
        Checksum = Convert.ToHexString(Encode().AsSpan(_layout.Size - DigestSize));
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
        byte[] bytes = new byte[_layout.Size];
        Span<byte> data = bytes;
        "NKAI"u8.CopyTo(data);
        BinaryPrimitives.WriteUInt16LittleEndian(data[4..], _layout.Version);
        data[6] = (byte)Kind;
        BinaryPrimitives.WriteInt32LittleEndian(data[8..], Generation);
        _layout.Protocol.CopyTo(data[12..96]);
        Label(data[96..160], FighterId);
        Label(data[160..224], Mode);
        if (!IsLegacy)
        {
            Convert.FromHexString(Rules!.BattleHash).CopyTo(data[224..256]);
            Convert.FromHexString(Rules.FighterHash).CopyTo(data[256..288]);
            BinaryPrimitives.WriteInt32LittleEndian(data[288..], Cadence);
            BinaryPrimitives.WriteInt32LittleEndian(data[292..], Reaction);
        }
        for (int i = 0; i < _weights.Length; i++)
            BinaryPrimitives.WriteSingleLittleEndian(data[(_layout.HeaderSize + 4 * i)..], _weights[i]);
        SHA256.HashData(data[..^DigestSize], data[^DigestSize..]);
        return bytes;
    }

    public static ModelPackage Load(string path, string fighterId, string mode, RulesFingerprint rules)
    {
        if (rules is null || rules.FighterId != fighterId)
            throw new InvalidDataException("Missing or mismatched NKAI local fighter fingerprint.");
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Span<byte> prefix = stackalloc byte[8];
        if (!file.CanSeek || file.Length < prefix.Length)
            throw new InvalidDataException("Truncated NKAI header.");
        file.ReadExactly(prefix);
        if (!prefix[..4].SequenceEqual("NKAI"u8) || prefix[7] != 0)
            throw new InvalidDataException("Unsupported NKAI format.");
        var layout = BinaryPrimitives.ReadUInt16LittleEndian(prefix[4..]) switch
        {
            1 => Legacy,
            2 => Temporal,
            3 => Sequence,
            4 => Spacing,
            5 => Timing,
            6 => Follow,
            _ => throw new InvalidDataException("Unsupported NKAI version. Expected v1 Legacy through v6.")
        };
        if (file.Length != layout.Size)
            throw new InvalidDataException($"NKAI v{layout.Version} requires exactly {layout.Size} bytes.");
        byte[] bytes = new byte[layout.Size];
        prefix.CopyTo(bytes);
        file.ReadExactly(bytes.AsSpan(prefix.Length));
        ReadOnlySpan<byte> data = bytes;
        if (file.ReadByte() != -1 || !SHA256.HashData(data[..^DigestSize]).AsSpan().SequenceEqual(data[^DigestSize..]))
            throw new InvalidDataException("NKAI checksum mismatch.");
        if (!data[12..96].SequenceEqual(layout.Protocol))
            throw new InvalidDataException("Incompatible NKAI architecture, dimensions or battle/observation/action schema.");
        Span<byte> expected = stackalloc byte[2 * LabelSize];
        Label(expected[..LabelSize], fighterId);
        Label(expected[LabelSize..], mode);
        if (!data[96..224].SequenceEqual(expected))
            throw new InvalidDataException("NKAI package is for a different fighter or mode.");

        int cadence = 0, reaction = 0;
        if (layout != Legacy)
        {
            if (!data[224..256].SequenceEqual(Convert.FromHexString(rules.BattleHash)))
                throw new InvalidDataException("NKAI battle rules or action buffer changed. Retrain under the current rules.");
            if (!data[256..288].SequenceEqual(Convert.FromHexString(rules.FighterHash)))
                throw new InvalidDataException("NKAI fighter configuration or air tech changed. Retrain for the current fighter.");
            cadence = BinaryPrimitives.ReadInt32LittleEndian(data[288..]);
            reaction = BinaryPrimitives.ReadInt32LittleEndian(data[292..]);
        }
        else if (!rules.AllowsLegacy(mode))
            throw new InvalidDataException("NKAI v1 Legacy requires the verified M1 rules and fighter configuration.");

        float[] weights = new float[layout.Count];
        for (int i = 0; i < weights.Length; i++)
            weights[i] = BinaryPrimitives.ReadSingleLittleEndian(data[(layout.HeaderSize + 4 * i)..]);
        return new ModelPackage(fighterId, mode, BinaryPrimitives.ReadInt32LittleEndian(data[8..]),
            (TrainingKind)data[6], weights, layout, cadence, reaction, rules);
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
