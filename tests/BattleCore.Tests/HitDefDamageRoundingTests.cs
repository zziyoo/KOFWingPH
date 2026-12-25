using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Match;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class HitDefDamageRoundingTests
{
    private static DynamicDamageRules Rules(HitDefDamageRounding rounding, DamageRatio? attack = null) => new(
        new DamageRatio(1000, 145), attack ?? DamageRatio.One, DamageRatio.One, DamageRatio.One,
        0, 10, false, rounding);

    private static readonly DamageScriptState Normal = new(1);
    private static readonly DamageScriptState Counter = new(1, CounterAge: 1);

    [Fact]
    public void CeilRoundingHappensAtTheSourceExpressionBeforeDefenderModifiers()
    {
        DynamicDamageRules rules = Rules(HitDefDamageRounding.Ceil);
        var fiveC = new DynamicAttackDamage(18, 21, false, false);
        Assert.Equal(125, rules.ComputeMelee(fiveC, Normal, null, false));
        Assert.Equal(145, rules.ComputeMelee(fiveC, Counter, null, false));

        var fiveA = new DynamicAttackDamage(8, 10, false, false);
        Assert.Equal(56, rules.ComputeMelee(fiveA, Normal, null, false));
        Assert.Equal(69, rules.ComputeMelee(fiveA, Counter, null, false));

        var fiveD = new DynamicAttackDamage(17, 19, false, false);
        Assert.Equal(118, rules.ComputeMelee(fiveD, Normal, null, false));
        Assert.Equal(132, rules.ComputeMelee(fiveD, Counter, null, false));

        var three = new DynamicAttackDamage(13, 13, false, false);
        Assert.Equal(90, rules.ComputeMelee(three, Normal, null, false));
    }

    [Fact]
    public void ZeroDamageStaysZeroAndModeMultiplierIsInsideCeil()
    {
        DynamicDamageRules ceil = Rules(HitDefDamageRounding.Ceil);
        var zero = new DynamicAttackDamage(0, 0, false, false);
        Assert.Equal(0, ceil.ComputeMelee(zero, Normal, null, false));
        Assert.Equal(0, ceil.ComputeMelee(zero, Counter, null, false));
        Assert.Equal(0, ceil.ComputeMelee(zero, Normal, null, true));

        DynamicDamageRules ceilMode = Rules(HitDefDamageRounding.Ceil, new DamageRatio(5, 4));
        var fiveC = new DynamicAttackDamage(18, 21, false, false);
        Assert.Equal(156, ceilMode.ComputeMelee(fiveC, Normal, null, false));
        Assert.Equal(182, ceilMode.ComputeMelee(fiveC, Counter, null, false));

        // Legacy keeps the historical floor-then-nearest order with the same fractions.
        DynamicDamageRules legacyMode = Rules(HitDefDamageRounding.Legacy, new DamageRatio(5, 4));
        Assert.Equal(155, legacyMode.ComputeMelee(fiveC, Normal, null, false));
    }

    [Fact]
    public void DefenderDefenseAndHitstunModifiersApplyAfterCeil()
    {
        DynamicDamageRules attacker = Rules(HitDefDamageRounding.Ceil);
        DynamicDamageRules defender = new(DamageRatio.One, DamageRatio.One, new DamageRatio(1, 2),
            new DamageRatio(3, 4), 0, 10);
        var fiveC = new DynamicAttackDamage(18, 21, false, false);
        Assert.Equal(63, attacker.ComputeMelee(fiveC, Normal, defender, defenderInHitReaction: false));
        Assert.Equal(47, attacker.ComputeMelee(fiveC, Normal, defender, defenderInHitReaction: true));
        Assert.Equal(73, attacker.ComputeMelee(fiveC, Counter, defender, defenderInHitReaction: false));
    }

    [Fact]
    public void LegacyThrowAndProjectilePathsKeepExistingOrderInBothModes()
    {
        var attack = new DynamicAttackDamage(18, 21, false, false);
        DynamicDamageRules legacy = Rules(HitDefDamageRounding.Legacy);
        DynamicDamageRules hitDefCeil = Rules(HitDefDamageRounding.Ceil);
        DynamicDamageRules throwCeil = new(new DamageRatio(1000, 145), DamageRatio.One, DamageRatio.One,
            DamageRatio.One, 0, 10, false, HitDefDamageRounding.Legacy, ThrowDamageRounding.Ceil);
        DynamicDamageRules bothCeil = new(new DamageRatio(1000, 145), DamageRatio.One, DamageRatio.One,
            DamageRatio.One, 0, 10, false, HitDefDamageRounding.Ceil, ThrowDamageRounding.Ceil);

        // Projectile paths keep EvaluatePayload/ApplyPayload: floor then nearest.
        Assert.Equal(124, legacy.EvaluatePayload(attack, Normal));
        Assert.Equal(124, hitDefCeil.EvaluatePayload(attack, Normal));
        Assert.Equal(124, bothCeil.EvaluatePayload(attack, Normal));
        Assert.Equal(124, hitDefCeil.ApplyPayload(124, null, false));

        // Throw rounding is independent: HitDef Ceil alone must not change TargetLifeAdd rounding.
        var throwDamage = new DynamicAttackDamage(27, 27, false, false);
        Assert.Equal(186, legacy.EvaluateThrowPayload(throwDamage, Normal));
        Assert.Equal(186, hitDefCeil.EvaluateThrowPayload(throwDamage, Normal));
        Assert.Equal(187, throwCeil.EvaluateThrowPayload(throwDamage, Normal));
        Assert.Equal(187, bothCeil.EvaluateThrowPayload(throwDamage, Normal));
        Assert.Equal(187, throwCeil.ApplyThrowPayload(187, null));
        // Conversely, Throw Ceil alone must not change melee HitDef rounding.
        Assert.Equal(124, throwCeil.EvaluateMeleePayload(attack, Normal));
        Assert.Equal(125, bothCeil.EvaluateMeleePayload(attack, Normal));
    }

    [Fact]
    public void JsonLoaderValidationAndAuthoringExposeHitDefRounding()
    {
        string ceilJson = MinimalJson(", \"hitDefRounding\": \"ceil\"");
        FighterDataResult loaded = FighterDataLoader.LoadDocument(ceilJson, "fighters/ceil.json");
        Assert.Equal(HitDefDamageRounding.Ceil, loaded.Definition.DamageRules!.HitDefRounding);
        Assert.Equal(ThrowDamageRounding.Legacy, loaded.Definition.DamageRules.ThrowRounding);
        Assert.Equal((1000, 145), (loaded.Definition.DamageRules.BaseScale.Numerator,
            loaded.Definition.DamageRules.BaseScale.Denominator));

        AuthoringLoadResult authoring = FighterAuthoring.Load(ceilJson, "fighters/ceil.json");
        Assert.True(authoring.Ok, authoring.Diagnostic?.Reason);
        AuthoringDamageRules rules = Assert.IsType<AuthoringDamageRules>(authoring.View!.DamageRules);
        Assert.Equal("Ceil", rules.HitDefRounding);
        Assert.Equal("Legacy", rules.ThrowRounding);
        Assert.Equal(1000.0 / 145, rules.BaseScale, 6);
        Assert.Contains("\"hitDefRounding\":\"Ceil\"", authoring.View.ToJson());

        var row = Assert.Single(MoveListBuilder.BuildRows(new FightRoster(loaded.Definition, loaded.Definition), 0));
        Assert.Equal("Ceil", row.HitDefRounding);
        Assert.Equal("Legacy", row.ThrowRounding);

        string throwJson = MinimalJson(", \"hitDefRounding\": \"ceil\", \"throwRounding\": \"ceil\"");
        FighterDataResult throwLoaded = FighterDataLoader.LoadDocument(throwJson, "fighters/throw-ceil.json");
        Assert.Equal(HitDefDamageRounding.Ceil, throwLoaded.Definition.DamageRules!.HitDefRounding);
        Assert.Equal(ThrowDamageRounding.Ceil, throwLoaded.Definition.DamageRules.ThrowRounding);
        AuthoringLoadResult throwAuthoring = FighterAuthoring.Load(throwJson, "fighters/throw-ceil.json");
        Assert.Equal("Ceil", throwAuthoring.View!.DamageRules!.ThrowRounding);
        Assert.Equal("Ceil", Assert.Single(MoveListBuilder.BuildRows(
            new FightRoster(throwLoaded.Definition, throwLoaded.Definition), 0)).ThrowRounding);

        string legacyJson = MinimalJson(string.Empty);
        FighterDefinition legacy = FighterDataLoader.Load(legacyJson, "fighters/legacy.json");
        Assert.Equal(HitDefDamageRounding.Legacy, legacy.DamageRules!.HitDefRounding);
        Assert.Equal(ThrowDamageRounding.Legacy, legacy.DamageRules.ThrowRounding);
        Assert.Equal("Legacy", FighterAuthoring.Load(legacyJson).View!.DamageRules!.HitDefRounding);
        Assert.Equal("Legacy", FighterAuthoring.Load(legacyJson).View!.DamageRules!.ThrowRounding);

        string badJson = MinimalJson(", \"hitDefRounding\": \"round\"");
        FighterDataException error = Assert.Throws<FighterDataException>(
            () => FighterDataLoader.LoadDocument(badJson, "fighters/bad.json"));
        Assert.Contains("hitDefRounding", error.FieldPath);

        string badThrowJson = MinimalJson(", \"throwRounding\": \"nearest\"");
        FighterDataException throwError = Assert.Throws<FighterDataException>(
            () => FighterDataLoader.LoadDocument(badThrowJson, "fighters/bad-throw.json"));
        Assert.Contains("throwRounding", throwError.FieldPath);
    }

    private static string MinimalJson(string roundingField) => $$"""
        {
          "schemaVersion": 2, "fighterId": "RoundingProbe", "displayName": "取整测试",
          "damageRules": {
            "baseScale": {"numerator": 1000, "denominator": 145},
            "attackMultiplier": {"numerator": 1, "denominator": 1},
            "defenseMultiplier": {"numerator": 1, "denominator": 1},
            "hitstunDefenseMultiplier": {"numerator": 1, "denominator": 1},
            "varianceMaximum": 0, "counterGraceTicks": 10, "counterAirAttacks": true{{roundingField}}
          },
          "movement": {
            "walkForwardSpeed": {"numerator": 2, "denominator": 1},
            "walkBackwardSpeed": {"numerator": 3, "denominator": 2},
            "preJumpFrames": {"numerator": 3, "denominator": 1},
            "shortHopInitialVelocity": {"numerator": 4, "denominator": 1},
            "highJumpInitialVelocity": {"numerator": 13, "denominator": 2},
            "jumpGravity": {"numerator": 1, "denominator": 2},
            "horizontalJumpSpeed": {"numerator": 3, "denominator": 1}
          },
          "commands": [{
            "commandId": "5A", "directions": [], "buttons": ["LightPunch"],
            "maxSequenceFrames": 20, "buttonToleranceFrames": 3, "priority": 5,
            "bufferLifetimeFrames": 8, "chargeHoldFrames": 0, "chargeReleaseToleranceFrames": 3
          }],
          "moves": [{
            "moveId": "Probe5A", "commandId": "5A", "allowedFrom": "Standing",
            "startupFrames": 2, "activeFrames": 2, "recoveryFrames": 4,
            "attacks": [], "cancels": [], "throws": [], "projectiles": []
          }]
        }
        """;
}
