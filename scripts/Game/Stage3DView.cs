using Godot;

namespace NewKOF.Game;

/// <summary>
/// An isolated visual set, projected behind the existing canvas. No fighter or simulation
/// objects are ever moved into this world. All set dressing shares one depth buffer.
/// </summary>
internal sealed class Stage3DView
{
    private readonly Stage3DSettings _settings;
    private readonly SubViewport _viewport;
    private readonly Camera3D _camera;
    private readonly Sprite2D _screen;
    private readonly bool _low;
    private readonly Sprite2D[] _shadows = new Sprite2D[2];
    private Vector2 _viewSize;
    private Stage3DMotion? _motion;

    public void SampleMotion(double seconds) => _motion?.Sample(seconds);

    private Stage3DView(Stage3DSettings settings, SubViewport viewport, Camera3D camera, bool low)
    {
        _settings = settings;
        _viewport = viewport;
        _camera = camera;
        _low = low;
        _screen = new Sprite2D
        {
            Name = "StageComposite",
            Texture = _viewport.GetTexture(),
            ZIndex = -100,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
        };
    }

    public static Stage3DView? TryCreate(Node2D parent, StageRuntime stage)
    {
        if (stage.Scene3D is not { } settings)
            return null;

        bool low = GameSettings.Current.LowStageQuality || OS.GetCmdlineUserArgs().Contains("--stage3d-low");
        var viewport = new SubViewport
        {
            Name = "StageViewport",
            OwnWorld3D = true,
            GuiDisableInput = true,
            TransparentBg = settings.LayerCanvas != Vector2.Zero && stage.Layers.Any(layer => layer.LayerNo < 0),
            HandleInputLocally = false,
            MeshLodThreshold = low ? 3f : 1f,
            Msaa3D = low ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa4X,
            AnisotropicFilteringLevel = low ? Viewport.AnisotropicFiltering.Anisotropy2X :
                Viewport.AnisotropicFiltering.Anisotropy8X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible,
        };
        try
        {
            var environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = settings.Sky,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightSkyContribution = 0,
                AmbientLightColor = settings.Ambient,
                AmbientLightEnergy = settings.AmbientEnergy,
            };
            var camera = new Camera3D
            {
                Name = "StageCamera",
                Current = true,
                KeepAspect = Camera3D.KeepAspectEnum.Height,
                Environment = environment,
                RotationDegrees = new Vector3(-settings.PitchDegrees, 0, 0),
            };
            viewport.AddChild(camera);
            if (settings.SunEnergy > 0)
                viewport.AddChild(new DirectionalLight3D
                {
                    RotationDegrees = new Vector3(settings.SunPitch, settings.SunYaw, 0),
                    LightColor = settings.Sun,
                    LightEnergy = settings.SunEnergy,
                    ShadowEnabled = false,
                });
            var motion = settings.LoopClips > 0 ? new Stage3DMotion() : null;
            var model = LoadSet(settings.Scene, settings.VertexColors, low, motion, settings.LoopClips);
            model.Transform = new Transform3D(Basis.FromScale(settings.ModelScale), settings.ModelOffset)
                * model.Transform;
            viewport.AddChild(model);
            foreach (string? path in new[] { settings.Background, settings.Foreground })
            {
                if (path is null)
                    continue;
                try { viewport.AddChild(LoadSet(path, settings.VertexColors, low)); }
                catch (InvalidOperationException ex)
                {
                    GD.PushWarning($"[Stage3D] {stage.StageId} skipping optional decor: {ex.Message}");
                }
            }
            parent.AddChild(viewport);
            var view = new Stage3DView(settings, viewport, camera, low) { _motion = motion };
            parent.AddChild(view._screen);
            view.AddShadows(parent);
            GD.Print($"[Stage3D] id={stage.StageId} scene={settings.Scene} low={low}");
            return view;
        }
        catch (Exception ex)
        {
            viewport.Free();
            GD.PushWarning($"[Stage3D] {stage.StageId} using 2D fallback: {ex.Message}");
            return null;
        }
    }

    // A soft contact patch lies on the stage, independent of the fighter sprite.
    private void AddShadows(Node2D parent)
    {
        if (_settings.ContactOpacity == 0) return;
        var texture = new GradientTexture2D
        {
            Gradient = new Gradient { Colors = [Colors.Black, new Color(0, 0, 0, 0)] },
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = Vector2.One * .5f,
            FillTo = new Vector2(1, .5f),
            Width = 128, Height = 32,
        };
        for (int i = 0; i < _shadows.Length; i++)
        {
            _shadows[i] = new Sprite2D
            {
                Name = $"StageContact{i}", Texture = texture, ZIndex = -90,
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                Scale = new Vector2(.72f, .36f),
            };
            parent.AddChild(_shadows[i]);
        }
    }

    // TIME in the H2 water shader would otherwise keep changing the last
    // confirmed pose. Only hold explicit player pauses, never the intro.
    public void HoldFrame(bool hold)
    {
        var mode = hold ? SubViewport.UpdateMode.Disabled : SubViewport.UpdateMode.WhenVisible;
        if (_viewport.RenderTargetUpdateMode != mode) _viewport.RenderTargetUpdateMode = mode;
    }

    public void SetContact(int seat, float x, float height)
    {
        if (_settings.ContactOpacity == 0) return;
        var shadow = _shadows[seat];
        shadow.Position = new Vector2(StageRuntime.WorldCenterX + x, StageRuntime.WorldGroundY);
        float opacity = _settings.ContactOpacity / (1 + MathF.Max(0, height) * .025f);
        shadow.Modulate = new Color(1, 1, 1, opacity);
    }

    private static Node3D LoadSet(string path, bool vertexColors, bool low,
        Stage3DMotion? motion = null, int clips = 0)
    {
        if (!ResourceLoader.Exists(path, "PackedScene") ||
            ResourceWarmup.TakeScene(path) is not { } packed || !packed.CanInstantiate())
            throw new InvalidOperationException($"missing or unimported scene {path}");
        var root = packed.Instantiate();
        if (root is null)
            throw new InvalidOperationException($"cannot instantiate {path}");
        try
        {
            if (root is not Node3D set)
                throw new InvalidOperationException("expected a Node3D scene root");
            motion?.Bind(set, clips);
            var lighting = vertexColors ? StageBakedLighting.ForScene(path, low) : null;
            if (!ValidateSet(set, vertexColors, low, lighting))
                throw new InvalidOperationException("expected a Node3D with visible mesh geometry");
            return set;
        }
        catch (InvalidOperationException ex)
        {
            root.Free();
            throw new InvalidOperationException($"{path}: {ex.Message}", ex);
        }
    }

    // Check the entire tree before entering it. In particular, never register imported
    // collision objects, physics bodies, scripted nodes, secondary cameras or UI.
    private static bool ValidateSet(Node node, bool vertexColors, bool low, StageBakedLighting? lighting)
    {
        if (node.GetScript().VariantType != Variant.Type.Nil ||
            node.GetClass() is not ("Node3D" or "MeshInstance3D" or "MultiMeshInstance3D" or "Marker3D"))
            throw new InvalidOperationException($"unexpected {node.GetClass()} or script at {node.Name}");
        bool geometry = node switch
        {
            MeshInstance3D { Mesh: { } single } => single.GetSurfaceCount() > 0,
            MultiMeshInstance3D { Multimesh: { InstanceCount: > 0, VisibleInstanceCount: not 0,
                Mesh: { } shared } } => shared.GetSurfaceCount() > 0,
            _ => false,
        };
        // Godot 4.7.2 may import COLOR_0 but leave its material flag off on surface 0.
        // Only override the affected instance. Never modify the shared imported material.
        if (node is MeshInstance3D { Mesh: ArrayMesh mesh } instance)
        {
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                if (instance.GetActiveMaterial(i) is not BaseMaterial3D source) continue;
                bool hasColor = vertexColors &&
                    (mesh.SurfaceGetFormat(i) & Mesh.ArrayFormat.FormatColor) != 0;
                if (hasColor && lighting?.CreateMaterial(source) is { } corrected)
                {
                    instance.SetSurfaceOverrideMaterial(i, corrected);
                    continue;
                }
                bool bake = hasColor && !source.VertexColorUseAsAlbedo;
                // Retain deliberately nearest-filtered materials. At grazing angles
                // the floor otherwise collapses to a very small, blurred mip level.
                bool filter = !low && source.AlbedoTexture != null &&
                    source.TextureFilter == BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps;
                bool coverage = !low && source.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor &&
                    source.AlphaAntialiasingMode == BaseMaterial3D.AlphaAntiAliasing.Off;
                if (!bake && !filter && !coverage) continue;
                var copy = (BaseMaterial3D)source.Duplicate();
                if (bake) copy.VertexColorUseAsAlbedo = true;
                if (filter) copy.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
                if (coverage)
                {
                    copy.AlphaAntialiasingMode = BaseMaterial3D.AlphaAntiAliasing.AlphaToCoverage;
                    copy.AlphaAntialiasingEdge = copy.AlphaScissorThreshold * .7f;
                }
                instance.SetSurfaceOverrideMaterial(i, copy);
            }
        }
        foreach (Node child in node.GetChildren())
            geometry |= ValidateSet(child, vertexColors, low, lighting);
        return geometry && node is Node3D { Visible: true };
    }

    public void Sync(Vector2 center, Vector2 viewSize, float outputScale)
    {
        // The sprite tracks the same unrounded camera sample as the actors. Scale the
        // background target only, leaving the fighter canvas at native output resolution.
        // Keep an exact aspect even in an odd-sized window. Integer rounding of
        // each axis separately would change the horizontal projection at low quality.
        Vector2I canvas = (Vector2I)_screen.GetViewportRect().Size.Round();
        int a = canvas.X, b = canvas.Y;
        while (b > 0) (a, b) = (b, a % b);
        Vector2I pixels = canvas / Math.Max(1, a) *
            Math.Max(1, Mathf.RoundToInt(a * outputScale * (_low ? .625f : 1f)));
        if (pixels != _viewport.Size || viewSize != _viewSize)
        {
            _viewSize = viewSize;
            _viewport.Size = pixels;
            _screen.Scale = viewSize / pixels;
            float height = viewSize.Y / _settings.UnitsPerMeter;
            if (_settings.Orthographic)
                _camera.SetOrthogonal(height, .05f, _settings.Far);
            else
                _camera.SetPerspective(Mathf.RadToDeg(2 * Mathf.Atan(height / (2 * _settings.Distance))),
                    .05f, _settings.Far);
        }

        _screen.Position = center;
        // Rotate around the combat line, never around the camera's own origin.
        // Every (x,0,0) has camera-space depth D, even under pitch and zoom.
        float x = (center.X - StageRuntime.WorldCenterX) / _settings.UnitsPerMeter;
        float above = (StageRuntime.WorldGroundY - center.Y) / _settings.UnitsPerMeter;
        _camera.Position = Vector3.Right * x + _camera.Basis.Y * above + _camera.Basis.Z * _settings.Distance;
    }
}
