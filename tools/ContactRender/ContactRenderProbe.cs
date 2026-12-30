using System.Security.Cryptography;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using static NewKOF.BattleCore.Input.InputBits;

// Test-only accessors. The training shell, scheduler, HUD and renderers are the game's.
namespace NewKOF.Game
{
    public sealed partial class GameRoot
    {
        internal TrainingFrameMeter RenderMeter => _frameMeter!;
        internal void ResumeFixture(bool strips)
        {
            _meterStrips = strips;
            ResumeTrainingAfterReset();
        }
        internal void RepeatFromPauseMenu()
        {
            OpenPause();
            _pauseIndex = 2;
            ConfirmPause();
        }
        internal void CheckBars(BattleState state) => _hud.CheckBars(state);
    }

    public sealed partial class GameHud
    {
        internal void CheckBars(BattleState state)
        {
            if (!_trainingPanel.IsVisibleInTree() || !_fightBars.IsVisibleInTree() ||
                Math.Abs(_p1Bar.Value * 1000 - state.Fighter(0).Health) > .01f ||
                Math.Abs(_p2Bar.Value * 1000 - state.Fighter(1).Health) > .01f)
                throw new InvalidOperationException("Training HUD or committed health mismatch");
        }
    }
}

namespace NewKOF
{
    public partial class BattleScene
    {
        // Only the isolated test session uses these in-memory definitions. Keep
        // the selected visual keys, so normal binding and palette code still run.
        internal void StartFixture(string name, int seat, int distance)
        {
            FighterCatalogEntry? TestEntry(int index, string id)
            {
                if (name is "run" or "jump" && index == 0) return null;
                int points = index == seat && name is "reflect" or "guard" ? 2 : 1;
                var def = ProjectileContactProbe.LoadFighter(name == "guard", points, id);
                return new FighterCatalogEntry(id, id, "fixture", def);
            }
            _duelP1Override = TestEntry(0, _match.State.P1FighterId!);
            _duelP2Override = TestEntry(1, _match.State.P2FighterId!);
            _trainingP1X = FixedPoint.FromInt(-distance);
            _trainingP2X = FixedPoint.FromInt(distance);
            ResetTrainingState();
        }

        internal int FixtureGhosts => _afterimageLayer!.ActiveGhostCount;
        internal int FixtureSparks => _fx.ActiveSparks;
        internal int FixtureCues => _feedback.EmittedCount;
    }

    internal sealed partial class ProjectileVisualLayer
    {
        internal void CheckEntities(BattleState state, Vector2 origin)
        {
            if (_entries.Count != state.Projectiles.Count || _pendingEnds.Count != 0 || _endings.Count != 0)
                throw new InvalidOperationException($"F{state.Frame} stray projectile or ending");
            foreach (var p in state.Projectiles)
            {
                var entry = _entries[p.ProjectileId];
                var position = origin + new Vector2((float)p.PositionX.ToDouble(), -(float)p.PositionY.ToDouble());
                if (!entry.Root.Position.IsEqualApprox(position) || !entry.Fallback.IsVisibleInTree() ||
                    (entry.Fallback.Scale.X < 0) != ProjectileVisuals.FacesLeft(p))
                    throw new InvalidOperationException($"F{state.Frame} misplaced or reversed shot {p.ProjectileId}");
            }
        }
    }

    public partial class ContactRenderProbe : Node
    {
        private record Scenario(string Name, int Last, int Distance = 30, int Seat = 0, int Pause = -1);
        private readonly Scenario[] _cases =
        [
            new("birth", 3, Pause: 1), new("repeat", 11),
            new("reflect", 33, 50, Pause: 25), new("reflect", 33, 50, 1),
            new("guard", 29), new("guard", 29, Seat: 1),
            new("run", 31, 80, Pause: 11), new("jump", 19, 80), new("birth", 3)
        ];
        private readonly List<object> _rows = new();
        private readonly List<string> _errors = new();
        private readonly List<int> _births = new();
        private readonly List<PresentationFrame> _commits = new();
        private GameRoot _game = null!;
        private BattleScene? _battle;
        private string _folder = "", _capture = "";
        private bool _draw, _holding;
        private int _index = -1, _exit;
        private Scenario Case => _cases[_index];

        public override void _Ready()
        {
            _game = GetNode<GameRoot>("Game");
            ProcessPriority = 100;
            _folder = OS.GetCmdlineUserArgs().Single(a => a.StartsWith("--out="))[6..];
            _draw = DisplayServer.GetName() != "headless";
            if (_draw) RenderingServer.FramePostDraw += Capture;
        }

        public override void _ExitTree()
        {
            if (_draw) RenderingServer.FramePostDraw -= Capture;
        }

        private void Capture()
        {
            if (_capture.Length == 0) return;
            using var image = GetViewport().GetTexture().GetImage();
            if (image.SavePng(Path.Combine(_folder, _capture + ".png")) != Error.Ok)
                throw new IOException("Cannot save frame " + _capture);
            _capture = "";
        }

        private FrameInput InputFor(int f)
        {
            var forward = Case.Seat == 0 ? Right : Left;
            (InputBits a, InputBits b) = Case.Name switch
            {
                "reflect" => (f is 0 or 31 ? HeavyPunch : None,
                    f switch { 0 or 31 => HeavyPunch, 25 => HeavyKick, _ => None }),
                "guard" => (f switch { 0 => HeavyPunch, 4 or 5 => Down, 6 => forward, 7 => forward | LightPunch, _ => None },
                    f switch { 0 => HeavyPunch, 10 => forward, _ => None }),
                "run" => (f is 3 or 4 or >= 7 and < 16 ? Right : None, f == 0 ? HeavyPunch : None),
                "jump" => (f < 4 ? Down : Up | Left, f == 0 ? HeavyPunch : None),
                _ => f == 0 ? (HeavyPunch, HeavyPunch) : (None, None)
            };
            return Case.Seat == 0 ? new(f, a, b) : new(f, b, a);
        }

        private void Begin()
        {
            GetTree().ProcessFrame -= Begin;
            _index++;
            _holding = false;
            _births.Clear();
            _commits.Clear();
            if (Case.Name == "repeat")
                _game.RepeatFromPauseMenu();
            else
            {
                _battle!.StartFixture(Case.Name, Case.Seat, Case.Distance);
                _game.ResumeFixture(Case.Seat == 1);
            }
            _battle!.LessonInput = input => InputFor(input.Frame);
            if (_battle.CurrentBattleState!.Frame != 0 || _battle.FixtureGhosts + _battle.FixtureSparks != 0 ||
                _battle.LastPresentationLogicFrame != -1 || _game.RenderMeter.History.Count != 0 ||
                _battle.TrainingInputHistory.Count != 0 || MotionRect() != null)
                throw new InvalidOperationException("Residual state on training reset");
        }

        private int[]? MotionRect()
        {
            var node = _battle!.FindChildren("CharacterMotionBlur", "ColorRect", true, false)
                .Cast<ColorRect>().SingleOrDefault(n => n.IsVisibleInTree());
            if (node == null) return null;
            if (Case.Name is not ("run" or "jump") || !_battle.GetNode("Fighter1").IsAncestorOf(node) ||
                _battle.FramePaused || node.Material is not ShaderMaterial shader ||
                shader.GetShaderParameter("atlas").AsGodotObject() == null)
                throw new InvalidOperationException("Unexpected blur target");
            var tr = GetViewport().GetFinalTransform() * node.GetGlobalTransformWithCanvas();
            var rect = tr * new Rect2(Vector2.Zero, node.Size);
            return [(int)Math.Floor(rect.Position.X), (int)Math.Floor(rect.Position.Y),
                (int)Math.Ceiling(rect.End.X), (int)Math.Ceiling(rect.End.Y)];
        }

        private void Observe()
        {
            var battle = _battle!;
            var state = battle.CurrentBattleState!;
            var history = _game.RenderMeter.History;
            int f = state.Frame - 1;
            string id = $"{_index}-{Case.Name}-{f}" + (_holding ? "-hold" : "");
            void Check(bool ok, string message)
            {
                if (!ok) _errors.Add($"{id} {message}");
            }

            var pose = _commits[^1];
            var input = battle.TrainingInputHistory;
            Check(input.Count == f + 1 && input[^1] == InputFor(f) && battle.CurrentEffectiveInput == input[^1],
                "input history");
            Check(history.Count == f + 1 && history.Latest.Frame == f && _commits.Count == f + 1 &&
                pose.LogicFrame == f && ReferenceEquals(pose.StateAfter, state) && battle.DroppedSteps == 0,
                "meter / HUD / commit");
            Check(_game.RenderMeter.IsVisibleInTree(), "meter hidden");
            _game.CheckBars(state);
            battle.GetNode<ProjectileVisualLayer>("ProjectileVisuals").CheckEntities(state,
                new Vector2(StageRuntime.WorldCenterX, StageRuntime.WorldGroundY));
            if (!_holding)
                foreach (var e in pose.Events)
                    if (FeedbackDirector.Map(e.Type) != FeedbackKind.None) _births.Add(f);
            int live = _births.Count(born => f - born < FeedbackTiming.Lifetime);
            Check(battle.FixtureSparks == live, $"sparks={battle.FixtureSparks} expected={live}");
            if (f == Case.Last) Check(battle.FixtureCues == _births.Count, $"cues={battle.FixtureCues} expected={_births.Count}");
            var actor = history.Latest.Side(Case.Seat);
            var foe = history.Latest.Side(1 - Case.Seat);
            bool Has(BattleEventType type) => pose.Events.Count(e => e.Type == type) == 1;
            if (Case.Name is "birth" or "repeat" && f == 1)
                Check(Has(BattleEventType.ProjectileClash) && state.Projectiles.Count == 0 &&
                    actor.Phase == MeterPhase.Active && foe.Phase == MeterPhase.Active &&
                    !actor.Has(MeterMark.Projectile | MeterMark.Contact) &&
                    !foe.Has(MeterMark.Projectile | MeterMark.Contact), "cancelled birth");
            if (Case.Name == "reflect")
            {
                if (f == 11) Check(Has(BattleEventType.ProjectileClash) &&
                    state.Projectiles.Single().RemainingClashHits == 1, "first trade");
                if (f == 26)
                {
                    var p = state.Projectiles.Single();
                    Check(Has(BattleEventType.ProjectileReflected) && p.DefinitionOwner == Case.Seat &&
                        p.OwnerFighterId == 1 - Case.Seat && p.RemainingClashHits == 1 &&
                        p.ProjectileId == _commits[11].StateAfter.Projectiles.Single().ProjectileId &&
                        !actor.Has(MeterMark.Projectile) && foe.Has(MeterMark.Projectile), "transfer");
                }
                if (f == 32) Check(Has(BattleEventType.ProjectileClash) &&
                    state.Projectiles.Single() is { ProjectileId: 3, RemainingClashHits: 1 } &&
                    actor.Has(MeterMark.Projectile) && !foe.Has(MeterMark.Projectile) &&
                    actor.Phase == MeterPhase.Active && foe.Phase == MeterPhase.Startup, "recast gate");
            }
            if (Case.Name == "guard")
            {
                int hp = state.Fighter(1 - Case.Seat).Health;
                if (f == 10) Check(Has(BattleEventType.Blocked) && Has(BattleEventType.ProjectileBlocked) &&
                    actor.Strike.Status == StrikeStatus.SegmentSpent && hp == 995, "both blocked");
                if (f == 19) Check(Has(BattleEventType.Hit) && actor.Strike.Status == StrikeStatus.HitLocked &&
                    hp == 978, "hit after release");
                if (f == 28) Check(!actor.Has(MeterMark.Contact) && actor.Strike.Status == StrikeStatus.HitLocked &&
                    hp == 978 && battle.TrainingStats!.TotalDamage[Case.Seat] == 17, "locked followup");
            }
            if (Case.Name == "run" && f == 11)
                Check(state.Fighter(0).LogicState == FighterLogicState.Running && state.Projectiles.Count == 1, "running with shot");
            if (Case.Name == "jump" && f == 19)
                Check(battle.FixtureGhosts > 0 && state.Projectiles.Count == 1, "jump ghosts with shot");

            int[]? blur = MotionRect();
            if (Case.Name == "run" && state.Fighter(0).LogicState != FighterLogicState.Running)
                Check(blur == null, "trail outside run");
            var digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
                new { input = input[^1], pose, history.Latest, history.AdvantageP1 })));
            _rows.Add(new { id, digest, ghosts = battle.FixtureGhosts, sparks = battle.FixtureSparks,
                cues = battle.FixtureCues, shots = state.Projectiles.Count, blur, clip = battle.PresentedClip(0),
                action = state.Fighter(0).LogicState.ToString(), events = pose.Events.Select(e => e.Type.ToString()).ToArray() });
            if (_draw && (f == 0 || f == Case.Last || pose.Events.Count > 0 || f == Case.Pause ||
                f == Case.Pause + 1 || Case.Name is "run" or "jump" || f is 13 or 28))
                _capture = id;

            if (_holding)
            {
                _holding = false;
                battle.RequestTrainingStep();
            }
            else if (f == Case.Pause)
            {
                _holding = true;
                GetTree().ProcessFrame += Hold;
            }
            else if (f == Case.Last)
            {
                if (_index + 1 == _cases.Length) GetTree().ProcessFrame += Finish;
                else GetTree().ProcessFrame += Begin;
            }
            else if (battle.FramePaused) battle.FramePaused = false;
        }

        private void Hold()
        {
            GetTree().ProcessFrame -= Hold;
            _battle!.FramePaused = true;
        }

        private void Finish()
        {
            GetTree().ProcessFrame -= Finish;
            _battle!.HudFrame -= _commits.Add;
            _battle.ResetTrainingState();
            _battle.SetManagedPaused(true);
            _exit = 1;
        }

        public override void _Process(double delta)
        {
            try
            {
                if (_exit > 0)
                {
                    if (++_exit == 4)
                    {
                        if (_battle!.FixtureSparks + _battle.FixtureGhosts != 0 ||
                            _battle.FindChildren("CharacterMotionBlur", "ColorRect", true, false).Count != 0 ||
                            _battle.GetNode("ProjectileVisuals").GetChildCount() != 0 ||
                            _battle.HasNode("WarmCombatShaders") || _game.RenderMeter.History.Count != 0)
                            throw new InvalidOperationException("Leaked resources");
                        var result = new { adapter = RenderingServer.GetVideoAdapterName(),
                            renderer = RenderingServer.GetCurrentRenderingMethod(), rows = _rows, errors = _errors };
                        File.WriteAllText(Path.Combine(_folder, "result.json"), JsonSerializer.Serialize(result));
                        foreach (string message in _errors.Take(12)) GD.Print("CHECK " + message);
                        _game.PrepareQuit();
                    }
                    if (_exit is >= 5 and <= 9) OS.DelayMsec(20);
                    if (_exit == 14)
                    {
                        GD.Print($"CONTACT_RENDER rows={_rows.Count} errors={_errors.Count}");
                        GetTree().Quit(_errors.Count == 0 ? 0 : 1);
                    }
                    return;
                }
                if (_battle == null)
                {
                    if (_game.ShellScreen != "Battle") return;
                    _game.GetNode("UiCapture").SetProcess(false);
                    _battle = _game.GetNode<BattleScene>("Battle");
                }
                if (_index < 0)
                {
                    if (_battle.ManagedPaused) return;
                    _battle.HudFrame += _commits.Add;
                    GetTree().ProcessFrame += Begin;
                    return;
                }
                Observe();
            }
            catch (Exception e)
            {
                GD.PushError("CONTACT_RENDER_FAIL " + e);
                GetTree().Quit(1);
            }
        }
    }
}
