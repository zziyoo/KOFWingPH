using Godot;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private static readonly double[] ReviewSpeeds = [0.25, 0.5, 1, 2];
    private ReviewPanel? _review;
    private sealed class ReviewPanel(TrainingReplay log, bool fromMenu)
    {
        internal TrainingReplay Log => log;
        internal bool FromMenu => fromMenu;
        internal int Index = -1, Speed = 2;
        internal double Budget;
        internal bool Playing, Verified;
        internal Control Arena = null!;
        internal BattleScene.TrainingPreview Preview = null!;
        internal TrainingReviewRail Rail = null!;
        internal TrainingFrameMeter Meter = null!;
        internal Label Header = null!, Event = null!, Play = null!, Rate = null!, Boxes = null!;
        internal readonly Label[] Names = new Label[2], Inputs = new Label[2], Stats = new Label[2];
        internal readonly Label[,] Values = new Label[2, 4];
    }

    private static string ReviewText(string key) => L10n.T("review." + key);

    private void OpenReview(int? logicFrame = null)
    {
        if (_review is not null || _battle?.Replay is not { Count: > 0 } log || LessonsOpen || _introActive ||
            _trainingMoveList || _pauseOpen && !_trainingMenu) return;
        _review = new ReviewPanel(log, _trainingMenu);
        if (!_pauseOpen)
        {
            _pauseOpen = true;
            _battle.OpenManagedPauseMenu();
        }
        _trainingMenu = false;
        _menu.ResetLatches();
        _hud.Visible = false;
        _ui.Visible = true;
        ClearUi();
        BuildReview(_review);
        SeekReview((logicFrame ?? log[log.Count - 1].Frame.LogicFrame) - log[0].Frame.LogicFrame);
        GD.Print($"[TrainingReview] open count={log.Count} live={_battle.CurrentLogicFrame}");
    }

    private void CloseReview()
    {
        if (_review is not { } view) return;
        _review = null;
        _menu.ResetLatches();
        ClearUi();
        if (view.FromMenu)
        {
            _trainingMenu = true;
            BuildTrainingMenu();
        }
        else
        {
            _ui.Visible = false;
            _hud.Visible = true;
            ClosePause();
        }
        GD.Print($"[TrainingReview] close live={_battle?.CurrentLogicFrame}");
    }

    private bool HandleReviewShortcut(InputEventKey key)
    {
        if (key.Keycode is not (Key.F12 or Key.F10 or Key.F3 or Key.F2 or Key.Space or Key.Home or
            Key.End or Key.Pageup or Key.Pagedown)) return false;
        if (!key.Pressed || key.Echo || _review is not { } view) return true;
        switch (key.Keycode)
        {
            case Key.F12: CloseReview(); break;
            case Key.F10: SeekReview(view.Index + 1); break;
            case Key.Space or Key.F3: ToggleReview(); break;
            case Key.F2: ToggleReviewBoxes(); break;
            case Key.Home: SeekReview(0); break;
            case Key.End: SeekReview(view.Log.Count - 1); break;
            case Key.Pageup: FindContact(-1); break;
            case Key.Pagedown: FindContact(1); break;
        }
        return true;
    }

    private void HandleReviewInput(MenuInput input)
    {
        if (_review is not { } view) return;
        switch (input.Command)
        {
            case MenuCommand.Pause or MenuCommand.Back: CloseReview(); break;
            case MenuCommand.Confirm: ToggleReview(); break;
            case MenuCommand.Left: SeekReview(view.Index - 1); break;
            case MenuCommand.Right: SeekReview(view.Index + 1); break;
            case MenuCommand.Up: ChangeReviewSpeed(1); break;
            case MenuCommand.Down: ChangeReviewSpeed(-1); break;
        }
    }

    private void TickReview(double delta)
    {
        if (_review is not { Playing: true } view) return;
        view.Budget += Math.Min(delta, .1) * ReviewSpeeds[view.Speed] / FixedStepScheduler.FixedStepSeconds;
        while (view.Budget >= 1 && view.Playing)
        {
            view.Budget--;
            SeekReview(view.Index + 1, playing: true);
        }
    }

    private void ToggleReview()
    {
        if (_review is not { } view) return;
        if (view.Index == view.Log.Count - 1) SeekReview(0);
        view.Playing = view.Verified && !view.Playing && view.Log.Count > 1;
        view.Budget = 0;
        UpdateReviewButtons(view);
    }

    private void ChangeReviewSpeed(int delta)
    {
        if (_review is not { } view) return;
        view.Speed = Math.Clamp(view.Speed + delta, 0, ReviewSpeeds.Length - 1);
        UpdateReviewButtons(view);
    }

    private void ToggleReviewBoxes()
    {
        if (_review is not { } view) return;
        view.Preview.Boxes = !view.Preview.Boxes;
        UpdateReviewButtons(view);
    }

    private static void UpdateReviewButtons(ReviewPanel view)
    {
        view.Play.Text = ReviewText(view.Playing ? "pause" : "play");
        view.Rate.Text = $"{ReviewSpeeds[view.Speed]:0.##} ×";
        view.Boxes.Text = $"{ReviewText("boxes")}   {L10n.T(view.Preview.Boxes ? "on" : "off")}";
    }

    private void FindContact(int direction)
    {
        if (_review is not { } view) return;
        for (int i = view.Index + direction; i >= 0 && i < view.Log.Count; i += direction)
        {
            var row = view.Log[i].Meter;
            if (!row.P1.Has(MeterMark.Contact) && !row.P2.Has(MeterMark.Contact)) continue;
            SeekReview(i);
            return;
        }
        SeekReview(direction < 0 ? 0 : view.Log.Count - 1);
    }

    private void SeekReview(int index, bool playing = false)
    {
        if (_review is not { } view) return;
        var log = view.Log;
        index = Math.Clamp(index, 0, log.Count - 1);
        view.Playing = playing && index < log.Count - 1;
        if (!view.Playing) view.Budget = 0;
        UpdateReviewButtons(view);
        if (view.Index == index) return;
        view.Index = index;
        view.Rail.Select(index);
        view.Header.Text = $"F{log[index].Frame.LogicFrame}     /     F{log[log.Count - 1].Frame.LogicFrame}";
        view.Verified = log.TryReplay(index, out var frame);
        view.Arena.Visible = view.Meter.Visible = view.Verified;
        if (!view.Verified)
        {
            view.Playing = false;
            UpdateReviewButtons(view);
            foreach (var label in view.Values) label.Text = "—";
            foreach (var label in view.Names.Concat(view.Inputs).Concat(view.Stats)) label.Text = "";
            view.Event.Text = ReviewText("failed");
            return;
        }
        view.Preview.Show(log, index, frame);
        view.Meter.ShowReplay(log, index);
        for (int seat = 0; seat < 2; seat++) ShowReviewSeat(view, seat, frame);
        var contacts = frame.Events.Where(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked
            or BattleEventType.ThrowHit or BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked)
            .Select(e => $"P{e.SourceFighterId + 1}  {ReviewText(e.Type.ToString())}");
        view.Event.Text = string.Join("   ·   ", contacts);
        if (view.Event.Text.Length == 0) view.Event.Text = ReviewText("verified");
        FitReviewText(view.Event, 19);
    }

    private void ShowReviewSeat(ReviewPanel view, int seat, PresentationFrame frame)
    {
        int i = view.Index;
        var log = view.Log;
        var actor = frame.StateAfter.Fighter(seat);
        var definition = _battle!.CurrentActiveRoster!.Fighter(seat);
        var cell = log[i].Meter.Side(seat);
        // Keep the previous action available after it ends. Its title explicitly
        // distinguishes it from this frame's state and input.
        int sample = i;
        while (sample > 0 && !log[sample].Frame.StateAfter.Fighter(seat).IsInMove) sample--;
        var moveId = log[sample].Frame.StateAfter.Fighter(seat).MoveId;
        var move = moveId is null ? null : definition.FindMoveById(moveId);
        string last = sample != i && move is not null ? ReviewText("last") + " " : "";
        string name = move is null ? L10n.T("phase." + actor.LogicState) : DisplayMoveName(definition, move);
        var title = view.Names[seat];
        title.Text = $"P{seat + 1}    {last}{name}";
        FitReviewText(title, 21);
        view.Stats[seat].Text = $"{TrainingFrameMeter.PhaseLabel(cell)}  {cell.Run}F    ·    HP {actor.Health}    ·    " +
            $"{L10n.T("train.power")} {actor.Power}    ·    {L10n.T("train.stun")} {TrainingStunText(actor)}";
        FitReviewText(view.Stats[seat], 16);
        var bits = log[i].Input.ForPlayer(seat);
        int first = i;
        while (first > 0 && log[first - 1].Input.ForPlayer(seat) == bits) first--;
        string lowerBound = first == 0 && log.Count == TrainingReplay.Capacity ? "≥" : "";
        view.Inputs[seat].Text = $"{InputSymbols(bits)}  × {lowerBound}{i - first + 1}F";
        FitReviewText(view.Inputs[seat], 18);
        var counts = log.ObservedMove(sample, seat);
        view.Values[seat, 0].Text = counts?.Startup.ToString() ?? "—";
        view.Values[seat, 1].Text = counts?.Active.ToString() ?? "—";
        view.Values[seat, 2].Text = counts?.Recovery.ToString() ?? "—";
        view.Values[seat, 3].Text = AdvantageText(seat == 0 ? log[i].AdvantageP1 : -log[i].AdvantageP1);
    }

    private static void FitReviewText(Label label, int size)
    {
        Font font = label.GetThemeFont("font");
        while (size > 13 && font.GetStringSize(label.Text, HorizontalAlignment.Left, -1, size).X > label.Size.X) size--;
        if (label.GetThemeFontSize("font_size") != size) label.AddThemeFontSizeOverride("font_size", size);
    }

    private void BuildReview(ReviewPanel view)
    {
        var screen = MoveRect(_ui, 0, 0, 1280, 720, "090f1b");
        screen.MouseFilter = MouseFilterEnum.Stop;
        screen.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } mouse) return;
            if (mouse.ButtonIndex == MouseButton.Right) CloseReview();
            if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                SeekReview(view.Index + (mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1));
        };
        MoveRect(screen, 32, 24, 5, 36, "e23b3b");
        MoveCell(screen, ReviewText("title"), 50, 9, 282, 62, 33, GameUi.Text, false, _extra);
        view.Header = MoveCell(screen, "", 332, 13, 276, 54, 23, GameUi.Gold, false);
        view.Event = MoveCell(screen, "", 594, 15, 476, 50, 19, GameUi.Cyan);
        Button(1084, 20, 164, ReviewText("return"), CloseReview);
        var arena = view.Arena = MoveRect(screen, 32, 82, 735, 341, "142035");
        arena.ClipContents = true;
        for (int x = 7; x < 735; x += 40) MoveRect(arena, x, 0, 1, 341, "1e2e47");
        for (int y = 18; y < 298; y += 40) MoveRect(arena, 0, y, 735, 1, "1e2e47");
        MoveRect(arena, 0, 298, 735, 43, "101928");
        MoveRect(arena, 0, 298, 735, 2, "4b6380");
        view.Preview = new BattleScene.TrainingPreview(_battle!, arena);
        for (int seat = 0; seat < 2; seat++)
        {
            var card = MoveRect(screen, 783, 82 + 177 * seat, 465, 164, "141e30");
            var color = seat == 0 ? GameUi.Cyan : GameUi.Gold;
            MoveRect(card, 0, 0, 3, 164, seat == 0 ? "6fe3ff" : "f4c542");
            view.Names[seat] = MoveCell(card, "", 18, 6, 275, 36, 21, color, false, _extra);
            view.Inputs[seat] = MoveCell(card, "", 294, 6, 160, 36, 18, GameUi.Text);
            view.Stats[seat] = MoveCell(card, "", 18, 42, 437, 32, 16, GameUi.Text, false);
            MoveRect(card, 16, 80, 432, 1, "304158");
            string[] columns = ["meter.start", "meter.active", "meter.recovery", "meter.advantage"];
            for (int col = 0; col < 4; col++)
            {
                int x = 14 + 110 * col;
                MoveCell(card, L10n.T(columns[col]), x, 85, 106, 32, 16, GameUi.Muted);
                view.Values[seat, col] = MoveCell(card, "", x, 114, 106, 40, 24, col == 3 ? color : GameUi.Text);
            }
        }
        MoveCell(screen, ReviewText("rail"), 32, 428, 675, 42, 16, GameUi.Muted, false);
        MoveCell(screen, ReviewText("counts"), 730, 428, 518, 42, 16, GameUi.Muted);
        MoveCell(screen, "P1", 30, 474, 62, 24, 15, GameUi.Cyan);
        MoveCell(screen, "P2", 30, 498, 62, 24, 15, GameUi.Gold);
        MoveCell(screen, $"{view.Log.Count}F", 1186, 474, 68, 50, 16, GameUi.Text);
        view.Rail = new TrainingReviewRail(view.Log, index => SeekReview(index));
        screen.AddChild(view.Rail);
        view.Meter = new TrainingFrameMeter(_bold)
        {
            Position = new(12, 539), SelectableFrames = true,
            FrameSelected = frame => SeekReview(frame - view.Log[0].Frame.LogicFrame)
        };
        screen.AddChild(view.Meter);
        Button(32, 622, 172, ReviewText("prev"), () => FindContact(-1));
        Button(212, 622, 120, "◀   1F", () => SeekReview(view.Index - 1));
        view.Play = Button(340, 622, 160, "", ToggleReview, true);
        Button(508, 622, 120, "1F   ▶", () => SeekReview(view.Index + 1));
        Button(636, 622, 172, ReviewText("next"), () => FindContact(1));
        Button(824, 622, 44, "−", () => ChangeReviewSpeed(-1));
        view.Rate = MoveCell(screen, "", 868, 622, 98, 40, 18, GameUi.Text);
        Button(966, 622, 44, "+", () => ChangeReviewSpeed(1));
        view.Boxes = Button(1026, 622, 222, "", ToggleReviewBoxes);
        MoveCell(screen, ReviewText("help"), 26, 669, 1228, 38, 17, GameUi.Muted);

        Label Button(int x, int y, int width, string caption, Action action, bool primary = false)
        {
            var bg = MoveRect(screen, x, y, width, 40, primary ? "f4c542" : "23334d");
            OnMoveClick(bg, action);
            return MoveCell(bg, caption, 2, 0, width - 4, 40, 17, primary ? GameUi.Ink : GameUi.Text);
        }
    }
}
