using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CloneZeroSpecialRoutingTests
{
    private const string S260 = "CloneZero2000Special260";
    private const string S265 = "CloneZero2000Special265";

    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json")),
        "CloneZero2000");

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events) Begin(
        int p1X = -70, int p2X = -30, bool p1Left = false, bool p2Crouch = false)
    {
        var fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var p1 = FighterState.Create(0, 1000, p1X, p1Left ? Facing.Left : Facing.Right);
        var p2 = FighterState.Create(1, 1000, p2X, p1Left ? Facing.Right : Facing.Left);
        if (p2Crouch) p2 = p2 with { LogicState = FighterLogicState.Crouching };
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

    private static InputBits SixA(Facing facing = Facing.Right) =>
        (facing == Facing.Right ? InputBits.Right : InputBits.Left) | InputBits.LightPunch;

    private static InputBits AttackInput(int stateNo)
    {
        InputBits button = stateNo switch
        {
            200 or 205 or 400 => InputBits.LightPunch,
            210 or 215 or 410 => InputBits.HeavyPunch,
            220 or 225 or 420 => InputBits.LightKick,
            230 or 235 or 430 => InputBits.HeavyKick,
            _ => throw new ArgumentOutOfRangeException(nameof(stateNo)),
        };
        return stateNo is 400 or 410 or 420 or 430 ? button | InputBits.Down : button;
    }

    private static InputBits GuardInput(int stateNo)
    {
        // P2 faces left; Right is back. Low attacks require crouch guard.
        bool low = stateNo is 400 or 420 or 430;
        return InputBits.Right | (low ? InputBits.Down : InputBits.None);
    }

    public static IEnumerable<object[]> ContactSources()
    {
        // state, max contact age (MoveContact=[1,3] or [1,5]), hit range x
        yield return new object[] { 200, 3, 29 };
        yield return new object[] { 205, 3, 20 };
        yield return new object[] { 210, 5, 25 };
        yield return new object[] { 215, 5, 20 };
        yield return new object[] { 220, 3, 28 };
        yield return new object[] { 225, 3, 20 };
        yield return new object[] { 230, 5, 30 };
        yield return new object[] { 235, 5, 20 };
        yield return new object[] { 400, 5, 20 };
        yield return new object[] { 410, 5, 20 };
        yield return new object[] { 420, 5, 20 };
        yield return new object[] { 430, 5, 20 };
    }

    private static string CancelAtContactAge(int stateNo, int hitX, int age, bool block)
    {
        var (sim, state, events) = Begin(-hitX, hitX);
        InputBits guard = block ? GuardInput(stateNo) : InputBits.None;
        Step(sim, ref state, events, AttackInput(stateNo), guard);
        string sourceId = state.Fighter(0).MoveId!;
        Assert.Contains($"Normal{stateNo}", sourceId);
        int guardFrames = 0;
        while ((block ? state.Fighter(0).BlockConfirmFrame : state.Fighter(0).HitConfirmFrame) < 0 &&
               guardFrames++ < 40)
            Step(sim, ref state, events, InputBits.None, guard);
        Assert.True(block ? state.Fighter(0).BlockConfirmFrame >= 0 : state.Fighter(0).HitConfirmFrame >= 0,
            $"source {stateNo} did not contact (block={block})");
        int contactTick = state.Fighter(0).LastContactMoveTick!.Value;
        int targetElapsed = contactTick + age - 1;
        int advance = 0;
        while (state.Fighter(0).IsInMove && state.Fighter(0).MoveElapsedFrames < targetElapsed && advance++ < 120)
            Step(sim, ref state, events, InputBits.None, guard);
        Assert.True(state.Fighter(0).IsInMove, $"source {stateNo} ended before age {age}");
        Step(sim, ref state, events, SixA(), guard);
        // HitPause keeps the buffered cancel frozen; advance until it resolves or the move ends.
        for (int i = 0; i < 70 && state.Fighter(0).IsInMove && state.Fighter(0).MoveId == sourceId; i++)
            Step(sim, ref state, events, InputBits.None, guard);
        return state.Fighter(0).MoveId ?? "";
    }

    [Theory]
    [MemberData(nameof(ContactSources))]
    public void MoveContactWindowsCancelInto265OnHitAndBlock(int stateNo, int maxAge, int hitX)
    {
        Assert.Equal(S265, CancelAtContactAge(stateNo, hitX, 1, block: false));
        Assert.Equal(S265, CancelAtContactAge(stateNo, hitX, maxAge, block: false));
        Assert.Equal(S265, CancelAtContactAge(stateNo, hitX, 1, block: true));
        Assert.Equal(S265, CancelAtContactAge(stateNo, hitX, maxAge, block: true));
    }

    [Theory]
    [InlineData(205, 3, 20)]
    [InlineData(215, 5, 20)]
    [InlineData(400, 5, 20)]
    public void ContactCancelOutsideMaximumAgeDoesNotSelect265Or260(int stateNo, int maxAge, int hitX)
    {
        string result = CancelAtContactAge(stateNo, hitX, maxAge + 1, block: false);
        Assert.NotEqual(S265, result);
        Assert.NotEqual(S260, result);
    }

    [Fact]
    public void NeutralWalkRunAndMirroredSixASelect260Never265()
    {
        // Neutral.
        var (sim, state, events) = Begin(-70, -30);
        Step(sim, ref state, events, SixA());
        Assert.Equal(S260, state.Fighter(0).MoveId);

        // Walk forward then 6A.
        var (simW, stateW, eventsW) = Begin(-300, 300);
        for (int i = 0; i < 10; i++) Step(simW, ref stateW, eventsW, InputBits.Right);
        Assert.True(stateW.Fighter(0).PositionX.ToDouble() > -300);
        Step(simW, ref stateW, eventsW, SixA());
        Assert.Equal(S260, stateW.Fighter(0).MoveId);

        // Run then 6A.
        var (simR, stateR, eventsR) = Begin(-300, 300);
        Step(simR, ref stateR, eventsR, InputBits.Right);
        Step(simR, ref stateR, eventsR, InputBits.None);
        Step(simR, ref stateR, eventsR, InputBits.Right);
        Assert.Equal(FighterLogicState.Running, stateR.Fighter(0).LogicState);
        Step(simR, ref stateR, eventsR, SixA());
        Assert.Equal(S260, stateR.Fighter(0).MoveId);

        // Mirrored facing: forward is Left, 260 turns to face the opponent on the left.
        var (simM, stateM, eventsM) = Begin(70, 30, p1Left: true);
        Step(simM, ref stateM, eventsM, SixA(Facing.Left));
        Assert.Equal(S260, stateM.Fighter(0).MoveId);
        Assert.Equal(Facing.Left, stateM.Fighter(0).Facing);
    }

    [Fact]
    public void DownForwardPlusLightPunchDoesNotEnterSixA()
    {
        var (sim, state, events) = Begin(-70, -30);
        Step(sim, ref state, events, InputBits.Down | InputBits.Right | InputBits.LightPunch);
        Assert.NotEqual(S260, state.Fighter(0).MoveId);
        Assert.NotEqual(S265, state.Fighter(0).MoveId);
    }

    [Fact]
    public void TwoAHitCancelInto265AndSelfReentryUseNewInstances()
    {
        var (sim, state, events) = Begin(-20, 20);
        Step(sim, ref state, events, InputBits.Down | InputBits.LightPunch);
        Assert.Equal("CloneZero2000Normal400", state.Fighter(0).MoveId);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 20)
            Step(sim, ref state, events, InputBits.None);
        Assert.True(state.Fighter(0).HitConfirmFrame >= 0);
        Step(sim, ref state, events, SixA()); // age 1, buffered through hitstop
        guard = 0;
        while (state.Fighter(0).MoveId != S265 && guard++ < 70)
            Step(sim, ref state, events, InputBits.None);
        Assert.Equal(S265, state.Fighter(0).MoveId);
        int firstStart = state.Fighter(0).MoveStartedFrame;

        // Wait for 265 to hit; then press 6A inside MoveContact=[1,5] for self reentry.
        guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 60)
            Step(sim, ref state, events, InputBits.None);
        Assert.True(state.Fighter(0).HitConfirmFrame >= 0, "265 did not hit target");
        Step(sim, ref state, events, SixA());
        guard = 0;
        while (state.Fighter(0).MoveStartedFrame == firstStart && guard++ < 70)
            Step(sim, ref state, events, InputBits.None);
        Assert.Equal(S265, state.Fighter(0).MoveId);
        Assert.True(state.Fighter(0).MoveStartedFrame > firstStart);
    }

    [Fact]
    public void Whiffing265InAnimElem8To9CancelsInto260()
    {
        var fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var p1 = FighterState.Create(0, 1000, -70, Facing.Right) with
        {
            LogicState = FighterLogicState.Startup,
            MoveId = S265,
            MoveStartedFrame = 0,
            MoveElapsedFrames = 12,
            PhaseRemainingFrames = 1,
        };
        var state = new BattleState(0, [p1, FighterState.Create(1, 1000, 400, Facing.Left)],
            BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, SixA()); // next move tick is 13 = AnimElem 8
        Assert.Equal(S260, state.Fighter(0).MoveId);
    }

    [Fact]
    public void FailedCancelInputDoesNotLeakInto260AfterRecovery()
    {
        // 2A whiff, press 6A before its AnimElem=3..5 whiff window: input must expire, not fire 260.
        var (sim, state, events) = Begin(-300, 300);
        Step(sim, ref state, events, InputBits.Down | InputBits.LightPunch);
        Assert.Equal("CloneZero2000Normal400", state.Fighter(0).MoveId);
        Step(sim, ref state, events, SixA()); // startup, before whiff window
        Assert.NotEqual(S260, state.Fighter(0).MoveId);
        Assert.NotEqual(S265, state.Fighter(0).MoveId);
        for (int i = 0; i < 40; i++)
        {
            Step(sim, ref state, events, InputBits.None);
            Assert.NotEqual(S260, state.Fighter(0).MoveId);
            Assert.NotEqual(S265, state.Fighter(0).MoveId);
        }
        Assert.Null(state.Fighter(0).MoveId);

        // 2A whiff at the exact AnimElem=3..5 window (ticks 3..6) cancels into 260.
        var (simW, stateW, eventsW) = Begin(-300, 300);
        Step(simW, ref stateW, eventsW, InputBits.Down | InputBits.LightPunch);
        int guard = 0;
        while (stateW.Fighter(0).IsInMove && stateW.Fighter(0).MoveElapsedFrames < 5 && guard++ < 40)
            Step(simW, ref stateW, eventsW, InputBits.None);
        Step(simW, ref stateW, eventsW, SixA());
        Assert.Equal(S260, stateW.Fighter(0).MoveId);
    }

    [Fact]
    public void MirroredFacingContactCancelSelects265()
    {
        var (sim, state, events) = Begin(20, -20, p1Left: true);
        Step(sim, ref state, events, InputBits.HeavyPunch);
        Assert.Contains("Normal", state.Fighter(0).MoveId);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 20)
            Step(sim, ref state, events, InputBits.None);
        Assert.True(state.Fighter(0).HitConfirmFrame >= 0);
        Step(sim, ref state, events, SixA(Facing.Left));
        guard = 0;
        while (state.Fighter(0).MoveId != S265 && guard++ < 70)
            Step(sim, ref state, events, InputBits.None);
        Assert.Equal(S265, state.Fighter(0).MoveId);
        Assert.Equal(Facing.Left, state.Fighter(0).Facing);
    }

    private static BattleState Start265AtElapsed(int elapsed, out BattleSimulation sim, out List<BattleEvent> events)
    {
        var fighter = Zero();
        sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var logic = elapsed < 13 ? FighterLogicState.Startup
            : elapsed < 16 ? FighterLogicState.Active : FighterLogicState.Recovery;
        int remaining = elapsed < 13 ? 13 - elapsed : elapsed < 16 ? 16 - elapsed : 34 - elapsed;
        var p1 = FighterState.Create(0, 1000, -70, Facing.Right) with
        {
            LogicState = logic,
            MoveId = S265,
            MoveStartedFrame = 0,
            MoveElapsedFrames = elapsed,
            PhaseRemainingFrames = remaining,
        };
        events = new List<BattleEvent>();
        return new BattleState(0, [p1, FighterState.Create(1, 1000, 400, Facing.Left)],
            BattleState.CurrentStateVersion);
    }

    [Theory]
    [InlineData(4)]   // next tick 5: before AnimElem=8
    [InlineData(19)]  // next tick 20: after AnimElem=9
    public void Whiffing265OutsideAnimElem8To9DoesNotCancelOrLeak260(int elapsed)
    {
        var state = Start265AtElapsed(elapsed, out var sim, out var events);
        Step(sim, ref state, events, SixA());
        Assert.Equal(S265, state.Fighter(0).MoveId);
        for (int i = 0; i < 40; i++)
        {
            Step(sim, ref state, events, InputBits.None);
            Assert.NotEqual(S260, state.Fighter(0).MoveId);
        }
        Assert.Null(state.Fighter(0).MoveId);
    }

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events) Reach265Hit()
    {
        var (sim, state, events) = Begin(-20, 20);
        Step(sim, ref state, events, InputBits.Down | InputBits.LightPunch);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 20)
            Step(sim, ref state, events, InputBits.None);
        Assert.True(state.Fighter(0).HitConfirmFrame >= 0);
        Step(sim, ref state, events, SixA());
        guard = 0;
        while (state.Fighter(0).MoveId != S265 && guard++ < 70)
            Step(sim, ref state, events, InputBits.None);
        Assert.Equal(S265, state.Fighter(0).MoveId);
        guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 60)
            Step(sim, ref state, events, InputBits.None);
        Assert.True(state.Fighter(0).HitConfirmFrame >= 0, "265 did not hit target");
        return (sim, state, events);
    }

    [Fact]
    public void SelfReentryOutsideMoveContactWindowDoesNotSelect265Or260()
    {
        var (sim, state, events) = Reach265Hit();
        int start = state.Fighter(0).MoveStartedFrame;
        int contactTick = state.Fighter(0).LastContactMoveTick!.Value;
        int guard = 0;
        while (state.Fighter(0).IsInMove && state.Fighter(0).MoveElapsedFrames < contactTick + 5 && guard++ < 80)
            Step(sim, ref state, events, InputBits.None);
        Step(sim, ref state, events, SixA()); // age 6 > MoveContact=[1,5]
        for (int i = 0; i < 12 && state.Fighter(0).IsInMove; i++)
        {
            Step(sim, ref state, events, InputBits.None);
            Assert.NotEqual(S260, state.Fighter(0).MoveId);
            if (state.Fighter(0).MoveId == S265)
                Assert.Equal(start, state.Fighter(0).MoveStartedFrame);
        }
        Assert.NotEqual(S260, state.Fighter(0).MoveId);
    }

    [Fact]
    public void SuccessfulCancelConsumesSixAInputWithoutResidualRetrigger()
    {
        var (sim, state, events) = Begin(-300, 300);
        Step(sim, ref state, events, InputBits.Down | InputBits.LightPunch);
        int guard = 0;
        while (state.Fighter(0).IsInMove && state.Fighter(0).MoveElapsedFrames < 5 && guard++ < 40)
            Step(sim, ref state, events, InputBits.None);
        Step(sim, ref state, events, SixA());
        Assert.Equal(S260, state.Fighter(0).MoveId);
        int start = state.Fighter(0).MoveStartedFrame;
        for (int i = 0; i < 80; i++)
        {
            Step(sim, ref state, events, InputBits.None);
            Assert.NotEqual(S265, state.Fighter(0).MoveId);
            if (state.Fighter(0).MoveId == S260)
                Assert.Equal(start, state.Fighter(0).MoveStartedFrame);
        }
        Assert.Null(state.Fighter(0).MoveId);
    }

    [Fact]
    public void FiveCWhiffInAnimElem5To7CancelsInto260()
    {
        var (sim, state, events) = Begin(-300, 300);
        Step(sim, ref state, events, InputBits.HeavyPunch);
        Assert.Equal("CloneZero2000Normal210", state.Fighter(0).MoveId);
        var rule = Zero().FindMoveById("CloneZero2000Normal210")!.Cancels
            .Single(c => c.TargetMoveId == S260 && c.RequiresWhiff);
        int guard = 0;
        while (state.Fighter(0).IsInMove && state.Fighter(0).MoveElapsedFrames < rule.WindowFirstFrame - 1 && guard++ < 60)
            Step(sim, ref state, events, InputBits.None);
        Step(sim, ref state, events, SixA());
        Assert.Equal(S260, state.Fighter(0).MoveId);
    }

    [Fact]
    public void Native265ChainDamageAndGuardEventsMatch()
    {
        // 2A -> 265: native 56 + 90 = 146.
        var (simA, stateA, eventsA) = Reach265Hit();
        for (int i = 0; i < 40; i++) Step(simA, ref stateA, eventsA, InputBits.None);
        Assert.Equal([56, 90], eventsA.Where(e => e.Type == BattleEventType.Hit).Select(e => e.Amount));
        Assert.Equal(1000 - 146, stateA.Fighter(1).Health);

        // 5C -> 265: native 125 + 90 = 215.
        var (simC, stateC, eventsC) = Begin(-20, 20);
        Step(simC, ref stateC, eventsC, InputBits.HeavyPunch);
        int guard = 0;
        while (stateC.Fighter(0).HitConfirmFrame < 0 && guard++ < 20)
            Step(simC, ref stateC, eventsC, InputBits.None);
        Step(simC, ref stateC, eventsC, SixA());
        guard = 0;
        while (stateC.Fighter(0).MoveId != S265 && guard++ < 80)
            Step(simC, ref stateC, eventsC, InputBits.None);
        Assert.Equal(S265, stateC.Fighter(0).MoveId);
        for (int i = 0; i < 90; i++) Step(simC, ref stateC, eventsC, InputBits.None);
        Assert.Equal([125, 90], eventsC.Where(e => e.Type == BattleEventType.Hit).Select(e => e.Amount));
        Assert.Equal(1000 - 215, stateC.Fighter(1).Health);

        // 5C blocked -> 265 blocked: two guard events, no damage.
        var (simB, stateB, eventsB) = Begin(-20, 20);
        Step(simB, ref stateB, eventsB, InputBits.HeavyPunch, InputBits.Right);
        guard = 0;
        while (stateB.Fighter(0).BlockConfirmFrame < 0 && guard++ < 30)
            Step(simB, ref stateB, eventsB, InputBits.None, InputBits.Right);
        Step(simB, ref stateB, eventsB, SixA(), InputBits.Right);
        guard = 0;
        while (stateB.Fighter(0).MoveId != S265 && guard++ < 80)
            Step(simB, ref stateB, eventsB, InputBits.None, InputBits.Right);
        Assert.Equal(S265, stateB.Fighter(0).MoveId);
        for (int i = 0; i < 90; i++) Step(simB, ref stateB, eventsB, InputBits.None, InputBits.Right);
        var blocked = eventsB.Where(e => e.Type == BattleEventType.Blocked).ToArray();
        Assert.Equal(["CloneZero2000Normal215", S265], blocked.Select(e => e.MoveId));
        Assert.All(blocked, e => Assert.Equal(0, e.Amount));
        Assert.Equal(1000, stateB.Fighter(1).Health);
    }

    [Fact]
    public void AiNeutralSkips265AndCancelPlansItAfterHit()
    {
        var fighter = Zero();
        var roster = new FightRoster(fighter, fighter);
        var profile = new AiDifficultyProfile(1, 0, 1, 0, 1000, 0, 1000, 0, 2,
            FixedPoint.FromInt(85), 1000, 1, 0, 1000);
        var policy = new AiController(profile);

        var neutralState = new BattleState(0, [
            FighterState.Create(0, 1000, -70, Facing.Right),
            FighterState.Create(1, 1000, -30, Facing.Left)], BattleState.CurrentStateVersion);
        var neutral = policy.Decide(new AiObservation(neutralState, roster, 0),
            new AiPolicyState(0, 123, fighter.FighterId, observations: []));
        Assert.NotEqual(S265, neutral.State.TargetMove);

        var cancelState = new BattleState(10, [
            FighterState.Create(0, 1000, -30, Facing.Right) with
            {
                LogicState = FighterLogicState.Active, MoveId = "CloneZero2000Normal215",
                MoveStartedFrame = 0, MoveElapsedFrames = 6, PhaseRemainingFrames = 4,
                HitConfirmFrame = 2, LastContactMoveTick = 5,
            },
            FighterState.Create(1, 1000, 0, Facing.Left) with
            {
                LogicState = FighterLogicState.Hitstun, StunRemainingFrames = 20,
            }], BattleState.CurrentStateVersion);
        var previous = new BattleState(9, [
            cancelState.Fighter(0) with { MoveElapsedFrames = 5, PhaseRemainingFrames = 5 },
            cancelState.Fighter(1)], BattleState.CurrentStateVersion);
        var decision = policy.Decide(new AiObservation(cancelState, roster, 0),
            new AiPolicyState(10, 123, fighter.FighterId,
                observations: [new AiObservation(previous, roster, 0)]));
        Assert.Equal("Combo", decision.State.Action);
        Assert.Equal(S265, decision.State.TargetMove);
        Assert.NotEmpty(decision.State.Plan);
    }

    [Fact]
    public void FiveCBlockInto265UsesGroundVelocityAsGuardSlide()
    {
        var (sim, state, events) = Begin(-20, 20);
        InputBits guardInput = InputBits.Right;
        Step(sim, ref state, events, InputBits.HeavyPunch, guardInput);
        Assert.Equal("CloneZero2000Normal215", state.Fighter(0).MoveId);
        int guard = 0;
        while (state.Fighter(0).BlockConfirmFrame < 0 && guard++ < 30)
            Step(sim, ref state, events, InputBits.None, guardInput);
        Assert.True(state.Fighter(0).BlockConfirmFrame >= 0);
        Step(sim, ref state, events, SixA(), guardInput); // age 1, buffered through block hitstop
        guard = 0;
        while (state.Fighter(0).MoveId != S265 && guard++ < 80)
            Step(sim, ref state, events, InputBits.None, guardInput);
        Assert.Equal(S265, state.Fighter(0).MoveId);
        // Advance until 265 is blocked.
        guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Blocked && e.MoveId == S265) && guard++ < 80)
            Step(sim, ref state, events, InputBits.None, guardInput);
        Assert.Contains(events, e => e.Type == BattleEventType.Blocked && e.MoveId == S265);
        Assert.Equal(FighterLogicState.Blockstun, state.Fighter(1).LogicState);
        Assert.Equal(10.35, state.Fighter(1).VelocityX.ToDouble(), 3);
        Assert.Equal(0.85, state.Fighter(1).KnockbackFriction.ToDouble(), 3);
    }
}
