using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class Task3BufferTests
{
    private const InputBits A = InputBits.LightPunch, B = InputBits.LightKick;
    private const InputBits C = InputBits.HeavyPunch, D = InputBits.HeavyKick, Down = InputBits.Down;

    public static IEnumerable<object[]> Seats() =>
        from mode in new[] { "default", "mode1", "mode2" }
        from seat in new[] { 0, 1 }
        select new object[] { mode, seat };

    private static BattleSimulation Duel(string mode, int? cap = null)
    {
        string path = Path.GetFullPath($"../../../../../data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json",
            AppContext.BaseDirectory);
        var terry = FighterDataLoader.Load(File.ReadAllText(path), path);
        return new BattleSimulation(new FightRoster(terry, terry, cap, usePlayerRecoveryRules: true));
    }

    private static BattleState Start(int x) => new(0, [
        FighterState.Create(0, 1000, -x, Facing.Right) with { Power = 3000 },
        FighterState.Create(1, 1000, x, Facing.Left) with { Power = 3000 }
    ], BattleState.CurrentStateVersion);

    private static BattleState Step(BattleSimulation sim, BattleState state, int seat,
        InputBits own = 0, InputBits other = 0) =>
        sim.Step(state, new FrameInput(state.Frame, seat == 0 ? own : other, seat == 0 ? other : own)).State;

    // Play the actual jab or sweep to contact, hitstop and recovery. The first legal
    // counterattack is F29 for the jab and F108 after the scripted knockdown.
    private static BattleState Locked(BattleSimulation sim, int seat, bool sweep)
    {
        var state = Step(sim, Start(28), seat, other: sweep ? Down | D : A);
        while (state.Frame < (sweep ? 100 : 21))
            state = Step(sim, state, seat);
        var fighter = state.Fighter(seat);
        Assert.True(fighter.Health < 1000);
        Assert.Equal(sweep ? FighterLogicState.Wakeup : FighterLogicState.Hitstun, fighter.LogicState);
        Assert.Equal(sweep ? 8 : 9, fighter.StunRemainingFrames);
        return state;
    }

    private static FighterState Release(BattleSimulation sim, BattleState state, int seat,
        int wait, params InputBits[] sequence)
    {
        for (int tick = 0; tick <= wait; ++tick)
        {
            state = Step(sim, state, seat, tick < sequence.Length ? sequence[tick] : 0);
            if (tick < wait) Assert.Null(state.Fighter(seat).MoveId);
        }
        return state.Fighter(seat);
    }

    [Theory, MemberData(nameof(Seats))]
    public void ExpiredLockedMotionCannotBecomeItsDelayedSingleButton(string mode, int seat)
    {
        var sim = Duel(mode);
        var f = seat == 0 ? InputBits.Right : InputBits.Left;
        var b = seat == 0 ? InputBits.Left : InputBits.Right;
        foreach (bool sweep in new[] { false, true })
        {
            var state = Locked(sim, seat, sweep);
            // The motion is six ticks old. Re-decoding its physical edge two ticks
            // later for the chord window must never produce a free standing attack.
            Assert.Null(Release(sim, state, seat, 8, Down, Down | f, f | A).MoveId);
            Assert.Null(Release(sim, state, seat, 8, Down, Down | f, f | C).MoveId);
            Assert.Null(Release(sim, state, seat, 8, b, Down, f | B).MoveId);
            if (mode != "mode2")
            {
                Assert.Null(Release(sim, state, seat, 8, f, Down, Down | f | A).MoveId);
                Assert.Null(Release(sim, state, seat, 8, f, Down, Down | f | C).MoveId);
            }
            Assert.Equal("TerryStandLightPunch200",
                Release(sim, state, seat, 8, Down, Down | f, f | A, 0, 0, 0, A).MoveId);
        }
    }

    [Theory, MemberData(nameof(Seats))]
    public void PowerWaveRespectsBothFiveTickCapAndEarlierReleasedHelperExpiry(string mode, int seat)
    {
        var sim = Duel(mode);
        var f = seat == 0 ? InputBits.Right : InputBits.Left;
        string wave = mode == "default" ? "TerryPowerWave1000" : "TerryPowerWave1050";
        foreach (bool sweep in new[] { false, true })
        {
            var state = Locked(sim, seat, sweep);
            Assert.Equal(wave, Release(sim, state, seat, 8, 0, 0, 0, Down, Down | f, f | A).MoveId);
            Assert.Null(Release(sim, state, seat, 8, 0, 0, Down, Down | f, f | A).MoveId);
            Assert.Equal(wave, Release(sim, state, seat, 8, 0, Down, Down | f, f | A, A, A, A, A, A).MoveId);
            Assert.Null(Release(sim, state, seat, 8, Down, Down | f, f | A, A, A, A, A, A, A).MoveId);
        }
    }

    [Theory, MemberData(nameof(Seats))]
    public void LastCompleteAllowedInputWinsDuringHitstunWakeupAndMaxFreeze(string mode, int seat)
    {
        var sim = Duel(mode);
        foreach (bool sweep in new[] { false, true })
        {
            var state = Locked(sim, seat, sweep);
            Assert.Equal("TerryStandLightKick230", Release(sim, state, seat, 8, A, 0, 0, 0, B).MoveId);
            Assert.Equal("TerryStandLightPunch200", Release(sim, state, seat, 8, B, 0, 0, 0, A).MoveId);
            // CD has no authored ground queue. It cannot evict either ordinary button.
            Assert.Equal("TerryStandLightKick230", Release(sim, state, seat, 8, B, 0, 0, 0, C | D).MoveId);
            // 5D expires on its shorter command clock. Its predecessor stays retired.
            Assert.Null(Release(sim, state, seat, 8, A, 0, 0, 0, D).MoveId);
        }

        var max = Step(sim, Start(160), seat, other: A | B | C);
        Assert.Equal("TerryMaxActivate750", max.Fighter(1 - seat).MoveId);
        Assert.Equal("TerryStandLightKick230", Release(sim, max, seat, 8, A, 0, 0, 0, B).MoveId);
    }

    [Theory, MemberData(nameof(Seats))]
    public void BlockstunUsesTheSameGroundQueueWithoutSpendingGuardCancelPower(string mode, int seat)
    {
        var sim = Duel(mode);
        var f = seat == 0 ? InputBits.Right : InputBits.Left;
        var b = seat == 0 ? InputBits.Left : InputBits.Right;
        var state = Start(28);
        for (int t = 0; t < 18; t++) state = Step(sim, state, seat, b, t == 0 ? A : 0);
        Assert.Equal(FighterLogicState.Blockstun, state.Fighter(seat).LogicState);
        Assert.Equal(9, state.Fighter(seat).StunRemainingFrames);
        var kick = Release(sim, state, seat, 8, A, 0, 0, 0, B);
        Assert.Equal("TerryStandLightKick230", kick.MoveId);
        Assert.Equal(state.Fighter(seat).Power, kick.Power);
        Assert.Null(Release(sim, state, seat, 8, Down, Down | f, f | A).MoveId);
    }

    [Theory, MemberData(nameof(Seats))]
    public void UnqueuedGeyserDoesNotEvictAPreviousKickThroughTheLatePunchDecode(string mode, int seat)
    {
        var sim = Duel(mode);
        var state = Locked(sim, seat, false);
        var f = seat == 0 ? InputBits.Right : InputBits.Left;
        var b = seat == 0 ? InputBits.Left : InputBits.Right;
        var kick = Release(sim, state, seat, 8, B, 0, 0, Down, b, f | C);
        Assert.Equal("TerryStandLightKick230", kick.MoveId);
        Assert.Equal(state.Fighter(seat).Power, kick.Power);
        // With no earlier gesture, retain the existing fallback for an
        // unqueued 246A. Unlike 236A, no queued motion owns this A.
        Assert.Equal("TerryStandLightPunch200", Release(sim, state, seat, 8, Down, b, f | A).MoveId);
    }

    [Theory, MemberData(nameof(Seats))]
    public void SuperFlashKeepsTheLatestGestureOnlyAndHonorsPlayerZero(string mode, int seat)
    {
        foreach (int cap in new[] { 11, 0 })
        {
            var sim = Duel(mode, cap);
            var f = seat == 0 ? InputBits.Right : InputBits.Left;
            var b = seat == 0 ? InputBits.Left : InputBits.Right;
            var state = Start(180);
            foreach (var bits in new[] { Down, f, b | A })
                state = Step(sim, state, seat, other: bits);
            Assert.True(state.SuperPause.Frozen(seat));
            int wait = state.SuperPause.RemainingFrames;
            Assert.True(wait > 11);
            Assert.Equal(cap == 0 ? null : "TerryStandLightKick230",
                Release(sim, state, seat, wait, A, 0, 0, 0, B).MoveId);
            Assert.Equal(cap == 0 ? null : mode == "default" ? "TerryPowerWave1000" : "TerryPowerWave1050",
                Release(sim, state, seat, wait, Down, Down | f, f | A).MoveId);
        }
    }
}
