using Godot;
using NewKOF;
using NewKOF.Game;

/// <summary>
/// Read the canvas transform actually in use after drawing, including repeated
/// frames at KO. The sibling Game node and Stage3DProbe own all input and timing.
/// </summary>
public partial class Task4Camera : Node
{
    private GameRoot _game = null!;
    private StreamWriter? _trace;

    public override void _Ready()
    {
        _game = GetNode<GameRoot>("../Game");
        const string prefix = "--ui-shot-dir=";
        string folder = OS.GetCmdlineUserArgs().Single(a => a.StartsWith(prefix, StringComparison.Ordinal))[prefix.Length..];
        Directory.CreateDirectory(folder);
        _trace = new StreamWriter(Path.Combine(folder, "camera.csv"));
        _trace.WriteLine("round,frame,hp1,hp2,outro,finished,super,x1,x2,y1,y2,draw1,draw2,lensX,zoom,canvasX,scale,floorY,subW,subH,projectionError");
        RenderingServer.FramePostDraw += Sample;
    }

    public override void _ExitTree()
    {
        RenderingServer.FramePostDraw -= Sample;
        _trace?.Dispose();
    }

    private void Sample()
    {
        if (_game.ShellScreen != "Battle") return;
        var scene = _game.GetNode<BattleScene>("Battle");
        if (scene.ManagedPaused || scene.CurrentBattleState is not { } state) return;
        var a = state.Fighter(0);
        var b = state.Fighter(1);
        var lens = scene.GetNode<Camera2D>("ManagedCamera");
        var canvas = scene.GetCanvasTransform();
        var center = canvas.AffineInverse() * (scene.GetViewportRect().Size * .5f);
        var floor = canvas * new Vector2(StageRuntime.WorldCenterX, StageRuntime.WorldGroundY);
        float first = scene.GetNode<Node2D>("Fighter1").GetGlobalTransformWithCanvas().Origin.X;
        float second = scene.GetNode<Node2D>("Fighter2").GetGlobalTransformWithCanvas().Origin.X;
        Vector2I size = default;
        float error = 0;
        if (scene.GetNodeOrNull<SubViewport>("StageVisual/StageViewport") is { } viewport)
        {
            size = viewport.Size;
            var camera = viewport.GetCamera3D();
            var composite = scene.GetNode<Sprite2D>("StageVisual/StageComposite").GetGlobalTransformWithCanvas();
            float units = scene.StageRuntime!.Scene3D!.UnitsPerMeter;
            // Include the actual composite transform and both fighters' ground projections.
            float Offset(float worldX)
            {
                var pixel = camera.UnprojectPosition(new Vector3(worldX / units, 0, 0));
                var point = composite * (pixel - (Vector2)size * .5f);
                return point.DistanceTo(canvas * new Vector2(StageRuntime.WorldCenterX + worldX, StageRuntime.WorldGroundY));
            }
            error = Math.Max(Offset((float)a.PositionX.ToDouble()), Offset((float)b.PositionX.ToDouble()));
        }

        _trace!.WriteLine(FormattableString.Invariant($"{scene.CurrentMatchState.RoundNumber},{state.Frame},{a.Health},{b.Health},{state.RoundOutro.IsActive},{state.Round.IsFinished},{state.SuperPause.IsActive},{a.PositionX.ToDouble()},{b.PositionX.ToDouble()},{a.PositionY.ToDouble()},{b.PositionY.ToDouble()},{first},{second},{lens.Position.X - StageRuntime.WorldCenterX},{lens.Zoom.X},{center.X - StageRuntime.WorldCenterX},{canvas.X.Length()},{floor.Y},{size.X},{size.Y},{error}"));
    }
}
