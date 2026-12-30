using System.Globalization;
using System.Text;
using Godot;
using NewKOF.BattleCore;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;
using NewKOF.BattleCore.Team;
using NewKOF.Game;

namespace NewKOF;

/// <summary>
/// 战斗场景的表现层根节点（阶段 10B 起同时支持 1v1 与 3v3 队伍赛）。
///
/// <para><b>职责边界（不变）</b>：只读权威状态，绝不写回；不参与任何权威判定；
/// 不自己实现时间累积与补帧（交给 <see cref="FixedStepScheduler"/>）；
/// 不自己保存输入历史、不做 SOCD/指令识别（交给 <see cref="InputBuffer"/> 与内核）。</para>
///
/// <para><b>两套比赛层</b>：<see cref="MatchSession"/>（1v1，阶段 09）与
/// <see cref="TeamMatchSession"/>（3v3，阶段 10A）。二者互不干扰，本类只是按模式选择其中一个
/// 作为「当前会话」。场上永远是 1v1 的 <see cref="BattleState"/>。</para>
///
/// <para><b>输入隔离（D111/D123）</b>：模式选择、选人、选队、交锋过渡与终局阶段的界面按键
/// 在 <c>_Input</c> 中直接拦截，绝不传给 <see cref="KeyboardInputMap"/>；每回合/每场交锋
/// 都新建 <see cref="InputBuffer"/>，本类同步重建键盘映射。</para>
/// </summary>
public partial class BattleScene : Node2D
{
    /// <summary>界面阶段（权威阶段仍由会话决定；本枚举只区分「在哪个界面」）。</summary>
    private enum Stage
    {
        ModeSelect,
        DuelSelect,
        TeamSelect,
        DuelBattle,
        TeamBattle,
    }

    private MatchRules _rules = null!;
    private TeamMatchRules _teamRules = null!;
    private FighterCatalog _catalog = null!;
    private FighterCatalogEntry? _duelP1Override;
    private FighterCatalogEntry? _duelP2Override;
    private FightRoster? _duelRoster;
    private FightRoster? _activeRoster;

    private MatchSession _match = null!;
    private TeamMatchSession _team = null!;
    private TeamSelectionModel _teamSelect = null!;

    private KeyboardInputMap _inputMap = null!;
    private IInputSource _tracedSource = null!;
    private readonly InputTrace _trace = new();
    private bool _diagnostics;
    private bool _moveAudit;
    private bool _commandAudit;
    private bool _reversalAudit;
    internal bool CaptureInputOnly { get; private set; }

    private Node2D? _fighter1Node;
    private Node2D? _fighter2Node;
    private FighterVisual? _visual1;
    private FighterVisual? _visual2;
    private AfterimageVisualLayer? _afterimageLayer;
    private Dictionary<string, AnimationSet> _presentationSets = new(StringComparer.Ordinal);

    private readonly FeedbackDirector _feedback = new();
    private readonly ThrowVisual _throwVisual = new();
    private ProjectileVisualLayer _projectileVisuals = null!;
    private EffectVisualLayer _effectVisuals = null!;
    private readonly HitShake _shake = new();
    private readonly PresentationFrameBuffer _frameBuffer = new();
    private CombatFeedbackLayer _fx = null!;
    private bool _fxEnabled = true;
    private (int X, int Y) _shakeOffset;
    private Label? _hudLabel;
    private Label? _resultLabel;
    private DebugBoxDrawer _debugBoxes = null!;

    private Stage _stage = Stage.ModeSelect;
    private int _modeIndex;              // 0 = 1v1, 1 = 3v3
    private int _p1Index;
    private int _p2Index;
    private bool _p1Confirmed;
    private bool _p2Confirmed;

    private bool _paused;
    private bool _showDebugBoxes = true;
    private bool _backlogWarningIssued;

    // MVP-A managed presentation: the game shell starts a match directly instead of
    // walking through the legacy text menu. Legacy tests leave this false and keep the
    // original 1280x720 screen-space origin.
    private bool _managed;
    private bool _inputLocked;
    private InputBuffer? _openingInput;
    private double _openingInputTime;
    private int _openingInputTick;
    private bool _openingInputSuspended;
    public string? PresentedClip(int seat) => seat == 0 ? _visual1?.CurrentClip : _visual2?.CurrentClip;

    public void SuspendOpeningInput(bool suspended)
    {
        if (_openingInput is null) return;
        _openingInputSuspended = suspended;
        if (!_inputMap.TrackingMenuInput)
            _inputMap.ReleaseAll();
        _openingInput = new InputBuffer(11);
        _openingInputTime = 0;
        _openingInputTick = 0;
        _inputMap.RebindBuffer(_openingInput);
    }

    public void BeginOpeningInput()
    {
        _openingInput = new InputBuffer(11);
        _openingInputTime = 0;
        _openingInputTick = 0;
        _openingInputSuspended = false;
        _inputMap.RebindBuffer(_openingInput);
        _inputMap.CaptureHeldDevices();
    }

    public void CompleteOpeningInput()
    {
        if (_openingInput is null) return;
        var session = TeamActive ? _team.CurrentBout : _match.CurrentRound;
        var buffer = TeamActive ? _team.BoutInputBuffer : _match.RoundInputBuffer;
        if (session is not null)
        {
            bool automaticP2 = _managedP2Ai ||
                _trainingMode && _trainingDirector?.Stance != DummyStance.Manual;
            var samples = _openingInput.History.Select(s => new FrameInput(s.Frame, s.Player1,
                automaticP2 ? InputBits.None : s.Player2)).ToArray();
            session.PrimeOpeningInputs(samples, buffer);
            CaptureOpening(samples);
            // AI has not made any combat decision during the intro. Construct its initial
            // transaction at the committed opening frame, with the original seed and scope.
            if (_aiSource is not null && _activeRoster is { } roster)
            {
                int scope = TeamActive ? _team.State.BoutNumber : _match.State.RoundNumber;
                int slot = TeamActive ? _team.State.P1!.ActiveSlot * 3 + _team.State.P2!.ActiveSlot : 0;
                BindAiInput(buffer, () => CurrentBattleState!, roster, scope, slot, TeamActive ? "3v3" : "1v1");
            }
            GD.Print($"[OpeningInput] ticks={samples.Length} nextFrame={session.CurrentState.Frame} p1={_inputMap.HeldMask(0)} p2={_inputMap.HeldMask(1)} timer={session.CurrentState.RoundTimerRemainingFrames}");
        }
        _openingInput = null;
        _inputMap.RebindBuffer(buffer);
    }
    private float _originX = 640f;
    private float _groundY = 560f;
    private Camera2D? _camera;
    private readonly PlayerCameraMotion _cameraMotion = new();
    private bool _cameraMotionAudit;
    private BattleState? _groundTravelBefore, _groundTravelAfter;
    private bool _previewGroundTravel, _highRefreshTravel;
    private StageVisualLayer? _stageVisual;
    private StageRuntime? _stageRuntime;
    private float _managedStartX = 120f;
    private bool _managedP2Ai;
    private int _carryPowerP1;
    private int _carryPowerP2;

    private float _deviceRefreshSeconds;
    private bool _trainingMode;
    private bool _trainingAudit;
    private int _auditFrame = -1;
    private TrainingRules? _trainingRules;
    private TrainingDirector? _trainingDirector;
    private TrainingInputSource? _trainingInput;
    private TrainingStatsTracker? _trainingStats;
    private int _trainingSpot = 1;
    private FixedPoint _trainingP1X = FixedPoint.FromInt(-40);
    private FixedPoint _trainingP2X = FixedPoint.FromInt(40);

    /// <summary>Optional roster supplied by the game shell; null keeps the legacy data/fighters catalog.</summary>
    public static FighterCatalog? InjectedCatalog { get; set; }

    public bool ManagedMode => _managed;
    public bool ManagedPaused => _paused;
    // The training transport is independent of menu/intro locks. Input edges may be
    // collected while stopped, but only an actual committed step consumes them.
    private int _trainingSteps;
    private bool _framePaused;
    internal bool FramePaused
    {
        get => _trainingMode && _framePaused;
        set
        {
            _framePaused = _trainingMode && value;
            if (_framePaused) ClearMotion();
            _trainingSteps = 0;
        }
    }

    internal void RequestTrainingStep()
    {
        if (!_trainingMode || _paused || _openingInput is not null) return;
        if (!FramePaused) FramePaused = true;
        _trainingSteps++;
    }

    internal Action<PresentationFrame, FightRoster>? TrainingFrame;
    internal Action<PresentationFrame>? HudFrame;
    internal Action? HudReset;
    internal Action? TrainingReset;
    internal Action? TrainingPresented;
    internal Func<FrameInput, FrameInput>? LessonInput
    {
        get => _trainingInput?.LessonInput;
        set { if (_trainingInput is not null) _trainingInput.LessonInput = value; }
    }
    internal Action<PresentationFrame, FrameInput>? LessonObserved;
    private bool _stepAudit;
    internal bool DebugBoxesVisible => _showDebugBoxes;
    internal bool GuardThreatBoxesVisible => _debugBoxes.ShowGuardThreats;
    public bool IsTeamBattle => TeamActive;
    public StageRuntime? StageRuntime => _stageRuntime;
    public bool TrainingMode => _trainingMode;
    public Action<string, float>? EffectSound { get; set; }
    public Action<int, string, float, int>? ChannelEffectSound { get; set; }
    public TrainingDirector? TrainingDirector => _trainingDirector;
    internal int TrainingSpot => _trainingSpot;
    public TrainingRules? TrainingRules => _trainingRules;
    public TrainingStatsTracker? TrainingStats => _trainingStats;
    public string? TrainingDummyAiAction => _trainingInput?.DummyAiTarget ?? _trainingInput?.DummyAiAction;
    public FrameInput? CurrentEffectiveInput => _trainingInput?.LastEffective ??
        (TeamActive ? _team.BoutInputBuffer.LastInput : _match.RoundInputBuffer.LastInput);
    public IReadOnlyList<FrameInput> TrainingInputHistory => _trainingInput?.History ??
        Array.Empty<FrameInput>();
    public FightRoster? CurrentDuelRoster => _duelRoster;
    // Rebound for every 1v1 round and 3v3 bout. Never reuse a prior duel's roster in team mode.
    public FightRoster? CurrentActiveRoster => _activeRoster;

    /// <summary>单次渲染最多补的逻辑帧数。</summary>
    private const int MaxStepsPerAdvance = 5;
    private int CatchUpSteps => _managed ? 10 : MaxStepsPerAdvance;

    public override void _Ready()
    {
        long perfReady = PerfProbe.Begin();
        _fighter1Node = GetNodeOrNull<Node2D>("Fighter1");
        _fighter2Node = GetNodeOrNull<Node2D>("Fighter2");
        _hudLabel = GetNodeOrNull<Label>("Hud/HudLabel");
        _resultLabel = GetNodeOrNull<Label>("Result");
        if (_resultLabel is not null)
            _resultLabel.Position = new Vector2(430f, 190f);

        _debugBoxes = new DebugBoxDrawer { Enabled = _showDebugBoxes };
        AddChild(_debugBoxes);

        _afterimageLayer = new AfterimageVisualLayer { Name = "Afterimages" };
        AddChild(_afterimageLayer);
        if (_fighter1Node is not null)
            MoveChild(_afterimageLayer, _fighter1Node.GetIndex());

        _projectileVisuals = new ProjectileVisualLayer { Name = "ProjectileVisuals" };
        AddChild(_projectileVisuals);
        _effectVisuals = new EffectVisualLayer { Name = "EffectVisuals" };
        _effectVisuals.PlaySound = (path, gain) => EffectSound?.Invoke(path, gain);
        _effectVisuals.PlayChannelSound = (seat, path, gain, channel) =>
            ChannelEffectSound?.Invoke(seat, path, gain, channel);
        AddChild(_effectVisuals);
        _fx = new CombatFeedbackLayer { Name = "CombatFx" };
        AddChild(_fx);
        int hudIndex = GetNodeOrNull<Node>("Hud")?.GetIndex() ?? GetChildCount() - 1;
        MoveChild(_fx, Math.Max(0, hudIndex));

        PerfProbe.End("battle-ready-hud-fx", perfReady);
        _diagnostics = HasArg("--inputdiag");
        _moveAudit = HasArg("--move-audit");
        _commandAudit = HasArg("--command-audit");
        _reversalAudit = HasArg("--reversal-audit");
        _trainingAudit = HasArg("--training-audit");
        _cameraMotionAudit = HasArg("--camera-motion-audit");
        CaptureInputOnly = HasArg("--capture-input-only") && ArgValue("--shot") is not null;
        _trace.Enabled = _diagnostics;

        long perfStep = PerfProbe.Begin();
        _catalog = LoadFighterCatalog();
        PerfProbe.End("battle-ready-catalog", perfStep);
        (_duelP1Override, _duelP2Override) = LoadDuelOverrides();
        LoadIsolatedObjectPlans();
        perfStep = PerfProbe.Begin();
        _presentationSets = LoadPresentationSets();
        PerfProbe.End("battle-ready-presentation-sets", perfStep, $"sets={_presentationSets.Count}");
        perfStep = PerfProbe.Begin();
        CreateFighterVisuals();
        var settings = GameSettings.Current;
        if (settings.RunBlurPercent > 0 || settings.HyperJumpBlurPercent > 0)
        {
            if (_visual1 != null) _visual1.Motion = new(settings.RunBlurPercent, settings.HyperJumpBlurPercent);
            if (_visual2 != null) _visual2.Motion = new(settings.RunBlurPercent, settings.HyperJumpBlurPercent);
        }
        LoadCombatVisuals();
        PerfProbe.End("battle-ready-fighter-visuals", perfStep);
        _rules = RulesFromArgs();
        _teamRules = TeamRulesFromArgs();
        _teamSelect = new TeamSelectionModel(_catalog);
        _p1Index = 0;
        _p2Index = _catalog.Entries.Count > 1 ? 1 : 0;

        perfStep = PerfProbe.Begin();
        CreateDuelSession();
        CreateTeamSession();
        PerfProbe.End("battle-ready-sessions", perfStep);
        _stage = Stage.ModeSelect;
        ConfigureAiFromArgs();
        // GameRoot calls StartManaged* immediately after AddChild. Do not bind the
        // legacy selection preview (including the last, possibly hidden, fighter)
        // before the managed match has supplied its actual pair.
        if (InjectedCatalog is null)
            SyncViewFromState();
        PerfProbe.End("battle-ready-total", perfReady);
    }

    /// <summary>从 <c>res://data/fighters/*.json</c> 一次性加载全部角色配置（D115）。</summary>
    private static FighterCatalog LoadFighterCatalog()
    {
        if (InjectedCatalog is not null)
            return InjectedCatalog;

        const string directory = "res://data/fighters";
        DirAccess? dir = DirAccess.Open(directory);
        if (dir is null)
            throw new InvalidOperationException(
                $"[BattleScene] 角色数据目录不存在：{directory}（错误码 {(int)DirAccess.GetOpenError()}）。");

        var documents = new List<FighterDataDocument>();
        foreach (string file in dir.GetFiles())
        {
            if (!file.EndsWith(".json", StringComparison.Ordinal))
                continue;

            string path = $"{directory}/{file}";
            Godot.FileAccess? access = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
            if (access is null)
                throw new InvalidOperationException(
                    $"[BattleScene] 无法读取角色数据：{path}（错误码 {(int)Godot.FileAccess.GetOpenError()}）。");

            documents.Add(new FighterDataDocument(path, access.GetAsText()));
        }

        if (documents.Count == 0)
            throw new InvalidOperationException(
                $"[BattleScene] 角色数据目录没有 JSON 文件：{directory}。");

        return FighterDataLoader.LoadCatalog(documents);
    }

    private void CreateDuelSession(StageDefinition? managedStage = null, TrainingRules? trainingRules = null)
    {
        Func<FightRoster, StageDefinition>? stageFactory = managedStage is null ? null : _ => managedStage;
        if (stageFactory is null && ArgValue("--stage-bounds") is { } boundsText)
        {
            string[] parts = boundsText.Split(',');
            if (parts.Length != 2 ||
                !int.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int minX) ||
                !int.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int maxX))
                throw new ArgumentException("--stage-bounds 需要 minX,maxX（整数世界单位）。");
            stageFactory = roster => new StageDefinition(
                FixedPoint.FromInt(minX), FixedPoint.FromInt(maxX), FixedPoint.Zero,
                roster.FacingGroundSeparation ?? FixedPoint.FromInt(60));
        }
        _match = new MatchSession(
            _rules,
            (p1, p2) => BuildDuelRoster(
                p1 ?? _catalog.Entries[0].FighterId,
                p2 ?? _catalog.Entries[^1].FighterId),
            initialStateFactory: CreateDuelInitialState,
            maxStepsPerAdvance: CatchUpSteps,
            framePresented: ObserveDuelFrame,
            stageFactory: stageFactory,
            trainingRules: trainingRules,
            roundEndOutro: !UsesResearchReplayArgs() ||
                trainingRules is null && _isolatedObjectPlan?.HasWinnerRootPresentation==true,
            sourceObjectsForRoster: _isolatedObjectPlan is null ? null : _isolatedObjectPlan.ForRoster);
        RebindInput(_match.RoundInputBuffer);
    }

    /// <summary>历史研究回放（固定角色 JSON/舞台边界）保持 D89 即时结算，
    /// 不启用 r6 的 KO 终局演出，避免改写 Stage14–33 黄金日志。</summary>
    private static bool UsesResearchReplayArgs() => OS.GetCmdlineUserArgs().Any(arg =>
        arg == "--headless-authority" || arg == "--stage-bounds" ||
        arg.StartsWith("--stage-bounds=", StringComparison.Ordinal) ||
        arg.StartsWith("--p1-fighter-file", StringComparison.Ordinal) ||
        arg.StartsWith("--p2-fighter-file", StringComparison.Ordinal) ||
        // Stage13C–26 冻结回放使用固定帧/截图/--duel 驱动；正式游戏走 MatchSession 的
        // UI 流程，不会带这些开发参数。
        arg.StartsWith("--fixed-fps", StringComparison.Ordinal) ||
        arg.StartsWith("--shot=", StringComparison.Ordinal) ||
        arg.StartsWith("--duel=", StringComparison.Ordinal));

    private void CreateTeamSession(StageDefinition? managedStage = null)
    {
        _team = new TeamMatchSession(
            _teamRules,
            BuildRoster,
            CreateBoutInitialState,
            maxStepsPerAdvance: CatchUpSteps,
            framePresented: _frameBuffer.Enqueue,
            stageFactory: managedStage is null ? null : _ => managedStage,
            roundEndOutro: !UsesResearchReplayArgs());
    }

    private int? PlayerActionBufferOverride => _playback is not null ? _playback.Header.ActionBuffer :
        _managed && !HasArg("--frozen-default-bindings")
        ? GameSettings.Current.ActionBufferFrames : null;

    private bool UsePlayerRecoveryRules => _managed && (!UsesResearchReplayArgs() || HasArg("--player-recovery-rules"));

    private FightRoster BuildRoster(string p1FighterId, string p2FighterId) =>
        BuildBattleRoster(_catalog.Get(p1FighterId).Definition, _catalog.Get(p2FighterId).Definition);

    private readonly Dictionary<string, int?> _airTechFramesByVisualId = new(StringComparer.Ordinal);

    private FightRoster BuildBattleRoster(FighterDefinition p1, FighterDefinition p2)
    {
        // Never infer a rules revision from default key bindings alone. UI smoke
        // tests and ordinary managed matches also use those key bindings.
        if (!_managed && CaptureInputOnly && HasArg("--frozen-default-bindings") &&
            HasArg("--frozen-stage26-inputs") && !HasArg("--netplay") && !HasArg("--player-recovery-rules"))
            return FightRoster.ForFrozenReplay(p1, p2);
        bool recoveryRules = UsePlayerRecoveryRules;
        return new FightRoster(p1, p2, PlayerActionBufferOverride, usePlayerRecoveryRules: recoveryRules,
            p1AirTechAnimationFrames: recoveryRules ? AirTechFrames(p1.FighterId) : null,
            p2AirTechAnimationFrames: recoveryRules ? AirTechFrames(p2.FighterId) : null);
    }

    private int? AirTechFrames(string fighterId)
    {
        // Only active fighters: count their canonical AIR pose ticks, without binding
        // sprite nodes or textures. A debug visual override must not change gameplay.
        string visualId = SetFor(fighterId).VisualId;
        if (!_airTechFramesByVisualId.TryGetValue(visualId, out int? frames))
            _airTechFramesByVisualId[visualId] = frames = MugenSpriteVisual.ReadAutomaticAirTechFrames(visualId);
        return frames;
    }

    private (FighterCatalogEntry? P1, FighterCatalogEntry? P2) LoadDuelOverrides()
    {
        (FighterCatalogEntry Entry, string Json)? p1 = Load("--p1-fighter-file");
        (FighterCatalogEntry Entry, string Json)? p2 = Load("--p2-fighter-file");
        if (p1 is { } first && p2 is { } second && first.Entry.FighterId == second.Entry.FighterId
            && first.Json != second.Json)
            throw new ArgumentException($"[BattleScene] experimental ID {first.Entry.FighterId} has conflicting duel definitions.");
        return (p1?.Entry, p2?.Entry);

        (FighterCatalogEntry Entry, string Json)? Load(string option)
        {
            string prefix = option + "=";
            string[] options = OS.GetCmdlineUserArgs()
                .Where(arg => arg == option || arg.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (options.Length == 0)
                return null;
            if (options.Length != 1 || options[0].Length <= prefix.Length
                || string.IsNullOrWhiteSpace(options[0][prefix.Length..]))
                throw new ArgumentException($"[BattleScene] provide one {option}=<fighter JSON path>.");

            string path = options[0][prefix.Length..];
            using Godot.FileAccess? access = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
            if (access is null)
                throw new InvalidOperationException($"[BattleScene] {option}: {path} could not be read ({Godot.FileAccess.GetOpenError()}).");

            string json = access.GetAsText();
            FighterDataResult data = FighterDataLoader.LoadDocument(json, path);
            if (_catalog.Entries.Any(e => e.FighterId == data.FighterId))
                throw new ArgumentException($"[BattleScene] {option}: experimental ID {data.FighterId} conflicts with the default roster.");
            return (new FighterCatalogEntry(data.FighterId, data.DisplayName, path, data.Definition), json);
        }
    }

    private FighterCatalogEntry DuelEntry(int seat, string fighterId)
    {
        FighterCatalogEntry? alternate = seat == 0 ? _duelP1Override : _duelP2Override;
        return alternate?.FighterId == fighterId ? alternate : _catalog.Get(fighterId);
    }

    private FightRoster BuildDuelRoster(string p1FighterId, string p2FighterId) =>
        BuildBattleRoster(DuelEntry(0, p1FighterId).Definition, DuelEntry(1, p2FighterId).Definition);

    private FighterCatalogEntry DuelSelection(int seat) => seat == 0
        ? _duelP1Override ?? _catalog.Entries[_p1Index]
        : _duelP2Override ?? _catalog.Entries[_p2Index];

    /// <summary>当前激活的会话是否处于队伍赛。</summary>
    private bool TeamActive => _stage == Stage.TeamBattle;

    /// <summary>重新绑定键盘映射与（可选）诊断探针。</summary>
    private void RebindInput(InputBuffer buffer)
    {
        _inputMap = new KeyboardInputMap(buffer);
        _openingInput = null;
        _openingInputSuspended = false;
        _tracedSource = _diagnostics ? new TracingInputSource(buffer, _trace) : buffer;
        _paused = false;
        _aiSource = null;
    }

    /// <summary>1v1 每回合初态（<c>--hp</c> / <c>--duel</c> 只影响命令行调试）。</summary>
    private BattleState CreateDuelInitialState(MatchRules rules)
    {
        int health = CapByDebugHealth(1000);
        FightRoster roster = BuildDuelRoster(_match.State.P1FighterId!, _match.State.P2FighterId!);
        FixedPoint distance = _managed
            ? FixedPoint.FromRaw((long)(_managedStartX * FixedPoint.Scale))
            : DuelDistanceFromArgs(roster.FacingGroundSeparation);
        FixedPoint p1X = _trainingMode ? _trainingP1X : -distance;
        FixedPoint p2X = _trainingMode ? _trainingP2X : distance;
        if (_trainingMode)
            health = 1000;
        FighterState[] fighters =
        {
            FighterState.Create(0, 1000, 0, Facing.Right) with
            {
                Health = health, PositionX = p1X, Power = StartPower(0),
            },
            FighterState.Create(1, 1000, 0, Facing.Left) with
            {
                Health = health, PositionX = p2X, Power = StartPower(1),
            },
        };
        uint seed = DamageScriptState.DefaultSeed;
        if (ArgValue("--damage-seed") is { } seedText &&
            !uint.TryParse(seedText, NumberStyles.None, CultureInfo.InvariantCulture, out seed))
            throw new ArgumentException("--damage-seed 需要无符号 32 位整数。");
        seed = _playback?.Header.DamageSeed ?? seed;
        _duelSeed = seed;
        for (int i = 0; i < fighters.Length; i++)
            if (roster.Fighter(i).DamageRules is not null)
                fighters[i] = fighters[i] with { DamageScript = DamageScriptState.FromSeed(seed, i) };

        if (HasArg("--power-audit"))
            GD.Print($"[PowerStart] round={_match.State.RoundNumber} " +
                $"p1={fighters[0].Power} p2={fighters[1].Power}");
        return new BattleState(0, fighters, BattleState.CreateDefault().StateVersion,
            round: null, projectiles: null, nextProjectileId: 1,
            roundTimerRemainingFrames: _trainingMode ? null :
                rules.EnableTimeout ? rules.RoundTimerFrames : null);
    }

    /// <summary>
    /// 3v3 每场交锋初态：我方队员的满血值与继承体力来自队伍状态；
    /// <c>--hp</c> 只在该值更小时生效（调试快速 KO）。
    /// </summary>
    private BattleState CreateBoutInitialState(
        TeamMatchRules rules, TeamSideState p1, TeamSideState p2)
    {
        int distance = _managed ? (int)MathF.Round(_managedStartX) : InitialDistanceFromArgs();
        FighterState f1 = FighterState.Create(0, p1.ActiveMaxHealth, -distance, Facing.Right) with
        {
            Health = Math.Min(p1.ActiveHealth, CapByDebugHealth(p1.ActiveHealth)),
            Power = StartPower(0),
        };
        FighterState f2 = FighterState.Create(1, p2.ActiveMaxHealth, distance, Facing.Left) with
        {
            Health = Math.Min(p2.ActiveHealth, CapByDebugHealth(p2.ActiveHealth)),
            Power = StartPower(1),
        };

        if (HasArg("--power-audit"))
            GD.Print($"[PowerStart] bout={_team.State.BoutNumber} p1={f1.Power} p2={f2.Power}");
        return new BattleState(0, new[] { f1, f2 }, BattleState.CreateDefault().StateVersion,
            round: null, projectiles: null, nextProjectileId: 1,
            roundTimerRemainingFrames: rules.EnableTimeout ? rules.BoutTimerFrames : null);
    }

    /// <summary>调试用体力上限：未传 <c>--hp</c> 时不改变（返回 <paramref name="health"/> 本身）。</summary>
    private static int CapByDebugHealth(int health)
    {
        int cap = InitialHealthFromArgs();
        return Math.Min(health, cap);
    }

    // Godot's process arguments are immutable. Reading them through the native bridge
    // for each audit flag used to allocate the full argument array many times per step.
    private static string[]? _launchArgs;
    private static bool HasArg(string name) =>
        Array.IndexOf(_launchArgs ??= OS.GetCmdlineUserArgs(), name) >= 0;

    private static string? ArgValue(string name) => OS.GetCmdlineUserArgs()
        .FirstOrDefault(arg => arg.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..];

    private static MatchRules RulesFromArgs()
    {
        int seconds = 99;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--match-time=", StringComparison.Ordinal)
                && int.TryParse(arg["--match-time=".Length..], out int value)
                && value is >= 1 and <= MatchRules.MaxRoundTimeSeconds)
            {
                seconds = value;
            }
        }
        return new MatchRules(roundsToWin: 2, maxRounds: 5, roundTimeSeconds: seconds);
    }

    private static TeamMatchRules TeamRulesFromArgs()
    {
        int seconds = 99;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--match-time=", StringComparison.Ordinal)
                && int.TryParse(arg["--match-time=".Length..], out int value)
                && value is >= 1 and <= TeamMatchRules.MaxRoundTimeSeconds)
            {
                seconds = value;
            }
        }
        return new TeamMatchRules(seconds);
    }

    private void CaptureCarryPower()
    {
        BattleState? state = TeamActive ? _team.CurrentBattleState : _match.CurrentBattleState;
        if (state is null)
            return;
        _carryPowerP1 = state.Fighter(0).Power;
        _carryPowerP2 = state.Fighter(1).Power;
    }

    private int StartPower(int seat) => ArgValue("--power") is not null
        ? InitialPowerFromArgs()
        : seat == 0 ? _carryPowerP1 : _carryPowerP2;

    private static int InitialPowerFromArgs()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--power=", StringComparison.Ordinal)
                && int.TryParse(arg["--power=".Length..], out int power) &&
                power is >= 0 and <= FighterState.MaxPower)
                return power;
        }
        return 0;
    }

    private static int InitialHealthFromArgs()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--hp=", StringComparison.Ordinal)
                && int.TryParse(arg["--hp=".Length..], out int hp) && hp is > 0 and <= 1000)
                return hp;
        }
        return 1000;
    }

    /// <summary>
    /// 仅命令行的调试站位（半距离，默认 120 = 双方 ±120）。下限 30 保证 D73 最小间距 60；
    /// 正常启动不传该参数，位置与阶段 01–08 完全一致。
    /// </summary>
    private static int InitialDistanceFromArgs()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--duel=", StringComparison.Ordinal)
                && int.TryParse(arg["--duel=".Length..], out int d) && d is >= 30 and <= 600)
                return d;
        }
        return 120;
    }

    private static FixedPoint DuelDistanceFromArgs(FixedPoint? facingSeparation)
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--duel=", StringComparison.Ordinal)
                && decimal.TryParse(arg["--duel=".Length..], NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out decimal halfDistance)
                && halfDistance is >= 0 and <= 600 && halfDistance * FixedPoint.Scale % 1 == 0)
            {
                FixedPoint distance = FixedPoint.FromRaw((long)(halfDistance * FixedPoint.Scale));
                if (distance + distance >= (facingSeparation ?? FixedPoint.FromInt(60)))
                    return distance;
            }
        }
        return InitialDistanceFromArgs();
    }

    /// <summary>当前逻辑帧号（只读；调试工具读取权威值）。</summary>
    public int CurrentLogicFrame => TeamActive
        ? _team.CurrentBattleState?.Frame ?? 0
        : _match.CurrentBattleState?.Frame ?? 0;

    /// <summary>最近一次被推进并提交的表现逻辑帧；用于把渲染帧映射到权威帧。</summary>
    public int LastPresentationLogicFrame { get; private set; } = -1;

    /// <summary>当前 1v1 比赛状态（只读；供调试/自动化断言）。</summary>
    public MatchState CurrentMatchState => _match.State;

    /// <summary>当前队伍赛状态（只读；供调试/自动化断言）。</summary>
    public TeamMatchState CurrentTeamState => _team.State;

    /// <summary>当前界面阶段名（只读；测试注入工具读取）。</summary>
    public string CurrentStageName => _stage.ToString();

    public BattleState? CurrentBattleState =>
        TeamActive ? _team.CurrentBattleState : _match.CurrentBattleState;

    public IReadOnlyList<MatchEvent> LastDuelEvents => _match.LastEvents;
    public IReadOnlyList<TeamMatchEvent> LastTeamEvents => _team.LastEvents;

    public long DroppedSteps => TeamActive
        ? _team.CurrentBout?.Scheduler.DroppedStepCount ?? 0
        : _match.CurrentRound?.Scheduler.DroppedStepCount ?? 0;

    public void SetInputLocked(bool locked)
    {
        if (_inputLocked == locked)
            return;
        _inputLocked = locked;
        if (locked && _inputMap is { TrackingMenuInput: false })
            _inputMap.ReleaseAll();
    }

    public void OpenManagedPauseMenu()
    {
        _inputMap.BeginMenuPause();
        SuspendOpeningInput(true);
        SetInputLocked(true);
        SetManagedPaused(true);
    }

    public void CloseManagedPauseMenu(bool resumeOpening)
    {
        if (resumeOpening)
            SuspendOpeningInput(false);
        _inputMap.EndMenuPause();
        SetManagedPaused(resumeOpening);
        if (!resumeOpening)
            SetInputLocked(false);
    }

    private PaletteChoice?[][]? _lineups;

    internal void SetManagedPalettes(IReadOnlyList<PaletteChoice?> p1, IReadOnlyList<PaletteChoice?> p2)
    {
        _lineups = new[] { p1.ToArray(), p2.ToArray() };
    }

    private void BindPalette(int seat, int member, string fighter, FighterVisual? visual)
    {
        if (_lineups is null || visual is null) return;
        var choice = _lineups[seat].ElementAtOrDefault(member);
        if (choice?.FighterId != fighter || choice.Asset.VisualId != SetFor(fighter).VisualId)
            choice = null;
        visual.SetPalette(choice?.CreatePalette());
        // Keep the original mirror tint for untouched bodies, including FX-only slots.
        SetSeatTint(seat, seat == 1 && choice?.HasBodyChanges != true
            ? new Color(0.74f, 0.84f, 1f) : Colors.White);
        if (choice is not null || OS.GetCmdlineUserArgs().Contains("--ui-palette-audit"))
            GD.Print($"[Palette] P{seat+1} member={member} fighter={fighter} slot={choice?.Slot ?? 0}");
    }

    public void SetSeatTint(int seat, Color color)
    {
        Node2D? node = seat == 0 ? _fighter1Node : _fighter2Node;
        if (node is not null)
            node.Modulate = color;
    }

    public void SetManagedAiDifficulty(int value) =>
        _aiDifficulty = (AiDifficulty)Math.Clamp(value, 0, 3);

    public void StartManagedDuel(string p1FighterId, string p2FighterId, StageRuntime stage,
        bool p2Ai, MatchRules rules)
    {
        _managed = true;
        _trainingMode = false;
        _trainingRules = null;
        _trainingDirector = null;
        _trainingInput = null;
        _managedP2Ai = p2Ai;
        _aiP1 = false;
        _aiP2 = p2Ai;
        _rules = rules;
        _managedStartX = stage.StartHalfDistance;
        long perfStart = PerfProbe.Begin();
        SetupManagedPresentation(stage);
        CreateDuelSession(stage.Definition);
        _match.SelectFighters(p1FighterId, p2FighterId);
        _match.StartMatch();
        _stage = Stage.DuelBattle;
        BindDuelRound();
        SyncViewFromState();
        UpdateManagedCamera();
        _stageVisual?.Advance(0, paused: true);
        PerfProbe.End("managed-duel-start", perfStart);
    }

    public void StartManagedTraining(string p1FighterId, string p2FighterId, StageRuntime stage)
    {
        _managed = true;
        _trainingMode = true;
        _stepAudit = OS.GetCmdlineUserArgs().Contains("--training-step-audit");
        _managedP2Ai = false;
        _aiP1 = false;
        _aiP2 = false;
        _rules = new MatchRules(roundsToWin: 1, maxRounds: 1, roundTimeSeconds: 99,
            enableTimeout: false);
        _trainingRules = new TrainingRules { PreventKnockout = true, HealthRecoveryPerFrame = 0 };
        _trainingDirector = new TrainingDirector();
        _trainingStats = new TrainingStatsTracker();
        _trainingSpot = 1;
        // Development evidence entry: the dummy still consumes ordinary InputBits
        // through TrainingInputSource; this only selects its policy.
        if (ArgValue("--training-stance") is { } stanceName &&
            Enum.TryParse(stanceName, ignoreCase: true, out DummyStance stance))
            _trainingDirector.Stance = stance;
        if (ArgValue("--training-guard") is { } guardName &&
            Enum.TryParse(guardName, ignoreCase: true, out DummyGuard guard))
            _trainingDirector.Guard = guard;
        if (ArgValue("--training-spot") is { } spotText && int.TryParse(spotText, out int spot))
            _trainingSpot = Math.Clamp(spot, 0, 4);
        ApplyTrainingSpot(_trainingSpot, stage.Definition);
        _managedStartX = stage.StartHalfDistance;
        SetupManagedPresentation(stage);
        CreateDuelSession(stage.Definition, _trainingRules);
        _match.SelectFighters(p1FighterId, p2FighterId);
        _match.StartMatch();
        _stage = Stage.DuelBattle;
        BindDuelRound();
        ConfigureTrainingInput();
        SyncViewFromState();
        UpdateManagedCamera();
        _stageVisual?.Advance(0, paused: true);
    }

    public void ConfigureTrainingInput()
    {
        if (!_trainingMode || _trainingDirector is null)
            return;
        _trainingInput = new TrainingInputSource(_match.RoundInputBuffer, _trainingDirector,
            () => _match.CurrentBattleState, _duelRoster);
        _tracedSource = _trainingInput;
    }

    public void SetTrainingDummy(DummyStance stance, DummyGuard guard)
    {
        if (_trainingDirector is null)
            return;
        _trainingDirector.Stance = stance;
        _trainingDirector.Guard = guard;
    }

    public void SetTrainingRecovery(int recoveryPerFrame)
    {
        if (_trainingRules is null)
            return;
        _trainingRules.HealthRecoveryPerFrame = Math.Clamp(recoveryPerFrame, 0, 100);
    }

    public void SetTrainingPower(int? p1, int? p2) => _trainingRules?.RequestPower(p1, p2);

    public void SetTrainingInfinitePower(bool enabled)
    {
        if (_trainingRules is null)
            return;
        _trainingRules.InfinitePower = enabled;
    }

    public void SetTrainingPowerRecovery(int perFrame)
    {
        if (_trainingRules is null)
            return;
        _trainingRules.PowerRecoveryPerFrame = Math.Clamp(perFrame, 0, FighterState.MaxPower);
    }

    public void ResetTrainingPositions(int spot)
    {
        if (!_trainingMode || _stageRuntime is null || _trainingDirector is null)
            return;
        _trainingSpot = Math.Clamp(spot, 0, 4);
        ApplyTrainingSpot(_trainingSpot, _stageRuntime.Definition);
        ResetTrainingState();
    }

    public void ResetTrainingState()
    {
        if (!_trainingMode || _trainingDirector is null)
            return;
        FramePaused = false;
        TrainingReset?.Invoke();
        LastPresentationLogicFrame = -1;
        _trainingDirector.Reset();
        _trainingStats?.Reset();
        _trainingRules!.ResetStats();
        // RestartMatch reuses round 1 and its event IDs. A new attempt must
        // be able to emit the same cues again, unlike a paused redraw.
        _feedback.Reset();
        _combatClock?.Reset();
        _match.RestartMatch();
        BindDuelRound();
        ConfigureTrainingInput();
        SyncViewFromState();
    }

    private void ApplyTrainingSpot(int spot, StageDefinition definition)
    {
        double min = definition.MinX.ToDouble();
        double max = definition.MaxX.ToDouble();
        double width = Math.Max(1, max - min);
        double separation = Math.Clamp(width * 0.22, 60, 110);
        separation = Math.Min(separation, width);
        double p1, p2;
        switch (spot)
        {
            case 0:
                p1 = min + 2;
                p2 = p1 + separation;
                break;
            case 2:
                p2 = max - 2;
                p1 = p2 - separation;
                break;
            case 3:
            case 4:
                p1 = spot == 3 ? -17 : -20;
                p2 = spot == 3 ? 17 : 20;
                break;
            default:
                p1 = -separation / 2;
                p2 = separation / 2;
                break;
        }
        if (p2 > max)
        {
            p2 = max;
            p1 = max - separation;
        }
        if (p1 < min)
        {
            p1 = min;
            p2 = min + separation;
        }
        _trainingP1X = FixedPoint.FromRaw((long)Math.Round(p1 * FixedPoint.Scale));
        _trainingP2X = FixedPoint.FromRaw((long)Math.Round(p2 * FixedPoint.Scale));
    }

    public void SetGuardThreatBoxes(bool enabled) => _debugBoxes.ShowGuardThreats = enabled;

    public void SetDebugBoxes(bool enabled)
    {
        _showDebugBoxes = enabled;
        _debugBoxes.Enabled = enabled;
        _debugBoxes.Refresh();
    }

    public void StartManagedTeam(IReadOnlyList<string> p1Ids, IReadOnlyList<string> p2Ids,
        StageRuntime stage, bool p2Ai, TeamMatchRules rules)
    {
        _managed = true;
        _trainingMode = false;
        _trainingRules = null;
        _trainingDirector = null;
        _trainingInput = null;
        _managedP2Ai = p2Ai;
        _aiP1 = false;
        _aiP2 = p2Ai;
        _teamRules = rules;
        _managedStartX = stage.StartHalfDistance;
        SetupManagedPresentation(stage);
        CreateTeamSession(stage.Definition);
        _team.SelectTeams(_catalog.CreateTeam("P1", p1Ids), _catalog.CreateTeam("P2", p2Ids));
        _team.StartMatch();
        _stage = Stage.TeamBattle;
        BindTeamBout();
        SyncViewFromState();
        UpdateManagedCamera();
        _stageVisual?.Advance(0, paused: true);
    }

    public void SetManagedPaused(bool paused)
    {
        if (!_managed)
            return;
        BattleSession? session = TeamActive ? _team.CurrentBout : _match.CurrentRound;
        if (session is null)
            return;
        if (paused == _paused)
            return;
        _paused = paused;
        if (paused)
        {
            session.Scheduler.Pause();
            SetInputLocked(true);
        }
        else
        {
            session.Scheduler.Resume();
            SetInputLocked(false);
        }
        SyncViewFromState();
    }

    public void StartNextManagedRound()
    {
        if (TeamActive)
        {
            if (_team.State.Phase == TeamMatchPhase.BetweenBouts && !_paused)
            {
                CaptureCarryPower();
                _team.StartNextBout();
                BindTeamBout();
                SyncViewFromState();
            }
        }
        else if (_match.State.Phase == MatchPhase.BetweenRounds && !_paused)
        {
            CaptureCarryPower();
            _match.StartNextRound();
            BindDuelRound();
            SyncViewFromState();
        }
    }

    public void RestartManagedMatch()
    {
        if (!_managed)
            return;
        if (IsMatchPlayback) return;
        // Restart discards the unfinished take, including its opening inputs.
        if (_recordHeader is not null)
        {
            _timeline = new(_recordHeader);
            LocalMatchError = false;
        }
        _paused = false;
        _carryPowerP1 = _carryPowerP2 = 0;
        _feedback.Reset();
        _combatClock?.Reset();
        ResetFeedbackLayer();
        if (TeamActive)
        {
            _team.RestartMatch();
            BindTeamBout();
        }
        else if (_trainingMode)
        {
            ResetTrainingState();
        }
        else
        {
            _match.RestartMatch();
            BindDuelRound();
        }
        SyncViewFromState();
    }

    public void StopManagedBattle()
    {
        _visual1?.Motion?.Reset();
        _visual2?.Motion?.Reset();
        ClearCombatVisuals(reset: true);
        _managed = false;
        _trainingMode = false;
        _trainingDirector = null;
        _trainingInput = null;
        _trainingRules = null;
        _trainingStats = null;
        _paused = false;
        _inputLocked = true;
        if (_camera is not null)
            _camera.Enabled = false;
        SetInputLocked(true);
    }

    private void SetupManagedPresentation(StageRuntime stage)
    {
        _stageRuntime = stage;
        _originX = StageRuntime.WorldCenterX;
        _groundY = StageRuntime.WorldGroundY;
        _showDebugBoxes = false;
        _debugBoxes.Enabled = false;
        _debugBoxes.ShowGuardThreats = false;
        foreach (string nodeName in new[] { "Background", "Sky", "Ground", "GroundLine", "Hud", "Result" })
            if (GetNodeOrNull<CanvasItem>(nodeName) is { } legacy)
                legacy.Visible = false;
        _hudLabel = null;
        _resultLabel = null;
        _debugBoxes.OriginX = _originX;
        _debugBoxes.GroundY = _groundY;

        if (_camera is null)
        {
            _camera = new Camera2D
            {
                Name = "ManagedCamera",
                Position = new Vector2(StageRuntime.WorldCenterX, StageRuntime.WorldCenterY),
                Zoom = new Vector2(4f, 4f),
                Enabled = true,
            };
            AddChild(_camera);
        }
        else
        {
            _camera.Position = new Vector2(StageRuntime.WorldCenterX, StageRuntime.WorldCenterY);
            _camera.Zoom = new Vector2(4f, 4f);
            _camera.Enabled = true;
        }
        _cameraMotion.Reset();
        RefreshGroundTravelRate();

        if (_stageVisual is null)
        {
            _stageVisual = new StageVisualLayer { Name = "StageVisual" };
            AddChild(_stageVisual);
            MoveChild(_stageVisual, 0);
        }
        long perfStage = PerfProbe.Begin();
        _stageVisual.Initialize(stage);
        _stageVisual.SetCamera(_camera.Position);
        PerfProbe.End("stage-visual-initialize", perfStage, $"stage={stage.StageId} layers={stage.Layers.Count}");
    }

    private void RefreshGroundTravelRate()
    {
        // A 30/60-capped render already advances by complete fight ticks. Leave
        // its original timing untouched, and only interpolate extra refreshes.
        int cap = Engine.MaxFps;
        _highRefreshTravel = (cap == 0 || cap > 60) &&
            DisplayServer.GetName() != "headless" &&
            DisplayServer.ScreenGetRefreshRate((int)DisplayServer.ScreenOfMainWindow) > 60.5;
    }

    private (double P1, double P2)? SampleManagedGroundTravel()
    {
        if (CurrentBattleState is not { } state || _stageRuntime is not { } stage)
            return null;
        var scheduler = TeamActive ? _team.CurrentBout?.Scheduler : _match.CurrentRound?.Scheduler;
        // Use one presentation sample for both fighters and the follow camera.
        // Paused, diagnostic, and nonconsecutive states use their exact coordinates.
        (double P1, double P2)? travel = null;
        if (_highRefreshTravel && !_paused && !_showDebugBoxes && !GuardThreatBoxesVisible &&
            _groundTravelBefore is { } before && ReferenceEquals(_groundTravelAfter, state) &&
            scheduler is { IsPaused: false })
        {
            double elapsed = scheduler.AccumulatedSeconds / FixedStepScheduler.FixedStepSeconds;
            travel = PlayerCameraMotion.SampleHorizontalTravel(before, state, stage.Definition, elapsed, _highRefreshTravel);
        }

        if (travel.HasValue || _previewGroundTravel)
        {
            double x1 = travel?.P1 ?? state.Fighter(0).PositionX.ToDouble();
            double x2 = travel?.P2 ?? state.Fighter(1).PositionX.ToDouble();
            if (_fighter1Node is { } first)
                first.Position = new Vector2(_originX + (float)x1 + _shakeOffset.X, first.Position.Y);
            if (_fighter2Node is { } second)
                second.Position = new Vector2(_originX + (float)x2 + _shakeOffset.X, second.Position.Y);
        }
        _previewGroundTravel = travel.HasValue;
        return travel;
    }

    private void UpdateManagedCamera(double delta = 0, bool snap = true, (double P1, double P2)? travel = null)
    {
        if (!_managed || _stageRuntime is null || _camera is null || CurrentBattleState is null)
            return;
        BattleState state = CurrentBattleState;
        FighterState p1 = state.Fighter(0);
        FighterState p2 = state.Fighter(1);
        var stage = _stageRuntime;
        var envelope = ManagedVisibleEnvelope(state);
        double minX = stage.Definition.MinX.ToDouble(), maxX = stage.Definition.MaxX.ToDouble();
        double p1X = p1.PositionX.ToDouble(), p2X = p2.PositionX.ToDouble();
        Vector2 viewport = GetViewportRect().Size;
        double aspect = Math.Max(1, viewport.X) / (double)Math.Max(1, viewport.Y);
        // Keep the precision training grid's accepted fixed framing. The authored
        // arenas scroll horizontally at their normal lens and retain uniform scale.
        var frame = _cameraMotion.ResolveFrame(minX, maxX,
            stage.CameraMinX - StageRuntime.WorldCenterX, stage.CameraMaxX - StageRuntime.WorldCenterX,
            travel?.P1 ?? p1X, travel?.P2 ?? p2X, aspect, scroll: stage.StageId != "interactive-training",
            delta: _paused || state.SuperPause.IsActive || state.ScriptedPause.IsActive ? 0 : delta, snap: snap);
        double viewWidth = frame.Width;
        float zoom = (float)(Math.Max(1, viewport.Y) / frame.Height);
        float centerX = StageRuntime.WorldCenterX + (float)frame.CenterX;
        float centerY = StageRuntime.WorldGroundY - (float)PlayerCameraMotion.ArenaAboveGround(frame.Height);
        bool nearBoard = PlayerCameraMotion.IsNearStageEdge(minX, maxX, p1X, p2X);
        // R17-Q: player camera only tracks horizontally, including on impact.
        _cameraMotion.ClearImpact();
        float push = 0;
        var next = new Vector2(centerX, centerY);
        _camera.Zoom = new Vector2(zoom, zoom);
        // Hint background sampling in final framebuffer pixels: canvas-items
        // stretching keeps the logical canvas the same size while the window changes.
        double outputScale = GetViewport().GetFinalTransform().X.Length();
        // Parallax follows the unshaken stage camera; impacts are presentation-only.
        _stageVisual?.SetCamera(next, zoom * outputScale, zoom);
        if (stage.Scene3D is not null)
        {
            _stageVisual?.SetContact(0, travel?.P1 ?? p1X, p1.PositionY.ToDouble());
            _stageVisual?.SetContact(1, travel?.P2 ?? p2X, p2.PositionY.ToDouble());
        }
        _camera.Position = next;
        float halfView = viewport.X / zoom * .5f;
        float bodiesLeft = StageRuntime.WorldCenterX + (float)Math.Min(p1X, p2X) - 16;
        float bodiesRight = StageRuntime.WorldCenterX + (float)Math.Max(p1X, p2X) + 16;
        if (_cameraMotionAudit)
        {
            float left = (envelope.Left - next.X) * zoom + viewport.X / 2;
            float right = (envelope.Right - next.X) * zoom + viewport.X / 2;
            float top = (envelope.Top - next.Y) * zoom + viewport.Y / 2;
            float bottom = (envelope.Bottom - next.Y) * zoom + viewport.Y / 2;
            GD.Print($"[CameraMotionAudit] logic={state.Frame} zoom={zoom} push={push} screen={left},{top},{right},{bottom} height={Math.Max(p1.PositionY.ToDouble(), p2.PositionY.ToDouble())} baseWidth={viewWidth} center={next} boardWeight={(nearBoard ? 1 : 0)} rasterScale={outputScale} p1draw={_fighter1Node?.Position.X - _originX} p2draw={_fighter2Node?.Position.X - _originX} groundBlend={(travel.HasValue ? 1 : 0)}");
        }
        if (HasArg("--camera-audit") && state.Frame % 60 == 0)
        {
            GD.Print($"[CameraAudit] logic={state.Frame} stage={stage.StageId} min={stage.Definition.MinX.ToDouble()} max={stage.Definition.MaxX.ToDouble()} p1={p1.PositionX.ToDouble()} p2={p2.PositionX.ToDouble()} center={next} zoom={_camera.Zoom} viewport={GetViewportRect().Size} window={DisplayServer.WindowGetSize()} visible={next.X-halfView},{next.X+halfView} bodyPixels={(bodiesLeft-next.X+halfView)*_camera.Zoom.X},{(bodiesRight-next.X+halfView)*_camera.Zoom.X} visualPixels={(envelope.Left-next.X+halfView)*_camera.Zoom.X},{(envelope.Right-next.X+halfView)*_camera.Zoom.X}");
            GD.Print($"[CameraSpriteBounds] p1={_visual1?.SpriteSource?.DescribeBounds()} p2={_visual2?.SpriteSource?.DescribeBounds()}");
        }
    }

    private (float Left, float Right, float Top, float Bottom) ManagedVisibleEnvelope(BattleState state)
    {
        float left = StageRuntime.WorldCenterX + (float)Math.Min(state.Fighter(0).PositionX.ToDouble(), state.Fighter(1).PositionX.ToDouble()) - 16;
        float right = StageRuntime.WorldCenterX + (float)Math.Max(state.Fighter(0).PositionX.ToDouble(), state.Fighter(1).PositionX.ToDouble()) + 16;
        float top = StageRuntime.WorldGroundY, bottom = top;
        void Include(MugenSpriteVisual? source, FighterState fighter)
        {
            if (source?.VisibleWorldRect is not Rect2 rect)
            {
                top = MathF.Min(top, StageRuntime.WorldGroundY - (float)fighter.PositionY.ToDouble() - 105);
                return;
            }
            left = MathF.Min(left, rect.Position.X);
            right = MathF.Max(right, rect.End.X);
            top = MathF.Min(top, rect.Position.Y);
            bottom = MathF.Max(bottom, rect.End.Y);
        }
        Include(_visual1?.SpriteSource, state.Fighter(0));
        Include(_visual2?.SpriteSource, state.Fighter(1));
        return (left, right, top, bottom);
    }

    // ── 输入 ────────────────────────────────────────────────────────

    public override void _Input(InputEvent @event)
    {
        if (!CaptureInputOnly)
            HandleInput(@event);
    }

    internal void HandleCaptureInput(InputEventKey @event)
    {
        if (CaptureInputOnly)
            HandleInput(@event);
    }

    private void HandleInput(InputEvent @event)
    {
        if (IsMatchPlayback) return;
        if (_inputLocked)
        {
            if (_inputMap.TrackingMenuInput || _openingInput is not null && !_openingInputSuspended)
                _inputMap.Handle(@event);
            return;
        }
        if (@event is InputEventKey key && _diagnostics)
        {
            Trace("key",
                $"{key.Keycode} {(key.Pressed ? "down" : "up")} echo={key.Echo} " +
                $"held={DescribeHeldKeys()}");
        }

        if (@event is not InputEventKey pressed || pressed.Echo || !pressed.Pressed)
        {
            _inputMap.Handle(@event);
            if (@event is InputEventKey && _diagnostics)
                Trace("sample", DescribeHeldMasks());
            return;
        }

        if (_trainingMode && (pressed.Keycode is Key.F3 or Key.F10 ||
            LessonInput is not null && pressed.Keycode == Key.F4)) return;
        if (pressed.Keycode == Key.F4)
        {
            _fxEnabled = !_fxEnabled;
            _fx.Enabled = _fxEnabled;
            if (!_fxEnabled)
            {
                ClearCombatVisuals(reset: false);
                _fx.Clear();
                _visual1?.ClearFlash();
                _visual2?.ClearFlash();
                _shake.Reset();
                _cameraMotion.ClearImpact();
                _shakeOffset = (0, 0);
            }
            SyncViewFromState();
            return;
        }

        // 全局调试键（所有阶段可用）。
        if (pressed.Keycode == Key.F2)
        {
            _showDebugBoxes = !_showDebugBoxes;
            _debugBoxes.Enabled = _showDebugBoxes;
            _debugBoxes.Refresh();
            return;
        }

        if (_managed)
        {
            if (pressed.Keycode is Key.Escape or Key.F1 or Key.F5)
                return; // The game shell owns pause/restart/return.
            if (_stage is Stage.DuelBattle or Stage.TeamBattle)
            {
                HandleBattleKeyPress(pressed.Keycode);
                if (_diagnostics) Trace("sample", DescribeHeldMasks());
                SyncViewFromState();
            }
            return;
        }

        if (pressed.Keycode == Key.F1)
        {
            TogglePause();
            return;
        }
        if (pressed.Keycode == Key.F3 && _diagnostics)
        {
            GD.Print("[InputTrace]\n" + _trace.Dump());
            SyncViewFromState();
            return;
        }

        if (_stage is Stage.ModeSelect or Stage.DuelSelect or Stage.TeamSelect && HandleAiSelectionKey(pressed.Keycode)) return;
        switch (_stage)
        {
            case Stage.ModeSelect:
                HandleModeKey(pressed.Keycode);
                return;
            case Stage.DuelSelect:
                HandleDuelSelectKey(pressed.Keycode);
                return;
            case Stage.TeamSelect:
                HandleTeamSelectKey(pressed.Keycode);
                return;
            case Stage.DuelBattle:
                HandleDuelBattleKey(pressed.Keycode);
                return;
            case Stage.TeamBattle:
                HandleTeamBattleKey(pressed.Keycode);
                return;
        }
    }

    private void HandleModeKey(Key code)
    {
        switch (code)
        {
            case Key.A or Key.Left:
                _modeIndex = 0;
                break;
            case Key.D or Key.Right:
                _modeIndex = 1;
                break;
            case Key.Key1:
                _modeIndex = 0;
                ConfirmMode();
                return;
            case Key.Key2:
                _modeIndex = 1;
                ConfirmMode();
                return;
            case Key.J or Key.Comma or Key.Enter:
                ConfirmMode();
                return;
            case Key.Escape:
                break;
        }
        SyncViewFromState();
    }

    private void ConfirmMode()
    {
        if (_modeIndex == 1)
        {
            _teamSelect.Reset();
            _stage = Stage.TeamSelect;
        }
        else
        {
            _p1Confirmed = false;
            _p2Confirmed = false;
            _stage = Stage.DuelSelect;
        }
        SyncViewFromState();
    }

    private void HandleDuelSelectKey(Key code)
    {
        switch (code)
        {
            case Key.A:
                _p1Index = Cycle(_p1Index, -1); _p1Confirmed = false; break;
            case Key.D:
                _p1Index = Cycle(_p1Index, +1); _p1Confirmed = false; break;
            case Key.Left:
                _p2Index = Cycle(_p2Index, -1); _p2Confirmed = false; break;
            case Key.Right:
                _p2Index = Cycle(_p2Index, +1); _p2Confirmed = false; break;
            case Key.J:
                _p1Confirmed = true; break;
            case Key.Comma:
                _p2Confirmed = true; break;
            case Key.Enter:
                if (_p1Confirmed && _p2Confirmed)
                    StartDuel();
                break;
            case Key.Escape:
                _stage = Stage.ModeSelect; break;
        }
        SyncViewFromState();
    }

    private void HandleTeamSelectKey(Key code)
    {
        if(code is Key.A or Key.D or Key.Left or Key.Right) {
            if(_aiSeededTeams) _teamSelect.ClearReady();
            _aiSeededTeams=false;
        }
        switch (code)
        {
            case Key.W:
                _teamSelect.MoveCursor(TeamSelectionModel.Player1, -1); break;
            case Key.S:
                _teamSelect.MoveCursor(TeamSelectionModel.Player1, +1); break;
            case Key.A:
                _teamSelect.CycleCharacter(TeamSelectionModel.Player1, -1); break;
            case Key.D:
                _teamSelect.CycleCharacter(TeamSelectionModel.Player1, +1); break;
            case Key.J:
                _teamSelect.ToggleReady(TeamSelectionModel.Player1); break;
            case Key.Up:
                _teamSelect.MoveCursor(TeamSelectionModel.Player2, -1); break;
            case Key.Down:
                _teamSelect.MoveCursor(TeamSelectionModel.Player2, +1); break;
            case Key.Left:
                _teamSelect.CycleCharacter(TeamSelectionModel.Player2, -1); break;
            case Key.Right:
                _teamSelect.CycleCharacter(TeamSelectionModel.Player2, +1); break;
            case Key.Comma:
                _teamSelect.ToggleReady(TeamSelectionModel.Player2); break;
            case Key.Enter:
                if (_teamSelect.BothReady)
                    StartTeamMatch();
                break;
            case Key.Escape:
                _stage = Stage.ModeSelect; break;
        }
        SyncViewFromState();
    }

    private void HandleDuelBattleKey(Key code)
    {
        switch (code)
        {
            case Key.F5:
                _carryPowerP1 = _carryPowerP2 = 0;
                _match.RestartMatch();
                _feedback.Reset();
                _combatClock?.Reset();
                BindDuelRound();
                return;
            case Key.Escape:
                _carryPowerP1 = _carryPowerP2 = 0;
                _match.ReturnToSelection();
                _feedback.Reset();
                _combatClock?.Reset();
                ResetFeedbackLayer();
                _p1Confirmed = false;
                _p2Confirmed = false;
                RebindInput(_match.RoundInputBuffer);
                _stage = Stage.DuelSelect;
                SyncViewFromState();
                return;
        }

        MatchPhase phase = _match.State.Phase;
        if (phase == MatchPhase.BetweenRounds)
        {
            if (code == Key.Space)
            {
                CaptureCarryPower();
                _match.StartNextRound();
                BindDuelRound();
            }
            else
            {
                SyncViewFromState();
            }
            return;
        }

        if (phase == MatchPhase.MatchFinished)
        {
            SyncViewFromState();
            return;
        }

        HandleBattleKeyPress(code);
        if (_diagnostics) Trace("sample", DescribeHeldMasks());
        SyncViewFromState();
    }

    private void HandleTeamBattleKey(Key code)
    {
        switch (code)
        {
            case Key.F5:
                _carryPowerP1 = _carryPowerP2 = 0;
                _team.RestartMatch();
                _feedback.Reset();
                _combatClock?.Reset();
                BindTeamBout();
                return;
            case Key.Escape:
                _carryPowerP1 = _carryPowerP2 = 0;
                _team.ReturnToSelection();
                _feedback.Reset();
                _combatClock?.Reset();
                ResetFeedbackLayer();
                _teamSelect.ClearReady();
                RebindInput(_team.BoutInputBuffer);
                _stage = Stage.TeamSelect;
                SyncViewFromState();
                return;
        }

        TeamMatchPhase phase = _team.State.Phase;
        if (phase == TeamMatchPhase.BetweenBouts)
        {
            if (code == Key.Space)
            {
                CaptureCarryPower();
                _team.StartNextBout();
                BindTeamBout();
            }
            else
            {
                SyncViewFromState();
            }
            return;
        }

        if (phase == TeamMatchPhase.MatchFinished)
        {
            SyncViewFromState();
            return;
        }

        HandleBattleKeyPress(code);
        if (_diagnostics) Trace("sample", DescribeHeldMasks());
        SyncViewFromState();
    }

    /// <summary>把「已按下的键」重新包装成按键事件交给键盘映射（战斗阶段统一路径）。</summary>
    private void HandleBattleKeyPress(Key code)
    {
        using var key = new InputEventKey
        {
            Keycode = code,
            PhysicalKeycode = code,
            Pressed = true,
        };
        _inputMap.Handle(key);
    }

    private void Trace(string category, string detail)
    {
        _trace.Record(category, detail);
        GD.Print($"[InputTrace] {category}: {detail}");
    }

    private string DescribeHeldKeys() =>
        string.Join(",", _inputMap.HeldKeys.Select(k => k.ToString()));

    private string DescribeHeldMasks() =>
        $"P1={InputTrace.DescribeBits(_inputMap.HeldMask(0))} " +
        $"P2={InputTrace.DescribeBits(_inputMap.HeldMask(1))}";

    private int Cycle(int index, int delta) =>
        (index + delta + _catalog.Entries.Count) % _catalog.Entries.Count;

    private void TogglePause()
    {
        BattleSession? session = TeamActive ? _team.CurrentBout : _match.CurrentRound;
        bool live = TeamActive ? _team.State.IsBoutLive : _match.State.IsRoundLive;
        if (session is null || !live)
            return;

        _paused = !_paused;
        if (_paused) session.Scheduler.Pause();
        else session.Scheduler.Resume();
        SyncViewFromState();
    }

    private void StartDuel()
    {
        _match.SelectFighters(
            DuelSelection(0).FighterId,
            DuelSelection(1).FighterId);
        _match.StartMatch();
        _stage = Stage.DuelBattle;
        BindDuelRound();
    }

    private void StartTeamMatch()
    {
        _team.SelectTeams(
            _aiSeededTeams && _aiP1 ? NewKOF.BattleCore.AI.AiTeamBuilder.Create("P1",_catalog.Entries.Select(e=>e.FighterId),_aiSeed) : _teamSelect.BuildTeam(TeamSelectionModel.Player1, "P1"),
            _aiSeededTeams && _aiP2 ? NewKOF.BattleCore.AI.AiTeamBuilder.Create("P2",_catalog.Entries.Select(e=>e.FighterId),_aiSeed ^ 0xA511E9B3u) : _teamSelect.BuildTeam(TeamSelectionModel.Player2, "P2"));
        _team.StartMatch();
        _stage = Stage.TeamBattle;
        BindTeamBout();
    }

    private void BindDuelRound()
    {
        RebindInput(_match.RoundInputBuffer);
        _backlogWarningIssued = false;
        if (_match.CurrentRound is BattleSession round
            && _match.State.P1FighterId is string p1 && _match.State.P2FighterId is string p2)
        {
            FightRoster roster = BuildDuelRoster(p1, p2);
            _duelRoster = roster;
            _activeRoster = roster;
            BindAiInput(_match.RoundInputBuffer,()=>_match.CurrentBattleState!,roster,_match.State.RoundNumber,0,"1v1");
            _debugBoxes.Bind(round, roster);
            long perfVisuals = PerfProbe.Begin();
            _visual1?.SetAnimationSet(SetFor(p1));
            _visual2?.SetAnimationSet(SetFor(p2));
            BindPalette(0, 0, p1, _visual1);
            BindPalette(1, 0, p2, _visual2);
            if(_isolatedObjectPlan?.HasWinnerRootPresentation==true) {
                var authored=_isolatedObjectPlan.ForRoster(roster);
                foreach(var root in authored.WinnerRootBranches(0))
                    (_visual1??throw new InvalidOperationException("Missing P1 winner root visual.")).ValidateWinnerRoot(root);
                foreach(var root in authored.WinnerRootBranches(1))
                    (_visual2??throw new InvalidOperationException("Missing P2 winner root visual.")).ValidateWinnerRoot(root);
            }
            if (_managed) { _visual1?.PreloadBoundTextures(); _visual2?.PreloadBoundTextures(); }
            PerfProbe.End("duel-bind-visual-preload", perfVisuals, $"p1={p1} p2={p2}");
            _visual1?.Reset();
            _visual2?.Reset();
            ResetFeedbackLayer();
        }
        SyncViewFromState();
    }

    private void BindTeamBout()
    {
        RebindInput(_team.BoutInputBuffer);
        _backlogWarningIssued = false;
        TeamSideState? p1 = _team.State.P1;
        TeamSideState? p2 = _team.State.P2;
        if (_team.CurrentBout is BattleSession bout && p1 is not null && p2 is not null)
        {
            FightRoster roster = BuildRoster(p1.ActiveFighterId, p2.ActiveFighterId);
            _activeRoster = roster;
            BindAiInput(_team.BoutInputBuffer,()=>_team.CurrentBattleState!,roster,
                _team.State.BoutNumber,p1.ActiveSlot*3+p2.ActiveSlot,"3v3");
            _debugBoxes.Bind(bout, roster);
            long perfVisuals = PerfProbe.Begin();
            _visual1?.SetAnimationSet(SetFor(p1.ActiveFighterId));
            _visual2?.SetAnimationSet(SetFor(p2.ActiveFighterId));
            BindPalette(0, p1.ActiveSlot, p1.ActiveFighterId, _visual1);
            BindPalette(1, p2.ActiveSlot, p2.ActiveFighterId, _visual2);
            if (_managed) { _visual1?.PreloadBoundTextures(); _visual2?.PreloadBoundTextures(); }
            PerfProbe.End("team-bind-visual-preload", perfVisuals,
                $"p1={p1.ActiveFighterId} p2={p2.ActiveFighterId}");
            _visual1?.Reset();
            _visual2?.Reset();
            ResetFeedbackLayer();
        }
        SyncViewFromState();
    }

    /// <summary>窗口失焦时清空按住状态，避免松开事件丢失导致「永远按住」。</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && !CaptureInputOnly)
        {
            _inputMap?.ReleaseAll();
            if (_openingInput is not null) SuspendOpeningInput(_openingInputSuspended);
        }
    }

    public override void _Process(double delta)
    {
        if (IsMatchPlayback && LocalMatchError) return;
        if (CheckingMatch)
        {
            CheckReplayBatch();
            return;
        }
        if (_openingInput is not null && !_openingInputSuspended)
        {
            _openingInputTime += delta;
            while (_openingInputTime >= 1d / 60)
            {
                _openingInputTime -= 1d / 60;
                var sample = _openingInput.Prepare(_openingInputTick++);
                _openingInput.Commit(sample);
            }
        }
        if (_managed)
        {
            _deviceRefreshSeconds += (float)delta;
            if (_deviceRefreshSeconds >= 0.5f)
            {
                _deviceRefreshSeconds = 0f;
                _inputMap.RefreshDevices();
                RefreshGroundTravelRate();
            }
        }
        AdvanceAiBoutIfRequested();
        long perfAdvance = PerfProbe.Begin();
        int steps;
        if (IsMatchPlayback) steps = AdvancePlayback(ref delta);
        else if (FramePaused)
        {
            steps = 0;
            if (!_paused && _trainingSteps > 0)
            {
                _trainingSteps--;
                _match.StepExact(1, _tracedSource);
                steps = 1;
            }
            // Neither the scheduler nor camera/stage clocks accrue wall time while stopped.
            delta = steps * FixedStepScheduler.FixedStepSeconds;
        }
        else
        {
            steps = TeamActive
                ? _team.Advance(delta, _tracedSource)
                : _match.Advance(delta, _tracedSource);
        }
        if (_afterimageLayer != null)
            _afterimageLayer.StepSeconds = IsMatchPlayback ? delta : _paused ? 0 : FramePaused ? delta : null;
        PerfProbe.EndIfSlow("scene-advance", perfAdvance, 6.0, $"steps={steps}");

        // 逐逻辑帧消费（D127/D128）：先按时间顺序推进两个动画时钟并生成命中特效，
        // 再渲染最终权威状态。一次 Advance 提交几帧就消费几帧，绝不只看最后一帧。
        long perfDrain = PerfProbe.Begin();
        DrainPresentationFrames();
        PerfProbe.EndIfSlow("scene-drain-presentation", perfDrain, 6.0);

        bool terminal = _stage == Stage.DuelBattle && !_match.State.IsRoundLive ||
                        _stage == Stage.TeamBattle && !_team.State.IsBoutLive;
        bool flashChanged = false;
        if (terminal && !_paused)
        {
            if (steps == 0)
            {
                _fx.AdvanceTerminal(delta);
                if (_managed) _cameraMotion.ClearImpact();
                if (_shakeOffset != (0, 0))
                {
                    _shake.Reset();
                    _shakeOffset = (0, 0);
                    flashChanged = true;
                }
            }
            flashChanged |= (_visual1?.AdvanceTerminalFlash(CurrentLogicFrame, delta) ?? false) |
                           (_visual2?.AdvanceTerminalFlash(CurrentLogicFrame, delta) ?? false);
        }
        if (steps > 0 || flashChanged)
        {
            if (_diagnostics)
                Trace("state", DescribeFrameState());
            long perfSync = PerfProbe.Begin();
            SyncViewFromState();
            PerfProbe.EndIfSlow("scene-sync-view", perfSync, 6.0, $"steps={steps}");
        }

        long dropped = TeamActive
            ? _team.CurrentBout?.Scheduler.DroppedStepCount ?? 0
            : _match.CurrentRound?.Scheduler.DroppedStepCount ?? 0;
        if (dropped > 0 && !_backlogWarningIssued)
        {
            _backlogWarningIssued = true;
            GD.PushWarning(
                $"[BattleScene] 帧积压超过上限 {CatchUpSteps}，已丢弃 {dropped} 个逻辑帧。" +
                "请检查渲染性能。");
        }

        if (_managed)
        {
            bool maxPaused = MaxActivationScreenFrozen(CurrentBattleState);
            bool frozen = (FramePaused || IsMatchPlayback && _paused) && steps == 0;
            if (!maxPaused && !frozen)
                UpdateManagedCamera(delta, snap: false, travel: SampleManagedGroundTravel());
            _stageVisual?.HoldFrame(frozen || _paused && _inputMap.TrackingMenuInput);
            _stageVisual?.Advance(delta, _paused && !IsMatchPlayback || maxPaused || frozen);
            if (_trainingMode && !_paused) TrainingPresented?.Invoke();
        }

        if (_trainingAudit && _trainingMode && CurrentBattleState is { } auditState &&
            auditState.Frame != _auditFrame && auditState.Frame % 30 == 0)
        {
            _auditFrame = auditState.Frame;
            FrameInput effective = CurrentEffectiveInput ?? FrameInput.Empty(auditState.Frame);
            FighterState dummy = auditState.Fighter(1);
            FighterState player = auditState.Fighter(0);
            GD.Print($"[TrainingAudit] f={auditState.Frame} stance={_trainingDirector?.Stance} " +
                $"guard={_trainingDirector?.Guard} p1power={player.Power} p2power={dummy.Power} " +
                $"p1health={player.Health} p2health={dummy.Health} " +
                $"infinite={_trainingRules?.InfinitePower} p1facing={player.Facing} " +
                $"p1pos={player.PositionXUnits} p1bits={effective.Player1} p2facing={dummy.Facing} " +
                $"p2pos={dummy.PositionXUnits} p2bits={effective.Player2} " +
                $"outcome0={_trainingStats?.LastOutcome[0]} hitAdv0={_trainingStats?.HitAdvantage[0]?.ToString() ?? "-"} " +
                $"blockAdv0={_trainingStats?.BlockAdvantage[0]?.ToString() ?? "-"} " +
                $"outcome1={_trainingStats?.LastOutcome[1]}");
        }
    }

    private string DescribeFrameState()
    {
        BattleState? state = TeamActive ? _team.CurrentBattleState : _match.CurrentBattleState;
        if (state is null)
            return "-";
        FighterState p1 = state.Fighter(0);
        FighterState p2 = state.Fighter(1);
        return $"f{state.Frame} P1={p1.LogicState}/{p1.MoveId ?? "-"}/{p1.Health} " +
            $"P2={p2.LogicState}/{p2.MoveId ?? "-"}/{p2.Health}";
    }

    // ── 只读渲染 ────────────────────────────────────────────────────

    private void SyncViewFromState()
    {
        switch (_stage)
        {
            case Stage.ModeSelect:
                RenderSelection(null, null);
                break;
            case Stage.DuelSelect:
                RenderSelection(
                    FighterState.Create(0, 1000, -120, Facing.Right),
                    FighterState.Create(1, 1000, 120, Facing.Left));
                break;
            case Stage.TeamSelect:
                RenderSelection(
                    FighterState.Create(0, 1000, -140, Facing.Right),
                    FighterState.Create(1, 1000, 140, Facing.Left));
                break;
            case Stage.DuelBattle:
                RenderBattle(_match.CurrentBattleState);
                break;
            case Stage.TeamBattle:
                RenderBattle(_team.CurrentBattleState);
                break;
        }
        SpriteAuditCost.Flush();
    }

    private void RenderSelection(FighterState? p1, FighterState? p2)
    {
        ClearMotion();
        BindSelectionVisuals();
        if (p1.HasValue && p2.HasValue)
            PlaceFighters(p1.Value, p2.Value);

        if (_hudLabel is not null)
            _hudLabel.Text = BuildHud();
        if (_resultLabel is not null)
        {
            _resultLabel.Text = BannerText();
            _resultLabel.Visible = !string.IsNullOrEmpty(_resultLabel.Text);
        }

        _debugBoxes.Refresh();
    }

    private void RenderBattle(BattleState? state)
    {
        FighterState p1 = state?.Fighter(0) ?? FighterState.Create(0, 1000, -120, Facing.Right);
        FighterState p2 = state?.Fighter(1) ?? FighterState.Create(1, 1000, 120, Facing.Left);
        var isolated=state is not null && !TeamActive && _duelRoster is not null
            ? _isolatedObjectPlan?.ForRoster(_duelRoster) : null;
        if (_combatClock is { Pending: > 0, Pose: { } pose })
            PlaceFighters(pose.Fighter(0), pose.Fighter(1), pose.Frame, MaxActivationScreenFrozen(pose), isolated?.WinnerRootPose(pose));
        else
            PlaceFighters(p1, p2, state?.Frame ?? 0, MaxActivationScreenFrozen(state), isolated?.WinnerRootPose(state!));
        DrawCombatVisuals();
        if (_visual1?.Motion != null || _visual2?.Motion != null)
        {
            int frame = _combatClock is { Pending: > 0, Pose: { } shown } ? shown.Frame : state?.Frame ?? -1;
            bool blocked = !_fxEnabled || _paused || FramePaused || state == null || state.Round.IsFinished ||
                state.RoundOutro.IsActive || isolated?.WinnerRootPose(state) != null;
            _visual1?.DrawMotion(frame, blocked || _combatClock?.Sample(0) != null);
            _visual2?.DrawMotion(frame, blocked || _combatClock?.Sample(1) != null);
        }
        _fx.Present(state?.Frame ?? 0, new Vector2(_shakeOffset.X, _shakeOffset.Y));
        if (state is not null && !state.Round.IsFinished)
        {
            if (_sourceObjectVisuals is not null && isolated is not null)
                _sourceObjectVisuals.Apply(isolated, state, _visual1, _visual2,
                    new Vector2(_originX+_shakeOffset.X,_groundY+_shakeOffset.Y),_objectAudit);
            _projectileVisuals.Apply(state, _visual1, _visual2, new Vector2(_originX, _groundY) +
                new Vector2(_shakeOffset.X, _shakeOffset.Y));
            _effectVisuals.Apply(state, _visual1, _visual2, new Vector2(_originX, _groundY) +
                new Vector2(_shakeOffset.X, _shakeOffset.Y), _activeRoster, playerPresentation: _managed);
        }
        else
        {
            _sourceObjectVisuals?.Clear();
            _projectileVisuals.Clear();
            _effectVisuals.Clear();
        }

        if (_hudLabel is not null)
            _hudLabel.Text = BuildHud();
        if (_resultLabel is not null)
        {
            _resultLabel.Text = BannerText();
            _resultLabel.Visible = !string.IsNullOrEmpty(_resultLabel.Text);
        }

        _debugBoxes.Refresh();
    }

    private bool MaxActivationScreenFrozen(BattleState? state) =>
        state is not null && _activeRoster is { } roster && BattleSimulation.IsMaxActivationScreenFrozen(roster, state);

    private bool HoldsMaxActivationPose(FighterState state, int seat) => _activeRoster is { } roster &&
        BattleSimulation.IsMaxActivationFreezeTick(roster.Fighter(seat), state.MoveId, state.MoveElapsedFrames);

    private void PlaceFighters(FighterState p1, FighterState p2, int logicFrame = 0, bool maxPaused = false,
        SourceWinnerRootPose? winnerRoot = null)
    {
        float originX = _originX;
        float groundY = _groundY;

        // 抖动只是节点偏移（表现），渲染同一权威坐标时会被重新覆盖。
        var shake = new Vector2(_shakeOffset.X, _shakeOffset.Y);
        if (_fighter1Node is not null)
            _fighter1Node.Position = new Vector2(
                originX + (float)p1.PositionX.ToDouble(),
                groundY - (float)p1.PositionY.ToDouble()) + shake;
        if (_fighter2Node is not null)
            _fighter2Node.Position = new Vector2(
                originX + (float)p2.PositionX.ToDouble(),
                groundY - (float)p2.PositionY.ToDouble()) + shake;

        // 只读投影：状态 → 动画 → 姿态（不写回任何战斗状态）。
        if(winnerRoot is {Seat:0} first)_visual1!.ApplyWinnerRoot(p1,first,logicFrame);
        else _visual1?.Apply(p1, logicFrame, maxPaused, maxPaused && HoldsMaxActivationPose(p1, 0),
            _activeRoster?.Fighter(0).Movement.NoAirGuard == true);
        if(winnerRoot is {Seat:1} second)_visual2!.ApplyWinnerRoot(p2,second,logicFrame);
        else _visual2?.Apply(p2, logicFrame, maxPaused, maxPaused && HoldsMaxActivationPose(p2, 1),
            _activeRoster?.Fighter(1).Movement.NoAirGuard == true);
    }
}

// ── 只读文本（HUD / 横幅）──────────────────────────────────────────

public partial class BattleScene
{
    private string BuildHud() => _stage switch
    {
        Stage.ModeSelect => BuildModeHud(),
        Stage.DuelSelect => BuildDuelSelectHud(),
        Stage.TeamSelect => BuildTeamSelectHud(),
        Stage.DuelBattle => BuildDuelHud(),
        _ => BuildTeamHud(),
    };

    private string BuildModeHud()
    {
        string one = _modeIndex == 0 ? "< 1v1 MATCH >" : "  1v1 MATCH  ";
        string three = _modeIndex == 1 ? "< 3v3 TEAM >" : "  3v3 TEAM  ";
        return $"=== NEWKOF ===\n" +
            $"Mode:  {one}    {three}\n" +
            $"A / D or LEFT / RIGHT : switch mode\n" +
            $"J / ENTER : confirm     1 / 2 : quick select\n" +
            $"Catalog: {string.Join(", ", _catalog.Entries.Select(e => e.FighterId))}\n" +
            AiHud()+"F6 P1 Human/AI | F7 P2 Human/AI | F8 difficulty | F9 tactic | F10 seeded teams\n"+
            $"F1 pause  F2 hitboxes  F5 restart  ESC back\n" +
            (_diagnostics ? "Diagnostics: ON (F3 dumps input trace)\n" : string.Empty);
    }

    private string BuildDuelSelectHud()
    {
        string p1Name = DuelSelection(0).DisplayName;
        string p2Name = DuelSelection(1).DisplayName;
        string p1Tag = _p1Confirmed ? "[CONFIRMED]" : "[choose]";
        string p2Tag = _p2Confirmed ? "[CONFIRMED]" : "[choose]";

        return $"=== CHARACTER SELECT (1v1) ===\n" + AiHud()+
            $"P1: < {p1Name} >  {p1Tag}\n" +
            $"P2: < {p2Name} >  {p2Tag}\n" +
            $"Rules: first to {_rules.RoundsToWin} wins / max {_rules.MaxRounds} rounds / " +
            $"{_rules.RoundTimeSeconds}s per round\n" +
            $"A / D : P1 switch      LEFT / RIGHT : P2 switch\n" +
            $"J : P1 confirm         , : P2 confirm\n" +
            $"ENTER : start match (both confirmed)      ESC : back\n" +
            $"Catalog: {string.Join(", ", _catalog.Entries.Select(e => e.FighterId))}\n";
    }

    private string BuildTeamSelectHud()
    {
        string p1Tag = _teamSelect.P1Ready ? "[READY]" : "[choose]";
        string p2Tag = _teamSelect.P2Ready ? "[READY]" : "[choose]";

        return $"=== 3v3 TEAM SELECT ===\n" + AiHud()+
            $"P1: {AiTeamPreview(TeamSelectionModel.Player1)}  {p1Tag}\n" +
            $"P2: {AiTeamPreview(TeamSelectionModel.Player2)}  {p2Tag}\n" +
            $"Rules: {_teamRules.RoundTimeSeconds}s per bout / last fighter standing\n" +
            $"P1: W/S slot  A/D fighter  J ready\n" +
            $"P2: UP/DOWN slot  LEFT/RIGHT fighter  , ready\n" +
            $"ENTER : start team match (both ready)      ESC : back\n" +
            $"Catalog: {string.Join(", ", _catalog.Entries.Select(e => e.FighterId))}\n";
    }

    private string BuildDuelHud()
    {
        MatchState m = _match.State;
        BattleState? state = _match.CurrentBattleState;
        FighterState p1 = state?.Fighter(0) ?? FighterState.Create(0, 1000, -120, Facing.Right);
        FighterState p2 = state?.Fighter(1) ?? FighterState.Create(1, 1000, 120, Facing.Left);

        string p1Name = m.P1FighterId is null ? "-" : DuelEntry(0, m.P1FighterId).DisplayName;
        string p2Name = m.P2FighterId is null ? "-" : DuelEntry(1, m.P2FighterId).DisplayName;
        FrameInput last = _aiSource?.LastInput ?? _match.RoundInputBuffer.LastInput ?? FrameInput.Empty(state?.Frame ?? 0);
        int seconds = (m.RemainingTimeFrames + BattleCoreInfo.LogicFrameRate - 1)
            / BattleCoreInfo.LogicFrameRate;

        var text = new StringBuilder(640);
        text.Append($"=== MATCH (Round {m.RoundNumber}/{m.Rules.MaxRounds}) ===\n");
        text.Append($"Phase: {m.Phase}   Time: {seconds}s   Wins: P1 {m.P1Wins} / P2 {m.P2Wins}\n");
        text.Append($"P1 [{p1Name}]: {p1.Health}/{p1.MaxHealth}   P2 [{p2Name}]: {p2.Health}/{p2.MaxHealth}\n");
        text.Append($"Round Result: {DescribeRoundResult(m)}\n");
        if (m.Phase == MatchPhase.MatchFinished)
            text.Append($"Match Result: {DescribeMatchResult(m)}\n");
        text.Append(AiHud());
        text.Append($"Logic Frame: {state?.Frame ?? 0}{(_paused ? "  [PAUSED · F1]" : string.Empty)}\n");
        text.Append($"P1: {Describe(last.Player1)}  P2: {Describe(last.Player2)}\n");
        text.Append($"P1 Pos: {DescribePosition(p1)}   P2 Pos: {DescribePosition(p2)}\n");
        text.Append($"P1 State: {DescribeState(p1)}   P2 State: {DescribeState(p2)}\n");
        text.Append($"P1 Move: {DescribeMove(p1)}   P2 Move: {DescribeMove(p2)}\n");
        text.Append($"Combo: P1 {p1.Combo} | P2 {p2.Combo}\n");
        if (state?.PendingThrow is not null) text.Append("GRAB — LP+LK to escape\n");
        text.Append($"Projectiles: {DescribeProjectiles(state)}\n");
        text.Append($"Event: {DescribeLastMatchEvent(_match.LastEvents)}\n");
        text.Append(ControlsHint(m.Phase));
        AppendDiagnostics(text);
        return text.ToString();
    }

    private string BuildTeamHud()
    {
        TeamMatchState m = _team.State;
        BattleState? state = _team.CurrentBattleState;
        FighterState p1 = state?.Fighter(0) ?? FighterState.Create(0, 1000, -120, Facing.Right);
        FighterState p2 = state?.Fighter(1) ?? FighterState.Create(1, 1000, 120, Facing.Left);
        FrameInput last = _aiSource?.LastInput ?? _team.BoutInputBuffer.LastInput ?? FrameInput.Empty(state?.Frame ?? 0);
        int seconds = (m.RemainingTimeFrames + BattleCoreInfo.LogicFrameRate - 1)
            / BattleCoreInfo.LogicFrameRate;

        var text = new StringBuilder(720);
        int teamSize = m.P1?.Team.Count ?? TeamDefinition.TeamSize;
        text.Append($"=== TEAM MATCH (Bout {m.BoutNumber}/{teamSize * 2 - 1}) ===\n");
        text.Append($"Phase: {m.Phase}   Time: {seconds}s\n");
        text.Append($"P1: {DescribeTeamSide(m.P1)}\n");
        text.Append($"P2: {DescribeTeamSide(m.P2)}\n");
        if (m.P1 is not null && m.P2 is not null)
        {
            text.Append($"Active: P1 [{m.P1.ActiveFighterId}] {p1.Health}/{p1.MaxHealth}   " +
                $"P2 [{m.P2.ActiveFighterId}] {p2.Health}/{p2.MaxHealth}\n");
            text.Append($"Left: P1 {m.P1.RemainingCount} / P2 {m.P2.RemainingCount}\n");
        }
        text.Append($"Last Bout: {DescribeBoutResult(m)}\n");
        if (m.Phase == TeamMatchPhase.MatchFinished)
            text.Append($"Team Result: {DescribeTeamOutcome(m.Outcome)}\n");
        text.Append(AiHud());
        text.Append($"Logic Frame: {state?.Frame ?? 0}{(_paused ? "  [PAUSED · F1]" : string.Empty)}\n");
        text.Append($"P1: {Describe(last.Player1)}  P2: {Describe(last.Player2)}\n");
        text.Append($"P1 State: {DescribeState(p1)}   P2 State: {DescribeState(p2)}\n");
        text.Append($"P1 Move: {DescribeMove(p1)}   P2 Move: {DescribeMove(p2)}\n");
        text.Append($"Combo: P1 {p1.Combo} | P2 {p2.Combo}\n");
        if (state?.PendingThrow is not null) text.Append("GRAB — LP+LK to escape\n");
        text.Append($"Projectiles: {DescribeProjectiles(state)}\n");
        text.Append($"Event: {DescribeLastTeamEvent(_team.LastEvents)}\n");
        text.Append(ControlsHint(m.Phase));
        AppendDiagnostics(text);
        return text.ToString();
    }

    private void AppendDiagnostics(StringBuilder text)
    {
        if (!_diagnostics)
            return;

        string[] lines = _trace.Lines.ToArray();
        int start = Math.Max(0, lines.Length - 4);
        text.Append("--- inputdiag (last 4) ---\n");
        for (int i = start; i < lines.Length; i++)
            text.Append(lines[i]).Append('\n');
    }

    private static string ControlsHint(MatchPhase phase) => phase switch
    {
        MatchPhase.RoundInProgress => "Controls: P1 WASD + J/K/U/I | P2 arrows + , . / ; | F1/F2/F5/ESC\n",
        MatchPhase.BetweenRounds => "SPACE : next round | F5 restart | ESC back to select\n",
        MatchPhase.MatchFinished => "F5 restart match | ESC back to select\n",
        _ => string.Empty,
    };

    private static string ControlsHint(TeamMatchPhase phase) => phase switch
    {
        TeamMatchPhase.BoutInProgress =>
            "Controls: P1 WASD + J/K/U/I | P2 arrows + , . / ; | F1/F2/F5/ESC\n",
        TeamMatchPhase.BetweenBouts => "SPACE : next fighter | F5 restart | ESC back to teams\n",
        TeamMatchPhase.MatchFinished => "F5 restart team match | ESC back to teams\n",
        _ => string.Empty,
    };

    private string BannerText() => _stage switch
    {
        Stage.ModeSelect => "NEWKOF\nSELECT MODE",
        Stage.DuelSelect => "CHARACTER SELECT",
        Stage.TeamSelect => "3v3 TEAM SELECT",
        Stage.DuelBattle => DuelBanner(_match.State),
        Stage.TeamBattle => TeamBanner(_team.State),
        _ => string.Empty,
    };

    private static string DuelBanner(MatchState m) => m.Phase switch
    {
        MatchPhase.BetweenRounds =>
            $"ROUND {m.RoundNumber} WINNER\n{DescribeRoundResult(m)}\nWINS  P1 {m.P1Wins} : P2 {m.P2Wins}",
        MatchPhase.MatchFinished => DescribeMatchResult(m),
        _ => string.Empty,
    };

    private static string TeamBanner(TeamMatchState m) => m.Phase switch
    {
        TeamMatchPhase.BetweenBouts =>
            $"BOUT {m.BoutNumber} RESULT\n{DescribeBoutResult(m)}\n" +
            $"NEXT  P1 {m.P1?.ActiveFighterId ?? "-"} : P2 {m.P2?.ActiveFighterId ?? "-"}",
        TeamMatchPhase.MatchFinished => DescribeTeamOutcome(m.Outcome),
        _ => string.Empty,
    };

    private static string DescribeTeamOutcome(TeamMatchOutcome outcome) => outcome switch
    {
        TeamMatchOutcome.P1TeamWin => "P1 TEAM WIN",
        TeamMatchOutcome.P2TeamWin => "P2 TEAM WIN",
        TeamMatchOutcome.TeamDraw => "TEAM DRAW",
        _ => string.Empty,
    };

    private static string DescribeBoutResult(TeamMatchState m)
    {
        if (m.LastBoutOutcome == RoundOutcome.None)
            return "-";

        string winner = m.LastBoutOutcome switch
        {
            RoundOutcome.P1Win => "P1 WIN",
            RoundOutcome.P2Win => "P2 WIN",
            RoundOutcome.DoubleKO => "DOUBLE KO",
            RoundOutcome.Draw => "DRAW",
            _ => "?",
        };
        string reason = m.LastBoutReason switch
        {
            RoundEndReason.Knockout => "KO",
            RoundEndReason.DoubleKO => "DOUBLE KO",
            RoundEndReason.TimeOver => "TIME OVER",
            RoundEndReason.TimeOverDraw => "TIME OVER DRAW",
            _ => "-",
        };
        return $"{winner} ({reason})";
    }

    /// <summary>把一侧队伍渲染成 <c>&gt; Kai(700) | Rei | X Kai(0)</c>（&gt; 出战、X 淘汰）。</summary>
    private static string DescribeTeamSide(TeamSideState? side)
    {
        if (side is null)
            return "-";

        var parts = new List<string>(side.Team.Count);
        for (int i = 0; i < side.Team.Count; i++)
        {
            string name = side.Team.MemberAt(i).FighterId;
            if (side.Eliminated[i])
                parts.Add($"X {name}({side.Health[i]})");
            else if (i == side.ActiveSlot)
                parts.Add($"> {name}({side.Health[i]})");
            else
                parts.Add($"  {name}({side.Health[i]})");
        }
        return string.Join(" | ", parts);
    }

    private static string DescribeMatchResult(MatchState m) => m.Outcome switch
    {
        MatchOutcome.P1Win => "P1 MATCH WIN",
        MatchOutcome.P2Win => "P2 MATCH WIN",
        MatchOutcome.Draw => "MATCH DRAW",
        _ => string.Empty,
    };

    private static string DescribeRoundResult(MatchState m)
    {
        if (m.CurrentRoundOutcome == RoundOutcome.None)
            return "-";

        string winner = m.CurrentRoundOutcome switch
        {
            RoundOutcome.P1Win => "P1 WIN",
            RoundOutcome.P2Win => "P2 WIN",
            RoundOutcome.DoubleKO => "DOUBLE KO",
            RoundOutcome.Draw => "DRAW",
            _ => "?",
        };
        string reason = m.CurrentRoundReason switch
        {
            RoundEndReason.Knockout => "KO",
            RoundEndReason.DoubleKO => "DOUBLE KO",
            RoundEndReason.TimeOver => "TIME OVER",
            RoundEndReason.TimeOverDraw => "TIME OVER DRAW",
            _ => "-",
        };
        return $"{winner} ({reason})";
    }

    private static string DescribeProjectiles(BattleState? state)
    {
        if (state is null || state.Projectiles.Count == 0)
            return "-";
        ProjectileState first = state.Projectiles[0];
        string text = $"{state.Projectiles.Count} [{first.TypeId}@P{first.OwnerFighterId + 1} " +
            $"({first.PositionX.ToDouble():0.##}, {first.PositionY.ToDouble():0.##}) " +
            $"life={first.RemainingLifetime}]";
        return state.Projectiles.Count > 1 ? text + " +" + (state.Projectiles.Count - 1) : text;
    }

    private static string DescribeLastMatchEvent(IReadOnlyList<MatchEvent> events)
    {
        if (events.Count == 0)
            return "-";
        MatchEvent last = events[events.Count - 1];
        return DescribeEvent(last.RoundEvent, $"R{last.RoundNumber}");
    }

    private static string DescribeLastTeamEvent(IReadOnlyList<TeamMatchEvent> events)
    {
        if (events.Count == 0)
            return "-";
        TeamMatchEvent last = events[events.Count - 1];
        return DescribeEvent(last.BoutEvent, $"B{last.BoutNumber}");
    }

    private static string DescribeEvent(BattleEvent e, string scope)
    {
        string actors = e.SourceFighterId == e.TargetFighterId
            ? $"P{e.SourceFighterId + 1}"
            : $"P{e.SourceFighterId + 1}→P{e.TargetFighterId + 1}";
        string amount = e.Amount > 0 ? $" {e.Amount}" : string.Empty;
        string move = e.MoveId is null ? string.Empty : $" {e.MoveId}";
        return $"{e.Type} {actors}{move}{amount} ({scope}:{e.EventId})";
    }

    private static string DescribeState(FighterState fighter)
    {
        string state = fighter.LogicState is FighterLogicState.Hitstun or FighterLogicState.Blockstun
            or FighterLogicState.Knockdown or FighterLogicState.Wakeup
            ? $"{fighter.LogicState}({fighter.StunRemainingFrames})"
            : fighter.LogicState.ToString();
        return fighter.HitstopRemainingFrames > 0
            ? $"{state} HITSTOP({fighter.HitstopRemainingFrames})"
            : state;
    }

    private static string DescribePosition(FighterState fighter) =>
        $"({fighter.PositionX.ToDouble():0.##}, {fighter.PositionY.ToDouble():0.##})";

    private static string DescribeMove(FighterState fighter) =>
        fighter.IsInMove ? $"{fighter.MoveId} / {fighter.LogicState} {fighter.PhaseRemainingFrames}" : "-";

    private static string Describe(InputBits bits)
    {
        if (bits == InputBits.None)
            return "-";
        var text = new StringBuilder(16);
        if ((bits & InputBits.Up) != 0) text.Append("U ");
        if ((bits & InputBits.Down) != 0) text.Append("D ");
        if ((bits & InputBits.Left) != 0) text.Append("L ");
        if ((bits & InputBits.Right) != 0) text.Append("R ");
        if ((bits & InputBits.LightPunch) != 0) text.Append("A ");
        if ((bits & InputBits.LightKick) != 0) text.Append("B ");
        if ((bits & InputBits.HeavyPunch) != 0) text.Append("C ");
        if ((bits & InputBits.HeavyKick) != 0) text.Append("D ");
        if ((bits & InputBits.Taunt) != 0) text.Append("START ");
        return text.Length == 0 ? bits.ToString() : text.ToString(0, text.Length - 1);
    }
}

// ── 表现资源（阶段 10C，D125）─────────────────────────────────────

public partial class BattleScene
{
    /// <summary>
    /// 一次性加载 <c>res://data/presentation/*.json</c>。
    /// <b>目录缺失 = 允许降级</b>（用内置 fallback 姿态）；<b>配置非法 = 明确报错</b>（带路径与字段）。
    /// </summary>
    private static Dictionary<string, AnimationSet>? _presentationSetsCache;

    private static Dictionary<string, AnimationSet> LoadPresentationSets()
    {
        if (_presentationSetsCache is not null)
            return _presentationSetsCache;
        long perfRead = PerfProbe.Begin();
        const string directory = "res://data/presentation";
        var sets = new Dictionary<string, AnimationSet>(StringComparer.Ordinal);
        if (!DirAccess.DirExistsAbsolute(directory))
            return sets;

        DirAccess? dir = DirAccess.Open(directory);
        if (dir is null)
            return sets;

        var documents = new List<PresentationDataDocument>();
        foreach (string file in dir.GetFiles())
        {
            if (!file.EndsWith(".json", StringComparison.Ordinal))
                continue;

            string path = $"{directory}/{file}";
            Godot.FileAccess? access = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
            if (access is null)
                throw new InvalidOperationException(
                    $"[BattleScene] 无法读取表现配置：{path}" +
                    $"（错误码 {(int)Godot.FileAccess.GetOpenError()}）。");

            documents.Add(new PresentationDataDocument(path, access.GetAsText()));
        }

        if (PerfProbe.Enabled)
            PerfProbe.End("presentation-read", perfRead, $"documents={documents.Count}");
        if (documents.Count == 0)
            return sets;

        try
        {
            _presentationSetsCache = new Dictionary<string, AnimationSet>(
                PresentationDataLoader.LoadCatalog(documents), StringComparer.Ordinal);
            return _presentationSetsCache;
        }
        catch (PresentationDataException ex)
        {
            throw new InvalidOperationException($"[BattleScene] 表现配置非法：{ex.Message}", ex);
        }
    }

    private void CreateFighterVisuals()
    {
        long perfA = PerfProbe.Begin();
        if (_fighter1Node?.GetNodeOrNull<ColorRect>("Body") is ColorRect body1)
            _visual1 = new FighterVisual(_fighter1Node, body1, SetFor(DefaultFighterId(0)), ArgValue("--p1-visual"), ArgValue("--p1-visual-fighter"), _throwVisual, _afterimageLayer, 0);
        PerfProbe.End("create-visual-p1", perfA, $"id={DefaultFighterId(0)}");
        long perfB = PerfProbe.Begin();
        if (_fighter2Node?.GetNodeOrNull<ColorRect>("Body") is ColorRect body2)
            _visual2 = new FighterVisual(_fighter2Node, body2, SetFor(DefaultFighterId(1)), ArgValue("--p2-visual"), ArgValue("--p2-visual-fighter"), _throwVisual, _afterimageLayer, 1);
        PerfProbe.End("create-visual-p2", perfB, $"id={DefaultFighterId(1)}");
    }

    private string DefaultFighterId(int player) =>
        _catalog.Entries[Math.Min(player, _catalog.Entries.Count - 1)].FighterId;

    /// <summary>按角色取表现配置；缺失时用显式 fallback（不改变战斗结果）。</summary>
    private AnimationSet SetFor(string fighterId) =>
        _presentationSets.TryGetValue(fighterId, out AnimationSet? set)
            ? set
            : AnimationSet.CreateFallback(fighterId, FallbackColor(fighterId));

    /// <summary>缺资源时的稳定可区分颜色（同一角色每次相同）。</summary>
    private static string FallbackColor(string fighterId)
    {
        int hash = 0;
        foreach (char c in fighterId)
            hash = (hash * 31 + c) & 0xFFFFFF;

        int r = 96 + (hash & 0x7F);
        int g = 96 + ((hash >> 8) & 0x7F);
        int b = 96 + ((hash >> 16) & 0x7F);
        return $"#{r:X2}{g:X2}{b:X2}";
    }

    /// <summary>选人/选队阶段：把当前槽位角色对应的表现配置绑到两个角色节点上。</summary>
    private void BindSelectionVisuals()
    {
        switch (_stage)
        {
            case Stage.ModeSelect:
                _visual1?.SetAnimationSet(SetFor(_catalog.Entries[0].FighterId));
                _visual2?.SetAnimationSet(SetFor(_catalog.Entries[^1].FighterId));
                break;
            case Stage.DuelSelect:
                _visual1?.SetAnimationSet(SetFor(DuelSelection(0).FighterId));
                _visual2?.SetAnimationSet(SetFor(DuelSelection(1).FighterId));
                break;
            case Stage.TeamSelect:
                _visual1?.SetAnimationSet(
                    SetFor(_teamSelect.CharacterAt(TeamSelectionModel.Player1, _teamSelect.P1Cursor).FighterId));
                _visual2?.SetAnimationSet(
                    SetFor(_teamSelect.CharacterAt(TeamSelectionModel.Player2, _teamSelect.P2Cursor).FighterId));
                break;
        }
    }
}

// ── 打击反馈（阶段 10D，D126；阶段 10 最终补修，D127/D128）──────────

public partial class BattleScene
{
    /// <summary>
    /// 逐逻辑帧消费表现快照：先推进动画时钟（每个已提交帧一次），再生成反馈。
    ///
    /// <para><b>为什么不能只读 LastEvents</b>：一次 <see cref="_Process"/> 可能推进多个逻辑帧，
    /// 命中可能发生在其中较早的一帧；只读最后一帧会丢掉事件，用最终状态取坐标会把火花
    /// 画在击退之后的位置。</para>
    ///
    /// <para>反馈身份 = <c>(scope, EventId)</c>；位置取事件帧提交后的权威状态。
    /// 队列每渲染帧整批取走并清空，不会跨帧残留。</para>
    /// </summary>
    private void DrainPresentationFrames()
    {
        IReadOnlyList<PresentationFrame> frames = _frameBuffer.Drain();
        if (frames.Count == 0)
            return;
        LastPresentationLogicFrame = frames[^1].LogicFrame;
        _groundTravelBefore = frames[^1].StateBefore;
        _groundTravelAfter = frames[^1].StateAfter;

        // ① 动画时钟：无论本帧有没有事件都要观察（冻结/恢复信息在无事件帧里）。
        for (int i = 0; i < frames.Count; i++)
        {
            var frame = frames[i];
            ApplySourceRoundFade(frame);
            ApplySourceObjectSounds(frame);
            if (_objectAudit) PrintSourceObjectAudit(frame);
            HudFrame?.Invoke(frame);
            if (_trainingMode && _trainingStats is not null)
            {
                _trainingStats.Observe(frame);
                if (_activeRoster is { } trainingRoster) TrainingFrame?.Invoke(frame, trainingRoster);
                if (LessonObserved is not null || _stepAudit)
                {
                    // History and the presentation queue both end at the latest commit,
                    // even when the scheduler submitted several steps in one render pass.
                    FrameInput input = TrainingInputHistory[TrainingInputHistory.Count - frames.Count + i];
                    LessonObserved?.Invoke(frame, input);
                    if (_stepAudit)
                    {
                        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(frame.StateAfter);
                        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
                        GD.Print($"[TrainingStep] frame={frame.LogicFrame} single={FramePaused} " +
                            $"input={(int)input.Player1},{(int)input.Player2} sha256={hash} " +
                            $"events={string.Join(',', frame.Events.Select(e => e.Type))}");
                    }
                }
            }
            _throwVisual.Observe(frame.StateAfter, frame.Events, _activeRoster);
            bool maxPaused = MaxActivationScreenFrozen(frame.StateAfter);
            _projectileVisuals.Observe(frame, maxPaused);
            if (maxPaused)
                _fx.HoldOneFrame();
            ObserveConfirmedPose(frame, maxPaused);
            SpriteAuditCost.Flush();
            if (_moveAudit && !TeamActive && _duelRoster is { } roster)
            {
                PrintMoveAudit(frame, roster);
                PrintMovementAudit(frame);
            }
            if (_commandAudit && !TeamActive && _duelRoster is { } commandRoster)
                PrintCommandAudit(frame, commandRoster);
            if (_reversalAudit && !TeamActive && _duelRoster is { } reversalRoster)
                PrintReversalAudit(frame, reversalRoster);
            if (HasArg("--throw-audit"))
                PrintThrowAudit(frame);
            if (HasArg("--super-pause-audit"))
                GD.Print($"[SuperPauseAudit] logic={frame.LogicFrame} " +
                    $"active={frame.StateAfter.SuperPause.IsActive} " +
                    $"initiator={frame.StateAfter.SuperPause.Initiator} " +
                    $"remaining={frame.StateAfter.SuperPause.RemainingFrames} " +
                    $"movetime={frame.StateAfter.SuperPause.MovetimeRemaining}");
            if (HasArg("--max-mode-audit"))
                for (int seat = 0; seat < 2; seat++)
                {
                    FighterState before = frame.StateBefore.Fighter(seat);
                    FighterState after = frame.StateAfter.Fighter(seat);
                    GD.Print($"[MaxModeAudit] logic={frame.LogicFrame} fighter={seat} " +
                        $"powerBefore={before.Power} powerAfter={after.Power} " +
                        $"maxBefore={before.MaxModeRemainingFrames} maxAfter={after.MaxModeRemainingFrames} " +
                        $"move={after.MoveId ?? "-"} elapsed={after.MoveElapsedFrames} " +
                        $"state={after.LogicState}");
                }
            if (HasArg("--power-audit"))
                for (int seat = 0; seat < 2; seat++)
                {
                    int before = frame.StateBefore.Fighter(seat).Power;
                    int after = frame.StateAfter.Fighter(seat).Power;
                    if (before == after)
                        continue;
                    var source = frame.Events.FirstOrDefault(e =>
                        e.Type is BattleEventType.Hit or BattleEventType.Blocked or
                            BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked);
                    GD.Print($"[PowerAudit] logic={frame.LogicFrame} fighter={seat} " +
                        $"before={before} after={after} delta={after - before} " +
                        $"event={source.Type} attacker={source.SourceFighterId} move={source.MoveId} " +
                        $"moveStarted={frame.StateBefore.Fighter(seat).MoveStartedFrame} " +
                        $"lastHitStart={frame.StateAfter.Fighter(seat).LastHitAttackStartFrame} " +
                        $"groups={frame.StateAfter.Fighter(seat).LastHitContactGroups}");
                }
            if (HasArg("--reentry-audit"))
                for (int seat = 0; seat < 2; seat++)
                {
                    FighterState fighter = frame.StateAfter.Fighter(seat);
                    GD.Print($"[ReentryAudit] logic={frame.LogicFrame} fighter={seat} started={fighter.MoveStartedFrame} " +
                        $"hitConfirm={fighter.HitConfirmFrame} blockConfirm={fighter.BlockConfirmFrame} " +
                        $"lastHitStart={fighter.LastHitAttackStartFrame} lastHitGroups={fighter.LastHitContactGroups}");
                }
            if (HasArg("--damage-audit"))
                for (int seat = 0; seat < 2; seat++)
                {
                    DamageScriptState script = frame.StateAfter.Fighter(seat).DamageScript;
                    if (script.RandomState != 0)
                        GD.Print($"[DamageAudit] logic={frame.LogicFrame} fighter={seat} rng={script.RandomState} " +
                            $"variance={script.Variance} counter={script.CounterAge} divisor={script.ContactDivisor} pause={script.Pause}");
                    if (frame.StateAfter.Fighter(seat).HitDefPayloads is { } retained)
                        foreach (HitDefPayload payload in retained.Payloads)
                            GD.Print($"[HitDefPayloadAudit] logic={frame.LogicFrame} fighter={seat} move={retained.MoveId} " +
                                $"started={retained.AttackStartFrame} identity={payload.Identity} tick={payload.ExecutedTick} " +
                                $"damage={payload.Damage} guard={payload.GuardDamage} counter={payload.Counter} disabled={payload.Disabled}");
                }
            if (HasArg("--projectile-contact-audit") && _activeRoster is { } contactRoster)
                foreach (var entity in frame.StateAfter.Projectiles.Where(p => p.HasContact &&
                             !frame.StateBefore.Projectiles.Any(old => old.ProjectileId == p.ProjectileId && old.HasContact)))
                {
                    var definition = contactRoster.Fighter(entity.DefinitionOwner).FindMoveById(entity.SourceMoveId)?
                        .Projectiles.FirstOrDefault(p => p.ProjectileTypeId == entity.TypeId);
                    if (definition is null) continue;
                    int age = definition.LifetimeFrames-entity.RemainingLifetime;
                    var span = definition.Timeline?.HitSpans.FirstOrDefault(s => age >= s.FirstFrame && age <= s.LastFrame);
                    var targetBefore = frame.StateBefore.Fighter(1-entity.OwnerFighterId);
                    var targetAfter = frame.StateAfter.Fighter(1-entity.OwnerFighterId);
                    GD.Print($"[ProjectileContactAudit] logic={frame.LogicFrame} owner={entity.OwnerFighterId} " +
                        $"move={entity.SourceMoveId} id={entity.ProjectileId} type={entity.TypeId} age={age} " +
                        $"span={span?.FirstFrame}-{span?.LastFrame} launches={(span?.Hit ?? definition.Hit).LaunchesAgainst(targetBefore.IsAirborne)} " +
                        $"before={targetBefore.LogicState} after={targetAfter.LogicState} " +
                        $"vx={targetAfter.VelocityX.RawValue} vy={targetAfter.VelocityY.RawValue} " +
                        $"damage={targetBefore.Health-targetAfter.Health} reaction={targetAfter.LaunchReaction?.Profile.AnimationType}");
                }
            if (HasArg("--scripted-pause-audit"))
            {
                ScriptedPauseState pause = frame.StateAfter.ScriptedPause;
                GD.Print($"[ScriptedPauseAudit] logic={frame.LogicFrame} active={frame.StateBefore.ScriptedPause.IsActive} " +
                    $"next={pause.IsActive} count={pause.Player1Counter},{pause.Player2Counter}");
                for (int seat = 0; seat < 2; seat++)
                    if (frame.StateAfter.Fighter(seat).LaunchReaction is { } launch)
                        GD.Print($"[LaunchReactionAudit] logic={frame.LogicFrame} fighter={seat} phase={launch.Phase} tick={launch.Ticks}");
                foreach (ProjectileState entity in frame.StateAfter.Projectiles)
                    if (entity.SpawnFacing is { } facing)
                    {
                        GD.Print($"[WaveEntityAudit] logic={frame.LogicFrame} id={entity.ProjectileId} owner={entity.OwnerFighterId} " +
                            $"x={entity.PositionX.RawValue} y={entity.PositionY.RawValue} vx={entity.VelocityX.RawValue} " +
                            $"vy={entity.VelocityY.RawValue} life={entity.RemainingLifetime} left={facing == Facing.Left} contact={entity.HasContact}");
                        if (_commandAudit)
                        {
                            LaunchReactionState? reaction = frame.StateBefore.Fighter(1 - entity.OwnerFighterId).LaunchReaction;
                            bool restricted = reaction?.RestrictsAirFollowupFrom(entity.OwnerFighterId) == true;
                            GD.Print($"[WaveRestrictionAudit] logic={frame.LogicFrame} id={entity.ProjectileId} " +
                                $"owner={entity.OwnerFighterId} airFollowupRestricted={restricted}");
                        }
                    }
            }
            if (HasArg("--visual-audit"))
            {
                var a = frame.StateAfter.Fighter(0);
                var b = frame.StateAfter.Fighter(1);
                string events = string.Join(";", frame.Events.Select(e => e.ToString()));
                GD.Print($"[VisualAudit] scope={frame.Scope} frame={frame.LogicFrame} " +
                    $"p1={a.Health},{a.PositionX.RawValue},{a.PositionY.RawValue},{a.LogicState},{a.MoveId} " +
                    $"p2={b.Health},{b.PositionX.RawValue},{b.PositionY.RawValue},{b.LogicState},{b.MoveId} events={events}");
                if (HasArg("--entity-audit"))
                {
                    string projectiles = string.Join(";", frame.StateAfter.Projectiles.Select(p =>
                        $"{p.ProjectileId},{p.OwnerFighterId},{p.TypeId},{p.SourceMoveId},{p.PositionX.RawValue},{p.PositionY.RawValue}," +
                        $"{p.VelocityX.RawValue},{p.VelocityY.RawValue},{p.RemainingLifetime}"));
                    var grab = frame.StateAfter.PendingThrow;
                    string pending = grab is null ? "-" : $"{grab.Thrower},{grab.Target},{grab.AttackStartFrame},{grab.StartedFrame}";
                    GD.Print($"[EntityAudit] scope={frame.Scope} state={frame.StateAfter.Frame} grab={pending} projectiles={projectiles}");
                }
            }
            if (!_fxEnabled) continue;
            for (int e = 0; e < frame.Events.Count; e++)
            {
                if (!_feedback.TryConsume(frame.Scope, frame.Events[e], out FeedbackCue cue))
                    continue;
                ApplyCue(cue, frame);
            }
            if (maxPaused)
                continue; // Do not drift the camera's existing impulse during the held world.
            if (_managed)
            {
                var stage = _stageRuntime;
                bool nearStageEdge = stage is not null && PlayerCameraMotion.IsNearStageEdge(
                    stage.Definition.MinX.ToDouble(), stage.Definition.MaxX.ToDouble(),
                    frame.StateAfter.Fighter(0).PositionX.ToDouble(),
                    frame.StateAfter.Fighter(1).PositionX.ToDouble());
                _cameraMotion.TickImpact(nearStageEdge);
            }
            else _shakeOffset = _shake.Tick();
        }
    }

    /// <summary>
    /// 拉后走位被招式或飞行道具的防御威胁冻结时播放防御动作。只读取权威状态，不参与判定。
    /// </summary>
    private bool ResolveGuardStance(in PresentationFrame frame, int seat)
    {
        FightRoster? roster = _activeRoster;
        if (roster is null)
            return false;
        return AnimationResolver.ResolveGuardStance(
            frame.StateBefore.Fighter(seat),
            frame.StateAfter.Fighter(seat),
            frame.StateBefore.Fighter(1 - seat),
            roster.Fighter(1 - seat),
            roster.Fighter(1 - seat).ForwardGuardDistance,
            frame.StateBefore.Projectiles,
            entity => roster.Fighter(entity.DefinitionOwner).FindMoveById(entity.SourceMoveId)?.Projectiles
                .FirstOrDefault(p => p.ProjectileTypeId == entity.TypeId),
            roster.Fighter(seat));
    }

    private static void PrintReversalAudit(in PresentationFrame frame, FightRoster roster)
    {
        for (int seat = 0; seat < 2; seat++)
        {
            FighterState fighter = frame.StateAfter.Fighter(seat);
            ReversalConfirmation? confirmation = fighter.ReversedStrike;
            MoveAirMotion? motion = fighter.MoveId is { } id ? roster.Fighter(seat).FindMoveById(id)?.AirMotion : null;
            GD.Print($"[ReversalAudit] logic={frame.LogicFrame} fighter={seat} reversed={confirmation?.Frame ?? -1} " +
                $"tick={confirmation?.MoveTick ?? -1} group={confirmation?.Group ?? -1}");
            GD.Print($"[MovePhaseAudit] logic={frame.LogicFrame} fighter={seat} airborne={fighter.IsAirborne} " +
                $"landing={motion is not null && fighter.MoveElapsedFrames >= motion.LandingFrame}");
        }
        foreach (ProjectileState entity in frame.StateAfter.Projectiles)
            if (entity.Reversed)
                GD.Print($"[ProjectileReversalAudit] logic={frame.LogicFrame} id={entity.ProjectileId} " +
                    $"owner={entity.OwnerFighterId} stop={entity.EntityHitstopRemainingFrames}");
    }

    private static void PrintThrowAudit(in PresentationFrame frame)
    {
        ThrowLock? sequence = frame.StateAfter.ThrowLock;
        foreach (BattleEvent e in frame.Events)
        {
            if (e.Type is not (BattleEventType.ThrowHit or BattleEventType.ThrowDamage
                or BattleEventType.ThrowRelease or BattleEventType.ThrowTech or BattleEventType.ThrowClash))
                continue;
            GD.Print($"[ThrowAudit] logic={frame.LogicFrame} event={e.Type} source={e.SourceFighterId} " +
                $"target={e.TargetFighterId} move={e.MoveId ?? "-"} amount={e.Amount} " +
                $"lock={(sequence is null ? "none" : sequence.Tick.ToString())}");
        }
        if (sequence is null)
            return;
        FighterState victim = frame.StateAfter.Fighter(sequence.Target);
        GD.Print($"[ThrowAudit] logic={frame.LogicFrame} event=Lock tick={sequence.Tick} " +
            $"thrower={sequence.Thrower} victim={sequence.Target} move={sequence.MoveId} " +
            $"vstate={victim.LogicState} health={victim.Health} mask={sequence.DamageMask} " +
            $"vx={victim.PositionX.RawValue} vy={victim.PositionY.RawValue}");
    }

    internal static void PrintMoveAudit(in PresentationFrame frame, FightRoster roster)
    {
        for (int i = 0; i < 2; i++)
        {
            FighterState state = frame.StateAfter.Fighter(i);
            FighterDefinition definition = roster.Fighter(i);
            var active = FighterBoxes.GetActiveHitboxesWithIndex(state, definition);
            string boxes = string.Join(";", active.Select(b => Box(b.Box)));
            GD.Print($"[MoveAudit] logic={frame.LogicFrame} fighter={i} id={definition.FighterId} " +
                $"state={state.LogicState} move={state.MoveId ?? "-"} elapsed={state.MoveElapsedFrames} " +
                $"phase={state.PhaseRemainingFrames} stop={state.HitstopRemainingFrames} stun={state.StunRemainingFrames} " +
                $"facing={state.Facing} x={state.PositionX.RawValue} y={state.PositionY.RawValue} " +
                $"vx={state.VelocityX.RawValue} vy={state.VelocityY.RawValue} health={state.Health} " +
                $"attacks={boxes} hurt={string.Join(";", FighterBoxes.GetHurtboxes(state, definition).Select(Box))}");
            // Preserve the frozen geometry log above. Each post-commit box has its
            // own receiver and reason, even when several boxes share a segment.
            if (active.Count > 0 && definition.FindMoveById(state.MoveId!) is { } move)
            {
                var target = frame.StateAfter.Fighter(1 - i);
                bool same = target.LastHitAttackStartFrame == state.MoveStartedFrame;
                foreach (var box in active)
                {
                    var strike = StrikeObservation.ForBox(state, target, move.Attacks[box.AttackIndex]);
                    GD.Print($"[StrikeAudit] logic={frame.LogicFrame} fighter={i} target={1 - i} " +
                        $"move={state.MoveId} started={state.MoveStartedFrame} box={box.AttackIndex} " +
                        $"mode={(strike.Segment > 0 ? "HitOnly" : "HitOrBlock")} group={strike.Group} " +
                        $"segment={strike.Segment} status={strike.Status} " +
                        $"groups={(same ? target.LastHitContactGroups : 0)} " +
                        $"segments={(same ? target.SettledContactSegments : null)?.ToString() ?? "-"}");
                }
            }
            if(state.SourceAction is {} source)
                GD.Print($"[SourceProgramAudit] logic={frame.LogicFrame} fighter={i} move={source.MoveId ?? "-"} " +
                    $"tick={state.MoveElapsedFrames} movetype={source.MoveType} active={source.ActiveHitDef} " +
                    $"vars={System.Text.Json.JsonSerializer.Serialize(source.Variables)} fired={string.Join(",",source.FiredTicks)}");
            if (roster.UsePlayerRecoveryRules)
                GD.Print($"[RecoveryAudit] logic={frame.LogicFrame} fighter={i} " +
                    $"airRoll={state.RecoveryAfterHit.AutomaticAirTechTicks} rollActionFrames={roster.AirTechAnimationFramesFor(i)} " +
                    $"phase={state.LaunchReaction?.Phase.ToString() ?? "-"} " +
                    $"groundBuffer={state.LaunchReaction?.TechInputTicks ?? state.RecoveryAfterHit.GroundTechInputTicks} " +
                    $"groundSource={state.LaunchReaction?.Profile.GroundTech is not null} " +
                    $"forced={state.RecoveryAfterHit.ForcedKnockdown}");
        }

        static string Box(FixedRect rect) =>
            $"{rect.MinX.RawValue},{rect.MinY.RawValue},{rect.MaxX.RawValue},{rect.MaxY.RawValue}";
    }

    /// <summary>
    /// Patch2 movement fields on a separate line: the historical [MoveAudit] contract
    /// stays byte-for-byte identical for Stage 13C–26 frozen replay.
    /// </summary>
    private static void PrintMovementAudit(in PresentationFrame frame)
    {
        for (int i = 0; i < 2; i++)
        {
            FighterState state = frame.StateAfter.Fighter(i);
            GD.Print($"[MovementAudit] logic={frame.LogicFrame} fighter={i} state={state.LogicState} " +
                $"jump={state.JumpKind} mt={state.MovementTicks} phase={state.PhaseRemainingFrames} " +
                $"stun={state.StunRemainingFrames} x={state.PositionX.RawValue} y={state.PositionY.RawValue} " +
                $"vx={state.VelocityX.RawValue} vy={state.VelocityY.RawValue}");
        }
    }

    private static void PrintCommandAudit(in PresentationFrame frame, FightRoster roster)
    {
        for (int seat = 0; seat < 2; seat++)
        {
            FighterState before = frame.StateBefore.Fighter(seat);
            FighterState after = frame.StateAfter.Fighter(seat);
            IReadOnlyList<BufferedResult> buffer = after.RecognitionState.Buffer;
            if (buffer.Count == 0 && before.RecognitionState.Buffer.Count == 0)
                continue;

            string committed = "-";
            foreach (BattleEvent evt in frame.Events)
                if (evt.Type == BattleEventType.MoveStarted && evt.SourceFighterId == seat)
                    committed = evt.MoveId ?? "-";

            FighterDefinition definition = roster.Fighter(seat);
            string candidates = string.Join(";", buffer.Select(candidate =>
            {
                CommandMatch match = candidate.Match;
                bool reserved = definition.Commands.Any(command => command.CommandId == match.CommandId && command.ReserveGroundInput);
                return $"{match.CommandId},{match.RecognizedFrame},{match.ButtonFrame},{match.Priority},{reserved},{candidate.Consumed}";
            }));
            CommandDirection direction = after.RecognitionState.Directions.LastOrDefault().Direction;
            string dirs = string.Join(",", after.RecognitionState.Directions.TakeLast(8)
                .Select(entry => $"{entry.Frame}:{entry.Direction}"));
            GD.Print($"[CommandAudit] scope={frame.Scope} logic={frame.LogicFrame} fighter={seat} direction={direction} " +
                $"dirs={dirs} " +
                $"before={before.LogicState} old={before.MoveId ?? "-"} tick={before.MoveElapsedFrames} " +
                $"hitpause={before.HitstopRemainingFrames} globalpause={frame.StateBefore.ScriptedPause.IsActive} " +
                $"after={after.LogicState} committed={committed} candidates={candidates}");
        }
    }

    private void ApplyCue(FeedbackCue cue, in PresentationFrame frame)
    {
        (Color color, int size, int shake) = CueStyle(cue, frame);
        if (size > 0)
        {
            // 位置来自事件帧的权威状态（不是当前渲染帧的最终位置）。
            (double x, double y) = FeedbackGeometry.Anchor(cue, frame);
            var position = new Vector2(_originX + (float)x, _groundY - (float)y);

            _fx.Spawn(cue, position, color, size, frame.StateAfter.Frame);
            if (HasArg("--sprite-frame-audit"))
                GD.Print($"[FeedbackAudit] state={frame.StateAfter.Frame} id={cue.Identity} kind={cue.Kind} x={x} y={y} size={size}");
        }

        if (_managed) _cameraMotion.TriggerImpact(shake);
        else _shake.Trigger(shake);

        // 事件提交时开始，年龄按已提交帧计算，包含停顿中的提交帧。
        if (VisualFlash.IsImpact(cue.Kind) && !ReplacesHitFlash(frame, cue))
            TargetVisual(cue.TargetFighterId)?.FlashUntil(frame.StateAfter.Frame + 5);
    }

    private FighterVisual? TargetVisual(int fighterId) => fighterId switch
    {
        0 => _visual1,
        1 => _visual2,
        _ => null,
    };

    /// <summary>反馈样式表：颜色、尺寸与抖动幅度（0 = 不抖动）。</summary>
    private static (Color Color, int Size, int Shake) CueStyle(FeedbackCue cue, in PresentationFrame frame) => cue.Kind switch
    {
        FeedbackKind.Hit when cue.TargetFighterId is 0 or 1 &&
            frame.StateAfter.Fighter(cue.TargetFighterId).LogicState == FighterLogicState.AirHitstun
            => (Color.FromHtml("#FFB347"), 38, 4),
        FeedbackKind.Hit => (Color.FromHtml("#FFE58A"), 26, 3),
        FeedbackKind.Blocked => (Color.FromHtml("#7FC0FF"), 20, 1),
        FeedbackKind.ThrowImpact => (Color.FromHtml("#FFB347"), 34, 4),
        FeedbackKind.ThrowClash => (Color.FromHtml("#FFFFFF"), 30, 3),
        FeedbackKind.StrikeClash => (Color.FromHtml("#FFFFFF"), 30, 3),
        FeedbackKind.ProjectileImpact => (Color.FromHtml("#FFD166"), 24, 2),
        FeedbackKind.ProjectileBlocked => (Color.FromHtml("#8FD3FF"), 20, 1),
        FeedbackKind.ThrowTech => (Color.FromHtml("#7EFAFF"), 24, 1),
        FeedbackKind.ProjectileClash => (Color.FromHtml("#FFFFFF"), 28, 2),
        FeedbackKind.Knockout => (Colors.Transparent, 0, 0),
        FeedbackKind.DoubleKnockout => (Colors.Transparent, 0, 0),
        FeedbackKind.TimeOver => (Colors.Transparent, 0, 0),
        _ => (Colors.Transparent, 0, 0),
    };

    /// <summary>清空瞬时表现（新回合/换人/关闭特效）：不动权威状态，也不清事件去重。</summary>
    private void ResetFeedbackLayer()
    {
        ClearCombatVisuals(reset: false);
        _throwVisual.Reset();
        _projectileVisuals.Clear();
        _sourceObjectVisuals?.Clear();
        _effectVisuals.Clear();
        _frameBuffer.Clear();
        HudReset?.Invoke();
        _groundTravelBefore = _groundTravelAfter = null;
        _fx.Clear();
        _shake.Reset();
        _cameraMotion.Reset();
        _shakeOffset = (0, 0);
        _afterimageLayer?.Reset();
        _visual1?.Reset();
        _visual2?.Reset();
    }
}
