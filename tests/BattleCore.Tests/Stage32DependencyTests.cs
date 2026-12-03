using NewKOF.BattleCore.Combat;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>Dependency evidence, not acceptance of an implemented strong Tackle.</summary>
public sealed class Stage32DependencyTests
{
    [Fact]
    public void NativeStrongFlightGroundTouchIsNowRepresentable()
    {
        // Signed whiff F56: State1210, time52 (controller tick51), Y=0, StateType=A,
        // velocityY=10.5 downward. F57 is the independent State1215 entry.
        var flight = new MoveAirMotion(9, 52, 6,
            NewKOF.BattleCore.Numerics.FixedPoint.FromFraction(21, 2),
            NewKOF.BattleCore.Numerics.FixedPoint.FromFraction(1, 2),
            NewKOF.BattleCore.Numerics.FixedPoint.FromFraction(9, 10));
        Assert.True(flight.InFlight(51));
        Assert.False(flight.InFlight(52));
        var nativeBoundary = NewKOF.BattleCore.State.FighterState.Create(0, 1000, 0,
            NewKOF.BattleCore.State.Facing.Right) with {
            LogicState = FighterLogicState.Recovery, MoveId = "NativeStrongBoundary",
            MoveStartedFrame = 0, MoveElapsedFrames = 51, PhaseRemainingFrames = 17,
            PositionY = 0, VelocityY = NewKOF.BattleCore.Numerics.FixedPoint.FromFraction(-21, 2),
            AuthoredAirMotion = true };
        nativeBoundary.Validate();
        Assert.True(nativeBoundary.IsAirborne);
    }

    [Fact]
    public void ContactTimeVarianceCannotReplaceNativeRetainedHitDefOperands()
    {
        // Pinned native late-contact probe: HitDef last evaluated with variance 0;
        // first contact at F33 has variance 1, divisor 1, counter 0, target not hit yet.
        var rules = new DynamicDamageRules(new DamageRatio(1923, 200), new DamageRatio(4, 5),
            DamageRatio.One, new DamageRatio(97, 100), varianceMaximum: 2, counterGraceTicks: 2);
        var attack = new DynamicAttackDamage(10, 10, useContactDivisor: true);
        var atContact = new DamageScriptState(1337, Variance: 1, ContactDivisor: 1);
        int computedNow = rules.Compute(attack, atContact, rules, defenderInHitReaction: false);
        int retainedOperands = rules.Compute(attack, atContact with { Variance = 0 }, rules,
            defenderInHitReaction: false);

        Assert.Equal(69, computedNow);
        Assert.Equal(77, retainedOperands); // Original F34 HP decrement, from raw HitDef 96.
        Assert.NotEqual(retainedOperands, computedNow);
    }
}
