using System.Text;
using Xunit;

namespace NewKOF;

public class PaletteDataTests
{
    private static readonly PaletteAsset Fixture = new("shared", "revision", new PaletteBank[]
    {
        new("body", false, new() { [1] = 0x112233, [2] = 0x226688 }, [4],
            [new("Coat", "外套", [1])], "idle"),
        new("burst", true, new() { [1] = 0x112233 }, [4],
            [new("Burst", "火花", [1])], "special", ["actor"])
    }, new());

    private const string Valid = """
        {"schemaVersion":1,"fighterId":"actor","visualId":"shared","resourceVersion":"revision",
         "name":"Ink","changes":{"body":{"1":"#000000"},"burst":{"1":"#FFFFFF"}}}
        """;

    [Fact]
    public void SeparateTablesRoundTrip()
    {
        var first = PaletteCodec.Decode(Fixture, "actor", Encoding.UTF8.GetBytes(Valid));
        var data = PaletteCodec.Encode(Fixture, "actor", first);
        var loaded = PaletteCodec.Decode(Fixture, "actor", data);
        Assert.Equal(0, loaded.Changes[new("body", 1)]);
        Assert.Equal(0xffffff, loaded.Changes[new("burst", 1)]);
        Assert.Equal("Ink", loaded.Name);
        Assert.True(data.Length < 512);
        Assert.Equal(0x112233, Fixture.Banks[0].Colors[1]);
    }

    [Theory]
    [InlineData("actor", "other")]
    [InlineData("shared", "different")]
    [InlineData("revision", "old")]
    [InlineData("Version\":1", "Version\":2")]
    [InlineData("burst", "common")]
    [InlineData("\"1\"", "\"0\"")]
    [InlineData("\"1\"", "\"2\"")]
    [InlineData("\"1\"", "\"01\"")]
    [InlineData("\"1\"", "\"256\"")]
    [InlineData("\"1\"", "\"-1\"")]
    [InlineData("#FFFFFF", "#FFF")]
    [InlineData("#FFFFFF", "#FFFFGG")]
    [InlineData("#FFFFFF", "#FFFFFF00")]
    [InlineData("#FFFFFF", "# FFFFF")]
    [InlineData("#FFFFFF", "#FFFFF ")]
    [InlineData("\"#FFFFFF\"", "256")]
    [InlineData("Ink", "")]
    [InlineData("Ink", "   ")]
    [InlineData("Ink", "hidden\\ntext")]
    [InlineData("Ink", "hidden\\u202etext")]
    [InlineData("Ink", "hidden\\u2028text")]
    [InlineData("Ink", "hidden\\u2029text")]
    [InlineData("Ink", "abcdefghijklmnopqrstuvwxyz")]
    [InlineData("\"burst\":", "\"burst\":{},\"burst\":")]
    [InlineData("\"name\":", "\"name\":\"test\",\"name\":")]
    [InlineData("\"1\":", "\"1\":\"#337799\",\"1\":")]
    [InlineData("\"body\":", "\"???\":{},\"body\":")]
    [InlineData("\"name\":", "\"path\":\"a\",\"name\":")]
    public void RejectsInvalidEdits(string before, string after)
    {
        string changed = Valid.Replace(before, after);
        Assert.NotEqual(Valid, changed);
        Assert.ThrowsAny<Exception>(() => PaletteCodec.Decode(Fixture, "actor", Encoding.UTF8.GetBytes(changed)));
    }

    [Fact]
    public void NameLimitCountsUtf16UnitsAndPreservesNonAscii()
    {
        foreach (string name in new[] { new string('特', 24), string.Concat(Enumerable.Repeat("🌊", 12)) })
        {
            var original = new PalettePreset(name, new());
            byte[] bytes = PaletteCodec.Encode(Fixture, "actor", original);
            Assert.Equal(name, PaletteCodec.Decode(Fixture, "actor", bytes).Name);
            Assert.Throws<InvalidDataException>(() =>
                PaletteCodec.Encode(Fixture, "actor", original with { Name = name + "x" }));
        }
    }

    [Fact]
    public void OtherFormDoesNotInheritAnExclusiveEffect()
    {
        var other = Fixture.ForFighter("other");
        Assert.Single(other.Banks);
        Assert.Equal(2, Fixture.ForFighter("actor").Banks.Length);
        Assert.Throws<InvalidDataException>(() => PaletteCodec.Decode(other, "other",
            Encoding.UTF8.GetBytes(Valid.Replace("actor", "other"))));
    }

    [Fact]
    public void OversizeInputIsRejectedBeforeParsing() =>
        Assert.Throws<InvalidDataException>(() => PaletteCodec.Decode(Fixture, "actor",
            new byte[PaletteCodec.MaxBytes + 1]));
}
