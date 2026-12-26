using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// State 260/265 幻魔刻翔 routing, cancelOnly, guard.velocity default and the 260 ground slam
/// reaction are implemented. Remaining source capabilities (var(9), Width(edge), AttackDist,
/// HitDef priority) stay pinned as blocked, never faked.
/// </summary>
public sealed class CloneZeroSpecialBlockersTests
{
    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json")),
        "CloneZero2000");

    private static AttackDefinition Strike() => new(
        FixedPoint.FromInt(45), FixedPoint.FromInt(60), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
        firstActiveFrame: 0, lastActiveFrame: 3, AttackHeight.Mid, damage: 10, hitstunFrames: 20,
        blockstunFrames: 10, hitstopFrames: 0);

    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits p1, InputBits p2 = InputBits.None) =>
        sim.Step(state, new FrameInput(state.Frame, p1, p2)).State;

    [Fact]
    public void State260And265RoutingIsImplementedWithoutFakingBlockedPieces()
    {
        FighterDefinition fighter = Zero();
        MoveDefinition m260 = fighter.FindMoveById("CloneZero2000Special260")!;
        MoveDefinition m265 = fighter.FindMoveById("CloneZero2000Special265")!;
        Assert.False(m260.CancelOnly);
        Assert.True(m265.CancelOnly);
        Assert.False(m265.IsFollowUp);
        Assert.Equal(["CloneZero2000Special260"], fighter.FindMoves("6A").Select(m => m.MoveId));
        Assert.Equal(["CloneZero2000Special260", "CloneZero2000Special265"],
            fighter.FindCancelMoves("6A").Select(m => m.MoveId));
        Assert.Equal(27, fighter.Moves.Count);
        Assert.Equal([19], m260.Attacks[0].RetainedHitDef!.Ticks);
        Assert.Equal([13], m265.Attacks[0].RetainedHitDef!.Ticks);
        Assert.Equal((18, 21), (m260.Attacks[0].DynamicDamage!.NormalBase, m260.Attacks[0].DynamicDamage!.CounterBase));
        Assert.Equal((13, 16), (m265.Attacks[0].DynamicDamage!.NormalBase, m265.Attacks[0].DynamicDamage!.CounterBase));
        // 260 ground slam: downward launch magnitude, signed air x override, ground slam profile.
        AttackDefinition hit260 = m260.Attacks[0];
        Assert.Equal(0, hit260.GroundKnockback.ToDouble());
        Assert.Equal(20.0 / 17.0, hit260.LaunchVelocityX.ToDouble(), 4);
        Assert.Equal(-2, hit260.AirLaunchVelocityX!.Value.ToDouble(), 4);
        Assert.Equal(20, hit260.LaunchVelocityY.ToDouble());
        Assert.Equal(0.55, hit260.LaunchGravity!.Value.ToDouble(), 4);
        Assert.Equal((30, 27), (hit260.KnockdownFrames, hit260.WakeupFrames));
        Assert.True(hit260.ForceKnockdown);
        Assert.False(hit260.LaunchOnAirborneOnly);
        Assert.Null(hit260.LaunchReaction!.DiveSlam);
        LaunchGroundSlam slam = hit260.LaunchReaction!.GroundSlam!;
        Assert.Equal(20, slam.BounceStartDepth.ToDouble());
        Assert.Equal(12, slam.BounceEndDepth.ToDouble());
        Assert.Equal(0.75, slam.ImpactHorizontalRetention.ToDouble(), 4);
        Assert.Equal(0.85, slam.LyingHorizontalRetention.ToDouble(), 4);
        Assert.Equal(4, hit260.LaunchReaction!.ImpactFrames);
        Assert.Equal(30, hit260.LaunchReaction!.LieDownFrames);
        Assert.Equal(3, hit260.LaunchReaction!.LieImpactFrames);
        Assert.Equal(27, hit260.LaunchReaction!.WakeupFrames);
        Assert.False(hit260.GuardVelocityDefaultsToGround);
        Assert.Equal(10.35, hit260.BlockKnockback.ToDouble(), 3);
        Assert.Equal((10, 11), (hit260.HitstopByOutcome!.Value.Hit.AttackerFrames,
            hit260.HitstopByOutcome!.Value.Hit.DefenderFrames));
        Assert.Equal((10, 9), (hit260.HitstopByOutcome!.Value.Block.AttackerFrames,
            hit260.HitstopByOutcome!.Value.Block.DefenderFrames));
        Assert.Equal(18, hit260.BlockstunFrames);
        // 265 ground.velocity x is representable; omitted guard.velocity defaults to ground x.
        Assert.Equal(10.35, m265.Attacks[0].GroundKnockback.ToDouble(), 3);
        Assert.Equal(0, m265.Attacks[0].BlockKnockback.ToDouble());
        Assert.True(m265.Attacks[0].GuardVelocityDefaultsToGround);
        Assert.Equal(10.35, m265.Attacks[0].EffectiveBlockKnockback.ToDouble(), 3);
        Assert.Equal(19, m265.Attacks[0].HitstunFrames);
        Assert.Equal(18, m265.Attacks[0].BlockstunFrames);
        Assert.Null(m265.Attacks[0].LaunchReaction);
        // var(9), Width(edge), AttackDist and priority remain unmodeled (no fabricated fields).
        Assert.Null(typeof(AttackDefinition).GetProperty("Priority"));
        Assert.Null(typeof(FighterDefinition).GetProperty("WidthEdge"));
    }

    [Fact]
    public void NeutralSixAEntersState260()
    {
        // Native Ikemen neutral forward+LP enters State 260 (native-probe special260_hit).
        FighterDefinition fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[] {
            FighterState.Create(0, 1000, -30, Facing.Right),
            FighterState.Create(1, 1000, 30, Facing.Left) }, BattleState.CreateDefault().StateVersion);
        state = Step(sim, state, InputBits.Right | InputBits.LightPunch);
        Assert.Equal("CloneZero2000Special260", state.Fighter(0).MoveId);
    }

    [Fact]
    public void AuthoringAndMoveListExposeCancelOnlyAndGuardVelocityDefault()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json");
        AuthoringLoadResult loaded = FighterAuthoring.Load(File.ReadAllText(path));
        Assert.True(loaded.Ok, loaded.Diagnostic?.Reason);
        AuthoringMove m260 = loaded.View!.FindMove("CloneZero2000Special260")!;
        AuthoringMove m265 = loaded.View.FindMove("CloneZero2000Special265")!;
        Assert.False(m260.CancelOnly);
        Assert.True(m265.CancelOnly);
        Assert.False(m260.Attacks[0].GuardVelocityDefaultsToGround);
        Assert.True(m265.Attacks[0].GuardVelocityDefaultsToGround);
        Assert.Equal(-2, m260.Attacks[0].AirLaunchVelocityX);
        Assert.Equal(20, m260.Attacks[0].LaunchReaction!.GroundSlamBounceStartDepth);
        Assert.Equal(12, m260.Attacks[0].LaunchReaction!.GroundSlamBounceEndDepth);
        var rows = MoveListBuilder.BuildRows(new FightRoster(Zero(), Zero()), 0);
        Assert.Contains(rows, row => row.Move.MoveId == "CloneZero2000Special265" && row.CancelOnly);
        Assert.Contains(rows, row => row.Move.MoveId == "CloneZero2000Special260" && !row.CancelOnly);
    }

    [Fact]
    public void GroundSlamOptInValidationPinsUnsupportedCombinations()
    {
        // Negative downward launch magnitude remains rejected (direction comes from GroundSlam).
        Assert.Throws<ArgumentOutOfRangeException>(() => new AttackDefinition(
            FixedPoint.FromInt(30), FixedPoint.FromInt(50), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
            firstActiveFrame: 0, lastActiveFrame: 0, AttackHeight.Mid, damage: 10, hitstunFrames: 10,
            blockstunFrames: 10, hitstopFrames: 0, launchVelocityY: FixedPoint.FromInt(-20)));
        var slam = new LaunchGroundSlam(FixedPoint.FromInt(20), FixedPoint.FromInt(12),
            FixedPoint.FromFraction(3, 4), FixedPoint.FromFraction(17, 20));
        var profile = new LaunchReactionProfile(
            impactFrames: 4, bounceHorizontalRetention: FixedPoint.Zero,
            bounceVerticalVelocity: FixedPoint.FromFraction(9, 2), bounceGravity: FixedPoint.FromFraction(2, 5),
            lieDownFrames: 30, wakeupFrames: 27, riseFrames: 1, lieImpactFrames: 3,
            transitionGravitySteps: 2, groundSlam: slam);
        // GroundSlam conflicts with StartInFall, DiveSlam and Slide.
        Assert.Throws<ArgumentException>(() => new LaunchReactionProfile(
            4, FixedPoint.Zero, FixedPoint.FromFraction(9, 2), FixedPoint.FromFraction(2, 5),
            30, 27, 1, 3, 2, startInFall: true, groundSlam: slam));
        Assert.Throws<ArgumentException>(() => new LaunchReactionProfile(
            4, FixedPoint.Zero, FixedPoint.FromFraction(9, 2), FixedPoint.FromFraction(2, 5),
            30, 27, 1, 3, 2, startInFall: true, diveSlam: new LaunchDiveSlam(FixedPoint.One), groundSlam: slam));
        // GroundSlam requires forceKnockdown and must not be air-only.
        Assert.Throws<ArgumentException>(() => new AttackDefinition(
            FixedPoint.FromInt(30), FixedPoint.FromInt(50), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
            firstActiveFrame: 0, lastActiveFrame: 0, AttackHeight.Mid, damage: 10, hitstunFrames: 10,
            blockstunFrames: 10, hitstopFrames: 0, launchVelocityY: FixedPoint.FromInt(20),
            knockdownFrames: 30, wakeupFrames: 27, launchGravity: FixedPoint.FromFraction(11, 20),
            launchReaction: profile));
        Assert.Throws<ArgumentException>(() => new AttackDefinition(
            FixedPoint.FromInt(30), FixedPoint.FromInt(50), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
            firstActiveFrame: 0, lastActiveFrame: 0, AttackHeight.Mid, damage: 10, hitstunFrames: 10,
            blockstunFrames: 10, hitstopFrames: 0, launchVelocityY: FixedPoint.FromInt(20),
            knockdownFrames: 30, wakeupFrames: 27, forceKnockdown: true,
            launchOnAirborneOnly: true, launchGravity: FixedPoint.FromFraction(11, 20),
            launchReaction: profile));
        // Existing air-only DiveSlam contract is unchanged.
        Assert.Throws<ArgumentException>(() => new AttackDefinition(
            FixedPoint.FromInt(30), FixedPoint.FromInt(50), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
            firstActiveFrame: 0, lastActiveFrame: 0, AttackHeight.Mid, damage: 10, hitstunFrames: 10,
            blockstunFrames: 10, hitstopFrames: 0, launchVelocityY: FixedPoint.FromInt(20),
            knockdownFrames: 5, launchOnAirborneOnly: false,
            launchReaction: new LaunchReactionProfile(
                impactFrames: 1, bounceHorizontalRetention: FixedPoint.One,
                bounceVerticalVelocity: FixedPoint.FromInt(5), bounceGravity: FixedPoint.FromInt(1),
                lieDownFrames: 4, wakeupFrames: 4, riseFrames: 1, lieImpactFrames: 1,
                transitionGravitySteps: 1, diveSlam: new LaunchDiveSlam(FixedPoint.One))));
    }
}
