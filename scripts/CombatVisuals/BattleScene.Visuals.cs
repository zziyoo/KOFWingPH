using Godot;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF;

public partial class BattleScene
{
    private CombatVisualPlan? _visualPlan;
    private CombatVisualClock? _combatClock;
    private readonly CombatAccent?[] _accents = new CombatAccent?[2];
    private bool _combatAudit;

    private void LoadCombatVisuals()
    {
        var path = ArgValue("--combat-visuals");
        bool reduce = HasArg("--reduce-combat-flashes");
        if (path == null && !reduce) return;
        try
        {
            const string empty = """{"version":1,"rules":[]}""";
            using var file = path == null ? null : Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read)
                ?? throw new IOException("Cannot open combat visual sidecar.");
            _visualPlan = CombatVisualPlan.Parse(file?.GetAsText() ?? empty, reduce);
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or ArgumentException or InvalidDataException)
        {
            GD.PushWarning($"Combat visual sidecar ignored: {e.Message}");
            if (!reduce) return;
            _visualPlan = CombatVisualPlan.Parse("""{"version":1,"rules":[]}""", true);
        }
        _combatClock = new CombatVisualClock(_visualPlan);
        _combatAudit = HasArg("--combat-visual-audit");
        _effectVisuals.Plan = _projectileVisuals.Plan = _visualPlan;
        if (_visual1 != null) _visual1.ReduceFlashes = _visualPlan.Direction.ReduceFlashes;
        if (_visual2 != null) _visual2.ReduceFlashes = _visualPlan.Direction.ReduceFlashes;
    }

    private static bool _warmedFeedbackPrimitives;

    // Canvas pipelines may be created on first draw, well after Shader.Code is set.
    // Use the feedback layer's draw primitives and the active sidecar's shaders only.
    // No battle textures, animation clocks, effect nodes or back-buffer copies are shared.
    internal void WarmCombatShaders()
    {
        if (!_fxEnabled || !Game.ResourceWarmup.FirstMoveEnabled || DisplayServer.GetName() == "headless")
            return;
        bool feedback = !_warmedFeedbackPrimitives && RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
        bool motion = _visual1?.Motion != null || _visual2?.Motion != null;
        if (!feedback && !motion && _visualPlan == null) return;
        var shaders = new HashSet<Lazy<Shader>>();
        void Add(Lazy<Shader> shader)
        {
            if (!shader.IsValueCreated) shaders.Add(shader);
        }
        void Select(FighterVisual? fighter, CombatVisualPlan plan)
        {
            if (fighter == null) return;
            foreach (var rule in plan.Rules)
            {
                if (rule.Fighter != fighter.AnimationSet.FighterId || rule.Time == 0) continue;
                Add(CombatSurface.BodyShader);
                if (rule.Flame != null) Add(CombatAccent.Fire);
            }
            if (fighter.SpriteSource is not { } sprite) return;
            foreach (var blend in plan.Blends)
            {
                if (blend.Visual != fighter.AnimationSet.VisualId || !sprite.HasClip(blend.Clip) ||
                    !sprite.UsesBlend(plan, blend.Clip)) continue;
                Add(BlendEffect.Parse(blend.Mode) == BlendMode.Normal ? BlendEffect.SourceOver : BlendEffect.Composite);
            }
        }
        if (motion) Add(CharacterMotionBlur.Filter);
        if (_visualPlan is { } plan)
        {
            if (plan.Direction.Focus || plan.Direction.Dim || plan.Direction.Halo)
                Add(CombatAccent.Light);
            Select(_visual1, plan);
            Select(_visual2, plan);
        }
        if (!feedback && shaders.Count == 0) return;
        long start = PerfProbe.Begin();
        var view = new SubViewport
        {
            Name = "WarmCombatShaders", Size = new Vector2I(8, 8), Disable3D = true,
            GuiDisableInput = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once
        };
        AddChild(view);
        RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw,
            new Callable(view, Node.MethodName.QueueFree), (uint)ConnectFlags.OneShot);
        if (feedback)
        {
            var shape = new Node2D();
            shape.Draw += () =>
            {
                shape.DrawCircle(new Vector2(4, 4), 2, Colors.White, true, -1, true);
                shape.DrawLine(Vector2.One, new Vector2(7, 7), Colors.White, 2, true);
            };
            view.AddChild(shape);
            _warmedFeedbackPrimitives = true;
        }
        foreach (var shader in shaders)
            view.AddChild(new ColorRect
            {
                Size = new Vector2(8, 8), Material = new ShaderMaterial { Shader = shader.Value }
            });
        PerfProbe.End("combat-shader-submit", start, $"shaders={shaders.Count} feedback={feedback}");
    }

    private void ClearMotion()
    {
        _visual1?.Motion?.Clear();
        _visual2?.Motion?.Clear();
    }

    private void ClearCombatVisuals(bool reset)
    {
        ClearMotion();
        if (_combatClock == null) return;
        if (reset) _combatClock.Reset(); else _combatClock.Clear();
        _visual1?.RestoreBody();
        _visual2?.RestoreBody();
        foreach (var a in _accents) a?.Hide();
    }

    private void ObserveBodies(in PresentationFrame frame, bool maxPaused)
    {
        _visual1?.ObserveFrame(frame, 0, !maxPaused && ResolveGuardStance(frame, 0),
            maxPaused, maxPaused && HoldsMaxActivationPose(frame.StateAfter.Fighter(0), 0),
            _activeRoster?.Fighter(0).Movement.NoAirGuard == true);
        _visual2?.ObserveFrame(frame, 1, !maxPaused && ResolveGuardStance(frame, 1),
            maxPaused, maxPaused && HoldsMaxActivationPose(frame.StateAfter.Fighter(1), 1),
            _activeRoster?.Fighter(1).Movement.NoAirGuard == true);
    }

    private void ObserveConfirmedPose(in PresentationFrame frame, bool maxPaused)
    {
        if (_combatClock == null || !_fxEnabled)
        {
            ObserveBodies(frame, maxPaused);
            return;
        }
        if (!_combatClock.Confirm(frame))
        {
            ClearMotion();
            return;
        }
        while (_combatClock.Next(out var pose))
        {
            bool frozen = MaxActivationScreenFrozen(pose.StateAfter);
            ObserveBodies(pose, frozen);
            _combatClock.Project(pose, _visual1?.AnimationSet.FighterId ?? "", _visual2?.AnimationSet.FighterId ?? "", frozen);
        }
        if (!_combatAudit) return;
        for (int seat = 0; seat < 2; seat++)
        {
            var state = frame.StateBefore;
            var sample = _combatClock.Sample(seat);
            GD.Print($"[CombatVisual] scope={frame.Scope} tick={frame.LogicFrame} state={frame.StateAfter.Frame} " +
                $"pose={_combatClock.Pose?.Frame} seat={seat} hp={frame.StateAfter.Fighter(seat).Health} " +
                $"hitpause={state.Fighter(seat).HitstopRemainingFrames} super={state.SuperPause.Frozen(seat)} " +
                $"system={state.ScriptedPause.IsActive} ko={frame.StateAfter.RoundOutro.IsActive} " +
                $"move={sample?.Rule.Move ?? "-"} age={sample?.Age ?? -1} " +
                $"reset={_combatClock.RecoveryController(seat)} ghosts={_afterimageLayer?.ActiveGhostCount ?? 0}");
        }
    }

    // Scrub or cancel a local render preview without replaying any cues.
    internal void PreviewPalette(int seat, PaletteSample? sample)
    {
        if (_combatClock == null || !_fxEnabled) return;
        TargetVisual(seat)?.Motion?.Clear();
        _combatClock.Preview(seat, sample);
        DrawCombatVisuals();
    }

    private void DrawCombatVisuals()
    {
        if (_combatClock == null || !_fxEnabled || _visualPlan == null) return;
        var style = _visualPlan.Direction;
        for (int seat = 0; seat < 2; seat++)
        {
            var sample = _combatClock.Sample(seat);
            var bounds = TargetVisual(seat)?.DrawPalette(sample);
            int ticks = seat == _combatClock.FocusSeat ? _combatClock.FocusTicks : 0;
            if (bounds == null || sample?.Rule.Flame == null && (ticks == 0 || !(style.Focus || style.Dim || style.Halo)))
            {
                _accents[seat]?.Hide();
                continue;
            }
            (_accents[seat] ??= new CombatAccent(this, _fx)).Draw(bounds.Value, sample, style, ticks,
                TargetVisual(seat)?.SpriteSource?.CanvasSprite);
        }
    }

    private bool ReplacesHitFlash(in PresentationFrame frame, FeedbackCue cue)
    {
        if (_visualPlan == null) return false;
        if (_visualPlan.Direction.ReduceFlashes) return true;
        foreach (var e in frame.Events)
            if (e.EventId == unchecked((int)cue.Identity) && e.Type is BattleEventType.Hit or BattleEventType.ProjectileHit &&
                TargetVisual(e.SourceFighterId) is { } source &&
                _visualPlan.Find(source.AnimationSet.FighterId, e) is { Time: > 0 })
                return true;
        return false;
    }
}
