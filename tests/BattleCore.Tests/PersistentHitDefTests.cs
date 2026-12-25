using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PersistentHitDefTests
{
    private static readonly DynamicDamageRules Rules = new(new DamageRatio(1923, 200), new DamageRatio(4, 5),
        DamageRatio.One, new DamageRatio(97, 100), 2, 2);

    [Theory]
    [InlineData(true, 77)]
    [InlineData(false, 69)]
    public void LateContactUsesExecutedPayloadOnlyWhenOptedIn(bool retained, int expected)
    {
        var (sim, state) = Setup(retained);
        // Known per-seat stream: execution variance 0; contact variance 1.
        state = sim.Step(state, new FrameInput(0, InputBits.HeavyPunch, InputBits.None)).State;
        state = sim.Step(state, new FrameInput(1, InputBits.None, InputBits.None)).State;
        state = new BattleState(state.Frame, [state.Fighter(0) with {
            DamageScript = state.Fighter(0).DamageScript with { RandomState = 70000 } },
            state.Fighter(1) with { PositionX = 40 }], state.StateVersion);
        var result = sim.Step(state, new FrameInput(2, InputBits.None, InputBits.None));
        Assert.Equal(1, result.State.Fighter(0).DamageScript.Variance);
        Assert.Equal(expected, Assert.Single(result.Events, e => e.Type == BattleEventType.Hit).Amount);
    }

    [Fact]
    public void ExecutionAndContactInSameStepUseTheNewPayload()
    {
        var (sim, state) = Setup(true);
        state = Advance(sim, state, InputBits.HeavyPunch);
        state = Patch(state, targetX: 40);
        var result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
        Assert.Equal(77, Assert.Single(result.Events, e => e.Type == BattleEventType.Hit).Amount);
    }

    [Fact]
    public void ReexecutionRefreshesPayloadButDoesNotResetContactEligibility()
    {
        var (sim, state) = Setup(true, [1, 2, 3]);
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        Assert.Equal(96, state.Fighter(0).HitDefPayloads!.Find("main")!.Value.Damage);
        state = Advance(sim, Patch(state, random: 70000, targetX: 40));
        Assert.Equal(931, state.Fighter(1).Health);
        Assert.Equal(86, state.Fighter(0).HitDefPayloads!.Find("main")!.Value.Damage);
        state = Advance(sim, state);
        Assert.Equal(931, state.Fighter(1).Health);
        Assert.Equal(3, state.Fighter(0).HitDefPayloads!.Find("main")!.Value.ExecutedTick);
    }

    [Fact]
    public void MultipleBoxesShareOnePayloadAndOneContact()
    {
        var (sim, state) = Setup(true, duplicateBoxes: 3);
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        Assert.Single(state.Fighter(0).HitDefPayloads!.Payloads);
        var step = sim.Step(Patch(state, targetX: 40), new FrameInput(state.Frame, InputBits.None, InputBits.None));
        Assert.Single(step.Events, e => e.Type == BattleEventType.Hit);
        Assert.Equal(923, step.State.Fighter(1).Health);
    }

    [Fact]
    public void SnapshotRestorePreservesLateContactAndStructuralEquality()
    {
        var (sim, state) = Setup(true);
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        state = Patch(state, random: 70000, targetX: 40);
        var old = state.Fighter(0).HitDefPayloads!;
        var copy = new HitDefPayloadState(old.MoveId, old.AttackStartFrame, old.Payloads.ToArray());
        var restored = new BattleState(state.Frame, [state.Fighter(0) with { HitDefPayloads = copy }, state.Fighter(1)], state.StateVersion);
        Assert.Equal(state.Fighters, restored.Fighters);
        var input = new FrameInput(state.Frame, InputBits.None, InputBits.None);
        var left = sim.Step(state, input); var right = sim.Step(restored, input);
        Assert.Equal(left.State.Fighters, right.State.Fighters);
        Assert.Equal(left.Events, right.Events);
        Assert.Equal(96, old.Find("main")!.Value.Damage);
        Assert.Throws<ArgumentException>(() => new BattleState(state.Frame, restored.Fighters, 17));
    }

    [Fact]
    public void NewAttackInstanceCannotInheritPreviousPayload()
    {
        var (sim, state) = Setup(true);
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        // New instance has missed tick 1; it must have no live HitDef, even with the same move ID.
        var attacker = state.Fighter(0) with { MoveStartedFrame = 1 };
        // In a real transition normalization happens within Step, before snapshot validation.
        attacker = attacker with { HitDefPayloads = null };
        state = new BattleState(state.Frame, [attacker, state.Fighter(1) with { PositionX = 40 }], state.StateVersion);
        var step = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
        Assert.DoesNotContain(step.Events, e => e.Type == BattleEventType.Hit);
        Assert.Null(step.State.Fighter(0).HitDefPayloads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HitPauseAndWorldPauseCannotRefreshPayload(bool global)
    {
        var (sim, state) = Setup(true, [1, 2]);
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        var saved = state.Fighter(0).HitDefPayloads;
        var attacker = state.Fighter(0) with { HitstopRemainingFrames = global ? 0 : 1,
            DamageScript = state.Fighter(0).DamageScript with { RandomState = 70000 } };
        state = new BattleState(state.Frame, [attacker, state.Fighter(1)], state.StateVersion,
            scriptedPause: global ? new ScriptedPauseState(1, 0, true) : default);
        state = Advance(sim, state);
        Assert.Equal(saved, state.Fighter(0).HitDefPayloads);
        Assert.Equal(1, state.Fighter(0).MoveElapsedFrames);
        state = Advance(sim, state);
        Assert.Equal(2, state.Fighter(0).HitDefPayloads!.Find("main")!.Value.ExecutedTick);
    }

    [Fact]
    public void NaturalExitClearsPayload()
    {
        var (sim, state) = Setup(true);
        state = Advance(sim, state, InputBits.HeavyPunch);
        for (int i = 0; i < 12; i++) state = Advance(sim, state);
        Assert.False(state.Fighter(0).IsInMove);
        Assert.Null(state.Fighter(0).HitDefPayloads);
    }

    [Fact]
    public void DynamicChipUsesItsOwnExecutedExpression()
    {
        var (sim, state) = Setup(true, guard: new DynamicAttackDamage(10, 10, false));
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        state = Patch(state, random: 70000, targetX: 40);
        var step = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.Right));
        Assert.Equal(77, Assert.Single(step.Events, e => e.Type == BattleEventType.Blocked).Amount);
    }

    [Fact]
    public void EntryCounterUsesPreviousStateButLaterHitDefExecutionUsesCurrentCounter()
    {
        var rules = new DynamicDamageRules(new DamageRatio(1000, 145), DamageRatio.One, DamageRatio.One,
            DamageRatio.One, 0, 10, false, HitDefDamageRounding.Ceil);
        var attack = new AttackDefinition(20, 40, 30, 30, firstActiveFrame: 2, lastActiveFrame: 3, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(18, 21, false, false),
            retainedHitDef: new HitDefExecution("main", [0, 2], counterUsesPreviousState: true));
        var move = new MoveDefinition("Strike", "Strike", 4, 4, 3, attacks: [attack]);
        var fighter = new FighterDefinition("Fighter",
            [new CommandDefinition("Strike", [], InputBits.HeavyPunch)], [move], damageRules: rules);
        var longMove = new MoveDefinition("Long", "Long", 20, 2, 2,
            attacks: [new AttackDefinition(20, 40, 30, 30, damage: 0)]);
        var target = new FighterDefinition("Target", [new CommandDefinition("Long", [], InputBits.LightPunch)],
            [longMove]);
        var sim = new BattleSimulation(new FightRoster(fighter, target));
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, 0, Facing.Right),
            FighterState.Create(1, 1000, 250, Facing.Left) with {
                LogicState = FighterLogicState.Startup, MoveId = "Long", MoveStartedFrame = 0,
                MoveElapsedFrames = 0, PhaseRemainingFrames = 20 }], BattleState.CurrentStateVersion);

        state = Advance(sim, state, InputBits.HeavyPunch); // move tick 0, previous state was neutral
        Assert.False(state.Fighter(0).HitDefPayloads!.Find("main")!.Value.Counter);
        Assert.Equal(125, state.Fighter(0).HitDefPayloads!.Find("main")!.Value.Damage);
        state = Advance(sim, state); // move tick 1
        Assert.Equal(125, state.Fighter(0).HitDefPayloads!.Find("main")!.Value.Damage);
        state = Advance(sim, state); // move tick 2 re-executes HitDef with State -2 now seeing the move
        Assert.True(state.Fighter(0).HitDefPayloads!.Find("main")!.Value.Counter);
        Assert.Equal(145, state.Fighter(0).HitDefPayloads!.Find("main")!.Value.Damage);

        state = new BattleState(state.Frame, [state.Fighter(0), state.Fighter(1) with { PositionX = 40 }],
            state.StateVersion);
        var events = new List<BattleEvent>();
        for (int i = 0; i < 8; i++)
        {
            var step = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
            state = step.State;
            events.AddRange(step.Events);
        }
        Assert.Equal(145, Assert.Single(events, e => e.Type == BattleEventType.Hit).Amount);
    }

    [Fact]
    public void EntryCounterInheritsOnlyCounterAgeNotWholePreviousDamageScript()
    {
        var rules = new DynamicDamageRules(new DamageRatio(1, 1), new DamageRatio(1, 1), DamageRatio.One,
            DamageRatio.One, varianceMaximum: 10, counterGraceTicks: 10);
        var source = new MoveDefinition("Source", "Source", 20, 1, 1,
            attacks: [new AttackDefinition(20, 40, 30, 30, damage: 0,
                dynamicDamage: new DynamicAttackDamage(1, 1, false, false))],
            cancels: [new CancelDefinition("New", 0, 20,
                MoveCancelPhases.Startup | MoveCancelPhases.Active | MoveCancelPhases.Recovery, allowWhiff: true)]);
        var next = new MoveDefinition("New", "New", 1, 4, 3,
            attacks: [new AttackDefinition(20, 40, 30, 30, firstActiveFrame: 0, lastActiveFrame: 0,
                contactGroup: 1, dynamicDamage: new DynamicAttackDamage(12, 24, true, true),
                retainedHitDef: new HitDefExecution("main", [0], counterUsesPreviousState: true))]);
        var longMove = new MoveDefinition("Long", "Long", 20, 2, 2,
            attacks: [new AttackDefinition(20, 40, 30, 30, damage: 0)]);
        var fighter = new FighterDefinition("Attacker",
            [new CommandDefinition("Source", [], InputBits.HeavyPunch),
             new CommandDefinition("New", [], InputBits.LightPunch)], [source, next], damageRules: rules);
        var target = new FighterDefinition("Target", [new CommandDefinition("Long", [], InputBits.LightKick)],
            [longMove]);
        var sim = new BattleSimulation(new FightRoster(fighter, target));
        var state = new BattleState(5, [
            FighterState.Create(0, 1000, 0, Facing.Right) with {
                LogicState = FighterLogicState.Startup, MoveId = "Source", MoveStartedFrame = 0,
                MoveElapsedFrames = 2, PhaseRemainingFrames = 18,
                DamageScript = new DamageScriptState(1, Variance: 3, CounterAge: 5, Pause: 0,
                    ContactDivisor: 3, ContactPending: false) },
            FighterState.Create(1, 1000, 250, Facing.Left) with {
                LogicState = FighterLogicState.Startup, MoveId = "Long", MoveStartedFrame = 0,
                MoveElapsedFrames = 0, PhaseRemainingFrames = 20 }],
            BattleState.CurrentStateVersion);
        state = Advance(sim, state, InputBits.LightPunch);
        Assert.Equal("New", state.Fighter(0).MoveId);
        Assert.Equal(1, state.Fighter(0).DamageScript.ContactDivisor);
        Assert.Equal(0, state.Fighter(0).DamageScript.Variance);
        var payload = state.Fighter(0).HitDefPayloads!.Find("main")!.Value;
        Assert.True(payload.Counter);
        Assert.Equal(24, payload.Damage);
    }

    [Fact]
    public void DefenseAndReactionRemainContactTimeInputs()
    {
        // raw=96; 0.8 attack * 0.5 defense * 0.97 hit reaction => round(37.248)=37.
        Assert.Equal(37, Rules.ApplyPayload(96,
            new DynamicDamageRules(DamageRatio.One, DamageRatio.One, new DamageRatio(1, 2),
                new DamageRatio(97, 100), 0, 0), true));
        Assert.Equal(38, Rules.ApplyPayload(96,
            new DynamicDamageRules(DamageRatio.One, DamageRatio.One, new DamageRatio(1, 2),
                new DamageRatio(97, 100), 0, 0), false));
    }

    [Fact]
    public void SharedIdentityWithConflictingExpressionsIsRejected()
    {
        var execution = new HitDefExecution("same", [1]);
        var first = new AttackDefinition(0, 20, 10, 10, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(10, 10, false), retainedHitDef: execution);
        var second = new AttackDefinition(0, 20, 10, 10, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(20, 20, false), retainedHitDef: execution);
        Assert.Throws<ArgumentException>(() => new MoveDefinition("Strike", "Strike", 1, 4, 2, attacks: [first, second]));
    }

    [Fact]
    public void ControllerTickOutsideMoveIsRejected()
    {
        var attack = new AttackDefinition(0, 20, 10, 10, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(10, 10, false), retainedHitDef: new HitDefExecution("main", [7]));
        Assert.Throws<ArgumentException>(() => new MoveDefinition("Strike", "Strike", 1, 4, 2, attacks: [attack]));
    }

    [Fact]
    public void NoHitDefBeforeExecutionMeansNoLiveAttackBoxes()
    {
        var (sim, state) = Setup(true, [4]);
        state = Advance(sim, state, InputBits.HeavyPunch);
        state = Patch(state, targetX: 40);
        var result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
        Assert.Empty(result.Contacts);
        Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.Hit);
    }

    [Fact]
    public void CounterExpressionSurvivesLossOfCounterFlagBeforeContact()
    {
        var damage = new DynamicAttackDamage(10, 20, false);
        var attack = new AttackDefinition(20, 40, 30, 30, contactGroup: 1, dynamicDamage: damage,
            retainedHitDef: new HitDefExecution("counter", [1]));
        var move = new MoveDefinition("Strike", "Strike", 1, 6, 2, attacks: [attack]);
        var fighter = new FighterDefinition("Fighter", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)],
            [move], damageRules: Rules);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(1, [FighterState.Create(0, 1000, 0, Facing.Right) with {
            LogicState = FighterLogicState.Startup, MoveId = "Strike", MoveStartedFrame = 0,
            PhaseRemainingFrames = 1, DamageScript = new DamageScriptState(1, CounterAge: 1) },
            FighterState.Create(1, 1000, 250, Facing.Left)], BattleState.CurrentStateVersion);
        state = Advance(sim, state);
        Assert.True(state.Fighter(0).HitDefPayloads!.Find("counter")!.Value.Counter);
        for (int i = 0; i < 2; i++) state = Advance(sim, state);
        Assert.Equal(0, state.Fighter(0).DamageScript.CounterAge);
        var result = sim.Step(Patch(state, targetX: 40), new FrameInput(state.Frame, InputBits.None, InputBits.None));
        Assert.Equal(154, Assert.Single(result.Events, e => e.Type == BattleEventType.Hit).Amount);
    }

    [Fact]
    public void CancelCreatesNewInstanceWithoutOldPayload()
    {
        var attack = new AttackDefinition(20, 40, 30, 30, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(10, 10, false), retainedHitDef: new HitDefExecution("same", [1]));
        var first = new MoveDefinition("First", "First", 1, 6, 2, attacks: [attack],
            cancels: [new CancelDefinition("Second", 1, 5, allowWhiff: true)]);
        var second = new MoveDefinition("Second", "Second", 1, 6, 2, attacks: [attack]);
        var fighter = new FighterDefinition("Fighter", [new CommandDefinition("First", [], InputBits.HeavyPunch),
            new CommandDefinition("Second", [], InputBits.LightPunch)], [first, second], damageRules: Rules);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, [FighterState.Create(0, 1000, 0, Facing.Right),
            FighterState.Create(1, 1000, 250, Facing.Left)], BattleState.CurrentStateVersion);
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        Assert.NotNull(state.Fighter(0).HitDefPayloads);
        state = Advance(sim, state, InputBits.LightPunch);
        Assert.Equal("Second", state.Fighter(0).MoveId);
        Assert.Null(state.Fighter(0).HitDefPayloads);
        state = Advance(sim, state);
        Assert.Equal("Second", state.Fighter(0).HitDefPayloads!.MoveId);
        Assert.Equal(2, state.Fighter(0).HitDefPayloads!.AttackStartFrame);
    }

    [Fact]
    public void SimultaneousContactClearsBothInterruptedPayloadsDeterministically()
    {
        var (sim, state) = Setup(true);
        state = Patch(state, targetX: 40);
        state = sim.Step(state, new FrameInput(0, InputBits.HeavyPunch, InputBits.HeavyPunch)).State;
        var input = new FrameInput(1, InputBits.None, InputBits.None);
        var left = sim.Step(state, input); var right = sim.Step(state, input);
        Assert.Equal(2, left.Events.Count(e => e.Type == BattleEventType.Hit));
        Assert.All(left.State.Fighters, f => Assert.Null(f.HitDefPayloads));
        Assert.Equal(left.State.Fighters, right.State.Fighters);
        Assert.Equal(left.Events, right.Events);
    }

    [Fact]
    public void FixedCounterDamageAlsoLatchesAtExecution()
    {
        var attack = new AttackDefinition(20, 40, 30, 30, damage: 10, counterDamage: 50, contactGroup: 1,
            retainedHitDef: new HitDefExecution("fixed", [1]));
        var move = new MoveDefinition("Strike", "Strike", 1, 6, 2, attacks: [attack]);
        var fighter = new FighterDefinition("Fighter", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)], [move]);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(1, [FighterState.Create(0, 1000, 0, Facing.Right) with {
            LogicState = FighterLogicState.Startup, MoveId = "Strike", MoveStartedFrame = 0,
            PhaseRemainingFrames = 1, DamageScript = new DamageScriptState(1, CounterAge: 1) },
            FighterState.Create(1, 1000, 250, Facing.Left) with {
                LogicState = FighterLogicState.Startup, MoveId = "Strike", MoveStartedFrame = 0, PhaseRemainingFrames = 1 }], BattleState.CurrentStateVersion);
        state = Advance(sim, state);
        state = new BattleState(state.Frame, [state.Fighter(0) with { DamageScript = new DamageScriptState(1) },
            FighterState.Create(1, 1000, 40, Facing.Left)], state.StateVersion);
        var result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
        Assert.Equal(50, Assert.Single(result.Events, e => e.Type == BattleEventType.Hit).Amount);
    }

    [Fact]
    public void DifferentHitDefsInOneMoveKeepSeparatePayloads()
    {
        var first = new AttackDefinition(20, 40, 30, 30, firstActiveFrame: 0, lastActiveFrame: 0, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(10, 10, false), retainedHitDef: new HitDefExecution("a", [1]));
        var second = new AttackDefinition(20, 40, 30, 30, firstActiveFrame: 1, contactGroup: 2,
            dynamicDamage: new DynamicAttackDamage(20, 20, false), retainedHitDef: new HitDefExecution("b", [2]));
        var move = new MoveDefinition("Strike", "Strike", 1, 6, 2, attacks: [first, second]);
        var fighter = new FighterDefinition("Fighter", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)], [move], damageRules: Rules);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, [FighterState.Create(0, 1000, 0, Facing.Right) with { DamageScript = new DamageScriptState(1) },
            FighterState.Create(1, 1000, 250, Facing.Left)], BattleState.CurrentStateVersion);
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        state = Advance(sim, Patch(state, random: 70000, targetX: 40));
        Assert.Equal(2, state.Fighter(0).HitDefPayloads!.Payloads.Count);
        Assert.Equal(96, state.Fighter(0).HitDefPayloads!.Find("a")!.Value.Damage);
        Assert.Equal(182, state.Fighter(0).HitDefPayloads!.Find("b")!.Value.Damage);
        Assert.Equal(854, state.Fighter(1).Health);
    }

    [Fact]
    public void ConditionalControllerDoesNotRefreshAfterContact()
    {
        var attack = new AttackDefinition(20, 40, 30, 30, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(10, 10, false),
            retainedHitDef: new HitDefExecution("conditional", [1, 2, 3], onlyWhileUnconfirmed: true));
        var move = new MoveDefinition("Strike", "Strike", 1, 6, 2, attacks: [attack]);
        var fighter = new FighterDefinition("Fighter", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)], [move], damageRules: Rules);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, [FighterState.Create(0, 1000, 0, Facing.Right) with { DamageScript = new DamageScriptState(1) },
            FighterState.Create(1, 1000, 40, Facing.Left)], BattleState.CurrentStateVersion);
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        Assert.Equal(923, state.Fighter(1).Health);
        state = Advance(sim, Patch(state, random: 70000));
        Assert.Equal(1, state.Fighter(0).HitDefPayloads!.Find("conditional")!.Value.ExecutedTick);
        Assert.Equal(96, state.Fighter(0).HitDefPayloads!.Find("conditional")!.Value.Damage);
    }

    [Fact]
    public void RestoreRejectsIncompleteDynamicPayloadInsteadOfContactTimeFallback()
    {
        var (sim, state) = Setup(true);
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        var broken = new HitDefPayloadState("Strike", 0, [new HitDefPayload("main", 1, null, null, false)]);
        state = new BattleState(state.Frame, [state.Fighter(0) with { HitDefPayloads = broken },
            state.Fighter(1) with { PositionX = 40 }], state.StateVersion);
        Assert.Throws<InvalidOperationException>(() => Advance(sim, state));
    }

    [Fact]
    public void ClearingMoveConfirmationDoesNotRearmConsumedHitDef()
    {
        var (sim, state) = Setup(true);
        state = Advance(sim, Advance(sim, Patch(state, targetX: 40), InputBits.HeavyPunch));
        Assert.Equal(923, state.Fighter(1).Health);
        state = new BattleState(state.Frame, [state.Fighter(0) with { HitConfirmFrame = -1, LastContactMoveTick = null },
            state.Fighter(1)], state.StateVersion);
        state = Advance(sim, state);
        Assert.Equal(923, state.Fighter(1).Health);
    }

    [Fact]
    public void ResettingConfirmationAllowsControllerRefreshWithoutRearmingConsumedContact()
    {
        var attack = new AttackDefinition(20, 40, 30, 30, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(10, 10, false),
            retainedHitDef: new HitDefExecution("conditional", [1, 3], onlyWhileUnconfirmed: true));
        var move = new MoveDefinition("Strike", "Strike", 1, 6, 2, attacks: [attack]);
        var fighter = new FighterDefinition("Fighter", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)], [move], damageRules: Rules);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, [FighterState.Create(0, 1000, 0, Facing.Right) with { DamageScript = new DamageScriptState(1) },
            FighterState.Create(1, 1000, 40, Facing.Left)], BattleState.CurrentStateVersion);
        state = Advance(sim, Advance(sim, state, InputBits.HeavyPunch));
        state = Advance(sim, state);
        state = new BattleState(state.Frame, [state.Fighter(0) with { HitConfirmFrame = -1, LastContactMoveTick = null,
            DamageScript = state.Fighter(0).DamageScript with { RandomState = 70000 } }, state.Fighter(1)], state.StateVersion);
        state = Advance(sim, state);
        Assert.Equal(3, state.Fighter(0).HitDefPayloads!.Find("conditional")!.Value.ExecutedTick);
        Assert.Equal(86, state.Fighter(0).HitDefPayloads!.Find("conditional")!.Value.Damage);
        Assert.Equal(923, state.Fighter(1).Health);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AuthoredConfirmationResetDoesNotRearmAReversedHitDefUntilReexecution(bool reset)
    {
        var attack = new AttackDefinition(20, 40, 30, 30, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(10, 10, false),
            retainedHitDef: new HitDefExecution("conditional", [1, 5], onlyWhileUnconfirmed: reset));
        var move = new MoveDefinition("Strike", "Strike", 1, 6, 2, attacks: [attack], contactResetTicks: reset ? [3] : []);
        var reverse = new MoveDefinition("Reverse", "Reverse", 1, 6, 2,
            reversals: [new MoveReversal(1, 2, [new FixedRect(-50, 50, 0, 100)],
                sourceHitstop: 0, targetHitstop: 0)]);
        var attacker = new FighterDefinition("Attacker", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)], [move], damageRules: Rules);
        var target = new FighterDefinition("Target", [new CommandDefinition("Reverse", [], InputBits.LightPunch)], [reverse], damageRules: Rules);
        var sim = new BattleSimulation(new FightRoster(attacker, target));
        var state = new BattleState(0, [FighterState.Create(0, 1000, 0, Facing.Right) with { DamageScript = new DamageScriptState(1) },
            FighterState.Create(1, 1000, 40, Facing.Left)], BattleState.CurrentStateVersion);
        state = sim.Step(state, new FrameInput(0, InputBits.HeavyPunch, InputBits.LightPunch)).State;
        state = Advance(sim, state);
        Assert.NotNull(state.Fighter(0).ReversedStrike);
        state = Advance(sim, Advance(sim, state));
        Assert.Equal(reset, state.Fighter(0).ReversedStrike is null);
        Assert.Equal(1000, state.Fighter(1).Health);
        state = Advance(sim, state);
        Assert.Equal(1000, state.Fighter(1).Health);
        state = Advance(sim, state);
        Assert.True(state.Fighter(1).Health < 1000);
    }

    [Fact]
    public void AnotherContactGroupDoesNotBypassUnresetMoveConfirmation()
    {
        var first = new AttackDefinition(20, 40, 30, 30, lastActiveFrame: 0, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(10, 10, false), retainedHitDef: new HitDefExecution("a", [1], true));
        var second = new AttackDefinition(20, 40, 30, 30, firstActiveFrame: 1, contactGroup: 2,
            dynamicDamage: new DynamicAttackDamage(20, 20, false), retainedHitDef: new HitDefExecution("b", [2], true));
        var move = new MoveDefinition("Strike", "Strike", 1, 6, 2, attacks: [first, second]);
        var fighter = new FighterDefinition("Fighter", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)], [move], damageRules: Rules);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, [FighterState.Create(0, 1000, 0, Facing.Right) with { DamageScript = new DamageScriptState(1) },
            FighterState.Create(1, 1000, 40, Facing.Left)], BattleState.CurrentStateVersion);
        state = Advance(sim, Advance(sim, Advance(sim, state, InputBits.HeavyPunch)));
        Assert.Null(state.Fighter(0).HitDefPayloads!.Find("b"));
        Assert.Equal(923, state.Fighter(1).Health);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NegativeDynamicExpressionRetainsLegacySettlementClamp(bool retained)
    {
        var attack = new AttackDefinition(20, 40, 30, 30, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(0, 0, false),
            retainedHitDef: retained ? new HitDefExecution("negative", [1]) : null);
        var move = new MoveDefinition("Strike", "Strike", 1, 6, 2, attacks: [attack]);
        var rules = new DynamicDamageRules(DamageRatio.One, DamageRatio.One, DamageRatio.One, DamageRatio.One, 0, 0);
        var fighter = new FighterDefinition("Fighter", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)], [move], damageRules: rules);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(1, [FighterState.Create(0, 1000, 0, Facing.Right) with {
            LogicState = FighterLogicState.Startup, MoveId = "Strike", MoveStartedFrame = 0, PhaseRemainingFrames = 1,
            DamageScript = new DamageScriptState(1, Variance: 1, Pause: 1) },
            FighterState.Create(1, 1000, 40, Facing.Left)], BattleState.CurrentStateVersion);
        var result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
        Assert.Equal(1, Assert.Single(result.Events, e => e.Type == BattleEventType.Hit).Amount);
    }

    [Fact]
    public void RestoreRejectsImpossibleFixedPayloadBeforeSimulation()
    {
        var attack = new AttackDefinition(20, 40, 30, 30, damage: 10,
            retainedHitDef: new HitDefExecution("fixed", [1]));
        var move = new MoveDefinition("Strike", "Strike", 1, 6, 2, attacks: [attack]);
        var fighter = new FighterDefinition("Fighter", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)], [move]);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(2, [FighterState.Create(0, 1000, 0, Facing.Right) with {
            LogicState = FighterLogicState.Active, MoveId = "Strike", MoveStartedFrame = 0, PhaseRemainingFrames = 6,
            MoveElapsedFrames = 1, HitDefPayloads = new HitDefPayloadState("Strike", 0,
                [new HitDefPayload("fixed", 1, (long)int.MaxValue + 1, 0, false)]) },
            FighterState.Create(1, 1000, 40, Facing.Left)], BattleState.CurrentStateVersion);
        Assert.Throws<InvalidOperationException>(() => Advance(sim, state));
    }

    private static BattleState Advance(BattleSimulation sim, BattleState state, InputBits input = InputBits.None) =>
        sim.Step(state, new FrameInput(state.Frame, input, InputBits.None)).State;

    private static BattleState Patch(BattleState state, uint? random = null, int? targetX = null) =>
        new(state.Frame, [state.Fighter(0) with { DamageScript = state.Fighter(0).DamageScript with {
            RandomState = random ?? state.Fighter(0).DamageScript.RandomState } },
            state.Fighter(1) with { PositionX = targetX ?? state.Fighter(1).PositionXUnits }], state.StateVersion);

    private static (BattleSimulation, BattleState) Setup(bool retained, int[]? ticks = null, int duplicateBoxes = 1, DynamicAttackDamage? guard = null)
    {
        var attack = new AttackDefinition(20, 40, 30, 30, contactGroup: 1,
            dynamicDamage: new DynamicAttackDamage(10, 10, true), dynamicGuardDamage: guard,
            retainedHitDef: retained ? new HitDefExecution("main", ticks ?? [1]) : null);
        var move = new MoveDefinition("Strike", "Strike", 1, 6, 2, attacks: Enumerable.Repeat(attack, duplicateBoxes).ToArray());
        var fighter = new FighterDefinition("Fighter", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)],
            [move], damageRules: Rules);
        return (new BattleSimulation(new FightRoster(fighter, fighter)), new BattleState(0,
            [FighterState.Create(0, 1000, 0, Facing.Right) with { DamageScript = new DamageScriptState(1) },
             FighterState.Create(1, 1000, 250, Facing.Left)], BattleState.CurrentStateVersion));
    }
}
