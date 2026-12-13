using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class E5R11PhysicalDirectionTests
{
    [Fact]
    public void HeldOverlapWinner_IsPhysicalWhenFacingChanges()
    {
        var definitions = new[] { new CommandDefinition("Motion",
            new[] { CommandDirection.Down, CommandDirection.Back, CommandDirection.Forward },
            InputBits.LightPunch, keyboardOverlapDirections: true) };
        var state = RecognitionState.Empty.Advance(InputBits.Left, Facing.Right, 0, 0, definitions);
        state = state.Advance(InputBits.Left | InputBits.Right, Facing.Right, 1, 0, definitions);
        Assert.Equal(CommandDirection.Forward, state.KeyboardDirections[^1].Direction);
        state = state.Advance(InputBits.Left | InputBits.Right, Facing.Left, 2, 0, definitions);
        Assert.Equal(CommandDirection.Back, state.KeyboardDirections[^1].Direction);
    }
}
