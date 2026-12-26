using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using NewKOF.BattleCore.Adaptive;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class AdaptivePackageTests : IDisposable
{
    private const string Fighter = "TerryStrongRisingTackle";
    private const string Mode = "Default";
    private const int Header = 224, Header2 = 296;
    private static readonly string FighterJson = File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
        "../../../../../data/characters/terry98-mvp-d-default/default.fighter.json"));
    private static readonly RulesFingerprint Rules = RulesFingerprint.FromJson(FighterJson, 22);
    private readonly string _path = Path.Combine(AppContext.BaseDirectory, $"{Guid.NewGuid():N}.nkai");

    public void Dispose() => File.Delete(_path);

    private ModelPackage Load() => ModelPackage.Load(_path, Fighter, Mode, Rules);

    private byte[] Export()
    {
        new ModelPackage(Fighter, Mode, 3, TrainingKind.Clone, new float[ModelPackage.WeightCount]).Save(_path);
        return File.ReadAllBytes(_path);
    }

    [Fact]
    public void ExportsOnlyCanonicalMetadataAndFixedWeights()
    {
        float[] weights = new float[ModelPackage.WeightCount];
        weights[0] = -32f;
        weights[^1] = 32f;
        var original = new ModelPackage(Fighter, Mode, 27, TrainingKind.Reinforce, weights);
        weights[0] = 0f;
        original.Save(_path);
        var bytes = File.ReadAllBytes(_path);
        Assert.Equal(Header + 4 * weights.Length + 32, bytes.Length);
        Assert.Equal("NKAI", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal("MLP1", Encoding.ASCII.GetString(bytes, 12, 4));
        Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(Vision.Schema)), bytes[32..64]);
        Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(PolicyActions.Schema)), bytes[64..96]);
        Assert.Equal(-32f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(Header)));
        Assert.Equal(32f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(bytes.Length - 36)));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32))), original.Checksum);

        var loaded = Load();
        Assert.True(loaded.IsLegacy);
        Assert.False(loaded.IsTemporal);
        Assert.Same(Rules, loaded.Rules);
        Assert.Equal(Fighter, loaded.FighterId);
        Assert.Equal(Mode, loaded.Mode);
        Assert.Equal(27, loaded.Generation);
        Assert.Equal(TrainingKind.Reinforce, loaded.Kind);
        Assert.Equal(original.Checksum, loaded.Checksum);
        Assert.True(loaded.Weights.SequenceEqual(original.Weights));
        loaded.Save(_path);
        Assert.Equal(bytes, File.ReadAllBytes(_path));
    }

    [Fact]
    public void RejectsWrongRosterOrFormWithoutTouchingTheFile()
    {
        byte[] bytes = Export();
        Assert.Throws<InvalidDataException>(() => ModelPackage.Load(_path, Fighter + "Mode2", Mode, Rules));
        Assert.Throws<InvalidDataException>(() => ModelPackage.Load(_path, Fighter, "Mode 2", Rules));
        Assert.Throws<InvalidDataException>(() => ModelPackage.Load(_path, Fighter, "default", Rules));
        Assert.Equal(bytes, File.ReadAllBytes(_path));
    }

    [Fact]
    public void RejectsTruncationTrailingDataAndChangedPayload()
    {
        byte[] bytes = Export();
        File.WriteAllBytes(_path, bytes[..^1]);
        Assert.Throws<InvalidDataException>(() => Load());
        File.WriteAllBytes(_path, [.. bytes, 0]);
        Assert.Throws<InvalidDataException>(() => Load());
        bytes[Header] ^= 1;
        File.WriteAllBytes(_path, bytes);
        Assert.Throws<InvalidDataException>(() => Load());
    }

    [Fact]
    public void RecomputedChecksumDoesNotAuthorizeMetadataOrWeightChangesOutsideTheContract()
    {
        byte[] bytes = Export();
        // Includes version, training kind, reserved byte, generation, shape, both
        // schema hashes, roster, label padding and first and last weights.
        foreach (int offset in new[] { 0, 4, 6, 7, 11, 12, 16, 20, 24, 28, 32, 64, 96, 159, 160, 223 })
        {
            byte[] copy = (byte[])bytes.Clone();
            copy[offset] = 255;
            RejectEvenWithValidChecksum(copy);
        }
        foreach (float value in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity, -32.01f, 32.01f })
        {
            foreach (int offset in new[] { Header, bytes.Length - 36 })
            {
                byte[] copy = (byte[])bytes.Clone();
                BinaryPrimitives.WriteSingleLittleEndian(copy.AsSpan(offset), value);
                RejectEvenWithValidChecksum(copy);
            }
        }
    }

    private void RejectEvenWithValidChecksum(byte[] bytes)
    {
        SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32), bytes.AsSpan(bytes.Length - 32));
        File.WriteAllBytes(_path, bytes);
        Assert.Throws<InvalidDataException>(() => Load());
        Assert.Equal(bytes, File.ReadAllBytes(_path));
    }

    [Fact]
    public void InvalidModelsCannotBeExported()
    {
        var weights = new float[ModelPackage.WeightCount];
        Assert.Throws<InvalidDataException>(() => new ModelPackage(Fighter, Mode, 0, TrainingKind.Initial, []));
        Assert.Throws<InvalidDataException>(() => new ModelPackage(Fighter, Mode, -1, TrainingKind.Clone, weights));
        Assert.Throws<InvalidDataException>(() => new ModelPackage(Fighter, Mode, 1_000_001, TrainingKind.Clone, weights));
        Assert.Throws<InvalidDataException>(() => new ModelPackage(Fighter, Mode, 0, (TrainingKind)255, weights));
        foreach (var label in new[] { "", " ", "Default\0", "../x", new string('a', 65), new string('角', 22) })
            Assert.Throws<InvalidDataException>(() => new ModelPackage(Fighter, label, 0, TrainingKind.Initial, weights));
    }

    private static ModelPackage Temporal(int cadence, int reaction) =>
        new(Fighter, Mode, 7, TrainingKind.Clone, new float[TemporalPolicy.WeightCount], cadence, reaction, Rules);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 4)]
    [InlineData(24, 30)]
    public void V2PinsNetworkBothFingerprintsAndCadence(int cadence, int reaction)
    {
        var model = Temporal(cadence, reaction);
        model.Save(_path);
        byte[] bytes = File.ReadAllBytes(_path);
        Assert.Equal(Header2 + 4 * TemporalPolicy.WeightCount + 32, bytes.Length);
        Assert.Equal(2, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(4)));
        Assert.Equal("TML2", Encoding.ASCII.GetString(bytes, 12, 4));
        Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(TemporalPolicy.ObservationSchema)), bytes[32..64]);
        Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(TemporalPolicy.ActionSchema)), bytes[64..96]);
        Assert.Equal(Rules.BattleHash, Convert.ToHexString(bytes[224..256]));
        Assert.Equal(Rules.FighterHash, Convert.ToHexString(bytes[256..288]));
        var imported = Load();
        Assert.True(imported.IsTemporal);
        Assert.False(imported.IsLegacy);
        Assert.Equal(cadence, imported.Cadence);
        Assert.Equal(reaction, imported.Reaction);
        Assert.Equal(model.Checksum, imported.Checksum);
        imported.Save(_path);
        Assert.Equal(bytes, File.ReadAllBytes(_path));
    }

    [Fact]
    public void V2RejectsChangedSchemasTimingsAndWeightsEvenWithRecomputedChecksum()
    {
        Temporal(1, 4).Save(_path);
        byte[] bytes = File.ReadAllBytes(_path);
        foreach (int offset in new[] { 4, 12, 16, 20, 24, 28, 32, 64, 96, 160, 224, 256, 288, 292, Header2, bytes.Length - 36 })
        {
            byte[] copy = (byte[])bytes.Clone();
            copy.AsSpan(offset, 4).Fill(255);
            RejectEvenWithValidChecksum(copy);
        }
        foreach (var (cadence, reaction) in new[] { (0, 4), (1, 0), (25, 4), (1, 3), (24, 31), (-1, 4) })
            Assert.Throws<InvalidDataException>(() => Temporal(cadence, reaction));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NeitherVersionCanSilentlyCrossRulesOrConfigurationChanges(bool legacy)
    {
        if (legacy) Export();
        else Temporal(0, 0).Save(_path);
        byte[] bytes = File.ReadAllBytes(_path);
        // A future balance field must be covered even if this branch has no dedicated multiplier property.
        string adjusted = FighterJson.Insert(FighterJson.IndexOf('{') + 1, "\"outgoingDamageMultiplier\":1.25,");
        var k = RulesFingerprint.FromJson(adjusted, 22);
        var buffer = RulesFingerprint.FromJson(FighterJson, 22, 10);
        var roll = RulesFingerprint.FromJson(FighterJson, 21);
        Assert.Equal(Rules.FighterHash, buffer.FighterHash);
        Assert.NotEqual(Rules.BattleHash, buffer.BattleHash);
        Assert.NotEqual(Rules.FighterHash, roll.FighterHash);
        Assert.NotEqual(Rules.FighterHash, k.FighterHash);
        foreach (var rules in new[] { k, buffer, roll, null })
            Assert.Throws<InvalidDataException>(() => ModelPackage.Load(_path, Fighter, Mode, rules!));
        Assert.Equal(bytes, File.ReadAllBytes(_path));
        var same = RulesFingerprint.FromJson("  " + FighterJson.Replace("\r\n", "\n") + "\n", 22, 11);
        Assert.Equal(Rules.BattleHash, same.BattleHash);
        Assert.Equal(Rules.FighterHash, same.FighterHash);
        Assert.Equal(legacy, ModelPackage.Load(_path, Fighter, Mode, same).IsLegacy);
    }
}
