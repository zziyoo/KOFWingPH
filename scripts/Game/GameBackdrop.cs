using Godot;

namespace NewKOF.Game;

/// <summary>Presentation-only backdrop: gradient, subtle grid, stage art and a standee.</summary>
public sealed partial class GameBackdrop : Control
{
    public Texture2D? Art { get; set; }
    public Texture2D? Standee { get; set; }
    public bool Dimmed { get; set; }
    public float ArtOpacity { get; set; } = 0.34f;
    public bool ShowGrid { get; set; } = true;
    public float Scroll { get; private set; }

    public GameBackdrop()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size = new Vector2(1280, 720);
    }

    public override void _Process(double delta)
    {
        Scroll += (float)delta * 8f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var top = new Color(0.035f, 0.04f, 0.075f);
        var bottom = new Color(0.008f, 0.009f, 0.018f);
        int bands = 24;
        for (int i = 0; i < bands; i++)
        {
            float t = i / (float)bands;
            DrawRect(new Rect2(0, i * 720f / bands, 1280, 720f / bands + 1),
                top.Lerp(bottom, t));
        }

        for (int x = -200; ShowGrid && x < 1500; x += 80)
            DrawLine(new Vector2(x + Scroll % 80, 0), new Vector2(x - 220 + Scroll % 80, 720),
                new Color(1f, 1f, 1f, 0.025f), 1f);
        for (int y = 80; ShowGrid && y < 720; y += 80)
            DrawLine(new Vector2(0, y), new Vector2(1280, y), new Color(1f, 1f, 1f, 0.022f), 1f);

        DrawRect(new Rect2(0, 0, 1280, 720), new Color(0.02f, 0.02f, 0.04f, Dimmed ? 0.55f : 0.15f));

        if (Art is not null)
        {
            var artSize = new Vector2(Art.GetWidth(), Art.GetHeight());
            float scale = MathF.Max(1280f / artSize.X, 720f / artSize.Y) * 1.08f;
            var drawSize = artSize * scale;
            var pos = new Vector2((1280 - drawSize.X) / 2f, (720 - drawSize.Y) / 2f);
            DrawTextureRect(Art, new Rect2(pos, drawSize), false,
                new Color(1, 1, 1, Dimmed ? ArtOpacity * 0.5f : ArtOpacity));
        }

        DrawRect(new Rect2(0, 0, 14, 720), GameUi.Accent);
        DrawRect(new Rect2(14, 0, 2, 720), new Color(1f, 1f, 1f, 0.18f));

        if (Standee is not null)
        {
            var size = new Vector2(Standee.GetWidth(), Standee.GetHeight());
            float scale = MathF.Min(2.1f, 520f / size.Y);
            var drawSize = size * scale;
            var pos = new Vector2(930, 720 - drawSize.Y - 10);
            DrawTextureRect(Standee, new Rect2(pos, drawSize), false,
                new Color(0.95f, 0.95f, 0.98f, Dimmed ? 0.30f : 0.90f));
        }
    }
}
