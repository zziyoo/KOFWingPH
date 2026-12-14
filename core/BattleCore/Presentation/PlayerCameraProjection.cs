namespace NewKOF.BattleCore.Presentation;

/// <summary>Player presentation only; never writes stage bounds or fighter positions.</summary>
public static class PlayerCameraProjection
{
    public readonly record struct View(double CenterX, double Width);

    public static View FitVisibleEnvelope(View view, double left, double right, double margin = 2)
    {
        double width = Math.Max(view.Width, right-left+margin*2);
        double center = Math.Clamp(view.CenterX, right+margin-width/2, left-margin+width/2);
        return new View(center, width);
    }

    public static View Resolve(double minX, double maxX, double p1X, double p2X,
        double bodyMargin = 28, double preferredWidth = 290.0 * 16 / 9, double highestY = 0)
    {
        double left = minX - bodyMargin, right = maxX + bodyMargin;
        double width = Math.Min(right - left,
            Math.Max(preferredWidth, Math.Abs(p2X - p1X) + bodyMargin * 2));
        if (highestY > 0)
            width = Math.Max(width, (highestY + 170) * 16 / 9);
        double center = width >= right-left ? (left+right)/2
            : Math.Clamp((p1X + p2X) / 2, left + width / 2, right - width / 2);
        return new View(center, width);
    }
}
