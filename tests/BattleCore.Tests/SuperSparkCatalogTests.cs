using NewKOF;
using NewKOF.BattleCore.Combat;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SuperSparkCatalogTests
{
    [Theory]
    [InlineData(SuperTier.Normal, "blue-violet.png")]
    [InlineData(SuperTier.Max, "red.png")]
    [InlineData(SuperTier.Potential, "gold.png")]
    public void SameArbitraryMoveNameUsesTheAuthoredTier(SuperTier authoredTier, string atlasName)
    {
        var move = new MoveDefinition("SignalKite", "anyInput", 1, 1, 1, superTier: authoredTier);
        var activeTier = SuperSparkCatalog.ForMove(move, playerPresentation: true);

        Assert.Equal(authoredTier, activeTier);
        Assert.EndsWith("/" + atlasName, SuperSparkCatalog.AtlasPath(activeTier));
    }

    [Theory]
    [InlineData("TerryPowerGeyserWeak3000")]
    [InlineData("TerryMaxPowerGeyser3050Strong")]
    [InlineData("ArbitraryFollowUp")]
    [InlineData("PotentialFlashInNameOnly")]
    public void MoveNamesNeverOptInWithoutAuthoredMetadata(string moveId)
    {
        var move = new MoveDefinition(moveId, "testButton", 1, 1, 1);
        Assert.Equal(SuperTier.None, SuperSparkCatalog.ForMove(move, playerPresentation: true));
    }

    [Fact]
    public void LegacyPresentationAndMissingMoveDoNotStartTheNewFlash()
    {
        var move = new MoveDefinition("KiteArc", "arcButton", 1, 1, 1, superTier: SuperTier.Potential);

        Assert.Equal(SuperTier.None, SuperSparkCatalog.ForMove(move, playerPresentation: false));
        Assert.Equal(SuperTier.None, SuperSparkCatalog.ForMove(null, playerPresentation: true));
    }

    [Fact]
    public void EveryAuthoredImagePlaysInOrderOver28LogicTicks()
    {
        var indices = Enumerable.Range(0, SuperSparkCatalog.Duration)
            .Select(SuperSparkCatalog.ImageAt).ToArray();
        Assert.Equal(Enumerable.Range(0, 18), indices.Distinct());
        Assert.Equal(28, indices.Length);
        Assert.Equal(-1, SuperSparkCatalog.ImageAt(-1));
        Assert.Equal(-1, SuperSparkCatalog.ImageAt(28));
    }
}
