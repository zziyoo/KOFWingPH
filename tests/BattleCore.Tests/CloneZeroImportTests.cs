using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CloneZeroImportTests
{
    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json")),
        "CloneZero2000");

    private static readonly StageDefinition Stage = new(-1000, 1000, 0, 32);

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events) Begin(
        int p1X = -30, int p2X = 30, int p1Y = 0, int p2Y = 0, bool p2Crouch = false)
    {
        var fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var fighters = new[] {
            FighterState.Create(0, 1000, p1X, Facing.Right),
            FighterState.Create(1, 1000, p2X, Facing.Left)};
        if (p1Y != 0)
            fighters[0] = fighters[0] with { LogicState = FighterLogicState.Airborne, PositionY = p1Y, VelocityY = 1, JumpKind = JumpKind.HighJump };
        if (p2Y != 0)
            fighters[1] = fighters[1] with { LogicState = FighterLogicState.Airborne, PositionY = p2Y, VelocityY = 1, JumpKind = JumpKind.HighJump };
        if (p2Crouch)
            fighters[1] = fighters[1] with { LogicState = FighterLogicState.Crouching };
        return (sim, new BattleState(0, fighters, BattleState.CurrentStateVersion), new List<BattleEvent>());
    }

    private static BattleState Step(BattleSimulation sim, ref BattleState state, List<BattleEvent> events,
        InputBits p1, InputBits p2 = InputBits.None)
    {
        var result = sim.Step(state, new FrameInput(state.Frame, p1, p2));
        state = result.State;
        events.AddRange(result.Events);
        return state;
    }

    private static InputBits ButtonFor(string stateNo) => stateNo switch
    {
        "200" or "205" or "400" => InputBits.LightPunch,
        "210" or "215" or "410" => InputBits.HeavyPunch,
        "220" or "225" or "420" => InputBits.LightKick,
        "230" or "235" or "430" => InputBits.HeavyKick,
        "640" => InputBits.HeavyPunch | InputBits.HeavyKick,
        "600" => InputBits.LightPunch,
        "610" => InputBits.HeavyPunch,
        "620" => InputBits.LightKick,
        "630" => InputBits.HeavyKick,
        _ => InputBits.None
    };

    // Source table: state -> (startup, active, recovery, height, hitstun, blockstun, hitstop hit, block, normal dmg, counter dmg, get/give power)
    public static IEnumerable<object[]> NormalTable()
    {
        // state, startup, active, recovery, height, hitstun, blockstun, hitAtt, hitDef, blkAtt, blkDef, normalDmg, counterDmg, get, give
        yield return new object[] { 200, 3, 4, 7, "Mid", 11, 9, 0, 1, 0, 1, 56, 69, 62, 20 };
        yield return new object[] { 205, 3, 4, 7, "Mid", 11, 9, 0, 1, 0, 1, 56, 69, 62, 20 };
        yield return new object[] { 210, 13, 5, 16, "Mid", 19, 18, 44, 44, 32, 30, 125, 146, 125, 20 };
        yield return new object[] { 215, 6, 5, 16, "Mid", 19, 18, 44, 44, 32, 30, 125, 146, 125, 20 };
        yield return new object[] { 220, 3, 4, 14, "Mid", 11, 9, 0, 1, 0, 1, 56, 69, 62, 20 };
        yield return new object[] { 225, 3, 3, 13, "Mid", 11, 9, 0, 1, 0, 1, 56, 69, 62, 20 };
        yield return new object[] { 230, 7, 11, 30, "Mid", 19, 18, 10, 0, 10, 9, 118, 132, 125, 20 };
        yield return new object[] { 235, 5, 10, 24, "Mid", 19, 18, 11, 11, 11, 9, 118, 132, 125, 20 };
        yield return new object[] { 400, 3, 4, 25, "Low", 11, 10, 11, 11, 11, 9, 56, 69, 62, 20 };
        yield return new object[] { 410, 13, 5, 16, "Mid", 19, 18, 44, 44, 32, 30, 125, 146, 125, 20 };
        yield return new object[] { 420, 3, 4, 25, "Low", 11, 10, 11, 11, 11, 9, 49, 63, 62, 20 };
        yield return new object[] { 430, 9, 5, 27, "Low", 19, 18, 11, 11, 11, 9, 118, 132, 125, 20 };
        yield return new object[] { 600, 3, 12, 1, "High", 11, 10, 11, 11, 11, 9, 69, 83, 62, 20 };
        yield return new object[] { 610, 3, 12, 1, "High", 19, 10, 11, 11, 11, 9, 118, 132, 125, 20 };
        yield return new object[] { 620, 3, 12, 1, "High", 11, 10, 11, 11, 11, 9, 69, 83, 62, 20 };
        yield return new object[] { 630, 3, 12, 1, "High", 19, 10, 11, 11, 11, 9, 125, 125, 125, 20 };
        yield return new object[] { 640, 3, 12, 1, "Mid", 23, 22, 10, 0, 10, 9, 132, 132, 166, 20 };
    }

    [Theory]
    [MemberData(nameof(NormalTable))]
    public void NormalsMatchSourceFrameDataHitboxesAndDynamicBases(int stateNo, int startup, int active, int recovery,
        string height, int hitstun, int blockstun, int hitAtt, int hitDef, int blkAtt, int blkDef,
        int normalDamage, int counterDamage, int getPower, int givePower)
    {
        var fighter = Zero();
        var move = fighter.FindMoveById($"CloneZero2000Normal{stateNo}");
        Assert.NotNull(move);
        Assert.Equal((startup, active, recovery), (move.StartupFrames, move.ActiveFrames, move.RecoveryFrames));
        Assert.Equal(height, move.Attacks[0].Height.ToString());
        Assert.Equal(hitstun, move.Attacks[0].HitstunFrames);
        Assert.Equal(blockstun, move.Attacks[0].BlockstunFrames);
        Assert.Equal(new HitstopPair(hitAtt, hitDef), move.Attacks[0].ResolveMeleeHitstop(false));
        Assert.Equal(new HitstopPair(blkAtt, blkDef), move.Attacks[0].ResolveMeleeHitstop(true));
        Assert.Equal(getPower, move.Attacks[0].GetPowerHit);
        Assert.Equal(getPower, move.Attacks[0].GetPowerGuard);
        Assert.Equal(givePower, move.Attacks[0].GivePowerHit);
        Assert.Equal(givePower, move.Attacks[0].GivePowerGuard);
        Assert.All(move.Attacks, attack =>
        {
            Assert.Equal(0, attack.Damage); // dynamic damage, never a hardcoded constant
            Assert.NotNull(attack.DynamicDamage);
            Assert.False(attack.DynamicDamage!.UseVariance);
            Assert.True(attack.LastActiveFrame < move.ActiveFrames);
            Assert.True(normalDamage > 0 && counterDamage >= normalDamage);
            Assert.NotNull(attack.RetainedHitDef);
            Assert.Equal(new[] { 0 }, attack.RetainedHitDef!.Ticks);
            Assert.True(attack.RetainedHitDef.CounterUsesPreviousState);
        });
        Assert.NotNull(move.HurtboxTimeline);
        Assert.Equal(move.TotalFrames, move.HurtboxTimeline!.Sum(span => span.Frames));
        Assert.Equal(11, move.ActionBufferFrames);
    }

    [Fact]
    public void FiveAAndTwoDGeometryComeFromAirClsn1()
    {
        var fighter = Zero();
        var fiveA = fighter.FindMoveById("CloneZero2000Normal200")!.Attacks[0];
        // Zero2k0.air Action 200 Clsn1 = 24,-108,67,-67 -> x 24..96, y 67..108.
        Assert.Equal(60, fighter.FindMoveById("CloneZero2000Normal200")!.Attacks[0].OffsetForward.ToDouble(), 3);
        Assert.Equal(87.5, fiveA.OffsetUp.ToDouble(), 3);
        Assert.Equal(36, fiveA.HalfWidth.ToDouble(), 3);
        Assert.Equal(20.5, fiveA.HalfHeight.ToDouble(), 3);
        var twoD = fighter.FindMoveById("CloneZero2000Normal430")!;
        Assert.Equal(2, twoD.Attacks.Count);
        // Action 430 Clsn1: -8,-40,77,-9 then 4,-52,43,-12.
        Assert.Equal(34.5, twoD.Attacks[0].OffsetForward.ToDouble(), 3);
        Assert.Equal(24.5, twoD.Attacks[0].OffsetUp.ToDouble(), 3);
        Assert.Equal(42.5, twoD.Attacks[0].HalfWidth.ToDouble(), 3);
        Assert.Equal(15.5, twoD.Attacks[0].HalfHeight.ToDouble(), 3);
        Assert.Equal((0, 2), (twoD.Attacks[0].FirstActiveFrame, twoD.Attacks[0].LastActiveFrame));
        Assert.Equal((3, 4), (twoD.Attacks[1].FirstActiveFrame, twoD.Attacks[1].LastActiveFrame));
        Assert.Equal((2, 8.5), (twoD.Attacks[0].LaunchVelocityX.ToDouble(), twoD.Attacks[0].LaunchVelocityY.ToDouble()));
        Assert.Equal(10.35, twoD.Attacks[0].BlockKnockback.ToDouble(), 3);
    }

    [Theory]
    [MemberData(nameof(NormalTable))]
    public void EveryNormalHitsWhiffsAndBlocksAtSourceRanges(int stateNo, int startup, int active, int recovery,
        string height, int hitstun, int blockstun, int hitAtt, int hitDef, int blkAtt, int blkDef,
        int normalDamage, int counterDamage, int getPower, int givePower)
    {
        _ = startup; _ = active; _ = recovery; _ = height; _ = hitstun; _ = blockstun;
        _ = hitAtt; _ = hitDef; _ = blkAtt; _ = blkDef; _ = counterDamage;
        var fighter = Zero();
        var move = fighter.FindMoveById($"CloneZero2000Normal{stateNo}")!;
        var button = ButtonFor(stateNo.ToString());
        bool crouch = move.AllowedFrom == MoveAllowedStates.Crouching;
        bool air = move.AllowedFrom == MoveAllowedStates.Airborne;
        InputBits input = button | (crouch ? InputBits.Down : InputBits.None);
        bool near = move.MaximumStartBodyDistance is not null;
        bool far = !near && !crouch && !air && fighter.FindMoves(move.CommandId)
            .Any(other => other.MaximumStartBodyDistance is not null);
        // Far variants need body distance above their near threshold; keep them inside hit range.
        int farX = move.CommandId switch { "5A" => 29, "5B" => 28, "5C" => 25, "5D" => 30, _ => 40 };
        int hitX = near ? 20 : far ? farX : 20;
        int whiffX = 400;

        // Hit (standing dummy at the range that selects this variant).
        var (sim, state, events) = Begin(-hitX, hitX, air ? 45 : 0);
        Step(sim, ref state, events, input);
        Assert.Equal(move.MoveId, state.Fighter(0).MoveId);
        for (int i = 0; i < 140; i++) Step(sim, ref state, events, InputBits.None);
        var hit = Assert.Single(events, e => e.Type == BattleEventType.Hit);
        Assert.Equal(normalDamage, hit.Amount);
        Assert.Equal(1000 - normalDamage, state.Fighter(1).Health);
        Assert.Equal(getPower, state.Fighter(0).Power);
        Assert.Equal(givePower, state.Fighter(1).Power);
        Assert.Null(state.Fighter(0).MoveId);

        // Whiff: far dummy for far variants; airborne dummy for near variants.
        var (simW, stateW, eventsW) = near
            ? Begin(-20, 20, air ? 45 : 0, p2Y: 220)
            : Begin(-whiffX, whiffX, air ? 45 : 0);
        Step(simW, ref stateW, eventsW, input);
        Assert.Equal(move.MoveId, stateW.Fighter(0).MoveId);
        for (int i = 0; i < 140; i++) Step(simW, ref stateW, eventsW, InputBits.None);
        Assert.DoesNotContain(eventsW, e => e.Type is BattleEventType.Hit or BattleEventType.Blocked);
        Assert.Equal(1000, stateW.Fighter(1).Health);
        Assert.Null(stateW.Fighter(0).MoveId);

        // Block (standing guard for High/Mid; crouching guard for Low).
        bool low = height == "Low";
        InputBits guard = InputBits.Right | (low ? InputBits.Down : InputBits.None); // P2 faces Left; Right is back
        var (simB, stateB, eventsB) = Begin(-hitX, hitX, air ? 45 : 0, p2Crouch: low);
        Step(simB, ref stateB, eventsB, input, guard);
        for (int i = 0; i < 140; i++) Step(simB, ref stateB, eventsB, InputBits.None, guard);
        var blocked = Assert.Single(eventsB, e => e.Type == BattleEventType.Blocked);
        Assert.Equal(0, blocked.Amount);
        Assert.Equal(1000, stateB.Fighter(1).Health);
        Assert.Equal(getPower, stateB.Fighter(0).Power);
        Assert.Equal(givePower, stateB.Fighter(1).Power);
    }

    [Fact]
    public void GuardHeightsFollowSourceGuardFlags()
    {
        var fighter = Zero();
        var fiveA = fighter.FindMoveById("CloneZero2000Normal200")!;
        var twoA = fighter.FindMoveById("CloneZero2000Normal400")!;
        var airA = fighter.FindMoveById("CloneZero2000Normal600")!;
        Assert.Equal(AttackHeight.Mid, fiveA.Attacks[0].Height);
        Assert.Equal(AttackHeight.Low, twoA.Attacks[0].Height);
        Assert.Equal(AttackHeight.High, airA.Attacks[0].Height);

        // Low cannot be blocked standing: 2A hits a standing guard.
        var (sim, state, events) = Begin(-25, 25);
        Step(sim, ref state, events, InputBits.Down | InputBits.LightPunch, InputBits.Right);
        for (int i = 0; i < 80; i++) Step(sim, ref state, events, InputBits.None, InputBits.Right);
        Assert.Contains(events, e => e.Type == BattleEventType.Hit);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.Blocked);

        // High cannot be blocked crouching: jA hits a crouching guard.
        var (sim2, state2, events2) = Begin(-25, 25, p1Y: 45, p2Crouch: true);
        Step(sim2, ref state2, events2, InputBits.LightPunch, InputBits.Right | InputBits.Down);
        for (int i = 0; i < 80; i++) Step(sim2, ref state2, events2, InputBits.None, InputBits.Right | InputBits.Down);
        Assert.Contains(events2, e => e.Type == BattleEventType.Hit);
        Assert.DoesNotContain(events2, e => e.Type == BattleEventType.Blocked);
    }

    [Fact]
    public void HitstopHitstunKnockbackAndFrictionMatchSource()
    {
        // 5C: hitstop 44/44, hitstun 17, knockback 10.35 with 0.85 retention.
        var (sim, state, events) = Begin(-20, 20);
        Step(sim, ref state, events, InputBits.HeavyPunch);
        Assert.Equal("CloneZero2000Normal215", state.Fighter(0).MoveId);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 40)
            Step(sim, ref state, events, InputBits.None);
        var hit = Assert.Single(events, e => e.Type == BattleEventType.Hit);
        Assert.Equal(125, hit.Amount);
        Assert.Equal(44, state.Fighter(0).HitstopRemainingFrames);
        Assert.Equal(44, state.Fighter(1).HitstopRemainingFrames);
        Assert.Equal(FighterLogicState.Hitstun, state.Fighter(1).LogicState);
        Assert.Equal(10.35, Math.Abs(state.Fighter(1).VelocityX.ToDouble()), 3);

        // Hitstop freezes both fighters for 44 ticks.
        int frozen = 0;
        while (state.Fighter(0).HitstopRemainingFrames > 0)
        {
            Step(sim, ref state, events, InputBits.None);
            frozen++;
        }
        Assert.Equal(44, frozen);

        // After hitstop, knockback decays multiplicatively by 0.85 each tick.
        var before = state.Fighter(1);
        Step(sim, ref state, events, InputBits.None);
        Assert.Equal(before.VelocityX.ToDouble() * 0.85, state.Fighter(1).VelocityX.ToDouble(), 3);

        // Light 5A: hitstop 0/1, hitstun 9, knockback 5.75.
        var (sim2, state2, events2) = Begin(-20, 20);
        Step(sim2, ref state2, events2, InputBits.LightPunch);
        guard = 0;
        while (!events2.Any(e => e.Type == BattleEventType.Hit) && guard++ < 30)
            Step(sim2, ref state2, events2, InputBits.None);
        Assert.Equal(56, events2.Single(e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(0, state2.Fighter(0).HitstopRemainingFrames);
        Assert.Equal(1, state2.Fighter(1).HitstopRemainingFrames);
        Assert.Equal(5.75, Math.Abs(state2.Fighter(1).VelocityX.ToDouble()), 3);
    }

    [Fact]
    public void SweepAndJumpCandidatesLaunchWithSourceKnockdownPlan()
    {
        // 2D: launch -2,-8.5, gravity .55, fall.recover=0 -> forced knockdown + wakeup.
        var (sim, state, events) = Begin(-25, 25);
        Step(sim, ref state, events, InputBits.Down | InputBits.HeavyKick);
        Assert.Equal("CloneZero2000Normal430", state.Fighter(0).MoveId);
        bool sawAir = false, sawKnockdown = false, sawWakeup = false;
        int hitToStanding = -1;
        bool hitSeen = false;
        for (int i = 0; i < 240; i++)
        {
            Step(sim, ref state, events, InputBits.None);
            if (!hitSeen && events.Any(e => e.Type == BattleEventType.Hit))
            {
                hitSeen = true;
                hitToStanding = 0;
            }
            else if (hitSeen && hitToStanding >= 0)
            {
                if (state.Fighter(1).LogicState == FighterLogicState.Standing) hitToStanding++;
                else hitToStanding++;
            }
            if (state.Fighter(1).LogicState == FighterLogicState.AirHitstun) sawAir = true;
            if (state.Fighter(1).LogicState == FighterLogicState.Knockdown) sawKnockdown = true;
            if (state.Fighter(1).LogicState == FighterLogicState.Wakeup) sawWakeup = true;
        }
        Assert.True(sawAir && sawKnockdown && sawWakeup);
        Assert.Equal(1000 - 118, state.Fighter(1).Health);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(1).LogicState);
    }

    [Fact]
    public void NativeHitAndBlockDurationsAreMatched()
    {
        // Native R19T trace (docs/clone-zero-import/native-probe.json):
        //   hit 5A 200: 12 frames from hit to state 0; 5C 210: 63; 2A 400: 22; 5D 235: 30
        //   block 5A 200: 10 frames to guard exit; 5C 210: 48; 2A 400: 19; 2D 430: 27; jCD 640: 31
        foreach (var (name, button, crouch, p1X, p2X, expected) in new[] {
            ("hit_200", InputBits.LightPunch, false, -29, 29, 12),
            ("hit_210", InputBits.HeavyPunch, false, -25, 25, 63),
            ("hit_215", InputBits.HeavyPunch, false, -20, 20, 63),
            ("hit_235", InputBits.HeavyKick, false, -20, 20, 30),
            ("hit_400", InputBits.Down | InputBits.LightPunch, false, -20, 20, 22) })
        {
            _ = name;
            var (sim, state, events) = Begin(p1X, p2X);
            Step(sim, ref state, events, button);
            int guard = 0;
            while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 60)
                Step(sim, ref state, events, InputBits.None);
            Assert.Contains(events, e => e.Type == BattleEventType.Hit);
            int frames = 0;
            while (state.Fighter(1).LogicState != FighterLogicState.Standing && frames < 200)
            {
                Step(sim, ref state, events, InputBits.None);
                frames++;
            }
            Assert.Equal(expected, frames);
        }
        foreach (var (button, low, p1X, p2X, expected) in new[] {
            (InputBits.LightPunch, false, -29, 29, 10),
            (InputBits.HeavyPunch, false, -25, 25, 48),
            (InputBits.Down | InputBits.LightPunch, true, -20, 20, 19),
            (InputBits.Down | InputBits.HeavyKick, true, -20, 20, 27) })
        {
            InputBits guardBits = InputBits.Right | (low ? InputBits.Down : InputBits.None);
            var (sim, state, events) = Begin(p1X, p2X, p2Crouch: low);
            Step(sim, ref state, events, button, guardBits);
            int guard = 0;
            while (!events.Any(e => e.Type == BattleEventType.Blocked) && guard++ < 60)
                Step(sim, ref state, events, InputBits.None, guardBits);
            Assert.Contains(events, e => e.Type == BattleEventType.Blocked);
            int frames = 0;
            while (state.Fighter(1).LogicState == FighterLogicState.Blockstun && frames < 200)
            {
                Step(sim, ref state, events, InputBits.None, guardBits);
                frames++;
            }
            Assert.Equal(expected, frames);
        }
    }

    [Fact]
    public void FiveDAndJumpCdUseSourceCustomLaunchReactionPlan()
    {
        foreach (var (stateNo, p1X, p2X, p1Y, input, expectedFrames) in new[] {
            (230, -40, 40, 0, InputBits.HeavyKick, 91),
            (430, -20, 20, 0, InputBits.Down | InputBits.HeavyKick, 101),
            (640, -25, 25, 45, InputBits.HeavyPunch | InputBits.HeavyKick, 91) })
        {
            var (sim, state, events) = Begin(p1X, p2X, p1Y: p1Y);
            Step(sim, ref state, events, input);
            var expected = stateNo == 640 ? "CloneZero2000Normal640"
                : stateNo == 430 ? "CloneZero2000Normal430" : "CloneZero2000Normal230";
            Assert.Equal(expected, state.Fighter(0).MoveId);
            int guard = 0;
            while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 60)
                Step(sim, ref state, events, InputBits.None);
            Assert.Contains(events, e => e.Type == BattleEventType.Hit);
            bool launched = false;
            int frames = 0;
            while (state.Fighter(1).LogicState != FighterLogicState.Standing && frames < 220)
            {
                Step(sim, ref state, events, InputBits.None);
                frames++;
                if (state.Fighter(1).LogicState == FighterLogicState.AirHitstun &&
                    state.Fighter(1).VelocityY > FixedPoint.Zero) launched = true;
            }
            Assert.True(launched, $"state {stateNo} did not launch");
            Assert.Equal(expectedFrames, frames);
        }
    }

    [Fact]
    public void SideSwitchMirrorsHitboxAndKnockback()
    {
        var fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        // P1 on the right facing left; P2 on the left facing right.
        var state = new BattleState(0, new[] {
            FighterState.Create(0, 1000, 25, Facing.Left),
            FighterState.Create(1, 1000, -25, Facing.Right) }, BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.LightPunch);
        Assert.Equal("CloneZero2000Normal205", state.Fighter(0).MoveId);
        for (int i = 0; i < 60; i++) Step(sim, ref state, events, InputBits.None);
        Assert.Contains(events, e => e.Type == BattleEventType.Hit);
        Assert.True(state.Fighter(1).PositionX < -25, "defender should be pushed left when P1 faces left");
    }

    [Fact]
    public void CornerClampsDefenderAndStillResolvesHit()
    {
        var fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[] {
            FighterState.Create(0, 1000, 960, Facing.Right),
            FighterState.Create(1, 1000, 995, Facing.Left) }, BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.HeavyPunch);
        for (int i = 0; i < 80; i++) Step(sim, ref state, events, InputBits.None);
        Assert.Contains(events, e => e.Type == BattleEventType.Hit);
        Assert.True(state.Fighter(1).PositionX <= 1000);
        Assert.Equal(1000 - 125, state.Fighter(1).Health);
    }

    [Fact]
    public void FiveAChainsIntoFiveBOnHitAndOnLateWhiff()
    {
        // Hit-confirmed chain at close range: 205 -> 225 (knockback still leaves body distance < 24).
        var (sim, state, events) = Begin(-16, 16);
        Step(sim, ref state, events, InputBits.LightPunch);
        Assert.Equal("CloneZero2000Normal205", state.Fighter(0).MoveId);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 20)
            Step(sim, ref state, events, InputBits.None);
        Assert.Contains(events, e => e.Type == BattleEventType.Hit);
        // Contact happened in Active; wait until move tick 8 then press 5B.
        while (state.Fighter(0).MoveElapsedFrames < 8)
            Step(sim, ref state, events, InputBits.None);
        Step(sim, ref state, events, InputBits.LightKick);
        Assert.Equal("CloneZero2000Normal225", state.Fighter(0).MoveId);
        var chainPayload = Assert.Single(state.Fighter(0).HitDefPayloads!.Payloads);
        Assert.False(chainPayload.Counter);
        Assert.Equal(56, chainPayload.Damage);

        // Whiff chain at far range: 200 -> 220 at move tick 7 (AnimElem=5).
        var (simW, stateW, eventsW) = Begin(-300, 300);
        Step(simW, ref stateW, eventsW, InputBits.LightPunch);
        Assert.Equal("CloneZero2000Normal200", stateW.Fighter(0).MoveId);
        while (stateW.Fighter(0).MoveElapsedFrames < 7)
            Step(simW, ref stateW, eventsW, InputBits.None);
        Step(simW, ref stateW, eventsW, InputBits.LightKick);
        Assert.Equal("CloneZero2000Normal220", stateW.Fighter(0).MoveId);
    }

    [Fact]
    public void HeavyAndCrouchHeavyMovesHaveNoNormalCancelRoutes()
    {
        var fighter = Zero();
        // Ground heavies/light-kick variants have no normal-move cancel routes, but they do
        // carry the CMD State -1 265 contact cancel and 260 whiff cancel to 幻魔刻翔.
        foreach (var id in new[] { "CloneZero2000Normal210", "CloneZero2000Normal215",
                     "CloneZero2000Normal230", "CloneZero2000Normal235", "CloneZero2000Normal220",
                     "CloneZero2000Normal225", "CloneZero2000Normal410", "CloneZero2000Normal430" })
        {
            var cancels = fighter.FindMoveById(id)!.Cancels;
            int maxAge = id.EndsWith("200") || id.EndsWith("205") || id.EndsWith("220") || id.EndsWith("225")
                ? 3 : 5;
            Assert.DoesNotContain(cancels, c => c.TargetMoveId.Contains("Normal"));
            Assert.Contains(cancels, c => c.TargetMoveId == "CloneZero2000Special265" &&
                c.RequiresHitConfirm && c.RequiresBlockConfirm && c.MinimumContactAge == 1 &&
                c.MaximumContactAge == maxAge);
            Assert.Contains(cancels, c => c.TargetMoveId == "CloneZero2000Special260" &&
                c.RequiresWhiff && !c.RequiresHitConfirm && !c.RequiresBlockConfirm);
        }
        // Air normals have no 260/265 cancel routes in the source CMD.
        foreach (var id in new[] { "CloneZero2000Normal600", "CloneZero2000Normal610",
                     "CloneZero2000Normal620", "CloneZero2000Normal630", "CloneZero2000Normal640" })
            Assert.Empty(fighter.FindMoveById(id)!.Cancels);
    }

    [Fact]
    public void CommandThrowGrabsDamagesReleasesAndRecovers()
    {
        var (sim, state, events) = Begin(-25, 25);
        Step(sim, ref state, events, InputBits.Right); // hold forward like CMD holdfwd
        Step(sim, ref state, events, InputBits.Right | InputBits.HeavyPunch);
        Assert.Equal("CloneZero2000Throw800C", state.Fighter(0).MoveId);
        Step(sim, ref state, events, InputBits.Right); // Active frame resolves the grab
        var grab = events.SingleOrDefault(e => e.Type == BattleEventType.ThrowHit);
        Assert.NotEqual(default, grab);
        Assert.Equal(FighterLogicState.Thrown, state.Fighter(1).LogicState);
        Assert.NotNull(state.ThrowLock);
        int grabFrame = state.Frame;
        int damageFrame = -1, releaseFrame = -1, standingFrame = -1;
        for (int i = 0; i < 240; i++)
        {
            int before = events.Count;
            Step(sim, ref state, events, InputBits.None);
            for (int e = before; e < events.Count; e++)
            {
                if (events[e].Type == BattleEventType.ThrowDamage) damageFrame = state.Frame;
                if (events[e].Type == BattleEventType.ThrowRelease) releaseFrame = state.Frame;
            }
            if (standingFrame < 0 && state.Fighter(1).LogicState == FighterLogicState.Standing)
                standingFrame = state.Frame;
        }
        var damage = Assert.Single(events, e => e.Type == BattleEventType.ThrowDamage);
        Assert.Equal(187, damage.Amount);
        Assert.Equal(1000 - 187, state.Fighter(1).Health);
        Assert.Contains(events, e => e.Type == BattleEventType.ThrowRelease);
        // Native R19T trace: grab f10, damage f59 (49 ticks later), state 822 release f63
        // (53 ticks later), target recovers at f172 (162 ticks after grab).
        Assert.Equal(49, damageFrame - grabFrame);
        Assert.Equal(53, releaseFrame - grabFrame);
        Assert.Equal(162, standingFrame - grabFrame);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(1).LogicState);
        Assert.Null(state.ThrowLock);
        Assert.Null(state.Fighter(0).MoveId);
    }

    [Fact]
    public void CommandThrowWhiffsOutsideRangeAndAgainstHitstun()
    {
        // Out of range: the throw command is not reserved; 5C/5D normal takes over like the CMD.
        var (sim, state, events) = Begin(-100, 100);
        Step(sim, ref state, events, InputBits.Right);
        Step(sim, ref state, events, InputBits.Right | InputBits.HeavyPunch);
        Assert.Equal("CloneZero2000Normal210", state.Fighter(0).MoveId);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.ThrowHit);
        for (int i = 0; i < 80; i++) Step(sim, ref state, events, InputBits.None);
        Assert.Equal(1000, state.Fighter(1).Health);

        // Target in hitstun (P2Movetype = H) cannot be grabbed; the CMD falls through to 5C.
        var fighter = Zero();
        var sim2 = new BattleSimulation(new FightRoster(fighter, fighter));
        var st = new BattleState(0, new[] {
            FighterState.Create(0, 1000, -25, Facing.Right),
            FighterState.Create(1, 1000, 25, Facing.Left) with {
                LogicState = FighterLogicState.Hitstun, StunRemainingFrames = 30 } },
            BattleState.CurrentStateVersion);
        var ev = new List<BattleEvent>();
        Step(sim2, ref st, ev, InputBits.Right);
        Step(sim2, ref st, ev, InputBits.Right | InputBits.HeavyPunch);
        Assert.DoesNotContain(ev, e => e.Type == BattleEventType.ThrowHit);
        Assert.StartsWith("CloneZero2000Normal21", st.Fighter(0).MoveId);
    }

    [Fact]
    public void ThrowWhiffReturnsToControlQuickly()
    {
        // Target knocked down: reservation is rejected, source State 800 would fall through to 215/235.
        var fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[] {
            FighterState.Create(0, 1000, -25, Facing.Right),
            FighterState.Create(1, 1000, 25, Facing.Left) with {
                LogicState = FighterLogicState.Knockdown, StunRemainingFrames = 60 } },
            BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.Right);
        Step(sim, ref state, events, InputBits.Right | InputBits.HeavyPunch);
        Assert.StartsWith("CloneZero2000Normal21", state.Fighter(0).MoveId);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.ThrowHit);
    }

    [Fact]
    public void MovementAndGuardDataMatchSourceConstants()
    {
        var fighter = Zero();
        Assert.Equal(789.0 / 256, fighter.Movement.WalkForwardSpeed.ToDouble(), 3);
        Assert.Equal(789.0 / 256, fighter.Movement.WalkBackwardSpeed.ToDouble(), 3);
        Assert.Equal(5, fighter.Movement.PreJumpFrames);
        Assert.Equal(6.6, fighter.Movement.ShortHopInitialVelocity.ToDouble(), 3);
        Assert.Equal(8.8, fighter.Movement.HighJumpInitialVelocity.ToDouble(), 3);
        Assert.Equal(0.55, fighter.Movement.JumpGravity.ToDouble(), 3);
        Assert.Equal(2.65, fighter.Movement.HorizontalJumpSpeed.ToDouble(), 3);
        Assert.False(fighter.Movement.ShortHopCanGuard);
        var advanced = fighter.Movement.AdvancedMovement!;
        Assert.Equal(1621.0 / 256, advanced.RunForwardSpeed.ToDouble(), 3);
        Assert.Equal((3, 3, 13, 10), (advanced.RunStartupFrames, advanced.RunStopFrames,
            advanced.RunMinimumFrames, advanced.DoubleTapWindowFrames));
        Assert.Equal(9.2, advanced.BackDashHorizontalSpeed.ToDouble(), 3);
        Assert.Equal(4.2, advanced.BackDashVerticalSpeed.ToDouble(), 3);
        Assert.Equal(0.6, advanced.BackDashGravity.ToDouble(), 3);
        Assert.Equal(0.946, advanced.BackDashHorizontalRetention.ToDouble(), 3);
        Assert.Equal((3, 5), (advanced.BackDashStartupFrames, advanced.BackDashLandingFrames));
        Assert.Equal(18, advanced.DownPrefixWindowFrames);
        Assert.Equal(150, fighter.ForwardGuardDistance!.Value.ToDouble(), 3);
        Assert.Equal(0.85, fighter.Movement.GroundReaction!.VelocityRetention.ToDouble(), 3);
        Assert.Equal(0.6, fighter.Movement.GroundReaction.LastHitStepScale.ToDouble(), 3);
        Assert.Equal(0.82, fighter.Movement.GroundReaction.CrouchHitVelocityRetention!.Value.ToDouble(), 3);
        Assert.Equal((1000, 145), (fighter.DamageRules!.BaseScale.Numerator, fighter.DamageRules.BaseScale.Denominator));
        Assert.Equal((1, 1), (fighter.DamageRules.AttackMultiplier.Numerator,
            fighter.DamageRules.AttackMultiplier.Denominator));
        Assert.Equal(HitDefDamageRounding.Ceil, fighter.DamageRules.HitDefRounding);
    }

    [Fact]
    public void WalkingJumpingRunningAndBackDashUseSourceParameters()
    {
        var fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[] {
            FighterState.Create(0, 1000, -300, Facing.Right),
            FighterState.Create(1, 1000, 300, Facing.Left) }, BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        // Walk forward 10 ticks.
        for (int i = 0; i < 10; i++) Step(sim, ref state, events, InputBits.Right);
        Assert.Equal(-300 + 10 * (789.0 / 256), state.Fighter(0).PositionX.ToDouble(), 2);

        // Short hop: release Up during pre-jump -> 0.75 * 8.8 = 6.6 upward speed.
        var (simJ, stateJ, eventsJ) = Begin(-300, 300);
        Step(simJ, ref stateJ, eventsJ, InputBits.Up);
        for (int i = 0; i < 5; i++) Step(simJ, ref stateJ, eventsJ, InputBits.None);
        Assert.Equal(FighterLogicState.Airborne, stateJ.Fighter(0).LogicState);
        // VelocityBeforeGravity: launch 6.6, first airborne tick gravity .55 applied after move.
        Assert.Equal(6.6 - 0.55, stateJ.Fighter(0).VelocityY.ToDouble(), 2);

        // High jump: keep Up held through pre-jump -> 8.8.
        var (simH, stateH, eventsH) = Begin(-300, 300);
        for (int i = 0; i < 6; i++) Step(simH, ref stateH, eventsH, InputBits.Up);
        Assert.Equal(FighterLogicState.Airborne, stateH.Fighter(0).LogicState);
        Assert.Equal(8.8 - 0.55, stateH.Fighter(0).VelocityY.ToDouble(), 2);

        // Run: double tap Forward.
        var (simR, stateR, eventsR) = Begin(-300, 300);
        Step(simR, ref stateR, eventsR, InputBits.Right);
        Step(simR, ref stateR, eventsR, InputBits.None);
        Step(simR, ref stateR, eventsR, InputBits.Right);
        Assert.Equal(FighterLogicState.Running, stateR.Fighter(0).LogicState);
        for (int i = 0; i < 6; i++) Step(simR, ref stateR, eventsR, InputBits.Right);
        Assert.True(stateR.Fighter(0).PositionX.ToDouble() > -300 + 3 * (1621.0 / 256) - 0.1);

        // Back dash: double tap Back.
        var (simB, stateB, eventsB) = Begin(-300, 300);
        Step(simB, ref stateB, eventsB, InputBits.Left);
        Step(simB, ref stateB, eventsB, InputBits.None);
        Step(simB, ref stateB, eventsB, InputBits.Left);
        Assert.Equal(FighterLogicState.BackDash, stateB.Fighter(0).LogicState);
        bool landed = false;
        for (int i = 0; i < 40; i++)
        {
            Step(simB, ref stateB, eventsB, InputBits.None);
            if (stateB.Fighter(0).LogicState == FighterLogicState.BackDashLanding) landed = true;
        }
        Assert.True(landed);
        Assert.Equal(FighterLogicState.Standing, stateB.Fighter(0).LogicState);
    }

    [Fact]
    public void DeathResolutionAndRosterStayHidden()
    {
        var fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[] {
            FighterState.Create(0, 1000, -25, Facing.Right),
            FighterState.Create(1, 50, 25, Facing.Left) }, BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.HeavyPunch);
        for (int i = 0; i < 80; i++) Step(sim, ref state, events, InputBits.None);
        Assert.Equal(0, state.Fighter(1).Health);
        Assert.Contains(events, e => e.Type is BattleEventType.Knockout or BattleEventType.RoundEnded);
    }

    [Fact]
    public void DamageRoundingAndUnmodeledSourceVariablesArePinnedNotFaked()
    {
        // Source formula: Ceil((base+var(5))*fvar(1)*1000/145).
        // Engine dynamic damage computes round(floor(7*basis)*125/126); this matches
        // every normal and counter basis except basis 21 (5C/2C counter: 146 vs 145).
        var fighter = Zero();
        var fiveA = fighter.FindMoveById("CloneZero2000Normal200")!.Attacks[0];
        var fiveC = fighter.FindMoveById("CloneZero2000Normal210")!.Attacks[0];
        Assert.Equal((8, 10), (fiveA.DynamicDamage!.NormalBase, fiveA.DynamicDamage!.CounterBase));
        Assert.Equal((18, 21), (fiveC.DynamicDamage!.NormalBase, fiveC.DynamicDamage!.CounterBase));
        Assert.Equal(125, fiveC.GetPowerHit);
        // No placeholder special/super/max moves were fabricated for blocked CMD routes.
        // Guard-cancel 255 and dodge 705/755 use the source Pause(10,10) and guardCancel-only cost.
        var gc255 = fighter.FindMoveById("CloneZero2000Normal255")!;
        Assert.NotNull(gc255.SuperPause);
        Assert.Equal((10, 10), (gc255.SuperPause!.TimeFrames, gc255.SuperPause.MoveTimeFrames));
        Assert.Equal(1000, gc255.GuardCancel!.PowerCost);
        Assert.Equal(0, gc255.PowerCost);
        var dodgeGuard = new[] { "CloneZero2000Special705", "CloneZero2000Special755" };
        foreach (string id in dodgeGuard)
        {
            MoveDefinition dodge = fighter.FindMoveById(id)!;
            Assert.Equal((10, 10), (dodge.SuperPause!.TimeFrames, dodge.SuperPause.MoveTimeFrames));
            Assert.Equal(1000, dodge.GuardCancel!.PowerCost);
            Assert.Equal(0, dodge.PowerCost);
        }
        Assert.DoesNotContain(fighter.Moves, m => m.PowerCost > 0 || m.MaxMode is not null ||
            (m.SuperPause is not null && m.MoveId != "CloneZero2000Normal255" && !dodgeGuard.Contains(m.MoveId)) ||
            m.SuperTier != SuperTier.None || m.Projectiles.Count > 0);
        // Source NoAirGuard (Zero2k0.cns:56) is not fully expressible; only short hop guard is off.
        Assert.False(fighter.Movement.ShortHopCanGuard);
        // Source life-based DefenceMulSet (Zero2k0.cns:86-136) is constant 1 here.
        Assert.Equal((1, 1), (fighter.DamageRules!.DefenseMultiplier.Numerator,
            fighter.DamageRules.DefenseMultiplier.Denominator));
        Assert.Equal(HitDefDamageRounding.Ceil, fighter.DamageRules.HitDefRounding);
        Assert.Equal(ThrowDamageRounding.Ceil, fighter.DamageRules.ThrowRounding);
    }

    [Fact]
    public void CounterHitDynamicDamageMatchesSourceCeilFormula()
    {
        // Native: State -2 runs before the state change, so a Time=0 HitDef entered from neutral
        // latches var(5)=0 (normal basis) even though the opponent is already attacking.
        var fighters = new[] {
            FighterState.Create(0, 1000, -20, Facing.Right),
            FighterState.Create(1, 1000, 20, Facing.Left) with {
                LogicState = FighterLogicState.Startup,
                MoveId = "CloneZero2000Normal400",
                MoveStartedFrame = 0,
                MoveElapsedFrames = 0,
                PhaseRemainingFrames = 20 } };
        var state = new BattleState(0, fighters, BattleState.CurrentStateVersion);
        var sim = new BattleSimulation(new FightRoster(Zero(), Zero()));
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.HeavyPunch);
        var payload = Assert.Single(state.Fighter(0).HitDefPayloads!.Payloads);
        Assert.False(payload.Counter);
        Assert.Equal(125, payload.Damage);
        // Next tick var(5) is active, but the retained payload keeps the entry-frame value.
        Step(sim, ref state, events, InputBits.None);
        Assert.True(state.Fighter(0).DamageScript.CounterAge > 0);
        Assert.Equal(125, Assert.Single(state.Fighter(0).HitDefPayloads!.Payloads).Damage);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 40)
            Step(sim, ref state, events, InputBits.None);
        var hit = Assert.Single(events, e => e.Type == BattleEventType.Hit);
        Assert.Equal(125, hit.Amount);

        // 5A entered from neutral while the opponent attacks: native latches normal 56.
        var fightersA = new[] {
            FighterState.Create(0, 1000, -20, Facing.Right),
            FighterState.Create(1, 1000, 20, Facing.Left) with {
                LogicState = FighterLogicState.Startup,
                MoveId = "CloneZero2000Normal400",
                MoveStartedFrame = 0,
                MoveElapsedFrames = 0,
                PhaseRemainingFrames = 20 } };
        var stateA = new BattleState(0, fightersA, BattleState.CurrentStateVersion);
        var eventsA = new List<BattleEvent>();
        Step(sim, ref stateA, eventsA, InputBits.LightPunch);
        Assert.Equal(56, Assert.Single(stateA.Fighter(0).HitDefPayloads!.Payloads).Damage);
        guard = 0;
        while (!eventsA.Any(e => e.Type == BattleEventType.Hit) && guard++ < 40)
            Step(sim, ref stateA, eventsA, InputBits.None);
        Assert.Equal(56, eventsA.Single(e => e.Type == BattleEventType.Hit).Amount);
    }

    [Fact]
    public void CounterLatchFollowsSourceEntryStateAcrossCancelAndSimultaneousStart()
    {
        var fighter = Zero();
        // Simultaneous startup from neutral: both Time=0 HitDefs latch normal damage.
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[] {
            FighterState.Create(0, 1000, -30, Facing.Right),
            FighterState.Create(1, 1000, 30, Facing.Left) }, BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.HeavyPunch, InputBits.HeavyPunch);
        Assert.All(state.Fighter(0).HitDefPayloads!.Payloads, p =>
        {
            Assert.False(p.Counter);
            Assert.Equal(125, p.Damage);
        });
        Assert.All(state.Fighter(1).HitDefPayloads!.Payloads, p =>
        {
            Assert.False(p.Counter);
            Assert.Equal(125, p.Damage);
        });
        for (int i = 0; i < 40; i++) Step(sim, ref state, events, InputBits.None, InputBits.None);
        var hits = events.Where(e => e.Type == BattleEventType.Hit).ToArray();
        Assert.Equal(2, hits.Length);
        Assert.All(hits, hit => Assert.Equal(125, hit.Amount));

        // Cancel from a prior counter state: old StateNo 200 already qualifies for var(5),
        // so the new Time=0 HitDef latches the counter basis while the opponent is attacking.
        var simC = new BattleSimulation(new FightRoster(fighter, fighter));
        var stateC = new BattleState(0, new[] {
            FighterState.Create(0, 1000, -300, Facing.Right),
            FighterState.Create(1, 1000, 300, Facing.Left) with {
                LogicState = FighterLogicState.Startup, MoveId = "CloneZero2000Normal410",
                MoveStartedFrame = 0, MoveElapsedFrames = 0, PhaseRemainingFrames = 80 } },
            BattleState.CurrentStateVersion);
        var eventsC = new List<BattleEvent>();
        Step(simC, ref stateC, eventsC, InputBits.LightPunch);
        Assert.Equal("CloneZero2000Normal200", stateC.Fighter(0).MoveId);
        Assert.Equal(56, Assert.Single(stateC.Fighter(0).HitDefPayloads!.Payloads).Damage);
        while (stateC.Fighter(0).MoveElapsedFrames < 7)
            Step(simC, ref stateC, eventsC, InputBits.None);
        Assert.True(stateC.Fighter(0).DamageScript.CounterAge > 0);
        Step(simC, ref stateC, eventsC, InputBits.LightKick);
        Assert.Equal("CloneZero2000Normal220", stateC.Fighter(0).MoveId);
        var cancelPayload = Assert.Single(stateC.Fighter(0).HitDefPayloads!.Payloads);
        Assert.True(cancelPayload.Counter);
        Assert.Equal(69, cancelPayload.Damage);
    }

    [Fact]
    public void RetainedHitDefCounterModeFlowsThroughJsonLoaderAndAuthoring()
    {
        var fighter = Zero();
        var attack = fighter.FindMoveById("CloneZero2000Normal215")!.Attacks[0];
        Assert.Equal("normal215", attack.RetainedHitDef!.Identity);
        Assert.Equal(new[] { 0 }, attack.RetainedHitDef.Ticks);
        Assert.True(attack.RetainedHitDef.CounterUsesPreviousState);

        string path = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json");
        var loaded = NewKOF.BattleCore.Authoring.FighterAuthoring.Load(File.ReadAllText(path), path);
        Assert.True(loaded.Ok, loaded.Diagnostic?.Reason);
        var authored = loaded.View!.FindMove("CloneZero2000Normal215")!.Attacks[0].RetainedHitDef;
        Assert.NotNull(authored);
        Assert.Equal("normal215", authored!.Identity);
        Assert.Equal(new[] { 0 }, authored.Ticks);
        Assert.True(authored.CounterUsesPreviousState);
        Assert.Equal("Ceil", loaded.View.DamageRules!.ThrowRounding);
    }

    [Fact]
    public void UnsupportedSourceMechanicsArePinnedNotSilentlyFaked()
    {
        var fighter = Zero();
        // fvar(1)=1.25 in Counter/Armor mode and life-based DefenceMulSet are not
        // modelled: no MAX mode or mode activation command is fabricated.
        Assert.DoesNotContain(fighter.Commands, c => c.CommandId.Contains("Mode") || c.CommandId.Contains("MAX"));
        Assert.All(fighter.Moves, m => Assert.Null(m.MaxMode));
        Assert.Equal((1, 1), (fighter.DamageRules!.DefenseMultiplier.Numerator,
            fighter.DamageRules.DefenseMultiplier.Denominator));
        // HitDef priority (3/4/5/6,Hit) is not representable; only the engine's generic
        // strike-clash default remains, so no per-move priority is fabricated.
        Assert.True(fighter.AllowStrikeClash);
        // CMD `!MoveContact` whiff-only 2A/2B re-chain uses requiresWhiff with
        // AnimElem=7..15 (ticks 11..26) and both targets 400/420.
        var twoA = fighter.FindMoveById("CloneZero2000Normal400")!;
        Assert.Contains(twoA.Cancels, c => c.TargetMoveId == "CloneZero2000Normal400" &&
            c.RequiresWhiff && !c.AllowWhiff && c.AllowSameMove &&
            c.WindowFirstFrame == 11 && c.WindowLastFrame == 26);
        Assert.Contains(twoA.Cancels, c => c.TargetMoveId == "CloneZero2000Normal420" &&
            c.RequiresWhiff && !c.AllowWhiff && !c.AllowSameMove &&
            c.WindowFirstFrame == 11 && c.WindowLastFrame == 26);
        // MoveContact=[5,8] is now the exact [minimum, maximum] effective-tick range.
        var cancels = fighter.FindMoveById("CloneZero2000Normal200")!.Cancels;
        Assert.Contains(cancels, c => c.TargetMoveId == "CloneZero2000Normal225" &&
            c.RequiresHitConfirm && c.RequiresBlockConfirm &&
            c.MinimumContactAge == 5 && c.MaximumContactAge == 8);
        Assert.Contains(cancels, c => c.TargetMoveId == "CloneZero2000Normal225" &&
            c.RequiresWhiff && !c.AllowWhiff && c.WindowFirstFrame == 7);
        // Source NoAirGuard cannot disable full-jump air guard; only short hop is off.
        Assert.False(fighter.Movement.ShortHopCanGuard);
    }
}
