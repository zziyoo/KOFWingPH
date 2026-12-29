using Godot;

namespace NewKOF.Game;

/// <summary>Last-resort, resource-free practice floor, anchored at the normal foot line.</summary>
internal sealed partial class StageFallback : Node2D
{
    public override void _Draw()
    {
        const float ground = StageRuntime.WorldGroundY;
        DrawRect(new Rect2(-4096, -4096, 8192, 8192), new Color("253248"));
        DrawRect(new Rect2(-4096, ground - 32, 8192, 4096), new Color("42566a"));
        for (int x = -4096; x <= 4096; x += 32)
            DrawLine(new Vector2(x, ground - 32), new Vector2(x, ground + 512), new Color("516b7d"));
        DrawLine(new Vector2(-4096, ground), new Vector2(4096, ground), new Color("a3bac7"));
    }
}
