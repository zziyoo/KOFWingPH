using NewKOF.BattleCore.Combat;

namespace NewKOF;

internal static class SuperSparkCatalog
{
    public const int ImageCount = 18;
    public const int Duration = 28;
    public const int Columns = 6;
    public const int CellWidth = 288;
    public const int CellHeight = 144;
    /// <summary>Shared display scale for super flash and legacy sdm_flash effect sprites (was 0.85).</summary>
    public const float FlashScale = 1.2f;

    public static SuperTier ForMove(MoveDefinition? move, bool playerPresentation) =>
        playerPresentation ? move?.SuperTier ?? SuperTier.None : SuperTier.None;

    public static string AtlasPath(SuperTier tier) =>
        "res://data/effects/kofxi-super-sparks/" + (tier switch
        {
            SuperTier.Normal => "blue-violet.png",
            SuperTier.Max => "red.png",
            SuperTier.Potential => "gold.png",
            _ => throw new ArgumentOutOfRangeException(nameof(tier))
        });

    public static int ImageAt(int age) =>
        age < 0 || age >= Duration ? -1 : age < 20 ? age / 2 : age - 10;
}

