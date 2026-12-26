using System.Text.Json;
using Godot;
using NewKOF.Game;

namespace NewKOF;

/// <summary>Offline acceptance for the converted Third Heights scene and its six simultaneous clips.</summary>
public partial class StageMotionProbe : Node2D
{
    private static readonly string[] Targets = ["Gong", "Chain", "Island 1", "Island 2", "Island 3", "Island 4"];
    private const int PeriodTicks = 249, SampleTick = 60;
    private const double Tick = 1.0 / 60;

    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            string? Arg(string prefix) => args.SingleOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
            string id = Arg("--motion-stage=") ?? throw new ArgumentException("Specify --motion-stage=stage3d-third-heights");
            var catalog = StageCatalog.Load();
            var stage = catalog.Single(s => s.StageId == id);
            var baseline = catalog.Single(s => s.StageId == "stage3d-alley");
            Run(stage, baseline, Arg("--motion-log="));
            GD.Print($"[StageMotionProbe] PASS stage={id}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[StageMotionProbe] {ex}");
            GetTree().Quit(1);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static float BasisError(Transform3D a, Transform3D b) =>
        Math.Max(a.Basis.X.DistanceTo(b.Basis.X), Math.Max(a.Basis.Y.DistanceTo(b.Basis.Y), a.Basis.Z.DistanceTo(b.Basis.Z)));

    private static float Error(Transform3D a, Transform3D b) =>
        Math.Max(a.Origin.DistanceTo(b.Origin), BasisError(a, b));

    private void Run(StageRuntime stage, StageRuntime baseline, string? log)
    {
        var arena = stage.Definition;
        var h2 = baseline.Definition;
        double left = arena.MinX.ToDouble(), right = arena.MaxX.ToDouble();
        Require(stage.Scene3D?.LoopClips == Targets.Length, "Expected six transform clips");
        Require(left == -235 && right == 235 && arena.MinX == h2.MinX && arena.MaxX == h2.MaxX &&
            arena.GroundY.RawValue == 0 && arena.MinimumFighterSeparation == h2.MinimumFighterSeparation &&
            arena.MaximumFighterSeparation == h2.MaximumFighterSeparation && stage.StartHalfDistance == baseline.StartHalfDistance &&
            stage.CameraMinX == baseline.CameraMinX && stage.CameraMaxX == baseline.CameraMaxX, "H2 arena changed");

        float projectionError = 0;
        var motion = new float[Targets.Length];
        var rotation = new float[Targets.Length];
        var pause = new float[Targets.Length];
        var loop = new float[Targets.Length];
        var repeat = new float[Targets.Length];
        var rebuild = new float[Targets.Length];
        Transform3D[] start = [], sample = [];
        for (int pass = 0; pass < 2; pass++)
        {
            var layer = new StageVisualLayer();
            AddChild(layer);
            try
            {
                layer.Initialize(stage);
                var view = layer.GetNode<SubViewport>("StageViewport");
                Require(view.OwnWorld3D && !layer.HasMissingTexture, "Missing or shared stage");
                foreach (var node in layer.FindChildren("*", "", true, false))
                    Require(node.GetClass() is "SubViewport" or "Camera3D" or "DirectionalLight3D" or "Node3D" or
                        "MeshInstance3D" or "MultiMeshInstance3D" or "Marker3D" or "Node2D" or "Sprite2D",
                        $"Unexpected live node {node.Name} ({node.GetClass()})");
                var model = view.GetChildren().OfType<Node3D>().Single(n => n.HasNode("Platform"));
                var origin = model.ToGlobal(Vector3.Zero);
                Require(origin.Length() < 1e-5f, $"Model origin off the combat line: {origin}");
                projectionError = Math.Max(projectionError, CheckProjection(stage, layer, view, origin, left, right));
                var nodes = Targets.Select(name => model.GetNode<MeshInstance3D>(name)).ToArray();
                Transform3D[] Snapshot() => nodes.Select(n => n.Transform).ToArray();
                if (pass == 1)
                {
                    for (int i = 0; i < nodes.Length; i++) rebuild[i] = Error(start[i], nodes[i].Transform);
                    continue;
                }

                start = Snapshot();
                // End at a nonzero phase so accidental shared state is visible when rebuilding.
                for (int tick = 1; tick <= PeriodTicks + SampleTick; tick++)
                {
                    layer.Advance(Tick, paused: false);
                    if (tick == SampleTick)
                    {
                        sample = Snapshot();
                        for (int frame = 0; frame < 30; frame++)
                        {
                            layer.Advance(Tick, paused: true);
                            for (int i = 0; i < nodes.Length; i++)
                                pause[i] = Math.Max(pause[i], Error(sample[i], nodes[i].Transform));
                        }
                    }
                    for (int i = 0; i < nodes.Length; i++)
                    {
                        var pose = nodes[i].Transform;
                        motion[i] = Math.Max(motion[i], start[i].Origin.DistanceTo(pose.Origin));
                        rotation[i] = Math.Max(rotation[i], BasisError(start[i], pose));
                        if (tick == PeriodTicks) loop[i] = Error(start[i], pose);
                        if (tick == PeriodTicks + SampleTick) repeat[i] = Error(sample[i], pose);
                    }
                }
            }
            finally { layer.Free(); }
        }

        var report = new
        {
            stage = stage.StageId, referenceStage = baseline.StageId, left, right, maxProjectionErrorPx = projectionError,
            periodTicks = PeriodTicks, periodSeconds = PeriodTicks * Tick, pauseTicks = 30, sampleTick = SampleTick,
            nodes = Targets.Select((name, i) => new
            {
                name, maxLocalTravel = motion[i], maxBasisDelta = rotation[i], pauseError = pause[i],
                loopError = loop[i], repeatError = repeat[i], rebuildError = rebuild[i],
            }),
        };
        GD.Print("[StageMotionProbe] " + JsonSerializer.Serialize(report));
        if (log != null) File.WriteAllText(log, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        Require(projectionError < .1f, $"Combat line projection error {projectionError}px");
        for (int i = 0; i < Targets.Length; i++)
        {
            Require(motion[i] > .01f && (i >= 2 || rotation[i] > .01f), $"Missing motion on {Targets[i]}");
            Require(pause[i] == 0 && loop[i] < .0001f && repeat[i] < .0001f && rebuild[i] < .0001f,
                $"Pause, loop or rebuild error on {Targets[i]}");
        }
    }

    private static float CheckProjection(StageRuntime stage, StageVisualLayer layer, SubViewport view,
        Vector3 origin, double left, double right)
    {
        var size = layer.GetViewportRect().Size;
        float error = 0;
        foreach (double midpoint in new[] { left + 30, 0, right - 30 })
        {
            var frame = new PlayerCameraMotion().ResolveFrame(left, right,
                stage.CameraMinX - StageRuntime.WorldCenterX, stage.CameraMaxX - StageRuntime.WorldCenterX,
                midpoint - 30, midpoint + 30, size.X / (double)size.Y, scroll: true, delta: 0, snap: true);
            float zoom = (float)(size.Y / frame.Height);
            layer.SetCamera(new Vector2(StageRuntime.WorldCenterX + (float)frame.CenterX,
                StageRuntime.WorldGroundY - (float)PlayerCameraMotion.ArenaAboveGround(frame.Height)), zoom, zoom);
            var actual = view.GetCamera3D().UnprojectPosition(origin) / (Vector2)view.Size * size;
            var expected = new Vector2(.5f * size.X - (float)frame.CenterX * zoom, .9f * size.Y);
            error = Math.Max(error, actual.DistanceTo(expected));
        }
        return error;
    }
}
