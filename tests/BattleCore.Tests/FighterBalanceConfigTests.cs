using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class FighterBalanceConfigTests
{
    private static string Form(string id, string fields = "", int version = 2) => $$$"""
        {
          "schemaVersion": {{{version}}}, "fighterId": "{{{id}}}", "displayName": "Ember",
          {{{fields}}}
          "commands": [], "moves": [],
          "movement": {
            "walkForwardSpeed": {"numerator":3,"denominator":1},
            "walkBackwardSpeed": {"numerator":2,"denominator":1},
            "preJumpFrames": {"numerator":2,"denominator":1},
            "shortHopInitialVelocity": {"numerator":5,"denominator":1},
            "highJumpInitialVelocity": {"numerator":7,"denominator":1},
            "jumpGravity": {"numerator":1,"denominator":2},
            "horizontalJumpSpeed": {"numerator":4,"denominator":1}
          }
        }
        """;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void SameDisplayNameDoesNotShareMultipliersAcrossForms(int schema)
    {
        var normal = FighterDataLoader.Load(Form("Ember", version: schema));
        var bright = FighterDataLoader.Load(Form("EmberBright", "\"outgoingDamageMultiplier\":1.10,", schema));
        var dim = FighterDataLoader.Load(Form("EmberDim", "\"incomingDamageMultiplier\":0.90,", schema));
        Assert.Equal((1m, 1m), (normal.OutgoingDamageMultiplier, normal.IncomingDamageMultiplier));
        var roster = new FightRoster(bright, dim);
        Assert.Equal(1.1m, roster.Fighter(0).OutgoingDamageMultiplier);
        Assert.Equal(0.9m, roster.Fighter(1).IncomingDamageMultiplier);
        Assert.Equal(99, roster.ScaleAttackDamage(0, 1, 100));
        Assert.Equal(100, roster.ScaleAttackDamage(1, 0, 100));
        Assert.Equal(1.10m, FighterAuthoring.FromDefinition(bright).OutgoingDamageMultiplier);
        Assert.Equal(0.90m, FighterAuthoring.FromDefinition(dim).IncomingDamageMultiplier);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("\"1.10\"")]
    [InlineData("\"Infinity\"")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("-Infinity")]
    [InlineData("-1")]
    [InlineData("-0.000001")]
    [InlineData("-1e-100")]
    [InlineData("1e-100")]
    [InlineData("1e400")]
    [InlineData("0.1234567")]
    [InlineData("1.00000000000000000000000000000000000001")]
    [InlineData("2147.483648")]
    [InlineData("9999999999999999999999999999999999999999")]
    public void InvalidMultiplierNeverFallsBackToOneOrRoundsToZero(string token)
    {
        foreach (string key in new[] { "outgoingDamageMultiplier", "incomingDamageMultiplier" })
        {
            string bad = Form("Ember", $"\"{key}\":{token},");
            Assert.False(FighterDataLoader.TryLoadDocument(bad, "invalid.json", out _, out var error));
            Assert.Equal("invalid.json", error!.SourceName);
            Assert.Contains(key, error.Message);
        }
    }

    [Fact]
    public void RejectsAmbiguousOrInvalidProgrammaticValues()
    {
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(Form("Ember",
            "\"outgoingDamageMultiplier\":-1, \"outgoingDamageMultiplier\":1,")));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FighterDefinition("A", [], [], incomingDamageMultiplier: -1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FighterDefinition("A", [], [], outgoingDamageMultiplier: 0.0000001m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FighterDefinition("A", [], [], incomingDamageMultiplier: decimal.MaxValue));
    }

    [Fact]
    public void FinalRoundingIsOnceAndCheckedEvenForExtremeCombinations()
    {
        var extreme = FighterDataLoader.Load(Form("Ember",
            "\"outgoingDamageMultiplier\":2147.483647, \"incomingDamageMultiplier\":1e-6,"));
        var other = new FighterDefinition("Other", [], [], outgoingDamageMultiplier: 0.000001m, incomingDamageMultiplier: 2147.483647m);
        var roster = new FightRoster(extreme, other);
        Assert.Equal(4_611_686, roster.ScaleAttackDamage(0, 1, 1));
        Assert.Equal(1, roster.ScaleAttackDamage(1, 0, int.MaxValue));
        Assert.Equal(0, roster.ScaleAttackDamage(1, 0, 0));
        Assert.Equal(100, roster.ScaleAttackDamage(0, 0, 100)); // self damage bypasses balance
        Assert.Throws<OverflowException>(() => roster.ScaleAttackDamage(0, 1, int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => roster.ScaleAttackDamage(1, 0, -1));
        var mirror = new FighterDefinition("Mirror", [], [], outgoingDamageMultiplier: 0.5m, incomingDamageMultiplier: 1.5m);
        var duel = new FightRoster(mirror, mirror);
        Assert.Equal(2, duel.ScaleAttackDamage(0, 1, 2)); // 1.5 rounds up
        Assert.Equal(2, duel.ScaleAttackDamage(1, 0, 3)); // 2.25, not round(1.5) × 1.5
        Assert.Equal(int.MaxValue, FightRoster.CreateEmpty().ScaleAttackDamage(1, 0, int.MaxValue));
    }
}
