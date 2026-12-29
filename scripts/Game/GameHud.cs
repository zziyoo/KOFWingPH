using Godot;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Team;

namespace NewKOF.Game;

/// <summary>Formal fight HUD. Reads only committed BattleCore state; never computes outcomes.</summary>
public sealed partial class GameHud : Control
{
    private sealed partial class LifeBar : Control
    {
        public bool RightToLeft { get; set; }
        public float Value { get; set; } = 1f;
        public float Trail { get; set; } = 1f;
        public Color Fill { get; set; } = new("#F4C542");

        public override void _Draw()
        {
            var rect = new Rect2(Vector2.Zero, Size);
            DrawRect(rect, new Color(0.02f, 0.02f, 0.03f, 0.92f));
            var inner = new Rect2(3, 3, Size.X - 6, Size.Y - 6);
            DrawRect(inner, new Color(0.14f, 0.05f, 0.05f, 1));
            float trailWidth = inner.Size.X * Mathf.Clamp(Trail, 0f, 1f);
            float valueWidth = inner.Size.X * Mathf.Clamp(Value, 0f, 1f);
            if (RightToLeft)
            {
                DrawRect(new Rect2(inner.End.X - trailWidth, inner.Position.Y, trailWidth, inner.Size.Y),
                    Color.FromHtml("#D0433A"));
                DrawRect(new Rect2(inner.End.X - valueWidth, inner.Position.Y, valueWidth, inner.Size.Y), Fill);
                DrawRect(new Rect2(inner.End.X - 2, inner.Position.Y - 2, 4, inner.Size.Y + 4), Colors.White);
            }
            else
            {
                DrawRect(new Rect2(inner.Position.X, inner.Position.Y, trailWidth, inner.Size.Y),
                    Color.FromHtml("#D0433A"));
                DrawRect(new Rect2(inner.Position.X, inner.Position.Y, valueWidth, inner.Size.Y), Fill);
                DrawRect(new Rect2(inner.Position.X - 2, inner.Position.Y - 2, 4, inner.Size.Y + 4), Colors.White);
            }
            DrawRect(rect, new Color(1f, 1f, 1f, 0.85f), filled: false, width: 2f);
        }
    }

    private sealed partial class PowerBar : Control
    {
        public bool RightToLeft { get; set; }
        public float Value { get; set; }

        public override void _Draw()
        {
            var rect = new Rect2(Vector2.Zero, Size);
            DrawRect(rect, new Color(0.02f, 0.02f, 0.03f, 0.9f));
            float segment = Size.X / 3f;
            for (int i = 0; i < 3; i++)
            {
                // P2 镜像：第 0 格在最右侧，并从每格右缘向左填充，与血条方向一致。
                float segmentX = RightToLeft ? Size.X - (i + 1) * segment : i * segment;
                var cell = new Rect2(segmentX + 1, 1, segment - 2, Size.Y - 2);
                DrawRect(cell, new Color(0.08f, 0.09f, 0.14f, 1));
                float start = i / 3f;
                float fill = Mathf.Clamp((Value - start) * 3f, 0f, 1f);
                if (fill > 0f)
                {
                    float width = (cell.Size.X) * fill;
                    float x = RightToLeft ? cell.End.X - width : cell.Position.X;
                    DrawRect(new Rect2(x, cell.Position.Y, width, cell.Size.Y),
                        Color.FromHtml("#37C8F0"));
                }
            }
            DrawRect(rect, new Color(1f, 1f, 1f, 0.7f), filled: false, width: 1f);
        }
    }

    /// <summary>MAX 剩余时间槽（E5）：橙色细条，比例来自权威计时峰值，不单独驱动状态。</summary>
    private sealed partial class MaxBar : Control
    {
        public bool RightToLeft { get; set; }
        public float Value { get; set; }

        public override void _Draw()
        {
            var rect = new Rect2(Vector2.Zero, Size);
            DrawRect(rect, new Color(0.03f, 0.02f, 0.01f, 0.9f));
            if (Value <= 0f)
                return;
            float width = (Size.X - 2) * Mathf.Clamp(Value, 0f, 1f);
            float x = RightToLeft ? Size.X - 1 - width : 1f;
            Color color = Value < 0.2f
                ? Color.FromHtml("#FF3D2E") : Color.FromHtml("#FFB13D");
            DrawRect(new Rect2(x, 1, width, Size.Y - 2), color);
        }
    }

    private readonly RosterDatabase _roster;
    private readonly Font _regular;
    private readonly Font _bold;
    private readonly Font _extra;

    private Control _fightBars = null!;
    private TextureRect _p1Portrait = null!;
    private TextureRect _p2Portrait = null!;
    private Label _p1Name = null!;
    private Label _p2Name = null!;
    private Label _p1Mode = null!;
    private Label _p2Mode = null!;
    private Label _p1Pips = null!;
    private Label _p2Pips = null!;
    private Label _timer = null!;
    private Label _round = null!;
    private LifeBar _p1Bar = null!;
    private LifeBar _p2Bar = null!;
    private PowerBar _p1Power = null!;
    private PowerBar _p2Power = null!;
    private MaxBar _p1MaxBar = null!;
    private MaxBar _p2MaxBar = null!;
    private Label _p1Max = null!;
    private Label _p2Max = null!;
    private Label _p1Combo = null!;
    private Label _p2Combo = null!;
    private readonly Label[] _counter = new Label[2];
    private readonly int[] _counterTicks = new int[2];
    private int _counterScope, _counterFrame = -1;
    private Label _banner = null!;
    private Label _subBanner = null!;
    private Label _reversal = null!;
    private Control _p1Team = null!;
    private Control _p2Team = null!;
    private Label[] _p1TeamLabels = Array.Empty<Label>();
    private Label[] _p2TeamLabels = Array.Empty<Label>();
    private Control _pauseOverlay = null!;
    private Label _pauseItems = null!;
    private Label _pauseTitle = null!;
    private Control _trainingPanel = null!;
    private Label _trainingP1 = null!;
    private Label _trainingP2 = null!;
    private Label _trainingStatus = null!;
    public bool TrainingMode { get; set; }

    private float _p1Trail = 1f, _p2Trail = 1f;
    private float _p1Hold, _p2Hold;
    private string _p1EntryId = "", _p2EntryId = "";
    private bool _p1MaxWasActive, _p2MaxWasActive;
    private int _p1MaxPeak, _p2MaxPeak;
    private Label _maxBurst = null!;
    private ColorRect _maxFlash = null!;
    private float _maxBurstTimer, _maxFlashTimer;

    public bool PauseVisible => _pauseOverlay.Visible;
    public Control PauseRoot => _pauseOverlay;

    public GameHud(RosterDatabase roster, Font regular, Font bold, Font extra)
    {
        _roster = roster;
        _regular = regular;
        _bold = bold;
        _extra = extra;
        MouseFilter = MouseFilterEnum.Ignore;
        Size = new Vector2(1280, 720);
        Build();
    }

    private void Build()
    {
        _fightBars=new Control { MouseFilter=MouseFilterEnum.Ignore, Size=new Vector2(1280,720) };
        AddChild(_fightBars);
        var topShade = new ColorRect
        {
            Color = new Color(0.01f, 0.015f, 0.03f, 0.52f),
            Position = new Vector2(0, 0),
            Size = new Vector2(1280, 122),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(topShade);

        _p1Portrait = Portrait(new Rect2(26, 16, 78, 94), rightAligned: false);
        _p2Portrait = Portrait(new Rect2(1176, 16, 78, 94), rightAligned: true);
        _p1Name = Text(new Rect2(114, 14, 420, 38), 28, _extra, HorizontalAlignment.Left);
        _p2Name = Text(new Rect2(746, 14, 420, 38), 28, _extra, HorizontalAlignment.Right);
        _p1Mode = Text(new Rect2(114, 46, 420, 24), 16, _regular, HorizontalAlignment.Left,
            new Color(0.8f, 0.82f, 0.9f));
        _p2Mode = Text(new Rect2(746, 46, 420, 24), 16, _regular, HorizontalAlignment.Right,
            new Color(0.8f, 0.82f, 0.9f));
        _p1Bar = new LifeBar { Position = new Vector2(114, 72), Size = new Vector2(478, 26) };
        _p2Bar = new LifeBar { Position = new Vector2(688, 72), Size = new Vector2(478, 26), RightToLeft = true };
        AddChild(_p1Bar);
        AddChild(_p2Bar);
        _p1Power = new PowerBar { Position = new Vector2(114, 101), Size = new Vector2(478, 12) };
        _p2Power = new PowerBar { Position = new Vector2(688, 101), Size = new Vector2(478, 12), RightToLeft = true };
        AddChild(_p1Power);
        AddChild(_p2Power);
        _p1MaxBar = new MaxBar { Position = new Vector2(114, 137), Size = new Vector2(478, 6), Visible = false };
        _p2MaxBar = new MaxBar
        {
            Position = new Vector2(688, 137), Size = new Vector2(478, 6), RightToLeft = true, Visible = false,
        };
        AddChild(_p1MaxBar);
        AddChild(_p2MaxBar);
        _p1Max = Text(new Rect2(354, 115, 238, 20), 16, _bold, HorizontalAlignment.Right,
            Color.FromHtml("#FF9B3D"));
        _p2Max = Text(new Rect2(688, 115, 238, 20), 16, _bold, HorizontalAlignment.Left,
            Color.FromHtml("#FF9B3D"));
        _p1Max.Visible = false;
        _p2Max.Visible = false;
        _p1Pips = Text(new Rect2(114, 115, 240, 20), 16, _bold, HorizontalAlignment.Left, Color.FromHtml("#F4C542"));
        _p2Pips = Text(new Rect2(926, 115, 240, 20), 16, _bold, HorizontalAlignment.Right, Color.FromHtml("#F4C542"));
        _timer = Text(new Rect2(560, 10, 160, 58), 48, _extra, HorizontalAlignment.Center, Colors.White);
        _round = Text(new Rect2(560, 62, 160, 22), 17, _bold, HorizontalAlignment.Center, Color.FromHtml("#F2B84B"));

        _p1Combo = Text(new Rect2(100, 150, 320, 44), 30, _extra, HorizontalAlignment.Left, Color.FromHtml("#FFD45C"));
        _p2Combo = Text(new Rect2(860, 150, 320, 44), 30, _extra, HorizontalAlignment.Right, Color.FromHtml("#FFD45C"));
        _p1Combo.Visible = false;
        _p2Combo.Visible = false;
        for (int seat = 0; seat < 2; seat++)
        {
            _counter[seat] = Text(new Rect2(0, 0, 212, 36), 25, _extra,
                seat == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, Color.FromHtml("#FFAC52"));
            _counter[seat].Text = L10n.T("hud.counter");
            _counter[seat].AddThemeColorOverride("font_outline_color", Color.FromHtml("#190D21"));
            _counter[seat].AddThemeConstantOverride("outline_size", 5);
            _counter[seat].Visible = false;
        }
        PlaceCounters();

        _banner = Text(new Rect2(140, 268, 1000, 110), 74, _extra, HorizontalAlignment.Center, Colors.White);
        _subBanner = Text(new Rect2(140, 372, 1000, 48), 28, _bold, HorizontalAlignment.Center, Color.FromHtml("#F4C542"));
        _banner.Visible = false;
        _subBanner.Visible = false;
        _reversal = Text(new Rect2(440, 210, 400, 38), 24, _bold, HorizontalAlignment.Center, Color.FromHtml("#6FE3FF"));
        _reversal.Visible = false;

        _p1Team = new Control { Position = new Vector2(114, 124), Size = new Vector2(478, 54) };
        _p2Team = new Control { Position = new Vector2(688, 124), Size = new Vector2(478, 54) };
        AddChild(_p1Team);
        AddChild(_p2Team);
        _p1Team.Visible = false;
        _p2Team.Visible = false;
        // Pair-owned game data stays live while its drawing group is hidden.
        // Combo, banners, mode notifications, training, MAX feedback and pause are separate.
        foreach(Control member in new Control[] {topShade,_p1Portrait,_p2Portrait,_p1Name,_p2Name,_p1Mode,_p2Mode,_p1Bar,_p2Bar,
            _p1Power,_p2Power,_p1MaxBar,_p2MaxBar,_p1Max,_p2Max,_p1Pips,_p2Pips,_timer,_p1Team,_p2Team})
            member.Reparent(_fightBars,false);
        _p1TeamLabels = new Label[3];
        _p2TeamLabels = new Label[3];
        for (int i = 0; i < 3; i++)
        {
            Label p1 = GameUi.Label("", 12, _bold, new Color(0.86f, 0.88f, 0.95f),
                HorizontalAlignment.Left);
            p1.Position = new Vector2(i * 158, 0);
            p1.Size = new Vector2(154, 24);
            _p1Team.AddChild(p1);
            _p1TeamLabels[i] = p1;
            Label p2 = GameUi.Label("", 12, _bold, new Color(0.86f, 0.88f, 0.95f),
                HorizontalAlignment.Right);
            p2.Position = new Vector2(i * 158, 0);
            p2.Size = new Vector2(154, 24);
            _p2Team.AddChild(p2);
            _p2TeamLabels[i] = p2;
        }

        _trainingPanel = new Control
        {
            Name = "TrainingData",
            Position = Vector2.Zero,
            Size = new Vector2(1280, 720),
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        AddChild(_trainingPanel);
        var trainShadeLeft = new ColorRect
        {
            Color = new Color(0.01f, 0.015f, 0.03f, 0.72f),
            Position = new Vector2(10, 136),
            Size = new Vector2(378, 278),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var trainShadeRight = new ColorRect
        {
            Color = new Color(0.01f, 0.015f, 0.03f, 0.72f),
            Position = new Vector2(892, 136),
            Size = new Vector2(378, 278),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _trainingPanel.AddChild(trainShadeLeft);
        _trainingPanel.AddChild(trainShadeRight);
        _trainingP1 = TrainingText(new Rect2(20, 142, 358, 270), 14);
        _trainingP2 = TrainingText(new Rect2(902, 142, 358, 270), 14);
        _trainingStatus = TrainingText(new Rect2(398, 140, 484, 59), 15,
            HorizontalAlignment.Center, Color.FromHtml("#F4C542"));

        _maxFlash = new ColorRect
        {
            Color = new Color(1f, 0.55f, 0.15f, 0f),
            Position = Vector2.Zero,
            Size = new Vector2(1280, 720),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_maxFlash);
        _maxBurst = Text(new Rect2(0, 268, 1280, 84), 64, _extra, HorizontalAlignment.Center,
            Color.FromHtml("#FFB13D"));
        _maxBurst.Text = L10n.T("hud.maxBurst");
        _maxBurst.Visible = false;

        _pauseOverlay = new ColorRect
        {
            Color = new Color(0.01f, 0.01f, 0.03f, 0.82f),
            Position = Vector2.Zero,
            Size = new Vector2(1280, 720),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(_pauseOverlay);
        var panel = new PanelContainer
        {
            Position = new Vector2(405, 124),
            Size = new Vector2(470, 472),
        };
        panel.AddThemeStyleboxOverride("panel", GameUi.PanelStyle());
        _pauseOverlay.AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 18);
        panel.AddChild(box);
        _pauseTitle = new Label { Text = L10n.T("pause.title"), HorizontalAlignment = HorizontalAlignment.Center };
        _pauseTitle.AddThemeFontOverride("font", _extra);
        _pauseTitle.AddThemeFontSizeOverride("font_size", 44);
        _pauseTitle.AddThemeColorOverride("font_color", Color.FromHtml("#F4C542"));
        box.AddChild(_pauseTitle);
        _pauseItems = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _pauseItems.AddThemeFontOverride("font", _bold);
        _pauseItems.AddThemeFontSizeOverride("font_size", 26);
        box.AddChild(_pauseItems);
        var hint = new Label
        {
            Text = L10n.T("pause.hint"),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        hint.AddThemeFontOverride("font", _regular);
        hint.AddThemeFontSizeOverride("font_size", 15);
        hint.AddThemeColorOverride("font_color", new Color(0.75f, 0.78f, 0.86f));
        box.AddChild(hint);
        _pauseOverlay.Visible = false;
    }

    private TextureRect Portrait(Rect2 rect, bool rightAligned)
    {
        var texture = new TextureRect
        {
            Position = rect.Position,
            Size = rect.Size,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(texture);
        return texture;
    }

    private Label Text(Rect2 rect, int size, Font font, HorizontalAlignment align,
        Color? color = null)
    {
        var label = new Label
        {
            Position = rect.Position,
            Size = rect.Size,
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Colors.White);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.75f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        AddChild(label);
        return label;
    }

    private Label TrainingText(Rect2 rect, int size,
        HorizontalAlignment align = HorizontalAlignment.Left, Color? color = null)
    {
        var label = new Label
        {
            Position = rect.Position,
            Size = rect.Size,
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Top,
            MouseFilter = MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        label.AddThemeFontOverride("font", _bold);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Colors.White);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        label.AddThemeConstantOverride("line_spacing", -2);
        _trainingPanel.AddChild(label);
        return label;
    }

    public void PlaceTrainingData(bool top, bool lesson, float extraMeterHeight)
    {
        _trainingPanel.Position = new Vector2(0, top ? 114 + extraMeterHeight : 32);
        float y = lesson ? 317 : top ? 302 + extraMeterHeight : 218;
        _p1Combo.Position = lesson ? new Vector2(40, y) : new Vector2(404, y);
        _p2Combo.Position = lesson ? new Vector2(920, y) : new Vector2(556, y);
        PlaceCounters();
    }

    public void SetTrainingVisible(bool visible) => _trainingPanel.Visible = visible;

    public void UpdateTraining(string p1, string p2, string status)
    {
        _trainingP1.Text = p1;
        _trainingP2.Text = p2;
        _trainingStatus.Text = status;
    }

    public void BindFighters(RosterEntry p1, RosterEntry p2)
    {
        _p1EntryId = p1.FighterId;
        _p2EntryId = p2.FighterId;
        _p1Name.Text = p1.LocalName;
        _p2Name.Text = p2.LocalName;
        _p1Mode.Text = p1.LocalSubtitle;
        _p2Mode.Text = p2.LocalSubtitle;
        _p1Portrait.Texture = Load(p1.PortraitPath);
        _p2Portrait.Texture = Load(p2.PortraitPath);
        _p1Portrait.FlipH = false;
        _p2Portrait.FlipH = false;
    }

    private static Texture2D? Load(string path) =>
        !string.IsNullOrEmpty(path) && ResourceLoader.Exists(path, "Texture2D")
            ? ResourceLoader.Load<Texture2D>(path)
            : null;

    public void UpdateDuel(MatchState match, BattleState? state)
    {
        _p1Team.Visible = false;
        _p2Team.Visible = false;
        UpdateCommon(state, match.P1Wins, match.P2Wins, match.Rules.RoundsToWin,
            match.RemainingTimeFrames, string.Format(L10n.T("hud.round"), match.RoundNumber));
        if (state is not null)
        {
            int max1 = Math.Max(1, state.Fighter(0).MaxHealth);
            int max2 = Math.Max(1, state.Fighter(1).MaxHealth);
            SetHealth(state.Fighter(0).Health / (float)max1, state.Fighter(1).Health / (float)max2);
            SetPower(state.Fighter(0), state.Fighter(1));
            Combo(state.Fighter(0).Combo, state.Fighter(1).Combo);
        }
    }

    public void UpdateTeam(TeamMatchState match, BattleState? state)
    {
        _p1Team.Visible = true;
        _p2Team.Visible = true;
        UpdateCommon(state, 0, 0, 0, match.RemainingTimeFrames, string.Format(L10n.T("hud.bout"), match.BoutNumber));
        _p1Pips.Text = "";
        _p2Pips.Text = "";
        if (match.P1 is { } p1)
            SetTeam(_p1TeamLabels, p1, _roster);
        if (match.P2 is { } p2)
            SetTeam(_p2TeamLabels, p2, _roster);
        if (state is not null)
        {
            int max1 = Math.Max(1, state.Fighter(0).MaxHealth);
            int max2 = Math.Max(1, state.Fighter(1).MaxHealth);
            SetHealth(state.Fighter(0).Health / (float)max1, state.Fighter(1).Health / (float)max2);
            SetPower(state.Fighter(0), state.Fighter(1));
            Combo(state.Fighter(0).Combo, state.Fighter(1).Combo);
        }
    }

    private static void SetTeam(Label[] labels, TeamSideState side, RosterDatabase roster)
    {
        for (int i = 0; i < labels.Length; i++)
        {
            if (i >= side.Team.Count)
            {
                labels[i].Text = "";
                continue;
            }
            string name = roster.Get(side.Team.MemberAt(i).FighterId).LocalName;
            string state = side.Eliminated[i] ? L10n.T("hud.ko") : i == side.ActiveSlot ? L10n.T("hud.act") : L10n.T("hud.wait");
            labels[i].Text = $"{name} {side.Health[i]} {state}";
            labels[i].AddThemeColorOverride("font_color", side.Eliminated[i]
                ? new Color(0.55f, 0.55f, 0.6f)
                : i == side.ActiveSlot ? Color.FromHtml("#F4C542") : new Color(0.86f, 0.88f, 0.95f));
        }
    }

    private void UpdateCommon(BattleState? state, int p1Wins, int p2Wins, int winsToTake,
        int remainingFrames, string roundText)
    {
        _fightBars.Visible=state?.SourceObjects?.BarAssertion is null;
        _round.Visible=TrainingMode || _fightBars.Visible; // persistent match counter, not round announcements
        _round.Text = TrainingMode ? L10n.T("hud.training") : roundText;
        if (TrainingMode)
        {
            _timer.Text = "∞";
            _p1Pips.Text = "";
            _p2Pips.Text = "";
            return;
        }
        _timer.Text = Math.Max(0, (remainingFrames + 59) / 60).ToString("00");
        _p1Pips.Text = winsToTake > 0
            ? string.Concat(Enumerable.Range(0, winsToTake).Select(i => i < p1Wins ? "◆ " : "◇ "))
            : "";
        _p2Pips.Text = winsToTake > 0
            ? string.Concat(Enumerable.Range(0, winsToTake).Select(i => i < p2Wins ? " ◆" : " ◇"))
            : "";
    }

    private void SetHealth(float p1, float p2)
    {
        _p1Bar.Value = p1;
        _p2Bar.Value = p2;
    }

    private void SetPower(FighterState p1, FighterState p2)
    {
        _p1Power.Value = p1.Power / (float)FighterState.MaxPower;
        _p2Power.Value = p2.Power / (float)FighterState.MaxPower;
        SetMaxMode(_p1Max, _p1MaxBar, p1, ref _p1MaxPeak);
        SetMaxMode(_p2Max, _p2MaxBar, p2, ref _p2MaxPeak);
        if (p1.MaxModeActive && !_p1MaxWasActive || p2.MaxModeActive && !_p2MaxWasActive)
            TriggerMaxBurst();
        _p1MaxWasActive = p1.MaxModeActive;
        _p2MaxWasActive = p2.MaxModeActive;

        static void SetMaxMode(Label label, MaxBar bar, FighterState fighter, ref int peak)
        {
            int frames = fighter.MaxModeRemainingFrames;
            label.Visible = frames > 0;
            // 未激活/已结束时隐藏整条 MAX 时间槽，不留下无意义的黑色空槽。
            bar.Visible = frames > 0;
            if (frames > 0)
            {
                peak = Math.Max(peak, frames);
                label.Text = FormattableString.Invariant($"{L10n.T("hud.maxState")} {frames / 60.0:0.0}");
                bar.Value = peak > 0 ? frames / (float)peak : 0f;
            }
            else
            {
                peak = 0;
                bar.Value = 0f;
            }
        }
    }

    private void TriggerMaxBurst()
    {
        _maxBurst.Visible = true;
        _maxBurst.Modulate = Colors.White;
        _maxBurstTimer = 1.1f;
        _maxFlashTimer = 0.28f;
        _maxFlash.Color = new Color(1f, 0.55f, 0.15f, 0f);
    }

    private void PlaceCounters()
    {
        _counter[0].Position = _p1Combo.Position + new Vector2(0, 42);
        _counter[1].Position = _p2Combo.Position + new Vector2(108, 42);
    }

    internal void ResetCounters()
    {
        _counterScope = 0;
        _counterFrame = -1;
        for (int seat = 0; seat < 2; seat++)
        {
            _counterTicks[seat] = 0;
            _counter[seat].Visible = false;
        }
    }

    // Consume every committed step, including hits in the middle of a render batch.
    // No wall clock, speculative poses or post-hit reconstruction.
    internal void ObserveCounters(PresentationFrame frame)
    {
        if (frame.Scope < _counterScope || frame.Scope == _counterScope && frame.LogicFrame <= _counterFrame)
            return;
        if (frame.Scope != _counterScope)
            ResetCounters();
        _counterScope = frame.Scope;
        _counterFrame = frame.LogicFrame;
        for (int seat = 0; seat < 2; seat++)
            if (_counterTicks[seat] > 0 && frame.StateBefore.Fighter(1 - seat).HitstopRemainingFrames == 0)
                _counterTicks[seat]--;
        foreach (var hit in frame.Events)
            if (hit.CounterHit)
                _counterTicks[hit.SourceFighterId] = 42;
        for (int seat = 0; seat < 2; seat++)
        {
            _counter[seat].Visible = _counterTicks[seat] > 0;
            _counter[seat].Modulate = new Color(1, 1, 1, Math.Min(1f, _counterTicks[seat] / 10f));
        }
    }

    private void Combo(ComboState defender1, ComboState defender2)
    {
        // defender.Combo.AttackerId identifies the attacker of the incoming combo.
        if (!TrainingMode)
        {
            _p1Combo.Position = new Vector2(100, 150);
            _p2Combo.Position = new Vector2(860, 150);
            PlaceCounters();
        }
        bool p1 = defender2.Count >= 2 && defender2.AttackerId == 0;
        bool p2 = defender1.Count >= 2 && defender1.AttackerId == 1;
        _p1Combo.Visible = p1;
        _p2Combo.Visible = p2;
        _p1Combo.Text = p1 ? string.Format(L10n.T("hud.combo"), defender2.Count) : "";
        _p2Combo.Text = p2 ? string.Format(L10n.T("hud.combo"), defender1.Count) : "";
    }

    public void ShowBanner(string text, string? sub = null, Color? color = null)
    {
        _banner.Text = text;
        _banner.Visible = !string.IsNullOrEmpty(text);
        _banner.AddThemeColorOverride("font_color", color ?? Colors.White);
        _subBanner.Text = sub ?? "";
        _subBanner.Visible = !string.IsNullOrEmpty(sub);
    }

    public void HideBanner()
    {
        _banner.Visible = false;
        _subBanner.Visible = false;
    }

    public void FlashReversal(string text)
    {
        _reversal.Text = text;
        _reversal.Visible = true;
        _reversal.Modulate = Colors.White;
    }

    public void SetPauseItems(IReadOnlyList<string> items, int selected)
    {
        var lines = new List<string>(items.Count);
        for (int i = 0; i < items.Count; i++)
            lines.Add(i == selected ? $">  {items[i]}  <" : items[i]);
        _pauseItems.Text = string.Join("\n", lines);
    }

    public void ShowPause(bool visible) => _pauseOverlay.Visible = visible;

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_p1Hold > 0) _p1Hold = Math.Max(0, _p1Hold - dt);
        else _p1Trail = Math.Max(_p1Bar.Value, _p1Trail - dt * 0.55f);
        if (_p2Hold > 0) _p2Hold = Math.Max(0, _p2Hold - dt);
        else _p2Trail = Math.Max(_p2Bar.Value, _p2Trail - dt * 0.55f);
        if (_p1Bar.Value > _p1Trail) { _p1Trail = _p1Bar.Value; _p1Hold = 0.35f; }
        if (_p2Bar.Value > _p2Trail) { _p2Trail = _p2Bar.Value; _p2Hold = 0.35f; }
        _p1Bar.Trail = _p1Trail;
        _p2Bar.Trail = _p2Trail;
        _p1Bar.QueueRedraw();
        _p2Bar.QueueRedraw();
        _p1Power.QueueRedraw();
        _p2Power.QueueRedraw();
        _p1MaxBar.QueueRedraw();
        _p2MaxBar.QueueRedraw();
        if (_maxFlashTimer > 0f)
        {
            _maxFlashTimer = Math.Max(0f, _maxFlashTimer - dt);
            _maxFlash.Color = new Color(1f, 0.55f, 0.15f, 0.28f * (_maxFlashTimer / 0.28f));
        }
        else
        {
            _maxFlash.Color = new Color(1f, 0.55f, 0.15f, 0f);
        }
        if (_maxBurstTimer > 0f)
        {
            _maxBurstTimer = Math.Max(0f, _maxBurstTimer - dt);
            float pulse = 0.75f + 0.25f * Mathf.Sin(_maxBurstTimer * 24f);
            _maxBurst.Modulate = new Color(1f, 1f, 1f, Math.Min(1f, _maxBurstTimer * 2f) * pulse);
            if (_maxBurstTimer <= 0f)
                _maxBurst.Visible = false;
        }
        if (_reversal.Visible)
        {
            _reversal.Modulate = new Color(1, 1, 1, Math.Max(0f, _reversal.Modulate.A - dt * 0.8f));
            if (_reversal.Modulate.A <= 0.01f)
                _reversal.Visible = false;
        }
    }
}
