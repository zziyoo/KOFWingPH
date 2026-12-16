using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Team;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private sealed record KeyRow(string Label, int Player, FightAction? Fight, MenuAction? Menu,
        string? Special = null);

    private string[] PauseItems() => _mode == MatchMode.Training
        ? new[] { L10n.T("pause.resume"), L10n.T("pause.training"), L10n.T("pause.reset"),
            L10n.T("pause.charSelect"), L10n.T("pause.mainMenu") }
        : new[] { L10n.T("pause.resume"), L10n.T("pause.restart"), L10n.T("pause.charSelect"),
            L10n.T("pause.mainMenu") };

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
        var build = GameUi.Label("KOF '98 · TERRY BOGARD", 16, _regular,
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
        AddLabel(_ui, "TERRY", new Vector2(884, 662), new Vector2(260, 34), 28, _extra,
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
        AddLabel(info, "TERRY", new Vector2(20, 288), new Vector2(290, 40), 34, _extra, Colors.White,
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
        for (int i = 0; i < count; i++)
        {
            bool selected = Selectable[i].FighterId == entry.FighterId;
            var card = new Panel
            {
                Position = new Vector2(22 + i * 192, 288),
                Size = new Vector2(178, 46),
            };
            card.AddThemeStyleboxOverride("panel", GameUi.PanelStyle(
                selected ? new Color(0.26f, 0.10f, 0.10f, 0.95f) : new Color(0.05f, 0.06f, 0.09f, 0.8f),
                selected ? GameUi.Accent : new Color(1, 1, 1, 0.10f), 8, 2, 8));
            panel.AddChild(card);
            AddLabel(card, (i + 1) + "  " + L10n.ModeName(Selectable[i].Mode),
                new Vector2(10, 6), new Vector2(156, 32), 17, selected ? _extra : _bold,
                selected ? GameUi.Gold : GameUi.Muted);
        }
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
        AddLabel(foot,
            "P1  " + KeyList(_bindings.Keys(0, FightAction.Up)) + "/" +
            KeyList(_bindings.Keys(0, FightAction.Down)) + " " + L10n.T("select.slot") + "   " +
            KeyList(_bindings.Keys(0, FightAction.Left)) + "/" +
            KeyList(_bindings.Keys(0, FightAction.Right)) + " " + L10n.T("select.change") + "   " +
            L10n.T("select.anyAttack") +
            "        P2  " + KeyList(_bindings.Keys(1, FightAction.Up)) + "/" +
            KeyList(_bindings.Keys(1, FightAction.Down)) + " " + L10n.T("select.slot") + "   " +
            KeyList(_bindings.Keys(1, FightAction.Left)) + "/" +
            KeyList(_bindings.Keys(1, FightAction.Right)) + " " + L10n.T("select.change") + "   " +
            L10n.T("select.anyAttack"),
            new Vector2(24, 14), new Vector2(1130, 24), 15, _bold, GameUi.Text);
        AddLabel(foot, _p1Ready && _p2Ready
                ? L10n.T("team.ready")
                : L10n.T("team.notReady"),
            new Vector2(24, 46), new Vector2(1130, 24), 16, _extra,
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
        _backdrop.Dimmed = true;
        _backdrop.Art = LoadTex("res://data/ui/wing/title-galaxy.png");
        _backdrop.ArtOpacity = 0.68f;
        var left = AddPanel(new Rect2(70, 96, 470, 530), GameUi.Panel,
            new Color(1, 1, 1, 0.14f), 14);
        left.AddChild(GameUi.Image(P1Entry.PortraitPath, new Rect2(28, 24, 200, 240)));
        AddLabel(left, P1Entry.LocalName, new Vector2(244, 40), new Vector2(200, 46), 36, _extra,
            Colors.White);
        AddLabel(left, P1Entry.LocalSubtitle, new Vector2(244, 88), new Vector2(200, 24), 90 > 0 ? 15 : 15,
            _bold, GameUi.Gold);
        left.AddChild(GameUi.Image(P1Entry.FullBodyPath, new Rect2(28, 284, 250, 210)));
        AddLabel(left, "P1", new Vector2(300, 300), new Vector2(140, 40), 38, _extra, GameUi.Accent,
            HorizontalAlignment.Right);
        if (_mode == MatchMode.Team)
            AddLabel(left, TeamLine(_p1Team), new Vector2(250, 490), new Vector2(190, 22), 13,
                _regular, GameUi.Muted);

        var right = AddPanel(new Rect2(740, 96, 470, 530), GameUi.Panel,
            new Color(1, 1, 1, 0.14f), 14);
        right.AddChild(GameUi.Image(P2Entry.PortraitPath, new Rect2(242, 24, 200, 240), flipH: true));
        AddLabel(right, P2Entry.LocalName, new Vector2(26, 40), new Vector2(200, 46), 36, _extra,
            Colors.White, HorizontalAlignment.Right);
        AddLabel(right, P2Entry.LocalSubtitle, new Vector2(26, 88), new Vector2(200, 24), 15, _bold,
            GameUi.Gold, HorizontalAlignment.Right);
        var img = GameUi.Image(P2Entry.FullBodyPath, new Rect2(192, 284, 250, 210), flipH: true);
        img.Modulate = new Color(0.74f, 0.84f, 1f);
        right.AddChild(img);
        AddLabel(right, _mode == MatchMode.Cpu ? L10n.T("versus.cpu") : _mode == MatchMode.Training ? L10n.T("versus.dummy") : L10n.T("versus.p2"),
            new Vector2(10, 300), new Vector2(180, 40), 32, _extra, GameUi.Accent,
            _mode == MatchMode.Training ? HorizontalAlignment.Left : HorizontalAlignment.Left);
        if (_mode == MatchMode.Team)
            AddLabel(right, TeamLine(_p2Team), new Vector2(30, 490), new Vector2(190, 22), 13,
                _regular, GameUi.Muted);

        AddLabel(_ui, "VS", new Vector2(540, 270), new Vector2(200, 120), 82, _extra,
            GameUi.Accent, HorizontalAlignment.Center);
        AddLabel(_ui, L10n.StageName(Stage.StageId, Stage.DisplayName), new Vector2(340, 630), new Vector2(600, 40),
            26, _bold, GameUi.Gold, HorizontalAlignment.Center);
        AddLabel(_ui, L10n.T("versus.ready"), new Vector2(340, 666), new Vector2(600, 28), 16, _regular,
            GameUi.Muted, HorizontalAlignment.Center);
    }

    private string TeamLine(int[] team) =>
        string.Join(" · ", team.Select(i => Selectable[i].LocalName + " " +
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
        FightAction.MaxActivate,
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
        AddLabel(panel, "P1  " + L10n.T("device.keyboard"), new Vector2(30, 276), new Vector2(440, 24), 15,
            _bold, GameUi.Gold);
        AddLabel(panel, "P2  " + L10n.T("device.keyboard"), new Vector2(510, 276), new Vector2(440, 24), 15,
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
        _battle.SetInputLocked(true);
        _battle.SetManagedPaused(true);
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
        if (_introActive)
        {
            _battle?.SetManagedPaused(true);
        }
        else
        {
            _battle?.SetManagedPaused(false);
            _battle?.SetInputLocked(false);
        }
        _audio.Back();
    }

    private void ConfirmPause()
    {
        GD.Print($"[MvpPause] confirm index={_pauseIndex} mode={_mode}");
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
                    _trainingLastDamage[0] = _trainingLastDamage[1] = 0;
                    _trainingComboDamage[0] = _trainingComboDamage[1] = 0;
                    _trainingPrevPower[0] = _trainingPrevPower[1] = -1;
                    _trainingLastSpend[0] = _trainingLastSpend[1] = 0;
                    _trainingLastGain[0] = _trainingLastGain[1] = 0;
                    _trainingHitWindow = 0;
                    _playedEvents.Clear();
                    _hud.HideBanner();
                    _audio.Confirm();
                    break;
                case 3:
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
            case 3:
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
        {
            _trainingLastDamage[0] = _trainingLastDamage[1] = 0;
            _trainingComboDamage[0] = _trainingComboDamage[1] = 0;
            _trainingPrevPower[0] = _trainingPrevPower[1] = -1;
            _trainingLastSpend[0] = _trainingLastSpend[1] = 0;
            _trainingLastGain[0] = _trainingLastGain[1] = 0;
            _trainingHitWindow = 0;
        }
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
                _introActive = true;
            }
            _introTimer += delta;
            if (!_introDone && _introTimer >= 0.9)
            {
                if (!_fightPlayed)
                {
                    _hud.ShowBanner("FIGHT!", null, Colors.White);
                    _audio.Fight();
                    _fightPlayed = true;
                }
                if (_introTimer >= 1.55)
                {
                    long perfUnpause = PerfProbe.Begin();
                    _hud.HideBanner();
                    _introDone = true;
                    _introActive = false;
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
                    $"SCORE  P1 {state.P1Wins} : {state.P2Wins} P2", GameUi.Gold);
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
                }, $"FINAL SCORE  {state.P1Wins} : {state.P2Wins}", GameUi.Gold);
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
                _hud.ShowBanner($"BOUT {state.BoutNumber}", WinnerLine(state.LastBoutOutcome), GameUi.Gold);
                _audio.Round();
                battle.SetManagedPaused(true);
                _introActive = true;
            }
            _introTimer += delta;
            if (!_introDone && _introTimer >= 0.9)
            {
                if (!_fightPlayed)
                {
                    _hud.ShowBanner("FIGHT!", null, Colors.White);
                    _audio.Fight();
                    _fightPlayed = true;
                }
                if (_introTimer >= 1.55)
                {
                    long perfUnpause = PerfProbe.Begin();
                    _hud.HideBanner();
                    _introDone = true;
                    _introActive = false;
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
                    $"P1 {state.P1?.RemainingCount ?? 0} LEFT   ·   P2 {state.P2?.RemainingCount ?? 0} LEFT",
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
        RoundEndReason.Knockout => "K.O.",
        RoundEndReason.DoubleKO => "DOUBLE K.O.",
        RoundEndReason.TimeOver => "TIME OVER",
        RoundEndReason.TimeOverDraw => "TIME OVER · DRAW",
        _ => "ROUND OVER",
    };

    private static string WinnerLine(RoundOutcome outcome) => outcome switch
    {
        RoundOutcome.P1Win => "P1 WINS",
        RoundOutcome.P2Win => "P2 WINS",
        RoundOutcome.DoubleKO => "DOUBLE K.O.",
        RoundOutcome.Draw => "DRAW",
        _ => "",
    };

    // ── training mode ─────────────────────────────────────────────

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
            _introActive = true;
        }
        _introTimer += delta;
        if (!_introDone && _introTimer >= 0.9)
        {
            if (!_fightPlayed)
            {
                _hud.ShowBanner("READY", null, Colors.White);
                _audio.Fight();
                _fightPlayed = true;
            }
            if (_introTimer >= 1.55)
            {
                long perfUnpause = PerfProbe.Begin();
                _hud.HideBanner();
                _introDone = true;
                _introActive = false;
                battle.SetManagedPaused(false);
                PerfProbe.EndIfSlow("intro-unpause", perfUnpause, 1.0);
            }
        }
        UpdateTrainingHud(battle);
        PollEvents(battle);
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
        string status = director is null ? ""
            : $"{L10n.T("versus.dummy")} {TrainingDirector.StanceName(director.Stance)}  ·  " +
              $"{L10n.T("train.guard")} {TrainingDirector.GuardName(director.Guard)}  ·  " +
              $"{L10n.T("train.regen")} {_trainingRegen}  ·  {SpotName(_trainingSpot)}";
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
        string moveName = move is null ? L10n.T("train.idle") : FriendlyMove(move.MoveId);
        string phase = L10n.T("phase." + fighter.LogicState);
        string frames = move is null ? "-"
            : $"{move.StartupFrames}/{move.ActiveFrames}/{move.RecoveryFrames}";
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
        return $"{label}   {moveName}\n" +
            $"{L10n.T("train.input")}  {BitsToken(bits)}    {L10n.T("train.history")}  {recent}\n" +
            $"{L10n.T("train.phase")}  {phase}  {L10n.T("train.tick")} {fighter.MoveElapsedFrames}  (S/A/R {frames})\n" +
            $"{L10n.T("train.movement")}  {phase}  {L10n.T("train.jumpType")} {jump}  " +
            $"{L10n.T("train.velocity")} {velocity}\n" +
            $"{L10n.T("train.preJump")} {preJump}  {L10n.T("train.airTime")} {airTime}  " +
            $"{L10n.T("train.landingRecovery")} {landing}\n" +
            $"{L10n.T("train.stun")}  {stun}    {L10n.T("train.combo")} {combo}\n" +
            $"{L10n.T("train.lastHit")}  {_trainingLastDamage[seat]}    " +
            $"{L10n.T("train.comboDamage")}  {_trainingComboDamage[seat]}\n" +
            $"POWER  {fighter.Power}/{FighterState.MaxPower}   " +
            $"MAX  {(fighter.MaxModeActive ? $"ON {fighter.MaxModeRemainingFrames}f" : "OFF")}   " +
            $"COST  {_trainingLastSpend[seat]}   GAIN  {_trainingLastGain[seat]}\n" +
            $"DMG  x{DamageScale(definition?.DamageRules?.AttackMultiplier)}   " +
            $"DEF  x{DamageScale(definition?.DamageRules?.DefenseMultiplier)}   " +
            $"POS  {fighter.PositionXUnits},{fighter.PositionYUnits}   HP {fighter.Health}/{fighter.MaxHealth}";
    }

    private static string DamageScale(DamageRatio? ratio) =>
        ratio is { } value ? (value.Numerator / (double)value.Denominator).ToString("0.00") : "1.00";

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

    private void TrackTrainingPower(BattleState? state)    {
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

    private static string FriendlyMove(string moveId) => L10n.MoveName(moveId);

    private static string SpotName(int spot) => spot switch
    {
        0 => L10n.T("spot.left"), 2 => L10n.T("spot.right"),
        3 => L10n.T("spot.throw"), 4 => L10n.T("spot.guard"), _ => L10n.T("spot.center"),
    };

    private void OpenTrainingMenu()
    {
        _trainingMenu = true;
        _trainingMoveList = false;
        _trainingIndex = 0;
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
        ClosePause();
    }

    private void ClearUi()
    {
        foreach (Node child in _ui.GetChildren())
        {
            _ui.RemoveChild(child);
            child.QueueFree();
        }
    }

    private string[] TrainingRows()
    {
        TrainingDirector? director = _battle?.TrainingDirector;
        string stance = director is null ? "STAND" : TrainingDirector.StanceName(director.Stance);
        string guard = director is null ? "NEVER" : TrainingDirector.GuardName(director.Guard);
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
            $"{L10n.T("train.resetState")}    {L10n.T("train.enter")}",
            $"{L10n.T("train.data")}      {(_trainingInfoVisible ? L10n.T("on") : L10n.T("off"))}",
            $"{L10n.T("train.hitbox")}      {(_trainingHitboxes ? L10n.T("on") : L10n.T("off"))}",
            $"{L10n.T("train.moveList")}      {L10n.T("train.enter")}",
            L10n.T("train.resume"),
        };
    }

    private static string ScenarioName(int scenario) => scenario switch
    {
        1 => L10n.T("scenario.throw"),
        2 => L10n.T("scenario.tech"),
        3 => L10n.T("scenario.guardCancel"),
        _ => L10n.T("scenario.none"),
    };

    private void BuildTrainingMenu()
    {
        _backdrop.Dimmed = true;
        AddCentered(L10n.T("train.title"), 44, 46, _extra, Colors.White);
        var panel = AddPanel(new Rect2(270, 100, 740, 560), GameUi.Panel,
            new Color(1, 1, 1, 0.16f), 14);
        string[] rows = TrainingRows();
        for (int i = 0; i < rows.Length; i++)
        {
            bool selected = i == _trainingIndex;
            AddLabel(panel, (selected ? "▶  " : "    ") + rows[i], new Vector2(34, 20 + i * 33),
                new Vector2(690, 30), selected ? 24 : 19, selected ? _extra : _bold,
                selected ? GameUi.Gold : GameUi.Text);
        }
        AddLabel(panel, L10n.T("train.help"),
            new Vector2(34, 520), new Vector2(690, 24), 14, _regular, GameUi.Muted,
            HorizontalAlignment.Center);
    }

    private void HandleTrainingMenuInput(MenuInput input)
    {
        switch (input.Command)
        {
            case MenuCommand.Up:
                _trainingIndex = (_trainingIndex + TrainingRows().Length - 1) % TrainingRows().Length;
                _audio.Move();
                ClearUi();
                BuildTrainingMenu();
                break;
            case MenuCommand.Down:
                _trainingIndex = (_trainingIndex + 1) % TrainingRows().Length;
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
                director.Guard = (DummyGuard)(((int)director.Guard + delta + 3) % 3);
                break;
            case 2:
                int[] regen = { 0, 1, 2, 4, 8 };
                int current = Array.IndexOf(regen, _trainingRegen);
                _trainingRegen = regen[(Math.Max(0, current) + delta + regen.Length) % regen.Length];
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
            default:
                return;
        }
        GD.Print($"[MvpTraining] menu index={_trainingIndex} stance={director.Stance} " +
            $"guard={director.Guard} power=({_trainingPowerP1},{_trainingPowerP2}) " +
            $"infinite={_trainingInfinitePower} scenario={_trainingScenario} spot={_trainingSpot}");
        _audio.Move();
        ClearUi();
        BuildTrainingMenu();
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
                ClearUi();
                BuildTrainingMenu();
                break;
            case 7:
                _trainingPowerP1 = _trainingPowerP2 = 0;
                _battle?.SetTrainingPower(0, 0);
                GD.Print("[MvpTraining] reset-power");
                _audio.Confirm();
                ClearUi();
                BuildTrainingMenu();
                break;
            case 8:
                ApplyTrainingScenario();
                _audio.Confirm();
                break;
            case 9:
                GD.Print($"[MvpTraining] reset-position={SpotName(_trainingSpot)}");
                _battle?.ResetTrainingPositions(_trainingSpot);
                _battle?.SetManagedPaused(true);
                _introActive = true;
                ResetBattlePresentation();
                _audio.Confirm();
                break;
            case 10:
                GD.Print("[MvpTraining] reset-state");
                _battle?.ResetTrainingState();
                _battle?.SetManagedPaused(true);
                _introActive = true;
                ResetBattlePresentation();
                _audio.Confirm();
                break;
            case 11:
                _trainingInfoVisible = !_trainingInfoVisible;
                _hud.SetTrainingVisible(_trainingInfoVisible);
                _audio.Confirm();
                ClearUi();
                BuildTrainingMenu();
                break;
            case 12:
                _trainingHitboxes = !_trainingHitboxes;
                _battle?.SetDebugBoxes(_trainingHitboxes);
                _audio.Confirm();
                ClearUi();
                BuildTrainingMenu();
                break;
            case 13:
                GD.Print("[MvpTraining] move-list");
                _trainingMoveList = true;
                _trainingMenu = false;
                _moveListScroll = 0;
                ClearUi();
                BuildMoveList();
                _audio.Confirm();
                break;
            case 14:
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
        _battle.SetManagedPaused(true);
        _introActive = true;
        ResetBattlePresentation();
    }

    private void BuildMoveList()
    {
        _backdrop.Dimmed = true;
        AddCentered(L10n.T("move.title"), 28, 42, _extra, Colors.White);
        AddCentered(L10n.T("move.subtitle"),
            68, 14, _bold, GameUi.Muted);
        var left = AddPanel(new Rect2(26, 104, 604, 570), GameUi.Panel,
            new Color(1, 1, 1, 0.14f), 12);
        var right = AddPanel(new Rect2(650, 104, 604, 570), GameUi.Panel,
            new Color(1, 1, 1, 0.14f), 12);
        AddLabel(left, "P1  " + P1Entry.LocalName + "  ·  " + L10n.ModeName(P1Entry.Mode),
            new Vector2(18, 10), new Vector2(560, 26), 18, _bold, GameUi.Gold);
        AddLabel(right, L10n.T("versus.dummy") + "  " + P2Entry.LocalName + "  ·  " + L10n.ModeName(P2Entry.Mode),
            new Vector2(18, 10), new Vector2(560, 26), 18, _bold, GameUi.Gold);
        FightRoster? roster = _battle?.CurrentDuelRoster;
        if (roster is not null)
        {
            AddMoveLines(left, roster.Fighter(0));
            AddMoveLines(right, roster.Fighter(1));
        }
        AddCentered(L10n.T("move.back"), 682, 15, _regular, GameUi.Muted);
    }

    private void AddMoveLines(Node panel, FighterDefinition definition)
    {
        const int perColumn = 16;
        int i = 0;
        int skip = _moveListScroll;

        void AddRow(string notation, string name, string detail)
        {
            if (skip > 0)
            {
                skip--;
                return;
            }
            int column = i / perColumn;
            if (column > 1)
                return;
            int row = i % perColumn;
            float x = column == 0 ? 14 : 306;
            float y = 44 + row * 30;
            AddLabel(panel, notation, new Vector2(x, y), new Vector2(110, 22), 14,
                _bold, GameUi.Gold);
            AddLabel(panel, name, new Vector2(x + 112, y), new Vector2(150, 22), 13,
                _bold, GameUi.Text);
            AddLabel(panel, detail, new Vector2(x + 112, y + 15), new Vector2(150, 16), 10,
                _regular, GameUi.Muted);
            i++;
        }

        // 移动条目来自权威 MovementDefinition（不是静态文案）：奔跑/急退仅在配置启用时列出。
        if (definition.Movement.AdvancedMovement is { } advanced)
        {
            AddRow("66", L10n.T("move.run"),
                $"{advanced.RunStartupFrames}/{advanced.RunMinimumFrames}/{advanced.RunStopFrames}");
            AddRow("44", L10n.T("move.backdash"),
                $"{advanced.BackDashStartupFrames}/{advanced.BackDashLandingFrames}");
        }
        AddRow("↑", L10n.T("move.jumpNormal"), L10n.T("move.movementHeader"));
        AddRow("↑(短)", L10n.T("move.jumpHop"), L10n.T("move.movementHeader"));
        AddRow("↓↑(短)", L10n.T("move.jumpHyperHop"), L10n.T("move.movementHeader"));
        AddRow("↓↑(长)", L10n.T("move.jumpSuperJump"), L10n.T("move.movementHeader"));

        // R9：超必杀与必杀技优先展示；MAX 自动变体（RequiresMaxMode）与接触分支
        // 不作为独立指令列出，避免出招表出现同一输入的两行。
        static int Rank(MoveDefinition move, FighterDefinition fighter)
        {
            if (move.PowerCost > 0 || move.MaxMode is not null || move.RequiresMaxMode ||
                move.PowerCostInMaxMode is not null)
                return 0;
            CommandDefinition? command = fighter.Commands
                .FirstOrDefault(c => c.CommandId == move.CommandId);
            if (move.Throws.Count > 0 || command is { DirectionSequence.Count: > 0 })
                return 1;
            return 2;
        }

        foreach (MoveDefinition move in definition.Moves
                     .Where(move => !move.IsFollowUp && !move.RequiresMaxMode)
                     .OrderBy(move => Rank(move, definition))
                     .ThenBy(move => move.MoveId, StringComparer.Ordinal))
        {
            CommandDefinition? command = definition.Commands
                .FirstOrDefault(c => c.CommandId == move.CommandId);
            string notation = command is null ? move.CommandId : CommandNotation(command);
            AddRow(notation, FriendlyMove(move.MoveId),
                $"{move.StartupFrames}/{move.ActiveFrames}/{move.RecoveryFrames}");
            if (i >= perColumn * 2)
                break;
        }
    }

    private static string CommandNotation(CommandDefinition command)
    {
        string dirs = string.Join("", command.DirectionSequence.Select(d => d switch
        {
            CommandDirection.Forward => "→",
            CommandDirection.Back => "←",
            CommandDirection.Up => "↑",
            CommandDirection.Down => "↓",
            CommandDirection.UpForward => "↗",
            CommandDirection.UpBack => "↖",
            CommandDirection.DownForward => "↘",
            CommandDirection.DownBack => "↙",
            _ => "·",
        }));
        string buttons = "";
        if ((command.RequiredButtons & InputBits.LightPunch) != 0) buttons += "A";
        if ((command.RequiredButtons & InputBits.LightKick) != 0) buttons += "B";
        if ((command.RequiredButtons & InputBits.HeavyPunch) != 0) buttons += "C";
        if ((command.RequiredButtons & InputBits.HeavyKick) != 0) buttons += "D";
        return dirs + buttons;
    }

    /// <summary>出招表翻页：上下方向键滚动可见条目，不改变任何战斗状态。</summary>
    private void ScrollMoveList(int delta)
    {
        int next = Math.Max(0, _moveListScroll + delta);
        if (next == _moveListScroll)
            return;
        _moveListScroll = next;
        _audio.Move();
        ClearUi();
        BuildMoveList();
    }

    private int _moveListScroll;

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
                _hud.FlashReversal("REVERSAL");
               break;
            case BattleEventType.StrikeClash:
            case BattleEventType.ProjectileClash:
                _hud.FlashReversal("CLASH");
                break;
            case BattleEventType.Knockout:
            case BattleEventType.DoubleKnockout:
                _audio.Ko();
                break;
        }
    }
}
