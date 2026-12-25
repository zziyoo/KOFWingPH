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
/// State 260/265 幻魔刻翔 routing is implemented (shared 6A command, cancelOnly 265,
/// guard.velocity default).  Remaining source capabilities (260 downward ground bounce,
/// var(9), Width(edge), AttackDist, priority) stay pinned as blocked, never faked.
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
        Assert.Equal(21, fighter.Moves.Count);
        Assert.Equal([19], m260.Attacks[0].RetainedHitDef!.Ticks);
        Assert.Equal([13], m265.Attacks[0].RetainedHitDef!.Ticks);
        Assert.Equal((18, 21), (m260.Attacks[0].DynamicDamage!.NormalBase, m260.Attacks[0].DynamicDamage!.CounterBase));
        Assert.Equal((13, 16), (m265.Attacks[0].DynamicDamage!.NormalBase, m265.Attacks[0].DynamicDamage!.CounterBase));
        // 260 ground bounce (downward y + bounce sequence) and var(9) are not faked.
        Assert.Equal(0, m260.Attacks[0].GroundKnockback.ToDouble());
        Assert.Equal(0, m260.Attacks[0].LaunchVelocityY.ToDouble());
        Assert.False(m260.Attacks[0].GuardVelocityDefaultsToGround);
        Assert.Equal(10.35, m260.Attacks[0].BlockKnockback.ToDouble(), 3);
        // 265 ground.velocity x is representable; omitted guard.velocity defaults to ground x.
        Assert.Equal(10.35, m265.Attacks[0].GroundKnockback.ToDouble(), 3);
        Assert.Equal(0, m265.Attacks[0].BlockKnockback.ToDouble());
        Assert.True(m265.Attacks[0].GuardVelocityDefaultsToGround);
        Assert.Equal(10.35, m265.Attacks[0].EffectiveBlockKnockback.ToDouble(), 3);
        // Width(edge), AttackDist and priority remain unmodeled (no fabricated fields).
        Assert.Null(typeof(AttackDefinition).GetProperty("Priority"));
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
        AuthoringLoadResult loaded = FighterAuthoring.Load(File.ReadAllText(path), path);
        Assert.True(loaded.Ok, loaded.Diagnostic?.Reason);
        AuthoringMove m260 = loaded.View!.FindMove("CloneZero2000Special260")!;
        AuthoringMove m265 = loaded.View.FindMove("CloneZero2000Special265")!;
        Assert.False(m260.CancelOnly);
        Assert.True(m265.CancelOnly);
        Assert.False(m260.Attacks[0].GuardVelocityDefaultsToGround);
        Assert.True(m265.Attacks[0].GuardVelocityDefaultsToGround);
        var rows = MoveListBuilder.BuildRows(new FightRoster(Zero(), Zero()), 0);
        Assert.Contains(rows, row => row.Move.MoveId == "CloneZero2000Special265" && row.CancelOnly);
        Assert.Contains(rows, row => row.Move.MoveId == "CloneZero2000Special260" && !row.CancelOnly);
    }

    [Fact]
    public void State260NeedsDownwardGroundVelocityAndGroundBounceReaction()
    {
        // Native State 260 ground hit: P2 5000 -> 5030(y=20) -> 5050(y=41.1) -> 5100 -> 5101 -> 5110 -> 5120,
        // 94 frames from hit to neutral.  AttackDefinition only accepts non-negative launch magnitudes;
        // DiveSlam additionally requires launchOnAirborneOnly (air-only), so no ground slam exists.
        Assert.Throws<ArgumentOutOfRangeException>(() => new AttackDefinition(
            FixedPoint.FromInt(30), FixedPoint.FromInt(50), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
            firstActiveFrame: 0, lastActiveFrame: 0, AttackHeight.Mid, damage: 10, hitstunFrames: 10,
            blockstunFrames: 10, hitstopFrames: 0, launchVelocityY: FixedPoint.FromInt(-20)));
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
