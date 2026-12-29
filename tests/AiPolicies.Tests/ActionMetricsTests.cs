using System.Text.Json;
using NewKOF.BattleCore.Input;
using Xunit;

namespace NewKOF.AiPolicies.Tests;

public class ActionMetricsTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, MaxDepth = 8
    };

    private static JsonElement Report(ActionMetrics metrics) =>
        JsonSerializer.SerializeToElement(metrics.Report(), Options);

    private static void Counts(JsonElement row, int tp, int fp, int fn, int tn)
    {
        Assert.Equal(tp, row.GetProperty("tp").GetInt32());
        Assert.Equal(fp, row.GetProperty("fp").GetInt32());
        Assert.Equal(fn, row.GetProperty("fn").GetInt32());
        Assert.Equal(tn, row.GetProperty("tn").GetInt32());
    }

    [Fact]
    public void EmptyAndNeutralFramesLeaveUndefinedRatesNull()
    {
        var metrics = new ActionMetrics();
        var empty = Report(metrics);
        Assert.Equal(0, empty.GetProperty("total").GetInt32());
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("accuracy").ValueKind);
        var attack = empty.GetProperty("anyAttack");
        Counts(attack, 0, 0, 0, 0);
        Assert.Equal(JsonValueKind.Null, attack.GetProperty("falsePositiveRate").ValueKind);

        metrics.Add(InputBits.None, InputBits.None);
        var neutral = Report(metrics);
        Assert.Equal(1m, neutral.GetProperty("accuracy").GetDecimal());
        Assert.Equal(0, neutral.GetProperty("nonNeutralExact").GetInt32());
        foreach (string field in new[] { "teacherNonNeutralAccuracy", "predictedNonNeutralAccuracy", "bothNonNeutralAccuracy" })
            Assert.Equal(JsonValueKind.Null, neutral.GetProperty(field).ValueKind);
        attack = neutral.GetProperty("anyAttack");
        Counts(attack, 0, 0, 0, 1);
        Assert.Equal(JsonValueKind.Null, attack.GetProperty("precision").ValueKind);
        Assert.Equal(JsonValueKind.Null, attack.GetProperty("recall").ValueKind);
        Assert.Equal(0m, attack.GetProperty("falsePositiveRate").GetDecimal());
    }

    [Fact]
    public void ExactMasksAndAnyAttackUseDifferentConditions()
    {
        var metrics = new ActionMetrics();
        metrics.Add(InputBits.None, InputBits.None);
        metrics.Add(InputBits.LightPunch, InputBits.LightPunch);
        metrics.Add(InputBits.Left | InputBits.LightPunch, InputBits.Left | InputBits.HeavyKick);
        metrics.Add(InputBits.Down | InputBits.HeavyPunch, InputBits.None);
        metrics.Add(InputBits.Up, InputBits.None);
        metrics.Add(InputBits.Left, InputBits.None);
        metrics.Add(InputBits.None, InputBits.LightKick);
        metrics.Add(InputBits.None, InputBits.LightPunch | InputBits.HeavyKick);
        var row = Report(metrics);
        Assert.Equal(8, row.GetProperty("total").GetInt32());
        Assert.Equal(2, row.GetProperty("exact").GetInt32());
        Assert.Equal(0.25m, row.GetProperty("accuracy").GetDecimal());
        Assert.Equal(5, row.GetProperty("teacherNonNeutral").GetInt32());
        Assert.Equal(4, row.GetProperty("predictedNonNeutral").GetInt32());
        Assert.Equal(2, row.GetProperty("bothNonNeutral").GetInt32());
        Assert.Equal(1, row.GetProperty("nonNeutralExact").GetInt32());
        Assert.Equal(0.2m, row.GetProperty("teacherNonNeutralAccuracy").GetDecimal());
        Assert.Equal(0.25m, row.GetProperty("predictedNonNeutralAccuracy").GetDecimal());
        Assert.Equal(0.5m, row.GetProperty("bothNonNeutralAccuracy").GetDecimal());

        var attack = row.GetProperty("anyAttack");
        Counts(attack, 2, 2, 1, 3);
        Assert.Equal(0.5m, attack.GetProperty("precision").GetDecimal());
        Assert.Equal(0.666667m, attack.GetProperty("recall").GetDecimal());
        Assert.Equal(0.4m, attack.GetProperty("falsePositiveRate").GetDecimal());
        var bits = row.GetProperty("bits");
        Counts(bits.GetProperty("LP"), 1, 1, 1, 5);
        Counts(bits.GetProperty("Left"), 1, 0, 1, 6);
        Assert.Equal(JsonValueKind.Null, bits.GetProperty("HP").GetProperty("precision").ValueKind);
        Assert.Equal(0m, bits.GetProperty("HP").GetProperty("recall").GetDecimal());
        Assert.Equal(0m, bits.GetProperty("HK").GetProperty("precision").GetDecimal());
        Assert.Equal(JsonValueKind.Null, bits.GetProperty("HK").GetProperty("recall").ValueKind);
    }

    [Fact]
    public void EachBitHasItsOwnChannelAndFullMaskIsAccepted()
    {
        string[] names = ["Up", "Down", "Left", "Right", "LP", "HP", "LK", "HK"];
        for (int index = 0; index < names.Length; index++)
        {
            var metrics = new ActionMetrics();
            metrics.Add((InputBits)0xff, (InputBits)(1 << index));
            var row = Report(metrics);
            var bits = row.GetProperty("bits");
            foreach (var name in names)
                Counts(bits.GetProperty(name), name == names[index] ? 1 : 0, 0, name == names[index] ? 0 : 1, 0);
            var attack = row.GetProperty("anyAttack");
            Counts(attack, index >= 4 ? 1 : 0, 0, index >= 4 ? 0 : 1, 0);
            Assert.Equal(JsonValueKind.Null, attack.GetProperty("falsePositiveRate").ValueKind);
        }
    }

    [Fact]
    public void InvalidMaskOnEitherSideLeavesPriorCountsIntact()
    {
        var metrics = new ActionMetrics();
        metrics.Add(InputBits.Right, InputBits.Right);
        string before = Report(metrics).GetRawText();
        Assert.Throws<InvalidDataException>(() => metrics.Add(InputBits.Taunt, InputBits.None));
        Assert.Throws<InvalidDataException>(() => metrics.Add(InputBits.None, (InputBits)0x80ff));
        Assert.Equal(before, Report(metrics).GetRawText());
    }
}
