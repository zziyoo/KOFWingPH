using NewKOF.BattleCore.Simulation;
using Xunit;
using PrivateTheory = NewKOF.BattleCore.Tests.SourceMotionHelpersTests.PrivateTheoryAttribute;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceMotionContactTests
{
    private static readonly Lazy<SourceMotionProgram> Program = new(() => {
        byte[] Read(string variable) => File.ReadAllBytes(Environment.GetEnvironmentVariable(variable)!);
        var intro = SourceIntroProgram.Link(Read("NEWKOF_S0_PROGRAM"), true);
        return SourceMotionProgram.Link(Read("NEWKOF_S1_PROGRAM"), intro, true);
    });

    private static readonly BattleContact Strike = new("S", Guard: true, Unguardable: false,
        AlreadyHit: false, AlreadyGuarded: false, High: true, Low: false, Air: false,
        Life: 1500, Damage: 56, Chip: 3, Kill: true, GuardKill: true, NoKO: false,
        NoGuardKO: false, Attack: 1, Defence: 1, Bounded: true);

    [PrivateTheory]
    [InlineData("S", true, false, false, true)]
    [InlineData("S", false, true, false, false)]
    [InlineData("C", false, true, false, true)]
    [InlineData("C", true, false, false, false)]
    [InlineData("C", true, true, false, true)]
    [InlineData("A", true, true, false, false)]
    [InlineData("A", false, false, true, true)]
    [InlineData("L", true, true, true, false)]
    public void GuardRequiresCorrectPostureAndEligibility(string kind, bool high, bool low, bool air, bool match)
    {
        var c = Strike with { Kind = kind, High = high, Low = low, Air = air };
        var expected = new ContactResult(match, match, match ? 3 : 56);
        var hit = new ContactResult(false, false, 56);
        var program = Program.Value;
        Assert.Equal(expected, program.Resolve(c));
        Assert.Equal(hit, program.Resolve(c with { Guard = false }));
        Assert.Equal(hit, program.Resolve(c with { Unguardable = true }));
        Assert.Equal(hit, program.Resolve(c with { AlreadyHit = true }));
        Assert.Equal(expected, program.Resolve(c with { AlreadyHit = true, AlreadyGuarded = true }));
    }

    [PrivateTheory]
    [InlineData(true, 5)]
    [InlineData(false, 56)]
    public void GuardKoUsesGuardKillEvenWhenItFallsThroughToHitDamage(bool bounded, int amount)
    {
        var c = Strike with { Life = 5, Chip = 5, Kill = false, Bounded = bounded };
        var program = Program.Value;
        Assert.Equal(new ContactResult(true, false, amount), program.Resolve(c));
        Assert.Equal(new ContactResult(false, false, 4), program.Resolve(c with { Guard = false }));
        Assert.Equal(new ContactResult(true, true, 4), program.Resolve(c with { GuardKill = false }));
        Assert.Equal(new ContactResult(true, true, 5), program.Resolve(c with { NoKO = true }));
        Assert.Equal(new ContactResult(true, true, 5), program.Resolve(c with { NoGuardKO = true }));
        Assert.Equal(new ContactResult(true, true, 4), program.Resolve(c with { Chip = 4 }));
        Assert.Equal(new ContactResult(true, true, 0), program.Resolve(c with { Chip = 0 }));
    }

    [PrivateTheory]
    [InlineData(0, 1f, 1.0, 0)]
    [InlineData(56, 0f, 0.0, 0)]
    [InlineData(1, 0.01f, 100.0, 1)]
    [InlineData(5, 1f, 2.0, 3)]
    [InlineData(56, 1f, 0.96, 58)]
    [InlineData(56, 1.25f, 0.80, 88)]
    [InlineData(int.MaxValue, 2f, 1.0, int.MaxValue)]
    public void DamageUsesDoublePrecisionAndRoundsHalvesAwayFromZero(int raw, float attack,
        double defence, int scaled)
    {
        var c = Strike with { Damage = raw, Chip = raw, Attack = attack, Defence = defence, Bounded = false };
        var program = Program.Value;
        Assert.Equal(new ContactResult(false, false, scaled), program.Resolve(c with { Guard = false }));
        Assert.Equal(new ContactResult(true, true, scaled), program.Resolve(c with { NoGuardKO = true }));
    }

    [PrivateTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void NonKillingDamageDoesNotHealOrBecomeNegative(bool guard)
    {
        var c = Strike with { Life = 0, Kill = false, GuardKill = false, Guard = guard };
        var program = Program.Value;
        Assert.Equal(0, program.Resolve(c).Amount);
        Assert.Equal(0, program.Resolve(c with { Life = 1 }).Amount);
        foreach (var invalid in new[] {
            c with { Life = -1 }, c with { Damage = -1 }, c with { Chip = -1 },
            c with { Attack = float.NaN }, c with { Defence = double.PositiveInfinity },
            c with { Attack = -1 }, c with { Defence = -1 }, c with { Kind = "?" }
        }) Assert.Throws<ArgumentException>(() => program.Resolve(invalid));
    }

    [PrivateTheory]
    [InlineData("S", 150, 5000)]
    [InlineData("C", 152, 5010)]
    [InlineData("A", 154, 5020)]
    public void GuardPrecedesTripAndForceFlags(string kind, int guard, int hurt)
    {
        var program = Program.Value;
        var q = new BattleReaction(kind, kind != "A", false, false, false, false, false);
        Assert.Equal(hurt, program.React(q));
        Assert.Equal(5070, program.React(q with { Trip = true, Lethal = true }));
        Assert.Equal(guard, program.React(q with { Guarded = true, Trip = true,
            ForceStand = true, ForceCrouch = true }));
    }

    [PrivateTheory]
    [InlineData("L", true, true, false, false, false, 5080)]
    [InlineData("L", false, true, false, false, false, 5070)]
    [InlineData("L", false, false, false, false, false, 5020)]
    [InlineData("C", true, false, false, true, false, 5000)]
    [InlineData("C", true, false, true, false, false, 5000)]
    [InlineData("S", true, false, false, false, true, 5010)]
    [InlineData("S", true, false, true, false, true, 5000)]
    [InlineData("A", false, false, true, true, true, 5020)]
    public void ReactionUsesCurrentPostureAndCrouchingKoRule(string kind, bool grounded, bool trip,
        bool lethal, bool stand, bool crouch, int expected)
    {
        var q = new BattleReaction(kind, grounded, trip, false, lethal, stand, crouch);
        Assert.Equal(expected, Program.Value.React(q));
    }
}
