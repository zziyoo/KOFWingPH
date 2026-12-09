using Godot;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Team;

namespace NewKOF.Game;

/// <summary>
/// MVP-A game shell: title -> main menu -> character/stage select -> battle -> results.
/// The shell owns menus and settings; BattleCore still owns every combat decision.
/// </summary>
public sealed partial class GameRoot : Control
{
    private enum Screen
    {
        Title,
        MainMenu,
        CharacterSelect,
        TeamSelect,
        StageSelect,
        Versus,
        Battle,
        Results,
        Settings,
        KeyConfig,
        PadConfig,
        InputTest,
    }

    private enum MatchMode { Duel, Cpu, Team, Training }

    private sealed record MenuItem(string Label, bool Enabled, Action? Action);

    private RosterDatabase _roster = null!;
    private IReadOnlyList<StageRuntime> _stages = null!;
    private IReadOnlyList<StageRuntime> _versusStages = null!;
    private IReadOnlyList<StageRuntime> _trainingStages = null!;
    private GameSettings _settings = null!;
    private InputBindings _bindings = null!;
    private GameAudio _audio = null!;
    private Font _regular = null!;
    private Font _bold = null!;
    private Font _extra = null!;
    private GameBackdrop _backdrop = null!;
    private Control _ui = null!;
    private CanvasLayer _hudLayer = null!;
    private GameHud _hud = null!;
    private BattleScene? _battle;

    private Screen _screen;
    private MatchMode _mode;
    private int _mainIndex;
    private int _p1Index;
    private int _p2Index;
    private bool _p1Ready;
    private bool _p2Ready;
    private int _stageIndex;
    private int _pauseIndex;
    private int _resultIndex;
    private int _settingsIndex;
    private int _keyIndex;
    private bool _keyListening;
    private string _keyStatus = "";
    private int _padIndex;
    private bool _padListening;
    private string _padStatus = "";
    private Label? _inputTestBody;
    private Label? _inputTestBindsP1;
    private Label? _inputTestBindsP2;
    private float _padStickX;
    private float _padStickY;
    private float _padDirTimer;
    private Key _padDirKey = Key.None;
    private float _devicePoll = 0.5f;
    private readonly int[] _p1Team = { 0, 1, 0 };
    private readonly int[] _p2Team = { 1, 0, 1 };
    private int _p1TeamCursor;
    private int _p2TeamCursor;
    private bool _pauseOpen;
    private Key _navKey = Key.None;
    private float _navTimer;

    private bool _trainingMenu;
    private bool _trainingMoveList;
    private int _trainingIndex;
    private int _trainingSpot = 1;
    private int _trainingRegen;
    private int _trainingPowerP1;
    private int _trainingPowerP2;
    private bool _trainingInfinitePower;
    private int _trainingScenario;
    private bool _trainingInfoVisible = true;
    private bool _trainingHitboxes;
    private readonly int[] _trainingLastDamage = new int[2];
    private readonly int[] _trainingComboDamage = new int[2];

    private double _versusTimer;
    private double _battleSeconds;
    private double _phaseSeconds;
    private MatchPhase _lastDuelPhase = MatchPhase.NotStarted;
    private TeamMatchPhase _lastTeamPhase = TeamMatchPhase.NotStarted;
    private int _lastRoundNumber;
    private int _lastBoutNumber;
    private bool _introPlayed;
    private bool _fightPlayed;
    private bool _roundEnded;
    private bool _resultsShown;
    private readonly HashSet<string> _playedEvents = new(StringComparer.Ordinal);

    private IReadOnlyList<RosterEntry> Selectable => _roster.Selectable;
    private RosterEntry P1Entry => Selectable[Math.Clamp(_p1Index, 0, Selectable.Count - 1)];
    private RosterEntry P2Entry => Selectable[Math.Clamp(_p2Index, 0, Selectable.Count - 1)];
    private IReadOnlyList<StageRuntime> ActiveStages =>
        (_mode == MatchMode.Training ? _trainingStages : _versusStages);
    private StageRuntime Stage => ActiveStages[Math.Clamp(_stageIndex, 0, ActiveStages.Count - 1)];

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        GetTree().AutoAcceptQuit = false;
        ProcessMode = ProcessModeEnum.Always;
        _roster = RosterDatabase.Load();
        _stages = StageCatalog.Load();
        // Menu-art composites and local test stages stay loadable but no longer sit in the
        // formal competitive carousel; training rooms get their own list.
        _versusStages = _stages.Where(stage => stage.Category == "competitive").ToArray();
        _trainingStages = _stages.Where(stage => stage.Category == "training").ToArray();
        if (_versusStages.Count == 0)
            _versusStages = _stages;
        if (_trainingStages.Count == 0)
            _trainingStages = _versusStages;
        _stageIndex = DefaultStageIndex(_versusStages, "wing-twin-dragon-tower");
        _settings = GameSettings.Current;
        _bindings = InputBindings.Current;
        string[] args = OS.GetCmdlineUserArgs();
        if (args.Contains("--sim-pad-p1"))
        {
            _bindings.P1Device = PlayerDevice.Gamepad;
            _bindings.P1PadGuid = "sim-pad-1";
            _bindings.P1PadName = "SIMULATED PAD 1";
        }
        if (args.Contains("--sim-pad-p2"))
        {
            _bindings.P2Device = PlayerDevice.Gamepad;
            _bindings.P2PadGuid = "sim-pad-2";
            _bindings.P2PadName = "SIMULATED PAD 2";
        }
        _bindings.RefreshDevices();
        BattleScene.InjectedCatalog = _roster.Catalog;
        if (DisplayServer.GetName() != "headless")
            DisplayServer.WindowSetSize(new Vector2I(_settings.WindowWidth, _settings.WindowHeight));

        if (L10n.Chinese)
        {
            Font cjk = LoadFont("res://data/ui/fonts/NotoSansSC-VF.ttf");
            _regular = cjk;
            _bold = Variation(cjk, 650);
            _extra = Variation(cjk, 850);
        }
        else
        {
            _regular = LoadFont("res://data/ui/fonts/OpenSans-Regular.ttf");
            _bold = LoadFont("res://data/ui/fonts/OpenSans-Bold.ttf");
            _extra = LoadFont("res://data/ui/fonts/OpenSans-ExtraBold.ttf");
        }
        var theme = new Theme { DefaultFont = _regular, DefaultFontSize = 20 };
        Theme = theme;

        var backgroundLayer = new CanvasLayer { Name = "BackdropLayer", Layer = 4 };
        AddChild(backgroundLayer);
        _backdrop = new GameBackdrop { Name = "Backdrop", Size = new Vector2(1280, 720) };
        backgroundLayer.AddChild(_backdrop);
        var screenLayer = new CanvasLayer { Name = "ScreenLayer", Layer = 5 };
        AddChild(screenLayer);
        _ui = new Control { Name = "Screens", MouseFilter = MouseFilterEnum.Ignore,
            Position = Vector2.Zero, Size = new Vector2(1280, 720) };
        screenLayer.AddChild(_ui);

        _audio = new GameAudio { Name = "Audio" };
        AddChild(_audio);
        _audio.Initialize();
        _audio.ApplyVolumes();

        _hudLayer = new CanvasLayer { Name = "HudLayer", Layer = 10 };
        AddChild(_hudLayer);
        _hud = new GameHud(_roster, _regular, _bold, _extra) { Visible = false };
        _hudLayer.AddChild(_hud);

        if (OS.GetCmdlineUserArgs().Any(arg =>
                arg.StartsWith("--ui-shot-dir=") || arg.StartsWith("--ui-key=") ||
                arg.StartsWith("--ui-quit-frame=")))
            AddChild(new UiCapture { Name = "UiCapture" });
        if (ArgInt("--ui-maxfps", 0) is int maxFps and > 0)
            Engine.MaxFps = maxFps;

        ShowTitle();
    }

    public override void _ExitTree()
    {
        _audio?.Shutdown();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            _quitRequested = true;
            _quitFrames = 30;
            PrepareQuit();
        }
    }

    /// <summary>Current authoritative logic frame of the live battle, or -1 in menus.</summary>
    public int CurrentLogicFrame => _battle?.CurrentLogicFrame ?? -1;

    /// <summary>Last presented logic frame (debug drivers map renders to it), or -1.</summary>
    public int DebugLogicFrame => _battle is { LastPresentationLogicFrame: >= 0 } battle
        ? battle.LastPresentationLogicFrame
        : CurrentLogicFrame;

    /// <summary>Current shell screen name (debug drivers only).</summary>
    public string ShellScreen => _screen.ToString();

    /// <summary>Currently highlighted stage id (debug drivers only).</summary>
    public string ShellStageId => Stage.StageId;

    public void PrepareQuit()
    {
        _audio?.Shutdown();
        FreeBattle();
    }

    private static Font LoadFont(string path)
    {
        if (ResourceLoader.Exists(path))
            return ResourceLoader.Load<Font>(path);
        return ThemeDB.FallbackFont;
    }

    private static Font Variation(Font baseFont, float weight)
    {
        var variation = new FontVariation
        {
            BaseFont = baseFont,
            VariationEmbolden = weight >= 800 ? 1.1f : weight >= 600 ? 0.45f : 0f,
        };
        var axes = new Godot.Collections.Dictionary { ["wght"] = weight };
        variation.VariationOpentype = axes;
        return variation;
    }

    private Font LoadUiFont() => L10n.Chinese
        ? LoadFont("res://data/ui/fonts/NotoSansSC-VF.ttf")
        : LoadFont("res://data/ui/fonts/OpenSans-Regular.ttf");

    // ── input routing ──────────────────────────────────────────────

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventJoypadButton pad)
        {
            if (_screen == Screen.PadConfig && _padListening && pad.Pressed)
            {
                BindCapturedPad(pad.ButtonIndex);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (pad.Pressed)
                HandlePadButton(pad.ButtonIndex, pad.Device);
            return;
        }
        if (@event is InputEventJoypadMotion motion)
        {
            if (motion.Axis == JoyAxis.LeftX)
                _padStickX = motion.AxisValue;
            else if (motion.Axis == JoyAxis.LeftY)
                _padStickY = motion.AxisValue;
            UpdatePadStick(motion.Device, force: true);
            return;
        }
        if (@event is not InputEventKey key)
            return;
        if (key.Echo)
        {
            if (_screen is not (Screen.Battle or Screen.KeyConfig or Screen.PadConfig or Screen.Versus))
                ApplyNav(key.Keycode);
            return;
        }

        if (_screen == Screen.KeyConfig && _keyListening)
        {
            if (key.Pressed && key.Keycode != Key.None)
            {
                BindCapturedKey(key.Keycode);
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_screen == Screen.Battle)
        {
            HandleBattleKey(key);
            return;
        }

        if (!key.Pressed)
        {
            if (key.Keycode == _navKey)
                _navKey = Key.None;
            return;
        }

        if (IsDirection(key.Keycode))
        {
            _navKey = key.Keycode;
            _navTimer = 0.32f;
            ApplyNav(key.Keycode);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_screen is Screen.CharacterSelect or Screen.TeamSelect && TrySeatConfirm(key.Keycode))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (IsConfirm(key.Keycode))
        {
            Confirm();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (IsBack(key.Keycode))
        {
            Back();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_screen == Screen.KeyConfig && key.Keycode == Key.R && !_keyListening)
        {
            _bindings.ResetDefaults();
            _bindings.Save();
            _keyStatus = L10n.T("keys.defaults");
            _audio.Confirm();
            Rebuild();
        }
        if (_screen == Screen.PadConfig && key.Keycode == Key.R && !_padListening)
        {
            _bindings.ResetDefaults();
            _bindings.Save();
            _padStatus = L10n.T("pad.defaults");
            _audio.Confirm();
            Rebuild();
        }
        if (_screen == Screen.InputTest && IsConfirm(key.Keycode))
        {
            _audio.Back();
            Go(Screen.Settings);
        }
    }

    private void HandlePadButton(JoyButton button, int device)
    {
        if (_screen == Screen.CharacterSelect)
        {
            for (int seat = 0; seat < 2; seat++)
            {
                if (_bindings.PadIndex(seat) != device ||
                    !_bindings.TryPadAction(seat, button, out FightAction action) ||
                    action != FightAction.LightPunch)
                    continue;
                Key confirm = _bindings.Keys(seat, FightAction.LightPunch)[0];
                _Input(new InputEventKey { Keycode = confirm, PhysicalKeycode = confirm, Pressed = true });
                return;
            }
        }
        Key? mapped = button switch
        {
            JoyButton.DpadUp => Key.Up,
            JoyButton.DpadDown => Key.Down,
            JoyButton.DpadLeft => Key.Left,
            JoyButton.DpadRight => Key.Right,
            _ => null,
        };
        if (mapped is null)
        {
            if (_bindings.TryGetPadMenu(button, out MenuAction menu))
            {
                mapped = menu switch
                {
                    MenuAction.Confirm => Key.Enter,
                    MenuAction.Back => Key.Escape,
                    MenuAction.Pause => Key.F1,
                    _ => null,
                };
            }
        }
        if (mapped is null)
            return;

        if (_screen == Screen.Battle)
        {
            bool menuActive = _pauseOpen || _trainingMenu || _trainingMoveList;
            if (mapped == Key.F1 || menuActive)
                HandleBattleKey(new InputEventKey { Keycode = mapped.Value, Pressed = true });
            return;
        }
        _Input(new InputEventKey { Keycode = mapped.Value, PhysicalKeycode = mapped.Value, Pressed = true });
    }

    private void UpdatePadStick(int device, bool force)
    {
        if (_screen is Screen.InputTest or Screen.PadConfig or Screen.KeyConfig)
            return;
        bool menuOnly = _screen != Screen.Battle || _pauseOpen || _trainingMenu || _trainingMoveList;
        if (!menuOnly)
            return;
        float deadzone = _bindings.PadDeadzone;
        Key dir = Key.None;
        if (_padStickX <= -deadzone) dir = Key.Left;
        else if (_padStickX >= deadzone) dir = Key.Right;
        if (_padStickY <= -deadzone) dir = Key.Up;
        else if (_padStickY >= deadzone) dir = Key.Down;
        if (dir == Key.None)
        {
            _padDirKey = Key.None;
            _padDirTimer = 0;
            return;
        }
        if (!force && (dir != _padDirKey || _padDirTimer > 0))
            return;
        _padDirKey = dir;
        _padDirTimer = 0.22f;
        if (_screen == Screen.Battle)
            HandleBattleKey(new InputEventKey { Keycode = dir, Pressed = true });
        else
        {
            _navKey = dir;
            _navTimer = 0.24f;
            ApplyNav(dir);
        }
    }

    public override void _Process(double delta)
    {
        if (_navKey != Key.None && _screen is not (Screen.Battle or Screen.KeyConfig or Screen.Versus))
        {
            if (!Input.IsKeyPressed(_navKey))
            {
                _navKey = Key.None;
            }
            else
            {
                _navTimer -= (float)delta;
                if (_navTimer <= 0)
                {
                    ApplyNav(_navKey);
                    _navTimer = 0.11f;
                }
            }
        }
        _devicePoll -= (float)delta;
        if (_devicePoll <= 0)
        {
            _devicePoll = 0.5f;
            _bindings.RefreshDevices();
        }
        if (_padDirTimer > 0)
        {
            _padDirTimer -= (float)delta;
            if (_padDirTimer <= 0)
                UpdatePadStick(0, force: false);
        }
        if (_screen == Screen.Versus)
        {
            _versusTimer -= delta;
            if (_versusTimer <= 0)
                StartBattle();
        }
        if (_screen == Screen.InputTest)
            UpdateInputTest();
        if (_screen == Screen.Battle)
            TickBattle(delta);
        if (_quitRequested && --_quitFrames <= 0)
            GetTree().Quit();
        if (_battle is not null && OS.GetCmdlineUserArgs().Contains("--ui-fps-audit"))
        {
            _fpsSeconds += delta;
            if (_fpsSeconds >= 1.0)
            {
                _fpsSeconds = 0;
                GD.Print($"Project FPS: {Engine.GetFramesPerSecond()}");
                GD.Print($"[MvpRealtime] backlog={_battle.DroppedSteps} phase={_battle.ManagedPaused} logic={_battle.CurrentBattleState?.Frame ?? -1}");
            }
        }
    }

    private double _fpsSeconds;
    private bool _quitRequested;
    private int _quitFrames;

    private bool IsDirection(Key key) =>
        IsUp(key) || IsDown(key) || IsLeft(key) || IsRight(key);

    private bool IsUp(Key key) => MatchesFight(key, FightAction.Up);
    private bool IsDown(Key key) => MatchesFight(key, FightAction.Down);
    private bool IsLeft(Key key) => MatchesFight(key, FightAction.Left);
    private bool IsRight(Key key) => MatchesFight(key, FightAction.Right);

    private bool MatchesFight(Key key, FightAction action)
    {
        for (int seat = 0; seat < 2; seat++)
            if (_bindings.Keys(seat, action).Contains(key))
                return true;
        return false;
    }

    private bool IsConfirm(Key key) =>
        _bindings.Matches(MenuAction.Confirm, key) ||
        _bindings.Keys(0, FightAction.LightPunch).Contains(key) ||
        _bindings.Keys(1, FightAction.LightPunch).Contains(key) ||
        key == Key.Space;

    private bool IsBack(Key key) =>
        _bindings.Matches(MenuAction.Back, key) || key == Key.Backspace;

    private bool IsPause(Key key) =>
        _bindings.Matches(MenuAction.Pause, key) || key == Key.Escape;

    // ── screen flow ────────────────────────────────────────────────

    private void Rebuild()
    {
        foreach (Node child in _ui.GetChildren())
        {
            _ui.RemoveChild(child);
            child.QueueFree();
        }
        _backdrop.ShowGrid = true;
        _backdrop.ArtOpacity = 0.34f;
        _backdrop.Standee = null;
        _backdrop.Art = null;
        switch (_screen)
        {
            case Screen.Title: BuildTitle(); break;
            case Screen.MainMenu: BuildMainMenu(); break;
            case Screen.CharacterSelect: BuildCharacterSelect(); break;
            case Screen.TeamSelect: BuildTeamSelect(); break;
            case Screen.StageSelect: BuildStageSelect(); break;
            case Screen.Versus: BuildVersus(); break;
            case Screen.Results: BuildResults(); break;
            case Screen.Settings: BuildSettings(); break;
            case Screen.KeyConfig: BuildKeyConfig(); break;
            case Screen.PadConfig: BuildPadConfig(); break;
            case Screen.InputTest: BuildInputTest(); break;
        }
    }

    private void Go(Screen screen)
    {
        _screen = screen;
        GD.Print($"[MvpScreen] {screen}");
        _pauseOpen = false;
        _hud.ShowPause(false);
        _navKey = Key.None;
        _ui.Visible = screen != Screen.Battle;
        Rebuild();
    }

    private void ShowTitle()
    {
        _mode = MatchMode.Duel;
        _p1Index = 0;
        _p2Index = Math.Min(1, Selectable.Count - 1);
        _p1Ready = _p2Ready = false;
        _stageIndex = DefaultStageIndex(_versusStages, "wing-twin-dragon-tower");
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        _backdrop.Standee = LoadTex(P1Entry.FullBodyPath);
        _backdrop.Dimmed = false;
        _audio.PlayBgm("res://data/audio/bgm/menu.mp3");
        Go(Screen.Title);
    }

    private void ShowMainMenu()
    {
        _mainIndex = 0;
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        _backdrop.Standee = LoadTex(P1Entry.FullBodyPath);
        _backdrop.Dimmed = false;
        _audio.PlayBgm("res://data/audio/bgm/menu.mp3");
        Go(Screen.MainMenu);
    }

    private void Confirm()
    {
        switch (_screen)
        {
            case Screen.Title:
                _audio.Confirm();
                ShowMainMenu();
                break;
            case Screen.MainMenu:
                ConfirmMain();
                break;
            case Screen.CharacterSelect:
                ConfirmCharacter();
                break;
            case Screen.TeamSelect:
                if (_p1Ready && _p2Ready)
                {
                    _audio.Confirm();
                    Go(Screen.StageSelect);
                }
                else
                {
                    _audio.Back();
                }
                break;
            case Screen.StageSelect:
                _audio.Confirm();
                StartVersus();
                break;
            case Screen.Settings:
                ConfirmSettings();
                break;
            case Screen.KeyConfig:
                ConfirmKeyRow();
                break;
            case Screen.PadConfig:
                ConfirmPadRow();
                break;
            case Screen.InputTest:
                _audio.Back();
                Go(Screen.Settings);
                break;
            case Screen.Results:
                ConfirmResult();
                break;
        }
    }

    private void Back()
    {
        switch (_screen)
        {
            case Screen.Title:
                GetTree().Quit();
                break;
            case Screen.MainMenu:
                _audio.Back();
                ShowTitle();
                break;
            case Screen.CharacterSelect:
                _audio.Back();
                ShowMainMenu();
                break;
            case Screen.TeamSelect:
                _audio.Back();
                ShowMainMenu();
                break;
            case Screen.StageSelect:
                _audio.Back();
                Go(Screen.CharacterSelect);
                break;
            case Screen.Settings:
                _audio.Back();
                _settings.Save();
                ShowMainMenu();
                break;
            case Screen.KeyConfig:
            case Screen.PadConfig:
            case Screen.InputTest:
                _audio.Back();
                _bindings.Save();
                Go(Screen.Settings);
                break;
            case Screen.Results:
                _audio.Back();
                LeaveResultsToMain();
                break;
        }
    }

    private void ApplyNav(Key key)
    {
        int vertical = IsUp(key) ? -1 : IsDown(key) ? 1 : 0;
        int horizontal = IsLeft(key) ? -1 : IsRight(key) ? 1 : 0;
        switch (_screen)
        {
            case Screen.MainMenu:
                if (vertical != 0) MoveMain(vertical);
                break;
            case Screen.CharacterSelect:
                HandleSelectNav(key, vertical, horizontal);
                break;
            case Screen.TeamSelect:
                HandleTeamNav(key, vertical, horizontal);
                break;
            case Screen.StageSelect:
                if (horizontal != 0) MoveStage(horizontal);
                break;
            case Screen.Settings:
                if (vertical != 0) MoveSettings(vertical);
                else if (horizontal != 0) AdjustSetting(horizontal);
                break;
            case Screen.KeyConfig:
                if (vertical != 0) MoveKeyRow(vertical);
                break;
            case Screen.PadConfig:
                if (vertical != 0) MovePadRow(vertical);
                else if (horizontal != 0) AdjustPadRow(horizontal);
                break;
            case Screen.Results:
                if (vertical != 0) MoveResult(vertical);
                break;
        }
    }

    private static Texture2D? LoadTex(string path) =>
        !string.IsNullOrEmpty(path) && ResourceLoader.Exists(path, "Texture2D")
            ? ResourceLoader.Load<Texture2D>(path)
            : null;

    // ── main menu ─────────────────────────────────────────────────

    private List<MenuItem> MainItems() => new()
    {
        new(L10n.T("menu.pvp"), true, () => BeginSelection(MatchMode.Duel)),
        new(L10n.T("menu.cpu"), true, () => BeginSelection(MatchMode.Cpu)),
        new(L10n.T("menu.team"), true, () => BeginTeamSelection()),
        new(L10n.T("menu.practice"), true, () => BeginSelection(MatchMode.Training)),
        new(L10n.T("menu.settings"), true, () => { _settingsIndex = 0; Go(Screen.Settings); }),
        new(L10n.T("menu.quit"), true, () => GetTree().Quit()),
    };

    private void ConfirmMain()
    {
        List<MenuItem> items = MainItems();
        if (_mainIndex < 0 || _mainIndex >= items.Count || !items[_mainIndex].Enabled)
        {
            _audio.Back();
            return;
        }
        _audio.Confirm();
        items[_mainIndex].Action?.Invoke();
    }

    private void MoveMain(int delta)
    {
        List<MenuItem> items = MainItems();
        int next = _mainIndex;
        for (int i = 0; i < items.Count; i++)
        {
            next = (next + delta + items.Count) % items.Count;
            if (items[next].Enabled)
                break;
        }
        if (next != _mainIndex)
        {
            _mainIndex = next;
            _navTimer = 0.24f;
            _audio.Move();
            Rebuild();
        }
    }

    private void BeginSelection(MatchMode mode)
    {
        _mode = mode;
        _p1Ready = false;
        _p2Ready = false;
        _stageIndex = mode == MatchMode.Training
            ? DefaultStageIndex(_trainingStages, "interactive-training")
            : DefaultStageIndex(_versusStages, "wing-twin-dragon-tower");
        if (mode == MatchMode.Cpu)
        {
            _p2Index = (_p1Index + 1) % Selectable.Count;
        }
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        _backdrop.Standee = LoadTex(P1Entry.FullBodyPath);
        _backdrop.Dimmed = true;
        _audio.PlayBgm("res://data/audio/bgm/select.mp3");
        Go(Screen.CharacterSelect);
    }

    private void BeginTeamSelection()
    {
        _mode = MatchMode.Team;
        _p1Ready = _p2Ready = false;
        _p1TeamCursor = _p2TeamCursor = 0;
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        _backdrop.Dimmed = true;
        _audio.PlayBgm("res://data/audio/bgm/select.mp3");
        Go(Screen.TeamSelect);
    }

    // ── character select ──────────────────────────────────────────

    private void HandleSelectNav(Key key, int vertical, int horizontal)
    {
        bool p1Keys = MatchesFight(key, FightAction.Left) && _bindings.Keys(0, FightAction.Left).Contains(key) ||
                      MatchesFight(key, FightAction.Right) && _bindings.Keys(0, FightAction.Right).Contains(key);
        bool p2Keys = MatchesFight(key, FightAction.Left) && _bindings.Keys(1, FightAction.Left).Contains(key) ||
                      MatchesFight(key, FightAction.Right) && _bindings.Keys(1, FightAction.Right).Contains(key);
        if (p1Keys && horizontal != 0)
        {
            _p1Index = Wrap(_p1Index + horizontal, Selectable.Count);
            _p1Ready = false;
            _audio.Move();
            Rebuild();
        }
        else if (p2Keys && horizontal != 0 && _mode != MatchMode.Cpu)
        {
            _p2Index = Wrap(_p2Index + horizontal, Selectable.Count);
            _p2Ready = false;
            _audio.Move();
            Rebuild();
        }
        else if (horizontal != 0)
        {
            _p1Index = Wrap(_p1Index + horizontal, Selectable.Count);
            _p1Ready = false;
            _audio.Move();
            Rebuild();
        }
    }

    private bool TrySeatConfirm(Key key)
    {
        if (_bindings.Keys(0, FightAction.LightPunch).Contains(key))
        {
            if (_screen == Screen.CharacterSelect) ConfirmSeat(0);
            else ConfirmTeamSlot(0);
            return true;
        }
        if (_bindings.Keys(1, FightAction.LightPunch).Contains(key))
        {
            if (_screen == Screen.CharacterSelect) ConfirmSeat(1);
            else ConfirmTeamSlot(1);
            return true;
        }
        return false;
    }

    private void ConfirmCharacter()
    {
        if (_mode == MatchMode.Cpu && !_p1Ready)
        {
            ConfirmSeat(0);
            return;
        }
        if (_p1Ready && _p2Ready)
        {
            _audio.Confirm();
            Go(Screen.StageSelect);
        }
        else
        {
            _audio.Back();
        }
    }

    // Called by J/comma: confirm the matching seat independently.
    private void ConfirmSeat(int seat)
    {
        if (seat == 0)
            _p1Ready = true;
        else if (_mode != MatchMode.Cpu)
            _p2Ready = true;
        _audio.Confirm();
        if (_mode == MatchMode.Cpu && _p1Ready)
        {
            _p2Index = (_p1Index + 1) % Selectable.Count;
            _p2Ready = true;
        }
        Rebuild();
    }

    // ── team select ───────────────────────────────────────────────

    private void HandleTeamNav(Key key, int vertical, int horizontal)
    {
        bool p1key = _bindings.Keys(0, FightAction.Up).Contains(key) || _bindings.Keys(0, FightAction.Down).Contains(key) ||
                     _bindings.Keys(0, FightAction.Left).Contains(key) || _bindings.Keys(0, FightAction.Right).Contains(key);
        bool p2key = _bindings.Keys(1, FightAction.Up).Contains(key) || _bindings.Keys(1, FightAction.Down).Contains(key) ||
                     _bindings.Keys(1, FightAction.Left).Contains(key) || _bindings.Keys(1, FightAction.Right).Contains(key);
        int seat = p2key && !p1key ? 1 : 0;
        if (vertical != 0)
        {
            if (seat == 0) _p1TeamCursor = (_p1TeamCursor + vertical + 3) % 3;
            else _p2TeamCursor = (_p2TeamCursor + vertical + 3) % 3;
            _audio.Move();
        }
        else if (horizontal != 0)
        {
            if (seat == 0) _p1Team[_p1TeamCursor] = Wrap(_p1Team[_p1TeamCursor] + horizontal, Selectable.Count);
            else _p2Team[_p2TeamCursor] = Wrap(_p2Team[_p2TeamCursor] + horizontal, Selectable.Count);
            if (seat == 0) _p1Ready = false; else _p2Ready = false;
            _audio.Move();
        }
        Rebuild();
    }

    private void ConfirmTeamSlot(int seat)
    {
        if (seat == 0)
        {
            _p1Ready = true;
            _audio.Confirm();
        }
        else
        {
            _p2Ready = true;
            _audio.Confirm();
        }
        Rebuild();
    }

    // ── stage select ──────────────────────────────────────────────

    private static int DefaultStageIndex(IReadOnlyList<StageRuntime> stages, string preferred)
    {
        for (int i = 0; i < stages.Count; i++)
            if (stages[i].StageId == preferred)
                return i;
        return 0;
    }

    private void MoveStage(int delta)
    {
        int next = Wrap(_stageIndex + delta, ActiveStages.Count);
        if (next == _stageIndex)
            return;
        _stageIndex = next;
        _navTimer = 0.24f;
        _audio.Move();
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        Rebuild();
    }

    // ── versus / battle ───────────────────────────────────────────

    private void StartVersus()
    {
        _screen = Screen.Versus;
        GD.Print("[MvpScreen] Versus");
        _ui.Visible = true;
        _versusTimer = 1.7;
        _audio.Sfx("res://data/audio/ui/confirm.wav");
        Rebuild();
    }

    private void StartBattle()
    {
        FreeBattle();
        GameSettings current = _settings;
        int rounds = ArgInt("--ui-rounds", current.RoundsToWin);
        int roundSeconds = ArgInt("--ui-round-time", current.RoundTimeSeconds);
        int ai = ArgInt("--ui-ai", current.AiDifficulty);
        int maxRounds = Math.Max(current.MaxRounds, rounds * 2 - 1);
        MatchRules rules = new(roundsToWin: rounds, maxRounds: maxRounds,
            roundTimeSeconds: roundSeconds);
        var scene = GD.Load<PackedScene>("res://scenes/Battle.tscn").Instantiate<BattleScene>();
        scene.Name = "Battle";
        AddChild(scene);
        BattleScene.InjectedCatalog = _roster.Catalog;
        scene.SetManagedAiDifficulty(ai);
        _hud.TrainingMode = _mode == MatchMode.Training;
        _hud.SetTrainingVisible(_mode == MatchMode.Training && _trainingInfoVisible);
        if (_mode == MatchMode.Team)
        {
            string[] p1 = _p1Team.Select(i => Selectable[i].FighterId).ToArray();
            string[] p2 = _p2Team.Select(i => Selectable[i].FighterId).ToArray();
            scene.StartManagedTeam(p1, p2, Stage, false,
                new TeamMatchRules(roundSeconds));
            _hud.BindFighters(Selectable[_p1Team[0]], Selectable[_p2Team[0]]);
        }
        else if (_mode == MatchMode.Training)
        {
            GD.Print($"[MvpTraining] start p1={P1Entry.FighterId} dummy={P2Entry.FighterId} " +
                $"stage={Stage.StageId}");
            scene.StartManagedTraining(P1Entry.FighterId, P2Entry.FighterId, Stage);
            _hud.BindFighters(P1Entry, P2Entry);
            _trainingSpot = 1;
            _trainingRegen = 0;
            _trainingPowerP1 = 0;
            _trainingPowerP2 = 0;
            _trainingInfinitePower = false;
            _trainingScenario = 0;
            _trainingHitboxes = false;
            DummyGuard guard = ArgString("--ui-training-guard") switch
            {
                "always" => DummyGuard.Always,
                "after" => DummyGuard.AfterFirstHit,
                _ => DummyGuard.Never,
            };
            scene.SetTrainingDummy(DummyStance.Stand, guard);
            scene.SetTrainingRecovery(0);
            scene.SetDebugBoxes(false);
            _trainingLastDamage[0] = _trainingLastDamage[1] = 0;
            _trainingComboDamage[0] = _trainingComboDamage[1] = 0;
        }
        else
        {
            scene.StartManagedDuel(P1Entry.FighterId, P2Entry.FighterId, Stage,
                _mode == MatchMode.Cpu, rules);
            _hud.BindFighters(P1Entry, P2Entry);
        }
        scene.SetSeatTint(1, new Color(0.74f, 0.84f, 1f));
        scene.SetManagedPaused(true);
        _battle = scene;
        _introActive = true;
        _screen = Screen.Battle;
        GD.Print("[MvpScreen] Battle");
        GD.Print($"[MvpStage] id={Stage.StageId} name={Stage.DisplayName} " +
            $"category={Stage.Category} bgm={Stage.BgmPath}");
        _ui.Visible = false;
        _backdrop.Visible = false;
        _hud.Visible = true;
        _hud.ShowPause(false);
        _hud.HideBanner();
        _pauseOpen = false;
        _battleSeconds = 0;
        _phaseSeconds = 0;
        _introPlayed = false;
        _fightPlayed = false;
        _roundEnded = false;
        _resultsShown = false;
        _lastDuelPhase = MatchPhase.NotStarted;
        _lastTeamPhase = TeamMatchPhase.NotStarted;
        _lastRoundNumber = 0;
        _lastBoutNumber = 0;
        _playedEvents.Clear();
        _audio.PlayBgm(Stage.BgmPath);
    }

    private void FreeBattle()
    {
        if (_battle is null)
            return;
        _battle.StopManagedBattle();
        RemoveChild(_battle);
        _battle.QueueFree();
        _battle = null;
        _hud.Visible = false;
        _hud.ShowPause(false);
        _hud.HideBanner();
        _hud.SetTrainingVisible(false);
        _hud.TrainingMode = false;
        _pauseOpen = false;
        _trainingMenu = false;
        _trainingMoveList = false;
        _ui.Visible = true;
        _backdrop.Visible = true;
    }

    private void LeaveResultsToMain()
    {
        FreeBattle();
        _screen = Screen.MainMenu;
        ShowMainMenu();
    }

    private void ConfirmResult()
    {
        switch (_resultIndex)
        {
            case 0:
                _audio.Confirm();
                FreeBattle();
                _screen = Screen.Versus;
                _versusTimer = 1.2;
                Rebuild();
                break;
            case 1:
                _audio.Confirm();
                FreeBattle();
                BeginSelection(_mode);
                break;
            case 2:
                _audio.Confirm();
                LeaveResultsToMain();
                break;
        }
    }

    private void MoveResult(int delta)
    {
        _resultIndex = Wrap(_resultIndex + delta, 3);
        _audio.Move();
        Rebuild();
    }

    private static int Wrap(int value, int count) => (value % count + count) % count;

    private static string? ArgString(string name)
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith(name + "=", StringComparison.Ordinal))
                return arg[(name.Length + 1)..];
        return null;
    }

    private static int ArgInt(string name, int fallback)
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith(name + "=", StringComparison.Ordinal) &&
                int.TryParse(arg[(name.Length + 1)..], out int value))
                return value;
        return fallback;
    }
}
