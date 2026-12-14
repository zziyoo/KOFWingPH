using NewKOF.BattleCore.Presentation;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class E5R11CameraTests
{
    [Theory]
    [InlineData(120, 260)]
    [InlineData(-260, -120)]
    [InlineData(-222, 260)]
    [InlineData(-260, 222)]
    public void ReactionEnvelope_StaysVisibleWhenSpriteExtendsPastStage(double left, double right)
    {
        var view = PlayerCameraProjection.FitVisibleEnvelope(new(0, 436), left, right);
        Assert.True(left >= view.CenterX-view.Width/2+2-.00001);
        Assert.True(right <= view.CenterX+view.Width/2-2+.00001);
        Assert.True(view.Width >= 436);
    }

    [Theory]
    [InlineData(960, 540)]
    [InlineData(1280, 720)]
    [InlineData(1600, 900)]
    [InlineData(1920, 1080)]
    public void OppositeWalls_ProjectBothVisualMarginsToViewportEdges(int width, int height)
    {
        foreach (int bound in new[] { 190, 235, 285 })
        {
            var view = PlayerCameraProjection.Resolve(-bound, bound, -bound, bound);
            double zoom = height / (view.Width * 9 / 16);
            Assert.Equal(0, (-bound - 28 - view.CenterX) * zoom + width / 2.0, 7);
            Assert.Equal(width, (bound + 28 - view.CenterX) * zoom + width / 2.0, 7);
        }
    }
}
