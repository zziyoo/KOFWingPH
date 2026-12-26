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
    private const int Header = 224;
    private readonly string _path = Path.Combine(AppContext.BaseDirectory, $"{Guid.NewGuid():N}.nkai");

    public void Dispose() => File.Delete(_path);

    private ModelPackage Load() => ModelPackage.Load(_path, Fighter, Mode);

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
        Assert.Throws<InvalidDataException>(() => ModelPackage.Load(_path, Fighter + "Mode2", Mode));
        Assert.Throws<InvalidDataException>(() => ModelPackage.Load(_path, Fighter, "Mode 2"));
        Assert.Throws<InvalidDataException>(() => ModelPackage.Load(_path, Fighter, "default"));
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
}
