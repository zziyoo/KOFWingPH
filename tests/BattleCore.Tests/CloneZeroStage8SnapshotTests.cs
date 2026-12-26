using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

// Scope: these tests manually round-trip selected fields through System.Text.Json test
// records and rebuild a fresh BattleState/new arrays. This branch has no full production
// BattleState snapshot codec; do not treat these tests as full-object serialization.
public sealed class CloneZeroStage8SnapshotTests
{
    private const string N255 = "CloneZero2000Normal255";

    private sealed record GuardSnapshot(int Frame, int StateVersion, int? EntryPower, int Power,
        int Hitstop, int Stun, int Health);
    private sealed record PauseSnapshot(int Initiator, int Remaining, int Movetime,
        int Player1Movetime, int Player2Movetime);

    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17",
            "CloneZero2000.json")), "CloneZero2000");

    private static BattleSimulation Simulation(FighterDefinition zero) => new(
        new FightRoster(zero, zero),
        new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000), FixedPoint.Zero, FixedPoint.Zero));

    private static BattleState AtFirstGuardShake(int power, bool crouching, int defenderSeat)
    {
        FighterDefinition zero = Zero();
        BattleSimulation sim = Simulation(zero);
        FighterState p1 = FighterState.Create(0, 1500, -70, Facing.Right) with
        {
            Power = defenderSeat == 0 ? power : 0,
        };
        FighterState p2 = FighterState.Create(1, 1500, -10, Facing.Left) with
        {
            Power = defenderSeat == 1 ? power : 0,
        };
        BattleState state = new(0, [p1, p2], BattleState.CurrentStateVersion);
        for (int frame = 0; frame <= 12; frame++)
        {
            InputBits guard = frame >= (crouching ? 0 : 10)
                ? defenderSeat == 0 ? InputBits.Left : InputBits.Right : InputBits.None;
            if (crouching)
                guard |= InputBits.Down;
            InputBits attack = frame is 5 or 6 ? InputBits.HeavyKick : InputBits.None;
            FrameInput input = defenderSeat == 0
                ? new FrameInput(frame, guard, attack)
                : new FrameInput(frame, attack, guard);
            state = sim.Step(state, input).State;
            foreach (FighterState fighter in state.Fighters)
                fighter.Validate();
        }
        return state;
    }

    [Theory]
    [InlineData(980, false, 0, false)]
    [InlineData(1000, false, 0, true)]
    [InlineData(980, true, 0, false)]
    [InlineData(980, false, 1, false)]
    [InlineData(1000, false, 1, true)]
    public void GuardShakeEntryPowerSnapshotRoundTripsReplaysAndGatesVersion(
        int power, bool crouching, int defenderSeat, bool accepted)
    {
        FighterDefinition zero = Zero();
        BattleState before = AtFirstGuardShake(power, crouching, defenderSeat);
        FighterState defender = before.Fighter(defenderSeat);
        Assert.Equal(13, before.Frame);
        Assert.Equal(power, defender.BlockShakeEntryPower);
        Assert.True(defender.HitstopRemainingFrames > 0);

        // Version 30 may carry neither populated stage-8 snapshot field; a clean legacy state stays compatible.
        Assert.Throws<ArgumentException>(() =>
            new BattleState(before.Frame, [before.Fighter(0), before.Fighter(1)], 30));
        FighterState clean = defender with { BlockShakeEntryPower = null };
        FighterState[] cleanFighters = defenderSeat == 0 ? [clean, before.Fighter(1)] : [before.Fighter(0), clean];
        _ = new BattleState(before.Frame, cleanFighters, 30);

        // Actual field values go through JSON text; restored state uses freshly copied structs, not the old array.
        var payload = new GuardSnapshot(before.Frame, before.StateVersion, defender.BlockShakeEntryPower,
            defender.Power, defender.HitstopRemainingFrames, defender.StunRemainingFrames, defender.Health);
        GuardSnapshot parsed = JsonSerializer.Deserialize<GuardSnapshot>(JsonSerializer.Serialize(payload))!;
        Assert.Equal(power, parsed.EntryPower);
        FighterState restoredDefender = defender with
        {
            Power = parsed.Power,
            HitstopRemainingFrames = parsed.Hitstop,
            StunRemainingFrames = parsed.Stun,
            Health = parsed.Health,
            BlockShakeEntryPower = parsed.EntryPower,
        };
        FighterState restoredOpponent = before.Fighter(1 - defenderSeat) with { };
        FighterState[] restoredFighters = defenderSeat == 0
            ? [restoredDefender, restoredOpponent]
            : [restoredOpponent, restoredDefender];
        BattleState restored = new(parsed.Frame, restoredFighters, parsed.StateVersion, before.Round);
        Assert.NotSame(before.Fighters, restored.Fighters);
        Assert.Equal(before.Fighter(defenderSeat), restored.Fighter(defenderSeat));

        InputBits guard = crouching
            ? (defenderSeat == 0 ? InputBits.Left | InputBits.Down : InputBits.Right | InputBits.Down)
            : defenderSeat == 0 ? InputBits.Left : InputBits.Right;
        InputBits chord = guard | InputBits.HeavyPunch | InputBits.HeavyKick;
        FrameInput input = defenderSeat == 0
            ? new FrameInput(before.Frame, chord, InputBits.None)
            : new FrameInput(before.Frame, InputBits.None, chord);
        BattleSimulation originalSim = Simulation(zero);
        BattleSimulation restoredSim = Simulation(zero);
        BattleStepResult originalStep = originalSim.Step(before, input);
        BattleStepResult restoredStep = restoredSim.Step(restored, input);
        Assert.Equal(originalStep.State.Fighter(0), restoredStep.State.Fighter(0));
        Assert.Equal(originalStep.State.Fighter(1), restoredStep.State.Fighter(1));
        Assert.Equal(accepted, originalStep.State.Fighter(defenderSeat).MoveId == N255);
        Assert.Equal(accepted, restoredStep.State.Fighter(defenderSeat).MoveId == N255);
        // On the first shake snapshot the saved entry power (not the already-credited block reward) decides.
        Assert.Equal(accepted ? 20 : 1000, restoredStep.State.Fighter(defenderSeat).Power);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PerSeatAirComboPauseMovetimeSnapshotRoundTripsReplaysAndGatesVersion(int initiator)
    {
        FighterDefinition zero = Zero();
        BattleSimulation sim = Simulation(zero);
        FighterState p1 = FighterState.Create(0, 1500, -70, Facing.Right);
        FighterState p2 = FighterState.Create(1, 1500, -10, Facing.Left);
        BattleState state = new(0, [p1, p2], BattleState.CurrentStateVersion,
            superPause: new SuperPauseState(initiator, 60, 60));
        int guard = 0;
        while (state.SuperPause.Player1AirComboMovetime == 0 && state.SuperPause.Player2AirComboMovetime == 0)
        {
            Assert.True(guard++ < 40, "expected a launch while the later SuperPause was active");
            InputBits attack = guard is 6 or 7 ? InputBits.HeavyKick : InputBits.None;
            FrameInput input = initiator == 0
                ? new FrameInput(state.Frame, attack, InputBits.None)
                : new FrameInput(state.Frame, InputBits.None, attack);
            state = sim.Step(state, input).State;
            foreach (FighterState fighter in state.Fighters)
                fighter.Validate();
        }

        int victimSeat = 1 - initiator;
        SuperPauseState pause = state.SuperPause;
        Assert.True(pause.IsActive);
        Assert.Equal(LaunchReactionPhase.AirCombo231, state.Fighter(victimSeat).LaunchReaction?.Phase);
        Assert.Equal(11, victimSeat == 0 ? pause.Player1AirComboMovetime : pause.Player2AirComboMovetime);
        Assert.Equal(0, victimSeat == 0 ? pause.Player2AirComboMovetime : pause.Player1AirComboMovetime);
        Assert.False(pause.Frozen(victimSeat));

        // Populated per-seat pause allowance requires snapshot version 31; zero allowance stays v30 compatible.
        Assert.Throws<ArgumentException>(() => new BattleState(state.Frame,
            [state.Fighter(0), state.Fighter(1)], 30, superPause: pause));
        var cleanPause = new SuperPauseState(pause.Initiator, pause.RemainingFrames, pause.MovetimeRemaining);
        _ = new BattleState(state.Frame, [state.Fighter(0), state.Fighter(1)], 30, superPause: cleanPause);
        Assert.Throws<ArgumentException>(() => new BattleState(state.Frame,
            [state.Fighter(0), state.Fighter(1)], state.StateVersion,
            superPause: pause with { Player1AirComboMovetime = pause.RemainingFrames + 1 }));

        var payload = new PauseSnapshot(pause.Initiator, pause.RemainingFrames, pause.MovetimeRemaining,
            pause.Player1AirComboMovetime, pause.Player2AirComboMovetime);
        PauseSnapshot parsed = JsonSerializer.Deserialize<PauseSnapshot>(JsonSerializer.Serialize(payload))!;
        var restoredPause = new SuperPauseState(parsed.Initiator, parsed.Remaining, parsed.Movetime)
        {
            Player1AirComboMovetime = parsed.Player1Movetime,
            Player2AirComboMovetime = parsed.Player2Movetime,
        };
        BattleState restored = new(state.Frame,
            [state.Fighter(0) with { }, state.Fighter(1) with { }], state.StateVersion,
            state.Round, state.Projectiles, state.NextProjectileId, state.RoundTimerRemainingFrames,
            state.PendingThrow, state.ScriptedPause, state.ThrowLock, restoredPause, state.RoundOutro);
        Assert.Equal(pause, restoredPause);
        Assert.False(restoredPause.Frozen(victimSeat));

        BattleSimulation originalSim = Simulation(zero);
        BattleSimulation restoredSim = Simulation(zero);
        BattleState originalState = state;
        BattleState restoredState = restored;
        for (int step = 1; step <= 13; step++)
        {
            originalState = originalSim.Step(originalState, FrameInput.Empty(originalState.Frame)).State;
            restoredState = restoredSim.Step(restoredState, FrameInput.Empty(restoredState.Frame)).State;
            Assert.Equal(originalState.Fighter(0), restoredState.Fighter(0));
            Assert.Equal(originalState.Fighter(1), restoredState.Fighter(1));
            Assert.Equal(originalState.SuperPause, restoredState.SuperPause);
            int remaining = Math.Max(0, 11 - step);
            Assert.Equal(remaining, victimSeat == 0
                ? restoredState.SuperPause.Player1AirComboMovetime
                : restoredState.SuperPause.Player2AirComboMovetime);
            Assert.Equal(remaining == 0, restoredState.SuperPause.Frozen(victimSeat));
        }
    }
}
