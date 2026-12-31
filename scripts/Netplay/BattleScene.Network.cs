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

    internal void PrepareNetworkPresentation(PresentationFrame first)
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

        // Preparing Drain does not compile the nested projection, LINQ and
        // animation clocks. Observe one scratch frame on independent clocks.
        // Never Apply a fork: its render nodes are shared with the live scene.
        var grab = _throwVisual.Fork();
        grab.Observe(first.StateAfter, first.Events, _activeRoster);
        if (_visual1 != null) new FighterVisual(_visual1, grab).ObserveFrame(first, 0, ResolveGuardStance(first, 0));
        if (_visual2 != null) new FighterVisual(_visual2, grab).ObserveFrame(first, 1, ResolveGuardStance(first, 1));
        var projectiles = new ProjectileVisualLayer();
        try { projectiles.Observe(first, maxFrozen: false); }
        finally { projectiles.Free(); }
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
