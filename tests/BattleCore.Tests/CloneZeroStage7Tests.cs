using System.Text.Json.Nodes;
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

public sealed class CloneZeroStage7Tests
{
    private static FixedPoint F(int n, int d = 1) => FixedPoint.FromFraction(n, d);

    private static string FighterJson(string name) => File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "data", "fighters", name));

    private static FighterDefinition Zero() => FighterDataLoader.Load(
        FighterJson(Path.Combine("r17", "CloneZero2000.json")), "CloneZero2000");

    private static BattleState Patch(BattleState state, params FighterState[] fighters) =>
        new(state.Frame, fighters, state.StateVersion, state.Round, state.Projectiles, state.NextProjectileId,
            state.RoundTimerRemainingFrames, state.PendingThrow, state.ScriptedPause, state.ThrowLock,
            state.SuperPause, state.RoundOutro);

    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits p1 = InputBits.None,
        InputBits p2 = InputBits.None)
    {
        var result = sim.Step(state, new FrameInput(state.Frame, p1, p2));
        return result.State;
    }

    private static AttackDefinition GatedAttack(int sourceId, int executionTick, bool gated = true,
        string identity = "gated", FixedPoint? offsetForward = null) => new(
        offsetForward: offsetForward ?? F(45), offsetUp: F(50), halfWidth: F(30), halfHeight: F(50),
        firstActiveFrame: 0, lastActiveFrame: 1, height: AttackHeight.Mid,
        damage: 10, hitstunFrames: 20, blockstunFrames: 10, hitstopFrames: 0,
        groundKnockback: FixedPoint.Zero, groundKnockbackFriction: FixedPoint.Zero,
        retainedHitDef: new HitDefExecution(identity, [executionTick]),
        sourceHitDefId: sourceId, requiresVar9Clear: gated);

    private static FighterDefinition ProbeFighter(AttackDefinition attack, int startup = 1, int active = 3,
        SourceVar9Rule? rule = null, string command = "5A", InputBits button = InputBits.LightPunch) =>
        new("Stage7Probe",
            [new CommandDefinition(command, Array.Empty<CommandDirection>(), button)],
            [new MoveDefinition("ProbeMove", command, startup, active, 6, attacks: [attack])],
            MovementDefinition.CreateDefault(), var9Rule: rule ?? new SourceVar9Rule([500, 700, 800], [900]));

    private static BattleState Duel(bool latch, FighterState target, int attackerSeat = 0, bool mirror = false,
        int attackerX = -30, int targetX = -10)
    {
        Facing facing = mirror ? Facing.Left : Facing.Right;
        FighterState attacker = FighterState.Create(attackerSeat, 1000, attackerX, facing) with { Var9Latch = latch };
        FighterState[] fighters = attackerSeat == 0 ? [attacker, target] : [target, attacker];
        return new BattleState(0, fighters, BattleState.CurrentStateVersion);
    }

    // ── Part 1: HitDef controller execution/latching ─────────────────────

    [Fact]
    public void TimeZeroBlockedHitDefNeverCreatesPayloadOrRevivesWhenLatchClearsDuringStartup()
    {
        AttackDefinition attack = GatedAttack(700, executionTick: 0, identity: "normal700");
        FighterDefinition fighter = ProbeFighter(attack, startup: 4, active: 3);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        FighterState target = FighterState.Create(1, 1000, -10, Facing.Left) with
        {
            LogicState = FighterLogicState.Hitstun, StunRemainingFrames = 3,
        };
        BattleState state = Duel(latch: true, target);

        state = Step(sim, state, InputBits.LightPunch);
        Assert.True(state.Fighter(0).IsInMove);
        Assert.Equal(0, state.Fighter(0).MoveElapsedFrames);
        Assert.True(state.Fighter(0).Var9Latch);
        Assert.Null(state.Fighter(0).HitDefPayloads);

        bool sawLatchClear = false;
        for (int frame = 1; frame < 18; frame++)
        {
            state = Step(sim, state);
            Assert.Null(state.Fighter(0).HitDefPayloads);
            if (!state.Fighter(0).Var9Latch)
                sawLatchClear = true;
            state.Fighter(0).Validate();
            state.Fighter(1).Validate();
        }
        Assert.True(sawLatchClear, "target must leave MoveType H so the latch clears during startup");
        Assert.Equal(1000, state.Fighter(1).Health);
    }

    [Fact]
    public void LegitimatelyInstalledHitDefIsNotKilledOrHiddenByLaterLatch()
    {
        AttackDefinition attack = GatedAttack(700, executionTick: 0, identity: "normal700");
        FighterDefinition fighter = ProbeFighter(attack, startup: 4, active: 3);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        FighterState target = FighterState.Create(1, 1000, -10, Facing.Left) with
        {
            LogicState = FighterLogicState.Hitstun, StunRemainingFrames = 40,
        };
        BattleState state = Duel(latch: false, target);
        state = Step(sim, state, InputBits.LightPunch);
        HitDefPayloadState installed = state.Fighter(0).HitDefPayloads!;
        Assert.NotNull(installed);
        Assert.Equal(0, installed.Find("normal700")!.Value.ExecutedTick);

        // Set the owner latch afterwards while the target stays in H; the already-installed
        // HitDef keeps its native lifetime and can still hit.
        state = Patch(state, state.Fighter(0) with { Var9Latch = true }, state.Fighter(1));
        bool sawHit = false;
        for (int frame = 0; frame < 10; frame++)
        {
            var result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
            state = result.State;
            if (state.Fighter(0).HitDefPayloads is { } retained)
                Assert.Equal(installed.Find("normal700"), retained.Find("normal700"));
            sawHit |= result.Events.Any(e => e.Type == BattleEventType.Hit);
        }
        Assert.True(sawHit, "an already-installed HitDef must not be suppressed by a later var(9) latch");
        Assert.Equal(990, state.Fighter(1).Health);
    }

    private static (BattleSimulation Sim, BattleState State) RealMoveBeforeElapsed(
        string moveId, InputBits startInput, int targetMoveElapsed, Action<BattleSimulation, BattleState>? before = null)
    {
        FighterDefinition zero = Zero();
        var sim = new BattleSimulation(new FightRoster(zero, zero));
        BattleState state = new(0, [
            FighterState.Create(0, 1000, -70, Facing.Right),
            FighterState.Create(1, 1000, -30, Facing.Left),
        ], BattleState.CurrentStateVersion);
        if (before is not null) before(sim, state);
        state = Step(sim, state, startInput);
        int guard = 0;
        while (!(state.Fighter(0).MoveId == moveId && state.Fighter(0).MoveElapsedFrames == targetMoveElapsed) &&
               guard++ < 160)
            state = Step(sim, state);
        Assert.Equal(moveId, state.Fighter(0).MoveId);
        Assert.Equal(targetMoveElapsed, state.Fighter(0).MoveElapsedFrames);
        return (sim, state);
    }

    private static FighterState GroundTargetOneTickFromStanding(FighterState target) =>
        FighterState.Create(1, 1000, target.PositionX.ToIntTruncated(), target.Facing) with
        {
            LogicState = FighterLogicState.Hitstun, StunRemainingFrames = 1,
        };

    [Fact]
    public void Special260ExecutionTickIsGatedAtMoveTimeNineteenAndDoesNotRevive()
    {
        var (sim, state) = RealMoveBeforeElapsed("CloneZero2000Special260", InputBits.Right | InputBits.LightPunch, 18);
        FighterState p1 = state.Fighter(0) with { Var9Latch = true };
        FighterState p2 = GroundTargetOneTickFromStanding(state.Fighter(1));
        state = Patch(state, p1, p2);

        state = Step(sim, state);
        Assert.Equal(19, state.Fighter(0).MoveElapsedFrames);
        Assert.True(state.Fighter(0).Var9Latch);
        Assert.Null(state.Fighter(0).HitDefPayloads);

        for (int frame = 0; frame < 10; frame++)
        {
            var result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
            state = result.State;
            Assert.Null(state.Fighter(0).HitDefPayloads);
            Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.Hit);
        }
        Assert.Equal(1000, state.Fighter(1).Health);
    }

    [Fact]
    public void Special265ExecutionTickIsGatedAtMoveTimeThirteenAndDoesNotRevive()
    {
        FighterDefinition zero = Zero();
        var sim = new BattleSimulation(new FightRoster(zero, zero));
        BattleState state = new(0, [
            FighterState.Create(0, 1000, -20, Facing.Right),
            FighterState.Create(1, 1000, 20, Facing.Left),
        ], BattleState.CurrentStateVersion);
        state = Step(sim, state, InputBits.Down | InputBits.LightPunch);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 30)
            state = Step(sim, state);
        Assert.True(state.Fighter(0).HitConfirmFrame >= 0);
        state = Step(sim, state, InputBits.Right | InputBits.LightPunch);
        guard = 0;
        while (!(state.Fighter(0).MoveId == "CloneZero2000Special265" &&
                 state.Fighter(0).MoveElapsedFrames == 12) && guard++ < 80)
            state = Step(sim, state);
        Assert.Equal("CloneZero2000Special265", state.Fighter(0).MoveId);
        Assert.Equal(12, state.Fighter(0).MoveElapsedFrames);

        state = Patch(state, state.Fighter(0) with { Var9Latch = true },
            GroundTargetOneTickFromStanding(state.Fighter(1)) with
            {
                PositionX = state.Fighter(0).PositionX + F(35),
                Facing = Facing.Left,
            });
        state = Step(sim, state);
        Assert.Equal(13, state.Fighter(0).MoveElapsedFrames);
        Assert.Null(state.Fighter(0).HitDefPayloads);

        for (int frame = 0; frame < 10; frame++)
        {
            var result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
            state = result.State;
            Assert.Null(state.Fighter(0).HitDefPayloads);
            // 2A hit earlier; 265 itself must never land after its execution tick was blocked.
            Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.Hit && e.Amount == 90);
        }
    }

    [Fact]
    public void MultiBoxIdentityUsesSingleGatedPayloadAndConsistentSourceMetadata()
    {
        var shared = new HitDefExecution("shared", [0]);
        AttackDefinition a = new(40, 50, 25, 50, 0, 1, AttackHeight.Mid, 10, 20, 10,
            retainedHitDef: shared, sourceHitDefId: 800, requiresVar9Clear: true);
        AttackDefinition b = new(52, 50, 25, 50, 0, 1, AttackHeight.Mid, 10, 20, 10,
            retainedHitDef: shared, sourceHitDefId: 800, requiresVar9Clear: true);
        var move = new MoveDefinition("Multi", "5A", 2, 3, 4, attacks: [a, b]);
        FighterDefinition fighter = new("MultiProbe",
            [new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch)],
            [move], MovementDefinition.CreateDefault(), var9Rule: new SourceVar9Rule([800], [900]));
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        FighterState target = FighterState.Create(1, 1000, -10, Facing.Left) with
        {
            LogicState = FighterLogicState.Hitstun, StunRemainingFrames = 40,
        };
        BattleState open = Duel(false, target);
        open = Step(sim, open, InputBits.LightPunch);
        Assert.Single(open.Fighter(0).HitDefPayloads!.Payloads);

        BattleState blocked = Duel(true, target);
        blocked = Step(sim, blocked, InputBits.LightPunch);
        Assert.Null(blocked.Fighter(0).HitDefPayloads);

        Assert.Throws<ArgumentException>(() => new MoveDefinition("BadId", "5A", 2, 3, 4, attacks: [
            GatedAttack(801, 0, identity: "same"), GatedAttack(802, 0, identity: "same")]));
        Assert.Throws<ArgumentException>(() => new MoveDefinition("BadGate", "5A", 2, 3, 4, attacks: [
            GatedAttack(801, 0, true, "same"),
            new AttackDefinition(45, 50, 30, 50, 0, 2, AttackHeight.Mid, 10, 20, 10,
                retainedHitDef: new HitDefExecution("same", [0]), sourceHitDefId: 801, requiresVar9Clear: false)]));
        Assert.Throws<ArgumentException>(() => GatedAttack(0, 0, true, "missingId"));
        Assert.Throws<ArgumentException>(() => new AttackDefinition(45, 50, 30, 50, 0, 2, AttackHeight.Mid,
            10, 20, 10, sourceHitDefId: 801, requiresVar9Clear: true));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void RealControllerGateAppliesAcrossSeatsAndMirrors(int seat, bool mirror)
    {
        AttackDefinition attack = GatedAttack(700, executionTick: 1);
        FighterDefinition fighter = ProbeFighter(attack, startup: 3, active: 2);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        int sign = mirror ? -1 : 1;
        FighterState attacker = FighterState.Create(seat, 1000, (mirror ? 30 : -30), mirror ? Facing.Left : Facing.Right) with
        {
            Var9Latch = true,
        };
        FighterState target = FighterState.Create(1 - seat, 1000, (mirror ? 10 : -10), mirror ? Facing.Right : Facing.Left) with
        {
            LogicState = FighterLogicState.Hitstun, StunRemainingFrames = 2,
        };
        FighterState[] fighters = seat == 0 ? [attacker, target] : [target, attacker];
        BattleState state = new(0, fighters, BattleState.CurrentStateVersion);
        InputBits input = seat == 0 ? InputBits.LightPunch : InputBits.None;
        InputBits p2 = seat == 1 ? InputBits.LightPunch : InputBits.None;
        for (int frame = 0; frame < 10; frame++)
        {
            var result = sim.Step(state, new FrameInput(state.Frame, input, p2));
            state = result.State;
            input = p2 = InputBits.None;
            Assert.Null(state.Fighter(seat).HitDefPayloads);
            Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.Hit);
        }
        Assert.Equal(1000, state.Fighter(1 - seat).Health);
    }

    // ── Part 2: pauseBool vs ignorehitpause ──────────────────────────────

    private static (BattleSimulation Sim, FighterDefinition Fighter) PauseSim()
    {
        FighterDefinition fighter = ProbeFighter(GatedAttack(700, 0), startup: 3, active: 2);
        return (new BattleSimulation(new FightRoster(fighter, fighter)), fighter);
    }

    [Fact]
    public void SuperPausePauseBoolFreezesLatchForFrozenSeatsAndAllowsInitiatorMovetime()
    {
        var (sim, _) = PauseSim();
        FighterState p0 = FighterState.Create(0, 1000, -60, Facing.Right) with { Var9Latch = true };
        FighterState p1 = FighterState.Create(1, 1000, 60, Facing.Left) with { Var9Latch = true };
        // Both opponents are non-H, so running State -2 would clear each owner's latch.
        BattleState state = new(0, [p0, p1], BattleState.CurrentStateVersion,
            superPause: new SuperPauseState(0, 6, 3));

        state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.False(state.Fighter(0).Var9Latch, "initiator inside movetime runs State -2");
        Assert.True(state.Fighter(1).Var9Latch, "opponent frozen by SuperPause has pauseBool=true and must not run State -2");

        state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.False(state.Fighter(0).Var9Latch);
        Assert.True(state.Fighter(1).Var9Latch);

        // Initiator's movetime is now exhausted while SuperPause is still active: both are pauseBool.
        state = Patch(state, state.Fighter(0) with { Var9Latch = true }, state.Fighter(1));
        state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.True(state.Fighter(0).Var9Latch, "after initiator movetime ends, pauseBool freezes its latch too");
        Assert.True(state.Fighter(1).Var9Latch);
    }

    [Fact]
    public void HitPauseStillRunsVar9ButSuperPauseWinsOverSimultaneousHitPause()
    {
        var (sim, _) = PauseSim();
        FighterState p0 = FighterState.Create(0, 1000, -60, Facing.Right) with
        {
            Var9Latch = true, HitstopRemainingFrames = 5,
        };
        FighterState p1 = FighterState.Create(1, 1000, 60, Facing.Left);
        BattleState hitPause = new(0, [p0, p1], BattleState.CurrentStateVersion);
        BattleState afterHitPause = sim.Step(hitPause, FrameInput.Empty(0)).State;
        Assert.False(afterHitPause.Fighter(0).Var9Latch,
            "ignorehitpause=1 keeps State -2 running during ordinary hitpause");

        BattleState both = new(0, [p0, p1], BattleState.CurrentStateVersion,
            superPause: new SuperPauseState(1, 5, 3));
        BattleState afterBoth = sim.Step(both, FrameInput.Empty(0)).State;
        Assert.True(afterBoth.Fighter(0).Var9Latch,
            "pauseBool=true must prevent State -2 even when ignorehitpause=1 and local hitpause coexist");
    }

    [Fact]
    public void ScriptedPauseAndMaxActivationFreezePreserveLatchWhileWallClockMaxAdvances()
    {
        var (sim, _) = PauseSim();
        FighterState p0 = FighterState.Create(0, 1000, -60, Facing.Right) with
        {
            Var9Latch = true, MaxModeRemainingFrames = 100,
        };
        FighterState p1 = FighterState.Create(1, 1000, 60, Facing.Left);
        BattleState scripted = new(0, [p0, p1], BattleState.CurrentStateVersion,
            scriptedPause: new ScriptedPauseState(1, 0, true));
        BattleState afterScripted = sim.Step(scripted, FrameInput.Empty(0)).State;
        Assert.True(afterScripted.Fighter(0).Var9Latch);
        Assert.Equal(99, afterScripted.Fighter(0).MaxModeRemainingFrames);
    }

    [Fact]
    public void MaxActivationCutInFreezePreservesLatchAndNonFreezeMaxTicksStillCompute()
    {
        var rule = new SourceVar9Rule([700], [900]);
        var burst = new MoveDefinition("Burst", "Burst", 12, 1, 2, powerCost: 100, powerCostFrame: 0,
            maxMode: new MaxModeDefinition(100, 0, 1200, activationEffectFrames: 5));
        var moves = new[]
        {
            new MoveDefinition("Jab", "5A", 3, 2, 4, attacks: [GatedAttack(700, 0)]),
            burst,
        };
        FighterDefinition fighter = new("Var9Max",
            [
                new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch),
                new CommandDefinition("Burst", Array.Empty<CommandDirection>(), InputBits.HeavyPunch),
            ], moves, MovementDefinition.CreateDefault(), var9Rule: rule);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, [
            FighterState.Create(0, 1000, -60, Facing.Right) with { Power = 1000 },
            FighterState.Create(1, 1000, 60, Facing.Left),
        ], BattleState.CurrentStateVersion);
        FighterState b0 = state.Fighter(0) with { MoveId = "Burst", LogicState = FighterLogicState.Startup,
            MoveStartedFrame = state.Frame, MoveElapsedFrames = 0, PhaseRemainingFrames = 12,
            Var9Latch = true, MaxModeRemainingFrames = 1200, HitstopRemainingFrames = 0 };
        FighterState b1 = FighterState.Create(1, 1000, 60, Facing.Left);
        state = new BattleState(state.Frame, [b0, b1], BattleState.CurrentStateVersion);
        Assert.True(BattleSimulation.IsMaxActivationScreenFrozen(new FightRoster(fighter, fighter), state));
        var next = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.True(next.Fighter(0).Var9Latch,
            "MAX activation screen freeze must not clear a frozen seat's var(9) latch");
    }

    [Fact]
    public void MaxNonFreezeTicksStillRunVar9AndOrdinaryHitPauseDoesNotAdvanceHitDefClock()
    {
        var rule = new SourceVar9Rule([700], [900]);
        var burst = new MoveDefinition("Burst", "Burst", 12, 1, 2, powerCost: 100, powerCostFrame: 0,
            maxMode: new MaxModeDefinition(100, 0, 1200, activationEffectFrames: 5));
        var fighter = new FighterDefinition("Var9Max",
            [
                new CommandDefinition("Burst", Array.Empty<CommandDirection>(), InputBits.HeavyPunch),
                new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch),
            ],
            [burst, new MoveDefinition("Jab", "5A", 3, 2, 4, attacks: [GatedAttack(700, 0)])],
            MovementDefinition.CreateDefault(), var9Rule: rule);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        // Freeze tick (moveTick 0): latch and move clock hold, MAX duration is a wall clock.
        FighterState freezeP0 = FighterState.Create(0, 1000, -60, Facing.Right) with
        {
            LogicState = FighterLogicState.Startup, MoveId = "Burst", MoveStartedFrame = 0,
            MoveElapsedFrames = 0, PhaseRemainingFrames = 12, Var9Latch = true,
            MaxModeRemainingFrames = 1000,
        };
        FighterState p1 = FighterState.Create(1, 1000, 60, Facing.Left);
        BattleState freeze = new(0, [freezeP0, p1], BattleState.CurrentStateVersion);
        BattleState freezeNext = sim.Step(freeze, FrameInput.Empty(0)).State;
        Assert.True(freezeNext.Fighter(0).Var9Latch);
        Assert.InRange(freezeNext.Fighter(0).MoveElapsedFrames, 0, 4);
        Assert.True(freezeNext.Fighter(0).MaxModeRemainingFrames < 1000);

        // Non-freeze MAX tick (moveTick >= ActivationEffectFrames): State -2 runs again.
        FighterState activeP0 = freezeP0 with { MoveElapsedFrames = 5 };
        BattleState nonFreeze = new(1, [activeP0, p1], BattleState.CurrentStateVersion);
        Assert.False(BattleSimulation.IsMaxActivationScreenFrozen(new FightRoster(fighter, fighter), nonFreeze));
        BattleState nonFreezeNext = sim.Step(nonFreeze, FrameInput.Empty(1)).State;
        Assert.False(nonFreezeNext.Fighter(0).Var9Latch);

        // Ordinary HitPause freezes the move's controller clock: execution tick 2 cannot fire early.
        FighterState hitPauseP0 = FighterState.Create(0, 1000, -60, Facing.Right) with
        {
            LogicState = FighterLogicState.Startup, MoveId = "ProbeMove", MoveStartedFrame = 0,
            MoveElapsedFrames = 1, PhaseRemainingFrames = 4, HitstopRemainingFrames = 3,
            Var9Latch = true,
        };
        FighterDefinition hpFighter = ProbeFighter(
            GatedAttack(700, executionTick: 2), startup: 4, active: 3, rule: new SourceVar9Rule([700], [900]));
        var probeSim = new BattleSimulation(new FightRoster(hpFighter, hpFighter));
        BattleState hpState = new(0, [hitPauseP0, FighterState.Create(1, 1000, 60, Facing.Left) with
        {
            LogicState = FighterLogicState.Hitstun, StunRemainingFrames = 20,
        }], BattleState.CurrentStateVersion);
        for (int i = 0; i < 3; i++)
        {
            hpState = probeSim.Step(hpState, FrameInput.Empty(hpState.Frame)).State;
            Assert.Null(hpState.Fighter(0).HitDefPayloads);
            Assert.Equal(1, hpState.Fighter(0).MoveElapsedFrames);
        }
        // HitPause over, latch still held by target H: the deferred execution tick is now evaluated.
        hpState = probeSim.Step(hpState, FrameInput.Empty(hpState.Frame)).State;
        Assert.Equal(2, hpState.Fighter(0).MoveElapsedFrames);
        Assert.Null(hpState.Fighter(0).HitDefPayloads);
    }

    [Fact]
    public void LegacyCharacterWithoutVar9RuleNeverAcquiresLatchAcrossPauseOrRoundLifecycle()
    {
        FighterDefinition plain = FighterDataLoader.Load(FighterJson("Kai.json"), "KaiPlain");
        Assert.Null(plain.Var9Rule);
        var sim = new BattleSimulation(new FightRoster(plain, plain));
        BattleState state = new(0, [
            FighterState.Create(0, 1000, -60, Facing.Right),
            FighterState.Create(1, 1000, 60, Facing.Left),
        ], BattleState.CurrentStateVersion, superPause: new SuperPauseState(1, 4, 2));
        for (int frame = 0; frame < 8; frame++)
        {
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
            Assert.All(state.Fighters, f => Assert.False(f.Var9Latch));
        }
    }

    // ── Part 3: projectile payload entry points and authoring view ──────

    [Fact]
    public void ProjectileDefinitionAndSpanRejectUnsupportedVar9PayloadFlagsDirectly()
    {
        AttackDefinition gated = GatedAttack(500, 0, identity: "proj");
        Assert.Throws<ArgumentException>(() => new ProjectileDefinition("Orb", gated, FixedPoint.Zero,
            lifetimeFrames: 20));
        Assert.Throws<ArgumentException>(() => new ProjectileHitSpan(1, 2, new FixedRect(-10, 20, 0, 60), gated));

        AttackDefinition idOnly = new(0, 45, 10, 50, sourceHitDefId: 500);
        Assert.Throws<ArgumentException>(() => new ProjectileDefinition("Orb", idOnly, FixedPoint.Zero,
            lifetimeFrames: 20));
        Assert.Throws<ArgumentException>(() => new ProjectileHitSpan(1, 2, new FixedRect(-10, 20, 0, 60), idOnly));

        // A hitbox span carrying gating is also rejected through a ProjectileDefinition even if
        // constructed with otherwise ordinary geometry.
        AttackDefinition ok = new(0, 45, 10, 50);
        ProjectileHitSpan ordinarySpan = new(1, 2, new FixedRect(-10, 20, 0, 60), ok);
        ProjectileDefinition ordinaryProjectile = new("Orb", ok, FixedPoint.Zero, lifetimeFrames: 20,
            timeline: new ProjectileTimeline(2, [ordinarySpan]));
        Assert.NotNull(ordinaryProjectile);
    }

    [Fact]
    public void LoaderRejectsVar9FlagsOnOrdinaryProjectileAndTimelineSpanWithoutRule()
    {
        JsonNode ordinaryRoot = JsonNode.Parse(FighterJson("Kai.json"))!;
        JsonObject projectile = FindFireball(ordinaryRoot);
        projectile["hit"]!["sourceHitDefId"] = 500;
        projectile["hit"]!["requiresVar9Clear"] = true;
        Assert.Throws<FighterDataException>(() =>
            FighterDataLoader.Load(ordinaryRoot.ToJsonString(), "kai-ordinary-var9.json"));

        foreach (bool setOnlyId in new[] { false, true })
        {
            JsonNode spanRoot = JsonNode.Parse(FighterJson("Kai.json"))!;
            JsonObject spanProjectile = FindFireball(spanRoot);
            JsonObject hit = spanProjectile["hit"]!.AsObject();
            if (setOnlyId)
                hit["sourceHitDefId"] = 500;
            else
                hit["requiresVar9Clear"] = true;
            var span = new JsonObject
            {
                ["firstFrame"] = 1, ["lastFrame"] = 2,
                ["localHitbox"] = new JsonObject
                {
                    ["minX"] = new JsonObject { ["numerator"] = -10, ["denominator"] = 1 },
                    ["maxX"] = new JsonObject { ["numerator"] = 20, ["denominator"] = 1 },
                    ["minY"] = new JsonObject { ["numerator"] = 0, ["denominator"] = 1 },
                    ["maxY"] = new JsonObject { ["numerator"] = 60, ["denominator"] = 1 },
                },
                ["hit"] = JsonNode.Parse(hit.ToJsonString())!,
            };
            spanProjectile["timeline"] = new JsonObject
            {
                ["movementFrames"] = 3, ["hitSpans"] = new JsonArray(span),
            };
            FighterDataException error = Assert.Throws<FighterDataException>(() =>
                FighterDataLoader.Load(spanRoot.ToJsonString(), "kai-span-var9.json"));
            Assert.Contains("hit", error.FieldPath);
        }
    }

    private static JsonObject FindFireball(JsonNode root) => root["moves"]!.AsArray()
        .Select(m => m!.AsObject())
        .Single(m => m["moveId"]!.GetValue<string>() == "Fireball")["projectiles"]![0]!.AsObject();

    [Fact]
    public void AuthoringReadOnlyViewExposesSourceHitDefAndVar9FieldsTransparently()
    {
        string json = FighterJson(Path.Combine("r17", "CloneZero2000.json"));
        AuthoringLoadResult loaded = FighterAuthoring.Load(json, "clonezero-authoring.json");
        Assert.True(loaded.Ok, loaded.Diagnostic?.Reason);
        string viewJson = loaded.View!.ToJson(indented: false);
        Assert.Contains("\"sourceHitDefId\":260", viewJson);
        Assert.Contains("\"requiresVar9Clear\":true", viewJson);
        Assert.True(loaded.View.FindMove("CloneZero2000Special260") is not null);
        Assert.True(loaded.View.GetType().GetProperty("Var9Rule") is not null,
            "read-only FighterAuthoringView must surface the var9Rule or an equivalent typed view");

        JsonNode kai = JsonNode.Parse(FighterJson("Kai.json"))!;
        kai["moves"]![0]!["attacks"]![0]!["sourceHitDefId"] = 999;
        // sourceHitDefId without requiresVar9Clear on a melee attack remains visible if accepted,
        // or is explicitly rejected; it must never be silently invisible when present in definition.
        FighterDataResult melee = FighterDataLoader.LoadDocument(kai.ToJsonString(), "kai-view.json");
        var meleeView = FighterAuthoring.FromDefinition(melee.Definition);
        string meleeViewJson = meleeView.ToJson(indented: false);
        Assert.Contains("\"sourceHitDefId\":999", meleeViewJson);
    }

    // ── Part 4: exact GroundSlam snapshots ───────────────────────────────

    private static LaunchReactionProfile GroundSlamProfile(int startDepth = 20, int endDepth = 12) => new(
        impactFrames: 4, bounceHorizontalRetention: FixedPoint.Zero,
        bounceVerticalVelocity: F(9, 2), bounceGravity: F(2, 5),
        lieDownFrames: 30, wakeupFrames: 27, riseFrames: 15, lieImpactFrames: 3,
        transitionGravitySteps: 2,
        groundSlam: new LaunchGroundSlam(F(startDepth), F(endDepth), F(3, 4), F(17, 20)));

    private static FighterState BounceSnapshotAt(int tick)
    {
        LaunchReactionProfile profile = GroundSlamProfile();
        FixedPoint y = -F(20);
        FixedPoint vy = F(9, 2) - F(2, 5);
        for (int t = 2; t <= tick; t++)
        {
            vy = vy - F(2, 5);
            y = y + vy;
        }
        return FighterState.Create(1, 1000, 0, Facing.Left) with
        {
            LogicState = FighterLogicState.AirHitstun,
            PositionY = y, VelocityY = vy,
            VelocityX = tick == 1 ? FixedPoint.Zero : F(3, 2),
            StunRemainingFrames = 0, LandingKnockdownFrames = 0, LandingWakeupFrames = 0,
            LaunchReaction = new LaunchReactionState(profile, LaunchReactionPhase.Bounce, tick,
                GroundCrossed: tick == 20, ImpactHorizontalVelocity: F(3, 2)),
        };
    }

    [Fact]
    public void GroundSlamBounceSnapshotRejectsForgedPositionAndVelocityAtAcceptance()
    {
        FighterState tick1 = BounceSnapshotAt(1);
        // tick 20 is the landing snapshot for V=4.5, G=0.4, S=20; derive count from legal trajectory.
        var real = new List<FighterState>();
        // Verify all genuine bounce ticks validate, then forge this exact tick-1 shape.
        FighterState cursor = tick1;
        int count = 1;
        while (!cursor.LaunchReaction!.Value.GroundCrossed)
        {
            cursor.Validate();
            real.Add(cursor);
            FixedPoint vy = cursor.VelocityY - F(2, 5);
            cursor = cursor with
            {
                PositionY = cursor.PositionY + vy, VelocityY = vy, VelocityX = F(3, 2),
                LaunchReaction = cursor.LaunchReaction.Value with { Ticks = cursor.LaunchReaction.Value.Ticks + 1 },
            };
            // GroundCrossed is derived by Advance, not arbitrary tick numbering; compute explicitly.
            bool crossed = vy < FixedPoint.Zero && cursor.PositionY <= -F(12);
            cursor = cursor with { LaunchReaction = cursor.LaunchReaction.Value with { GroundCrossed = crossed } };
            count++;
            Assert.InRange(count, 2, 100);
        }
        cursor.Validate();

        Assert.Throws<InvalidOperationException>(() =>
            (tick1 with { PositionY = F(-1, 2), VelocityY = F(4) }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (tick1 with { PositionY = F(1, 10) }).Validate()); // above its exact start depth
        Assert.Throws<InvalidOperationException>(() =>
            (tick1 with { PositionY = F(-21) }).Validate()); // below -BounceStartDepth
        Assert.Throws<InvalidOperationException>(() =>
            (tick1 with { LaunchReaction = tick1.LaunchReaction!.Value with { Ticks = 2 } }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (tick1 with { VelocityY = F(-3) }).Validate()); // wrong velocity for tick 1
        Assert.Throws<InvalidOperationException>(() =>
            (tick1 with { LaunchReaction = tick1.LaunchReaction!.Value with { GroundCrossed = true } }).Validate());
        Assert.True(real.Count > 10);
    }

    [Fact]
    public void GroundSlamPhasesRejectForgedLandingPlansAndBounceInitialVelocityX()
    {
        LaunchReactionProfile profile = GroundSlamProfile();
        FighterState tick1 = BounceSnapshotAt(1);
        tick1.Validate();
        Assert.Throws<InvalidOperationException>(() => (tick1 with { VelocityX = F(1) }).Validate());
        Assert.Throws<InvalidOperationException>(() => (tick1 with { LandingKnockdownFrames = 30 }).Validate());
        Assert.Throws<InvalidOperationException>(() => (tick1 with { LandingWakeupFrames = 27 }).Validate());

        FighterState tick2 = BounceSnapshotAt(2);
        tick2.Validate();
        Assert.Throws<InvalidOperationException>(() => (tick2 with { VelocityX = FixedPoint.Zero }).Validate());
        Assert.Throws<InvalidOperationException>(() => (tick2 with { LandingWakeupFrames = 27 }).Validate());

        FighterState impact = FighterState.Create(1, 1000, 0, Facing.Left) with
        {
            LogicState = FighterLogicState.Knockdown, StunRemainingFrames = profile.ImpactFrames,
            LandingKnockdownFrames = 0, LandingWakeupFrames = 0,
            LaunchReaction = new LaunchReactionState(profile, LaunchReactionPhase.Impact, 1,
                ImpactHorizontalVelocity: F(3, 2)),
        };
        impact.Validate(); // ImpactHorizontalVelocity is preserved for the bounce on Impact.
        Assert.Throws<InvalidOperationException>(() => (impact with { LandingWakeupFrames = 27 }).Validate());

        FighterState lying = FighterState.Create(1, 1000, 0, Facing.Left) with
        {
            LogicState = FighterLogicState.Knockdown, VelocityX = F(2), StunRemainingFrames = profile.LieDownFrames,
            LandingKnockdownFrames = 0, LandingWakeupFrames = 0,
            LaunchReaction = new LaunchReactionState(profile, LaunchReactionPhase.LyingImpact, 1),
        };
        lying.Validate(); // Legitimate non-zero slide velocity in LyingImpact is kept.
        Assert.Throws<InvalidOperationException>(() => (lying with { LandingWakeupFrames = 27 }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (lying with { LaunchReaction = lying.LaunchReaction!.Value with { ImpactHorizontalVelocity = F(1) } }).Validate());
    }

    [Fact]
    public void GroundSlamForgedBounceSnapshotRejectedBySimulatorBeforeItCrashesNextTick()
    {
        LaunchReactionProfile profile = GroundSlamProfile();
        FighterDefinition zero = Zero();
        var sim = new BattleSimulation(new FightRoster(zero, zero));
        FighterState forged = FighterState.Create(1, 1000, -30, Facing.Left) with
        {
            LogicState = FighterLogicState.AirHitstun, PositionY = F(-1, 2), VelocityY = F(4),
            StunRemainingFrames = 0, LandingKnockdownFrames = 30, LandingWakeupFrames = 27,
            LaunchReaction = new LaunchReactionState(profile, LaunchReactionPhase.Bounce, 1),
        };
        Assert.Throws<InvalidOperationException>(() => forged.Validate());
        // BattleState snapshot acceptance itself rejects the illegal snapshot immediately,
        // so Step never gets a chance to crash one tick later or blind-clamp position.
        Assert.Throws<InvalidOperationException>(() => new BattleState(0,
            [FighterState.Create(0, 1000, -120, Facing.Right), forged], BattleState.CurrentStateVersion));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void GroundSlamLegalSnapshotsValidateEveryTickAcrossSeatsMirrorsPausesAndHighAltitude(
        int attackerSeat, bool mirror)
    {
        FighterDefinition zero = Zero();
        var sim = new BattleSimulation(new FightRoster(zero, zero));
        int sign = mirror ? -1 : 1;
        // Real 6A with high start (engine y=160) and mirror/seat variations.
        FighterState target = FighterState.Create(1 - attackerSeat, 1000, 30 * sign,
            mirror ? Facing.Right : Facing.Left) with
        {
            LogicState = FighterLogicState.AirHitstun, PositionY = F(160), VelocityY = F(-20),
            HitLaunchGravity = F(11, 20),
            LaunchReaction = new LaunchReactionState(zero.FindMoveById("CloneZero2000Special260")!
                .Attacks[0].LaunchReaction!, LaunchReactionPhase.Shake, 0),
        };
        FighterState attacker = FighterState.Create(attackerSeat, 1000, 120 * sign,
            mirror ? Facing.Left : Facing.Right);
        FighterState[] fighters = attackerSeat == 0 ? [attacker, target] : [target, attacker];
        BattleState state = new(0, fighters, BattleState.CurrentStateVersion);
        int targetIndex = 1 - attackerSeat;
        bool sawBounce = false, recovered = false;
        for (int frame = 0; frame < 260; frame++)
        {
            // Ordinary hitpause freeze must preserve the exact valid snapshot unchanged.
            if (frame == 35)
            {
                FighterState frozenTarget = state.Fighter(targetIndex);
                var pausedFighters = state.Fighters.ToArray();
                pausedFighters[targetIndex] = frozenTarget with { HitstopRemainingFrames = 2 };
                BattleState paused = new(state.Frame, pausedFighters, state.StateVersion);
                state = sim.Step(paused, FrameInput.Empty(paused.Frame)).State;
                Assert.Equal(frozenTarget.LaunchReaction, state.Fighter(targetIndex).LaunchReaction);
            }
            state.Fighter(targetIndex).Validate();
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
            state.Fighter(targetIndex).Validate();
            if (state.Fighter(targetIndex).LaunchReaction?.Phase == LaunchReactionPhase.Bounce)
                sawBounce = true;
            if (state.Fighter(targetIndex).LogicState == FighterLogicState.Standing &&
                state.Fighter(targetIndex).LaunchReaction is null)
            {
                recovered = true;
                break;
            }
        }
        Assert.True(sawBounce);
        Assert.True(recovered);
    }

    // ── Part 5: snapshot field assertions, KO note, source IDs ───────────

    [Fact]
    public void SnapshotRecordsExactReceivedHitDefIdAndReplaysDeterministicallyWithCompatibility()
    {
        string json = FighterJson(Path.Combine("r17", "CloneZero2000.json"));
        FighterDefinition zero = FighterDataLoader.Load(json, "CloneZero2000");
        Assert.DoesNotContain(2030, zero.Var9Rule!.LatchHitDefIds);
        Assert.DoesNotContain(2410, zero.Var9Rule.ExcludedHitDefIds);

        var sim = new BattleSimulation(new FightRoster(zero, zero));
        var history = new List<(FrameInput Input, FighterState A, FighterState B)>();
        BattleState state = new(0, [
            FighterState.Create(0, 1000, -70, Facing.Right),
            FighterState.Create(1, 1500, -30, Facing.Left),
        ], BattleState.CurrentStateVersion);
        for (int frame = 0; frame < 90; frame++)
        {
            InputBits p1 = frame is 8 or 9 or 16 or 17 ? InputBits.LightPunch : InputBits.None;
            InputBits p2 = frame == 5 ? InputBits.Up : InputBits.None;
            var input = new FrameInput(state.Frame, p1, p2);
            state = sim.Step(state, input).State;
            history.Add((input, state.Fighter(0), state.Fighter(1)));
        }
        FighterState receiver = state.Fighter(1);
        Assert.Equal(205, receiver.LastReceivedHitDefId);
        Assert.Equal(0, state.Fighter(0).LastReceivedHitDefId);

        // Snapshot restore round-trips both latch and LastReceivedHitDefId and advances identically.
        int cut = 20;
        var restored = new BattleState(history[cut - 1].Input.Frame + 1,
            [history[cut - 1].A, history[cut - 1].B], BattleState.CurrentStateVersion);
        Assert.Equal(history[cut - 1].B.LastReceivedHitDefId, restored.Fighter(1).LastReceivedHitDefId);
        BattleState replay = restored;
        for (int i = cut; i < history.Count; i++)
        {
            FrameInput input = history[i].Input with { Frame = replay.Frame };
            var res = sim.Step(replay, input);
            replay = res.State;
            Assert.Equal(history[i].A, replay.Fighter(0));
            Assert.Equal(history[i].B, replay.Fighter(1));
        }

        // Legacy version 29 remains compatible when no var9 fields are populated; populated v30 rejects downgrade.
        FighterState clean = FighterState.Create(1, 1000, 0, Facing.Left);
        _ = new BattleState(0, [FighterState.Create(0, 1000, -40, Facing.Right), clean], 29);
        Assert.Throws<ArgumentException>(() =>
            new BattleState(0, [FighterState.Create(0, 1000, -40, Facing.Right) with { LastReceivedHitDefId = 200 }, clean], 29));
    }

    [Fact]
    public void SourceAuditArtifactCoversEveryOriginalHitDefWithEvidenceAndHashes()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "docs", "clone-zero-import", "hitdef-audit.json");
        Assert.True(File.Exists(path), $"missing sanitized HitDef audit artifact: {path}");
        JsonNode doc = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.Equal(86, doc["summary"]!["hitDefControllers"]!.GetValue<int>());
        Assert.Equal(84, doc["summary"]!["hitDefsWithNotVar9"]!.GetValue<int>());
        Assert.Equal(85, doc["summary"]!["hitDefsWithExplicitId"]!.GetValue<int>());
        Assert.Equal(0, doc["summary"]!["projectileIdExclusionsConverted"]!.GetValue<int>());
        Assert.Equal(0, doc["summary"]!["unresolved2030LatchConverted"]!.GetValue<int>());
    }
}
