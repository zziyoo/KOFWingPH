using Godot;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Team;
using NewKOF.BattleCore.Training;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private sealed record KeyRow(string Label, int Player, FightAction? Fight, MenuAction? Menu,
        string? Special = null);

    private string[] PauseItems() => _mode == MatchMode.Training
        ? new[] { L10n.T("pause.resume"), L10n.T("pause.training"), L10n.T("pause.reset"),
            L10n.T("pause.charSelect"), L10n.T("move.title"), L10n.T("pause.mainMenu") }
        : new[] { L10n.T("pause.resume"), L10n.T("pause.restart"), L10n.T("pause.charSelect"),
            L10n.T("move.title"), L10n.T("pause.mainMenu") };

    private Panel AddPanel(Rect2 rect, Color? fill = null, Color? border = null, int radius = 10)
    {
        var panel = new Panel { Position = rect.Position, Size = rect.Size };
        panel.AddThemeStyleboxOverride("panel", GameUi.PanelStyle(fill, border, radius));
        _ui.AddChild(panel);
        return panel;
    }

    private Label AddLabel(Node parent, string text, Vector2 position, Vector2 size, int fontSize,
        Font font, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        Label label = GameUi.Label(text, fontSize, font, color, align);
        label.ClipText = true;
        label.Position = position;
        label.Size = size;
        parent.AddChild(label);
        return label;
    }

    private Label AddCentered(string text, float y, int size, Font font, Color? color = null,
        HorizontalAlignment align = HorizontalAlignment.Center)
    {
        Label label = GameUi.Label(text, size, font, color, align);
        label.Position = new Vector2(80, y);
        label.Size = new Vector2(1120, size + 18);
        _ui.AddChild(label);
        return label;
    }

    private static string KeyList(IReadOnlyList<Key> keys) => keys.Count == 0
        ? L10n.T("keys.unbound")
        : string.Join(" / ", keys.Select(k => k switch
        {
            Key.Up => "UP", Key.Down => "DOWN", Key.Left => "LEFT", Key.Right => "RIGHT",
            Key.Enter => "ENTER", Key.Escape => "ESC", Key.Semicolon => ";", Key.Comma => ",",
            Key.Period => ".", Key.Slash => "/", Key.Backspace => "BACKSPACE",
            _ => k.ToString().ToUpperInvariant(),
        }));

    private void BuildTitle()
    {
        _backdrop.Dimmed = false;
        _backdrop.Art = LoadTex("res://data/ui/wing/title-galaxy.png");
        _backdrop.Standee = null;
        _backdrop.ArtOpacity = 0.92f;
        _backdrop.ShowGrid = false;
        _ui.AddChild(new ColorRect
        {
            Color = new Color(0.01f, 0.01f, 0.04f, 0.36f),
            Position = new Vector2(0, 0),
            Size = new Vector2(930, 470),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        var title = GameUi.Label(L10n.T("app.title"), 118, _extra, Colors.White);
        title.Position = new Vector2(96, 116);
        title.Size = new Vector2(900, 150);
        _ui.AddChild(title);
        var line = new ColorRect { Color = GameUi.Accent, Position = new Vector2(102, 272),
            Size = new Vector2(520, 6) };
        _ui.AddChild(line);
        var sub = GameUi.Label(L10n.T("app.subtitle"), 28, _bold, GameUi.Gold);
        sub.Position = new Vector2(102, 290);
        sub.Size = new Vector2(760, 40);
        _ui.AddChild(sub);
        var build = GameUi.Label(L10n.T("app.build"), 16, _regular,
            new Color(0.72f, 0.76f, 0.88f));
        build.Position = new Vector2(102, 338);
        build.Size = new Vector2(760, 28);
        _ui.AddChild(build);
        var prompt = GameUi.Label(L10n.T("title.prompt"), 32, _extra, GameUi.Gold,
            HorizontalAlignment.Left);
        prompt.Position = new Vector2(102, 448);
        prompt.Size = new Vector2(620, 48);
        _ui.AddChild(prompt);
        var foot = GameUi.Label(L10n.T("title.footer"), 15, _regular, GameUi.Muted);
        foot.Position = new Vector2(28, 682);
        foot.Size = new Vector2(700, 24);
        _ui.AddChild(foot);

        var portrait = GameUi.Image(P1Entry.PortraitPath, new Rect2(884, 356, 260, 300));
        _ui.AddChild(portrait);
        AddLabel(_ui, P1Entry.LocalName, new Vector2(884, 662), new Vector2(260, 34), 28, _extra,
            GameUi.Gold, HorizontalAlignment.Center);
    }

    private void BuildMainMenu()
    {
        _backdrop.Dimmed = false;
        _backdrop.Art = LoadTex("res://data/ui/wing/title-galaxy.png");
        _backdrop.ArtOpacity = 0.62f;
        _backdrop.ShowGrid = false;
        var logo = GameUi.Label(L10n.T("app.title"), 58, _extra, Colors.White);
        logo.Position = new Vector2(88, 48);
        logo.Size = new Vector2(700, 74);
        _ui.AddChild(logo);
        var line = new ColorRect { Color = GameUi.Accent, Position = new Vector2(94, 124),
            Size = new Vector2(390, 4) };
        _ui.AddChild(line);

        var shade = new ColorRect
        {
            Color = new Color(0.01f, 0.01f, 0.03f, 0.52f),
            Position = new Vector2(60, 164),
            Size = new Vector2(620, 454),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _ui.AddChild(shade);
        List<MenuItem> items = MainItems();
        for (int i = 0; i < items.Count; i++)
        {
            MenuItem item = items[i];
            bool selected = i == _mainIndex;
            Color color = !item.Enabled ? new Color(0.42f, 0.45f, 0.54f)
                : selected ? GameUi.Gold : GameUi.Text;
            string prefix = selected ? "▶  " : "    ";
            string suffix = item.Enabled ? "" : L10n.T("menu.notAvailable");
            AddLabel(_ui, prefix + item.Label + suffix, new Vector2(92, 184 + i * 62),
                new Vector2(560, 52), selected ? 34 : 29, selected ? _extra : _bold, color);
            if (selected)
                _ui.AddChild(new ColorRect
                {
                    Color = GameUi.Accent,
                    Position = new Vector2(68, 184 + i * 62),
                    Size = new Vector2(7, 52),
                });
        }

        var info = AddPanel(new Rect2(884, 168, 330, 420), new Color(0.02f, 0.03f, 0.08f, 0.66f),
            new Color(0.85f, 0.68f, 0.25f, 0.35f), 8);
        info.AddChild(GameUi.Image(P1Entry.PortraitPath, new Rect2(50, 20, 230, 268)));
        AddLabel(info, P1Entry.LocalName, new Vector2(20, 288), new Vector2(290, 40), 34, _extra, Colors.White,
            HorizontalAlignment.Center);
        AddLabel(info, L10n.ModeName(P1Entry.Mode), new Vector2(20, 326), new Vector2(290, 24), 16,
            _bold, GameUi.Gold, HorizontalAlignment.Center);
        AddLabel(info, string.Format(L10n.T("menu.firstTo"), _settings.RoundsToWin, _settings.RoundTimeSeconds),
            new Vector2(20, 360), new Vector2(290, 24), 15, _bold, GameUi.Text,
            HorizontalAlignment.Center);

        var foot = GameUi.Label(L10n.T("menu.help"), 17, _regular,
            new Color(0.82f, 0.85f, 0.92f));
        foot.Position = new Vector2(72, 660);
        foot.Size = new Vector2(900, 26);
        _ui.AddChild(foot);
    }

    private void BuildCharacterSelect()
    {
        _backdrop.Dimmed = true;
        _backdrop.Art = LoadTex("res://data/ui/wing/select-brush.png");
        _backdrop.ArtOpacity = 0.55f;
        AddCentered(L10n.T("select.fighter"), 40, 46, _extra, Colors.White);
        string modeLine = _mode == MatchMode.Training ? L10n.T("select.practice")
            : _mode == MatchMode.Cpu ? L10n.T("select.cpu") : L10n.T("select.pvp");
        AddCentered(modeLine, 94, 18, _bold, GameUi.Gold);
        if (_mode == MatchMode.Training)
            AddCentered(L10n.T("select.practiceHelp"), 118, 14, _regular, GameUi.Muted);

        BuildSelectPanel(0, new Rect2(36, 146, 430, 356), P1Entry, _p1Ready, "P1", "P1");
        BuildSelectPanel(1, new Rect2(814, 146, 430, 356), P2Entry, _p2Ready,
            _mode == MatchMode.Cpu ? L10n.T("versus.cpu") :
            _mode == MatchMode.Training ? L10n.T("versus.dummy") : L10n.T("versus.p2"),
            _mode == MatchMode.Cpu ? L10n.T("versus.cpu") :
            _mode == MatchMode.Training ? L10n.T("versus.dummy") : L10n.T("versus.p2"));

        Texture2D? full1 = LoadTex(P1Entry.FullBodyPath);
        Texture2D? full2 = LoadTex(P2Entry.FullBodyPath);
        var image1 = GameUi.Image(P1Entry.FullBodyPath, new Rect2(430, 210, 230, 200));
        image1.Modulate = new Color(1, 1, 1, 0.96f);
        _ui.AddChild(image1);
        var image2 = GameUi.Image(P2Entry.FullBodyPath, new Rect2(620, 210, 230, 200), flipH: true);
        image2.Modulate = new Color(0.74f, 0.84f, 1f, 0.96f);
        _ui.AddChild(image2);
        AddLabel(_ui, "VS", new Vector2(580, 286), new Vector2(120, 60), 48, _extra,
            GameUi.Accent, HorizontalAlignment.Center);

        // 只保留小型返回提示：双方确认后自动进入地图选择。
        AddCentered(L10n.T("select.back"), 664, 14, _regular, GameUi.Muted);
    }

    private void BuildSelectPanel(int seat, Rect2 rect, RosterEntry entry, bool ready, string title,
        string label)
    {
        Color border = ready ? GameUi.Gold : new Color(1, 1, 1, 0.18f);
        var panel = AddPanel(rect, GameUi.Panel, border, 12);
        AddLabel(panel, title, new Vector2(22, 14), new Vector2(170, 30), 18, _bold,
            ready ? GameUi.Gold : GameUi.Muted);
        AddLabel(panel, ready ? L10n.T("select.ready") : L10n.T("select.choosing"), new Vector2(240, 14),
            new Vector2(168, 30), 18, _extra, ready ? GameUi.Gold : GameUi.Muted,
            HorizontalAlignment.Right);
        panel.AddChild(GameUi.Image(entry.PortraitPath, new Rect2(22, 52, 180, 216)));
        AddLabel(panel, entry.LocalName, new Vector2(218, 58), new Vector2(188, 44), 34, _extra,
            Colors.White);
        AddLabel(panel, entry.LocalSubtitle, new Vector2(218, 102), new Vector2(188, 24), 15, _bold,
            GameUi.Gold);
        AddLabel(panel, string.Format(L10n.T("select.slot"), Selectable.ToList().IndexOf(entry) + 1),
            new Vector2(218, 132), new Vector2(188, 24), 15, _regular, GameUi.Muted);
        AddLabel(panel, "◀  " + L10n.ModeName(entry.Mode) + "  ▶",
            new Vector2(218, 172), new Vector2(188, 30), 18, _bold, GameUi.Text);
        AddLabel(panel, ready ? L10n.T("select.colorLocked") : L10n.T("select.colorAuto"),
            new Vector2(218, 208), new Vector2(188, 24), 13, _regular, GameUi.Muted);
        int count = Selectable.Count;
        int selectedIndex = seat == 0 ? _p1Index : _p2Index;
        int first = selectedIndex / 2 * 2;
        for (int i = first; i < Math.Min(first + 2, count); i++)
        {
            bool selected = Selectable[i].FighterId == entry.FighterId;
            var card = new Panel
            {
                Position = new Vector2(22 + (i - first) * 192, 288),
                Size = new Vector2(178, 46),
            };
            card.AddThemeStyleboxOverride("panel", GameUi.PanelStyle(
                selected ? new Color(0.26f, 0.10f, 0.10f, 0.95f) : new Color(0.05f, 0.06f, 0.09f, 0.8f),
                selected ? GameUi.Accent : new Color(1, 1, 1, 0.10f), 8, 2, 8));
            panel.AddChild(card);
            AddLabel(card, (i + 1) + "  " + Selectable[i].LocalName + " · " + L10n.ModeName(Selectable[i].Mode),
                new Vector2(10, 6), new Vector2(156, 32), 17, selected ? _extra : _bold,
                selected ? GameUi.Gold : GameUi.Muted);
        }
        AddLabel(panel, $"◀ {selectedIndex + 1} / {count} ▶", new Vector2(218, 244),
            new Vector2(188, 24), 14, _regular, GameUi.Muted);
    }

    private void BuildTeamSelect()
    {
        _backdrop.Dimmed = true;
        AddCentered(L10n.T("team.title"), 38, 46, _extra, Colors.White);
        AddCentered(L10n.T("team.subtitle"), 88, 17,
            _bold, GameUi.Muted);
        BuildTeamPanel(0, new Rect2(48, 150, 540, 420), _p1Team, _p1TeamCursor, _p1Ready, "P1");
        BuildTeamPanel(1, new Rect2(692, 150, 540, 420), _p2Team, _p2TeamCursor, _p2Ready, "P2");
        var foot = AddPanel(new Rect2(48, 590, 1184, 86), GameUi.PanelSoft,
            new Color(1, 1, 1, 0.12f), 10);
        for (int seat = 0; seat < 2; seat++)
            AddLabel(foot, $"P{seat + 1}  " +
                KeyList(_bindings.Keys(seat, FightAction.Up)) + "/" +
                KeyList(_bindings.Keys(seat, FightAction.Down)) + " " + L10n.T("team.slot") + "   " +
                KeyList(_bindings.Keys(seat, FightAction.Left)) + "/" +
                KeyList(_bindings.Keys(seat, FightAction.Right)) + " " + L10n.T("select.change") + "   " +
                L10n.T("select.anyAttack"),
                new Vector2(24, 4 + seat * 25), new Vector2(1130, 24), 14, _bold, GameUi.Text);
        AddLabel(foot, _p1Ready && _p2Ready
                ? L10n.T("team.ready")
                : L10n.T("team.notReady"),
            new Vector2(24, 56), new Vector2(1130, 24), 16, _extra,
            _p1Ready && _p2Ready ? GameUi.Gold : GameUi.Muted);
    }

    private void BuildTeamPanel(int seat, Rect2 rect, int[] team, int cursor, bool ready, string title)
    {
        var panel = AddPanel(rect, GameUi.Panel, ready ? GameUi.Gold : new Color(1, 1, 1, 0.16f), 12);
        AddLabel(panel, title + " " + L10n.T("team.suffix"), new Vector2(22, 14), new Vector2(260, 30), 20, _bold,
            ready ? GameUi.Gold : GameUi.Muted);
        AddLabel(panel, ready ? L10n.T("select.ready") : L10n.T("team.edit"), new Vector2(360, 14), new Vector2(158, 30), 18,
            _extra, ready ? GameUi.Gold : GameUi.Muted, HorizontalAlignment.Right);
        for (int i = 0; i < 3; i++)
        {
            bool active = i == cursor;
            var row = new Panel
            {
                Position = new Vector2(22, 66 + i * 92),
                Size = new Vector2(496, 76),
            };
            row.AddThemeStyleboxOverride("panel", GameUi.PanelStyle(
                active ? new Color(0.22f, 0.08f, 0.08f, 0.95f) : new Color(0.05f, 0.06f, 0.09f, 0.85f),
                active ? GameUi.Accent : new Color(1, 1, 1, 0.1f), 8, 2, 10));
            panel.AddChild(row);
            RosterEntry entry = Selectable[team[i]];
            row.AddChild(GameUi.Image(entry.PortraitPath, new Rect2(8, 8, 52, 60)));
            AddLabel(row, (i + 1) + "  " + entry.LocalName, new Vector2(72, 8),
                new Vector2(250, 28), 22, active ? _extra : _bold, active ? GameUi.Gold : GameUi.Text);
            AddLabel(row, entry.LocalSubtitle, new Vector2(72, 38), new Vector2(250, 22), 14, _regular,
                GameUi.Muted);
            AddLabel(row, "◀  ▶", new Vector2(380, 16), new Vector2(100, 30), 20, _bold,
                active ? GameUi.Gold : GameUi.Muted, HorizontalAlignment.Right);
        }
        AddLabel(panel, L10n.T("team.order"), new Vector2(22, 352), new Vector2(496, 24), 14,
            _regular, GameUi.Muted);
    }

    private void BuildStageSelect()
    {
        _backdrop.Dimmed = true;
        _backdrop.Art = LoadTex("res://data/ui/wing/title-galaxy.png");
        _backdrop.ArtOpacity = 0.55f;
        AddCentered(L10n.T("stage.title"), 30, 46, _extra, Colors.White);
        AddCentered(L10n.T("stage.subtitle"), 80, 16, _bold, GameUi.Muted);

        var viewport = new Control
        {
            Name = "StageCarousel",
            Position = new Vector2(60, 150),
            Size = new Vector2(1160, 350),
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _ui.AddChild(viewport);
        int count = ActiveStages.Count;
        for (int i = 0; i < count; i++)
        {
            int delta = (i - _stageIndex + count) % count;
            if (delta > count / 2)
                delta -= count;
            if (Math.Abs(delta) > 2)
                continue;
            StageRuntime stage = ActiveStages[i];
            bool selected = i == _stageIndex;
            float x = 430 + delta * 340;
            var card = new Panel { Position = new Vector2(x, 18), Size = new Vector2(300, 300) };
            card.AddThemeStyleboxOverride("panel", GameUi.PanelStyle(
                selected ? new Color(0.18f, 0.05f, 0.06f, 0.96f) : new Color(0.03f, 0.04f, 0.08f, 0.88f),
                selected ? GameUi.Gold : new Color(1, 1, 1, 0.14f), 8, selected ? 4 : 2, 10));
            viewport.AddChild(card);
            card.AddChild(GameUi.Image(stage.ThumbnailPath, new Rect2(10, 10, 280, 158)));
            AddLabel(card, L10n.StageName(stage.StageId, stage.DisplayName), new Vector2(12, 178),
                new Vector2(276, 36), selected ? 24 : 21, selected ? _extra : _bold,
                selected ? GameUi.Gold : GameUi.Text, HorizontalAlignment.Center);
            AddLabel(card, string.IsNullOrEmpty(stage.Author) ? "" : L10n.T("stage.author") + " " + stage.Author,
                new Vector2(12, 220), new Vector2(276, 24), 13, _regular, GameUi.Muted,
                HorizontalAlignment.Center);
            if (selected)
                AddLabel(card, "◆", new Vector2(12, 250), new Vector2(276, 30), 20, _extra,
                    GameUi.Accent, HorizontalAlignment.Center);
        }
        AddLabel(_ui, "‹", new Vector2(20, 300), new Vector2(60, 70), 52, _extra, GameUi.Gold,
            HorizontalAlignment.Center);
        AddLabel(_ui, "›", new Vector2(1200, 300), new Vector2(60, 70), 52, _extra, GameUi.Gold,
            HorizontalAlignment.Center);

        StageRuntime sel = Stage;
        var detail = AddPanel(new Rect2(170, 520, 940, 150), new Color(0.02f, 0.02f, 0.06f, 0.74f),
            new Color(0.85f, 0.68f, 0.25f, 0.30f), 8);
        AddLabel(detail, L10n.StageName(sel.StageId, sel.DisplayName), new Vector2(24, 12),
            new Vector2(650, 42), 30, _extra, Colors.White);
        AddLabel(detail, L10n.T("stage.preview"), new Vector2(24, 58), new Vector2(400, 24), 14,
            _regular, GameUi.Muted);
        AddLabel(detail, string.IsNullOrEmpty(sel.Author) ? "" : L10n.T("stage.author") + "  " + sel.Author,
            new Vector2(24, 86), new Vector2(600, 24), 14, _bold, GameUi.Text);
        AddLabel(detail, L10n.T("stage.choose"), new Vector2(560, 112), new Vector2(356, 24), 14,
            _bold, GameUi.Gold, HorizontalAlignment.Right);
    }

    private void BuildVersus()
    {
        RosterEntry p1Entry = _mode == MatchMode.Team ? Selectable[_p1Team[0]] : P1Entry;
        RosterEntry p2Entry = _mode == MatchMode.Team ? Selectable[_p2Team[0]] : P2Entry;
        _backdrop.Dimmed = true;
        _backdrop.Art = LoadTex("res://data/ui/wing/title-galaxy.png");
        _backdrop.ArtOpacity = 0.68f;
        var left = AddPanel(new Rect2(70, 96, 470, 530), GameUi.Panel,
            new Color(1, 1, 1, 0.14f), 14);
        left.AddChild(GameUi.Image(p1Entry.PortraitPath, new Rect2(28, 24, 200, 240)));
        AddLabel(left, p1Entry.LocalName, new Vector2(244, 40), new Vector2(200, 46), 36, _extra,
            Colors.White);
        AddLabel(left, p1Entry.LocalSubtitle, new Vector2(244, 88), new Vector2(200, 24), 90 > 0 ? 15 : 15,
            _bold, GameUi.Gold);
        left.AddChild(GameUi.Image(p1Entry.FullBodyPath, new Rect2(28, 284, 250, 210)));
        AddLabel(left, "P1", new Vector2(300, 300), new Vector2(140, 40), 38, _extra, GameUi.Accent,
            HorizontalAlignment.Right);
        if (_mode == MatchMode.Team)
            AddLabel(left, TeamLine(_p1Team), new Vector2(24, 442), new Vector2(420, 76), 13,
                _regular, GameUi.Muted);

        var right = AddPanel(new Rect2(740, 96, 470, 530), GameUi.Panel,
            new Color(1, 1, 1, 0.14f), 14);
        right.AddChild(GameUi.Image(p2Entry.PortraitPath, new Rect2(242, 24, 200, 240), flipH: true));
        AddLabel(right, p2Entry.LocalName, new Vector2(26, 40), new Vector2(200, 46), 36, _extra,
            Colors.White, HorizontalAlignment.Right);
        AddLabel(right, p2Entry.LocalSubtitle, new Vector2(26, 88), new Vector2(200, 24), 15, _bold,
            GameUi.Gold, HorizontalAlignment.Right);
        var img = GameUi.Image(p2Entry.FullBodyPath, new Rect2(192, 284, 250, 210), flipH: true);
        img.Modulate = new Color(0.74f, 0.84f, 1f);
        right.AddChild(img);
        AddLabel(right, _mode == MatchMode.Cpu ? L10n.T("versus.cpu") : _mode == MatchMode.Training ? L10n.T("versus.dummy") : L10n.T("versus.p2"),
            new Vector2(10, 300), new Vector2(180, 40), 32, _extra, GameUi.Accent,
            _mode == MatchMode.Training ? HorizontalAlignment.Left : HorizontalAlignment.Left);
        if (_mode == MatchMode.Team)
            AddLabel(right, TeamLine(_p2Team), new Vector2(24, 442), new Vector2(420, 76), 13,
                _regular, GameUi.Muted);

        AddLabel(_ui, "VS", new Vector2(540, 270), new Vector2(200, 120), 82, _extra,
            GameUi.Accent, HorizontalAlignment.Center);
        AddLabel(_ui, L10n.StageName(Stage.StageId, Stage.DisplayName), new Vector2(340, 630), new Vector2(600, 40),
            26, _bold, GameUi.Gold, HorizontalAlignment.Center);
        AddLabel(_ui, L10n.T("versus.ready"), new Vector2(340, 666), new Vector2(600, 28), 16, _regular,
            GameUi.Muted, HorizontalAlignment.Center);
    }

    private string TeamLine(int[] team) =>
        string.Join("\n", team.Select(i => Selectable[i].LocalName + " " +
            L10n.ModeName(Selectable[i].Mode)));

    private void BuildResults()
    {
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        _backdrop.Standee = null;
        _backdrop.Dimmed = true;
        string title = L10n.T("result.title");
        string sub = "";
        if (_battle is not null)
        {
            if (_mode == MatchMode.Team)
            {
                TeamMatchState state = _battle.CurrentTeamState;
                title = state.Outcome switch
                {
                    TeamMatchOutcome.P1TeamWin => L10n.T("result.teamP1"),
                    TeamMatchOutcome.P2TeamWin => L10n.T("result.teamP2"),
                    TeamMatchOutcome.TeamDraw => L10n.T("result.teamDraw"),
                    _ => L10n.T("result.title"),
                };
                sub = state.Outcome == TeamMatchOutcome.None ? "" : L10n.T("result.lastStanding");
            }
            else
            {
                MatchState state = _battle.CurrentMatchState;
                title = state.Outcome switch
                {
                    MatchOutcome.P1Win => L10n.T("result.p1win"),
                    MatchOutcome.P2Win => L10n.T("result.p2win"),
                    MatchOutcome.Draw => L10n.T("result.draw"),
                    _ => L10n.T("result.title"),
                };
                sub = string.Format(L10n.T("result.score"), state.P1Wins, state.P2Wins);
            }
        }
        var panel = AddPanel(new Rect2(270, 120, 740, 500), GameUi.Panel,
            new Color(1, 1, 1, 0.18f), 16);
        AddLabel(panel, title, new Vector2(30, 34), new Vector2(680, 70), 58, _extra,
            GameUi.Gold, HorizontalAlignment.Center);
        AddLabel(panel, sub, new Vector2(30, 108), new Vector2(680, 30), 20, _bold,
            GameUi.Text, HorizontalAlignment.Center);
        AddLabel(panel, L10n.StageName(Stage.StageId, Stage.DisplayName), new Vector2(30, 148),
            new Vector2(680, 26), 15, _regular, GameUi.Muted, HorizontalAlignment.Center);
        if (_localDuel != null)
            AddLabel(panel, _localDuel.Score, new Vector2(30, 180), new Vector2(680, 28), 18,
                _bold, GameUi.Cyan, HorizontalAlignment.Center);
        string[] items = { L10n.T("result.rematch"), L10n.T("result.charSelect"), L10n.T("result.mainMenu") };
        for (int i = 0; i < items.Length; i++)
        {
            bool selected = i == _resultIndex;
            AddLabel(panel, (selected ? "▶  " : "    ") + items[i], new Vector2(190, 220 + i * 62),
                new Vector2(360, 46), selected ? 30 : 26, selected ? _extra : _bold,
                selected ? GameUi.Gold : GameUi.Text, HorizontalAlignment.Left);
        }
        AddLabel(panel, L10n.T("result.help"), new Vector2(30, 440), new Vector2(680, 24), 14,
            _regular, GameUi.Muted, HorizontalAlignment.Center);
    }

    private void BuildSettings()
    {
        _backdrop.Dimmed = true;
        _backdrop.Art = LoadTex("res://data/ui/wing/menu-gears.png");
        _backdrop.ArtOpacity = 0.42f;
        AddCentered(L10n.T("settings.title"), 22, 40, _extra, Colors.White);
        var panel = AddPanel(new Rect2(170, 78, 940, 584), new Color(0.02f, 0.02f, 0.06f, 0.82f),
            new Color(0.85f, 0.68f, 0.25f, 0.28f), 12);
        string[] labels =
        {
            L10n.T("settings.language"), L10n.T("settings.master"), L10n.T("settings.bgm"),
            L10n.T("settings.sfx"), L10n.T("settings.rounds"), L10n.T("settings.roundTime"),
            L10n.T("settings.ai"), L10n.T("settings.p1device"), L10n.T("settings.p2device"),
            L10n.T("settings.deadzone"), L10n.T("settings.window"), L10n.T("settings.keybind"),
            L10n.T("settings.padbind"), L10n.T("settings.inputTest"), L10n.T("settings.reset"),
            L10n.T("settings.back"),
        };
        string[] values =
        {
            L10n.Chinese ? L10n.T("language.zh") : L10n.T("language.en"),
            $"{_settings.MasterVolume}%", $"{_settings.BgmVolume}%", $"{_settings.SfxVolume}%",
            _settings.RoundsToWin.ToString(), $"{_settings.RoundTimeSeconds}s",
            AiName(_settings.AiDifficulty), _bindings.PadLabel(0), _bindings.PadLabel(1),
            $"{_bindings.PadDeadzonePercent}%", $"{_settings.WindowWidth}x{_settings.WindowHeight}",
            L10n.T("settings.edit"), L10n.T("settings.edit"), L10n.T("settings.open"), "", "",
        };
        for (int i = 0; i < labels.Length; i++)
        {
            bool selected = i == _settingsIndex;
            float y = 12 + i * 33;
            AddLabel(panel, (selected ? "▶  " : "    ") + labels[i],
                new Vector2(28, y), new Vector2(470, 30), selected ? 22 : 19,
                selected ? _extra : _bold, selected ? GameUi.Gold : GameUi.Text);
            if (!string.IsNullOrEmpty(values[i]))
                AddLabel(panel, values[i], new Vector2(500, y), new Vector2(400, 30),
                    selected ? 21 : 18, selected ? _extra : _bold,
                    selected ? Colors.White : GameUi.Muted, HorizontalAlignment.Right);
        }
        AddLabel(panel, L10n.T("settings.help"),
            new Vector2(28, 546), new Vector2(884, 22), 13, _regular, GameUi.Muted,
            HorizontalAlignment.Center);
    }

    /// <summary>键位界面固定顺序：方向 → A/B/C/D 拳脚 → AB/CD → ABC（不是枚举声明顺序）。</summary>
    private static readonly FightAction[] BindActionOrder =
    {
        FightAction.Up, FightAction.Down, FightAction.Left, FightAction.Right,
        FightAction.LightPunch, FightAction.LightKick,
        FightAction.HeavyPunch, FightAction.HeavyKick,
        FightAction.Avoid, FightAction.Blowback,
        FightAction.MaxActivate, FightAction.Taunt,
    };

    private List<KeyRow> KeyRows()
    {
        var rows = new List<KeyRow>();
        foreach (FightAction action in BindActionOrder)
            rows.Add(new KeyRow("P1  " + ActionName(action), 0, action, null));
        foreach (FightAction action in BindActionOrder)
            rows.Add(new KeyRow("P2  " + ActionName(action), 1, action, null));
        foreach (MenuAction action in Enum.GetValues<MenuAction>())
            rows.Add(new KeyRow("MENU  " + MenuName(action), -1, null, action));
        rows.Add(new KeyRow(L10n.T("keys.reset"), -2, null, null, "reset"));
        rows.Add(new KeyRow(L10n.T("keys.back"), -2, null, null, "back"));
        return rows;
    }

    private static string ActionName(FightAction action) => action switch
    {
        FightAction.Up => L10n.T("action.up"),
        FightAction.Down => L10n.T("action.down"),
        FightAction.Left => L10n.T("action.left"),
        FightAction.Right => L10n.T("action.right"),
        FightAction.LightPunch => L10n.T("action.lightPunch"),
        FightAction.LightKick => L10n.T("action.lightKick"),
        FightAction.HeavyPunch => L10n.T("action.heavyPunch"),
        FightAction.HeavyKick => L10n.T("action.heavyKick"),
        FightAction.Avoid => L10n.T("action.avoid"),
        FightAction.Blowback => L10n.T("action.blowback"),
        FightAction.MaxActivate => L10n.T("action.maxActivate"),
        FightAction.Taunt => L10n.T("action.taunt"),
        _ => action.ToString().ToUpperInvariant(),
    };

    private static string MenuName(MenuAction action) => action switch
    {
        MenuAction.Confirm => L10n.T("menu.confirm"),
        MenuAction.Back => L10n.T("menu.back"),
        MenuAction.Pause => L10n.T("menu.pause"),
        _ => action.ToString(),
    };

    private const int BindGridRows = 11;
    private const int BindMenuRows = 3;
    private const int BindGridCount = 22;

    /// <summary>键位光标索引 → (区域, 列, 行)：0=双列战斗区，1=MENU 区，2=底部按钮区。</summary>
    private static (int Region, int Col, int Row) DecodeBindIndex(int index) =>
        index < BindGridCount ? (0, index / BindGridRows, index % BindGridRows)
        : index < BindGridCount + BindMenuRows ? (1, 0, index - BindGridCount)
        : (2, index - BindGridCount - BindMenuRows, 0);

    private static int EncodeBindIndex(int region, int col, int row) => region switch
    {
        0 => col * BindGridRows + row,
        1 => BindGridCount + row,
        _ => BindGridCount + BindMenuRows + col,
    };

    /// <summary>
    /// 按屏幕实际二维布局导航：P1/P2 两列水平对齐，MENU 三项居中，底部两个按钮左右切换。
    /// <paramref name="navCol"/> 记住离开双列区时的列，返回时保持合理列位置。
    /// </summary>
    private static int NavigateBind(int index, MenuCommand command, ref int navCol)
    {
        (int region, int col, int row) = DecodeBindIndex(index);
        switch (region)
        {
            case 0:
                navCol = col;
                switch (command)
                {
                    case MenuCommand.Up:
                        return row > 0 ? EncodeBindIndex(0, col, row - 1) : index;
                    case MenuCommand.Down:
                        return row < BindGridRows - 1 ? EncodeBindIndex(0, col, row + 1)
                            : EncodeBindIndex(1, 0, 0);
                    case MenuCommand.Left:
                        return EncodeBindIndex(0, 0, row);
                    case MenuCommand.Right:
                        return EncodeBindIndex(0, 1, row);
                }
                break;
            case 1:
                switch (command)
                {
                    case MenuCommand.Up:
                        return row > 0 ? EncodeBindIndex(1, 0, row - 1)
                            : EncodeBindIndex(0, navCol, BindGridRows - 1);
                    case MenuCommand.Down:
                        return row < BindMenuRows - 1 ? EncodeBindIndex(1, 0, row + 1)
                            : EncodeBindIndex(2, 0, 0);
                    case MenuCommand.Left:
                        navCol = 0;
                        return index;
                    case MenuCommand.Right:
                        navCol = 1;
                        return index;
                }
                break;
            default:
                switch (command)
                {
                    case MenuCommand.Up:
                        return EncodeBindIndex(1, 0, BindMenuRows - 1);
                    case MenuCommand.Left:
                        return EncodeBindIndex(2, 0, 0);
                    case MenuCommand.Right:
                        return EncodeBindIndex(2, 1, 0);
                }
                break;
        }
        return index;
    }

    private void DrawBindButton(Panel panel, float x, string text, bool selected)
    {
        var box = new Panel { Position = new Vector2(x, 446), Size = new Vector2(230, 36) };
        box.AddThemeStyleboxOverride("panel", GameUi.PanelStyle(
            selected ? new Color(0.26f, 0.10f, 0.10f, 0.95f) : new Color(0.05f, 0.06f, 0.09f, 0.85f),
            selected ? GameUi.Accent : new Color(1, 1, 1, 0.12f), 8, 2, 8));
        panel.AddChild(box);
        Label label = GameUi.Label(text, 17, selected ? _extra : _bold,
            selected ? GameUi.Gold : GameUi.Text, HorizontalAlignment.Center);
        label.Position = new Vector2(0, 6);
        label.Size = new Vector2(230, 28);
        box.AddChild(label);
    }

    private void DrawKeyRow(Panel panel, KeyRow row, int index, float x, float y,
        float labelWidth, float valueWidth)
    {
        bool selected = index == _keyIndex;
        string value;
        if (row.Special is not null)
            value = "";
        else if (selected && _keyListening)
            value = L10n.T("keys.press");
        else if (row.Player >= 0 && row.Fight is { } fight)
            value = KeyList(_bindings.Keys(row.Player, fight));
        else if (row.Menu is { } menu)
            value = KeyList(_bindings.Menu[menu]);
        else
            value = "";
        AddLabel(panel, (selected ? "▶  " : "    ") + row.Label, new Vector2(x, y),
            new Vector2(labelWidth, 30), selected ? 18 : 16, selected ? _extra : _bold,
            selected ? GameUi.Gold : GameUi.Text);
        if (value.Length > 0)
            AddLabel(panel, value, new Vector2(x + labelWidth, y), new Vector2(valueWidth, 30),
                selected ? 17 : 15, selected ? _extra : _bold,
                selected ? Colors.White : GameUi.Muted, HorizontalAlignment.Right);
    }

    private void BuildKeyConfig()
    {
        _backdrop.Dimmed = true;
        _backdrop.Art = LoadTex("res://data/ui/wing/menu-gears.png");
        _backdrop.ArtOpacity = 0.30f;
        AddCentered(L10n.T("keys.title"), 20, 38, _extra, Colors.White);
        AddCentered(L10n.T("keys.subtitle"), 60, 14, _bold, GameUi.Muted);
        var panel = AddPanel(new Rect2(96, 92, 1088, 566), new Color(0.02f, 0.02f, 0.06f, 0.84f),
            new Color(0.85f, 0.68f, 0.25f, 0.26f), 10);
        List<KeyRow> rows = KeyRows();
        for (int i = 0; i < BindGridCount; i++)
            DrawKeyRow(panel, rows[i], i, i < BindGridRows ? 24f : 552f,
                6 + (i % BindGridRows) * 28f, 210f, 190f);
        for (int i = BindGridCount; i < BindGridCount + BindMenuRows; i++)
            DrawKeyRow(panel, rows[i], i, 24f, 330f + (i - BindGridCount) * 30f, 300f, 620f);
        // 恢复默认靠左、返回靠右，相对面板中心左右对称。
        DrawBindButton(panel, 24f, L10n.T("keys.reset"), _keyIndex == BindGridCount + BindMenuRows);
        DrawBindButton(panel, 834f, L10n.T("keys.back"), _keyIndex == BindGridCount + BindMenuRows + 1);
        AddLabel(panel, _keyStatus, new Vector2(24, 492), new Vector2(1040, 22), 14, _bold,
            _keyStatus.Contains(L10n.T("keys.already"), StringComparison.OrdinalIgnoreCase)
                ? GameUi.Accent : GameUi.Gold,
            HorizontalAlignment.Center);
        AddLabel(panel, L10n.T("keys.help"), new Vector2(24, 526), new Vector2(1040, 22), 13,
            _regular, GameUi.Muted, HorizontalAlignment.Center);
    }

    private sealed record PadRow(string Label, int Player, FightAction? Fight, MenuAction? Menu,
        string? Special = null);

    private List<PadRow> PadRows()
    {
        var rows = new List<PadRow>();
        foreach (FightAction action in BindActionOrder)
            rows.Add(new PadRow("P1  " + ActionName(action), 0, action, null));
        foreach (FightAction action in BindActionOrder)
            rows.Add(new PadRow("P2  " + ActionName(action), 1, action, null));
        foreach (MenuAction action in Enum.GetValues<MenuAction>())
            rows.Add(new PadRow("MENU  " + MenuName(action), -1, null, action));
        rows.Add(new PadRow(L10n.T("keys.reset"), -2, null, null, "reset"));
        rows.Add(new PadRow(L10n.T("keys.back"), -2, null, null, "back"));
        return rows;
    }

    private void DrawPadRow(Panel panel, PadRow row, int index, float x, float y,
        float labelWidth, float valueWidth)
    {
        bool selected = index == _padIndex;
        string value;
        if (row.Special is not null)
            value = "";
        else if (selected && _padListening)
            value = L10n.T("pad.press");
        else if (row.Player >= 0 && row.Fight is { } fight)
            value = string.Join(" / ", _bindings.PadButtons(row.Player, fight));
        else if (row.Menu is { } menu)
            value = string.Join(" / ", _bindings.MenuPad[menu]);
        else
            value = "";
        AddLabel(panel, (selected ? "▶  " : "    ") + row.Label, new Vector2(x, y),
            new Vector2(labelWidth, 30), selected ? 18 : 16, selected ? _extra : _bold,
            selected ? GameUi.Gold : GameUi.Text);
        if (value.Length > 0)
            AddLabel(panel, value, new Vector2(x + labelWidth, y), new Vector2(valueWidth, 30),
                selected ? 17 : 15, selected ? _extra : _bold,
                selected ? Colors.White : GameUi.Muted, HorizontalAlignment.Right);
    }

    private void BuildPadConfig()
    {
        _backdrop.Dimmed = true;
        _backdrop.Art = LoadTex("res://data/ui/wing/menu-gears.png");
        _backdrop.ArtOpacity = 0.30f;
        AddCentered(L10n.T("pad.title"), 20, 38, _extra, Colors.White);
        AddCentered($"P1  {_bindings.PadLabel(0)}      P2  {_bindings.PadLabel(1)}      " +
            $"{L10n.T("settings.deadzone")} {_bindings.PadDeadzonePercent}%", 60, 14, _bold, GameUi.Gold);
        var panel = AddPanel(new Rect2(96, 92, 1088, 566), new Color(0.02f, 0.02f, 0.06f, 0.84f),
            new Color(0.85f, 0.68f, 0.25f, 0.26f), 10);
        List<PadRow> rows = PadRows();
        for (int i = 0; i < BindGridCount; i++)
            DrawPadRow(panel, rows[i], i, i < BindGridRows ? 24f : 552f,
                6 + (i % BindGridRows) * 28f, 210f, 190f);
        for (int i = BindGridCount; i < BindGridCount + BindMenuRows; i++)
            DrawPadRow(panel, rows[i], i, 24f, 330f + (i - BindGridCount) * 30f, 300f, 620f);
        // 恢复默认靠左、返回靠右，相对面板中心左右对称。
        DrawBindButton(panel, 24f, L10n.T("keys.reset"), _padIndex == BindGridCount + BindMenuRows);
        DrawBindButton(panel, 834f, L10n.T("keys.back"), _padIndex == BindGridCount + BindMenuRows + 1);
        AddLabel(panel, _padStatus, new Vector2(24, 492), new Vector2(1040, 22), 14, _bold,
            _padStatus.Contains(L10n.T("keys.already"), StringComparison.OrdinalIgnoreCase)
                ? GameUi.Accent : GameUi.Gold,
            HorizontalAlignment.Center);
        AddLabel(panel, L10n.T("pad.help"), new Vector2(24, 526), new Vector2(1040, 22), 13,
            _regular, GameUi.Muted, HorizontalAlignment.Center);
    }

    private void MovePadBind(MenuCommand command)
    {
        int next = NavigateBind(_padIndex, command, ref _padNavCol);
        if (next == _padIndex)
            return;
        _padIndex = next;
        _padStatus = "";
        _audio.Move();
        Rebuild();
    }

    private void AdjustPadRow(int delta)
    {
        // Device choice and deadzone live in the main settings screen.
    }

    private void ConfirmPadRow()
    {
        PadRow row = PadRows()[_padIndex];
        if (row.Special == "reset")
        {
            _bindings.ResetDefaults();
            _bindings.Save();
            _padStatus = L10n.T("pad.defaults");
            _audio.Confirm();
            Rebuild();
            return;
        }
        if (row.Special == "back")
        {
            _bindings.Save();
            _audio.Back();
            Go(Screen.Settings);
            return;
        }
        _padListening = true;
        _padStatus = L10n.T("pad.pressHint");
        _audio.Confirm();
        Rebuild();
    }

    private void BindCapturedPad(JoyButton button)
    {
        PadRow row = PadRows()[_padIndex];
        InputBindings.RebindResult result;
        if (row.Player >= 0 && row.Fight is { } fight)
            result = _bindings.RebindPad(row.Player, fight, button);
        else if (row.Menu is { } menu)
            result = _bindings.RebindMenuPad(menu, button);
        else
        {
            _padListening = false;
            Rebuild();
            return;
        }
        _padListening = false;
        if (result.Ok)
        {
            _padStatus = result.Swapped
                ? string.Format(L10n.T("keys.swapped"), row.Label.Trim(), SwapLabel(result.Conflict))
                : $"{row.Label.Trim()}  →  {button}";
            _audio.Confirm();
        }
        else
        {
            _padStatus = result.Error;
            _audio.Back();
        }
        Rebuild();
    }

    private void BuildInputTest()
    {
        _backdrop.Dimmed = true;
        AddCentered(L10n.T("input.title"), 42, 44, _extra, Colors.White);
        AddCentered(L10n.T("input.subtitle"), 88, 15,
            _bold, GameUi.Muted);
        var panel = AddPanel(new Rect2(140, 124, 1000, 560), GameUi.Panel,
            new Color(1, 1, 1, 0.14f), 12);
        AddLabel(panel, $"P1  {_bindings.PadLabel(0)}\nP2  {_bindings.PadLabel(1)}\n" +
            $"{L10n.T("settings.deadzone")}  {_bindings.PadDeadzonePercent}%", new Vector2(30, 18),
            new Vector2(400, 90), 18, _bold, GameUi.Gold);
        _inputTestBody = AddLabel(panel, "", new Vector2(30, 110), new Vector2(940, 150),
            14, _regular, GameUi.Text);
        AddLabel(panel, "P1  " + _bindings.PadLabel(0), new Vector2(30, 276), new Vector2(440, 24), 15,
            _bold, GameUi.Gold);
        AddLabel(panel, "P2  " + _bindings.PadLabel(1), new Vector2(510, 276), new Vector2(440, 24), 15,
            _bold, GameUi.Gold);
        _inputTestBindsP1 = AddLabel(panel, "", new Vector2(30, 306), new Vector2(440, 220),
            13, _regular, GameUi.Text);
        _inputTestBindsP2 = AddLabel(panel, "", new Vector2(510, 306), new Vector2(440, 220),
            13, _regular, GameUi.Text);
        _inputTestBindsP1.AddThemeConstantOverride("line_spacing", -5);
        _inputTestBindsP2.AddThemeConstantOverride("line_spacing", -5);
        AddCentered(L10n.T("input.back"), 688, 14, _regular, GameUi.Muted);
        UpdateInputTest();
    }

    private void UpdateInputTest()
    {
        if (_inputTestBody is null)
            return;
        _bindings.RefreshDevices();
        var text = new System.Text.StringBuilder();
        var pads = Input.GetConnectedJoypads();
        text.AppendLine(string.Format(L10n.T("input.connected"), pads.Count));
        foreach (int pad in pads)
        {
            text.AppendLine($"  #{pad}  {Input.GetJoyName(pad)}   GUID {Input.GetJoyGuid(pad)}");
            var pressed = new List<string>();
            foreach (JoyButton button in Enum.GetValues<JoyButton>())
                if (Input.IsJoyButtonPressed(pad, button))
                    pressed.Add(button.ToString());
            text.AppendLine($"      {L10n.T("input.buttons")}  {(pressed.Count == 0 ? "-" : string.Join(", ", pressed))}");
            text.AppendLine($"      {L10n.T("input.left")}  X {Input.GetJoyAxis(pad, JoyAxis.LeftX):0.00}  " +
                $"Y {Input.GetJoyAxis(pad, JoyAxis.LeftY):0.00}");
        }
        text.AppendLine($"P1  {L10n.T("input.held")}: {HeldKeys(0)}");
        text.AppendLine($"P2  {L10n.T("input.held")}: {HeldKeys(1)}");
        _inputTestBody.Text = text.ToString();

        var p1 = new System.Text.StringBuilder();
        var p2 = new System.Text.StringBuilder();
        foreach (FightAction action in Enum.GetValues<FightAction>())
        {
            p1.AppendLine($"{ActionName(action),-24} {KeyList(_bindings.Keys(0, action))}");
            p2.AppendLine($"{ActionName(action),-24} {KeyList(_bindings.Keys(1, action))}");
        }
        if (_inputTestBindsP1 is not null)
            _inputTestBindsP1.Text = p1.ToString();
        if (_inputTestBindsP2 is not null)
            _inputTestBindsP2.Text = p2.ToString();
    }

    private string HeldKeys(int player)
    {
        var keys = new List<string>();
        foreach (FightAction action in Enum.GetValues<FightAction>())
            foreach (Key key in _bindings.Keys(player, action))
                if (Input.IsKeyPressed(key))
                    keys.Add(key.ToString());
        return keys.Count == 0 ? "-" : string.Join(", ", keys.Distinct());
    }

    /// <summary>
    /// 输入测试是专用检测界面：普通拳脚/AB/CD 只用于显示，不触发确认或返回。
    /// 退出只接受 Esc（不可被绑定）或与战斗键不冲突的菜单返回键。
    /// </summary>
    private bool InputTestCanExit(MenuInput input)
    {
        if (input.FromEscape)
            return true;
        foreach (Key key in _bindings.Menu[MenuAction.Back])
            for (int seat = 0; seat < 2; seat++)
                foreach (FightAction action in Enum.GetValues<FightAction>())
                    if (_bindings.Keys(seat, action).Contains(key))
                        return false;
        foreach (JoyButton button in _bindings.MenuPad[MenuAction.Back])
            for (int seat = 0; seat < 2; seat++)
                foreach (FightAction action in Enum.GetValues<FightAction>())
                    if (_bindings.PadButtons(seat, action).Contains(button))
                        return false;
        return true;
    }

    private void ExitInputTest()
    {
        _audio.Back();
        Go(Screen.Settings);
    }

    // ── settings / key actions ─────────────────────────────────────

    private void MoveSettings(int delta)
    {
        const int count = 16;
        _settingsIndex = (_settingsIndex + delta + count) % count;
        _audio.Move();
        Rebuild();
    }

    private static string AiName(int value) => value switch
    {
        0 => L10n.T("ai.easy"), 1 => L10n.T("ai.normal"), 2 => L10n.T("ai.hard"), _ => L10n.T("ai.expert"),
    };

    private static readonly (int Width, int Height)[] WindowSizes =
    {
        (1280, 720), (1600, 900), (1920, 1080), (960, 540),
    };

    private void AdjustSetting(int delta)
    {
        switch (_settingsIndex)
        {
            case 0:
                _settings.Language = _settings.Language == "zh_CN" ? "en" : "zh_CN";
                _regular = LoadUiFont();
                _bold = Variation(_regular, 650);
                _extra = Variation(_regular, 850);
                Theme = new Theme { DefaultFont = _regular, DefaultFontSize = 20 };
                _hud.QueueFree();
                _hud = new GameHud(_roster, _regular, _bold, _extra) { Visible = false };
                _hudLayer.AddChild(_hud);
                break;
            case 1: _settings.MasterVolume = Math.Clamp(_settings.MasterVolume + delta * 5, 0, 100); break;
            case 2: _settings.BgmVolume = Math.Clamp(_settings.BgmVolume + delta * 5, 0, 100); break;
            case 3: _settings.SfxVolume = Math.Clamp(_settings.SfxVolume + delta * 5, 0, 100); break;
            case 4: _settings.RoundsToWin = Math.Clamp(_settings.RoundsToWin + delta, 1, 3); break;
            case 5: _settings.RoundTimeSeconds = Math.Clamp(_settings.RoundTimeSeconds + delta * 5, 30, 99); break;
            case 6: _settings.AiDifficulty = Math.Clamp(_settings.AiDifficulty + delta, 0, 3); break;
            case 7: CycleDevice(0, delta); break;
            case 8: CycleDevice(1, delta); break;
            case 9: _bindings.PadDeadzonePercent = Math.Clamp(_bindings.PadDeadzonePercent + delta * 5, 5, 95); _bindings.Save(); break;
            case 10: CycleWindow(delta); break;
            default: return;
        }
        _settings.Save();
        _audio.ApplyVolumes();
        _audio.Move();
        Rebuild();
    }

    private void CycleDevice(int player, int delta)
    {
        var pads = Input.GetConnectedJoypads();
        int count = pads.Count + 1;
        int index = -1;
        for (int i = 0; i < pads.Count; i++)
            if (pads[i] == _bindings.PadIndex(player))
                index = i;
        int current = _bindings.Device(player) == PlayerDevice.Keyboard ? 0 : index + 1;
        int next = ((current + delta) % count + count) % count;
        if (next == 0)
            _bindings.SetDevice(player, PlayerDevice.Keyboard);
        else
            _bindings.AssignPad(player, pads[next - 1]);
        _bindings.Save();
    }

    private void CycleWindow(int delta)
    {
        int current = Array.FindIndex(WindowSizes,
            size => size.Width == _settings.WindowWidth && size.Height == _settings.WindowHeight);
        int next = ((Math.Max(0, current) + delta) % WindowSizes.Length + WindowSizes.Length) % WindowSizes.Length;
        _settings.WindowWidth = WindowSizes[next].Width;
        _settings.WindowHeight = WindowSizes[next].Height;
        if (DisplayServer.GetName() != "headless")
            DisplayServer.WindowSetSize(new Vector2I(_settings.WindowWidth, _settings.WindowHeight));
    }

    private void ConfirmSettings()
    {
        switch (_settingsIndex)
        {
            case 11:
                _audio.Confirm();
                _keyIndex = 0;
                _keyListening = false;
                _keyStatus = "";
                Go(Screen.KeyConfig);
                break;
            case 12:
                _audio.Confirm();
                _padIndex = 0;
                _padListening = false;
                _padStatus = "";
                Go(Screen.PadConfig);
                break;
            case 13:
                _audio.Confirm();
                Go(Screen.InputTest);
                break;
            case 14:
                _settings.ResetDefaults();
                _settings.Save();
                _audio.ApplyVolumes();
                if (DisplayServer.GetName() != "headless")
                    DisplayServer.WindowSetSize(new Vector2I(_settings.WindowWidth, _settings.WindowHeight));
                _audio.Confirm();
                Rebuild();
                break;
            case 15:
                _audio.Back();
                _settings.Save();
                ShowMainMenu();
                break;
            default:
                _audio.Confirm();
                break;
        }
    }

    private void MoveKeyBind(MenuCommand command)
    {
        int next = NavigateBind(_keyIndex, command, ref _keyNavCol);
        if (next == _keyIndex)
            return;
        _keyIndex = next;
        _keyStatus = "";
        _audio.Move();
        Rebuild();
    }

    private void ConfirmKeyRow()
    {
        List<KeyRow> rows = KeyRows();
        KeyRow row = rows[_keyIndex];
        if (row.Special == "reset")
        {
            _bindings.ResetDefaults();
            _bindings.Save();
            _keyStatus = L10n.T("keys.defaults");
            _audio.Confirm();
            Rebuild();
            return;
        }
        if (row.Special == "back")
        {
            _bindings.Save();
            _audio.Back();
            Go(Screen.Settings);
            return;
        }
        _keyListening = true;
        _keyStatus = L10n.T("keys.pressHint");
        _audio.Confirm();
        Rebuild();
    }

    private void BindCapturedKey(Key key)
    {
        if (key is Key.Escape)
        {
            _keyListening = false;
            _keyStatus = L10n.T("keys.cancelled");
            _audio.Back();
            Rebuild();
            return;
        }
        List<KeyRow> rows = KeyRows();
        KeyRow row = rows[_keyIndex];
        InputBindings.RebindResult result;
        if (row.Player >= 0 && row.Fight is { } fight)
            result = _bindings.RebindKey(row.Player, fight, key);
        else if (row.Menu is { } menu)
            result = _bindings.RebindMenuKey(menu, key);
        else
        {
            _keyListening = false;
            Rebuild();
            return;
        }
        _keyListening = false;
        if (result.Ok)
        {
            _keyStatus = result.Swapped
                ? string.Format(L10n.T("keys.swapped"), row.Label.Trim(), SwapLabel(result.Conflict))
                : $"{row.Label.Trim()}  →  {key}";
            _audio.Confirm();
        }
        else
        {
            _keyStatus = result.Error;
            _audio.Back();
        }
        Rebuild();
    }

    /// <summary>被交换动作的展示名（含席位）；菜单动作单独标注。</summary>
    private string SwapLabel(InputBindings.RebindSwapTarget target)
    {
        if (target.Menu is { } menu)
            return L10n.T("keys.menuPrefix") + " " + MenuName(menu);
        string seat = target.Player == 0 ? "P1" : "P2";
        return seat + " " + (target.Fight is { } fight ? ActionName(fight) : L10n.T("keys.unbound"));
    }

    // ── battle input / tick ───────────────────────────────────────

    private void HandlePauseInput(MenuInput input)
    {
        GD.Print($"[MvpPause] input {input.Command} seat={input.Seat}");
        string[] items = PauseItems();
        switch (input.Command)
        {
            case MenuCommand.Up:
                _pauseIndex = (_pauseIndex - 1 + items.Length) % items.Length;
                GD.Print($"[MvpPause] up index={_pauseIndex}");
                _audio.Move();
                _hud.SetPauseItems(items, _pauseIndex);
                break;
            case MenuCommand.Down:
                _pauseIndex = (_pauseIndex + 1) % items.Length;
                GD.Print($"[MvpPause] down index={_pauseIndex}");
                _audio.Move();
                _hud.SetPauseItems(items, _pauseIndex);
                break;
            case MenuCommand.Confirm:
                ConfirmPause();
                break;
            case MenuCommand.Back:
            case MenuCommand.Pause:
                ClosePause();
                break;
        }
    }

    private void OpenPause()
    {
        if (_battle is null)
            return;
        _pauseOpen = true;
        _pauseIndex = 0;
        _battle.OpenManagedPauseMenu();
        _hud.ShowPause(true);
        _hud.SetPauseItems(PauseItems(), _pauseIndex);
        GD.Print("[MvpPause] open");
        _audio.Confirm();
    }

    private void ClosePause()
    {
        if (!_pauseOpen)
            return;
        _pauseOpen = false;
        _hud.ShowPause(false);
        GD.Print("[MvpPause] close");
        _battle?.CloseManagedPauseMenu(_introActive);
        _audio.Back();
    }

    private void ConfirmPause()
    {
        GD.Print($"[MvpPause] confirm index={_pauseIndex} mode={_mode}");
        // The move list sits immediately above Main Menu in every battle mode.
        if (_pauseIndex == PauseItems().Length - 2)
        {
            OpenMoveList(fromTraining: false);
            return;
        }
        if (_mode == MatchMode.Training)
        {
            switch (_pauseIndex)
            {
                case 0:
                    ClosePause();
                    break;
                case 1:
                    _hud.ShowPause(false);
                    OpenTrainingMenu();
                    break;
                case 2:
                    _pauseOpen = false;
                    _hud.ShowPause(false);
                    _battle?.ResetTrainingState();
                    _battle?.SetInputLocked(false);
                    _battle?.SetManagedPaused(false);
                    // 训练重置不是新建比赛：不重播角色开场、READY 或回合准备，直接可操作。
                    _introRound = _battle?.CurrentMatchState.RoundNumber ?? 1;
                    _introTimer = 0;
                    _introDone = true;
                    _introActive = false;
                    _fightPlayed = true;
                    _phaseSeconds = 0;
                    _battleSeconds = 0;
                    ClearTrainingTracking();
                    _audio.Confirm();
                    break;
                case 3:
                    FreeBattle();
                    BeginSelection(_mode);
                    _audio.Confirm();
                    break;
                case 5:
                    FreeBattle();
                    ShowMainMenu();
                    _audio.Confirm();
                    break;
            }
            return;
        }
        switch (_pauseIndex)
        {
            case 0:
                ClosePause();
                break;
            case 1:
                _pauseOpen = false;
                _hud.ShowPause(false);
                if (_localDuel != null && _battle != null)
                {
                    CloseRecording();
                    BindLocalSeats(_battle);
                    RefreshLocalHud();
                }
                _battle?.RestartManagedMatch();
                _battle?.SetManagedPaused(true);
                _introActive = true;
                ResetBattlePresentation();
                _audio.Confirm();
                break;
            case 2:
                FreeBattle();
                BeginSelection(_mode);
                _audio.Confirm();
                break;
            case 4:
                FreeBattle();
                ShowMainMenu();
                _audio.Confirm();
                break;
        }
    }

    private void ResetBattlePresentation()
    {
        _battleSeconds = 0;
        _phaseSeconds = 0;
        _introRound = 0;
        _introTimer = 0;
        _introDone = false;
        _fightPlayed = false;
        _roundEnded = false;
        _resultsShown = false;
        _lastDuelPhase = MatchPhase.NotStarted;
        _lastTeamPhase = TeamMatchPhase.NotStarted;
        _playedEvents.Clear();
        if (_mode == MatchMode.Training)
            ClearTrainingTracking();
        _hud.HideBanner();
        _hud.ShowBanner(_mode == MatchMode.Training ? L10n.T("hud.training") : string.Format(L10n.T("hud.round"), 1),
            L10n.StageName(Stage.StageId, Stage.DisplayName), GameUi.Gold);
        _audio.Round();
    }

    private int _introRound;
    private double _introTimer;
    private bool _introDone;
    private bool _introActive;

    private void TickBattle(double delta)
    {
        BattleScene? battle = _battle;
        if (battle is null || _resultsShown)
            return;
        if (_pauseOpen)
            return;

        if (_mode == MatchMode.Training)
        {
            TickTraining(battle, delta);
            return;
        }
        if (_mode == MatchMode.Team)
            TickTeam(battle, delta);
        else
            TickDuel(battle, delta);
        PollEvents(battle);
    }

    private void TickDuel(BattleScene battle, double delta)
    {
        if (_recorder?.Error != null && !_recordingFailed)
        {
            _recordingFailed = true;
            RefreshLocalHud();
        }
        MatchState state = battle.CurrentMatchState;
        BattleState? battleState = battle.CurrentBattleState;
        _hud.UpdateDuel(state, battleState);

        if (state.Phase == MatchPhase.RoundInProgress)
        {
            if (_introRound != state.RoundNumber)
            {
                _introRound = state.RoundNumber;
                _introTimer = 0;
                _introDone = false;
                _fightPlayed = false;
                _roundEnded = false;
                _phaseSeconds = 0;
                _hud.ShowBanner(string.Format(L10n.T("hud.round"), state.RoundNumber), L10n.StageName(Stage.StageId, Stage.DisplayName), GameUi.Gold);
                _audio.Round();
                battle.SetManagedPaused(true);
                battle.BeginOpeningInput();
                _introActive = true;
            }
            _introTimer += delta;
            if (!_introDone && _introTimer >= 0.9)
            {
                if (!_fightPlayed)
                {
                    _hud.ShowBanner(L10n.T("hud.fight"), null, Colors.White);
                    _audio.Fight();
                    _fightPlayed = true;
                }
                if (_introTimer >= 1.55)
                {
                    long perfUnpause = PerfProbe.Begin();
                    _hud.HideBanner();
                    _introDone = true;
                    _introActive = false;
                    battle.CompleteOpeningInput();
                    battle.SetManagedPaused(false);
                    PerfProbe.EndIfSlow("intro-unpause", perfUnpause, 1.0);
                }
            }
        }

        if (state.Phase == MatchPhase.BetweenRounds && !_roundEnded)
        {
            _roundEnded = true;
            _phaseSeconds = 0;
            _hud.ShowBanner(RoundCall(state.CurrentRoundReason), WinnerLine(state.CurrentRoundOutcome),
                GameUi.Accent);
            _audio.Ko();
        }
        if (_roundEnded && state.Phase == MatchPhase.BetweenRounds)
        {
            _phaseSeconds += delta;
            if (_phaseSeconds > 1.4)
                _hud.ShowBanner(WinnerLine(state.CurrentRoundOutcome),
                    string.Format(L10n.T("hud.score"), state.P1Wins, state.P2Wins), GameUi.Gold);
            if (_phaseSeconds > 2.7)
            {
                _roundEnded = false;
                battle.StartNextManagedRound();
                battle.SetManagedPaused(true);
                _introActive = true;
                _introRound = 0;
                _hud.HideBanner();
            }
        }
        if (state.Phase == MatchPhase.MatchFinished && !_resultsShown)
        {
            if (!_roundEnded)
            {
                _roundEnded = true;
                _phaseSeconds = 0;
                _hud.ShowBanner(RoundCall(state.CurrentRoundReason), null, GameUi.Accent);
                _audio.Ko();
            }
            _phaseSeconds += delta;
            if (_phaseSeconds > 1.2)
                _hud.ShowBanner(state.Outcome switch
                {
                    MatchOutcome.P1Win => L10n.T("result.p1win"),
                    MatchOutcome.P2Win => L10n.T("result.p2win"),
                    MatchOutcome.Draw => L10n.T("result.draw"),
                    _ => L10n.T("result.title"),
                }, string.Format(L10n.T("hud.finalScore"), state.P1Wins, state.P2Wins), GameUi.Gold);
            if (_phaseSeconds > 2.4)
                ShowResults();
        }
    }

    private string _hudTeamP1 = "";
    private string _hudTeamP2 = "";

    private void TickTeam(BattleScene battle, double delta)
    {
        TeamMatchState state = battle.CurrentTeamState;
        BattleState? battleState = battle.CurrentBattleState;
        if (state.P1 is { } side1 && state.P2 is { } side2 &&
            (side1.ActiveFighterId != _hudTeamP1 || side2.ActiveFighterId != _hudTeamP2))
        {
            _hudTeamP1 = side1.ActiveFighterId;
            _hudTeamP2 = side2.ActiveFighterId;
            _hud.BindFighters(_roster.Get(_hudTeamP1), _roster.Get(_hudTeamP2));
        }
        _hud.UpdateTeam(state, battleState);
        PlayMaxTransitions(battleState);

        if (state.Phase == TeamMatchPhase.BoutInProgress)
        {
            if (_introRound != state.BoutNumber)
            {
                _introRound = state.BoutNumber;
                _introTimer = 0;
                _introDone = false;
                _fightPlayed = false;
                _roundEnded = false;
                _phaseSeconds = 0;
                _hud.ShowBanner(string.Format(L10n.T("hud.bout"), state.BoutNumber), WinnerLine(state.LastBoutOutcome), GameUi.Gold);
                _audio.Round();
                battle.SetManagedPaused(true);
                battle.BeginOpeningInput();
                _introActive = true;
            }
            _introTimer += delta;
            if (!_introDone && _introTimer >= 0.9)
            {
                if (!_fightPlayed)
                {
                    _hud.ShowBanner(L10n.T("hud.fight"), null, Colors.White);
                    _audio.Fight();
                    _fightPlayed = true;
                }
                if (_introTimer >= 1.55)
                {
                    long perfUnpause = PerfProbe.Begin();
                    _hud.HideBanner();
                    _introDone = true;
                    _introActive = false;
                    battle.CompleteOpeningInput();
                    battle.SetManagedPaused(false);
                    PerfProbe.EndIfSlow("intro-unpause", perfUnpause, 1.0);
                }
            }
        }
        if (state.Phase == TeamMatchPhase.BetweenBouts && !_roundEnded)
        {
            _roundEnded = true;
            _phaseSeconds = 0;
            _hud.ShowBanner(RoundCall(state.LastBoutReason), WinnerLine(state.LastBoutOutcome),
                GameUi.Accent);
            _audio.Ko();
        }
        if (_roundEnded && state.Phase == TeamMatchPhase.BetweenBouts)
        {
            _phaseSeconds += delta;
            if (_phaseSeconds > 1.4)
                _hud.ShowBanner(WinnerLine(state.LastBoutOutcome),
                    string.Format(L10n.T("hud.remaining"), state.P1?.RemainingCount ?? 0, state.P2?.RemainingCount ?? 0),
                    GameUi.Gold);
            if (_phaseSeconds > 2.7)
            {
                _roundEnded = false;
                battle.StartNextManagedRound();
                battle.SetManagedPaused(true);
                _introActive = true;
                _introRound = 0;
                _hud.HideBanner();
            }
        }
        if (state.Phase == TeamMatchPhase.MatchFinished && !_resultsShown)
        {
            if (!_roundEnded)
            {
                _roundEnded = true;
                _phaseSeconds = 0;
                _audio.Ko();
            }
            _phaseSeconds += delta;
            if (_phaseSeconds > 1.2)
                _hud.ShowBanner(state.Outcome switch
                {
                    TeamMatchOutcome.P1TeamWin => L10n.T("result.teamP1"),
                    TeamMatchOutcome.P2TeamWin => L10n.T("result.teamP2"),
                    TeamMatchOutcome.TeamDraw => L10n.T("result.teamDraw"),
                    _ => L10n.T("result.title"),
                }, L10n.T("result.lastStanding"), GameUi.Gold);
            if (_phaseSeconds > 2.4)
                ShowResults();
        }
    }

    private void ShowResults()
    {
        if (_resultsShown)
            return;
        _resultsShown = true;
        if (_localDuel != null && _battle != null)
        {
            CloseRecording();
            _localDuel.Finish(_battle.CurrentMatchState.Outcome);
            GD.Print($"[LocalAI] {_localDuel.Score}");
        }
        _screen = Screen.Results;
        _screenEpoch++;
        GD.Print("[MvpScreen] Results");
        _backdrop.Visible = true;
        if (_battle is not null)
            _battle.Visible = false;
        _resultIndex = 0;
        _hud.Visible = false;
        _ui.Visible = true;
        _audio.PlayBgm("res://data/audio/bgm/menu.mp3");
        Rebuild();
    }

    private static string RoundCall(RoundEndReason reason) => reason switch
    {
        RoundEndReason.Knockout => L10n.T("hud.ko"),
        RoundEndReason.DoubleKO => L10n.T("hud.doubleKo"),
        RoundEndReason.TimeOver => L10n.T("hud.timeOver"),
        RoundEndReason.TimeOverDraw => L10n.T("hud.timeDraw"),
        _ => L10n.T("hud.roundOver"),
    };

    private static string WinnerLine(RoundOutcome outcome) => outcome switch
    {
        RoundOutcome.P1Win => L10n.T("result.p1win"),
        RoundOutcome.P2Win => L10n.T("result.p2win"),
        RoundOutcome.DoubleKO => L10n.T("hud.doubleKo"),
        RoundOutcome.Draw => L10n.T("result.draw"),
        _ => "",
    };

    // ── training mode ─────────────────────────────────────────────

    private void ClearTrainingTracking()
    {
        _trainingLastDamage[0] = _trainingLastDamage[1] = 0;
        _trainingComboDamage[0] = _trainingComboDamage[1] = 0;
        _trainingPrevPower[0] = _trainingPrevPower[1] = -1;
        _trainingLastSpend[0] = _trainingLastSpend[1] = 0;
        _trainingLastGain[0] = _trainingLastGain[1] = 0;
        _trainingHitWindow = 0;
        _playedEvents.Clear();
        _hud.HideBanner();
    }

    /// <summary>重置位置/状态后直接继续练习：不重播开场/READY，也不停留在暂停菜单。</summary>
    private void ResumeTrainingAfterReset()
    {
        _introRound = _battle?.CurrentMatchState.RoundNumber ?? 1;
        _introTimer = 0;
        _introDone = true;
        _introActive = false;
        _fightPlayed = true;
        _phaseSeconds = 0;
        _battleSeconds = 0;
        ClearTrainingTracking();
        _battle?.SetInputLocked(false);
        _battle?.SetManagedPaused(false);
        _trainingRecordWasActive = false;
        _trainingPlaybackWasActive = false;
    }

    private void TickTraining(BattleScene battle, double delta)
    {
        MatchState state = battle.CurrentMatchState;
        BattleState? battleState = battle.CurrentBattleState;
        PlayMaxTransitions(battleState);
        _hud.UpdateDuel(state, battleState);

        if (_introRound != state.RoundNumber)
        {
            _introRound = state.RoundNumber;
            _introTimer = 0;
            _introDone = false;
            _fightPlayed = false;
            _phaseSeconds = 0;
            _hud.ShowBanner(L10n.T("hud.training"), L10n.StageName(Stage.StageId, Stage.DisplayName), GameUi.Gold);
            _audio.Round();
            battle.SetManagedPaused(true);
            battle.BeginOpeningInput();
            _introActive = true;
        }
        _introTimer += delta;
        if (!_introDone && _introTimer >= 0.9)
        {
            if (!_fightPlayed)
            {
                _hud.ShowBanner(L10n.T("hud.ready"), null, Colors.White);
                _audio.Fight();
                _fightPlayed = true;
            }
            if (_introTimer >= 1.55)
            {
                long perfUnpause = PerfProbe.Begin();
                _hud.HideBanner();
                _introDone = true;
                _introActive = false;
                battle.CompleteOpeningInput();
                battle.SetManagedPaused(false);
                PerfProbe.EndIfSlow("intro-unpause", perfUnpause, 1.0);
            }
        }
        LogTrainingRecorderTransitions(battle);
        UpdateTrainingHud(battle);
        PollEvents(battle);
    }

    private void LogTrainingRecorderTransitions(BattleScene battle)
    {
        DummyRecorder? recorder = battle.TrainingDirector?.Recorder;
        if (recorder is null)
            return;
        if (_trainingRecordWasActive && !recorder.Recording)
        {
            GD.Print($"[MvpTraining] record-stop frames={recorder.FrameCount} full={recorder.RecordingFull.ToString().ToLowerInvariant()}");
            _trainingRecordWasActive = false;
        }
        if (_trainingPlaybackWasActive && !recorder.Playing)
        {
            GD.Print($"[MvpTraining] playback-finished loops={recorder.CompletedLoops} mode={recorder.DirectionMode}");
            _trainingPlaybackWasActive = false;
        }
        _trainingRecordWasActive = recorder.Recording;
        _trainingPlaybackWasActive = recorder.Playing;
    }

    private void UpdateTrainingHud(BattleScene battle)
    {
        if (!_trainingInfoVisible)
        {
            _hud.SetTrainingVisible(false);
            return;
        }
        _hud.SetTrainingVisible(true);
        TrackTrainingPower(battle.CurrentBattleState);
        PlayMaxTransitions(battle.CurrentBattleState);
        TrainingDirector? director = battle.TrainingDirector;
        DummyRecorder? recorder = director?.Recorder;
        string recordStatus = recorder is null ? "-"
            : recorder.Recording ? $"{L10n.T("train.recording")} {recorder.FrameCount}f"
            : recorder.Playing ? $"{L10n.T("train.playing")}{(recorder.Loop ? " " + L10n.T("train.loop") : "")}"
            : recorder.HasRecording ? string.Format(L10n.T("train.recordFrames"), recorder.FrameCount)
            : L10n.T("train.recordIdle");
        string status = director is null ? ""
            : $"{L10n.T("versus.dummy")} {TrainingDirector.StanceName(director.Stance)}  ·  " +
              $"{L10n.T("train.guard")} {TrainingDirector.GuardName(director.Guard)}  ·  " +
              $"{L10n.T("train.regen")} {_trainingRegen}  ·  {SpotName(_trainingSpot)}  ·  {recordStatus}";
        if (director?.Stance == DummyStance.Ai)
            status += $"  ·  AI {TrainingDirector.DifficultyName(director.AiDifficulty)}/" +
                $"{TrainingDirector.TacticName(director.AiTactic)}" +
                (battle.TrainingDummyAiAction is { } action ? $" {action}" : "");
        _hud.UpdateTraining(BuildTrainingInfo(battle, 0), BuildTrainingInfo(battle, 1), status);
    }

    private string BuildTrainingInfo(BattleScene battle, int seat)
    {
        BattleState? state = battle.CurrentBattleState;
        FightRoster? roster = battle.CurrentDuelRoster;
        if (state is null)
            return L10n.T("train.noState");
        FighterState fighter = state.Fighter(seat);
        FighterDefinition? definition = roster?.Fighter(seat);
        FrameInput? input = battle.CurrentEffectiveInput;
        InputBits bits = input?.ForPlayer(seat) ?? InputBits.None;
        IReadOnlyList<FrameInput> history = battle.TrainingInputHistory;
        string recent = history.Count == 0 ? "-" :
            string.Join(" ", history.Skip(Math.Max(0, history.Count - 8))
                .Select(frame => BitsToken(frame.ForPlayer(seat))));
        MoveDefinition? move = fighter.MoveId is null ? null : definition?.FindMoveById(fighter.MoveId);
        string moveName = move is null ? L10n.T("train.idle")
            : DisplayMoveName(definition, move);
        string phase = L10n.T("phase." + fighter.LogicState);
        string frames = move is null ? "-"
            : string.Format(L10n.T("train.frameValue"),
                move.StartupFrames, move.ActiveFrames, move.RecoveryFrames);
        string stun = fighter.LogicState is FighterLogicState.Hitstun or FighterLogicState.AirHitstun
            ? $"{fighter.StunRemainingFrames}f"
            : fighter.LogicState is FighterLogicState.Blockstun or FighterLogicState.AirBlockstun
                ? $"{fighter.StunRemainingFrames}f" : "-";
        string label = seat == 0 ? "P1" : L10n.T("versus.dummy");
        ComboState offense = state.Fighter(1 - seat).Combo;
        int combo = offense.AttackerId == seat ? offense.Count : 0;
        string jump = fighter.JumpKind == JumpKind.None ? "-" : L10n.T("jump." + fighter.JumpKind);
        string velocity = $"{fighter.VelocityX.ToDouble():0.00}/{fighter.VelocityY.ToDouble():0.00}";
        string preJump = fighter.LogicState == FighterLogicState.PreJump
            ? $"{fighter.PhaseRemainingFrames}f" : "-";
        string airTime = fighter.IsAirborne ? $"{fighter.LogicStateTicks}f" : "-";
        string landing = fighter.LogicState is FighterLogicState.Landing or FighterLogicState.BackDashLanding
            or FighterLogicState.RunStop ? $"{fighter.StunRemainingFrames}f" : "-";

        TrainingStatsTracker? stats = battle.TrainingStats;
        int lastHit = stats?.LastHitDamage[seat] ?? _trainingLastDamage[seat];
        int comboDamage = stats?.ComboDamage[seat] ?? _trainingComboDamage[seat];
        int totalDamage = stats?.TotalDamage[seat] ?? 0;
        int spend = stats?.LastPowerSpend[seat] ?? _trainingLastSpend[seat];
        int gain = stats?.LastPowerGain[seat] ?? _trainingLastGain[seat];
        TrainingMoveOutcome outcome = stats?.LastOutcome[seat] ?? TrainingMoveOutcome.None;
        string outcomeText = L10n.T("train.outcome." + outcome.ToString().ToLowerInvariant());
        string hitAdv = AdvantageText(stats?.HitAdvantage[seat]);
        string blockAdv = AdvantageText(stats?.BlockAdvantage[seat]);
        double attackScale = DamageScaleValue(definition?.DamageRules?.AttackMultiplier);
        double defenseScale = DamageScaleValue(roster?.Fighter(1 - seat).DamageRules?.DefenseMultiplier);
        double effectiveScale = attackScale * defenseScale;
        return $"{label}   {moveName}\n" +
            $"{L10n.T("train.input")}  {BitsToken(bits)}   {L10n.T("train.history")}  {recent}\n" +
            $"{L10n.T("train.phase")}  {phase}  {L10n.T("train.tick")} {fighter.MoveElapsedFrames}  " +
            $"{L10n.T("train.phaseRemaining")} {fighter.PhaseRemainingFrames}f\n" +
            $"{frames}    {L10n.T("train.stun")} {stun}\n" +
            $"{L10n.T("train.movement")}  {phase}  {L10n.T("train.jumpType")} {jump}  " +
            $"{L10n.T("train.velocity")} {velocity}\n" +
            $"{L10n.T("train.preJump")} {preJump}  {L10n.T("train.airTime")} {airTime}  " +
            $"{L10n.T("train.landingRecovery")} {landing}\n" +
            $"{L10n.T("train.combo")} {combo}    {L10n.T("train.outcome")} {outcomeText}\n" +
            $"{L10n.T("train.hitAdv")} {hitAdv}    {L10n.T("train.blockAdv")} {blockAdv}\n" +
            $"{L10n.T("train.lastHit")} {lastHit}   {L10n.T("train.comboDamage")} {comboDamage}   " +
            $"{L10n.T("train.totalDamage")} {totalDamage}\n" +
            $"{L10n.T("train.damageScale")}  x{effectiveScale:0.00}  " +
            $"({L10n.T("train.attackScale")} x{attackScale:0.00} / {L10n.T("train.defenseScale")} x{defenseScale:0.00})\n" +
            $"{L10n.T("train.power")}  {fighter.Power}/{FighterState.MaxPower}   " +
            $"{L10n.T("hud.maxState")} {(fighter.MaxModeActive ? $"{fighter.MaxModeRemainingFrames}f" : L10n.T("off"))}\n" +
            $"{L10n.T("train.cost")} {spend}   {L10n.T("train.gain")} {gain}\n" +
            $"{L10n.T("train.position")}  {fighter.PositionXUnits},{fighter.PositionYUnits}   " +
            $"{L10n.T("train.health")} {fighter.Health}/{fighter.MaxHealth}";
    }

    private static string AdvantageText(int? frames) =>
        frames is { } value ? (value > 0 ? "+" : "") + value + "f" : "—";

    private static string DisplayMoveName(FighterDefinition? definition, MoveDefinition move)
    {
        if (!string.IsNullOrWhiteSpace(move.DisplayName))
            return move.DisplayName!;
        return L10n.MoveNameOrNull(move.MoveId) ?? MoveListBuilder.FallbackName(move.MoveId, definition?.FighterId ?? "");
    }

    private static double DamageScaleValue(DamageRatio? ratio) =>
        ratio is { } value && value.Denominator != 0 ? value.Numerator / (double)value.Denominator : 1.0;

    private static string DamageScale(DamageRatio? ratio) => DamageScaleValue(ratio).ToString("0.00");

    /// <summary>训练数据：能量变化来自权威状态；命中窗口内记录回气，负变化记录爆气/超必杀消费。</summary>
    private bool _p1MaxActive, _p2MaxActive;

    /// <summary>MAX 进入瞬间由 TerryMaxActivate750 的 moveSounds 播放原版爆气采样；
    /// 这里只同步训练面板的显示状态，计时完全取自权威快照。</summary>
    private void PlayMaxTransitions(BattleState? state)
    {
        if (state is null)
        {
            _p1MaxActive = _p2MaxActive = false;
            return;
        }
        _p1MaxActive = state.Fighter(0).MaxModeActive;
        _p2MaxActive = state.Fighter(1).MaxModeActive;
    }

    private void TrackTrainingPower(BattleState? state)
    {
        if (state is null)
            return;
        for (int seat = 0; seat < 2; seat++)
        {
            int power = state.Fighter(seat).Power;
            if (_trainingPrevPower[seat] >= 0)
            {
                int delta = power - _trainingPrevPower[seat];
                if (delta < 0)
                    _trainingLastSpend[seat] = -delta;
                else if (delta > 0 && _trainingHitWindow > 0)
                    _trainingLastGain[seat] = delta;
            }
            _trainingPrevPower[seat] = power;
        }
        if (_trainingHitWindow > 0)
            _trainingHitWindow--;
    }

    private static string BitsToken(InputBits bits)
    {
        string dir = "";
        if ((bits & InputBits.Left) != 0) dir += "←";
        if ((bits & InputBits.Right) != 0) dir += "→";
        if ((bits & InputBits.Up) != 0) dir += "↑";
        if ((bits & InputBits.Down) != 0) dir += "↓";
        string buttons = "";
        if ((bits & InputBits.LightPunch) != 0) buttons += "A";
        if ((bits & InputBits.LightKick) != 0) buttons += "B";
        if ((bits & InputBits.HeavyPunch) != 0) buttons += "C";
        if ((bits & InputBits.HeavyKick) != 0) buttons += "D";
        if (dir.Length == 0 && buttons.Length == 0)
            return "·";
        return dir + buttons;
    }

    private static string SpotName(int spot) => spot switch
    {
        0 => L10n.T("spot.left"), 2 => L10n.T("spot.right"),
        3 => L10n.T("spot.throw"), 4 => L10n.T("spot.guard"), _ => L10n.T("spot.center"),
    };

    private DummyRecorder? TrainingRecorder => _battle?.TrainingDirector?.Recorder;

    private void ToggleTrainingRecording()
    {
        if (_mode != MatchMode.Training || _battle?.TrainingDirector is not { } director)
            return;
        DummyRecorder recorder = director.Recorder;
        if (recorder.Recording)
        {
            recorder.StopRecording();
            _trainingRecordWasActive = false;
            GD.Print($"[MvpTraining] record-stop frames={recorder.FrameCount} full={recorder.RecordingFull.ToString().ToLowerInvariant()}");
            _audio.Confirm();
        }
        else
        {
            int logic = _battle.CurrentBattleState?.Frame ?? 0;
            recorder.StartRecording(logic);
            _trainingRecordWasActive = true;
            _trainingPlaybackWasActive = false;
            GD.Print($"[MvpTraining] record-start logic={logic} mode={recorder.DirectionMode}");
            _audio.Confirm();
        }
    }

    private void StartTrainingPlayback(bool loop)
    {
        if (_mode != MatchMode.Training || _battle?.TrainingDirector is not { } director)
            return;
        DummyRecorder recorder = director.Recorder;
        if (!recorder.HasRecording)
        {
            GD.Print("[MvpTraining] playback-unavailable");
            _audio.Back();
            return;
        }
        if (recorder.StartPlayback(loop))
        {
            _trainingPlaybackWasActive = true;
            _trainingRecordWasActive = false;
            GD.Print($"[MvpTraining] playback-start loop={loop.ToString().ToLowerInvariant()} " +
                $"frames={recorder.FrameCount} mode={recorder.DirectionMode}");
            _audio.Confirm();
        }
    }

    private void StopTrainingPlayback()
    {
        if (TrainingRecorder is not { } recorder)
            return;
        recorder.StopPlayback();
        _trainingPlaybackWasActive = false;
        GD.Print("[MvpTraining] playback-stop");
        _audio.Back();
    }

    private void ToggleTrainingLoopPlayback()
    {
        if (TrainingRecorder is not { } recorder)
            return;
        if (recorder.Playing && recorder.Loop)
            StopTrainingPlayback();
        else
            StartTrainingPlayback(true);
    }

    private void ClearTrainingRecording()
    {
        if (TrainingRecorder is not { } recorder)
            return;
        recorder.Clear();
        _trainingRecordWasActive = false;
        _trainingPlaybackWasActive = false;
        GD.Print("[MvpTraining] record-clear");
        _audio.Confirm();
    }

    private void OpenTrainingMenu()
    {
        _trainingMenu = true;
        _trainingMoveList = false;
        _trainingIndex = 0;
        _trainingRowScroll = 0;
        _hud.Visible = false;
        _ui.Visible = true;
        ClearUi();
        BuildTrainingMenu();
        GD.Print("[MvpTraining] menu open");
        _audio.Confirm();
    }

    private void CloseTrainingMenu()
    {
        _trainingMenu = false;
        _trainingMoveList = false;
        ClearUi();
        _ui.Visible = false;
        _hud.Visible = true;
        GD.Print("[MvpTraining] menu close");
        if (_battle?.ManagedPaused == false)
            ClosePause();
        else
        {
            _hud.SetPauseItems(PauseItems(), _pauseIndex);
            _hud.ShowPause(true);
        }
    }

    private void ClearUi()
    {
        foreach (Node child in _ui.GetChildren())
        {
            _ui.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static readonly int[] TrainingRegenSteps = { 0, 1, 2, 4, 8 };

    private string[] TrainingRows()
    {
        TrainingDirector? director = _battle?.TrainingDirector;
        DummyRecorder? recorder = director?.Recorder;
        string stance = director is null ? L10n.T("stance.stand") : TrainingDirector.StanceName(director.Stance);
        string guard = director is null ? L10n.T("guard.never") : TrainingDirector.GuardName(director.Guard);
        string aiLevel = TrainingDirector.DifficultyName(director?.AiDifficulty ?? AiDifficulty.Normal);
        string aiTactic = TrainingDirector.TacticName(director?.AiTactic ?? AiTactic.Balanced);
        string recordStatus = recorder is null ? L10n.T("train.recordIdle")
            : recorder.Recording
                ? $"{L10n.T("train.recording")} ({string.Format(L10n.T("train.recordFrames"), recorder.FrameCount)})"
            : recorder.HasRecording
                ? string.Format(L10n.T("train.recordFrames"), recorder.FrameCount)
                : L10n.T("train.recordIdle");
        string playStatus = recorder is { Playing: true } ? L10n.T("train.stopPlay") : L10n.T("train.playOnce");
        string loopStatus = recorder is { Playing: true, Loop: true } ? L10n.T("train.stopPlay") : L10n.T("train.playLoop");
        DummyRecordDirectionMode directionMode = recorder?.DirectionMode ?? DummyRecordDirectionMode.Relative;
        string directionText = directionMode == DummyRecordDirectionMode.Relative
            ? L10n.T("train.dirRelative") : L10n.T("train.dirWorld");
        return new[]
        {
            $"{L10n.T("train.stance")}      {stance}",
            $"{L10n.T("train.guard")}      {guard}",
            $"{L10n.T("train.regen")}      {string.Format(L10n.T("train.regenValue"), _trainingRegen)}",
            $"{L10n.T("train.powerP1")}      {_trainingPowerP1}",
            $"{L10n.T("train.powerP2")}      {_trainingPowerP2}",
            $"{L10n.T("train.infinitePower")}      {(_trainingInfinitePower ? L10n.T("on") : L10n.T("off"))}",
            $"{L10n.T("train.restorePower")}      {L10n.T("train.enter")}",
            $"{L10n.T("train.resetPower")}      {L10n.T("train.enter")}",
            $"{L10n.T("train.scenario")}      {ScenarioName(_trainingScenario)}",
            $"{L10n.T("train.resetPos")}    {SpotName(_trainingSpot)}",
            $"{L10n.T("train.data")}      {(_trainingInfoVisible ? L10n.T("on") : L10n.T("off"))}",
            $"{L10n.T("train.hitbox")}      {(_trainingHitboxes ? L10n.T("on") : L10n.T("off"))}",
            $"{L10n.T("train.aiDifficulty")}      {aiLevel}",
            $"{L10n.T("train.aiTactic")}      {aiTactic}",
            $"{L10n.T("train.powerRegen")}      {string.Format(L10n.T("train.powerRegenValue"), _trainingPowerRegen)}",
            $"{L10n.T("train.record")}      {(recorder?.Recording == true ? L10n.T("train.recordStop") : L10n.T("train.recordStart"))} · {recordStatus}",
            $"{L10n.T("train.playOnce")}      {playStatus}",
            $"{L10n.T("train.playLoop")}      {loopStatus}",
            $"{L10n.T("train.recordDir")}      {directionText}",
            $"{L10n.T("train.clearRecord")}      {L10n.T("train.enter")}",
            L10n.T("train.backPause"),
        };
    }

    private static string ScenarioName(int scenario) => scenario switch
    {
        1 => L10n.T("scenario.throw"),
        2 => L10n.T("scenario.tech"),
        3 => L10n.T("scenario.guardCancel"),
        _ => L10n.T("scenario.none"),
    };

    private const int TrainingVisibleRows = 14;

    private void BuildTrainingMenu()
    {
        _backdrop.Dimmed = true;
        AddCentered(L10n.T("train.title"), 44, 46, _extra, Colors.White);
        var panel = AddPanel(new Rect2(270, 100, 740, 560), GameUi.Panel,
            new Color(1, 1, 1, 0.16f), 14);
        string[] rows = TrainingRows();
        int maxScroll = Math.Max(0, rows.Length - TrainingVisibleRows);
        if (_trainingIndex < _trainingRowScroll)
            _trainingRowScroll = _trainingIndex;
        else if (_trainingIndex >= _trainingRowScroll + TrainingVisibleRows)
            _trainingRowScroll = _trainingIndex - TrainingVisibleRows + 1;
        _trainingRowScroll = Math.Clamp(_trainingRowScroll, 0, maxScroll);
        AddLabel(panel, $"{_trainingIndex + 1}/{rows.Length}", new Vector2(620, 18),
            new Vector2(96, 24), 14, _bold, GameUi.Muted, HorizontalAlignment.Right);
        for (int visible = 0; visible < TrainingVisibleRows; visible++)
        {
            int i = _trainingRowScroll + visible;
            if (i >= rows.Length)
                break;
            bool selected = i == _trainingIndex;
            AddLabel(panel, (selected ? "▶  " : "    ") + rows[i],
                new Vector2(34, 18 + visible * 31), new Vector2(650, 29),
                selected ? 22 : 18, selected ? _extra : _bold,
                selected ? GameUi.Gold : GameUi.Text);
        }
        if (_trainingRowScroll > 0)
            AddLabel(panel, "▲", new Vector2(686, 16), new Vector2(28, 22), 14, _bold, GameUi.Muted,
                HorizontalAlignment.Center);
        if (_trainingRowScroll < maxScroll)
            AddLabel(panel, "▼", new Vector2(686, 446), new Vector2(28, 22), 14, _bold, GameUi.Muted,
                HorizontalAlignment.Center);
        AddLabel(panel, L10n.T("train.help"),
            new Vector2(34, 512), new Vector2(670, 28), 13, _regular, GameUi.Muted,
            HorizontalAlignment.Center);
    }

    private void RefreshTrainingMenu()
    {
        if (!_trainingMenu)
            return;
        ClearUi();
        BuildTrainingMenu();
    }

    private void HandleTrainingMenuInput(MenuInput input)
    {
        int count = TrainingRows().Length;
        switch (input.Command)
        {
            case MenuCommand.Up:
                _trainingIndex = (_trainingIndex + count - 1) % count;
                _audio.Move();
                ClearUi();
                BuildTrainingMenu();
                break;
            case MenuCommand.Down:
                _trainingIndex = (_trainingIndex + 1) % count;
                _audio.Move();
                ClearUi();
                BuildTrainingMenu();
                break;
            case MenuCommand.Left:
                AdjustTrainingRow(-1);
                break;
            case MenuCommand.Right:
                AdjustTrainingRow(1);
                break;
            case MenuCommand.Confirm:
                ActivateTrainingRow();
                break;
            case MenuCommand.Back:
            case MenuCommand.Pause:
                CloseTrainingMenu();
                _audio.Back();
                break;
        }
    }

    private void AdjustTrainingRow(int delta)
    {
        if (_battle?.TrainingDirector is not { } director)
            return;
        switch (_trainingIndex)
        {
            case 0:
                int stanceCount = Enum.GetValues<DummyStance>().Length;
                director.Stance = (DummyStance)(((int)director.Stance + delta + stanceCount) % stanceCount);
                break;
            case 1:
                int guardCount = Enum.GetValues<DummyGuard>().Length;
                director.Guard = (DummyGuard)(((int)director.Guard + delta + guardCount) % guardCount);
                break;
            case 2:
                _trainingRegen = CycleFrom(TrainingRegenSteps, _trainingRegen, delta);
                _battle.SetTrainingRecovery(_trainingRegen);
                break;
            case 3:
                _trainingPowerP1 = CyclePower(_trainingPowerP1, delta);
                _battle.SetTrainingPower(_trainingPowerP1, null);
                break;
            case 4:
                _trainingPowerP2 = CyclePower(_trainingPowerP2, delta);
                _battle.SetTrainingPower(null, _trainingPowerP2);
                break;
            case 5:
                _trainingInfinitePower = !_trainingInfinitePower;
                _battle.SetTrainingInfinitePower(_trainingInfinitePower);
                break;
            case 8:
                _trainingScenario = (_trainingScenario + delta + 4) % 4;
                break;
            case 9:
                _trainingSpot = (_trainingSpot + delta + 5) % 5;
                break;
            case 12:
                director.AiDifficulty = (AiDifficulty)(((int)director.AiDifficulty + delta + 4) % 4);
                break;
            case 13:
                director.AiTactic = (AiTactic)(((int)director.AiTactic + delta + 3) % 3);
                break;
            case 14:
                _trainingPowerRegen = CycleFrom(TrainingRegenSteps, _trainingPowerRegen, delta);
                _battle.SetTrainingPowerRecovery(_trainingPowerRegen);
                break;
            case 18:
                if (director.Recorder is { } modeRecorder)
                {
                    modeRecorder.DirectionMode = modeRecorder.DirectionMode == DummyRecordDirectionMode.Relative
                        ? DummyRecordDirectionMode.World : DummyRecordDirectionMode.Relative;
                }
                break;
            default:
                return;
        }
        GD.Print($"[MvpTraining] menu index={_trainingIndex} stance={director.Stance} " +
            $"guard={director.Guard} power=({_trainingPowerP1},{_trainingPowerP2}) " +
            $"infinite={_trainingInfinitePower} scenario={_trainingScenario} spot={_trainingSpot} " +
            $"ai={director.AiDifficulty}/{director.AiTactic} powerRegen={_trainingPowerRegen} " +
            $"recordDir={director.Recorder.DirectionMode}");
        _audio.Move();
        ClearUi();
        BuildTrainingMenu();
    }

    private static int CycleFrom(int[] values, int current, int delta)
    {
        int index = Array.IndexOf(values, current);
        return values[(Math.Max(0, index) + delta + values.Length) % values.Length];
    }

    private static int CyclePower(int current, int delta)
    {
        int[] values = { 0, 500, 1000, 2000, 3000 };
        int index = Array.IndexOf(values, current);
        return values[(Math.Max(0, index) + delta + values.Length) % values.Length];
    }

    private void ActivateTrainingRow()
    {
        switch (_trainingIndex)
        {
            case 6:
                _trainingPowerP1 = _trainingPowerP2 = FighterState.MaxPower;
                _battle?.SetTrainingPower(FighterState.MaxPower, FighterState.MaxPower);
                GD.Print("[MvpTraining] restore-power");
                _audio.Confirm();
                RefreshTrainingMenu();
                break;
            case 7:
                _trainingPowerP1 = _trainingPowerP2 = 0;
                _battle?.SetTrainingPower(0, 0);
                GD.Print("[MvpTraining] reset-power");
                _audio.Confirm();
                RefreshTrainingMenu();
                break;
            case 8:
                ApplyTrainingScenario();
                ResumeTrainingAfterReset();
                CloseTrainingMenu();
                _audio.Confirm();
                break;
            case 9:
                GD.Print($"[MvpTraining] reset-position={SpotName(_trainingSpot)}");
                _battle?.ResetTrainingPositions(_trainingSpot);
                ResumeTrainingAfterReset();
                CloseTrainingMenu();
                _audio.Confirm();
                break;
            case 10:
                _trainingInfoVisible = !_trainingInfoVisible;
                _hud.SetTrainingVisible(_trainingInfoVisible);
                _audio.Confirm();
                RefreshTrainingMenu();
                break;
            case 11:
                _trainingHitboxes = !_trainingHitboxes;
                _battle?.SetDebugBoxes(_trainingHitboxes);
                _audio.Confirm();
                RefreshTrainingMenu();
                break;
            case 12:
            case 13:
            case 14:
                AdjustTrainingRow(1);
                break;
            case 15:
                ToggleTrainingRecording();
                RefreshTrainingMenu();
                break;
            case 16:
                StartTrainingPlayback(false);
                RefreshTrainingMenu();
                break;
            case 17:
                ToggleTrainingLoopPlayback();
                RefreshTrainingMenu();
                break;
            case 18:
                AdjustTrainingRow(1);
                break;
            case 19:
                ClearTrainingRecording();
                RefreshTrainingMenu();
                break;
            case 20:
                CloseTrainingMenu();
                _audio.Confirm();
                break;
        }
    }

    private void ApplyTrainingScenario()
    {
        if (_battle?.TrainingDirector is not { } director)
            return;
        int spot = _trainingScenario switch
        {
            1 or 2 => 3,
            3 => 4,
            _ => _trainingSpot,
        };
        director.Stance = _trainingScenario switch
        {
            2 => DummyStance.Throw,
            3 => DummyStance.Rush,
            _ => DummyStance.Stand,
        };
        director.Guard = DummyGuard.Never;
        _trainingSpot = spot;
        _battle.ResetTrainingPositions(spot);
        if (_trainingScenario == 3)
        {
            _trainingPowerP1 = 1000;
            _battle.SetTrainingPower(1000, null);
        }
        GD.Print($"[MvpTraining] scenario={_trainingScenario} stance={director.Stance} spot={spot}");
    }

    // ── dynamic move list ─────────────────────────────────────────

    private static readonly MoveListPage[] MoveListCategories = Enum.GetValues<MoveListPage>();
    private const int MoveListVisibleRows = 3;
    private const int MoveListRowHeight = 152;

    private void OpenMoveList(bool fromTraining)
    {
        if (_battle?.CurrentActiveRoster is null) return;
        _moveListFromTraining = fromTraining;
        _trainingMoveList = true;
        _trainingMenu = false;
        _moveListSeat = 0;
        _moveListCategory[0] = _moveListCategory[1] = 0;
        _moveListScroll[0] = _moveListScroll[1] = 0;
        _hud.ShowPause(false);
        _hud.Visible = false;
        _ui.Visible = true;
        ClearUi();
        BuildMoveList();
        GD.Print(fromTraining ? "[MvpTraining] move-list" : "[MvpPause] move-list");
        _audio.Confirm();
    }

    private void CloseMoveList()
    {
        _trainingMoveList = false;
        ClearUi();
        if (_moveListFromTraining)
        {
            _trainingMenu = true;
            BuildTrainingMenu();
        }
        else
        {
            _ui.Visible = false;
            _hud.Visible = true;
            _hud.SetPauseItems(PauseItems(), _pauseIndex);
            _hud.ShowPause(true);
        }
        // The pause owns both locks. Only ClosePause may resume gameplay.
        _audio.Back();
    }

    private IReadOnlyList<MoveListRow> MoveListFor(int seat) =>
        _battle?.CurrentActiveRoster is { } roster
            ? MoveListBuilder.BuildRows(roster, seat, L10n.Lookup)
            : Array.Empty<MoveListRow>();

    private void BuildMoveList()
    {
        if (_battle?.CurrentActiveRoster is not { } roster) return;
        _backdrop.Dimmed = true;
        _ui.AddChild(new ColorRect { Color = new Color(0.02f, 0.025f, 0.05f, 0.92f),
            Size = new Vector2(1280, 720), MouseFilter = MouseFilterEnum.Ignore });
        AddLabel(_ui, L10n.T("move.title"), new Vector2(34, 10), new Vector2(236, 58),
            36, _extra, GameUi.Gold);

        // One full-width table instead of two cramped columns. Each seat keeps its own page.
        for (int seat = 0; seat < 2; seat++)
        {
            bool active = seat == _moveListSeat;
            RosterEntry entry = _roster.Get(roster.Fighter(seat).FighterId);
            string side = seat == 0 ? "P1" : _mode switch
            {
                MatchMode.Training => L10n.T("versus.dummy"),
                MatchMode.Cpu => L10n.T("versus.cpu"),
                _ => "P2",
            };
            Panel tab = AddPanel(new Rect2(280 + seat * 490, 12, 478, 56),
                active ? GameUi.PanelSoft : GameUi.Panel, active ? GameUi.Gold : null);
            AddLabel(tab, $"{side}  {entry.LocalName}  ·  {L10n.ModeName(entry.Mode)}",
                new Vector2(10, 4), new Vector2(458, 48), 22, _bold, active ? GameUi.Gold : GameUi.Text,
                HorizontalAlignment.Center).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        }

        Panel panel = AddPanel(new Rect2(32, 82, 1216, 568), GameUi.Panel, radius: 12);
        int index = _moveListCategory[_moveListSeat];
        MoveListPage category = MoveListCategories[index];
        var filtered = MoveListFor(_moveListSeat).Where(item => item.Page == category).ToArray();
        int start = _moveListScroll[_moveListSeat] = Math.Clamp(_moveListScroll[_moveListSeat], 0,
            Math.Max(0, filtered.Length - MoveListVisibleRows));
        AddLabel(panel, $"◀   {CategoryName(category)}   {index + 1}/{MoveListCategories.Length}   ▶",
            new Vector2(180, 6), new Vector2(856, 42), 25, _bold, Colors.White, HorizontalAlignment.Center);
        string page = filtered.Length == 0 ? "0 / 0"
            : $"{start + 1}–{Math.Min(start + MoveListVisibleRows, filtered.Length)} / {filtered.Length}";
        AddLabel(panel, page, new Vector2(1012, 9), new Vector2(184, 36), 19, _bold,
            GameUi.Text, HorizontalAlignment.Right);

        void Cell(string text, int x, int width, int y, int size, Color color, bool centered = false)
        {
            // Keep the main timing values at 25 px. Only exceptionally long localized
            // names and variant labels need to fit within their own column.
            while (size > 19 && _bold.GetStringSize(text, HorizontalAlignment.Left, -1, size).X > width) size--;
            AddLabel(panel, text, new Vector2(x, y), new Vector2(width, 36), size, _bold, color,
                centered ? HorizontalAlignment.Center : HorizontalAlignment.Left);
        }
        void Timing(string startup, string active, string recovery, string buffer, string cancel, string block, string hit, int y, bool header)
        {
            int size = header ? 19 : 25;
            Color color = header ? GameUi.Muted : GameUi.Text;
            Cell(startup, 465, 68, y, size, color, true);
            Cell(active, 533, 70, y, size, color, true);
            Cell(recovery, 603, 80, y, size, color, true);
            Cell(buffer, 683, 78, y, size, header || buffer == "0" ? GameUi.Muted : GameUi.Cyan, true);
            Cell(cancel, 761, 155, y, size, header || cancel == "—" ? GameUi.Muted : GameUi.Cyan, true);
            Cell(block, 916, 135, y, size, header || block == "—" ? GameUi.Muted : GameUi.Text, true);
            Cell(hit, 1051, 147, y, size, header || hit == "—" ? GameUi.Muted : GameUi.Text, true);
        }
        Cell(L10n.T("move.col.input"), 20, 196, 48, 19, GameUi.Muted);
        Cell(L10n.T("move.col.name"), 219, 245, 48, 19, GameUi.Muted);
        Timing(L10n.T("move.col.startup"), L10n.T("move.col.active"), L10n.T("move.col.recovery"),
            L10n.T("move.col.buffer"), L10n.T("move.col.cancel"), L10n.T("move.col.blockstun"), L10n.T("move.col.hitstun"), 48, true);
        if (filtered.Length == 0)
            AddLabel(panel, L10n.T("move.empty"), new Vector2(18, 268), new Vector2(1180, 46),
                24, _regular, GameUi.Muted, HorizontalAlignment.Center);
        for (int row = 0; row < MoveListVisibleRows && start + row < filtered.Length; row++)
        {
            MoveListRow data = filtered[start + row];
            MoveListEntry item = data.Entry;
            int y = 89 + row * MoveListRowHeight;
            panel.AddChild(new ColorRect { Position = new Vector2(14, y), Size = new Vector2(1188, 1),
                Color = new Color(1, 1, 1, 0.14f), MouseFilter = MouseFilterEnum.Ignore });
            string detail = MoveEntryDetail(item);
            string cancelDetail = CancelConditionDetail(data);
            if (cancelDetail.Length > 0)
                detail = detail.Length == 0 ? cancelDetail : detail + "   ·   " + cancelDetail;
            string name = item.Name;
            if (data.Move.MaximumStartBodyDistance is not null)
                name = $"{L10n.T("move.close")}  {name}";
            else if (data.IsFarVariant)
                name = $"{L10n.T("move.far")}  {name}";
            int baseline = y + 5;
            Cell(item.Notation.Length > 0 ? item.Notation : L10n.T("move.autoDerived"), 20, 196, baseline,
                23, GameUi.Gold);
            Cell(name, 219, 245, baseline, 23, GameUi.Text);
            var stun = StunTiming(data);
            Timing(data.StartupFrames.ToString(), data.ActiveFrames.ToString(),
                data.FrameData.RecoveryUntilLanding ? L10n.T("move.untilLand") : data.RecoveryFrames.ToString(),
                data.ActionBufferFrames.ToString(), CancelFrameDetail(data), stun.Block, stun.Hit, baseline, false);
            AddLabel(panel, detail, new Vector2(20, y + 41), new Vector2(1178, 30), 18, _regular,
                new Color(0.76f, 0.81f, 0.90f));
            AddLabel(panel, FrameWindowDetail(data.FrameData) + stun.Detail, new Vector2(20, y + 75),
                new Vector2(1178, 30), 19, _regular, GameUi.Cyan);
            AddLabel(panel, FrameChainDetail(data), new Vector2(20, y + 109),
                new Vector2(1178, 30), 18, _regular, GameUi.Muted);
        }
        AddCentered(L10n.T("move.subtitle"), 650, 17, _regular, GameUi.Muted);
        AddCentered(L10n.T("move.help"), 680, 19, _bold, GameUi.Text);
    }

    // Consecutive identical outcomes share one label. Never sum stun across contacts:
    // each contact resets the defender's timer and projectile windows may be alternatives.
    private static (string Block, string Hit, string Detail) StunTiming(MoveListRow row)
    {
        var spans = row.FrameData.StunWindows;
        if (spans.Count == 0) return ("—", "—", "");
        var block = new List<string>();
        var hit = new List<string>();
        var detail = new List<string>();
        foreach (var span in spans)
        {
            string guard = span.BlockstunFrames?.ToString() ?? L10n.T("move.unblockable");
            string landed = span.UntilLanding ? L10n.T("move.untilLand")
                : span.HitstunFrames?.ToString() ?? L10n.T("move.knockdown");
            bool newGuard = block.Count == 0 || block[^1] != guard;
            bool newHit = hit.Count == 0 || hit[^1] != landed;
            if (block.Count > 0 && (newGuard || newHit))
            {
                string change = span.ProjectileAge is { } age
                    ? string.Format(L10n.T("move.projectileAge"), span.OwnerFrames.First, age.First)
                    : string.Format(L10n.T("move.stunFrom"), span.OwnerFrames.First);
                if (newGuard) change += $"  {L10n.T("move.col.blockstun")} {guard}";
                if (newHit) change += $"  {L10n.T("move.col.hitstun")} {landed}";
                detail.Add(change);
            }
            if (newGuard) block.Add(guard);
            if (newHit) hit.Add(landed);
        }
        if (row.AutoAirTechOnAirHit) detail.Add(L10n.T("move.autoAirTech"));
        else if (spans.All(s => s.Source == MoveStunSource.Throw))
        {
            if (spans.Any(s => s.UntilLanding)) detail.Add(L10n.T("move.throwRelease"));
        }
        else if (spans.Any(s => s.AllowsAirTech)) detail.Add(L10n.T("move.canAirTech"));
        else if (spans.Any(s => s.LaunchOnAirborneOnly)) detail.Add(L10n.T("move.airLaunch"));
        else if (spans.Any(s => s.HitstunFrames.HasValue)) detail.Add(L10n.T("move.airHit"));
        return (string.Join("/", block), string.Join("/", hit),
            detail.Count == 0 ? "" : "   ·   " + string.Join("   ·   ", detail));
    }

    private static string FrameWindowDetail(MoveFrameData data)
    {
        string Windows(string key, IReadOnlyList<MoveFrameWindow> windows) =>
            windows.Count == 0 ? "" : $"{L10n.T(key)} F{string.Join(", ", windows)}";
        var parts = new[] { Windows("move.strike", data.StrikeWindows), Windows("move.grab", data.ThrowWindows),
            Windows("move.emit", data.EmissionWindows) }.Where(p => p.Length > 0);
        return data.HasOffense ? string.Join("   ·   ", parts) : L10n.T("move.noAttack");
    }

    private static string FrameChainDetail(MoveListRow row)
    {
        if (row.FrameData.RecoveryUntilLanding) return L10n.T("move.airRecovery");
        string Range(IEnumerable<int> values)
        {
            int min = values.Min(), max = values.Max();
            return min == max ? $"{min}" : $"{min}–{max}";
        }
        string state = string.Format(L10n.T("move.stateTotal"), row.FrameData.TotalFrames);
        if (row.Chains.Count == 0) return state;
        var whiff = row.Chains.Single(c => c.Outcome == "whiff");
        var contact = row.Chains.Where(c => c.Outcome == "contact").ToArray();
        string hit = contact.Length == 0 ? "" : string.Format(L10n.T("move.chainContact"),
            Range(contact.Select(c => c.TotalFrames)), Range(contact.Select(c => c.RecoveryFrames)));
        return state + "   ·   " + string.Format(L10n.T("move.chainWhiff"), whiff.TotalFrames, whiff.RecoveryFrames) + hit;
    }

    private static string CancelFrameDetail(MoveListRow row)
    {
        if (row.CancelCoversWholeMove)
            return L10n.T("move.cancelWholeColumn") + " 1–" + row.FrameData.TotalFrames.ToString();
        if (row.CancelWindows.Count == 0)
            return "—";
        return string.Join(", ", row.CancelWindows.Take(2)) + (row.CancelWindows.Count > 2 ? "…" : "");
    }

    private static string CancelConditionDetail(MoveListRow row)
    {
        var parts = new List<string>();
        void Add(string key, IReadOnlyList<MoveFrameWindow> windows)
        {
            if (windows.Count > 0) parts.Add(L10n.T(key) + " " + string.Join(", ", windows));
        }
        Add("move.cancelWhiff", row.CancelWhiffWindows);
        Add("move.cancelHit", row.CancelHitWindows);
        Add("move.cancelBlock", row.CancelBlockWindows);
        Add("move.cancelReversal", row.CancelReversalWindows);
        return string.Join("   ·   ", parts);
    }

    private static string CategoryName(MoveListPage category) =>
        L10n.T("move.category." + category.ToString().ToLowerInvariant());

    private static string MoveEntryDetail(MoveListEntry entry)
    {
        var parts = new List<string>();
        if (entry.PowerCost > 0)
            parts.Add(string.Format(L10n.T("move.cond.cost"), entry.PowerCost));
        if (entry.PowerCostInMaxMode is int maxCost)
            parts.Add(string.Format(L10n.T("move.cond.costMax"), maxCost));
        MoveListCondition conditions = entry.Conditions;
        if ((conditions & MoveListCondition.RequiresMaxMode) != 0)
            parts.Add(L10n.T("move.cond.requiresMax"));
        if ((conditions & MoveListCondition.HasMaxStateVariant) != 0)
        {
            string variants = entry.VariantNames.Count > 0
                ? string.Join("/", entry.VariantNames) : L10n.T("move.cond.requiresMax");
            parts.Add(string.Format(L10n.T("move.cond.maxVariant"), variants));
        }
        if ((conditions & MoveListCondition.RequiresNoMaxMode) != 0)
            parts.Add(L10n.T("move.cond.requiresNoMax"));
        if ((conditions & MoveListCondition.ClearsMaxMode) != 0)
            parts.Add(L10n.T("move.cond.clearsMax"));
        if ((conditions & MoveListCondition.MaxTier) != 0)
            parts.Add(L10n.T("move.cond.maxTier"));
        if ((conditions & MoveListCondition.PotentialTier) != 0)
            parts.Add(L10n.T("move.cond.potentialTier"));
        if ((conditions & MoveListCondition.HasGuardCancel) != 0)
            parts.Add(L10n.T("move.cond.guardCancel"));
        if ((conditions & MoveListCondition.RequiresNoActiveProjectiles) != 0)
            parts.Add(L10n.T("move.cond.noProjectiles"));
        if ((conditions & MoveListCondition.DistanceRestricted) != 0)
            parts.Add(L10n.T("move.cond.distance"));
        if ((conditions & MoveListCondition.AirOnly) != 0)
            parts.Add(L10n.T("move.cond.air"));
        if ((conditions & MoveListCondition.CrouchOnly) != 0)
            parts.Add(L10n.T("move.cond.crouch"));
        if ((conditions & MoveListCondition.Charge) != 0)
            parts.Add(L10n.T("move.cond.charge"));
        if (entry.IsFollowUp && entry.ParentNotation is { Length: > 0 } parent)
            parts.Add(string.Format(L10n.T("move.cond.parent"), parent));
        else if (entry.VariantNames.Count > 0 &&
                 (conditions & MoveListCondition.HasMaxStateVariant) == 0)
            parts.Add(string.Format(L10n.T("move.cond.variants"), string.Join("/", entry.VariantNames)));
        return string.Join(" · ", parts);
    }

    private void SwitchMoveListSeat()
    {
        _moveListSeat = 1 - _moveListSeat;
        GD.Print($"[MvpTraining] move-list seat={_moveListSeat}");
        _audio.Move();
        ClearUi();
        BuildMoveList();
    }

    private void ChangeMoveListCategory(int delta)
    {
        int count = MoveListCategories.Length;
        _moveListCategory[_moveListSeat] =
            ((_moveListCategory[_moveListSeat] + delta) % count + count) % count;
        _moveListScroll[_moveListSeat] = 0;
        GD.Print($"[MvpTraining] move-list seat={_moveListSeat} category={MoveListCategories[_moveListCategory[_moveListSeat]]}");
        _audio.Move();
        ClearUi();
        BuildMoveList();
    }

    /// <summary>出招表翻页：按当前席位/分类把滚动限制在真实条目范围内，列表末尾不产生空白页。</summary>
    private void ScrollMoveList(int delta)
    {
        MoveListPage category = MoveListCategories[
            Math.Clamp(_moveListCategory[_moveListSeat], 0, MoveListCategories.Length - 1)];
        int total = MoveListFor(_moveListSeat).Count(item => item.Page == category);
        int maxScroll = Math.Max(0, total - MoveListVisibleRows);
        int next = Math.Clamp(_moveListScroll[_moveListSeat] + delta, 0, maxScroll);
        if (next == _moveListScroll[_moveListSeat])
            return;
        _moveListScroll[_moveListSeat] = next;
        GD.Print($"[MvpTraining] move-list scroll seat={_moveListSeat} offset={next} max={maxScroll}");
        _audio.Move();
        ClearUi();
        BuildMoveList();
    }

    private void PollEvents(BattleScene battle)
    {
        if (_mode == MatchMode.Team)
        {
            foreach (TeamMatchEvent matchEvent in battle.LastTeamEvents)
            {
                BattleEvent e = matchEvent.BoutEvent;
                string key = $"B{matchEvent.BoutNumber}:{e.EventId}:{e.Type}";
                if (!_playedEvents.Add(key))
                    continue;
                HandleEvent(e);
            }
        }
        else
        {
            foreach (MatchEvent matchEvent in battle.LastDuelEvents)
            {
                BattleEvent e = matchEvent.RoundEvent;
                string key = $"R{matchEvent.RoundNumber}:{e.EventId}:{e.Type}";
                if (!_playedEvents.Add(key))
                    continue;
                HandleEvent(e);
            }
        }
    }

    private void HandleEvent(BattleEvent e)
    {
        if (OS.GetCmdlineUserArgs().Contains("--audio-audit"))
            GD.Print($"[AudioCue] frame={e.Frame} event={e.EventId} type={e.Type} source={e.SourceFighterId} target={e.TargetFighterId}");
        if (_mode == MatchMode.Training &&
            e.Type is BattleEventType.Hit or BattleEventType.ThrowHit or BattleEventType.ThrowDamage or BattleEventType.ProjectileHit)
        {
            if (e.SourceFighterId is 0 or 1)
            {
                if (_battle?.CurrentBattleState is { } state && e.TargetFighterId is 0 or 1 &&
                    state.Fighter(e.TargetFighterId).Combo.Count <= 1)
                    _trainingComboDamage[e.SourceFighterId] = 0;
                _trainingLastDamage[e.SourceFighterId] = e.Amount;
                _trainingComboDamage[e.SourceFighterId] += e.Amount;
                _trainingHitWindow = 8;
            }
        }
        switch (e.Type)
        {
            case BattleEventType.Hit:
            case BattleEventType.ThrowHit:
            case BattleEventType.ThrowDamage:
            case BattleEventType.ProjectileHit:
                _audio.Hit();
                break;
            case BattleEventType.Blocked:
            case BattleEventType.ProjectileBlocked:
                _audio.Guard();
                break;
            case BattleEventType.Reversed:
            case BattleEventType.ProjectileReversed:
                _hud.FlashReversal(L10n.T("hud.reversal"));
                break;
            case BattleEventType.StrikeClash:
            case BattleEventType.ProjectileClash:
                _hud.FlashReversal(L10n.T("hud.clash"));
                break;
            case BattleEventType.Knockout:
            case BattleEventType.DoubleKnockout:
                _audio.Ko();
                break;
        }
    }
}
