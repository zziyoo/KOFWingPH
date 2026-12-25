using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CloneZeroGroundSlamTests
{
    private const string S260 = "CloneZero2000Special260";
    private static readonly double[] SlamY =
        [20, 16.3, 13, 10.1, 7.6, 5.5, 3.8, 2.5, 1.6, 1.1, 1.0, 1.3, 2.0, 3.1, 4.6, 6.5, 8.8, 11.5, 14.6];
    private const double GroundSlamX = 20.0 / 17.0;

    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json")),
        "CloneZero2000");

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events) Begin(
        int p1X = -70, int p2X = -30, bool p1Left = false)
    {
        var fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var p1 = FighterState.Create(0, 1000, p1X, p1Left ? Facing.Left : Facing.Right);
        var p2 = FighterState.Create(1, 1000, p2X, p1Left ? Facing.Right : Facing.Left);
        return (sim, new BattleState(0, [p1, p2], BattleState.CurrentStateVersion), new List<BattleEvent>());
    }

    private static BattleState Step(BattleSimulation sim, ref BattleState state, List<BattleEvent> events,
        InputBits p1, InputBits p2 = InputBits.None)
    {
        var result = sim.Step(state, new FrameInput(state.Frame, p1, p2));
        state = result.State;
        events.AddRange(result.Events);
        return state;
    }

    private static InputBits SixA(bool left = false) =>
        (left ? InputBits.Left : InputBits.Right) | InputBits.LightPunch;

    private static BattleState HitWith260(int p1X = -70, int p2X = -30, bool p1Left = false, bool wide = false)
    {
        var fighter = Zero();
        var stage = wide
            ? new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000), FixedPoint.Zero,
                FixedPoint.FromInt(30))
            : null;
        var sim = new BattleSimulation(new FightRoster(fighter, fighter), stage);
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, p1X, p1Left ? Facing.Left : Facing.Right),
            FighterState.Create(1, 1000, p2X, p1Left ? Facing.Right : Facing.Left)],
            BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, SixA(p1Left));
        Assert.Equal(S260, state.Fighter(0).MoveId);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 60)
            Step(sim, ref state, events, InputBits.None);
        var hit = Assert.Single(events, e => e.Type == BattleEventType.Hit);
        Assert.Equal(S260, hit.MoveId);
        Assert.Equal(125, hit.Amount);
        return state;
    }

    private static BattleState AssertGroundReaction(BattleState hitState, double expectedStartX, int direction,
        bool wide = false)
    {
        // Native contract: hit row at sourceFrame 25; 5000(12) -> 5030 -> 5050 ->
        // 5100(4) -> 5101(19) -> 5110(3+27) -> 5120(27) -> 0 at offset 94.
        Assert.Equal(FighterLogicState.Active, hitState.Fighter(0).LogicState);
        Assert.Equal(19, hitState.Fighter(0).MoveElapsedFrames);
        Assert.Equal(10, hitState.Fighter(0).HitstopRemainingFrames);
        FighterState p2 = hitState.Fighter(1);
        Assert.Equal(FighterLogicState.AirHitstun, p2.LogicState);
        Assert.Equal(LaunchReactionPhase.Shake, p2.LaunchReaction!.Value.Phase);
        Assert.Equal(0, p2.LaunchReaction!.Value.Ticks);
        Assert.NotNull(p2.LaunchReaction!.Value.Profile.GroundSlam);
        Assert.Equal(11, p2.HitstopRemainingFrames);
        Assert.Equal(0, p2.PositionY.ToDouble(), 6);
        Assert.Equal(expectedStartX, p2.PositionX.ToDouble(), 3);
        Assert.Equal(GroundSlamX * direction, p2.VelocityX.ToDouble(), 3);
        Assert.Equal(-20, p2.VelocityY.ToDouble(), 4);
        Assert.Equal(0, p2.StunRemainingFrames);

        double expectedX = expectedStartX;
        double lyingVx = GroundSlamX * 0.75;
        var stage = wide
            ? new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000), FixedPoint.Zero,
                FixedPoint.FromInt(30))
            : null;
        var sim = new BattleSimulation(new FightRoster(Zero(), Zero()), stage);
        var events = new List<BattleEvent>();
        var state = hitState;
        for (int offset = 0; offset <= 94; offset++)
        {
            p2 = state.Fighter(1);
            FighterState p1 = state.Fighter(0);
            LaunchReactionState? r = p2.LaunchReaction;
            if (offset <= 11)
            {
                Assert.Equal(LaunchReactionPhase.Shake, r?.Phase);
                Assert.Equal(0, r?.Ticks);
                Assert.Equal(FighterLogicState.AirHitstun, p2.LogicState);
                Assert.Equal(11 - offset, p2.HitstopRemainingFrames);
                Assert.Equal(0, p2.PositionY.ToDouble(), 6);
                Assert.Equal(19 + Math.Max(0, offset - 10), p1.MoveElapsedFrames);
                Assert.Equal(S260, p1.MoveId);
            }
            else if (offset == 12)
            {
                Assert.Equal(LaunchReactionPhase.Lift, r?.Phase);
                Assert.Equal(1, r?.Ticks);
                Assert.Equal(FighterLogicState.AirHitstun, p2.LogicState);
                Assert.Equal(-20, p2.PositionY.ToDouble(), 2);
                Assert.Equal(-20, p2.VelocityY.ToDouble(), 4);
                expectedX += direction * GroundSlamX;
                Assert.Equal(21, p1.MoveElapsedFrames);
            }
            else if (offset == 13)
            {
                Assert.Equal(LaunchReactionPhase.Fall, r?.Phase);
                Assert.Equal(1, r?.Ticks);
                Assert.Equal(FighterLogicState.AirHitstun, p2.LogicState);
                Assert.Equal(-41.1, p2.PositionY.ToDouble(), 2);
                Assert.Equal(-21.1, p2.VelocityY.ToDouble(), 4);
                expectedX += direction * GroundSlamX;
                Assert.Equal(22, p1.MoveElapsedFrames);
            }
            else if (offset <= 17)
            {
                Assert.Equal(LaunchReactionPhase.Impact, r?.Phase);
                Assert.Equal(offset - 13, r?.Ticks);
                Assert.Equal(FighterLogicState.Knockdown, p2.LogicState);
                Assert.Equal(0, p2.PositionY.ToDouble(), 6);
                Assert.Equal(0, p2.VelocityX.ToDouble(), 6);
                Assert.Equal(0, p2.VelocityY.ToDouble(), 6);
                Assert.Equal(18 - offset, p2.StunRemainingFrames);
                Assert.Equal(19 + offset - 10, p1.MoveElapsedFrames);
            }
            else if (offset <= 36)
            {
                Assert.Equal(LaunchReactionPhase.Bounce, r?.Phase);
                Assert.Equal(offset - 17, r?.Ticks);
                Assert.Equal(FighterLogicState.AirHitstun, p2.LogicState);
                Assert.Equal(offset == 36, r?.GroundCrossed);
                double expectedY = offset == 18 ? -20 : -SlamY[offset - 18];
                Assert.Equal(expectedY, p2.PositionY.ToDouble(), 2);
                double expectedVy = offset == 18 ? 4.1 : 4.1 - 0.4 * (offset - 18);
                Assert.Equal(expectedVy, p2.VelocityY.ToDouble(), 3);
                if (offset == 18)
                {
                    Assert.Equal(0, p2.VelocityX.ToDouble(), 6);
                }
                else
                {
                    expectedX += direction * GroundSlamX * 0.75;
                    Assert.Equal(GroundSlamX * 0.75 * direction, p2.VelocityX.ToDouble(), 3);
                }
            }
            else if (offset <= 39)
            {
                Assert.Equal(LaunchReactionPhase.LyingImpact, r?.Phase);
                Assert.Equal(offset - 36, r?.Ticks);
                Assert.Equal(FighterLogicState.Knockdown, p2.LogicState);
                Assert.Equal(0, p2.PositionY.ToDouble(), 6);
                Assert.Equal(30 - (offset - 37), p2.StunRemainingFrames);
                lyingVx *= 0.85;
                expectedX += direction * lyingVx;
                Assert.Equal(lyingVx * direction, p2.VelocityX.ToDouble(), 2);
            }
            else if (offset <= 66)
            {
                Assert.Equal(LaunchReactionPhase.Lying, r?.Phase);
                Assert.Equal(offset - 39, r?.Ticks);
                Assert.Equal(FighterLogicState.Knockdown, p2.LogicState);
                Assert.Equal(0, p2.PositionY.ToDouble(), 6);
                Assert.Equal(67 - offset, p2.StunRemainingFrames);
                lyingVx *= 0.85;
                expectedX += direction * lyingVx;
                Assert.Equal(lyingVx * direction, p2.VelocityX.ToDouble(), 2);
            }
            else if (offset <= 93)
            {
                Assert.Equal(LaunchReactionPhase.Wakeup, r?.Phase);
                Assert.Equal(offset - 66, r?.Ticks);
                Assert.Equal(FighterLogicState.Wakeup, p2.LogicState);
                Assert.Equal(0, p2.PositionY.ToDouble(), 6);
                Assert.Equal(0, p2.VelocityX.ToDouble(), 6);
                Assert.Equal(0, p2.VelocityY.ToDouble(), 6);
                Assert.Equal(94 - offset, p2.StunRemainingFrames);
            }
            else
            {
                Assert.Null(r);
                Assert.Equal(FighterLogicState.Standing, p2.LogicState);
                Assert.Equal(0, p2.StunRemainingFrames);
                Assert.Null(state.Fighter(0).MoveId);
                Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
                Assert.Equal(0, state.Fighter(0).MoveElapsedFrames);
            }
            if (offset < 94)
            {
                Assert.True(Math.Abs(p2.PositionX.ToDouble() - expectedX) <= 0.01,
                    $"offset {offset} x {p2.PositionX.ToDouble()} != {expectedX}");
                Step(sim, ref state, events, InputBits.None);
            }
        }
        // P1 returned to state 0 at hit offset 31 (native rel56), well before P2 wakeup ends.
        Assert.Null(state.Fighter(0).MoveId);
        return state;
    }

    [Fact]
    public void GroundHitFollowsNativeFrameByFrameTrajectoryAndHitPauseClock()
    {
        BattleState hitState = HitWith260();
        AssertGroundReaction(hitState, expectedStartX: -27, direction: 1);
    }

    [Fact]
    public void GroundSlamBindingClipsMapToNativeAnimationActions()
    {
        string bindingPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "../../../../../data/characters/clone-zero-2000/binding.json"));
        SpriteBinding binding = SpriteBinding.Parse(File.ReadAllText(bindingPath), "clone-zero-2000");
        Assert.Equal(5030, binding.Clips["launch_Shake"].Action);
        Assert.Equal(5030, binding.Clips["launch_Lift"].Action);
        Assert.Equal(5035, binding.Clips["launch_Rise"].Action);
        Assert.Equal(5050, binding.Clips["launch_Fall"].Action);
        Assert.Equal(5100, binding.Clips["launch_Impact"].Action);
        Assert.Equal(5160, binding.Clips["launch_Bounce"].Action);
        Assert.Equal(5170, binding.Clips["launch_LyingImpact"].Action);
        Assert.Equal(5110, binding.Clips["launch_Lying"].Action);
        Assert.Equal(5120, binding.Clips["launch_Wakeup"].Action);
        // Phase -> clip -> source AIR action matches the native anim id at every offset.
        Assert.Equal("launch_Shake", PhaseClip(LaunchReactionPhase.Shake));
        Assert.Equal("launch_Lift", PhaseClip(LaunchReactionPhase.Lift));
        Assert.Equal("launch_Rise", PhaseClip(LaunchReactionPhase.Rise));
        Assert.Equal("launch_Fall", PhaseClip(LaunchReactionPhase.Fall));
        Assert.Equal("launch_Impact", PhaseClip(LaunchReactionPhase.Impact));
        Assert.Equal("launch_Bounce", PhaseClip(LaunchReactionPhase.Bounce));
        Assert.Equal("launch_LyingImpact", PhaseClip(LaunchReactionPhase.LyingImpact));
        Assert.Equal("launch_Lying", PhaseClip(LaunchReactionPhase.Lying));
        Assert.Equal("launch_Wakeup", PhaseClip(LaunchReactionPhase.Wakeup));
    }

    private static string PhaseClip(LaunchReactionPhase phase) => $"launch_{phase}";

    [Fact]
    public void AirHitUsesDownwardSlamWithSourceAirVelocityAndPush()
    {
        // Native special260_air_hit: P2 jumps at rel19, is hit at rel25 while airborne at y=-8.8,
        // receives air.velocity 2,20 (toward attacker), then executes the same slam/bounce sequence.
        var (sim, state, events) = Begin();
        Step(sim, ref state, events, SixA(), InputBits.None);
        Assert.Equal(S260, state.Fighter(0).MoveId);
        for (int i = 0; i < 13; i++) Step(sim, ref state, events, InputBits.None, InputBits.None);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 20)
            Step(sim, ref state, events, InputBits.None, InputBits.Up);
        Assert.Contains(events, e => e.Type == BattleEventType.Hit);
        FighterState p2 = state.Fighter(1);
        Assert.Equal(FighterLogicState.AirHitstun, p2.LogicState);
        Assert.Equal(LaunchReactionPhase.Shake, p2.LaunchReaction!.Value.Phase);
        Assert.Equal(11, p2.HitstopRemainingFrames);
        Assert.Equal(8.8, p2.PositionY.ToDouble(), 3);
        Assert.Equal(-20, p2.VelocityY.ToDouble(), 3);
        Assert.Equal(-2, p2.VelocityX.ToDouble(), 3);
        double hitX = p2.PositionX.ToDouble();
        double hitY = p2.PositionY.ToDouble();
        var frames = new List<(int Offset, FighterState P2, FighterState P1)>();
        for (int i = 1; i <= 94; i++)
        {
            Step(sim, ref state, events, InputBits.None, InputBits.None);
            frames.Add((i, state.Fighter(1), state.Fighter(0)));
        }
        // 0..11 frozen at jump height; 5030/5050 keep the airborne start offset.
        Assert.Equal(hitY, frames[10].P2.PositionY.ToDouble(), 2);
        Assert.Equal(-11.2, frames[11].P2.PositionY.ToDouble(), 2);
        Assert.Equal(-32.3, frames[12].P2.PositionY.ToDouble(), 2);
        Assert.Equal(LaunchReactionPhase.Lift, frames[11].P2.LaunchReaction!.Value.Phase);
        Assert.Equal(LaunchReactionPhase.Fall, frames[12].P2.LaunchReaction!.Value.Phase);
        Assert.Equal(LaunchReactionPhase.Impact, frames[13].P2.LaunchReaction!.Value.Phase);
        // 5100 snaps to floor; 5101 starts at the same -20 depth as the ground reaction.
        Assert.Equal(0, frames[13].P2.PositionY.ToDouble(), 2);
        Assert.Equal(-20, frames[17].P2.PositionY.ToDouble(), 2);
        Assert.Equal(-14.6, frames[35].P2.PositionY.ToDouble(), 2);
        Assert.True(frames[35].P2.LaunchReaction!.Value.GroundCrossed);
        Assert.Equal(FighterLogicState.Knockdown, frames[36].P2.LogicState);
        Assert.Equal(LaunchReactionPhase.LyingImpact, frames[36].P2.LaunchReaction!.Value.Phase);
        Assert.Equal(LaunchReactionPhase.Wakeup, frames[66].P2.LaunchReaction!.Value.Phase);
        Assert.Equal(FighterLogicState.Standing, frames[93].P2.LogicState);
        // Horizontal: 5030/5050 move -2 (toward attacker); 5100 push restores separation;
        // 5101 slides toward attacker by 0.75/frame after push split; 5120 stops.
        Assert.Equal(hitX - 2, frames[11].P2.PositionX.ToDouble(), 2);
        Assert.Equal(hitX - 4, frames[12].P2.PositionX.ToDouble(), 2);
        Assert.Equal(hitX - 2, frames[13].P2.PositionX.ToDouble(), 2);
        Assert.Equal(hitX - 2, frames[17].P2.PositionX.ToDouble(), 2);
        for (int offset = 19; offset <= 36; offset++)
            Assert.Equal(-0.75, frames[offset - 1].P2.PositionX.ToDouble() - frames[offset - 2].P2.PositionX.ToDouble(), 2);
        double wakeX = frames[66].P2.PositionX.ToDouble();
        for (int offset = 67; offset <= 93; offset++)
            Assert.Equal(wakeX, frames[offset - 1].P2.PositionX.ToDouble(), 2);
    }

    [Fact]
    public void BlockUsesGuardVelocityAndStunDurationsInBothDirections()
    {
        foreach (bool mirrored in new[] { false, true })
        {
            var (sim, state, events) = Begin(mirrored ? 30 : -70, mirrored ? -30 : -30, p1Left: mirrored);
            Step(sim, ref state, events, SixA(mirrored), InputBits.None);
            Assert.Equal(S260, state.Fighter(0).MoveId);
            for (int i = 0; i < 14; i++) Step(sim, ref state, events, InputBits.None, InputBits.None);
            InputBits guard = mirrored ? InputBits.Left : InputBits.Right;
            int frames = 0;
            while (!events.Any(e => e.Type == BattleEventType.Blocked) && frames++ < 30)
                Step(sim, ref state, events, InputBits.None, guard);
            var blocked = Assert.Single(events, e => e.Type == BattleEventType.Blocked);
            Assert.Equal(S260, blocked.MoveId);
            Assert.Equal(0, blocked.Amount);
            Assert.Equal(FighterLogicState.Blockstun, state.Fighter(1).LogicState);
            Assert.Equal(mirrored ? -10.35 : 10.35, state.Fighter(1).VelocityX.ToDouble(), 3);
            Assert.Equal(0.85, state.Fighter(1).KnockbackFriction.ToDouble(), 3);
            Assert.Equal(9, state.Fighter(1).HitstopRemainingFrames);
            Assert.Equal(10, state.Fighter(0).HitstopRemainingFrames);
            int stunFrames = 0;
            while (state.Fighter(1).LogicState == FighterLogicState.Blockstun && stunFrames++ < 80)
                Step(sim, ref state, events, InputBits.None, guard);
            Assert.Equal(27, stunFrames);
            Assert.Equal(1000, state.Fighter(1).Health);
            // 10 attacker freeze frames + 17 unfrozen blockstun frames advance 260 to elapsed 36.
            Assert.Equal(36, state.Fighter(0).MoveElapsedFrames);
        }
    }

    [Fact]
    public void Whiffing260RecoversAfterFortyFramesWithoutDamage()
    {
        var (sim, state, events) = Begin(-70, 200);
        Step(sim, ref state, events, SixA());
        Assert.Equal(S260, state.Fighter(0).MoveId);
        int activeFrames = 1;
        while (state.Fighter(0).MoveId == S260 && activeFrames < 80)
        {
            Step(sim, ref state, events, InputBits.None);
            activeFrames++;
        }
        Assert.Equal(41, activeFrames);
        Assert.DoesNotContain(events, e => e.Type is BattleEventType.Hit or BattleEventType.Blocked);
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
    }

    [Fact]
    public void Hit265AndBlock265MatchNativeHitstopAndStunDurations()
    {
        const string S265 = "CloneZero2000Special265";
        // Hit: 11 defender hitstop + 19 hitstun = 30 rows; attacker 265 = 34 + 10 = 44 rows.
        var (sim, state, events) = Begin(-20, 20);
        Step(sim, ref state, events, InputBits.HeavyPunch);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 20)
            Step(sim, ref state, events, InputBits.None);
        Step(sim, ref state, events, SixA());
        guard = 0;
        while (state.Fighter(0).MoveId != S265 && guard++ < 80)
            Step(sim, ref state, events, InputBits.None);
        Assert.Equal(S265, state.Fighter(0).MoveId);
        int moveFrames = 1;
        guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit && e.MoveId == S265) && guard++ < 40)
        {
            Step(sim, ref state, events, InputBits.None);
            moveFrames++;
        }
        Assert.Equal(11, state.Fighter(1).HitstopRemainingFrames);
        Assert.Equal(10, state.Fighter(0).HitstopRemainingFrames);
        int hitFrames = 0;
        while (state.Fighter(1).LogicState == FighterLogicState.Hitstun && hitFrames++ < 80)
        {
            Step(sim, ref state, events, InputBits.None);
            if (state.Fighter(0).MoveId == S265) moveFrames++;
        }
        Assert.Equal(30, hitFrames);
        while (state.Fighter(0).MoveId == S265 && moveFrames++ < 120)
            Step(sim, ref state, events, InputBits.None);
        Assert.Equal(44, moveFrames - 1);

        // Block: 9 defender hitstop + 18 blockstun = 27 rows; attacker 265 = 34 + 10 = 44 rows.
        var (bsim, bstate, bev) = Begin(-20, 20);
        Step(bsim, ref bstate, bev, InputBits.HeavyPunch, InputBits.Right);
        guard = 0;
        while (bstate.Fighter(0).BlockConfirmFrame < 0 && guard++ < 30)
            Step(bsim, ref bstate, bev, InputBits.None, InputBits.Right);
        Step(bsim, ref bstate, bev, SixA(), InputBits.Right);
        guard = 0;
        while (bstate.Fighter(0).MoveId != S265 && guard++ < 80)
            Step(bsim, ref bstate, bev, InputBits.None, InputBits.Right);
        int blockMoveFrames = 1;
        guard = 0;
        while (!bev.Any(e => e.Type == BattleEventType.Blocked && e.MoveId == S265) && guard++ < 40)
        {
            Step(bsim, ref bstate, bev, InputBits.None, InputBits.Right);
            blockMoveFrames++;
        }
        Assert.Equal(9, bstate.Fighter(1).HitstopRemainingFrames);
        Assert.Equal(10, bstate.Fighter(0).HitstopRemainingFrames);
        int blockFrames = 0;
        while (bstate.Fighter(1).LogicState == FighterLogicState.Blockstun && blockFrames++ < 80)
        {
            Step(bsim, ref bstate, bev, InputBits.None, InputBits.Right);
            if (bstate.Fighter(0).MoveId == S265) blockMoveFrames++;
        }
        Assert.Equal(27, blockFrames);
        while (bstate.Fighter(0).MoveId == S265 && blockMoveFrames++ < 120)
            Step(bsim, ref bstate, bev, InputBits.None, InputBits.Right);
        Assert.Equal(44, blockMoveFrames - 1);
    }

    [Fact]
    public void MirrorAndCornerHitsUseSameReactionAndDirection()
    {
        BattleState mirror = HitWith260(p1X: 30, p2X: -30, p1Left: true);
        Assert.Equal(-30, mirror.Fighter(1).PositionX.ToDouble(), 3);
        Assert.Equal(-1, (int)mirror.Fighter(0).Facing);
        BattleState mirrorEnd = AssertGroundReaction(mirror, expectedStartX: -30, direction: -1);
        Assert.True(mirrorEnd.Fighter(1).PositionX.ToDouble() < -30);

        BattleState cornerRight = HitWith260(p1X: 900, p2X: 960, wide: true);
        BattleState cornerRightEnd = AssertGroundReaction(cornerRight, expectedStartX: 960, direction: 1, wide: true);
        Assert.True(cornerRightEnd.Fighter(1).PositionX.ToDouble() > 960);

        BattleState cornerLeft = HitWith260(p1X: -900, p2X: -960, p1Left: true, wide: true);
        BattleState cornerLeftEnd = AssertGroundReaction(cornerLeft, expectedStartX: -960, direction: -1, wide: true);
        Assert.True(cornerLeftEnd.Fighter(1).PositionX.ToDouble() < -960);
    }
}
