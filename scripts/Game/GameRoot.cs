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
        ResourcePacks,
        PaletteEditor,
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
        Network,
    }

    private enum MatchMode { Duel, Cpu, Team, Training }

    private sealed record MenuItem(string Id, bool Enabled, Action? Action)
    {
        public string Label => L10n.T(Id);
    }

    // UiCapture sends real inputs. Resolve its destinations from the same ordered
    // menu the player sees, including the editor between Settings and Quit.
    internal int MainMenuIndex(string id) => MainItems().FindIndex(item => item.Id == id);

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
    private int _keyNavCol;
    private bool _keyListening;
    private string _keyStatus = "";
    private int _padIndex;
    private int _padNavCol;
    private bool _padListening;
    private string _padStatus = "";
    private Label? _inputTestBody;
    private Label? _inputTestBindsP1;
    private Label? _inputTestBindsP2;
    private float _devicePoll = 0.5f;
    private readonly int[] _p1Team = { 0, 1, 0 };
    private readonly int[] _p2Team = { 1, 0, 1 };
    private int _p1TeamCursor;
    private int _p2TeamCursor;
    private bool _pauseOpen;
    private readonly MenuInputRouter _menu = new();
    private int _screenEpoch;
    private int _polledEpoch = -1;

    private bool _trainingMenu;
    private bool _trainingMoveList;
    private bool _moveListFromTraining;
    private int _trainingIndex;
    private int _trainingSpot = 1;
    private int _trainingRegen;
    private int _trainingPowerP1;
    private int _trainingPowerP2;
    private bool _trainingInfinitePower;
    private int _trainingScenario;
    private bool _trainingInfoVisible = true;
    private bool _trainingHitboxes;
    private int _trainingPowerRegen;
    private int _trainingRowScroll;
    private int _moveListSeat;
    private readonly int[] _moveListCategory = new int[2];
    private readonly int[] _moveListScroll = new int[2];
    private bool _trainingRecordWasActive;
    private bool _trainingPlaybackWasActive;
    private readonly int[] _trainingLastDamage = new int[2];
    private readonly int[] _trainingComboDamage = new int[2];
    private readonly int[] _trainingPrevPower = { -1, -1 };
    private readonly int[] _trainingLastSpend = new int[2];
    private readonly int[] _trainingLastGain = new int[2];
    private int _trainingHitWindow;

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
        if (!ResourcePolicy.AllowEntry(this)) return;
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        GetTree().AutoAcceptQuit = false;
        ProcessMode = ProcessModeEnum.Always;
        long perfReady = PerfProbe.Begin();
        if (PerfProbe.Enabled)
            _perfFrames = new BattleFrameProbe(GetViewport().GetViewportRid());
        _roster = RosterDatabase.Load(ArgString("--ui-roster") ?? "res://data/roster.json");
        for (int i = 0; i < 3; i++)
        {
            _p1Team[i] %= Selectable.Count;
            _p2Team[i] %= Selectable.Count;
        }
        _stages = StageCatalog.Load();
        ExternalResources.Discover(ref _roster, ref _stages);
        if (HasArg("--check-packs"))
        {
            ProcessMode = ProcessModeEnum.Disabled;
            GetTree().Quit(ExternalResources.Rejections.Count == 0 && ExternalResources.Packs.Count > 0 ? 0 : 1);
            return;
        }
        OpenImportedCatalog();
        PerfProbe.End("boot-roster-stages", perfReady, $"stages={_stages.Count}");
        // Menu-art composites and local test stages stay loadable but no longer sit in the
        // formal competitive carousel; training rooms get their own list.
        _versusStages = _stages.Where(stage => stage.Category == "competitive").ToArray();
        // Explicit boundary fixture only: exercise training maps with two keyboard-controlled seats.
        if (HasArg("--ui-all-stage-fixtures") && HasArg("--ui-e5=walls"))
            _versusStages = _stages;
        _trainingStages = _stages.Where(stage => stage.Category == "training" || stage.AvailableInTraining).ToArray();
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
        GD.Print($"[Input] pads={string.Join(",", Input.GetConnectedJoypads())} " +
            $"p1={_bindings.Device(0)}#{_bindings.PadIndex(0)} p2={_bindings.Device(1)}#{_bindings.PadIndex(1)}");
        BattleScene.InjectedCatalog = _roster.Catalog;
        if (HasArg("--bindings-selftest"))
        {
            _selfTestFailures = BindingsSelfTest.Run();
            GD.Print($"[BindingsSelfTest] exit failures={_selfTestFailures}");
        }
        if (DisplayServer.GetName() != "headless")
        {
            var size = new Vector2I(_settings.WindowWidth, _settings.WindowHeight);
            if (ArgString("--ui-initial-window") is { } windowSize)
            {
                string[] parts = windowSize.Split('x');
                if (parts.Length == 2 && int.TryParse(parts[0], out int width) && width is >= 640 and <= 3840 &&
                    int.TryParse(parts[1], out int height) && height is >= 360 and <= 2160)
                    size = new Vector2I(width, height);
            }
            DisplayServer.WindowSetSize(size);
        }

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

        long perfTitle = PerfProbe.Begin();
        ShowTitle();
        if (Netplay.FriendRoom.TakeReturn() is bool probe)
        {
            ShowMainMenu();
            GD.Print("[NetMenu] back to shell");
            if (probe) Callable.From(() => GetTree().Quit()).CallDeferred();
        }
        else if (HasArg("--ui-imported-playability-smoke")) _ = RunImportedPlayabilitySmoke();
        else if (HasArg("--ui-imported-practice-smoke")) _ = RunImportedPracticeSmoke();
        else if (HasArg("--ui-imported-smoke")) _ = RunImportedSmoke();
        PerfProbe.End("boot-title", perfTitle);
        ResourceWarmup.WarmCommon();
        ResourceWarmup.WarmFighter(P1Entry.VisualId);
        ResourceWarmup.WarmFighter(P2Entry.VisualId);
        PerfProbe.End("boot-total", perfReady);
    }

    public override void _ExitTree()
    {
        _perfFrames?.Finish();
        _audio?.Shutdown();
        BattleScene.InjectedCatalog = null;
        ExternalResources.Shutdown();
        // Godot Mono headless 退出竞态：引擎先释放 native 对象、GC 再运行
        // GodotObject.Finalize() 时会访问已失效的 gchandle（0xC0000005）。
        // 在场景树销毁阶段主动排空终结器，避免把「战斗权威日志已完整」误判为失败。
        if (DisplayServer.GetName() == "headless")
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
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
    public int CurrentLogicFrame => _importedRound?.Probe().Frame ?? _battle?.CurrentLogicFrame ?? -1;

    /// <summary>Last presented logic frame (debug drivers map renders to it), or -1.</summary>
    public int DebugLogicFrame => _battle is { LastPresentationLogicFrame: >= 0 } battle
        ? battle.LastPresentationLogicFrame
        : CurrentLogicFrame;

    /// <summary>Current shell screen name (debug drivers only).</summary>
    public string ShellScreen => _screen.ToString();

    /// <summary>Currently highlighted stage id (debug drivers only).</summary>
    public string ShellStageId => Stage.StageId;

    /// <summary>Binding screen cursor index (debug drivers only; -1 outside key/pad config).</summary>
    public int DebugBindIndex => _screen switch
    {
        Screen.KeyConfig => _keyIndex,
        Screen.PadConfig => _padIndex,
        _ => -1,
    };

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

    internal static Font Variation(Font baseFont, float weight)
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
        // The editor owns its LineEdits, shortcuts and modal dialogs. Typing a
        // direction or saving a draft must not arm a repeat on the main menu.
        if (_importedRound != null) return;
        if (_screen == Screen.PaletteEditor) return;
        if (@event is InputEventJoypadButton pad)
        {
            if (_screen == Screen.PadConfig && _padListening)
            {
                if (pad.Pressed)
                    BindCapturedPad(pad.ButtonIndex);
                GetViewport().SetInputAsHandled();
                return;
            }
            _menu.ObservePad(pad, MenuScope(), _screen == Screen.Battle && !BattleMenuOpen &&
                (!LessonsOpen || LessonRunning));
            return;
        }
        if (@event is InputEventJoypadMotion motion)
        {
            _menu.ObserveAxis(motion);
            return;
        }
        if(_screen==Screen.CharacterSelect&&_mode is (MatchMode.Duel or MatchMode.Training)&&_importedCatalog!=null&&@event is InputEventKey rosterKey&&rosterKey.Pressed&&!rosterKey.Echo&&rosterKey.Keycode==Key.Tab){ToggleSourceRoster();GetViewport().SetInputAsHandled();return;}
        if (@event is not InputEventKey key)
            return;

        // 重绑监听优先消费所有按键：不得同时移动光标、确认或触发交换。
        if (_screen == Screen.KeyConfig && _keyListening)
        {
            if (key.Pressed && !key.Echo && key.Keycode != Key.None)
            {
                BindCapturedKey(key.Keycode);
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if ((_screen == Screen.Battle && _mode == MatchMode.Training && HandlePracticeShortcut(key)) ||
            (_trainingMoveList && HandleMoveShortcut(key)))
        {
            // A key held across the transition may now double as a shortcut.
            if (!key.Pressed) _menu.ObserveKey(key, MenuScope());
            GetViewport().SetInputAsHandled();
            return;
        }
        _menu.ObserveKey(key, MenuScope());

        if (_screen == Screen.Battle)
        {
            if (key.Pressed && !key.Echo && _mode == MatchMode.Training &&
                !_pauseOpen && !_trainingMenu && !_trainingMoveList && !LessonsOpen)
            {
                switch (key.Keycode)
                {
                    case Key.F6:
                        _trainingInfoVisible = !_trainingInfoVisible;
                        _hud.SetTrainingVisible(_trainingInfoVisible);
                        _audio.Confirm();
                        break;
                    case Key.F7:
                        ToggleTrainingRecording();
                        break;
                    case Key.F8:
                        StartTrainingPlayback(false);
                        break;
                    case Key.F9:
                        ToggleTrainingLoopPlayback();
                        break;
                }
            }
            return;
        }

        if (key.Pressed && !key.Echo && key.Keycode == Key.R && !_keyListening)
        {
            if (_screen == Screen.KeyConfig)
            {
                _bindings.ResetDefaults();
                _bindings.Save();
                _keyStatus = L10n.T("keys.defaults");
                _audio.Confirm();
                Rebuild();
            }
            else if (_screen == Screen.PadConfig && !_padListening)
            {
                _bindings.ResetDefaults();
                _bindings.Save();
                _padStatus = L10n.T("pad.defaults");
                _audio.Confirm();
                Rebuild();
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_importedRound != null) { if(_quitRequested&&--_quitFrames<=0)GetTree().Quit();return; }
        ResourceWarmup.Poll();
        if (PerfProbe.Enabled)
        {
            long nowTicks = System.Diagnostics.Stopwatch.GetTimestamp();
            if (_screen == Screen.Battle && _battle is not null)
                _perfFrames?.Frame(nowTicks, _battle.ManagedPaused, _battle.CurrentBattleState?.Frame ?? -1);
            else
                _perfFrames?.Finish();
            if (_perfBattleFramesLeft > 0)
            {
                if (_perfBattleFrameIndex > 0)
                {
                    double frameMs = (nowTicks - _perfBattleFrameTicks) * 1000.0 /
                        System.Diagnostics.Stopwatch.Frequency;
                    if (frameMs > _perfBattleFrameMax)
                    {
                        _perfBattleFrameMax = frameMs;
                        _perfBattleFrameMaxAt = _perfBattleFrameIndex;
                    }
                    GD.Print($"[PerfProbe] frame={_perfBattleFrameIndex} ms={frameMs:0.000}");
                }
                _perfBattleFrameIndex++;
                _perfBattleFramesLeft--;
                if (_perfBattleFramesLeft == 0)
                    GD.Print($"[PerfProbe] phase=battle-first-frames n={_perfBattleFrameIndex} " +
                        $"maxMs={_perfBattleFrameMax:0.000} maxAt={_perfBattleFrameMaxAt}");
            }
            else if (_screen == Screen.Battle)
            {
                double gapMs = (nowTicks - _perfBattleFrameTicks) * 1000.0 /
                    System.Diagnostics.Stopwatch.Frequency;
                double budgetMs = Engine.MaxFps > 0 ? 1000.0 / Engine.MaxFps : 1000.0 / 60.0;
                double hitchThreshold = Math.Max(25.0, budgetMs * 1.8);
                if (gapMs > hitchThreshold)
                    GD.Print($"[PerfProbe] hitch ms={gapMs:0.000} logic={CurrentLogicFrame} " +
                        $"gc=({GC.CollectionCount(0)},{GC.CollectionCount(1)},{GC.CollectionCount(2)}) " +
                        $"heap={GC.GetTotalMemory(false)} threshold={hitchThreshold:0.0}");
            }
            _perfBattleFrameTicks = nowTicks;
        }
        if (_selfTestFailures >= 0)
        {
            int failures = _selfTestFailures;
            _selfTestFailures = -1;
            GetTree().Quit(failures == 0 ? 0 : 1);
            return;
        }
        if (_polledEpoch != _screenEpoch)
        {
            // 界面切换后的第一帧丢弃排队边沿：最后一次确认键/同时按下的键
            // 不得穿透到新界面（例如选人确认直接确认默认地图）。
            _polledEpoch = _screenEpoch;
            _menu.ResetLatches();
        }
        DispatchMenu(_menu.Poll((float)delta, MenuScope()));

        _devicePoll -= (float)delta;
        if (_devicePoll <= 0)
        {
            _devicePoll = 0.5f;
            _bindings.RefreshDevices();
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

    /// <summary>双席独立光标的界面按席位解析方向，其余界面合并双方方向。</summary>
    private MenuInputScope MenuScope() =>
        _screen is Screen.CharacterSelect or Screen.TeamSelect
            ? MenuInputScope.PerSeat
            : MenuInputScope.Merged;

    private double _fpsSeconds;
    private bool _quitRequested;
    private int _quitFrames;
    private int _selfTestFailures = -1;

    private void DispatchMenu(IReadOnlyList<MenuInput> inputs)
    {
        if (_screen == Screen.Battle)
        {
            foreach (MenuInput input in inputs)
            {
                var before = (_pauseOpen, _trainingMenu, _trainingMoveList, LessonsOpen, LessonRunning, _trainingTools, _review);
                DispatchBattleMenu(input);
                if (before != (_pauseOpen, _trainingMenu, _trainingMoveList, LessonsOpen, LessonRunning, _trainingTools, _review))
                    break; // Escape can deliver both Back and Pause. Never cross two menu levels on one edge.
            }
            return;
        }
        foreach (MenuInput input in inputs)
        {
            Screen before = _screen;
            DispatchShellMenu(input);
            if (_screen != before)
                break; // 界面已切换：同帧剩余输入属于上一界面，直接丢弃
        }
    }

    private bool BattleMenuOpen => _pauseOpen || _trainingMenu || _trainingMoveList;

    private void DispatchShellMenu(MenuInput input)
    {
        bool confirm = input.Command == MenuCommand.Confirm;
        bool back = input.Command is MenuCommand.Back or MenuCommand.Pause;
        switch (_screen)
        {
            case Screen.Title:
                if (confirm)
                {
                    _audio.Confirm();
                    ShowMainMenu();
                }
                else if (back)
                {
                    GetTree().Quit();
                }
                break;
            case Screen.Network:
                HandleNetworkInput(input);
                break;
            case Screen.MainMenu:
                if (input.Command == MenuCommand.Up) MoveMain(-1);
                else if (input.Command == MenuCommand.Down) MoveMain(1);
                else if (input.Command is MenuCommand.Left or MenuCommand.Right)
                {
                    _packPage = 0;
                    _audio.Confirm();
                    Go(Screen.ResourcePacks);
                }
                else if (confirm) ConfirmMain();
                else if (back) Back();
                break;
            case Screen.ResourcePacks:
                if (confirm || back)
                {
                    _audio.Back();
                    Go(Screen.MainMenu);
                }
                else if (input.Command is MenuCommand.Left or MenuCommand.Right or MenuCommand.Up or MenuCommand.Down)
                {
                    _packPage = Wrap(_packPage + (input.Command is MenuCommand.Up or MenuCommand.Left ? -1 : 1), PackPages);
                    _audio.Move();
                    Rebuild();
                }
                break;
            case Screen.PaletteEditor:
                // Keyboard and pointer input are handled by PaletteEditor.
                break;
            case Screen.CharacterSelect:
                {
                    // 练习模式单人操作：P1 确认自己的角色后，方向/确认自动转到假人席位。
                    if(_sourceMatch){SourceSelectInput(input);break;}
                    int seat = _mode == MatchMode.Training && input.Seat == 0 && _p1Ready
                        ? 1 : input.Seat;
                    if (input.Command is MenuCommand.Left or MenuCommand.Right)
                        MoveCharacter(seat, input.Command == MenuCommand.Left ? -1 : 1);
                    else if (input.Command is MenuCommand.PreviousPalette or MenuCommand.NextPalette)
                        CyclePalette(seat, input.Command == MenuCommand.PreviousPalette ? -1 : 1);
                    else if (confirm) ConfirmCharacterInput(seat);
                    else if (back) Back();
                    break;
                }
            case Screen.TeamSelect:
                if (input.Command is MenuCommand.Up or MenuCommand.Down)
                    MoveTeamCursor(input.Seat, input.Command == MenuCommand.Up ? -1 : 1);
                else if (input.Command is MenuCommand.Left or MenuCommand.Right)
                    CycleTeamMember(input.Seat, input.Command == MenuCommand.Left ? -1 : 1);
                else if (input.Command is MenuCommand.PreviousPalette or MenuCommand.NextPalette)
                    CyclePalette(input.Seat, input.Command == MenuCommand.PreviousPalette ? -1 : 1);
                else if (confirm) ConfirmTeamInput(input.Seat);
                else if (back) Back();
                break;
            case Screen.StageSelect:
                if (input.Command == MenuCommand.Left) MoveStage(-1);
                else if (input.Command == MenuCommand.Right) MoveStage(1);
                else if (confirm) Confirm();
                else if (back) Back();
                break;
            case Screen.Settings:
                if (input.Command == MenuCommand.Up) MoveSettings(-1);
                else if (input.Command == MenuCommand.Down) MoveSettings(1);
                else if (input.Command == MenuCommand.Left) AdjustSetting(-1);
                else if (input.Command == MenuCommand.Right) AdjustSetting(1);
                else if (confirm) Confirm();
                else if (back) Back();
                break;
            case Screen.KeyConfig:
                if (input.Command is MenuCommand.Up or MenuCommand.Down or
                    MenuCommand.Left or MenuCommand.Right)
                    MoveKeyBind(input.Command);
                else if (confirm) Confirm();
                else if (back) Back();
                break;
            case Screen.PadConfig:
                if (input.Command is MenuCommand.Up or MenuCommand.Down or
                    MenuCommand.Left or MenuCommand.Right)
                    MovePadBind(input.Command);
                else if (confirm) Confirm();
                else if (back) Back();
                break;
            case Screen.InputTest:
                if (input.Command == MenuCommand.Back && InputTestCanExit(input))
                    ExitInputTest();
                break;
            case Screen.Results:
                if (input.Command == MenuCommand.Up) MoveResult(-1);
                else if (input.Command == MenuCommand.Down) MoveResult(1);
                else if (confirm) Confirm();
                else if (back) Back();
                break;
        }
    }

    private void DispatchBattleMenu(MenuInput input)
    {
        if (_review is not null)
        {
            HandleReviewInput(input);
            return;
        }
        if (LessonsOpen)
        {
            HandleLessonInput(input);
            return;
        }
        bool menuOpen = _pauseOpen || _trainingMenu || _trainingMoveList;
        if (!menuOpen)
        {
            // 只有暂停/返回能离开对局；攻击键在这里不得产生任何菜单效果。
            if (input.Command is MenuCommand.Pause or MenuCommand.Back)
                OpenPause();
            return;
        }
        if (_trainingMoveList)
        {
            if (input.Command is MenuCommand.Back or MenuCommand.Pause)
                CloseMoveList();
            else if (input.Command == MenuCommand.Confirm)
                SwitchMoveListSeat();
            else if (input.Command is MenuCommand.Left or MenuCommand.Right)
                ChangeMoveListCategory(input.Command == MenuCommand.Left ? -1 : 1);
            else if (input.Command is MenuCommand.Up or MenuCommand.Down)
                ScrollMoveList(input.Command == MenuCommand.Up ? -1 : 1);
            return;
        }
        if (_trainingMenu)
        {
            if (_trainingTools) HandleTrainingToolInput(input);
            else HandleTrainingMenuInput(input);
            return;
        }
        if (_pauseOpen)
            HandlePauseInput(input);
    }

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
            case Screen.Network: BuildNetwork(); break;
            case Screen.ResourcePacks: BuildResourcePacks(); break;
            case Screen.PaletteEditor:
                _ui.AddChild(new PaletteEditor(Selectable, _regular, _bold, _extra, () =>
                {
                    _audio.Back();
                    Go(Screen.MainMenu);
                }));
                break;
            case Screen.CharacterSelect: if(_sourceMatch)BuildSourcePicker();else BuildCharacterSelect(); break;
            case Screen.TeamSelect: BuildTeamSelect(); break;
            case Screen.StageSelect: BuildStageSelect(); break;
            case Screen.Versus: if(_sourceMatch)BuildSourceVersus();else BuildVersus(); break;
            case Screen.Results: BuildResults(); break;
            case Screen.Settings: BuildSettings(); break;
            case Screen.KeyConfig: BuildKeyConfig(); break;
            case Screen.PadConfig: BuildPadConfig(); break;
            case Screen.InputTest: BuildInputTest(); break;
        }
        switch (_screen)
        {
            case Screen.CharacterSelect:
                if(_sourceMatch)break;
                ResourceWarmup.WarmFighter(P1Entry.VisualId);
                ResourceWarmup.WarmFighter(P2Entry.VisualId);
                break;
            case Screen.TeamSelect:
                foreach (int index in _p1Team) ResourceWarmup.WarmFighter(Selectable[index].VisualId);
                foreach (int index in _p2Team) ResourceWarmup.WarmFighter(Selectable[index].VisualId);
                break;
            case Screen.StageSelect:
            case Screen.Versus:
                ResourceWarmup.WarmStage(Stage);
                ResourceWarmup.WarmFighter(P1Entry.VisualId);
                ResourceWarmup.WarmFighter(P2Entry.VisualId);
                break;
        }
    }

    private void Go(Screen screen)
    {
        if (screen == Screen.PaletteEditor || _screen == Screen.PaletteEditor)
            _menu.ReleaseAll();
        _screen = screen;
        _screenEpoch++;
        GD.Print($"[MvpScreen] {screen}");
        _pauseOpen = false;
        _hud.ShowPause(false);
        _menu.ResetLatches();
        _ui.Visible = screen != Screen.Battle;
        Rebuild();
    }

    private void ShowTitle()
    {
        _sourceMatch=false; _mode = MatchMode.Duel;
        _p1Index = 0;
        _p2Index = Math.Min(1, Selectable.Count - 1);
        _p1Ready = _p2Ready = false;
        _stageIndex = DefaultStageIndex(_versusStages, "wing-twin-dragon-tower");
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        _backdrop.Standee = LoadTex(P1Entry.FullBodyPath);
        _backdrop.Dimmed = false;
        _audio.PlayBgm(ExternalResources.Bgm("menu", "res://data/audio/bgm/menu.mp3"));
        Go(Screen.Title);
    }

    private void ShowMainMenu()
    {
        FreeBattle();
        _palettePicks.Clear();
        _p1Ready = _p2Ready = false;
        _sourceMatch=false; _mode = MatchMode.Duel;
        _stageIndex = DefaultStageIndex(_versusStages, "wing-twin-dragon-tower");
        _mainIndex = 0;
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        _backdrop.Standee = LoadTex(P1Entry.FullBodyPath);
        _backdrop.Dimmed = false;
        _audio.PlayBgm(ExternalResources.Bgm("menu", "res://data/audio/bgm/menu.mp3"));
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
                _p1Ready = _p2Ready = false; if(_sourceMatch)_importedReady[0]=_importedReady[1]=false;
                Go(_mode == MatchMode.Team ? Screen.TeamSelect : Screen.CharacterSelect);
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

    private static Texture2D? LoadTex(string path) => ExternalResources.Texture(path);

    // ── main menu ─────────────────────────────────────────────────

    private List<MenuItem> MainItems()
    {
        var list=new List<MenuItem>
        {
        new("menu.pvp", true, () => BeginSelection(MatchMode.Duel)),
        new("menu.cpu", true, () => BeginSelection(MatchMode.Cpu)),
        new("menu.team", true, () => BeginTeamSelection()),
        new("menu.practice", true, () => BeginSelection(MatchMode.Training)),
        new("menu.settings", true, () => { _settingsIndex = 0; Go(Screen.Settings); }),
        new("palette.title", !ResourcePolicy.Tournament, () => Go(Screen.PaletteEditor)),
        new("menu.network", !ResourcePolicy.Tournament, OpenNetwork),
        new("menu.quit", true, () => GetTree().Quit()),
        };

        return list;
    }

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
            GD.Print($"[MvpMenu] index={_mainIndex}");
            _audio.Move();
            Rebuild();
        }
    }

    private void BeginSelection(MatchMode mode)
    {
        if(mode is (MatchMode.Duel or MatchMode.Training)&&!ResourcePolicy.DisablePacks&&_importedCatalog!=null){BeginSourceMatch(mode);return;}
        _sourceMatch=false;
        if (mode == MatchMode.Team)
        {
            BeginTeamSelection();
            return;
        }
        _mode = mode;
        _p1Ready = false;
        _p2Ready = false;
        _stageIndex = mode == MatchMode.Training
            ? DefaultStageIndex(_trainingStages, "interactive-training")
            : DefaultStageIndex(_versusStages, "wing-twin-dragon-tower");
        if (mode == MatchMode.Cpu)
        {
            _p2Index = _roster.CpuRivalIndex(_p1Index);
        }
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        _backdrop.Standee = LoadTex(P1Entry.FullBodyPath);
        _backdrop.Dimmed = true;
        // 玩家反馈：选人 BGM 只播一次，不循环。
        _audio.PlayBgm(ExternalResources.Bgm("select", "res://data/audio/bgm/select.mp3"), loop: false);
        Go(Screen.CharacterSelect);
    }

    private void BeginTeamSelection()
    {
        _sourceMatch=false; _mode = MatchMode.Team;
        _stageIndex = DefaultStageIndex(_versusStages, "wing-twin-dragon-tower");
        _p1Ready = _p2Ready = false;
        _p1TeamCursor = _p2TeamCursor = 0;
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        _backdrop.Dimmed = true;
        _audio.PlayBgm(ExternalResources.Bgm("select", "res://data/audio/bgm/select.mp3"), loop: false);
        Go(Screen.TeamSelect);
    }

    // ── character select ──────────────────────────────────────────

    /// <summary>席位光标：只移动发起席位自己的角色，绝不串位。</summary>
    private void MoveCharacter(int seat, int delta)
    {
        if (seat == 0)
        {
            _p1Index = Wrap(_p1Index + delta, Selectable.Count);
            if (_mode == MatchMode.Cpu)
                _p2Index = _roster.CpuRivalIndex(_p1Index);
            _p1Ready = false;
        }
        else
        {
            if (_mode == MatchMode.Cpu)
                return;
            _p2Index = Wrap(_p2Index + delta, Selectable.Count);
            _p2Ready = false;
        }
        GD.Print($"[MvpSelect] seat={seat} p1={_p1Index} p2={_p2Index} ready={_p1Ready}/{_p2Ready}");
        _audio.Move();
        Rebuild();
    }

    /// <summary>确认输入：带席位时只确认该席位；公共确认（Enter / 手柄菜单确认）走原有流程。</summary>
    private void ConfirmCharacterInput(int seat)
    {
        if (seat >= 0)
            ConfirmSeat(seat);
        else
            ConfirmCharacter();
    }

    private void ConfirmCharacter()
    {
        if (_mode == MatchMode.Cpu || _mode == MatchMode.Training)
        {
            if (!_p1Ready)
                ConfirmSeat(0);
            else if (_mode == MatchMode.Training && !_p2Ready)
                ConfirmSeat(1);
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

    // 由 P1/P2 各自的确认输入调用：只确认该席位。
    private void ConfirmSeat(int seat)
    {
        if (seat == 0)
            _p1Ready = true;
        else if (_mode != MatchMode.Cpu)
            _p2Ready = true;
        _audio.Confirm();
        if (_mode == MatchMode.Cpu && _p1Ready)
        {
            _p2Index = _roster.CpuRivalIndex(_p1Index);
            _p2Ready = true;
        }
        GD.Print($"[MvpSelect] confirm seat={seat} p1={_p1Index} p2={_p2Index} " +
            $"ready={_p1Ready}/{_p2Ready}");
        if (_p1Ready && _p2Ready)
        {
            // 全部必需选择完成：直接进入地图选择，不再要求额外按一次确认。
            // Go() 清空菜单边沿，最后一次确认不会穿透到选图界面。
            Go(Screen.StageSelect);
            return;
        }
        Rebuild();
    }

    // ── team select ───────────────────────────────────────────────

    /// <summary>3v3 席位光标：只移动发起席位的队伍行。</summary>
    private void MoveTeamCursor(int seat, int delta)
    {
        if (seat == 0)
            _p1TeamCursor = (_p1TeamCursor + delta + 3) % 3;
        else
            _p2TeamCursor = (_p2TeamCursor + delta + 3) % 3;
        GD.Print($"[MvpTeam] cursor seat={seat} p1={_p1TeamCursor} p2={_p2TeamCursor}");
        _audio.Move();
        Rebuild();
    }

    /// <summary>3v3 队员切换：只修改发起席位的队伍。</summary>
    private void CycleTeamMember(int seat, int delta)
    {
        if (seat == 0)
        {
            _p1Team[_p1TeamCursor] = Wrap(_p1Team[_p1TeamCursor] + delta, Selectable.Count);
            _p1Ready = false;
        }
        else
        {
            _p2Team[_p2TeamCursor] = Wrap(_p2Team[_p2TeamCursor] + delta, Selectable.Count);
            _p2Ready = false;
        }
        GD.Print($"[MvpTeam] member seat={seat} p1={string.Join(",", _p1Team)} p2={string.Join(",", _p2Team)}");
        _audio.Move();
        Rebuild();
    }

    private void ConfirmTeamInput(int seat)
    {
        if (seat >= 0)
        {
            ConfirmTeamSlot(seat);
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
        if (_p1Ready && _p2Ready)
        {
            // 3v3：双方队伍与顺序全部确认后自动进入地图选择。
            Go(Screen.StageSelect);
            return;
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
        _audio.Move();
        _backdrop.Art = LoadTex(Stage.ThumbnailPath);
        Rebuild();
    }

    // ── versus / battle ───────────────────────────────────────────

    private void StartVersus()
    {
        WarmBattleResources();
        // Do not retain optional decor when the primary set fails validation.
        if (Stage.Scene3D is { } set)
            ResourceWarmup.Request(set.Scene, "PackedScene");
        _screen = Screen.Versus;
        _screenEpoch++;
        GD.Print("[MvpScreen] Versus");
        _ui.Visible = true;
        _versusTimer = 1.7;
        _audio.Sfx("res://data/audio/ui/confirm.wav");
        Rebuild();
    }

    private void WarmBattleResources()
    {
        ResourceWarmup.WarmStage(Stage);
        if (_mode == MatchMode.Team)
        {
            foreach (int index in _p1Team) ResourceWarmup.WarmFighter(Selectable[index].VisualId);
            foreach (int index in _p2Team) ResourceWarmup.WarmFighter(Selectable[index].VisualId);
        }
        else
        {
            ResourceWarmup.WarmFighter(P1Entry.VisualId);
            ResourceWarmup.WarmFighter(P2Entry.VisualId);
        }
    }

    private void StartBattle()
    {
        if(_sourceMatch){StartSourceBattle();return;}
        long perfBattle = PerfProbe.Begin();
        long allocated = PerfProbe.Enabled ? GC.GetAllocatedBytesForCurrentThread() : 0;
        long perfStep = PerfProbe.Begin();
        FreeBattle();
        PerfProbe.End("battle-free-previous", perfStep);
        _perfFrames?.Start(perfBattle);
        if (PerfProbe.Enabled) PerfProbe.Mark("battle-entry-before");
        GameSettings current = _settings;
        int rounds = ArgInt("--ui-rounds", current.RoundsToWin);
        int roundSeconds = ArgInt("--ui-round-time", current.RoundTimeSeconds);
        int ai = ArgInt("--ui-ai", current.AiDifficulty);
        int maxRounds = Math.Max(current.MaxRounds, rounds * 2 - 1);
        MatchRules rules = new(roundsToWin: rounds, maxRounds: maxRounds,
            roundTimeSeconds: roundSeconds);
        perfStep = PerfProbe.Begin();
        var packed = GD.Load<PackedScene>("res://scenes/Battle.tscn");
        PerfProbe.End("battle-scene-load", perfStep);
        var scene = packed.Instantiate<BattleScene>();
        _hud.ResetCounters();
        scene.HudFrame = _hud.ObserveCounters;
        scene.HudReset = _hud.ResetCounters;
        scene.Name = "Battle";
        PerfProbe.End("battle-scene-load-instantiate", perfStep);
        perfStep = PerfProbe.Begin();
        AddChild(scene);
        PerfProbe.End("battle-scene-add-child-ready", perfStep);
        BattleScene.InjectedCatalog = _roster.Catalog;
        scene.SetManagedAiDifficulty(ai);
        // Snapshot by seat and member before StartManaged* binds the first
        // round. Training resets and team handoffs reuse this scene's choices.
        scene.SetManagedPalettes(PaletteLineup(0), PaletteLineup(1));
        perfStep = PerfProbe.Begin();
        _hud.TrainingMode = _mode == MatchMode.Training;
        _hud.SetTrainingVisible(_mode == MatchMode.Training && _trainingInfoVisible);
        PerfProbe.End("battle-entry-hud", perfStep);
        perfStep = PerfProbe.Begin();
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
                "stand" => DummyGuard.Always,
                "after" => DummyGuard.AfterFirstHit,
                "crouch" => DummyGuard.Crouch,
                "smart" => DummyGuard.Smart,
                _ => DummyGuard.Never,
            };
            DummyStance stance = Enum.TryParse(ArgString("--training-stance"), ignoreCase: true,
                out DummyStance requested) ? requested : DummyStance.Stand;
            scene.SetTrainingDummy(stance, guard);
            GD.Print($"[MvpTraining] dummy stance={stance} guard={guard}");
            scene.SetTrainingRecovery(0);
            scene.SetDebugBoxes(false);
            AttachTrainingTools(scene);
            _trainingPowerRegen = 0;
            _trainingRowScroll = 0;
            _moveListSeat = 0;
            _moveListCategory[0] = _moveListCategory[1] = 0;
            _moveListScroll[0] = _moveListScroll[1] = 0;
            _trainingRecordWasActive = false;
            _trainingPlaybackWasActive = false;
            _trainingLastDamage[0] = _trainingLastDamage[1] = 0;
            _trainingComboDamage[0] = _trainingComboDamage[1] = 0;
            _trainingPrevPower[0] = _trainingPrevPower[1] = -1;
            _trainingLastSpend[0] = _trainingLastSpend[1] = 0;
            _trainingLastGain[0] = _trainingLastGain[1] = 0;
            _trainingHitWindow = 0;
        }
        else
        {
            scene.StartManagedDuel(P1Entry.FighterId, P2Entry.FighterId, Stage,
                _mode == MatchMode.Cpu, rules);
            _hud.BindFighters(P1Entry, P2Entry);
        }
        PerfProbe.End("battle-managed-start-bind", perfStep);
        scene.EffectSound = (path, gain) => _audio.Sfx(path, gain);
        scene.ChannelEffectSound = (seat, path, gain, channel) => _audio.ChannelSfx(seat, channel, path, gain);
        scene.SetManagedPaused(true);
        _battle = scene;
        // 每次新会话都从头开始开场流程：残留的 _introRound 会让 tick 误以为开场已播完，
        // 从而一直保持 SetManagedPaused(true)（E0-9 二次进入练习自动暂停）。
        _introRound = 0;
        _introTimer = 0;
        _introDone = false;
        _introActive = true;
        _fightPlayed = false;
        _screen = Screen.Battle;
        _screenEpoch++;
        GD.Print("[MvpScreen] Battle");
        GD.Print($"[MvpStage] id={Stage.StageId} name={Stage.DisplayName} " +
            $"category={Stage.Category} bgm={Stage.BgmPath}");
        _ui.Visible = false;
        _backdrop.Visible = false;
        _hud.Visible = true;
        _hud.ShowPause(false);
        _hud.HideBanner();
        _pauseOpen = false;
        _trainingMenu = false;
        _trainingMoveList = false;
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
        // 正式包继续使用统一战斗曲。外置地图可自带音乐，正式舞台仅接受显式曲目槽。
        perfStep = PerfProbe.Begin();
        _audio.PlayBgm(ExternalResources.BattleBgm(Stage));
        PerfProbe.End("battle-bgm-load", perfStep);
        PerfProbe.End("battle-entry-total", perfBattle);
        if (PerfProbe.Enabled)
        {
            PerfProbe.Mark("battle-entry-gc", $"allocatedThread={GC.GetAllocatedBytesForCurrentThread() - allocated}");
            _perfBattleFramesLeft = 90; // first rendered frames after battle setup
            _perfBattleFrameIndex = 0;
            _perfBattleFrameMax = 0;
            _perfBattleFrameMaxAt = 0;
            _perfBattleFrameTicks = System.Diagnostics.Stopwatch.GetTimestamp();
        }
    }

    private BattleFrameProbe? _perfFrames;
    private int _perfBattleFramesLeft;
    private long _perfBattleFrameTicks;
    private int _perfBattleFrameIndex;
    private double _perfBattleFrameMax;
    private int _perfBattleFrameMaxAt;

    private void FreeBattle()
    {
        FreeSourceBattle();
        _perfFrames?.Finish();
        DetachTrainingTools();
        if (_battle is not null)
        {
            _battle.EffectSound = null;
            _battle.ChannelEffectSound = null;
            _battle.StopManagedBattle();
            RemoveChild(_battle);
            _battle.QueueFree();
        }
        _battle = null;
        _introActive = false;
        _introRound = 0;
        _introDone = false;
        _roundEnded = _resultsShown = false;
        _playedEvents.Clear();
        _hudTeamP1 = _hudTeamP2 = "";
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
        _screenEpoch++;
        ShowMainMenu();
    }

    private void ConfirmResult()
    {
        switch (_resultIndex)
        {
            case 0:
                _audio.Confirm();
                FreeBattle();
                Go(Screen.Versus);
                _versusTimer = 1.2;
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

    private static bool HasArg(string name) =>
        OS.GetCmdlineUserArgs().Contains(name, StringComparer.Ordinal) ||
        OS.GetCmdlineArgs().Contains(name, StringComparer.Ordinal);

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
