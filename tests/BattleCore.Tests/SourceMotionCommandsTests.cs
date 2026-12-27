using System.Text.Json;
using NewKOF.BattleCore.Simulation;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceMotionCommandsTests
{
    private const int Up = 1, Down = 2, Left = 4, Right = 8, Start = 1024;

    [Theory]
    [InlineData(1, Right)]
    [InlineData(-1, Left)]
    public void AReleasedDiagonalLegCreatesAPureDirectionEdge(int facing, int forward)
    {
        var clock = new SourceMotionCommands();
        for (int i = 0; i < 123; i++) clock = clock.Sample(0, facing);
        Assert.Equal((-123, -123, -123, -123, -123, 123),
            (clock.U, clock.D, clock.B, clock.F, clock.S, clock.N));
        Assert.Empty(clock.Names());

        var diagonal = clock.Sample(Up | forward, facing);
        Assert.Equal(new[] { "holdfwd", "holdup" }, diagonal.Names());
        var pure = diagonal.Sample(forward, facing);
        Assert.Equal((-1, 2), (pure.U, pure.F));
        Assert.Equal(new[] { "fwd", "holdfwd" }, pure.Names());
        var hold = pure.Sample(forward, facing);
        Assert.Equal(new[] { "holdfwd" }, hold.Names());
        var turned = hold.Sample(forward, -facing);
        Assert.Equal(new[] { "back", "holdback" }, turned.Names());
        Assert.Equal((1, -1, 4), (turned.B, turned.F, forward == Right ? turned.R : turned.L));
    }

    [Fact]
    public void OppositesNeutralizeOnBothAxesAndStartIsAnEdge()
    {
        var held = new SourceMotionCommands().Sample(Up | Down | Left | Right | Start, 1);
        Assert.Equal(new[] { "start" }, held.Names());
        Assert.Equal((1, -1, -1, -1, -1), (held.N, held.L, held.R, held.U, held.D));
        var next = held.Sample(Left | Right | Down | Start, 1);
        Assert.Equal(new[] { "down", "holddown" }, next.Names());
        Assert.Empty(next.Sample(0, 1).Names());
        Assert.False(next.Active("AI8"));
        Assert.False(next.Active("x"));
        Assert.False(next.Active("start"));
        Assert.False(next.Active("Down"));
    }

    [Theory]
    [InlineData(Right, 1, 10, "FF", true)]
    [InlineData(Left, -1, 11, "FF", false)]
    [InlineData(Right, -1, 10, "BB", true)]
    [InlineData(Left, 1, 11, "BB", false)]
    public void TapDeadlineIncludesTheTenthTick(int button, int facing, int delta, string name, bool match)
    {
        var clock = new SourceMotionCommands().Sample(button, facing);
        for (int i = 1; i < delta; i++) clock = clock.Sample(0, facing);
        var last = clock.Sample(button, facing);
        Assert.Equal(match, last.Active(name));
        Assert.False(last.Sample(button, facing).Active(name));
        if (match) Assert.False(last.Sample(0, facing).Sample(button, facing).Active(name));
    }

    [Theory]
    [InlineData(Down)]
    [InlineData(Up | Right)]
    [InlineData(Left)]
    [InlineData(Start)]
    public void StrictDoubleTapRejectsInterveningEdges(int interrupt)
    {
        var first = new SourceMotionCommands().Sample(Right, 1).Sample(0, 1);
        Assert.True(first.Sample(Right, 1).Active("FF"));
        Assert.False(first.Sample(interrupt, 1).Sample(0, 1).Sample(Right, 1).Active("FF"));
        Assert.False(first.Sample(Start | Right, 1).Active("FF"));
        var withStart = new SourceMotionCommands().Sample(Right | Start, 1).Sample(Start, 1);
        Assert.False(withStart.Sample(Right, 1).Active("FF")); // Start released.
        Assert.True(withStart.Sample(Right | Start, 1).Active("FF"));
    }

    [Theory]
    [InlineData(Down, 18, true)]
    [InlineData(Down, 19, false)]
    [InlineData(Down | Left, 18, false)]
    public void LongJumpRequiresPureDownButAllowsDiagonalUp(int first, int delta, bool match)
    {
        var clock = new SourceMotionCommands().Sample(first, 1);
        for (int i = 1; i < delta; i++) clock = clock.Sample(i == 4 ? Start : 0, 1);
        var jump = clock.Sample(Up | Right, 1);
        Assert.Equal(match, jump.Active("longjump"));
        Assert.True(jump.Active("holdup"));
        Assert.False(jump.Active("up"));
        Assert.False(jump.Sample(Up, 1).Active("longjump"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void EveryCutRoundTripsAndProducesTheSameSuffix(int facing)
    {
        int[] keys = [0, Right, Right, 0, Right, 0, Left, 0, Left, Down, 0, Up | Left, Up, 0, Start, Start, 0];
        var history = new List<SourceMotionCommands> { new() };
        foreach (int key in keys) history.Add(history[^1].Sample(key, facing));

        for (int cut = 0; cut <= keys.Length; cut++) {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(history[cut]);
            var restored = JsonSerializer.Deserialize<SourceMotionCommands>(bytes)!;
            Assert.Equal(bytes, JsonSerializer.SerializeToUtf8Bytes(restored));
            for (int i = cut; i < keys.Length; i++) {
                restored = restored.Sample(keys[i], facing);
                Assert.Equal(history[i + 1], restored);
                Assert.Equal(history[i + 1].Names(), restored.Names());
            }
        }
    }

    [Fact]
    public void OutOfDomainKeysAndFacingsAreRejected()
    {
        var clock = new SourceMotionCommands();
        foreach (int bit in Enumerable.Range(4, 10).Where(bit => bit != 10))
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Sample((1 << bit) | Right, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Sample(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Sample(1 << 14, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Sample(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Sample(0, 2));
    }
}
