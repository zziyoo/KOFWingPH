using Godot;
using NewKOF.BattleCore.Training;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private enum PracticeTool
    {
        Slot, Delay, Direction, Preview, Record, PlayOnce, PlayLoop, Hold, Stop, Clear,
        Meter, Scale, Position, FramePause
    }

    private static readonly PracticeTool[] Tools = Enum.GetValues<PracticeTool>();
    private PracticeTool _toolIndex;
    private bool _trainingTools;
    private TrainingFrameMeter? _frameMeter;
    private Label? _transport;
    private Control? _quickActions;
    private Label? _pauseAction;
    private bool _meterEnabled = true;
    private int _meterScale = 1;
    private bool _meterTop;

    private void AttachTrainingTools(BattleScene scene)
    {
        _trainingTools = false;
        _toolIndex = PracticeTool.Slot;
        _frameMeter = new TrainingFrameMeter(_bold) { Visible = false };
        _hud.AddChild(_frameMeter);
        _frameMeter.SetLayout(_meterScale, _meterTop);
        _transport = AddLabel(_hud, "", new(15, 137), new(1250, 29), 16, _bold, GameUi.Gold,
            HorizontalAlignment.Center);
        _transport.AddThemeStyleboxOverride("normal", GameUi.PanelStyle(new Color("0a101deb"), null, 4, 0, 0));
        _transport.Visible = false;
        _quickActions = GameUi.Group("PracticeControls", new(550, 0), new(700, 29));
        _transport.AddChild(_quickActions);
        Label Quick(int x, int width, string key, Action action, bool gold = false)
        {
            var bg = MoveRect(_quickActions, x, 0, width, 29, gold ? "3a3020" : "23334d");
            OnMoveClick(bg, action);
            return MoveCell(bg, L10n.T(key), 1, 0, width - 2, 29, 15, gold ? GameUi.Gold : GameUi.Text);
        }
        _pauseAction = Quick(0, 114, "practice.freeze", () => scene.FramePaused = !scene.FramePaused);
        Quick(120, 100, "practice.next", scene.RequestTrainingStep);
        Quick(226, 102, "practice.strip", () => _meterEnabled = !_meterEnabled);
        Quick(334, 112, "practice.boxes", () => scene.SetDebugBoxes(!scene.DebugBoxesVisible));
        Quick(452, 116, "train.title", () => { OpenPause(); OpenTrainingMenu(); });
        Quick(574, 126, _bindings.IsBound(Key.F12) ? "review.title" : "review.tab", () => OpenReview(), true);
        _frameMeter.FrameSelected = frame => OpenReview(frame);
        scene.TrainingFrame = (frame, roster, input) =>
        {
            _frameMeter.Observe(frame, roster);
            if (!LessonRunning && scene.TrainingRules is { } rules)
                scene.Replay?.Observe(frame, input, rules, _frameMeter.History.Latest, _frameMeter.History.AdvantageP1);
        };
        scene.TrainingReset = _frameMeter.Reset;
        scene.TrainingPresented = () =>
        {
            // Refresh input, counters and meter together after draining the committed frames.
            _hud.UpdateDuel(scene.CurrentMatchState, scene.CurrentBattleState);
            UpdatePracticeDisplay(scene);
        };
    }

    private void DetachTrainingTools()
    {
        _review = null;
        CloseLessonSession();
        _trainingTools = false;
        _frameMeter?.QueueFree();
        _frameMeter = null;
        _transport?.QueueFree();
        _transport = null;
        _quickActions = _pauseAction = null;
        if (_battle is null) return;
        _battle.TrainingFrame = null;
        _battle.TrainingReset = null;
        _battle.TrainingPresented = null;
    }

    private void UpdatePracticeDisplay(BattleScene battle)
    {
        if (LessonRunning)
        {
            _hud.SetTrainingVisible(false);
            UpdateLessonHud();
        }
        else UpdateTrainingHud(battle);
        if (_frameMeter is null || _transport is null || battle.TrainingDirector is not { } director) return;
        bool live = !_pauseOpen && !_introActive;
        _frameMeter.Visible = live && _meterEnabled;
        _frameMeter.SelectableFrames = !LessonRunning && battle.Replay is { Count: > 0 };
        _hud.PlaceTrainingData(_meterEnabled && _meterTop && !LessonRunning, LessonRunning);
        _frameMeter.SetLayout(_meterScale, _meterTop && !LessonRunning);
        _transport.Position = new(15, LessonRunning ? 286 : _meterTop && _meterEnabled ? 219 : 137);
        var clips = director.Recordings;
        var clip = clips.Current;
        _transport.Visible = live && (battle.FramePaused || clip.Recording || clip.Playing || !LessonRunning && _trainingInfoVisible);
        if (!_transport.Visible) return;
        string action = battle.FramePaused ? L10n.T("practice.stopped") : L10n.T("practice.running");
        string mode = clip.Recording ? L10n.T("train.recording") : clips.PlaybackPaused ? L10n.T("practice.held")
            : clip.Playing ? L10n.T(clip.Loop ? "train.loop" : "train.playing") : "";
        string progress = clips.RemainingDelayFrames > 0
            ? $"{L10n.T("practice.Delay")} {clips.RemainingDelayFrames}f"
            : clip.Playing ? $"{clip.Cursor}/{clip.FrameCount}" : $"{clip.FrameCount}f";
        string slot = LessonRunning ? "" : $"    ·    {L10n.T("practice.Slot")} {clips.SelectedSlot + 1}   {mode} {progress}";
        int logicFrame = battle.LastPresentationLogicFrame;
        string inputs = logicFrame >= 0 && battle.CurrentEffectiveInput is { } frame && frame.Frame == logicFrame
            ? $"P1 {InputSymbols(frame.Player1)}    P2 {InputSymbols(frame.Player2)}" : "";
        _quickActions!.Visible = !LessonRunning;
        _pauseAction!.Text = L10n.T(battle.FramePaused ? "practice.resume" : "practice.freeze");
        string label = $"{action}   F{(logicFrame >= 0 ? logicFrame.ToString() : "—")}     {inputs}{slot}";
        _transport.HorizontalAlignment = LessonRunning ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        _transport.Text = LessonRunning ? $"{label}    ·    {L10n.T("practice.stepHelp")}" : $"   {label}";
    }

    private bool HandlePracticeShortcut(InputEventKey key)
    {
        if (_battle is not { } battle || _trainingMoveList) return false;
        if (_review is not null) return HandleReviewShortcut(key);
        if (LessonsOpen && HandleLessonShortcut(key)) return true;
        if (!LessonsOpen && !_introActive && (!_pauseOpen || _trainingMenu) && key.Keycode == Key.F12 && !_bindings.IsBound(Key.F12))
        {
            if (key.Pressed && !key.Echo) OpenReview();
            return true;
        }
        if (_trainingMenu)
        {
            if (key.Keycode is not (Key.Tab or Key.F4 or Key.Key1 or Key.Key2)) return false;
            if (key.Keycode is Key.Key1 or Key.Key2 && _bindings.IsBound(key.Keycode)) return false;
            if (key.Pressed && !key.Echo)
            {
                if (key.Keycode is Key.Key1 or Key.Key2)
                    OpenMoveList(true, key.Keycode == Key.Key1 ? 0 : 1);
                else if (key.Keycode == Key.F4) EnterLessonMenu();
                else SwitchPracticePage();
            }
            return true;
        }
        if (_pauseOpen || _introActive || key.Keycode is not (Key.F3 or Key.F5 or Key.F10)) return false;
        if (!key.Pressed || key.Echo) return true;
        if (key.Keycode == Key.F3) battle.FramePaused = !battle.FramePaused;
        else if (key.Keycode == Key.F10) battle.RequestTrainingStep();
        else _meterEnabled = !_meterEnabled;
        return true;
    }

    private void SwitchPracticePage()
    {
        _trainingTools = !_trainingTools;
        _toolIndex = PracticeTool.Slot;
        _audio.Move();
        RefreshTrainingMenu();
    }

    private void EnterLessonMenu()
    {
        _trainingTools = false;
        OpenLessons();
    }

    private void PracticeTabs(Panel panel)
    {
        void Tab(int x, string key, Action action)
        {
            bool review = key == "review.tab";
            if (review && _bindings.IsBound(Key.F12)) key = "review.title";
            var tab = MoveRect(panel, x, 16, 135, 38, review ? "3a3020" : "23304a");
            MoveCell(tab, L10n.T(key), 3, 0, 129, 38, 16, review ? GameUi.Gold : GameUi.Text);
            OnMoveClick(tab, action);
        }
        Tab(260, _trainingTools ? "practice.basic" : "practice.more", SwitchPracticePage);
        Tab(404, "practice.lessons", EnterLessonMenu);
        if (_battle?.Replay is { Count: > 0 } && !_introActive)
            Tab(548, "review.tab", () => OpenReview());
    }

    private string PracticeValue(PracticeTool tool, TrainingRecordings clips)
    {
        var clip = clips.Current;
        return tool switch
        {
            PracticeTool.Delay => $"{clips.StartDelayFrames} f",
            PracticeTool.Direction => TrainingValue(TrainingSetting.RecordDirection),
            PracticeTool.Preview => !clip.HasRecording ? L10n.T("train.recordIdle")
                : $"{clips.PreviewIndex + 1} / {clip.FrameCount}     {InputSymbols(clips.Preview(_battle!.CurrentBattleState!.Fighter(1).Facing))}",
            PracticeTool.Record => TrainingValue(TrainingSetting.Record),
            PracticeTool.PlayOnce or PracticeTool.PlayLoop => !clip.HasRecording ? "—" :
                string.Format(L10n.T("practice.from"), clips.PreviewIndex + 1),
            PracticeTool.Hold => !clip.Playing ? "—" : L10n.T(clips.PlaybackPaused ? "practice.continue" : "practice.hold"),
            PracticeTool.Stop => clip.Playing || clip.Recording ? L10n.T("train.enter") : "—",
            PracticeTool.Clear => clip.HasRecording ? L10n.T("train.enter") : "—",
            PracticeTool.Meter => L10n.T(_meterEnabled ? "on" : "off"),
            PracticeTool.Scale => L10n.T("practice.scale" + _meterScale),
            PracticeTool.Position => L10n.T(_meterTop ? "practice.top" : "practice.bottom"),
            PracticeTool.FramePause => L10n.T(_battle!.FramePaused ? "practice.continue" : "practice.pause"),
            _ => ""
        };
    }

    private static bool CanAdjust(PracticeTool tool) => tool is PracticeTool.Slot or PracticeTool.Delay or
        PracticeTool.Direction or PracticeTool.Preview or PracticeTool.Scale or PracticeTool.Position or PracticeTool.Meter;

    private void BuildTrainingTools()
    {
        if (_battle?.TrainingDirector?.Recordings is not { } clips) return;
        var panel = AddPanel(new Rect2(220, 32, 840, 656), new Color("0c111cfb"));
        MoveCell(panel, L10n.T("practice.title"), 26, 12, 224, 46, 28, GameUi.Text, false, _extra);
        PracticeTabs(panel);
        MoveCell(panel, $"{clips.SelectedSlot + 1} / {TrainingRecordings.SlotCount}", 702, 12, 104, 46, 20, GameUi.Gold);
        TrainingRule(panel, 24, 65, 792);
        int y = 71;
        foreach (var tool in Tools)
        {
            bool selected = tool == _toolIndex;
            bool slot = tool == PracticeTool.Slot;
            int height = slot ? 60 : 35;
            if (tool is PracticeTool.Record or PracticeTool.Meter)
            {
                TrainingRule(panel, 24, y + 1, 792);
                y += 6;
            }
            var row = MoveRect(panel, 24, y, 792, height, selected ? "3a3020" : "101827");
            Color color = selected ? GameUi.Gold : GameUi.Text;
            if (selected) MoveCell(row, "▶", 5, 0, 30, height, 16, color);
            MoveCell(row, L10n.T("practice." + tool), 42, 0, 205, height, 18, color, false);
            if (CanAdjust(tool))
            {
                MoveCell(row, "◀", 254, 0, 32, height, 15, color);
                MoveCell(row, "▶", 754, 0, 32, height, 15, color);
            }
            if (slot)
            {
                for (int i = 0; i < TrainingRecordings.SlotCount; i++)
                {
                    int id = i;
                    bool active = id == clips.SelectedSlot;
                    var button = MoveRect(row, 290 + id * 58, 3, 54, 54, active ? "584624" : "23304a");
                    MoveCell(button, (id + 1).ToString(), 0, 0, 54, 28, 19, active ? GameUi.Gold : GameUi.Text);
                    var clip = clips.At(id);
                    MoveCell(button, clip.HasRecording ? $"{clip.FrameCount}f" : "—", 0, 26, 54, 26, 15,
                        clip.HasRecording ? GameUi.Cyan : GameUi.Muted);
                    OnMoveClick(button, () => { _toolIndex = tool; ApplyTool(id - clips.SelectedSlot); });
                }
            }
            else MoveCell(row, PracticeValue(tool, clips), 290, 0, 460, height, 18, color);
            row.MouseFilter = MouseFilterEnum.Pass;
            row.MouseDefaultCursorShape = CursorShape.PointingHand;
            row.GuiInput += e =>
            {
                if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click) return;
                row.AcceptEvent();
                _toolIndex = tool;
                if (click.Position.X < 248) RefreshTrainingMenu();
                else ApplyTool(click.Position.X < 290 ? -1 : 1);
            };
            y += height;
        }
        TrainingRule(panel, 24, 608, 792);
        MoveCell(panel, L10n.T("practice.help"), 18, 609, 804, 42, 17, GameUi.Text);
        panel.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } mouse) return;
            if (mouse.ButtonIndex == MouseButton.Right) SwitchPracticePage();
            if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                MovePracticeFocus(mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
        };
    }

    private void MovePracticeFocus(int delta)
    {
        _toolIndex = Tools[((int)_toolIndex + delta + Tools.Length) % Tools.Length];
        _audio.Move();
        RefreshTrainingMenu();
    }

    private void HandleTrainingToolInput(MenuInput input)
    {
        switch (input.Command)
        {
            case MenuCommand.Back or MenuCommand.Pause: SwitchPracticePage(); break;
            case MenuCommand.Up: MovePracticeFocus(-1); break;
            case MenuCommand.Down: MovePracticeFocus(1); break;
            case MenuCommand.Left or MenuCommand.Right:
                if (CanAdjust(_toolIndex)) ApplyTool(input.Command == MenuCommand.Left ? -1 : 1);
                break;
            case MenuCommand.Confirm: ApplyTool(1); break;
        }
    }

    private void ApplyTool(int delta)
    {
        if (_battle?.TrainingDirector?.Recordings is not { } clips) return;
        var clip = clips.Current;
        switch (_toolIndex)
        {
            case PracticeTool.Slot:
                clips.SelectSlot(clips.SelectedSlot + delta);
                _trainingRecordWasActive = clips.Current.Recording;
                _trainingPlaybackWasActive = clips.Current.Playing;
                break;
            case PracticeTool.Delay: clips.StartDelayFrames += delta; break;
            case PracticeTool.Direction:
                clip.DirectionMode = clip.DirectionMode == DummyRecordDirectionMode.Relative
                    ? DummyRecordDirectionMode.World : DummyRecordDirectionMode.Relative;
                break;
            case PracticeTool.Preview: clips.Seek(clips.PreviewIndex + delta); break;
            case PracticeTool.Record: ToggleTrainingRecording(); break;
            case PracticeTool.PlayOnce: StartTrainingPlayback(false, fromPreview: true); break;
            case PracticeTool.PlayLoop: StartTrainingPlayback(true, fromPreview: true); break;
            case PracticeTool.Hold:
                if (clip.Playing) clips.PlaybackPaused = !clips.PlaybackPaused;
                break;
            case PracticeTool.Stop:
                if (clip.Recording) ToggleTrainingRecording();
                else StopTrainingPlayback();
                break;
            case PracticeTool.Clear: ClearTrainingRecording(); break;
            case PracticeTool.Meter: _meterEnabled = !_meterEnabled; break;
            case PracticeTool.Scale: _meterScale = (_meterScale + 3 + delta) % 3; break;
            case PracticeTool.Position: _meterTop = !_meterTop; break;
            case PracticeTool.FramePause:
                _battle.FramePaused = !_battle.FramePaused;
                _trainingTools = _trainingMenu = false;
                ClearUi();
                _ui.Visible = false;
                _hud.Visible = true;
                ClosePause();
                return;
        }
        _frameMeter?.SetLayout(_meterScale, _meterTop);
        if (CanAdjust(_toolIndex)) _audio.Move();
        RefreshTrainingMenu();
    }
}
