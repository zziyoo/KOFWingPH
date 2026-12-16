
using Godot;
using NewKOF.BattleCore.Combat;

namespace NewKOF;

internal sealed class KofXiSuperSparks
{
    private readonly Dictionary<SuperTier, Texture2D?> _atlases = new();
    private readonly List<(Sprite2D Sprite, int Age)> _active = new();

    public void Preload()
    {
        long perfPreload = PerfProbe.Begin();
        _ = Atlas(SuperTier.Normal);
        _ = Atlas(SuperTier.Max);
        PerfProbe.End("super-spark-preload", perfPreload, $"normal={Has(SuperTier.Normal)} max={Has(SuperTier.Max)}");
    }

    private Texture2D? Atlas(SuperTier tier)
    {
        if (_atlases.TryGetValue(tier, out var atlas))
            return atlas;
        string path = SuperSparkCatalog.AtlasPath(tier);
        atlas = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        _atlases.Add(tier, atlas);
        return atlas;
    }

    public bool Has(SuperTier tier) => tier != SuperTier.None && Atlas(tier) is not null;

    public bool Start(Node2D parent, SuperTier tier, Vector2 position)
    {
        if (!Has(tier))
            return false;
        var sprite = new Sprite2D
        {
            Texture = Atlas(tier),
            Position = position,
            Scale = new Vector2(SuperSparkCatalog.FlashScale, SuperSparkCatalog.FlashScale),
            RegionEnabled = true,
            RegionFilterClipEnabled = true,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            // Battle backgrounds use -10, fighters use 0. The imported stage
            // foregrounds and authored move effects keep their existing depths.
            ZIndex = -1,
            ZAsRelative = false,
        };
        SetFrame(sprite, 0);
        parent.AddChild(sprite);
        if (SpriteAuditCost.Enabled())
            SpriteAuditCost.Print($"[SuperSparkLayers] tier={tier} z={sprite.ZIndex} relative={sprite.ZAsRelative}");
        _active.Add((sprite, 0));
        return true;
    }

    public void Advance()
    {
        for (int i = _active.Count - 1; i >= 0; i--)
        {
            var (sprite, age) = _active[i];
            int frame = SuperSparkCatalog.ImageAt(age + 1);
            if (frame < 0)
            {
                sprite.QueueFree();
                _active.RemoveAt(i);
                continue;
            }
            SetFrame(sprite, frame);
            _active[i] = (sprite, age + 1);
        }
    }

    private static void SetFrame(Sprite2D sprite, int frame)
    {
        const int w = SuperSparkCatalog.CellWidth, h = SuperSparkCatalog.CellHeight;
        const int cols = SuperSparkCatalog.Columns;
        sprite.RegionRect = new Rect2(frame % cols * w, frame / cols * h, w, h);
    }

    public void Clear()
    {
        foreach (var (sprite, _) in _active)
            sprite.QueueFree();
        _active.Clear();
    }

    public int Count => _active.Count;
}

