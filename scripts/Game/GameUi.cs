using Godot;

namespace NewKOF.Game;

public static class GameUi
{
    public static readonly Color Ink = Color.FromHtml("#0B0D14");
    public static readonly Color Panel = new(0.06f, 0.07f, 0.11f, 0.92f);
    public static readonly Color PanelSoft = new(0.09f, 0.10f, 0.16f, 0.82f);
    public static readonly Color Accent = Color.FromHtml("#E23B3B");
    public static readonly Color Gold = Color.FromHtml("#F4C542");
    public static readonly Color Cyan = Color.FromHtml("#6FE3FF");
    public static readonly Color Text = Color.FromHtml("#F1F3FA");
    public static readonly Color Muted = Color.FromHtml("#9AA3B8");

    public static StyleBoxFlat PanelStyle(Color? fill = null, Color? border = null,
        int radius = 10, int borderWidth = 2, int margin = 22)
    {
        var style = new StyleBoxFlat
        {
            BgColor = fill ?? Panel,
            BorderColor = border ?? new Color(1, 1, 1, 0.16f),
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = margin,
            ContentMarginTop = margin,
            ContentMarginRight = margin,
            ContentMarginBottom = margin,
        };
        return style;
    }

    public static Label Label(string text, int size, Font font, Color? color = null,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Text);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.7f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        return label;
    }

    public static TextureRect Image(string path, Rect2 rect, bool flipH = false)
    {
        var image = new TextureRect
        {
            Position = rect.Position,
            Size = rect.Size,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            FlipH = flipH,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        if (!string.IsNullOrEmpty(path) && ResourceLoader.Exists(path, "Texture2D"))
            image.Texture = ResourceLoader.Load<Texture2D>(path);
        return image;
    }

    public static Control Group(string name, Vector2 position, Vector2 size)
    {
        return new Control
        {
            Name = name,
            Position = position,
            Size = size,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }
}
