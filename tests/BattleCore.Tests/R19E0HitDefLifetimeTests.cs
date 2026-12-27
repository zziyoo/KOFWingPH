using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19E0HitDefLifetimeTests
{
    private static string Source() => File.ReadAllText(Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "../../../../../tests/fixtures/combat-import/generated/owned-lifetime/fighter.json")));

    [Theory]
    [InlineData(0, "hit")] [InlineData(1, "hit")]
    [InlineData(0, "block")] [InlineData(1, "block")]
    [InlineData(0, "whiff")] [InlineData(1, "whiff")]
    public void LastAnimationTickCanBeFirstContactWithNoAddedRecovery(int seat, string outcome)
    {
        var fighter = FighterDataLoader.LoadDocument(Source(), "owned-lifetime").Definition;
        var move = Assert.Single(fighter.Moves);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, [FighterState.Create(0, 1000, -150, Facing.Right),
            FighterState.Create(1, 1000, 150, Facing.Left)], BattleState.CurrentStateVersion);
        int expected = 1000 - (outcome == "hit" ? 13 : outcome == "block" ? 1 : 0);
        bool sawRecovery = false;
        var seen = new HashSet<int>();
        for (int step = 0; step < 24; step++) {
            // Bring the target into range only on the final original AIR tick.
            if (step == 6 && outcome != "whiff")
                state = new BattleState(state.Frame, [state.Fighter(0) with { PositionX = FixedPoint.FromInt(-25) },
                    state.Fighter(1) with { PositionX = FixedPoint.FromInt(25) }], state.StateVersion, state.Round);
            var press = step == 0 ? InputBits.LightPunch : InputBits.None;
            var block = outcome == "block" && step == 6 ? (seat == 0 ? InputBits.Right : InputBits.Left) : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame, seat == 0 ? press : block, seat == 1 ? press : block)).State;
            var actor = state.Fighter(seat);
            if (actor.MoveId == move.MoveId) {
                seen.Add(actor.MoveElapsedFrames);
                sawRecovery |= actor.LogicState == FighterLogicState.Recovery;
                Assert.Equal(actor.MoveElapsedFrames is 2 or 5 or 6,
                    FighterBoxes.GetActiveHitboxes(actor, fighter).Count != 0);
            }
            Assert.Equal(step < 6 ? 1000 : expected, state.Fighter(1-seat).Health);
            if (outcome == "whiff" && step == 7) Assert.Null(actor.MoveId);
        }
        Assert.Equal(Enumerable.Range(0, 7), seen.Order());
        Assert.False(sawRecovery);
        Assert.Null(state.Fighter(seat).MoveId);
        Assert.Equal(-1, state.Fighter(seat).SourceAction!.ActiveHitDef);
    }

    [Fact]
    public void NonSourceMovesStillRequirePositiveRecovery()
    {
        var doc = JsonNode.Parse(Source())!;
        doc["moves"]![0]!.AsObject().Remove("sourceProgram");
        var ex = Record.Exception(() => FighterDataLoader.LoadDocument(doc.ToJsonString(), "native"));
        Assert.NotNull(ex);
        Assert.Contains("recoveryFrames", ex.ToString());
    }
}
