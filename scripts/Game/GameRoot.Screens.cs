using Godot;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Team;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private sealed record KeyRow(string Label, int Player, FightAction? Fight, MenuAction? Menu,
        string? Special = null);

    private static readonly string[] PauseItems =
    {
        "RESUME", "RESTART", "CHARACTER SELECT", "MAIN MENU",
    };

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

    private static string KeyList(IReadOnlyList<Key> keys) => string.Join(" / ", keys.Select(k => k switch
    {
        Key.Up => "UP", Key.Down => "DOWN", Key.Left => "LEFT", Key.Right => "RIGHT",
        Key.Enter => "ENTER", Key.Escape => "ESC", Key.Semicolon => ";", Key.Comma => ",",
        Key.Period => ".", Key.Slash => "/", Key.Backspace => "BACKSPACE",
        _ => k.ToString().ToUpperInvariant(),
    }));

    private void BuildTitle()
    {
        _backdrop.Dimmed = false;
        var title = GameUi.Label("NEWKOF", 132, _extra, Colors.White);
        title.Position = new Vector2(96, 120);
        title.Size = new Vector2(760, 160);
        _ui.AddChild(title);
        var line = new ColorRect { Color = GameUi.Accent, Position = new Vector2(102, 278),
            Size = new Vector2(520, 6) };
        _ui.AddChild(line);
        var sub = GameUi.Label("A KOF-STYLE FIGHTING GAME", 28, _bold, GameUi.Muted);
        sub.Position = new Vector2(102, 296);
        sub.Size = new Vector2(760, 40);
        _ui.AddChild(sub);
        var build = GameUi.Label("MVP-A  ·  STAGE 33 COMBAT CORE  ·  GODOT 4.7 MONO", 16, _regular,
            new Color(0.64f, 0.69f, 0.8f));
        build.Position = new Vector2(102, 344);
        build.Size = new Vector2(760, 28);
        _ui.AddChild(build);
        var prompt = GameUi.Label("PRESS ENTER / J", 32, _extra, GameUi.Gold,
            HorizontalAlignment.Left);
        prompt.Position = new Vector2(102, 448);
        prompt.Size = new Vector2(520, 48);
        _ui.AddChild(prompt);
        var foot = GameUi.Label("FAN PROJECT · INTERNAL TEST BUILD", 15, _regular, GameUi.Muted);
        foot.Position = new Vector2(28, 682);
        foot.Size = new Vector2(700, 24);
        _ui.AddChild(foot);

        var card = AddPanel(new Rect2(872, 128, 310, 470), GameUi.PanelSoft,
            new Color(1, 1, 1, 0.18f), 14);
        AddLabel(card, "ROSTER", new Vector2(20, 18), new Vector2(260, 28), 18, _bold, GameUi.Gold);
        AddLabel(card, "2 FIGHTER CONFIGS", new Vector2(20, 44), new Vector2(260, 24), 14, _regular,
            GameUi.Muted);
        AddLabel(card, "3 STAGES", new Vector2(20, 70), new Vector2(260, 24), 14, _regular,
            GameUi.Muted);
        var image = GameUi.Image(P1Entry.PortraitPath, new Rect2(65, 112, 180, 216));
        card.AddChild(image);
        AddLabel(card, "TERRY", new Vector2(20, 344), new Vector2(270, 40), 32, _extra, Colors.White,
            HorizontalAlignment.Center);
        AddLabel(card, "DEFAULT / MODE 2", new Vector2(20, 384), new Vector2(270, 24), 15, _bold,
            GameUi.Muted, HorizontalAlignment.Center);
        AddLabel(card, "VERSUS · CPU · 3V3", new Vector2(20, 416), new Vector2(270, 24), 14, _regular,
            GameUi.Muted, HorizontalAlignment.Center);
    }

    private void BuildMainMenu()
    {
        _backdrop.Dimmed = false;
        var logo = GameUi.Label("NEWKOF", 64, _extra, Colors.White);
        logo.Position = new Vector2(88, 54);
        logo.Size = new Vector2(520, 78);
        _ui.AddChild(logo);
        var line = new ColorRect { Color = GameUi.Accent, Position = new Vector2(94, 132),
            Size = new Vector2(390, 4) };
        _ui.AddChild(line);
        var menuPanel = AddPanel(new Rect2(88, 178, 540, 390), GameUi.Panel,
            new Color(1, 1, 1, 0.14f), 12);
        List<MenuItem> items = MainItems();
        for (int i = 0; i < items.Count; i++)
        {
            MenuItem item = items[i];
            bool selected = i == _mainIndex;
            Color color = !item.Enabled ? new Color(0.42f, 0.45f, 0.54f)
                : selected ? GameUi.Gold : GameUi.Text;
            string prefix = selected ? "▶  " : "    ";
            string suffix = !item.Enabled ? "   (NOT AVAILABLE)" : "";
            AddLabel(menuPanel, prefix + item.Label + suffix, new Vector2(28, 18 + i * 58),
                new Vector2(480, 50), selected ? 30 : 27, selected ? _extra : _bold, color);
            if (selected)
            {
                var bar = new ColorRect { Color = GameUi.Accent, Position = new Vector2(0, 18 + i * 58),
                    Size = new Vector2(6, 50) };
                menuPanel.AddChild(bar);
            }
        }

        var info = AddPanel(new Rect2(812, 176, 370, 392), GameUi.PanelSoft,
            new Color(1, 1, 1, 0.14f), 12);
        AddLabel(info, "BATTLE CORE", new Vector2(24, 20), new Vector2(320, 26), 16, _bold, GameUi.Gold);
        AddLabel(info, "STAGE 33 LOCKED BUILD", new Vector2(24, 50), new Vector2(320, 24), 14,
            _regular, GameUi.Muted);
        AddLabel(info, "TERRY · DEFAULT / MODE 2", new Vector2(24, 92), new Vector2(320, 24), 17,
            _bold, GameUi.Text);
        AddLabel(info, "MAPS: 3 IMPORTED STAGES", new Vector2(24, 122), new Vector2(320, 24), 17,
            _bold, GameUi.Text);
        AddLabel(info, "CAMERA · HUD · INPUT · AUDIO", new Vector2(24, 152), new Vector2(320, 24), 17,
            _bold, GameUi.Text);
        var rule = new ColorRect { Color = new Color(1, 1, 1, 0.12f), Position = new Vector2(24, 194),
            Size = new Vector2(320, 2) };
        info.AddChild(rule);
        AddLabel(info, "CURRENT RULES", new Vector2(24, 210), new Vector2(320, 26), 16, _bold, GameUi.Gold);
        AddLabel(info, $"FIRST TO {_settings.RoundsToWin}  ·  {_settings.RoundTimeSeconds}s",
            new Vector2(24, 242), new Vector2(320, 26), 18, _bold, GameUi.Text);
        AddLabel(info, $"AI: {AiName(_settings.AiDifficulty)}", new Vector2(24, 274),
            new Vector2(320, 24), 16, _regular, GameUi.Muted);
        AddLabel(info, "Settings are saved automatically.", new Vector2(24, 330), new Vector2(320, 24),
            14, _regular, GameUi.Muted);

        var foot = GameUi.Label("UP / DOWN  SELECT      ENTER  CONFIRM      ESC  BACK", 17,
            _regular, new Color(0.72f, 0.76f, 0.86f));
        foot.Position = new Vector2(92, 620);
        foot.Size = new Vector2(800, 26);
        _ui.AddChild(foot);
        AddLabel(_ui, "STAGE 33 FORMAL PASS  ·  a0137f0", new Vector2(880, 620),
            new Vector2(310, 24), 14, _regular, GameUi.Muted, HorizontalAlignment.Right);
    }

    private void BuildCharacterSelect()
    {
        _backdrop.Dimmed = true;
        AddCentered("SELECT YOUR FIGHTER", 44, 46, _extra, Colors.White);
        AddCentered("PLAYER VS PLAYER" + (_mode == MatchMode.Cpu ? "  ·  CPU OPPONENT" : ""),
            96, 18, _bold, GameUi.Gold);

        BuildSelectPanel(0, new Rect2(36, 146, 430, 356), P1Entry, _p1Ready, "P1",
            _mode == MatchMode.Cpu ? "P1" : "P1");
        BuildSelectPanel(1, new Rect2(814, 146, 430, 356), P2Entry, _p2Ready,
            _mode == MatchMode.Cpu ? "CPU" : "P2", _mode == MatchMode.Cpu ? "CPU" : "P2");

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

        var foot = AddPanel(new Rect2(36, 558, 1208, 118), GameUi.PanelSoft,
            new Color(1, 1, 1, 0.12f), 10);
        AddLabel(foot, "P1  " + KeyList(_bindings.Keys(0, FightAction.Left)) + " / " +
            KeyList(_bindings.Keys(0, FightAction.Right)) + "  CHANGE    " +
            KeyList(_bindings.Keys(0, FightAction.LightPunch)) + "  CONFIRM",
            new Vector2(24, 18), new Vector2(540, 26), 16, _bold, GameUi.Text);
        AddLabel(foot, "P2  " + KeyList(_bindings.Keys(1, FightAction.Left)) + " / " +
            KeyList(_bindings.Keys(1, FightAction.Right)) + "  CHANGE    " +
            KeyList(_bindings.Keys(1, FightAction.LightPunch)) + "  CONFIRM",
            new Vector2(24, 50), new Vector2(540, 26), 16, _bold, GameUi.Text);
        AddLabel(foot, _p1Ready && _p2Ready
                ? "PRESS ENTER / SPACE TO CHOOSE A STAGE"
                : "BOTH PLAYERS MUST CONFIRM · MIRROR MATCH ALLOWED",
            new Vector2(560, 18), new Vector2(620, 26), 17, _extra,
            _p1Ready && _p2Ready ? GameUi.Gold : GameUi.Muted, HorizontalAlignment.Right);
        AddLabel(foot, "ESC  BACK", new Vector2(560, 52), new Vector2(620, 24), 15, _regular,
            GameUi.Muted, HorizontalAlignment.Right);
    }

    private void BuildSelectPanel(int seat, Rect2 rect, RosterEntry entry, bool ready, string title,
        string label)
    {
        Color border = ready ? GameUi.Gold : new Color(1, 1, 1, 0.18f);
        var panel = AddPanel(rect, GameUi.Panel, border, 12);
        AddLabel(panel, title, new Vector2(22, 14), new Vector2(170, 30), 18, _bold,
            ready ? GameUi.Gold : GameUi.Muted);
        AddLabel(panel, ready ? "READY" : "CHOOSING", new Vector2(240, 14), new Vector2(168, 30), 18,
            _extra, ready ? GameUi.Gold : GameUi.Muted, HorizontalAlignment.Right);
        panel.AddChild(GameUi.Image(entry.PortraitPath, new Rect2(22, 52, 180, 216)));
        AddLabel(panel, entry.DisplayName, new Vector2(218, 58), new Vector2(188, 44), 34, _extra,
            Colors.White);
        AddLabel(panel, entry.Subtitle, new Vector2(218, 102), new Vector2(188, 24), 15, _bold,
            GameUi.Gold);
        AddLabel(panel, "SLOT " + (Selectable.ToList().IndexOf(entry) + 1),
            new Vector2(218, 132), new Vector2(188, 24), 15, _regular, GameUi.Muted);
        AddLabel(panel, "◀  " + entry.Mode.ToUpperInvariant() + "  ▶",
            new Vector2(218, 172), new Vector2(188, 30), 18, _bold, GameUi.Text);
        AddLabel(panel, ready ? "COLOR LOCKED" : "COLOR AUTO (MIRROR = BLUE)",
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
            AddLabel(card, (i + 1) + "  " + Selectable[i].Mode.ToUpperInvariant(),
                new Vector2(10, 6), new Vector2(156, 32), 17, selected ? _extra : _bold,
                selected ? GameUi.Gold : GameUi.Muted);
        }
    }

    private void BuildTeamSelect()
    {
        _backdrop.Dimmed = true;
        AddCentered("3 VS 3 TEAM SELECT", 38, 46, _extra, Colors.White);
        AddCentered("PICK THREE SLOTS · DUPLICATES ARE ALLOWED WITH THE CURRENT ROSTER", 88, 17,
            _bold, GameUi.Muted);
        BuildTeamPanel(0, new Rect2(48, 150, 540, 420), _p1Team, _p1TeamCursor, _p1Ready, "P1");
        BuildTeamPanel(1, new Rect2(692, 150, 540, 420), _p2Team, _p2TeamCursor, _p2Ready, "P2");
        var foot = AddPanel(new Rect2(48, 590, 1184, 86), GameUi.PanelSoft,
            new Color(1, 1, 1, 0.12f), 10);
        AddLabel(foot, "P1  W/S SLOT   A/D FIGHTER   J READY        P2  UP/DOWN SLOT   LEFT/RIGHT FIGHTER   , READY",
            new Vector2(24, 14), new Vector2(1130, 24), 16, _bold, GameUi.Text);
        AddLabel(foot, _p1Ready && _p2Ready
                ? "PRESS ENTER / SPACE TO CHOOSE A STAGE"
                : "BOTH TEAMS MUST BE READY      ESC BACK",
            new Vector2(24, 46), new Vector2(1130, 24), 16, _extra,
            _p1Ready && _p2Ready ? GameUi.Gold : GameUi.Muted);
    }

    private void BuildTeamPanel(int seat, Rect2 rect, int[] team, int cursor, bool ready, string title)
    {
        var panel = AddPanel(rect, GameUi.Panel, ready ? GameUi.Gold : new Color(1, 1, 1, 0.16f), 12);
        AddLabel(panel, title + " TEAM", new Vector2(22, 14), new Vector2(260, 30), 20, _bold,
            ready ? GameUi.Gold : GameUi.Muted);
        AddLabel(panel, ready ? "READY" : "EDITING", new Vector2(360, 14), new Vector2(158, 30), 18,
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
            AddLabel(row, (i + 1) + "  " + entry.DisplayName, new Vector2(72, 8),
                new Vector2(250, 28), 22, active ? _extra : _bold, active ? GameUi.Gold : GameUi.Text);
            AddLabel(row, entry.Subtitle, new Vector2(72, 38), new Vector2(250, 22), 14, _regular,
                GameUi.Muted);
            AddLabel(row, "◀  ▶", new Vector2(380, 16), new Vector2(100, 30), 20, _bold,
                active ? GameUi.Gold : GameUi.Muted, HorizontalAlignment.Right);
        }
        AddLabel(panel, "ORDER IS THE ENTRY ORDER", new Vector2(22, 352), new Vector2(496, 24), 14,
            _regular, GameUi.Muted);
    }

    private void BuildStageSelect()
    {
        _backdrop.Dimmed = true;
        AddCentered("SELECT STAGE", 38, 46, _extra, Colors.White);
        AddCentered("IMPORTED FROM THE LOCAL IKEMEN / MUGEN STAGE SET", 88, 17, _bold, GameUi.Muted);
        for (int i = 0; i < _stages.Count; i++)
        {
            StageRuntime stage = _stages[i];
            bool selected = i == _stageIndex;
            var panel = AddPanel(new Rect2(96 + i * 370, 184, 340, 300),
                selected ? new Color(0.20f, 0.08f, 0.08f, 0.95f) : GameUi.Panel,
                selected ? GameUi.Accent : new Color(1, 1, 1, 0.12f), 12);
            var image = GameUi.Image(stage.ThumbnailPath, new Rect2(20, 20, 300, 169));
            panel.AddChild(image);
            AddLabel(panel, stage.DisplayName.ToUpperInvariant(), new Vector2(20, 202),
                new Vector2(300, 32), 22, selected ? _extra : _bold,
                selected ? GameUi.Gold : GameUi.Text, HorizontalAlignment.Center);
            AddLabel(panel, string.IsNullOrEmpty(stage.Author) ? stage.SourcePath : "BY " + stage.Author,
                new Vector2(20, 236), new Vector2(300, 22), 13, _regular, GameUi.Muted,
                HorizontalAlignment.Center);
            AddLabel(panel, $"{stage.Definition.MinX.ToIntTruncated()}..{stage.Definition.MaxX.ToIntTruncated()}",
                new Vector2(20, 260), new Vector2(300, 20), 12, _regular, GameUi.Muted,
                HorizontalAlignment.Center);
        }
        StageRuntime sel = Stage;
        var detail = AddPanel(new Rect2(96, 510, 1088, 132), GameUi.PanelSoft,
            new Color(1, 1, 1, 0.12f), 10);
        AddLabel(detail, sel.DisplayName, new Vector2(24, 14), new Vector2(600, 38), 30, _extra,
            Colors.White);
        AddLabel(detail, "SOURCE  " + sel.SourcePath, new Vector2(24, 54), new Vector2(700, 22), 13,
            _regular, GameUi.Muted);
        AddLabel(detail, $"CAMERA  {sel.Camera.BoundLeft:0}..{sel.Camera.BoundRight:0}   " +
            $"PLAYABLE  {sel.Definition.MinX.ToIntTruncated()}..{sel.Definition.MaxX.ToIntTruncated()}   " +
            $"LAYERS  {sel.Layers.Count}   SCALE  {sel.WorldScale:0.###}",
            new Vector2(24, 80), new Vector2(900, 22), 14, _bold, GameUi.Text);
        if (sel.Unsupported.Count > 0)
            AddLabel(detail, "UNSUPPORTED: " + string.Join("; ", sel.Unsupported),
                new Vector2(24, 104), new Vector2(1040, 20), 12, _regular, GameUi.Gold);
        AddLabel(detail, "LEFT/RIGHT  CHOOSE      ENTER  FIGHT      ESC  BACK",
            new Vector2(700, 54), new Vector2(360, 22), 14, _bold, GameUi.Gold,
            HorizontalAlignment.Right);
    }

    private void BuildVersus()
    {
        _backdrop.Dimmed = true;
        var left = AddPanel(new Rect2(70, 96, 470, 530), GameUi.Panel,
            new Color(1, 1, 1, 0.14f), 14);
        left.AddChild(GameUi.Image(P1Entry.PortraitPath, new Rect2(28, 24, 200, 240)));
        AddLabel(left, P1Entry.DisplayName, new Vector2(244, 40), new Vector2(200, 46), 36, _extra,
            Colors.White);
        AddLabel(left, P1Entry.Subtitle, new Vector2(244, 88), new Vector2(200, 24), 90 > 0 ? 15 : 15,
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
        AddLabel(right, P2Entry.DisplayName, new Vector2(26, 40), new Vector2(200, 46), 36, _extra,
            Colors.White, HorizontalAlignment.Right);
        AddLabel(right, P2Entry.Subtitle, new Vector2(26, 88), new Vector2(200, 24), 15, _bold,
            GameUi.Gold, HorizontalAlignment.Right);
        var img = GameUi.Image(P2Entry.FullBodyPath, new Rect2(192, 284, 250, 210), flipH: true);
        img.Modulate = new Color(0.74f, 0.84f, 1f);
        right.AddChild(img);
        AddLabel(right, _mode == MatchMode.Cpu ? "CPU" : "P2", new Vector2(30, 300),
            new Vector2(140, 40), 38, _extra, GameUi.Accent);
        if (_mode == MatchMode.Team)
            AddLabel(right, TeamLine(_p2Team), new Vector2(30, 490), new Vector2(190, 22), 13,
                _regular, GameUi.Muted);

        AddLabel(_ui, "VS", new Vector2(540, 270), new Vector2(200, 120), 82, _extra,
            GameUi.Accent, HorizontalAlignment.Center);
        AddLabel(_ui, Stage.DisplayName.ToUpperInvariant(), new Vector2(340, 630), new Vector2(600, 40),
            26, _bold, GameUi.Gold, HorizontalAlignment.Center);
        AddLabel(_ui, "GET READY", new Vector2(340, 666), new Vector2(600, 28), 16, _regular,
            GameUi.Muted, HorizontalAlignment.Center);
    }

    private string TeamLine(int[] team) =>
        string.Join(" · ", team.Select(i => Selectable[i].DisplayName + " " +
            Selectable[i].Mode.ToUpperInvariant()));

    private void BuildResults()
    {
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        _backdrop.Standee = null;
        _backdrop.Dimmed = true;
        string title = "MATCH OVER";
        string sub = "";
        if (_battle is not null)
        {
            if (_mode == MatchMode.Team)
            {
                TeamMatchState state = _battle.CurrentTeamState;
                title = state.Outcome switch
                {
                    TeamMatchOutcome.P1TeamWin => "P1 TEAM WINS",
                    TeamMatchOutcome.P2TeamWin => "P2 TEAM WINS",
                    TeamMatchOutcome.TeamDraw => "TEAM DRAW",
                    _ => "MATCH OVER",
                };
                sub = state.Outcome == TeamMatchOutcome.None ? "" : "LAST FIGHTER STANDING";
            }
            else
            {
                MatchState state = _battle.CurrentMatchState;
                title = state.Outcome switch
                {
                    MatchOutcome.P1Win => "P1 WINS",
                    MatchOutcome.P2Win => "P2 WINS",
                    MatchOutcome.Draw => "DRAW GAME",
                    _ => "MATCH OVER",
                };
                sub = $"SCORE  P1 {state.P1Wins} : {state.P2Wins} P2";
            }
        }
        var panel = AddPanel(new Rect2(270, 120, 740, 500), GameUi.Panel,
            new Color(1, 1, 1, 0.18f), 16);
        AddLabel(panel, title, new Vector2(30, 34), new Vector2(680, 70), 58, _extra,
            GameUi.Gold, HorizontalAlignment.Center);
        AddLabel(panel, sub, new Vector2(30, 108), new Vector2(680, 30), 20, _bold,
            GameUi.Text, HorizontalAlignment.Center);
        AddLabel(panel, Stage.DisplayName.ToUpperInvariant(), new Vector2(30, 148),
            new Vector2(680, 26), 15, _regular, GameUi.Muted, HorizontalAlignment.Center);
        string[] items = { "REMATCH", "CHARACTER SELECT", "MAIN MENU" };
        for (int i = 0; i < items.Length; i++)
        {
            bool selected = i == _resultIndex;
            AddLabel(panel, (selected ? "▶  " : "    ") + items[i], new Vector2(190, 220 + i * 62),
                new Vector2(360, 46), selected ? 30 : 26, selected ? _extra : _bold,
                selected ? GameUi.Gold : GameUi.Text, HorizontalAlignment.Left);
        }
        AddLabel(panel, "UP/DOWN + ENTER", new Vector2(30, 440), new Vector2(680, 24), 14,
            _regular, GameUi.Muted, HorizontalAlignment.Center);
    }

    private void BuildSettings()
    {
        _backdrop.Dimmed = true;
        AddCentered("GAME SETTINGS", 42, 46, _extra, Colors.White);
        var panel = AddPanel(new Rect2(220, 126, 840, 520), GameUi.Panel,
            new Color(1, 1, 1, 0.16f), 14);
        string[] labels =
        {
            "MASTER VOLUME", "BGM VOLUME", "SFX VOLUME", "ROUNDS TO WIN",
            "ROUND TIME", "AI DIFFICULTY", "KEY BINDINGS", "RESET DEFAULTS", "BACK",
        };
        string[] values =
        {
            $"{_settings.MasterVolume}%", $"{_settings.BgmVolume}%", $"{_settings.SfxVolume}%",
            _settings.RoundsToWin.ToString(), $"{_settings.RoundTimeSeconds}s",
            AiName(_settings.AiDifficulty), "EDIT", "", "",
        };
        for (int i = 0; i < labels.Length; i++)
        {
            bool selected = i == _settingsIndex;
            AddLabel(panel, (selected ? "▶  " : "    ") + labels[i],
                new Vector2(34, 20 + i * 52), new Vector2(480, 42), selected ? 27 : 23,
                selected ? _extra : _bold, selected ? GameUi.Gold : GameUi.Text);
            if (!string.IsNullOrEmpty(values[i]))
                AddLabel(panel, values[i], new Vector2(520, 20 + i * 52), new Vector2(270, 42),
                    selected ? 27 : 23, selected ? _extra : _bold,
                    selected ? Colors.White : GameUi.Muted, HorizontalAlignment.Right);
        }
        AddLabel(panel, "UP/DOWN  SELECT    LEFT/RIGHT  CHANGE    ENTER  ACTIVATE    ESC  BACK",
            new Vector2(34, 488), new Vector2(780, 22), 14, _regular, GameUi.Muted,
            HorizontalAlignment.Center);
    }

    private List<KeyRow> KeyRows()
    {
        var rows = new List<KeyRow>();
        foreach (FightAction action in Enum.GetValues<FightAction>())
            rows.Add(new KeyRow("P1  " + ActionName(action), 0, action, null));
        foreach (FightAction action in Enum.GetValues<FightAction>())
            rows.Add(new KeyRow("P2  " + ActionName(action), 1, action, null));
        foreach (MenuAction action in Enum.GetValues<MenuAction>())
            rows.Add(new KeyRow("MENU  " + action.ToString().ToUpperInvariant(), -1, null, action));
        rows.Add(new KeyRow("RESET DEFAULTS", -2, null, null, "reset"));
        rows.Add(new KeyRow("BACK", -2, null, null, "back"));
        return rows;
    }

    private static string ActionName(FightAction action) => action switch
    {
        FightAction.LightPunch => "LIGHT PUNCH",
        FightAction.HeavyPunch => "HEAVY PUNCH",
        FightAction.LightKick => "LIGHT KICK",
        FightAction.HeavyKick => "HEAVY KICK",
        _ => action.ToString().ToUpperInvariant(),
    };

    private void BuildKeyConfig()
    {
        _backdrop.Dimmed = true;
        AddCentered("KEY CONFIGURATION", 30, 42, _extra, Colors.White);
        AddCentered("KEYBOARD ONLY IN THIS BUILD · GAMEPAD MAPPING INTERFACE IS RESERVED", 76, 15,
            _bold, GameUi.Muted);
        var panel = AddPanel(new Rect2(180, 100, 920, 560), GameUi.Panel,
            new Color(1, 1, 1, 0.16f), 12);
        List<KeyRow> rows = KeyRows();
        for (int i = 0; i < rows.Count; i++)
        {
            bool selected = i == _keyIndex;
            KeyRow row = rows[i];
            string value;
            if (row.Special == "reset" || row.Special == "back")
                value = "";
            else if (selected && _keyListening)
                value = "PRESS A KEY...";
            else if (row.Player >= 0 && row.Fight is { } fight)
                value = KeyList(_bindings.Keys(row.Player, fight));
            else if (row.Menu is { } menu)
                value = KeyList(_bindings.Menu[menu]);
            else
                value = "";
            AddLabel(panel, (selected ? "▶  " : "    ") + row.Label, new Vector2(28, 16 + i * 25),
                new Vector2(540, 24), selected ? 19 : 17, selected ? _extra : _bold,
                selected ? GameUi.Gold : GameUi.Text);
            if (value.Length > 0)
                AddLabel(panel, value, new Vector2(560, 16 + i * 25), new Vector2(320, 24),
                    selected ? 19 : 17, selected ? _extra : _bold,
                    selected ? Colors.White : GameUi.Muted, HorizontalAlignment.Right);
        }
        AddLabel(panel, _keyStatus, new Vector2(28, 500), new Vector2(860, 22), 14, _bold,
            _keyStatus.Contains("already", StringComparison.OrdinalIgnoreCase) ? GameUi.Accent : GameUi.Gold,
            HorizontalAlignment.Center);
        AddCentered("UP/DOWN SELECT   ENTER REBIND   R RESET DEFAULTS   ESC BACK", 672, 16, _regular, GameUi.Muted);
    }

    // ── settings / key actions ─────────────────────────────────────

    private void MoveSettings(int delta)
    {
        _settingsIndex = (_settingsIndex + delta + 9) % 9;
        _audio.Move();
        Rebuild();
    }

    private static string AiName(int value) => value switch
    {
        0 => "EASY", 1 => "NORMAL", 2 => "HARD", _ => "EXPERT",
    };

    private void AdjustSetting(int delta)
    {
        switch (_settingsIndex)
        {
            case 0: _settings.MasterVolume = Math.Clamp(_settings.MasterVolume + delta * 5, 0, 100); break;
            case 1: _settings.BgmVolume = Math.Clamp(_settings.BgmVolume + delta * 5, 0, 100); break;
            case 2: _settings.SfxVolume = Math.Clamp(_settings.SfxVolume + delta * 5, 0, 100); break;
            case 3: _settings.RoundsToWin = Math.Clamp(_settings.RoundsToWin + delta, 1, 3); break;
            case 4: _settings.RoundTimeSeconds = Math.Clamp(_settings.RoundTimeSeconds + delta * 5, 30, 99); break;
            case 5: _settings.AiDifficulty = Math.Clamp(_settings.AiDifficulty + delta, 0, 3); break;
            default: return;
        }
        _settings.Save();
        _audio.ApplyVolumes();
        _audio.Move();
        Rebuild();
    }

    private void ConfirmSettings()
    {
        switch (_settingsIndex)
        {
            case 6:
                _audio.Confirm();
                _keyIndex = 0;
                _keyListening = false;
                _keyStatus = "";
                Go(Screen.KeyConfig);
                break;
            case 7:
                _settings.ResetDefaults();
                _settings.Save();
                _audio.ApplyVolumes();
                _audio.Confirm();
                Rebuild();
                break;
            case 8:
                _audio.Back();
                _settings.Save();
                ShowMainMenu();
                break;
            default:
                _audio.Confirm();
                break;
        }
    }

    private void MoveKeyRow(int delta)
    {
        _keyIndex = (_keyIndex + delta + KeyRows().Count) % KeyRows().Count;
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
            _keyStatus = "Defaults restored.";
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
        _keyStatus = "Press a key, or Esc to cancel.";
        _audio.Confirm();
        Rebuild();
    }

    private void BindCapturedKey(Key key)
    {
        if (key is Key.Escape)
        {
            _keyListening = false;
            _keyStatus = "Cancelled.";
            _audio.Back();
            Rebuild();
            return;
        }
        List<KeyRow> rows = KeyRows();
        KeyRow row = rows[_keyIndex];
        bool ok;
        string error;
        if (row.Player >= 0 && row.Fight is { } fight)
            ok = _bindings.TryRebind(row.Player, fight, key, out error);
        else if (row.Menu is { } menu)
            ok = _bindings.TryRebind(menu, key, out error);
        else
        {
            _keyListening = false;
            Rebuild();
            return;
        }
        _keyListening = false;
        if (ok)
        {
            _bindings.Save();
            _keyStatus = $"{row.Label.Trim()}  →  {key}";
            _audio.Confirm();
        }
        else
        {
            _keyStatus = error;
            _audio.Back();
        }
        Rebuild();
    }

    // ── battle input / tick ───────────────────────────────────────

    private void HandleBattleKey(InputEventKey key)
    {
        if (!key.Pressed)
            return;
        if (_pauseOpen)
        {
            if (IsUp(key.Keycode) || IsDown(key.Keycode))
            {
                _pauseIndex = (_pauseIndex + (IsDown(key.Keycode) ? 1 : -1) + PauseItems.Length) %
                              PauseItems.Length;
                _audio.Move();
                _hud.SetPauseItems(PauseItems, _pauseIndex);
                return;
            }
            if (IsConfirm(key.Keycode))
            {
                ConfirmPause();
                return;
            }
            if (IsBack(key.Keycode) || IsPause(key.Keycode))
                ClosePause();
            return;
        }
        if (IsPause(key.Keycode))
            OpenPause();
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
        _hud.SetPauseItems(PauseItems, _pauseIndex);
        _audio.Confirm();
    }

    private void ClosePause()
    {
        if (!_pauseOpen)
            return;
        _pauseOpen = false;
        _hud.ShowPause(false);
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
        _hud.HideBanner();
        _hud.ShowBanner("ROUND 1", Stage.DisplayName, GameUi.Gold);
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
                _hud.ShowBanner($"ROUND {state.RoundNumber}", Stage.DisplayName, GameUi.Gold);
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
                    _hud.HideBanner();
                    _introDone = true;
                    _introActive = false;
                    battle.SetManagedPaused(false);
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
                    MatchOutcome.P1Win => "P1 WINS",
                    MatchOutcome.P2Win => "P2 WINS",
                    MatchOutcome.Draw => "DRAW GAME",
                    _ => "MATCH OVER",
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
                    _hud.HideBanner();
                    _introDone = true;
                    _introActive = false;
                    battle.SetManagedPaused(false);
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
                    TeamMatchOutcome.P1TeamWin => "P1 TEAM WINS",
                    TeamMatchOutcome.P2TeamWin => "P2 TEAM WINS",
                    TeamMatchOutcome.TeamDraw => "TEAM DRAW",
                    _ => "MATCH OVER",
                }, "LAST FIGHTER STANDING", GameUi.Gold);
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
        GD.Print("[MvpScreen] Results");
        _backdrop.Visible = true;
        if (_battle is not null)
            _battle.Visible = false;
        _resultIndex = 0;
        _hud.Visible = false;
        _ui.Visible = true;
        _audio.PlayBgm("res://data/audio/bgm/menu.wav");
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
        switch (e.Type)
        {
            case BattleEventType.Hit:
            case BattleEventType.ThrowHit:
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
