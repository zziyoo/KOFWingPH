using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CloneZeroCounterLatchTests
{
    private const string S265 = "CloneZero2000Special265";

    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json")),
        "CloneZero2000");

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events) Begin(int p1X, int p2X)
    {
        var fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, p1X, Facing.Right),
            FighterState.Create(1, 1000, p2X, Facing.Left)],
            BattleState.CurrentStateVersion);
        return (sim, state, new List<BattleEvent>());
    }

    private static BattleState Step(BattleSimulation sim, ref BattleState state, List<BattleEvent> events,
        InputBits p1, InputBits p2 = InputBits.None)
    {
        var result = sim.Step(state, new FrameInput(state.Frame, p1, p2));
        state = result.State;
        events.AddRange(result.Events);
        return state;
    }

    private static HitDefPayload Payload(BattleState state, int seat, string identity)
    {
        var payload = state.Fighter(seat).HitDefPayloads?.Find(identity);
        Assert.NotNull(payload);
        return payload!.Value;
    }

    [Fact]
    public void CounterCancelLatchesPreviousStateVar5OnEntry()
    {
        // Native counter_cancel_5a_5b: 5A whiff-cancels to 5B while P2 is already attacking;
        // the 5B tick-0 HitDef latches var(5)=2 from old StateNo 200 -> 69 counter damage.
        var (sim, state, events) = Begin(-70, 55);
        Step(sim, ref state, events, InputBits.None, InputBits.HeavyPunch); // P2 5C starts first
        Step(sim, ref state, events, InputBits.LightPunch); // P1 5A starts one frame later
        Assert.Equal("CloneZero2000Normal200", state.Fighter(0).MoveId);
        Assert.Equal("CloneZero2000Normal210", state.Fighter(1).MoveId);
        while (state.Fighter(0).MoveElapsedFrames < 7)
            Step(sim, ref state, events, InputBits.None, InputBits.None);
        Step(sim, ref state, events, InputBits.LightKick);
        Assert.Equal("CloneZero2000Normal220", state.Fighter(0).MoveId);
        var payload = Payload(state, 0, "normal220");
        Assert.True(payload.Counter);
        Assert.Equal(69, payload.Damage);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 30)
            Step(sim, ref state, events, InputBits.None, InputBits.None);
        var hit = Assert.Single(events, e => e.Type == BattleEventType.Hit);
        Assert.Equal("CloneZero2000Normal220", hit.MoveId);
        Assert.Equal(69, hit.Amount);
        Assert.Equal(1000 - 69, state.Fighter(1).Health);
    }

    [Fact]
    public void CounterCancelStillLatchesWhenOpponentExitsAttackNextFrame()
    {
        // Native counter_exit_5a_5b: P2 5A ends on the frame after P1 5B entry; entry tick
        // still sees the previous attacking state and latches 69.
        var (sim, state, events) = Begin(-70, 60);
        Step(sim, ref state, events, InputBits.None, InputBits.LightPunch); // P2 5A at native rel0
        for (int i = 0; i < 4; i++)
            Step(sim, ref state, events, InputBits.None, InputBits.None);
        Step(sim, ref state, events, InputBits.LightPunch); // P1 5A at native rel5
        Assert.Equal("CloneZero2000Normal200", state.Fighter(0).MoveId);
        while (state.Fighter(0).MoveElapsedFrames < 7)
            Step(sim, ref state, events, InputBits.None, InputBits.None);
        Step(sim, ref state, events, InputBits.LightKick);
        Assert.Equal("CloneZero2000Normal220", state.Fighter(0).MoveId);
        Assert.Equal("CloneZero2000Normal200", state.Fighter(1).MoveId);
        var payload = Payload(state, 0, "normal220");
        Assert.True(payload.Counter);
        Assert.Equal(69, payload.Damage);
        // Opponent leaves 5A on the following frame; the latched payload stays 69.
        Step(sim, ref state, events, InputBits.None, InputBits.None);
        Assert.Null(state.Fighter(1).MoveId);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 30)
            Step(sim, ref state, events, InputBits.None, InputBits.None);
        Assert.Equal(69, Assert.Single(events, e => e.Type == BattleEventType.Hit).Amount);
    }

    [Fact]
    public void SameFrameAttackEntryLatchesNormalDamageOnBothSides()
    {
        // Native counter_same_frame_5c: both enter 5C on the same frame; both tick-0
        // HitDefs latch normal 125 (var(10) only becomes visible next tick).
        var (sim, state, events) = Begin(-20, 20);
        Step(sim, ref state, events, InputBits.HeavyPunch, InputBits.HeavyPunch);
        Assert.Equal("CloneZero2000Normal215", state.Fighter(0).MoveId);
        Assert.Equal("CloneZero2000Normal215", state.Fighter(1).MoveId);
        foreach (int seat in new[] { 0, 1 })
        {
            var payload = Payload(state, seat, "normal215");
            Assert.False(payload.Counter);
            Assert.Equal(125, payload.Damage);
        }
        int guard = 0;
        while (events.Count(e => e.Type == BattleEventType.Hit) < 2 && guard++ < 40)
            Step(sim, ref state, events, InputBits.None, InputBits.None);
        var hits = events.Where(e => e.Type == BattleEventType.Hit).ToArray();
        Assert.Equal(2, hits.Length);
        Assert.All(hits, h => Assert.Equal(125, h.Amount));
        Assert.Equal(1000 - 125, state.Fighter(0).Health);
        Assert.Equal(1000 - 125, state.Fighter(1).Health);
    }

    [Fact]
    public void Counter5CCancelInto265UsesNormal265DamageAndNativeTiming()
    {
        // Native counter_5c_cancel265: P2 is attacking 2C; P1 5C entry latches normal 125,
        // then cancels into 265 during hitpause, whose later HitDef stays normal 90.
        var (sim, state, events) = Begin(-70, -30);
        Step(sim, ref state, events, InputBits.None, InputBits.Down | InputBits.HeavyPunch);
        Step(sim, ref state, events, InputBits.HeavyPunch);
        Assert.Equal("CloneZero2000Normal215", state.Fighter(0).MoveId);
        Assert.Equal("CloneZero2000Normal410", state.Fighter(1).MoveId);
        var first = Payload(state, 0, "normal215");
        Assert.False(first.Counter);
        Assert.Equal(125, first.Damage);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 20)
            Step(sim, ref state, events, InputBits.None, InputBits.None);
        Assert.Equal(125, Assert.Single(events, e => e.Type == BattleEventType.Hit).Amount);
        Step(sim, ref state, events, InputBits.Right | InputBits.LightPunch);
        guard = 0;
        while (state.Fighter(0).MoveId != S265 && guard++ < 80)
            Step(sim, ref state, events, InputBits.None, InputBits.None);
        Assert.Equal(S265, state.Fighter(0).MoveId);
        guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit && e.MoveId == S265) && guard++ < 60)
            Step(sim, ref state, events, InputBits.None, InputBits.None);
        var second = Assert.Single(events, e => e.Type == BattleEventType.Hit && e.MoveId == S265);
        Assert.Equal(90, second.Amount);
        Assert.Equal(1000 - 215, state.Fighter(1).Health);
    }

    [Fact]
    public void SelfReentry265MatchesNativeThreeHitChain()
    {
        // Native reentry_265: 2A 56 -> 265 90 -> self-reentry 265 90 = 236.
        var (sim, state, events) = Begin(-20, 10);
        Step(sim, ref state, events, InputBits.Down | InputBits.LightPunch);
        Assert.Equal("CloneZero2000Normal400", state.Fighter(0).MoveId);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 20)
            Step(sim, ref state, events, InputBits.None);
        Step(sim, ref state, events, InputBits.Right | InputBits.LightPunch);
        guard = 0;
        while (state.Fighter(0).MoveId != S265 && guard++ < 80)
            Step(sim, ref state, events, InputBits.None);
        Assert.Equal(S265, state.Fighter(0).MoveId);
        int firstStart = state.Fighter(0).MoveStartedFrame;
        guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 60)
            Step(sim, ref state, events, InputBits.None);
        Assert.True(state.Fighter(0).HitConfirmFrame >= 0);
        Step(sim, ref state, events, InputBits.Right | InputBits.LightPunch);
        guard = 0;
        while (state.Fighter(0).MoveStartedFrame == firstStart && guard++ < 70)
            Step(sim, ref state, events, InputBits.None);
        Assert.Equal(S265, state.Fighter(0).MoveId);
        Assert.True(state.Fighter(0).MoveStartedFrame > firstStart);
        guard = 0;
        while (events.Count(e => e.Type == BattleEventType.Hit) < 3 && guard++ < 120)
            Step(sim, ref state, events, InputBits.None);
        var hits = events.Where(e => e.Type == BattleEventType.Hit).ToArray();
        Assert.Equal([56, 90, 90], hits.Select(h => h.Amount));
        Assert.Equal([400, 265, 265], hits.Select(h => stateMoveId(h)));
        Assert.Equal(1000 - 236, state.Fighter(1).Health);

        static int stateMoveId(BattleEvent hit) => hit.MoveId switch
        {
            "CloneZero2000Normal400" => 400,
            S265 => 265,
            _ => -1,
        };
    }
}
