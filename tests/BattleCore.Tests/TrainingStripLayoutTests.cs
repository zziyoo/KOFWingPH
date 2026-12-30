using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class TrainingStripLayoutTests
{
    [Theory]
    [InlineData(0, 96, 10)]
    [InlineData(1, 80, 12)]
    [InlineData(2, 60, 16)]
    public void BothSeatsUseTheSameRightAlignedLogicFrames(int scale, int columns, int pitch)
    {
        var layout = new TrainingStripLayout(scale);
        Assert.Equal(columns, layout.Columns);
        Assert.Equal(pitch, layout.Pitch);
        for (int age = 0; age < columns; age++)
        {
            int left = 1136 - (age + 1) * pitch;
            Assert.Equal(left, layout.CellX(age));
            Assert.Equal(age, layout.AgeAt(left, 26, 160));
            Assert.Equal(age, layout.AgeAt(left + pitch - 0.01f, 76, 160));
        }
        Assert.Equal(-1, layout.AgeAt(175.99f, 38, 160));
        Assert.Equal(-1, layout.AgeAt(1136, 38, 160));
        Assert.Equal(-1, layout.AgeAt(550, 25.99f, 160));
        Assert.Equal(-1, layout.AgeAt(550, 77, 160));
    }

    [Fact]
    public void MissingHistoryAndResetCannotShowOldSamples()
    {
        var layout = new TrainingStripLayout(1);
        Assert.Equal(-1, layout.AgeAt(1135, 35, 0));
        Assert.Equal(0, layout.AgeAt(1135, 35, 1));
        Assert.Equal(-1, layout.AgeAt(1123, 35, 1));
        Assert.Equal(1, layout.AgeAt(1123, 35, 2));
        Assert.Equal(-1, layout.AgeAt(1123, 35, 0));
    }
}
