using Godot;
using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.Match;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    // The challenge owns two already-validated, immutable policies. A rematch cannot
    // silently pick up a different file, even if training finishes in the meantime.
    private sealed class LocalDuel(ModelPackage? p1, ModelPackage? p2, int recordSeat)
    {
        public ModelPackage? P1 { get; } = p1;
        public ModelPackage? P2 { get; } = p2;
        public int RecordSeat { get; } = recordSeat;
        public bool Recording { get; set; } = recordSeat >= 0;
        public int Played => _wins1 + _wins2 + _draws;
        private int _wins1, _wins2, _draws;

        public void Finish(MatchOutcome outcome)
        {
            switch (outcome)
            {
                case MatchOutcome.P1Win: _wins1++; break;
                case MatchOutcome.P2Win: _wins2++; break;
                case MatchOutcome.Draw: _draws++; break;
            }
        }

        public string Score => string.Format(L10n.T("nkai.score"), Played,
            _wins1, (double)_wins1 / Math.Max(1, Played), _wins2,
            (double)_wins2 / Math.Max(1, Played), _draws);
    }

    private LocalDuel? _localDuel;
    private LocalRecorder? _recorder;
    private bool _recordingFailed;
    private string RecordDirectory => ArgString("--nkai-record-dir") ?? @"D:\KOF-M\lab\records";

    private bool OpenLocalAi(string[] args)
    {
        if (!GameBoot.IsLocalAi(args))
            return false;

        _stageIndex = DefaultStageIndex(_versusStages, "wing-twin-dragon-tower");
        string? fighter = ArgString("--nkai-fighter");
        int index = fighter == null ? 0 : Selectable.ToList().FindIndex(f => f.FighterId == fighter);
        string? p1 = ArgString("--nkai-p1"), p2 = ArgString("--nkai-p2");
        int recordSeat = ArgString("--nkai-record") switch
        {
            null or "off" => -1, "p1" => 0, "p2" => 1, _ => -2
        };
        bool conflicting = args.Where(a => a.StartsWith("--nkai-", StringComparison.Ordinal))
            .GroupBy(a => a.Split('=', 2)[0]).Any(g => g.Count() > 1);
        string? error = index < 0 ? L10n.T("nkai.incompatible")
            : conflicting ? L10n.T("nkai.duplicate")
            : recordSeat == -2 ? L10n.T("nkai.consent") : null;
        if (error == null && (p1 != null || p2 != null || recordSeat >= 0))
            error = TryChallenge(index, p1, p2, recordSeat);
        else if (error == null)
        {
            _p1Index = _p2Index = index;
            ShowLocalAi();
        }
        if (error != null)
        {
            GD.Print($"[LocalAI] {error}");
            ShowLocalAi(error);
        }
        return true;
    }

    private static string LocalPath(string path)
    {
        string full = Path.GetFullPath(path);
        if (!full.StartsWith(@"D:\", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(L10n.T("nkai.drive"));
        return full;
    }

    private static bool LocalFileError(Exception error) => error is InvalidDataException or
        IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private string? TryChallenge(int index, string? path1, string? path2, int recordSeat)
    {
        if (OS.GetCmdlineUserArgs().Any(a => a.Split('=', 2)[0] is "--hp" or "--power"
            or "--p1-fighter-file" or "--p2-fighter-file" or "--ai-auto-next"))
            return L10n.T("nkai.debug");
        if (path1 == null && path2 == null && recordSeat == -1)
            return L10n.T("nkai.choose");
        var entry = Selectable[index];
        var args = OS.GetCmdlineUserArgs();
        if (BattleScene.UsesResearchReplayArgs() && !args.Contains("--player-recovery-rules"))
            return L10n.T("nkai.debug");
        RulesFingerprint? rules = null;
        ModelPackage? Read(string? path) => path == null ? null :
            ModelPackage.Load(LocalPath(path), entry.FighterId, entry.Mode, rules ??= RulesFingerprint.FromJson(
                entry.FighterJson, MugenSpriteVisual.ReadAutomaticAirTechFrames(entry.VisualId),
                args.Contains("--frozen-default-bindings") ? null : GameSettings.Current.ActionBufferFrames));
        bool rule = path2 == "rule";
        if ((recordSeat == 0 && path1 != null) || (recordSeat == 1 && path2 != null))
            return L10n.T("nkai.consent");

        try
        {
            if (recordSeat >= 0)
                LocalPath(RecordDirectory);
            _localDuel = new LocalDuel(Read(path1), rule ? null : Read(path2), recordSeat);
        }
        catch (Exception ex) when (LocalFileError(ex))
        {
            return L10n.T("nkai.incompatible") + " " +
                (ex is InvalidDataException ? ex.Message : L10n.T("nkai.unreadable"));
        }
        _p1Index = _p2Index = index;
        _mode = rule ? MatchMode.Cpu : MatchMode.Duel;
        StartVersus();
        return null;
    }

    private void BindLocalSeats(BattleScene scene)
    {
        LocalDuel duel = _localDuel!;
        scene.LocalP1 = duel.P1;
        scene.LocalP2 = duel.P2;
        scene.LocalMatchNumber = duel.Played;
        _recordingFailed = false;
        if (duel.RecordSeat >= 0)
        {
            try
            {
                _recorder = new LocalRecorder(LocalPath(RecordDirectory), duel.RecordSeat,
                    P1Entry.FighterId, P1Entry.Mode, Guid.NewGuid().ToString("N"))
                    { Enabled = duel.Recording };
            }
            catch (Exception ex) when (LocalFileError(ex))
            {
                _recordingFailed = true;
                duel.Recording = false;
                GD.Print($"[LocalAI] {L10n.T("nkai.failed")}");
            }
        }
        scene.Recorder = _recorder;
    }

    private void CloseRecording()
    {
        _recorder?.Dispose();
        if (_recorder?.Error != null && _localDuel != null)
            _localDuel.Recording = false;
        _recorder = null;
    }

    private void ToggleLocalRecording()
    {
        if (_localDuel == null || _recorder == null || _recordingFailed)
            return;
        _localDuel.Recording = _recorder.Enabled = !_recorder.Enabled;
        RefreshLocalHud();
    }

    private void RefreshLocalHud()
    {
        LocalDuel duel = _localDuel!;
        string Seat(int seat, ModelPackage? model)
        {
            string label = model != null ? $"AI {model.Kind} v{model.Version} g{model.Generation} · {model.Checksum[..8]}"
                : seat == 1 && _mode == MatchMode.Cpu ? L10n.T("nkai.rule") : L10n.T("nkai.player");
            if (duel.RecordSeat == seat)
                label += "   " + L10n.T(_recordingFailed ? "nkai.failed"
                    : duel.Recording ? "nkai.on" : "nkai.off");
            return $"P{seat + 1}   {L10n.ModeName(P1Entry.Mode)}   /   {label}";
        }
        string p1 = Seat(0, duel.P1), p2 = Seat(1, duel.P2);
        _hud.SetSeatLabels(p1, p2, true);
        GD.Print($"[LocalAI] {p1} | {p2}");
    }

    // Only entered via --nkai or the reselect action of an existing challenge.
    // Every visit starts with both seats human and collection switched off.
    private void ShowLocalAi(string error = "")
    {
        _localDuel = null;
        _mode = MatchMode.Duel;
        Go(Screen.LocalAi);
        _backdrop.Art = LoadTex("res://data/ui/wing/title-galaxy.png");
        _backdrop.Dimmed = true;
        _backdrop.ShowGrid = false;
        AddCentered(L10n.T("nkai.title"), 32, 42, _extra, GameUi.Gold);
        var panel = AddPanel(new Rect2(120, 112, 1040, 518), GameUi.Panel, radius: 14);
        var paths = new string?[2];
        var message = AddLabel(panel, error, new Vector2(34, 368), new Vector2(970, 42),
            17, _bold, Color.FromHtml("#FF9582"));
        Button ActionButton(string caption, int x, int y, int width, Action press)
        {
            var button = new Button { Text = caption, Position = new Vector2(x, y), Size = new Vector2(width, 48) };
            button.Pressed += press;
            panel.AddChild(button);
            return button;
        }
        var fighter = new OptionButton { Position = new Vector2(186, 26), Size = new Vector2(818, 46) };
        foreach (var entry in Selectable)
            fighter.AddItem($"{entry.LocalName}   /   {entry.LocalSubtitle}");
        fighter.Select(_p1Index);
        panel.AddChild(fighter);
        AddLabel(panel, L10n.T("nkai.mirror"), new Vector2(36, 26), new Vector2(148, 46), 20, _bold);
        for (int i = 0; i < 2; i++)
        {
            int seat = i, y = 106 + 76 * seat;
            AddLabel(panel, $"P{seat + 1}", new Vector2(36, y), new Vector2(130, 46),
                25, _extra, seat == 0 ? GameUi.Gold : GameUi.Cyan);
            Label choice = AddLabel(panel, L10n.T("nkai.player"), new Vector2(186, y),
                new Vector2(335, 46), 19, _bold);
            void Choose(string? path)
            {
                message.Text = "";
                paths[seat] = path;
                choice.Text = path switch
                {
                    null => L10n.T("nkai.player"), "rule" => L10n.T("nkai.rule"),
                    _ => Path.GetFileName(path)
                };
            }
            ActionButton(L10n.T("nkai.open"), 530, y, 175, () =>
            {
                var dialog = new FileDialog
                {
                    Access = FileDialog.AccessEnum.Filesystem, FileMode = FileDialog.FileModeEnum.OpenFile,
                    Filters = new[] { "*.nkai" }, Title = L10n.T("nkai.open"),
                };
                panel.AddChild(dialog);
                dialog.CurrentDir = Directory.Exists(@"D:\KOF-M\lab") ? "D:/KOF-M/lab" : "D:/";
                dialog.FileSelected += path => { Choose(path); dialog.QueueFree(); };
                dialog.Canceled += dialog.QueueFree;
                dialog.PopupCenteredRatio(0.75f);
            });
            ActionButton(L10n.T("nkai.player"), 719, y, 131, () => Choose(null));
            if (seat == 1)
                ActionButton(L10n.T("nkai.rule"), 864, y, 140, () => Choose("rule"));
        }
        var consent = new OptionButton { Position = new Vector2(186, 263), Size = new Vector2(818, 44) };
        consent.AddItem(L10n.T("nkai.noRecord"));
        consent.AddItem(string.Format(L10n.T("nkai.allow"), 1));
        consent.AddItem(string.Format(L10n.T("nkai.allow"), 2));
        consent.Select(0);
        panel.AddChild(consent);
        AddLabel(panel, L10n.T("nkai.data"), new Vector2(36, 263), new Vector2(148, 44), 20, _bold);
        AddLabel(panel, string.Format(L10n.T("nkai.notice"), RecordDirectory),
            new Vector2(36, 320), new Vector2(970, 36), 16, _regular, GameUi.Muted);
        ActionButton(L10n.T("result.mainMenu"), 36, 434, 250, ShowMainMenu);
        var start = ActionButton(L10n.T("nkai.start"), 686, 434, 318, () =>
        {
            string? rejection = TryChallenge(fighter.Selected, paths[0], paths[1], consent.Selected - 1);
            if (rejection != null)
                message.Text = rejection;
        });
        start.AddThemeColorOverride("font_color", GameUi.Gold);
    }
}
