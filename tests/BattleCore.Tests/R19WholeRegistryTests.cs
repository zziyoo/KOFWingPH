using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19WholeRegistryTests
{
    static readonly string PathToConfig = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        "../../../../../tests/fixtures/whole-import/generated/fighter.json"));

    [Theory]
    [InlineData(InputBits.LightPunch, 73, 29, 1)]
    [InlineData(InputBits.HeavyPunch, 88, 24, 2)]
    [InlineData(InputBits.LightKick, 77, 0, 0)]
    [InlineData(InputBits.HeavyKick, 164, 0, 0)]
    public void SharedGeneratedFighterRunsEveryDiscoveredEntryOnBothSeats(
        InputBits input, int sourceState, int expectedDamage, int expectedHits)
    {
        var fighter = FighterDataLoader.LoadDocument(File.ReadAllText(PathToConfig), PathToConfig).Definition;
        Assert.Equal(4, fighter.Moves.Count);
        for (int seat = 0; seat < 2; seat++)
        {
            bool moving = sourceState == 77;
            var sim = new BattleSimulation(new FightRoster(fighter, fighter));
            int distance = moving ? 100 : 30;
            var state = new BattleState(0,
                [FighterState.Create(0, 1000, -distance, Facing.Right),
                 FighterState.Create(1, 1000, distance, Facing.Left)], BattleState.CurrentStateVersion);
            string moveId = "OwnedMultiState" + sourceState;
            int hits = 0, observed = 0;
            var start = state.Fighter(seat).PositionX;
            for (int tick = 0; tick < 100; tick++)
            {
                var press = tick == 0 ? input : InputBits.None;
                if (moving && tick < 18) press |= seat == 0 ? InputBits.Right : InputBits.Left;
                int hp = state.Fighter(1-seat).Health;
                state = sim.Step(state, new FrameInput(state.Frame, seat == 0 ? press : InputBits.None,
                    seat == 1 ? press : InputBits.None)).State;
                if (state.Fighter(seat).MoveId == moveId) observed++;
                if (state.Fighter(1-seat).Health < hp) hits++;
            }
            Assert.True(observed > 0, $"{moveId} not reached on seat {seat}");
            Assert.Equal(expectedHits,hits);
            Assert.Equal(1000-expectedDamage,state.Fighter(1-seat).Health);
            if (moving) Assert.True(seat == 0 ? state.Fighter(seat).PositionX > start : state.Fighter(seat).PositionX < start);
            Assert.Null(state.Fighter(seat).MoveId);
            Assert.Equal(FighterLogicState.Standing,state.Fighter(seat).LogicState);
        }
    }
}
