using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class FighterBalanceConfigTests
{
    private static string Form(string id, string fields = "", int version = 2,
        string actions = "\"commands\": [], \"moves\": []") => $$$"""
        {
          "schemaVersion": {{{version}}}, "fighterId": "{{{id}}}", "displayName": "Ember",
          {{{fields}}}
          {{{actions}}},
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

    private static BattleStepResult HitFromJson(string multiplier, int damage)
    {
        string fields = $"\"outgoingDamageMultiplier\":{multiplier}, \"incomingDamageMultiplier\":{multiplier},";
        string actions = $$$"""
            "commands": [{"commandId":"Press","directions":[],"buttons":["LightPunch"],
                "maxSequenceFrames":2,"buttonToleranceFrames":0,"priority":1,"bufferLifetimeFrames":2,
                "chargeHoldFrames":0,"chargeReleaseToleranceFrames":0}],
            "moves": [{"moveId":"Press","commandId":"Press","startupFrames":1,"activeFrames":2,
                "recoveryFrames":4,"allowedFrom":"Standing","throws":[],"cancels":[],"projectiles":[],
                "attacks":[{"offsetForward":{"numerator":50,"denominator":1},"offsetUp":{"numerator":40,"denominator":1},
                    "halfWidth":{"numerator":25,"denominator":1},"halfHeight":{"numerator":25,"denominator":1},
                    "firstActiveFrame":0,"height":"Mid","damage":{{{damage}}},"hitstunFrames":8,"blockstunFrames":4,
                    "groundKnockback":{"numerator":0,"denominator":1},"groundKnockbackFriction":{"numerator":0,"denominator":1},
                    "blockKnockback":{"numerator":0,"denominator":1},"launchVelocityX":{"numerator":0,"denominator":1},
                    "launchVelocityY":{"numerator":0,"denominator":1},"knockdownFrames":0,"wakeupFrames":0,"hitstopFrames":0}]}]
            """;
        var form = FighterDataLoader.Load(Form("Anvil", fields, actions: actions));
        var sim = new BattleSimulation(new FightRoster(form, form));
        var start = new BattleState(0, [FighterState.Create(0, 1000, -30, Facing.Right),
            FighterState.Create(1, 1000, 30, Facing.Left)], BattleState.CurrentStateVersion);
        var startup = sim.Step(start, new FrameInput(0, InputBits.LightPunch, InputBits.None));
        return sim.Step(startup.State, FrameInput.Empty(1));
    }

    [Fact]
    public void OldMaximumCannotLoadAndOverflowOnA500DamageHit()
    {
        var error = Assert.Throws<FighterDataException>(() => HitFromJson("2147.483647", 500));
        Assert.Equal("outgoingDamageMultiplier", error.FieldPath);
    }

    [Fact]
    public void MaximumLegalMultiplierAndIntMaxDamageSettleSafely()
    {
        var step = HitFromJson("10.0", int.MaxValue);
        Assert.Equal(1000, Assert.Single(step.Events, e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(0, step.State.Fighter(1).Health);
        Assert.True(step.State.Round.IsFinished);
    }

    [Theory]
    [InlineData("0.1", 1, 1)]
    [InlineData("1e-1", 150, 2)]
    [InlineData("10.000000", 0, 0)]
    [InlineData("10", 5, 500)]
    [InlineData("1.000001", 500, 500)]
    public void AcceptedPrecisionAndFloorReachActualHit(string factor, int damage, int expected)
    {
        var hit = HitFromJson(factor, damage);
        Assert.Equal(expected, Assert.Single(hit.Events, e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(1000 - expected, hit.State.Fighter(1).Health);
    }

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

    [Theory]
    [InlineData("0")]
    [InlineData("0.099999")]
    [InlineData("0.099999999999999999999999999999999999999")]
    [InlineData("0.1000001")]
    [InlineData("10.000001")]
    [InlineData("10.00000000000000000000000000000000000001")]
    [InlineData("2147.483647")]
    public void OutsideBalanceRangeOrPrecisionReportsTheExactField(string token)
    {
        foreach (string key in new[] { "outgoingDamageMultiplier", "incomingDamageMultiplier" })
        {
            var error = Assert.Throws<FighterDataException>(() =>
                FighterDataLoader.Load(Form("Ember", $"\"{key}\":{token},")));
            Assert.Equal(key, error.FieldPath);
            Assert.Contains("0.10..10.0", error.Reason);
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
        foreach (decimal bad in new[] { 0m, 0.099999m, 1.0000001m, 10.000001m, 2147.483647m })
        {
            Assert.Throws<ArgumentOutOfRangeException>("outgoingDamageMultiplier",
                () => new FighterDefinition("A", [], [], outgoingDamageMultiplier: bad));
            Assert.Throws<ArgumentOutOfRangeException>("incomingDamageMultiplier",
                () => new FighterDefinition("B", [], [], incomingDamageMultiplier: bad));
        }
    }

    [Fact]
    public void FinalRoundingIsOnceAndCheckedEvenForExtremeCombinations()
    {
        var extreme = FighterDataLoader.Load(Form("Ember",
            "\"outgoingDamageMultiplier\":10, \"incomingDamageMultiplier\":1e-1,"));
        var other = new FighterDefinition("Other", [], [], outgoingDamageMultiplier: 0.10m, incomingDamageMultiplier: 10m);
        var roster = new FightRoster(extreme, other);
        Assert.Equal(50_000, roster.ScaleAttackDamage(0, 1, 500));
        Assert.Equal(2_147_483_600, roster.ScaleAttackDamage(0, 1, 21_474_836));
        Assert.Equal(int.MaxValue, roster.ScaleAttackDamage(0, 1, 21_474_837));
        Assert.Equal(int.MaxValue, roster.ScaleAttackDamage(0, 1, int.MaxValue));
        Assert.Equal(21_474_836, roster.ScaleAttackDamage(1, 0, int.MaxValue));
        Assert.Equal(1, roster.ScaleAttackDamage(1, 0, 1));
        Assert.Equal(0, roster.ScaleAttackDamage(1, 0, 0));
        Assert.Equal(100, roster.ScaleAttackDamage(0, 0, 100)); // self damage bypasses balance
        Assert.Throws<ArgumentOutOfRangeException>(() => roster.ScaleAttackDamage(1, 0, -1));
        var mirror = new FighterDefinition("Mirror", [], [], outgoingDamageMultiplier: 0.5m, incomingDamageMultiplier: 1.5m);
        var duel = new FightRoster(mirror, mirror);
        Assert.Equal(2, duel.ScaleAttackDamage(0, 1, 2)); // 1.5 rounds up
        Assert.Equal(2, duel.ScaleAttackDamage(1, 0, 3)); // 2.25, not round(1.5) × 1.5
        Assert.Equal(int.MaxValue, FightRoster.CreateEmpty().ScaleAttackDamage(1, 0, int.MaxValue));
    }
}
