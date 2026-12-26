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
            const string temp = "user://stage3d-contract.json";
            using (var file = Godot.FileAccess.Open(temp, Godot.FileAccess.ModeFlags.Write))
                file.StoreString(doc.ToJsonString());
            var stage = StageRuntime.Load(temp);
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
    }
}
