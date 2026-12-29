using Godot;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private const int VisibleRecordings = 8;
    private TrainingRecordingLibrary? _recordingLibrary;
    private string[] _recordingNames = [];
    private int _recordingIndex; // 0 = save as, 1..N = load
    private LineEdit? _recordingName;
    private string _recordingStatus = "";

    private void ToggleRecordingLibrary()
    {
        if (!_trainingMenu || _battle?.CurrentActiveRoster is not { } roster) return;
        _recordingIndex = 0;
        _recordingStatus = "";
        _recordingNames = [];
        _menu.ResetLatches();
        if (_recordingLibrary is null)
        {
            _recordingLibrary = new TrainingRecordingLibrary(
                ProjectSettings.GlobalizePath(TrainingRecordingLibrary.UserDirectory),
                roster.Fighter(0).FighterId, roster.Fighter(1).FighterId);
            try { _recordingNames = _recordingLibrary.ListNames(); }
            catch (TrainingRecordingException e) { _recordingStatus = e.Reason; }
            _audio.Confirm();
        }
        else
        {
            _recordingLibrary = null;
            _audio.Back();
        }
        RefreshTrainingMenu();
    }

    private void HandleRecordingLibraryInput(MenuInput input)
    {
        if (input.Command is MenuCommand.Back or MenuCommand.Pause)
        {
            if (_recordingName is not null) CancelRecordingName();
            else ToggleRecordingLibrary();
        }
        else if (input.Command == MenuCommand.Confirm) ActivateRecording(_recordingIndex);
        else if (_recordingName is null && input.Command is MenuCommand.Up or MenuCommand.Down)
        {
            _recordingIndex = Wrap(_recordingIndex + (input.Command == MenuCommand.Up ? -1 : 1),
                _recordingNames.Length + 1);
            _recordingStatus = "";
            _audio.Move();
            RefreshTrainingMenu();
        }
    }

    private void CancelRecordingName()
    {
        _recordingName = null;
        _recordingStatus = "";
        _menu.ReleaseAll();
        _audio.Back();
        RefreshTrainingMenu();
    }

    private void ActivateRecording(int index)
    {
        if (_recordingLibrary is null || _battle?.TrainingDirector?.Recordings is not { } clips) return;
        _recordingIndex = index;
        _recordingStatus = "";
        try
        {
            if (index > 0)
            {
                _recordingLibrary.Load(_recordingNames[index - 1], clips);
                _recordingStatus = "loaded";
            }
            else if (_recordingName is { } field)
            {
                string name = field.Text.Trim(' ');
                _recordingLibrary.Save(name, clips);
                _recordingName = null;
                _menu.ReleaseAll();
                _recordingNames = _recordingLibrary.ListNames();
                _recordingIndex = Array.IndexOf(_recordingNames, name) + 1;
                _recordingStatus = "saved";
            }
            else if (clips.Current.Playing || clips.Current.Recording) _recordingStatus = "Busy";
            else if (!clips.Current.HasRecording) _recordingStatus = "Empty";
            else
            {
                _menu.ReleaseAll();
                _recordingName = new LineEdit
                {
                    Position = new(44, 211), Size = new(752, 54), MaxLength = 24,
                    Text = $"P2_{DateTime.Now:yyyyMMdd_HHmmss}", SelectAllOnFocus = true, CaretBlink = true
                };
                _recordingName.AddThemeFontOverride("font", _bold);
                _recordingName.AddThemeFontSizeOverride("font_size", 22);
                _recordingName.TextSubmitted += _ => ActivateRecording(0);
            }
        }
        catch (TrainingRecordingException e) { _recordingStatus = e.Reason; }
        if (_recordingStatus is "" or "loaded" or "saved") _audio.Confirm();
        else _audio.Back();
        RefreshTrainingMenu();
    }

    private void BuildRecordingLibrary()
    {
        if (_battle?.TrainingDirector?.Recordings is not { } clips) return;
        var panel = AddPanel(new Rect2(220, 32, 840, 656), new Color("0c111cfb"));
        bool naming = _recordingName is not null;
        MoveCell(panel, L10n.T("library.title"), 26, 12, 340, 46, 28, GameUi.Text, false, _extra);
        string slot = $"{L10n.T("practice.Slot")} {clips.SelectedSlot + 1}  ·  {clips.Current.FrameCount} f";
        MoveCell(panel, slot, 396, 16, 246, 38, 18, GameUi.Cyan);
        void Button(string key, int x, int y, Action action, bool primary = false)
        {
            var button = MoveRect(panel, x, y, 152, 40, primary ? "f4c542" : "23304a");
            MoveCell(button, L10n.T(key), 0, 0, 152, 40, 18, primary ? GameUi.Ink : GameUi.Text);
            OnMoveClick(button, action);
        }
        TrainingRule(panel, 24, 65, 792);
        string seats = $"P1   {P1Entry.LocalName} · {L10n.ModeName(P1Entry.Mode)}      /      " +
            $"P2   {P2Entry.LocalName} · {L10n.ModeName(P2Entry.Mode)}";
        MoveCell(panel, seats, 24, 70, 792, 38, 19, GameUi.Muted);
        if (_recordingName is { } field)
        {
            MoveCell(panel, L10n.T("library.name"), 44, 146, 752, 48, 22, GameUi.Gold, false);
            field.GetParent()?.RemoveChild(field); // Keep the attempted name on a rejected save.
            panel.AddChild(field);
            field.GrabFocus();
            field.SelectAll();
            MoveCell(panel, L10n.T("library.rules"), 44, 280, 752, 44, 18, GameUi.Muted, false);
            Button("palette.cancel", 480, 364, CancelRecordingName);
            Button("palette.save", 644, 364, () => ActivateRecording(0), true);
        }
        else
        {
            Button("library.back", 664, 15, ToggleRecordingLibrary);
            void Row(int index, int y, string name, string hint)
            {
                bool active = index == _recordingIndex;
                var row = MoveRect(panel, 24, y, 792, 42, active ? "46371e" : "152034");
                if (active) MoveCell(row, "▶", 6, 0, 32, 42, 16, GameUi.Gold);
                MoveCell(row, name, 42, 0, 572, 42, 20, active ? GameUi.Gold : GameUi.Text, false);
                MoveCell(row, hint, 620, 0, 158, 42, 17, active ? GameUi.Gold : GameUi.Muted);
                OnMoveClick(row, () => ActivateRecording(index));
            }
            Row(0, 116, L10n.T("library.save"), L10n.T("library.new"));
            MoveCell(panel, L10n.T("library.files"), 28, 162, 600, 38, 17, GameUi.Muted, false);
            int first = Math.Max(0, _recordingIndex - VisibleRecordings);
            int end = Math.Min(first + VisibleRecordings, _recordingNames.Length);
            if (end == 0) MoveCell(panel, L10n.T("library.none"), 24, 296, 792, 52, 20, GameUi.Muted);
            else MoveCell(panel, $"{first + 1}–{end} / {_recordingNames.Length}", 638, 162, 176, 38, 17, GameUi.Muted);
            for (int i = first; i < end; i++)
                Row(i + 1, 201 + 44 * (i - first), _recordingNames[i], L10n.T("library.load"));
        }
        string message = _recordingStatus == "" ? (naming ? "newOnly" : "scope") : _recordingStatus;
        Color color = _recordingStatus switch
        {
            "" => GameUi.Muted, "saved" or "loaded" => GameUi.Cyan, _ => GameUi.Gold
        };
        MoveCell(panel, L10n.T("library." + message), 24, 560, 792, 42, 18, color);
        TrainingRule(panel, 24, 605, 792);
        MoveCell(panel, L10n.T(naming ? "library.nameHelp" : "library.help"), 24, 606, 792, 44, 17, GameUi.Text);
        panel.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } mouse) return;
            if (mouse.ButtonIndex == MouseButton.Right)
                HandleRecordingLibraryInput(new MenuInput(MenuCommand.Back, -1));
            else if (!naming && mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                HandleRecordingLibraryInput(new MenuInput(mouse.ButtonIndex == MouseButton.WheelUp
                    ? MenuCommand.Up : MenuCommand.Down, -1));
        };
    }
}
