using Godot;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.State;

namespace NewKOF;

public partial class BattleScene
{
    internal RollbackSession StartNetworkRound(int seat, int delay, int window, bool witness)
    {
        if (!witness)
            return _match.CurrentRound!.StartRollback(seat, delay, window);
        var simulation = new BattleCore.Simulation.BattleSimulation(CurrentDuelRoster!, StageRuntime!.Definition,
            playRoundEndOutro: true);
        return new RollbackSession(simulation, CurrentBattleState!, seat, delay, window, requirePeerHashes: true);
    }

    // Acceptance keeps an independent, prediction-free match. Players publish the locally
    // resolved step directly through BattleSession and still compare every confirmed hash.
    internal double CommitNetworkFrame(RollbackConfirmation confirmed, bool witness)
    {
        double witnessMs = 0;
        if (witness)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            CheckWitness(_match, confirmed);
            witnessMs = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        else if (!ReferenceEquals(_match.CurrentBattleState, confirmed.Step.State) || !_match.IsFrameSyncIntact)
            throw new InvalidOperationException("Missing local confirmation.");
        DrainPresentationFrames();
        SyncViewFromState();
        return witnessMs;
    }

    internal static void CheckWitness(MatchSession match, RollbackConfirmation confirmed)
    {
        if (match.CurrentBattleState?.Frame != confirmed.Frame || !match.State.IsRoundLive)
            throw new InvalidOperationException("Duplicate or missing presentation frame.");
        match.StepExact(1, _ => confirmed.Input);
        ulong hash = RollbackCheckpoint.ComputeHash(match.CurrentBattleState!);
        if (hash != confirmed.Hash ||
            !match.CurrentRound!.LastCommittedStep!.Events.SequenceEqual(confirmed.Step.Events))
            throw new InvalidDataException($"Offline divergence at {confirmed.Frame} ({hash:X16} vs {confirmed.Hash:X16}).");
    }

    private delegate void FrameObserver(in PresentationFrame frame);
    private delegate void PoseObserver(in PresentationFrame frame, bool paused);
    private delegate void CueObserver(FeedbackCue cue, in PresentationFrame frame);

    internal void PrepareNetworkPresentation()
    {
        static void Prepare(Delegate method) =>
            System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.Method.MethodHandle);
        Prepare((Action)DrainPresentationFrames);
        Prepare((FrameObserver)ApplySourceRoundFade);
        Prepare((FrameObserver)ApplySourceObjectSounds);
        Prepare((PoseObserver)ObserveConfirmedPose);
        Prepare((PoseObserver)ObserveBodies);
        Prepare((Action)ForkNetworkPoses);
        Prepare((Action<PresentationFrame>)ObserveNetworkPoses);
        Prepare((CueObserver)ApplyCue);
    }

    // Consume the existing pre-Ready simulation in order, including empty
    // frames. No scene-tree attachment, real feedback, audio or sprite writes.
    internal sealed class NetworkWarmup : IDisposable
    {
        private readonly BattleScene _scene;
        private readonly ThrowVisual _grab;
        private readonly FighterVisual?[] _bodies = new FighterVisual?[2];
        private readonly FeedbackDirector _feedback = new();
        private readonly PlayerCameraMotion _camera = new();
        private readonly ProjectileVisualLayer _projectiles = new();
        private readonly CombatFeedbackLayer _sparks = new();
        private bool _createdProjectile;
        private readonly (int?, int?, int, int, int, int) _before;

        private (int?, int?, int, int, int, int) LiveCounters() =>
            (_scene._visual1?.PoseLogicFrame, _scene._visual2?.PoseLogicFrame,
                _scene._frameBuffer.PendingCount, _scene._feedback.EmittedCount,
                _scene._feedback.SuppressedCount, _scene._fx.ActiveSparks);

        internal NetworkWarmup(BattleScene scene)
        {
            _scene = scene;
            _before = LiveCounters();
            _grab = scene._throwVisual.Fork();
            for (int i = 0; i < 2; i++)
                if (scene.TargetVisual(i) is { } source)
                    _bodies[i] = new FighterVisual(source, _grab);
        }

        internal void Observe(in PresentationFrame frame)
        {
            var state = frame.StateAfter;
            bool paused = _scene.MaxActivationScreenFrozen(state);
            _grab.Observe(state, frame.Events, _scene._activeRoster);
            for (int i = 0; i < 2; i++)
                _bodies[i]?.ObserveFrame(frame, i, !paused && _scene.ResolveGuardStance(frame, i),
                    paused, paused && _scene.HoldsMaxActivationPose(state.Fighter(i), i));

            // Never Apply the forked fighters. Only build the first projectile
            // on a detached layer with no references to either sprite source.
            _projectiles.Observe(frame, paused);
            if (!_createdProjectile && state.Projectiles.Count > 0)
            {
                _projectiles.Apply(state, null, null, Vector2.Zero);
                _createdProjectile = true;
            }
            foreach (var e in frame.Events)
            {
                if (!_feedback.TryConsume(frame.Scope, e, out var cue)) continue;
                var (color, size, shake) = CueStyle(cue, frame);
                if (size > 0)
                {
                    var (x, y) = FeedbackGeometry.Anchor(cue, frame);
                    _sparks.Spawn(cue, new Vector2((float)x, (float)y), color, size, state.Frame);
                    _sparks.Present(state.Frame, Vector2.Zero);
                }
                _camera.TriggerImpact(shake);
                if (cue.TargetFighterId is 0 or 1 && VisualFlash.IsImpact(cue.Kind) &&
                    !_scene.ReplacesHitFlash(frame, cue))
                    _bodies[cue.TargetFighterId]?.FlashUntil(state.Frame + 5);
            }
            _camera.TickImpact();
        }

        public void Dispose()
        {
            _sparks.Free();
            _projectiles.Free();
            if (LiveCounters() != _before)
                throw new InvalidOperationException("Warm-up changed live presentation.");
        }
    }

    internal void CenterNetworkCamera() => UpdateManagedCamera();

    private PredictedPoseTimeline? _poseTimeline;
    private ThrowVisual _predictedThrow = null!;
    private FighterVisual _predictedP1 = null!, _predictedP2 = null!;
    private int _drawnLogicFrame = -1, _drawnVisualFrame = -1;
    private string? _drawnP1, _drawnP2;

    internal string? NetworkClip(int seat) => seat == 0 ? _drawnP1 : _drawnP2;

    internal object NetworkPoseStats => new
    {
        Draws = _poseTimeline?.Draws ?? 0,
        SpeculativeDraws = _poseTimeline?.SpeculativeDraws ?? 0,
        MaxLead = _poseTimeline?.MaxLead ?? 0,
        ObservedSteps = _poseTimeline?.ObservedSteps ?? 0,
        Rebuilds = _poseTimeline?.Rebuilds ?? 0,
        LastLogicFrame = _drawnLogicFrame,
        LastVisualFrame = _drawnVisualFrame,
        P1Clip = _drawnP1, P2Clip = _drawnP2
    };

    private void ForkNetworkPoses()
    {
        _predictedThrow = _throwVisual.Fork();
        _predictedP1 = new FighterVisual(_visual1!, _predictedThrow);
        _predictedP2 = new FighterVisual(_visual2!, _predictedThrow);
    }

    private void ObserveNetworkPoses(PresentationFrame frame)
    {
        _predictedThrow.Observe(frame.StateAfter, frame.Events, _activeRoster);
        bool paused = MaxActivationScreenFrozen(frame.StateAfter);
        _predictedP1.ObserveFrame(frame, 0, !paused && ResolveGuardStance(frame, 0),
            paused, paused && HoldsMaxActivationPose(frame.StateAfter.Fighter(0), 0));
        _predictedP2.ObserveFrame(frame, 1, !paused && ResolveGuardStance(frame, 1),
            paused, paused && HoldsMaxActivationPose(frame.StateAfter.Fighter(1), 1));
    }

    // Use the same state for facing, movement, guard, animation and camera framing.
    // The confirmed pass alone owns HUD, result banners, hit flashes, audio and FX.
    internal void DrawNetworkMovement(RollbackSession session, double delta)
    {
        var prediction = session.CurrentState;
        _poseTimeline ??= new PredictedPoseTimeline(ForkNetworkPoses, ObserveNetworkPoses);
        bool speculative = _poseTimeline.Project(session, _match.State.RoundNumber);
        var first = speculative ? _predictedP1 : _visual1!;
        var second = speculative ? _predictedP2 : _visual2!;
        bool frozen = MaxActivationScreenFrozen(prediction);
        if (speculative)
        {
            Draw(_fighter1Node!, first, prediction.Fighter(0));
            Draw(_fighter2Node!, second, prediction.Fighter(1));
        }

        _drawnLogicFrame = prediction.Frame - 1;
        _drawnVisualFrame = first.PoseLogicFrame;
        _drawnP1 = first.CurrentClip;
        _drawnP2 = second.CurrentClip;
        if (_drawnLogicFrame != _drawnVisualFrame || _drawnLogicFrame != second.PoseLogicFrame)
            throw new InvalidOperationException("Network pose and movement frames diverged.");

        if (!frozen)
            UpdateManagedCamera(delta, snap: false, travel: (
                prediction.Fighter(0).PositionX.ToDouble(), prediction.Fighter(1).PositionX.ToDouble()));
        _stageVisual?.Advance(delta, frozen);

        void Draw(Node2D body, FighterVisual visual, FighterState fighter)
        {
            body.Position = new Vector2(_originX + (float)fighter.PositionX.ToDouble(),
                _groundY - (float)fighter.PositionY.ToDouble());
            visual.Apply(fighter, prediction.Frame, frozen, frozen && HoldsMaxActivationPose(fighter, fighter.Id));
        }
    }
}
