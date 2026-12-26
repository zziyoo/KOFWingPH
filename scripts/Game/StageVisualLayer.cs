using Godot;

namespace NewKOF.Game;

/// <summary>
/// Read-only projection of an imported stage. All drawing is presentation-only; stage
/// bounds for the simulation come from <see cref="StageRuntime.Definition"/>.
/// </summary>
public sealed partial class StageVisualLayer : Node2D
{
    private sealed class LayerNode
    {
        public required Node2D Root { get; init; }
        public required Sprite2D Sprite { get; init; }
        public required StageLayer Layer { get; init; }
        public required int[] FrameTicks { get; init; }
        public required Vector2 TileBase { get; init; }
    }

    private readonly List<LayerNode> _layers = new();
    private readonly Dictionary<string, Texture2D> _textures = new(StringComparer.Ordinal);
    private StageRuntime _stage = null!;
    private Vector2 _camera;
    private double _animationSeconds;
    private int _animationTick;
    private Stage3DView? _view3D;
    private bool MixedLayers => _stage.Scene3D is { LayerCanvas.X: > 0 };

    public bool HasMissingTexture { get; private set; }

    public void Initialize(StageRuntime stage)
    {
        long perfInit = PerfProbe.Begin();
        _stage = stage;
        _camera = new Vector2(StageRuntime.WorldCenterX, StageRuntime.WorldCenterY);
        _view3D = Stage3DView.TryCreate(this, stage);
        if (_view3D is null || MixedLayers)
        {
            foreach (StageLayer layer in stage.Layers)
                CreateLayer(layer);
            if (_view3D is null && stage.Has3DDeclaration &&
                !_layers.Any(layer => layer.Layer.LayerNo <= 0 && layer.Sprite.Texture is not null))
            {
                HasMissingTexture = true;
                // Always available, including an offline build with all map assets missing.
                AddChild(new StageFallback { Name = "StageFallback", ZIndex = -100 });
            }
        }
        SetCamera(_camera);
        Advance(0, paused: true);
        PerfProbe.End("stage-visual-build", perfInit, $"stage={stage.StageId} nodes={_layers.Count}");
    }

    private void CreateLayer(StageLayer layer)
    {
        Texture2D? texture = null;
        string? firstPath = layer.Type == "anim"
            ? layer.Frames.FirstOrDefault()?.SpritePath
            : layer.SpritePath;
        if (firstPath is not null)
        {
            texture = LoadTexture(firstPath);
            if (texture is null)
            {
                HasMissingTexture = true;
                GD.PushWarning($"[StageVisual] missing texture {firstPath}");
                return;
            }
        }

        // SFF foreground can overlap the model, never the contact patches or fighters.
        // IKEMEN draws the model before BGs in the same layer (normally 0).
        int z = _stage.Has3DDeclaration
            ? layer.LayerNo switch { < 0 => -105, 0 => -97, _ => -95 }
            : (layer.LayerNo > 0 ? 10 : -10);
        var root = new Node2D { Name = $"bg-{layer.Name}", ZIndex = z };
        AddChild(root);
        int tilesX = layer.TileX > 0 ? 9 : 1;
        int tilesY = layer.TileY > 0 ? 3 : 1;
        var spriteScale = MixedLayers ? layer.SourceScale : Vector2.One * _stage.WorldScale;
        float tileWidth = texture is null ? 320f : texture.GetWidth() * spriteScale.X;
        float tileHeight = texture is null ? 180f : texture.GetHeight() * spriteScale.Y;
        int[] ticks = BuildTicks(layer);
        for (int y = 0; y < tilesY; y++)
        {
            for (int x = 0; x < tilesX; x++)
            {
                var basePosition = new Vector2(
                    (x - tilesX / 2) * (tileWidth + layer.SpacingX * _stage.WorldScale),
                    (y - tilesY / 2) * (tileHeight + layer.SpacingY * _stage.WorldScale));
                var sprite = new Sprite2D
                {
                    Centered = false,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                    Texture = texture,
                    Scale = spriteScale,
                    Position = basePosition,
                    FlipH = layer.Type == "anim" && layer.Frames.Count > 0 && layer.Frames[0].FlipH,
                };
                ApplyMaterial(sprite, layer);
                root.AddChild(sprite);
                _layers.Add(new LayerNode
                {
                    Root = root,
                    Sprite = sprite,
                    Layer = layer,
                    FrameTicks = ticks,
                    TileBase = basePosition,
                });
            }
        }
    }

    private Texture2D? LoadTexture(string path)
    {
        if (_textures.TryGetValue(path, out var texture))
            return texture;
        if (!ResourceLoader.Exists(path, "Texture2D"))
            return null;
        long perfLoad = PerfProbe.Begin();
        texture = ResourceLoader.Load<Texture2D>(path);
        PerfProbe.End("stage-texture-load", perfLoad, $"path={path}");
        if (texture is not null)
            _textures[path] = texture;
        return texture;
    }

    private static int[] BuildTicks(StageLayer layer)
    {
        if (layer.Type != "anim" || layer.Frames.Count == 0)
            return Array.Empty<int>();
        return layer.Frames
            .Select(f => f.Time <= 0 ? 60 : Math.Max(1, f.Time))
            .ToArray();
    }

    private static void ApplyMaterial(Sprite2D sprite, StageLayer layer)
    {
        switch (layer.Trans)
        {
            case "add":
            case "add1":
            case "addalpha":
                sprite.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
                if (layer.Trans == "add1")
                    sprite.Modulate = new Color(1, 1, 1, 0.5f);
                else if (layer.Trans == "addalpha")
                    sprite.Modulate = new Color(1, 1, 1, layer.AlphaSource);
                break;
            case "sub":
                sprite.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Sub };
                break;
        }
    }

    internal void HoldFrame(bool hold) => _view3D?.HoldFrame(hold);

    public void Advance(double delta, bool paused)
    {
        if (!paused)
        {
            _animationSeconds += delta;
            _animationTick = (int)(_animationSeconds * 60.0);
        }
        if (!paused || _animationSeconds == 0)
            _view3D?.SampleMotion(_animationSeconds);
        foreach (LayerNode node in _layers)
        {
            if (node.Layer.Type != "anim" || node.Layer.Frames.Count == 0)
                continue;
            int frameIndex = ResolveFrame(node.FrameTicks);
            StageFrame frame = node.Layer.Frames[frameIndex];
            Texture2D? texture = LoadTexture(frame.SpritePath);
            if (texture is not null)
                node.Sprite.Texture = texture;
            float frameScale = MixedLayers ? 1f : _stage.WorldScale;
            node.Sprite.Position = node.TileBase + new Vector2(frame.X * frameScale, frame.Y * frameScale);
        }
    }

    private int ResolveFrame(int[] ticks)
    {
        int total = ticks.Sum();
        if (total <= 0)
            return 0;
        int tick = _animationTick % total;
        for (int i = 0; i < ticks.Length; i++)
        {
            if (tick < ticks[i])
                return i;
            tick -= ticks[i];
        }
        return ticks.Length - 1;
    }

    public void SetContact(int seat, double x, double height) =>
        _view3D?.SetContact(seat, (float)x, (float)height);

    public void SetCamera(Vector2 camera, double outputPixelsPerWorld = 0, float zoom = 4f)
    {
        _camera = camera;
        if (_view3D is not null)
        {
            _view3D.Sync(camera, GetViewportRect().Size / zoom,
                outputPixelsPerWorld > 0 ? (float)outputPixelsPerWorld / zoom : 1f);
            if (!MixedLayers) return;
        }
        foreach (LayerNode node in _layers)
        {
            StageLayer layer = node.Layer;
            float travel = _camera.X - StageRuntime.WorldCenterX;
            if (MixedLayers && _stage.Scene3D is { } set)
            {
                // H2 scrolls the camera on a fixed 16:9 canvas, with feet at 90% height.
                // Anchor source artwork to the same world line, preserving its own delta.
                float units = set.LayerWorldScale;
                float referenceY = StageRuntime.WorldGroundY -
                    (float)PlayerCameraMotion.ArenaAboveGround(set.LayerCanvas.X * units * 9 / 16);
                node.Root.Scale = Vector2.One * units;
                node.Root.Position = new Vector2(
                    StageRuntime.WorldCenterX + (layer.StartX - .5f * set.LayerCanvas.X) * units +
                        travel * (1f - layer.DeltaX),
                    StageRuntime.WorldGroundY + (layer.StartY - set.LayerGround) * units +
                        (_camera.Y - referenceY) * (1f - layer.DeltaY));
                continue;
            }
            float x = layer.StartX * _stage.WorldScale + travel * (1f - layer.DeltaX)
                      + (float)PlayerCameraMotion.StageRasterOffsetX(travel, layer.DeltaX, outputPixelsPerWorld);
            float y = layer.StartY * _stage.WorldScale + _stage.GroundShift +
                      (_camera.Y - StageRuntime.WorldCenterY) * (1f - layer.DeltaY);
            node.Root.Position = new Vector2(x, y);
        }
    }
}
