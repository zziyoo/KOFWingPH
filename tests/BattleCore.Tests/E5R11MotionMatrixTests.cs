using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class E5R11MotionMatrixTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (string motion in new[] { "236", "214", "623", "426", "246", "236236" })
        foreach (bool mirror in new[] { false, true })
        foreach (int speed in new[] { 1, 2, 3 })
        foreach (int late in new[] { 0, 2, 4 })
            yield return new object[] { motion, mirror, speed, late };
    }

    private static CommandDirection Direction(char digit) => digit switch
    {
        '2' => CommandDirection.Down, '3' => CommandDirection.DownForward,
        '1' => CommandDirection.DownBack, '4' => CommandDirection.Back,
        '6' => CommandDirection.Forward, _ => throw new ArgumentException(),
    };

    private static InputBits Bits(char digit, bool mirror)
    {
        InputBits forward = mirror ? InputBits.Left : InputBits.Right;
        InputBits back = mirror ? InputBits.Right : InputBits.Left;
        return digit switch { '2' => InputBits.Down, '3' => InputBits.Down | forward,
            '1' => InputBits.Down | back, '4' => back, '6' => forward, _ => InputBits.None };
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void CommonMotions_WithPhysicalTransitionsAndDelayedButton_MatchOnce(
        string motion, bool mirror, int speed, int late)
    {
        var definition = new CommandDefinition("Matrix", motion.Select(Direction).ToArray(),
            InputBits.LightPunch, maxSequenceFrames: 48, buttonToleranceFrames: 8,
            neutralGapFrames: 12, neutralGapEntries: 2, transitionGapFrames: 8, transitionGapEntries: 8,
            keyboardOverlapDirections: true);
        var state = RecognitionState.Empty;
        int frame = 0;
        InputBits previous = InputBits.None;
        var facing = mirror ? Facing.Left : Facing.Right;
        void Feed(InputBits bits) => state = state.Advance(bits, facing, frame++, 0, new[] { definition });
        foreach (char digit in motion)
        {
            var bits = Bits(digit, mirror);
            if (previous != InputBits.None && previous != bits)
                Feed(previous | bits);
            for (int i = 0; i < speed; i++) Feed(bits);
            previous = bits;
        }
        for (int i = 0; i < late; i++) Feed(InputBits.None);
        Feed((late == 0 ? previous : InputBits.None) | InputBits.LightPunch);
        Assert.Equal("Matrix", state.Last?.CommandId);
        int recognized = state.Last!.RecognizedFrame;
        state = state.WithResultConsumed(recognized);
        Feed(InputBits.None);
        Feed(InputBits.LightPunch);
        Assert.DoesNotContain(state.Buffer, b => !b.Consumed);
    }

    [Theory]
    [InlineData("46", 0)]
    [InlineData("426", 0)]
    [InlineData("2646", 0)]
    [InlineData("246", 50)]
    [InlineData("", 0)]
    public void Tolerance_DoesNotAcceptMissingDownWrongCardinalOrderOrTimeout(string input, int delay)
    {
        foreach (bool mirror in new[] { false, true })
        {
            var definition = new CommandDefinition("246", "246".Select(Direction).ToArray(),
                InputBits.LightPunch, maxSequenceFrames: 48, buttonToleranceFrames: 8,
                neutralGapFrames: 12, neutralGapEntries: 2, transitionGapFrames: 8, transitionGapEntries: 2,
                keyboardOverlapDirections: true);
            var state = RecognitionState.Empty;
            int frame = 0;
            void Feed(InputBits bits) => state = state.Advance(bits, mirror ? Facing.Left : Facing.Right,
                frame++, 0, new[] { definition });
            foreach (char digit in input) Feed(Bits(digit, mirror));
            if (input.Length == 0) Feed(InputBits.Left | InputBits.Right);
            for (int i = 0; i < delay; i++) Feed(InputBits.None);
            Feed(InputBits.LightPunch);
            Assert.Null(state.Last);
        }
    }
}
