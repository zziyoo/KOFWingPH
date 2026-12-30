using System.Globalization;
using Godot;
using NewKOF.BattleCore;
using NewKOF.BattleCore.Match;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private const int MatchesPerPage = 7;
    private static string MatchDirectory => ProjectSettings.GlobalizePath("user://match_replays");
    private bool _matchArmed, _matchSaved;
    private string? _matchError;
    private string[] _matchFiles = [];
    private int _matchIndex;
    private Label? _matchBar;
    private (int P1, int P2, int Stage)? _beforePlayback;

    private static bool FileFailure(Exception e) =>
        e is IOException or UnauthorizedAccessException or InvalidDataException;

    private void AddMatchButton(Control parent, string key, Key shortcut, int x, int y, int width,
        Action action, bool active = false)
    {
        var box = new Panel { Position = new(x, y), Size = new(width, 36) };
        box.AddThemeStyleboxOverride("panel", GameUi.PanelStyle(GameUi.Panel,
            active ? GameUi.Gold : GameUi.Cyan, 6, 1, 0));
        parent.AddChild(box);
        var label = AddLabel(box, (_bindings.IsBound(shortcut) ? "" : shortcut + "   ") + L10n.T(key),
            new(4, 0), new(width - 8, 36), 17, _bold, active ? GameUi.Gold : GameUi.Cyan,
            HorizontalAlignment.Center);
        label.MouseFilter = MouseFilterEnum.Ignore;
        OnMoveClick(box, action);
    }

    private bool MatchShortcut(InputEventKey key)
    {
        if (_screen == Screen.Battle && _battle is { IsMatchPlayback: true } replay)
        {
            if (key.Pressed && !key.Echo)
            {
                if (key.Keycode == Key.Escape) OpenMatchReplays();
                else
                {
                    replay.ControlPlayback(key.Keycode);
                    if (key.Keycode == Key.Home)
                    {
                        _playedEvents.Clear();
                        _hud.HideBanner();
                    }
                }
            }
            return true;
        }
        if (_screen == Screen.MainMenu && key.Keycode == Key.F11 && !_bindings.IsBound(Key.F11))
        {
            if (key.Pressed && !key.Echo) OpenMatchReplays();
            return true;
        }
        if (_mode == MatchMode.Duel && key.Keycode == Key.F7 &&
            _screen is Screen.StageSelect or Screen.Results && !_bindings.IsBound(Key.F7))
        {
            if (key.Pressed && !key.Echo)
            {
                if (_screen == Screen.StageSelect) ToggleMatchRecording();
                else SaveMatch();
            }
            return true;
        }
        return false;
    }

    private void ToggleMatchRecording()
    {
        _matchArmed = !_matchArmed;
        _audio.Move();
        Rebuild();
    }

    private void SaveMatch()
    {
        if (_matchSaved || _battle is not { IsMatchPlayback: false, FinalRecording: { } data }) return;
        try
        {
            data.Save(MatchDirectory);
            _matchSaved = true;
            _matchError = null;
            _audio.Confirm();
        }
        catch (Exception e) when (FileFailure(e)) { _matchError = "replays.saveError"; }
        Rebuild();
    }

    private void OpenMatchReplays(string? error = null)
    {
        if (_beforePlayback is { } saved)
        {
            FreeBattle();
            (_p1Index, _p2Index, _stageIndex) = saved;
            _beforePlayback = null;
            _audio.PlayBgm("res://data/audio/bgm/menu.mp3");
        }
        _matchError = error;
        _menu.ReleaseAll();
        try { _matchFiles = LocalMatchFile.List(MatchDirectory); }
        catch (Exception e) when (FileFailure(e))
        {
            _matchFiles = [];
            _matchError = "replays.invalid";
        }
        _matchIndex = Math.Clamp(_matchIndex, 0, Math.Max(0, _matchFiles.Length - 1));
        Go(Screen.MatchReplays);
    }

    private void MoveMatchCursor(int direction)
    {
        if (_matchFiles.Length == 0) return;
        _matchIndex = Wrap(_matchIndex + direction, _matchFiles.Length);
        _matchError = null;
        _audio.Move();
        Rebuild();
    }

    private static int IndexOfId<T>(IReadOnlyList<T> entries, Func<T, bool> matches)
    {
        for (int i = 0; i < entries.Count; i++)
            if (matches(entries[i])) return i;
        throw new InvalidDataException("Replay entry is unavailable.");
    }

    private void PlayMatch()
    {
        if (_matchFiles.Length == 0) return;
        try
        {
            var file = LocalMatchFile.Load(MatchDirectory, _matchFiles[_matchIndex]);
            var p1 = IndexOfId(Selectable, f => f.FighterId == file.Header.Player1);
            var p2 = IndexOfId(Selectable, f => f.FighterId == file.Header.Player2);
            var stage = IndexOfId(_versusStages, s => s.StageId == file.Header.Stage);
            _beforePlayback = (_p1Index, _p2Index, _stageIndex);
            (_p1Index, _p2Index, _stageIndex) = (p1, p2, stage);
            _matchError = null;
            _menu.ReleaseAll();
            StartBattle(file);
        }
        catch (Exception e) when (FileFailure(e)) { OpenMatchReplays("replays.invalid"); }
    }

    private static string MatchDisplayName(string name)
    {
        if (name.Length > 23 && DateTime.TryParseExact(name[..23], "yyyyMMdd-HHmmss-fffffff",
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out DateTime utc))
            return utc.ToLocalTime().ToString("yyyy-MM-dd  HH:mm:ss", CultureInfo.InvariantCulture);
        return System.IO.Path.GetFileNameWithoutExtension(name);
    }

    private void BuildMatchReplays()
    {
        _backdrop.Dimmed = true;
        AddCentered(L10n.T("replays.title"), 34, 42, _extra);
        AddCentered(L10n.T("replays.subtitle"), 98, 17, _bold, GameUi.Muted);
        int first = _matchIndex / MatchesPerPage * MatchesPerPage;
        string detail = "";
        if (_matchFiles.Length == 0) AddCentered(L10n.T("replays.empty"), 310, 22, _bold);
        for (int i = first; i < Math.Min(first + MatchesPerPage, _matchFiles.Length); i++)
        {
            bool selected = i == _matchIndex;
            var row = AddPanel(new Rect2(80, 155 + (i - first) * 61, 1120, 54),
                selected ? new Color("#23304a") : GameUi.Panel, selected ? GameUi.Gold : GameUi.Panel, 6);
            string name = _matchFiles[i];
            string pairing, rules;
            try
            {
                var h = LocalMatchFile.Preview(MatchDirectory, name);
                string Fighter(string id)
                {
                    var entry = Selectable[IndexOfId(Selectable, f => f.FighterId == id)];
                    return entry.LocalName + " · " + L10n.ModeName(entry.Mode);
                }
                pairing = Fighter(h.Player1) + "    vs    " + Fighter(h.Player2);
                rules = string.Format(L10n.T("menu.firstTo"), h.Wins, h.Seconds);
                var stage = _versusStages[IndexOfId(_versusStages, s => s.StageId == h.Stage)];
                if (selected)
                    detail = $"     ·     {L10n.StageName(stage.StageId, stage.DisplayName)}     ·     " +
                        $"v{LocalMatchFile.Schema}   ·   Core {BattleCoreInfo.CoreVersion}   ·   " +
                        $"{BattleCoreInfo.LogicFrameRate} Hz   ·   {L10n.T("replays.seed")} {h.DamageSeed}";
            }
            catch (Exception e) when (FileFailure(e))
            {
                pairing = L10n.T("replays.unavailable");
                rules = "";
            }
            MoveCell(row, MatchDisplayName(name), 18, 0, 245, 54, 18, selected ? GameUi.Gold : GameUi.Muted, false);
            MoveCell(row, pairing, 268, 0, 582, 54, 19, GameUi.Text);
            MoveCell(row, rules, 856, 0, 244, 54, 16, GameUi.Cyan);
            int index = i;
            OnMoveClick(row, () => { _matchIndex = index; PlayMatch(); });
        }
        if (_matchError is not null) AddCentered(L10n.T(_matchError), 594, 18, _bold, GameUi.Gold);
        else if (_matchFiles.Length != 0)
            AddCentered($"{_matchIndex + 1} / {_matchFiles.Length}{detail}", 594, 17, _bold, GameUi.Muted);
        AddCentered(L10n.T("replays.listHelp"), 653, 18, _bold, GameUi.Cyan);
    }

    private void AttachMatchBar(BattleScene scene)
    {
        bool playing = scene.IsMatchPlayback;
        _matchBar = AddLabel(_hud, playing ? "" : L10n.T("replays.recording"),
            playing ? new(24, 644) : new(545, 664), playing ? new(1232, 58) : new(190, 32),
            17, _bold, GameUi.Gold, HorizontalAlignment.Center);
        _matchBar.AddThemeStyleboxOverride("normal", GameUi.PanelStyle(GameUi.Panel, null, 6, 0, 0));
    }

    private void TickMatchPlayback(BattleScene battle)
    {
        if (battle.LocalMatchError)
        {
            OpenMatchReplays(battle.ReplayConfigMismatch ? "replays.configMismatch" : "replays.invalid");
            return;
        }
        if (battle.CheckingMatch)
        {
            _matchBar!.Text = $"{L10n.T("replays.check")}   {battle.ReplayPosition} / {battle.ReplayLength}";
            return;
        }
        var state = battle.CurrentMatchState;
        _hud.UpdateDuel(state, battle.CurrentBattleState);
        bool end = state.Phase == MatchPhase.MatchFinished;
        if (end)
            _hud.ShowBanner(L10n.T(state.Outcome switch
            {
                MatchOutcome.P1Win => "result.p1win",
                MatchOutcome.P2Win => "result.p2win",
                _ => "result.draw"
            }), string.Format(L10n.T("hud.finalScore"), state.P1Wins, state.P2Wins), GameUi.Gold);
        else if (state.Phase == MatchPhase.BetweenRounds)
            _hud.ShowBanner(RoundCall(state.CurrentRoundReason), WinnerLine(state.CurrentRoundOutcome), GameUi.Accent);
        else _hud.HideBanner();
        string label = L10n.T(end ? "replays.end" : battle.ManagedPaused ? "replays.paused" : "replays.playing");
        string progress = $"{label}    {battle.PlaybackSpeed}×    R{state.RoundNumber}    " +
            $"{battle.ReplayPosition} / {battle.ReplayLength}    {L10n.StageName(Stage.StageId, Stage.DisplayName)}";
        _matchBar!.Text = progress + "\n" + L10n.T(end ? "replays.endHelp" : "replays.controls");
    }
}
