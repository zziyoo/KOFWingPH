using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CancelContactConditionTests
{
    private const string Jab = "Jab";
    private const string Target = "Target";
    private const string SixA = "SixA";

    private static FighterDefinition Build(CancelDefinition[]? cancels = null, int hitstop = 0,
        bool includeSixA = false, CancelDefinition[]? sixACancels = null)
    {
        var commands = new List<CommandDefinition>
        {
            new("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 5, bufferLifetimeFrames: 8),
            new("5B", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 5, bufferLifetimeFrames: 8),
        };
        var moves = new List<MoveDefinition>();
        if (includeSixA)
        {
            commands.Add(new CommandDefinition("6A", new[] { CommandDirection.Forward }, InputBits.LightPunch,
                maxSequenceFrames: 20, buttonToleranceFrames: 3, priority: 6, bufferLifetimeFrames: 1,
                matchHeldDirection: true));
            moves.Add(new MoveDefinition(SixA, "6A", 2, 4, 6, attacks: [Strike(hitstop)],
                cancels: sixACancels ?? Array.Empty<CancelDefinition>()));
        }
        moves.Insert(0, new MoveDefinition(Jab, "5A", 1, 4, 8, attacks: [Strike(hitstop)],
            cancels: cancels ?? Array.Empty<CancelDefinition>()));
        moves.Add(new MoveDefinition(Target, "5B", 1, 4, 2, attacks: [Strike(0)]));
        return new FighterDefinition("CancelProbe", commands, moves);
    }

    private static AttackDefinition Strike(int hitstop) => new(
        FixedPoint.FromInt(45), FixedPoint.FromInt(60), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
        firstActiveFrame: 0, lastActiveFrame: 3, AttackHeight.Mid, damage: 10, hitstunFrames: 20,
        blockstunFrames: 10, hitstopFrames: hitstop);

    private static BattleState Duel(int p2X = 0)
    {
        return new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -60, Facing.Right),
            FighterState.Create(1, 1000, p2X, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
    }

    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits p1, InputBits p2 = InputBits.None) =>
        sim.Step(state, new FrameInput(state.Frame, p1, p2)).State;

    private static CancelDefinition ContactRule(string target, bool hit, bool block, int? min, int? max,
        bool whiff = false, bool same = false) => new(
        target, 0, 20, MoveCancelPhases.Active | MoveCancelPhases.Recovery,
        requiresHitConfirm: hit, requiresBlockConfirm: block, minimumContactAge: min,
        maximumContactAge: max, allowSameMove: same, requiresWhiff: whiff);

    private static bool PressAtAge(CancelDefinition rule, bool block, int age, InputBits press,
        int hitstop, out BattleState finalState)
    {
        var sim = new BattleSimulation(new FightRoster(Build([rule], hitstop), Build()));
        BattleState state = Duel();
        InputBits guard = block ? InputBits.Right : InputBits.None;
        state = Step(sim, state, InputBits.LightPunch, guard);
        int guardFrames = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && state.Fighter(0).BlockConfirmFrame < 0 && guardFrames++ < 20)
            state = Step(sim, state, InputBits.None, guard);
        if (!state.Fighter(0).LastContactMoveTick.HasValue)
        {
            finalState = state;
            return false;
        }
        int contactTick = state.Fighter(0).LastContactMoveTick!.Value;
        int targetElapsed = contactTick + age - 1;
        guardFrames = 0;
        while (state.Fighter(0).IsInMove && state.Fighter(0).MoveElapsedFrames < targetElapsed && guardFrames++ < 30)
            state = Step(sim, state, InputBits.None, guard);
        if (!state.Fighter(0).IsInMove)
        {
            finalState = state;
            return false;
        }
        state = Step(sim, state, press, guard);
        finalState = state;
        return state.Fighter(0).MoveId == rule.TargetMoveId;
    }

    [Fact]
    public void ContactAgeLowerAndUpperBoundsUseEffectiveMoveClock()
    {
        var rule = ContactRule(Target, hit: true, block: true, min: 3, max: 5);
        Assert.False(PressAtAge(rule, false, 2, InputBits.HeavyPunch, 0, out _));
        Assert.True(PressAtAge(rule, false, 3, InputBits.HeavyPunch, 0, out _));
        Assert.True(PressAtAge(rule, false, 5, InputBits.HeavyPunch, 0, out _));
        Assert.False(PressAtAge(rule, false, 6, InputBits.HeavyPunch, 0, out _));
        // Blocked contact uses the same clock.
        Assert.True(PressAtAge(rule, true, 3, InputBits.HeavyPunch, 0, out _));
        Assert.False(PressAtAge(rule, true, 6, InputBits.HeavyPunch, 0, out _));
    }

    [Fact]
    public void MinimumAndMaximumContactAgeRequireMatchingConfirmationKind()
    {
        var hitOnly = ContactRule(Target, hit: true, block: false, min: 3, max: 5);
        Assert.True(PressAtAge(hitOnly, false, 4, InputBits.HeavyPunch, 0, out _));
        Assert.False(PressAtAge(hitOnly, true, 4, InputBits.HeavyPunch, 0, out _));

        var blockOnly = ContactRule(Target, hit: false, block: true, min: 3, max: 5);
        Assert.False(PressAtAge(blockOnly, false, 4, InputBits.HeavyPunch, 0, out _));
        Assert.True(PressAtAge(blockOnly, true, 4, InputBits.HeavyPunch, 0, out _));
    }

    [Fact]
    public void RequiresWhiffAllowsOnlyNoContactAndContactRulesRejectWhiff()
    {
        var whiffRule = ContactRule(Target, hit: false, block: false, min: null, max: null, whiff: true);
        // Far target: Jab whiffs, so the whiff-only rule cancels.
        var sim = new BattleSimulation(new FightRoster(Build([whiffRule]), Build()));
        BattleState state = Duel(p2X: 400);
        state = Step(sim, state, InputBits.LightPunch);
        Assert.Equal(Jab, state.Fighter(0).MoveId);
        state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.HeavyPunch);
        Assert.Equal(Target, state.Fighter(0).MoveId);

        // Close target: contact happened, so requiresWhiff must not fire.
        Assert.False(PressAtAge(whiffRule, false, 4, InputBits.HeavyPunch, 0, out _));

        // Contact-age rule must not fire on a whiff.
        var contactRule = ContactRule(Target, hit: true, block: true, min: 1, max: 5);
        var simW = new BattleSimulation(new FightRoster(Build([contactRule]), Build()));
        BattleState whiffState = Duel(p2X: 400);
        whiffState = Step(simW, whiffState, InputBits.LightPunch);
        whiffState = Step(simW, whiffState, InputBits.None);
        whiffState = Step(simW, whiffState, InputBits.HeavyPunch);
        Assert.Equal(Jab, whiffState.Fighter(0).MoveId);
    }

    [Fact]
    public void HitPauseFreezesContactAgeAndBufferedCancelRunsAfterUnfreeze()
    {
        var rule = ContactRule(Target, hit: true, block: false, min: 1, max: 2);
        var sim = new BattleSimulation(new FightRoster(Build([rule], hitstop: 4), Build()));
        BattleState state = Duel();
        state = Step(sim, state, InputBits.LightPunch);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 10)
            state = Step(sim, state, InputBits.None);
        Assert.True(state.Fighter(0).HitstopRemainingFrames > 0);
        int frozenElapsed = state.Fighter(0).MoveElapsedFrames;
        int contactTick = state.Fighter(0).LastContactMoveTick!.Value;
        Assert.Equal(contactTick, frozenElapsed);

        // Press during hitstop: the move clock must stay frozen and the cancel must wait.
        state = Step(sim, state, InputBits.HeavyPunch);
        Assert.Equal(Jab, state.Fighter(0).MoveId);
        Assert.Equal(frozenElapsed, state.Fighter(0).MoveElapsedFrames);
        Assert.True(state.Fighter(0).HitstopRemainingFrames > 0);

        guard = 0;
        while (state.Fighter(0).MoveId == Jab && guard++ < 10)
            state = Step(sim, state, InputBits.None);
        Assert.Equal(Target, state.Fighter(0).MoveId);
        // Calendar frames elapsed during freeze exceeded maximumContactAge, but the effective age stayed 1.
        Assert.True(state.Frame > contactTick + 2);

        // After unfreeze the clock advances normally: age 3 is outside [1,2].
        Assert.False(PressAtAge(rule, false, 3, InputBits.HeavyPunch, 4, out _));
    }

    [Fact]
    public void SameMoveReentryConsumesOldContactAndResetsConfirmation()
    {
        var rule = ContactRule(Jab, hit: true, block: true, min: 1, max: 5, same: true);
        var sim = new BattleSimulation(new FightRoster(Build([rule]), Build()));
        BattleState state = Duel();
        state = Step(sim, state, InputBits.LightPunch);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 10)
            state = Step(sim, state, InputBits.None);
        int firstStart = state.Fighter(0).MoveStartedFrame;
        int contactTick = state.Fighter(0).LastContactMoveTick!.Value;
        while (state.Fighter(0).MoveElapsedFrames < contactTick + 1)
            state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.LightPunch);
        Assert.Equal(Jab, state.Fighter(0).MoveId);
        Assert.True(state.Fighter(0).MoveStartedFrame > firstStart);
        Assert.Equal(-1, state.Fighter(0).HitConfirmFrame);
        Assert.Null(state.Fighter(0).LastContactMoveTick);

        guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 10)
            state = Step(sim, state, InputBits.None);
        int secondStart = state.Fighter(0).MoveStartedFrame;
        int secondContact = state.Fighter(0).LastContactMoveTick!.Value;
        while (state.Fighter(0).MoveElapsedFrames < secondContact + 1)
            state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.LightPunch);
        Assert.Equal(Jab, state.Fighter(0).MoveId);
        Assert.True(state.Fighter(0).MoveStartedFrame > secondStart);
    }

    [Fact]
    public void LegacyReversalConfirmationDoesNotRequirePositiveContactAge()
    {
        var legacy = new CancelDefinition(Target, 0, 20, MoveCancelPhases.Active,
            requiresReversalConfirm: true);
        var reversal = new ReversalConfirmation(Frame: 3, MoveTick: 2, Group: 1);
        // Original semantics: frame > reversal.Frame, even when elapsed - reversal.MoveTick == 0.
        Assert.True(legacy.ConfirmSatisfied(frame: 4, hitConfirmFrame: -1, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 2, lastContactMoveTick: null, reversed: reversal));
        Assert.False(legacy.ConfirmSatisfied(frame: 3, hitConfirmFrame: -1, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 2, lastContactMoveTick: null, reversed: reversal));

        // Legacy max-only keeps the historical age >= 1 lower bound; explicit min uses the closed range.
        var maxOnly = new CancelDefinition(Target, 0, 20, MoveCancelPhases.Active,
            requiresReversalConfirm: true, maximumContactAge: 2);
        Assert.False(maxOnly.ConfirmSatisfied(frame: 4, hitConfirmFrame: -1, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 2, lastContactMoveTick: null, reversed: reversal));
        Assert.True(maxOnly.ConfirmSatisfied(frame: 4, hitConfirmFrame: -1, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 3, lastContactMoveTick: null, reversed: reversal));
        var bounded = new CancelDefinition(Target, 0, 20, MoveCancelPhases.Active,
            requiresReversalConfirm: true, minimumContactAge: 2, maximumContactAge: 3);
        Assert.False(bounded.ConfirmSatisfied(frame: 4, hitConfirmFrame: -1, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 3, lastContactMoveTick: null, reversed: reversal)); // age 1
        Assert.True(bounded.ConfirmSatisfied(frame: 4, hitConfirmFrame: -1, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 4, lastContactMoveTick: null, reversed: reversal)); // age 2
        Assert.True(bounded.ConfirmSatisfied(frame: 4, hitConfirmFrame: -1, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 5, lastContactMoveTick: null, reversed: reversal)); // age 3
        Assert.False(bounded.ConfirmSatisfied(frame: 4, hitConfirmFrame: -1, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 6, lastContactMoveTick: null, reversed: reversal)); // age 4

        // A reversal still requires the reversal confirmation flag; hit/block rules ignore it.
        var hitOnly = new CancelDefinition(Target, 0, 20, MoveCancelPhases.Active, requiresHitConfirm: true);
        Assert.False(hitOnly.ConfirmSatisfied(frame: 4, hitConfirmFrame: -1, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 2, lastContactMoveTick: null, reversed: reversal));
        Assert.True(hitOnly.ConfirmSatisfied(frame: 4, hitConfirmFrame: 2, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 2, lastContactMoveTick: null));
        Assert.False(hitOnly.ConfirmSatisfied(frame: 3, hitConfirmFrame: 3, blockConfirmFrame: -1,
            attackStartFrame: 1, elapsed: 2, lastContactMoveTick: null));
    }

    [Fact]
    public void SixAInputIsConsumedAndDoesNotLeakAfterMoveOrFailedCancel()
    {
        // Forward+LP at neutral starts SixA instead of bare 5A (6A is actually registered).
        var sim = new BattleSimulation(new FightRoster(Build(includeSixA: true), Build(includeSixA: true)));
        BattleState state = Duel();
        state = Step(sim, state, InputBits.Right | InputBits.LightPunch);
        Assert.Equal(SixA, state.Fighter(0).MoveId);
        int firstStart = state.Fighter(0).MoveStartedFrame;
        // Reentry requires an explicit same-move cancel: pressing 6A again must not restart it.
        for (int i = 0; i < 16; i++)
        {
            state = Step(sim, state, InputBits.Right | InputBits.LightPunch);
            if (state.Fighter(0).MoveId == SixA)
                Assert.Equal(firstStart, state.Fighter(0).MoveStartedFrame);
        }
        Assert.Null(state.Fighter(0).MoveId);
        // The repeated 6A input must not leak into a fresh move after recovery.
        for (int i = 0; i < 8; i++)
        {
            state = Step(sim, state, InputBits.None);
            Assert.Null(state.Fighter(0).MoveId);
        }

        // Pressing 6A while Jab is active without a cancel route must not start SixA or survive recovery.
        var sim2 = new BattleSimulation(new FightRoster(Build(includeSixA: true), Build(includeSixA: true)));
        BattleState state2 = Duel();
        state2 = Step(sim2, state2, InputBits.LightPunch);
        Assert.Equal(Jab, state2.Fighter(0).MoveId);
        state2 = Step(sim2, state2, InputBits.None);
        state2 = Step(sim2, state2, InputBits.Right | InputBits.LightPunch);
        bool sawSixA = state2.Fighter(0).MoveId == SixA;
        for (int i = 0; i < 20; i++)
        {
            state2 = Step(sim2, state2, InputBits.None);
            sawSixA |= state2.Fighter(0).MoveId == SixA;
        }
        Assert.False(sawSixA);
        Assert.Null(state2.Fighter(0).MoveId);

        // A registered cancel route that fails its condition must consume 6A without leaking.
        var failedRule = ContactRule(SixA, hit: false, block: false, min: null, max: null, whiff: true);
        var sim3 = new BattleSimulation(new FightRoster(Build([failedRule], includeSixA: true), Build(includeSixA: true)));
        BattleState state3 = Duel();
        state3 = Step(sim3, state3, InputBits.LightPunch);
        Assert.Equal(Jab, state3.Fighter(0).MoveId);
        state3 = Step(sim3, state3, InputBits.None);
        state3 = Step(sim3, state3, InputBits.Right | InputBits.LightPunch);
        Assert.NotEqual(SixA, state3.Fighter(0).MoveId);
        for (int i = 0; i < 20; i++)
        {
            state3 = Step(sim3, state3, InputBits.None);
            Assert.NotEqual(SixA, state3.Fighter(0).MoveId);
        }
        Assert.Null(state3.Fighter(0).MoveId);

        // Explicit same-move cancel allows SixA reentry with a new instance.
        var reentryRule = new CancelDefinition(SixA, 2, 10, MoveCancelPhases.Active | MoveCancelPhases.Recovery,
            allowWhiff: true, allowSameMove: true);
        var sim4 = new BattleSimulation(new FightRoster(
            Build(includeSixA: true, sixACancels: [reentryRule]), Build(includeSixA: true)));
        BattleState state4 = Duel();
        state4 = Step(sim4, state4, InputBits.Right | InputBits.LightPunch);
        Assert.Equal(SixA, state4.Fighter(0).MoveId);
        int reentryStart = state4.Fighter(0).MoveStartedFrame;
        state4 = Step(sim4, state4, InputBits.None);
        state4 = Step(sim4, state4, InputBits.None);
        state4 = Step(sim4, state4, InputBits.Right | InputBits.LightPunch);
        Assert.Equal(SixA, state4.Fighter(0).MoveId);
        Assert.True(state4.Fighter(0).MoveStartedFrame > reentryStart);
    }

    [Fact]
    public void AuthoringViewExposesCancelContactConditions()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json");
        var loaded = NewKOF.BattleCore.Authoring.FighterAuthoring.Load(File.ReadAllText(path), path);
        Assert.True(loaded.Ok, loaded.Diagnostic?.Reason);
        var cancels = loaded.View!.FindMove("CloneZero2000Normal200")!.Cancels;
        Assert.Contains(cancels, c => c.TargetMoveId == "CloneZero2000Normal225" &&
            c.MinimumContactAge == 5 && c.MaximumContactAge == 8 &&
            c.RequiresHitConfirm && c.RequiresBlockConfirm && !c.RequiresWhiff);
        Assert.Contains(cancels, c => c.TargetMoveId == "CloneZero2000Normal225" &&
            c.RequiresWhiff && c.AllowWhiff == false && c.MinimumContactAge is null);
    }

    [Fact]
    public void CancelConditionValidationRejectsContradictoryConfigurations()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CancelDefinition(Target, 0, 5, requiresHitConfirm: true, minimumContactAge: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CancelDefinition(Target, 0, 5, requiresHitConfirm: true, minimumContactAge: -1));
        Assert.Throws<ArgumentException>(() =>
            new CancelDefinition(Target, 0, 5, requiresHitConfirm: true, minimumContactAge: 5, maximumContactAge: 3));
        Assert.Throws<ArgumentException>(() =>
            new CancelDefinition(Target, 0, 5, requiresWhiff: true, allowWhiff: true));
        Assert.Throws<ArgumentException>(() =>
            new CancelDefinition(Target, 0, 5, requiresWhiff: true, requiresHitConfirm: true));
        Assert.ThrowsAny<ArgumentException>(() =>
            new CancelDefinition(Target, 0, 5, minimumContactAge: 2));
        Assert.Throws<ArgumentException>(() =>
            new ReservedCancelDefinition("5B", 0, 5, MoveCancelPhases.Active, requiresHitConfirm: true,
                minimumContactAge: 4, maximumContactAge: 2));
        Assert.Throws<ArgumentException>(() =>
            new ReservedCancelDefinition("5B", 0, 5, MoveCancelPhases.Active, requiresWhiff: true,
                requiresHitConfirm: true));
    }

    [Fact]
    public void ConfirmSatisfiedUsesInclusiveContactAgeAndWhiffPredicate()
    {
        var rule = ContactRule(Target, hit: true, block: false, min: 5, max: 8);
        Assert.False(rule.ConfirmSatisfied(frame: 8, hitConfirmFrame: 3, blockConfirmFrame: -1,
            attackStartFrame: 0, elapsed: 8, lastContactMoveTick: 4)); // age 4
        Assert.True(rule.ConfirmSatisfied(frame: 9, hitConfirmFrame: 3, blockConfirmFrame: -1,
            attackStartFrame: 0, elapsed: 9, lastContactMoveTick: 4)); // age 5
        Assert.True(rule.ConfirmSatisfied(frame: 12, hitConfirmFrame: 3, blockConfirmFrame: -1,
            attackStartFrame: 0, elapsed: 12, lastContactMoveTick: 4)); // age 8
        Assert.False(rule.ConfirmSatisfied(frame: 13, hitConfirmFrame: 3, blockConfirmFrame: -1,
            attackStartFrame: 0, elapsed: 13, lastContactMoveTick: 4)); // age 9

        var whiffRule = ContactRule(Target, hit: false, block: false, min: null, max: null, whiff: true);
        Assert.True(whiffRule.ConfirmSatisfied(frame: 4, hitConfirmFrame: -1, blockConfirmFrame: -1, attackStartFrame: 0));
        Assert.False(whiffRule.ConfirmSatisfied(frame: 4, hitConfirmFrame: 2, blockConfirmFrame: -1, attackStartFrame: 0));
        Assert.False(whiffRule.ConfirmSatisfied(frame: 4, hitConfirmFrame: -1, blockConfirmFrame: 2, attackStartFrame: 0));
    }
}
