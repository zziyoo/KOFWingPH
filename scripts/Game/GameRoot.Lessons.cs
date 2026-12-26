using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private bool LessonsOpen { get; set; }
    private bool LessonRunning => _attempt is not null;
    private LessonAttempt? _attempt;
    private TrainingLesson[] _courses = [];
    private TrainingLesson[] _lessonPage = [];
    private int _lessonCategory;
    private int _lessonIndex;
    private bool _previousFramePause;
    private bool _lessonAudit;
    private Label _lessonStatus = null!;
    private Label _lessonRecognized = null!;
    private Label _lessonTimer = null!;
    private ColorRect _lessonRecent = null!;
    private int _lastInputFrame;

    private void OpenLessons()
    {
        if (_battle?.CurrentActiveRoster is not { } roster || !_trainingMenu) return;
        LessonsOpen = true;
        _trainingMenu = false;
        _previousFramePause = _battle.FramePaused;
        _hud.ShowPause(false);
        _lessonAudit = OS.GetCmdlineUserArgs().Contains("--ui-flow-audit");
        var entry = _roster.Get(roster.Fighter(0).FighterId);
        const string file = "res://data/training/lessons.json";
        _courses = [];
        if (Godot.FileAccess.FileExists(file))
        {
            try
            {
                _courses = TrainingLesson.Load(Godot.FileAccess.GetFileAsString(file),
                    entry.FighterId, entry.Mode, MoveListFor(0));
            }
            catch (JsonException e)
            {
                GD.PushWarning($"Cannot load {file}: {e.Message}");
            }
        }
        GD.Print($"[Lesson] open fighter={entry.FighterId} mode={entry.Mode} count={_courses.Length}");
        SelectLessonPage(0);
        _audio.Confirm();
    }

    private void SelectLessonPage(int category)
    {
        var groups = TrainingLesson.Categories;
        _lessonCategory = (category + groups.Length) % groups.Length;
        _lessonPage = _courses.Where(c => c.Category == groups[_lessonCategory]).ToArray();
        SelectLesson(0);
    }

    private void SelectLesson(int index)
    {
        _lessonIndex = Math.Clamp(index, 0, Math.Max(0, _lessonPage.Length - 1));
        ClearUi();
        BuildLessonList();
    }

    private void StartLesson(bool demo)
    {
        if (_battle is null || _lessonPage.Length == 0) return;
        var course = _lessonPage[_lessonIndex];
        _attempt = new LessonAttempt(course, demo);
        // Rebinding the round creates a new input source. Attach only after
        // reset so playback and retries each begin at logic frame zero.
        _battle.ResetTrainingPositions(3);
        _battle.FramePaused = false;
        ResumeTrainingAfterReset();
        _battle.LessonInput = _attempt.Prepare;
        _battle.LessonObserved = ObserveLesson;
        _pauseOpen = false;
        _hud.Visible = true;
        ClearUi();
        BuildLessonHud(course, demo);
        UpdateLessonHud();
        _audio.Confirm();
        GD.Print($"[Lesson] begin id={course.Id} demo={demo}");
    }

    private void ObserveLesson(PresentationFrame frame, FrameInput input)
    {
        if (_attempt is not { Result: LessonResult.Active } attempt) return;
        int completed = attempt.Completed;
        string? lastMove = attempt.LastMove;
        InputBits previous = attempt.LastInput;
        attempt.Observe(frame, input);
        if (_lessonAudit && (lastMove != attempt.LastMove || completed != attempt.Completed ||
                previous != input.Player1 || attempt.Result != LessonResult.Active))
            GD.Print($"[Lesson] step id={attempt.Lesson.Id} demo={attempt.IsDemo} frame={frame.LogicFrame} " +
                $"bits={(int)input.Player1} move={attempt.LastMove ?? "-"} done={attempt.Completed} " +
                $"combo={frame.StateAfter.Fighter(1).Combo.Count} result={attempt.Result}");
    }

    private void CloseLessonSession()
    {
        if (_battle is not null)
        {
            _battle.LessonObserved = null;
            _battle.LessonInput = null;
        }
        _attempt = null;
        LessonsOpen = false;
        _courses = _lessonPage = [];
    }

    private void LeaveLesson()
    {
        if (_battle is null) return;
        if (LessonRunning)
        {
            _battle.LessonObserved = null;
            _battle.LessonInput = null;
            _attempt = null;
            _battle.ResetTrainingPositions(_trainingSpot);
            _battle.SetTrainingPower(_trainingPowerP1, _trainingPowerP2);
            ResumeTrainingAfterReset();
            _battle.FramePaused = _previousFramePause;
            _battle.OpenManagedPauseMenu();
            _pauseOpen = true;
            _hud.Visible = false;
            SelectLesson(_lessonIndex);
            GD.Print("[Lesson] list");
        }
        else
        {
            CloseLessonSession();
            _trainingMenu = true;
            ClearUi();
            BuildTrainingMenu();
            GD.Print("[Lesson] back");
        }
        _audio.Back();
    }

    private bool HandleLessonShortcut(InputEventKey key)
    {
        if (key.Keycode is not (Key.F4 or Key.F5)) return false;
        if (key.Pressed && !key.Echo) StartLesson(key.Keycode == Key.F4);
        return true;
    }

    private void HandleLessonInput(MenuInput input)
    {
        if (input.Command is MenuCommand.Back or MenuCommand.Pause) LeaveLesson();
        else if (!LessonRunning)
        {
            switch (input.Command)
            {
                case MenuCommand.Up: SelectLesson(_lessonIndex - 1); break;
                case MenuCommand.Down: SelectLesson(_lessonIndex + 1); break;
                case MenuCommand.Left: SelectLessonPage(_lessonCategory - 1); break;
                case MenuCommand.Right: SelectLessonPage(_lessonCategory + 1); break;
                case MenuCommand.Confirm: StartLesson(false); break;
            }
        }
    }

    private void LessonButton(Control parent, string key, int x, int y, int width, Action action, bool primary = false)
    {
        var button = MoveRect(parent, x, y, width, 38, primary ? "f4c542" : "27334a");
        MoveCell(button, L10n.T("lesson." + key), 4, 0, width - 8, 38, 17, primary ? GameUi.Ink : GameUi.Text);
        OnMoveClick(button, action);
    }

    private static string LessonTitle(TrainingLesson lesson) =>
        L10n.T("lesson." + lesson.Id, lesson.Steps[0].Entry.Name);

    private static string LessonHint(TrainingLesson lesson) =>
        L10n.T("lesson." + lesson.Id + ".hint", string.Join(" › ", lesson.Steps.Select(r => r.Entry.Name)));

    private static string LessonNotation(TrainingLesson lesson) =>
        string.Join(" · ", lesson.Steps.Select(r => r.Entry.Notation));

    private void BuildLessonList()
    {
        var bg = MoveRect(_ui, 0, 0, 1280, 720, "090e19eb");
        bg.MouseFilter = MouseFilterEnum.Stop;
        bg.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } mouse) return;
            if (mouse.ButtonIndex == MouseButton.Right) LeaveLesson();
            else if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                SelectLesson(_lessonIndex + (mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1));
        };
        var panel = MoveRect(bg, 108, 91, 1064, 538, "111929");
        MoveCell(panel, L10n.T("lesson.title"), 30, 12, 456, 60, 31, GameUi.Gold, false, _extra);
        MoveCell(panel, $"P1   {P1Entry.LocalName}  ·  {L10n.ModeName(P1Entry.Mode)}",
            720, 20, 320, 44, 21, GameUi.Text);

        for (int i = 0; i < TrainingLesson.Categories.Length; i++)
        {
            int category = i;
            bool active = category == _lessonCategory;
            var tab = MoveRect(panel, 26 + i * 339, 88, 334, 50, active ? "332d20" : "1e2b41");
            MoveCell(tab, L10n.T("lesson." + TrainingLesson.Categories[i]),
                0, 0, 334, 48, 20, active ? GameUi.Gold : GameUi.Text);
            if (active) MoveRect(tab, 0, 47, 334, 3, "f4c542");
            OnMoveClick(tab, () => SelectLessonPage(category));
        }

        LessonButton(panel, "back", 848, 477, 190, LeaveLesson);
        MoveCell(panel, L10n.T("lesson.nav"), 28, 476, 764, 42, 17, GameUi.Muted, false);
        MoveRect(panel, 26, 457, 1012, 1, "36435b");
        if (_lessonPage.Length == 0)
        {
            MoveCell(panel, L10n.T("lesson.empty"), 32, 235, 1000, 62, 27, GameUi.Text);
            MoveCell(panel, L10n.T("lesson.emptyHint"), 32, 300, 1000, 46, 19, GameUi.Muted);
            return;
        }

        var selected = _lessonPage[_lessonIndex];
        MoveCell(panel, L10n.T("lesson.list"), 30, 155, 253, 38, 18, GameUi.Muted, false);
        MoveCell(panel, $"{_lessonIndex + 1} / {_lessonPage.Length}", 302, 155, 97, 38, 17, GameUi.Muted);
        int first = Math.Max(0, _lessonIndex - 3);
        for (int i = first; i < Math.Min(first + 4, _lessonPage.Length); i++)
        {
            int index = i;
            bool active = index == _lessonIndex;
            var row = MoveRect(panel, 26, 201 + (i - first) * 60, 374, 56, active ? "423620" : "192439");
            if (active) MoveRect(row, 0, 0, 4, 56, "f4c542");
            MoveCell(row, (i + 1).ToString("00"), 8, 0, 46, 56, 17, GameUi.Muted);
            MoveCell(row, LessonTitle(_lessonPage[i]), 60, 0, 305, 56, 20,
                active ? GameUi.Gold : GameUi.Text, false);
            OnMoveClick(row, () => SelectLesson(index));
        }

        var card = MoveRect(panel, 426, 162, 612, 273, "182337");
        MoveCell(card, LessonTitle(selected), 22, 7, 570, 45, 23, GameUi.Text, false);
        var notation = MoveRect(card, 20, 57, 572, 46, "101827");
        AddCommand(notation, LessonNotation(selected), 12, 548);
        var hint = MoveCell(card, LessonHint(selected), 22, 108, 568, 55, 18, GameUi.Text, false, _regular);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddLessonBindings(card);
        LessonButton(card, "demo", 22, 215, 270, () => StartLesson(true));
        LessonButton(card, "start", 302, 215, 288, () => StartLesson(false), true);
    }

    private void AddLessonBindings(Control card)
    {
        FightAction[] buttons = { FightAction.LightPunch, FightAction.LightKick, FightAction.HeavyPunch, FightAction.HeavyKick };
        for (int i = 0; i < buttons.Length; i++)
        {
            var slot = MoveRect(card, 22 + i * 144, 162, 136, 44, "202f46");
            AddCommand(slot, "ABCD"[i].ToString(), 8, 30);
            var binding = _bindings.P1Device == PlayerDevice.Keyboard
                ? KeyList(_bindings.Keys(0, buttons[i])) : string.Join(" / ", _bindings.PadButtons(0, buttons[i]));
            MoveCell(slot, binding.Length == 0 ? "—" : binding, 41, 0, 88, 44, 17, GameUi.Text);
        }
    }

    private void BuildLessonHud(TrainingLesson course, bool demo)
    {
        var target = MoveRect(_ui, 18, 142, 581, 142, "101827ed");
        MoveRect(target, 0, 0, 4, 142, "f4c542");
        MoveCell(target, LessonTitle(course), 18, 4, 388, 41, 22, GameUi.Gold, false);
        _lessonTimer = MoveCell(target, "", 410, 6, 161, 37, 17, GameUi.Muted);
        var notation = MoveRect(target, 17, 45, 548, 44, "1e2b41");
        AddCommand(notation, LessonNotation(course), 10, 528);
        var hint = MoveCell(target, LessonHint(course), 18, 89, 545, 51, 17, GameUi.Text, false, _regular);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        var feedback = MoveRect(_ui, 681, 142, 581, 142, "101827ed");
        _lessonStatus = MoveCell(feedback, "", 16, 4, 279, 41, 20, GameUi.Cyan, false);
        _lessonRecognized = MoveCell(feedback, "", 299, 4, 267, 41, 17, GameUi.Text);
        _lessonRecent = MoveRect(feedback, 16, 45, 549, 44, "1e2b41");
        _lastInputFrame = -1;
        LessonButton(feedback, "demo", 16, 96, 164, () => StartLesson(true));
        LessonButton(feedback, demo ? "practice" : "retry", 188, 96, 186, () => StartLesson(false), true);
        LessonButton(feedback, "listBack", 382, 96, 183, LeaveLesson);
    }

    private void UpdateLessonHud()
    {
        if (_attempt is not { } run) return;
        var result = run.Result;
        string statusKey = result switch
        {
            LessonResult.Complete => run.IsDemo ? "demoEnd" : "success",
            LessonResult.WrongMove => "wrong",
            LessonResult.Dropped => "drop",
            LessonResult.Timeout => "timeout",
            _ => run.IsDemo ? "playing" : "playingSelf"
        };
        string status = L10n.T("lesson." + statusKey);
        if (status != _lessonStatus.Text)
        {
            _lessonStatus.Text = status;
            _lessonStatus.AddThemeColorOverride("font_color", result switch
            {
                LessonResult.Complete => new Color("70e4ab"),
                LessonResult.Active => GameUi.Cyan,
                _ => new Color("ff9081")
            });
        }
        _lessonRecognized.Text = run.LastMove is null ? L10n.T("lesson.wait")
            : L10n.T("lesson.recognized") + "  " + L10n.MoveName(run.LastMove);
        string time = result == LessonResult.Active
            ? $"{(run.Lesson.LimitFrames - run.Elapsed + 59) / 60}s" : $"{run.Elapsed} F";
        _lessonTimer.Text = $"{run.Completed} / {run.Lesson.Steps.Length}    {time}";

        if (_lastInputFrame == run.LastInputFrame) return;
        _lastInputFrame = run.LastInputFrame;
        // Preserve complete chords. At minimum command scale 20 glyphs fit in 420 px.
        var tokens = run.Recent.Select(InputSymbols).ToArray();
        int first = 0;
        while (tokens.Length - first > 1 && string.Join("·", tokens, first, tokens.Length - first).Length > 20)
            first++;
        string history = string.Join("·", tokens, first, tokens.Length - first);
        foreach (Node child in _lessonRecent.GetChildren())
        {
            _lessonRecent.RemoveChild(child);
            child.QueueFree();
        }
        MoveCell(_lessonRecent, L10n.T("lesson.input"), 7, 0, 111, 44, 17, GameUi.Muted);
        MoveRect(_lessonRecent, 117, 8, 2, 28, "364966");
        if (history.Length != 0) AddCommand(_lessonRecent, history, 127, 420);
    }

    private static string InputSymbols(InputBits bits)
    {
        string text = BitsToken(bits).Replace("←↑", "↖").Replace("→↑", "↗")
            .Replace("←↓", "↙").Replace("→↓", "↘");
        return bits.HasFlag(InputBits.Taunt) ? text.Trim('·') + "T" : text;
    }
}
