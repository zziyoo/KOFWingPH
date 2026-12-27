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

    private void ClearCombatVisuals(bool reset)
    {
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
        if (!_combatClock.Confirm(frame)) return;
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
