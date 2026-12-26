using System.Text.Json.Nodes;
using Godot;
using NewKOF.Game;

public partial class StageContracts : Node2D
{
    private const string Fixture = "res://tests/Stage3D/plane.gltf";

    public override void _Ready()
    {
        try
        {
            Run();
            GD.Print("[StageContracts] PASS");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr("[StageContracts] " + ex);
            GetTree().Quit(1);
        }
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private void Run()
    {
        var catalog = StageCatalog.Load();
        var baseline = catalog.Single(s => s.StageId == "wing-twin-dragon-tower");
        Check(!baseline.Has3DDeclaration && baseline.Layers.Count != 0, "Legacy route");
        foreach (var id in new[] { "stage3d-alley", "stage3d-forest" })
        {
            var map = catalog.Single(s => s.StageId == id);
            var a = map.Definition;
            var b = baseline.Definition;
            Check(map.Scene3D != null && map.Category == "competitive" && map.AvailableInTraining &&
                map.ThumbnailPath != "res://icon.svg" && ResourceLoader.Exists(map.ThumbnailPath) &&
                ResourceLoader.Exists(map.Scene3D.Scene, "PackedScene"), $"Resources or menus: {id}");
            Check(a.MinX == b.MinX && a.MaxX == b.MaxX && a.GroundY.RawValue == 0 &&
                a.MaximumFighterSeparation == b.MaximumFighterSeparation &&
                a.MinimumFighterSeparation == b.MinimumFighterSeparation &&
                map.StartHalfDistance == baseline.StartHalfDistance, $"Arena: {id}");
            var layer = new StageVisualLayer();
            AddChild(layer);
            layer.Initialize(map);
            var view = layer.GetNode<SubViewport>("StageViewport");
            Check(view.GetCamera3D() != null && map.Scene3D!.UnitsPerMeter == 50 &&
                map.Scene3D.Distance == 10 && !map.Scene3D.Orthographic &&
                map.Scene3D.PitchDegrees == (id == "stage3d-alley" ? 0 : 5), $"Presentation: {id}");
            CheckBakedMaterials(view, layer, id);
            if (id == "stage3d-alley")
            {
                var water = view.GetNode<MeshInstance3D>("AsphaltHighlights");
                Check(water.Mesh is PlaneMesh && water.GetActiveMaterial(0) is ShaderMaterial material &&
                    material.GetShaderParameter("road_mask").AsGodotObject() is Texture2D mask &&
                    mask.GetSize() == new Vector2(1024, 512), "Missing asphalt mask");
            }
            layer.Free();
        }

        foreach (var (path, units, valid) in new[]
        {
            (Fixture, 40, true),
            ("res://tests/Stage3D/absent.glb", 50, false),
            ("res://tests/Stage3D/body.tscn", 50, false),
            ("res://tests/Stage3D/empty.tscn", 50, false),
            ("https://example.invalid/map.glb", 50, false),
            (Fixture, 0, false),
        })
        {
            string template = Godot.FileAccess.GetFileAsString("res://data/stages/stage3d-forest.json");
            var doc = JsonNode.Parse(template)!;
            var visual = doc["stage3d"]!;
            visual["scene"] = path;
            visual["projection"] = "orthographic";
            visual["unitsPerMeter"] = units;
            visual["background"] = Fixture;
            visual["foreground"] = Fixture;
            visual["sunEnergy"] = 1.5;
            doc["thumbnail"] = "";
            var stage = LoadContract(doc);
            Check(stage.ThumbnailPath == "res://icon.svg", "Missing thumbnail");
            var layer = new StageVisualLayer();
            AddChild(layer);
            layer.Initialize(stage);
            var view = layer.GetNodeOrNull<SubViewport>("StageViewport");
            if (valid)
            {
                Check(view != null && view.OwnWorld3D && view.GetChildCount() == 5, "Isolated world, sun and three sets");
                Vector2 center = new(190, 52);
                layer.SetCamera(center, 2.5f, 2.5f);
                Check(view!.Size == new Vector2I(1280, 720), "Zoom cannot resize the native target");
                var camera = view.GetCamera3D();
                Check(camera.Projection == Camera3D.ProjectionType.Orthogonal, "Orthographic camera");
                var actual = camera.UnprojectPosition(new Vector3(1, 0, 0));
                var expected = (Vector2)view.Size / 2 + new Vector2(160 + units - center.X, 155 - center.Y) * 2.5f;
                Check(actual.DistanceTo(expected) < .1f, $"Orthographic feet {actual} vs {expected}");
            }
            else
                Check(view == null && layer.HasNode("StageFallback") && layer.HasMissingTexture, path);
            layer.Free();
        }
        CheckMixedLayers();
    }

    private static void CheckBakedMaterials(SubViewport view, StageVisualLayer layer, string id)
    {
        bool compatibility = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        Check(layer.GetNode<Sprite2D>("StageComposite").Material == null, "Unexpected viewport filter");
        int count = 0, masks = 0, blends = 0;
        foreach (var instance in view.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not ArrayMesh mesh) continue;
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                count++;
                var source = (BaseMaterial3D)mesh.SurfaceGetMaterial(i);
                var active = instance.GetActiveMaterial(i);
                Check(source.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded, "Expected a baked set");
                if (!compatibility)
                    Check(active is BaseMaterial3D { VertexColorUseAsAlbedo: true }, "Native linear material");
                else
                {
                    Check(active is ShaderMaterial, $"Missing Compatibility bake on {source.ResourceName}");
                    var shader = (ShaderMaterial)active;
                    Check(shader.GetShaderParameter("albedo_map").AsGodotObject() == source.AlbedoTexture,
                        "Albedo replaced");
                    if (source.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor)
                    {
                        masks++;
                        Check(Mathf.IsEqualApprox(shader.GetShaderParameter("cutoff").AsSingle(), .46f),
                            "Changed leaf cutoff");
                    }
                    else if (source.Transparency != BaseMaterial3D.TransparencyEnum.Disabled)
                        blends++;
                }
            }
        }
        Check(count == (id == "stage3d-alley" ? 30 : 10), "Unexpected surface count");
        if (compatibility)
            Check(id == "stage3d-alley" ? blends == 2 && masks == 0 : blends == 0 && masks == 3,
                $"Unexpected alpha modes on {id}");
    }

    private static StageRuntime LoadContract(JsonNode doc)
    {
        const string temp = "user://stage3d-contract.json";
        using (var file = Godot.FileAccess.Open(temp, Godot.FileAccess.ModeFlags.Write))
            file.StoreString(doc.ToJsonString());
        return StageRuntime.Load(temp);
    }

    private void CheckMixedLayers()
    {
        // Exercise the existing SFF layer format with an imported sprite and a real GLB.
        var doc = JsonNode.Parse(Godot.FileAccess.GetFileAsString("res://data/stages/stage3d-forest.json"))!;
        var visual = doc["stage3d"]!;
        visual["layerCanvas"] = new JsonArray(640, 360, 310);
        visual["layerWorldScale"] = .5;
        var tower = JsonNode.Parse(Godot.FileAccess.GetFileAsString("res://data/stages/wing-twin-dragon-tower.json"))!;
        var back = tower["layers"]![0]!.DeepClone();
        back["name"] = "sky";
        back["layer"] = -1;
        back["start"] = new JsonArray(300, 290);
        back["delta"] = new JsonArray(.25, .5);
        back["sourceScale"] = new JsonArray(.75, 1.25);
        var front = back.DeepClone();
        front["name"] = "trim";
        front["layer"] = 1;
        front["start"] = new JsonArray(320, 310);
        front["delta"] = new JsonArray(1, 1);
        var overlay = back.DeepClone();
        overlay["name"] = "overlay";
        overlay["layer"] = 0;
        doc["layers"] = new JsonArray(back, overlay, front);

        foreach (var mode in new[] { "mixed", "missing-animation", "invalid-scale" })
        {
            // The forest is static. Requiring a clip exercises post-parse failure.
            visual["loopClips"] = mode == "missing-animation" ? 1 : 0;
            if (mode == "invalid-scale") visual["modelScale"] = new JsonArray(1, 0, 1);
            var stage = LoadContract(doc);
            Check(stage.Has3DDeclaration && (stage.Scene3D == null) == (mode == "invalid-scale"), mode);
            var layer = new StageVisualLayer();
            AddChild(layer);
            try
            {
                layer.Initialize(stage);
                var sky = layer.GetNode<Node2D>("bg-sky");
                var middle = layer.GetNode<Node2D>("bg-overlay");
                var trim = layer.GetNode<Node2D>("bg-trim");
                var sprite = sky.GetChild<Sprite2D>(0);
                Check(!layer.HasMissingTexture && sprite.Texture != null && trim.GetChild<Sprite2D>(0).Texture != null &&
                    sky.ZIndex == -105 && middle.ZIndex == -97 && trim.ZIndex == -95,
                    $"Unsafe or missing SFF layers: {mode}");
                if (mode != "mixed")
                {
                    Check(!layer.HasNode("StageViewport") && !layer.HasNode("StageComposite") &&
                        !layer.HasNode("StageFallback"), $"Expected retained 2D artwork: {mode}");
                    continue;
                }

                var view = layer.GetNode<SubViewport>("StageViewport");
                var screen = layer.GetNode<Sprite2D>("StageComposite");
                var contact = layer.GetNode<Sprite2D>("StageContact0");
                Check(view.TransparentBg && sky.ZIndex < screen.ZIndex && screen.ZIndex < middle.ZIndex &&
                    middle.ZIndex < trim.ZIndex &&
                    trim.ZIndex < contact.ZIndex && contact.ZIndex < 0, "Mixed layers must stay behind fighters");
                Check(sprite.GlobalScale.IsEqualApprox(new Vector2(.375f, .625f)), "SFF source and canvas scale");

                // Unit delta pins the trim to the GLB origin. Sky travels with partial parallax.
                foreach (var (center, zoom, expectedSky) in new[]
                {
                    (new Vector2(160, 83), 4f, new Vector2(150, 145)),
                    (new Vector2(200, 63), 2.5f, new Vector2(180, 135)),
                })
                {
                    layer.SetCamera(center, zoom, zoom);
                    Check(sky.Position.IsEqualApprox(expectedSky) && trim.Position.IsEqualApprox(new Vector2(160, 155)) &&
                        screen.Position.IsEqualApprox(center), "Mixed camera delta and ground anchor");
                    var pixel = view.GetCamera3D().UnprojectPosition(Vector3.Zero);
                    var expected = (Vector2)view.Size / 2 + (trim.Position - center) * zoom;
                    Check(pixel.DistanceTo(expected) < .1f, $"Mixed ground projection {pixel} vs {expected}");
                }
            }
            finally { layer.Free(); }
        }
    }
}
