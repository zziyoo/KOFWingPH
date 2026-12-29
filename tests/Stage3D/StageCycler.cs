using System.Diagnostics;
using System.Text.Json;
using Godot;
using NewKOF.Game;

namespace NewKOF.Game
{
    // Only compiled with NewKofStage3DAcceptance. Keep the normal VS timer, warmup,
    // StartBattle, FreeBattle and Node.QueueFree. Only menu navigation is shortened.
    public sealed partial class GameRoot
    {
        internal void CycleToSelection(string id)
        {
            FreeBattle();
            _stageIndex = DefaultStageIndex(ActiveStages, id);
            if (Stage.StageId != id) throw new InvalidOperationException($"Stage unavailable: {id}");
            Go(Screen.StageSelect);
        }

        internal void CycleConfirm() => Confirm();
    }
}

namespace NewKOF
{
    /// <summary>Repeated real-time match construction and teardown in one game process.</summary>
    public partial class StageCycler : Node
    {
        private const string Tower = "wing-twin-dragon-tower";
        private string[] _route = [Tower, "stage3d-alley", "stage3d-forest"];
        private const int Passes = 4;
        private readonly List<object> _visits = [];
        private readonly HashSet<ulong> _oldNodes = [];
        private readonly HashSet<ulong> _meshes = [];
        private readonly HashSet<string> _scenes = [];
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private GameRoot _game = null!;
        private string _output = "";
        private int _index, _menuFrames, _exit;
        private long _entry, _firstVisible;
        private bool _running, _low;
        private object? _loaded, _baseline;

        public override void _Ready()
        {
            ProcessPriority = 100;
            _game = GetNode<GameRoot>("Game");
            string[] args = OS.GetCmdlineUserArgs();
            _output = args.Single(a => a.StartsWith("--cycle-log=")).Split('=', 2)[1];
            _low = args.Contains("--stage3d-low");
            const string prefix = "--cycle-stage=";
            if (args.SingleOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal)) is { } stage)
                _route = [Tower, stage[prefix.Length..]];
            _game.CycleToSelection(_route[0]);
        }

        private object Sample() => new
        {
            videoBytes = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed),
            textureBytes = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed),
            resources = Performance.GetMonitor(Performance.Monitor.ObjectResourceCount),
            nodes = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount),
            meshesAlive = _meshes.Count(IsInstanceIdValid),
            cached = _scenes.Where(ResourceLoader.HasCached).ToArray(),
            pending = ResourceWarmup.PendingCount,
        };

        public override void _Process(double delta)
        {
            try
            {
                if (_exit != 0)
                {
                    if (++_exit > 12) GetTree().Quit();
                    return;
                }
                if (_clock.Elapsed.TotalSeconds > 210) throw new TimeoutException(_game.ShellScreen);
                if (_running) TickBattle();
                else TickMenu();
            }
            catch (Exception e)
            {
                GD.PrintErr($"[StageCycler] {e}");
                GetTree().Quit(1);
            }
        }

        private void TickMenu()
        {
            if (++_menuFrames < 32) return;
            if (_oldNodes.Any(IsInstanceIdValid)) throw new InvalidOperationException("Old battle or viewport survived");
            if (_index == 0) _baseline = Sample();
            if (_index > 0 && _menuFrames == 32)
            {
                _visits.Add(new
                {
                    visit = _index, stage = _route[(_index - 1) % _route.Length],
                    confirmToBattleMs = _firstVisible - _entry, loaded = _loaded,
                    afterFree = Sample(), liveRetiredNodes = _oldNodes.Count(IsInstanceIdValid),
                });
            }
            if (_index == Passes * _route.Length)
            {
                // No forced GC during the loop. Take an extra measurement after finalization
                // to distinguish unreachable managed wrappers from retained native objects.
                if (_menuFrames is 33 or 49)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }
                if (_menuFrames < 81) return;
                var result = new
                {
                    low = _low, gpu = RenderingServer.GetVideoAdapterName(), baseline = _baseline,
                    visits = _visits, afterFinalizers = Sample(), retiredNodes = _oldNodes.Count,
                    seconds = _clock.Elapsed.TotalSeconds,
                };
                File.WriteAllText(_output, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
                if (_meshes.Any(IsInstanceIdValid) || _scenes.Any(ResourceLoader.HasCached))
                    throw new InvalidOperationException("A stage mesh or packed scene remained after finalization");
                GD.Print($"[StageCycler] PASS visits={_index} retiredNodes={_oldNodes.Count} low={_low}");
                _game.PrepareQuit();
                _exit = 1;
                return;
            }
            _entry = _clock.ElapsedMilliseconds;
            _firstVisible = 0;
            _game.CycleConfirm();
            _running = true;
        }

        private void TickBattle()
        {
            if (_game.ShellScreen != "Battle") return;
            var battle = _game.GetNode<BattleScene>("Battle");
            if (_firstVisible == 0)
            {
                _firstVisible = _clock.ElapsedMilliseconds;
                battle.InstallStageBenchmark();
            }
            if (battle.ManagedPaused || battle.CurrentLogicFrame < 120) return;
            if (battle.DroppedSteps != 0 || battle.StageRuntime?.StageId != _route[_index % _route.Length])
                throw new InvalidOperationException("Lost steps or incorrect stage");
            _oldNodes.Add(battle.GetInstanceId());
            var view = battle.GetNodeOrNull<SubViewport>("StageVisual/StageViewport");
            bool expect3D = _index % _route.Length != 0;
            if (expect3D != (battle.StageRuntime.Scene3D is not null))
                throw new InvalidOperationException("Expected the 2D tower followed by 3D candidates");
            if (battle.StageRuntime.Scene3D is { } set)
            {
                if (view == null || view.Size.X != (_low ? 800 : 1280) ||
                    view.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame) <= 0)
                    throw new InvalidOperationException("Unexpected fallback or background size");
                _scenes.Add(set.Scene);
                if (set.Foreground != null) _scenes.Add(set.Foreground);
                if (set.Background != null) _scenes.Add(set.Background);
                _oldNodes.Add(view.GetInstanceId());
                foreach (MeshInstance3D child in view.FindChildren("*", "MeshInstance3D", true, false))
                    _meshes.Add(child.Mesh.GetInstanceId());
            }
            else if (view != null) throw new InvalidOperationException("Legacy route has a 3D viewport");
            _loaded = Sample();
            _index++;
            _game.CycleToSelection(_route[_index % _route.Length]);
            _menuFrames = 0;
            _running = false;
        }
    }
}
