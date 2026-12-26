using Godot;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.State;

namespace NewKOF;

public partial class BattleScene
{
    // The ordinary managed match is a second, prediction-free witness. It alone owns
    // scoring, meter carry and the presentation queue. Replay never enters this adapter.
    internal void CommitNetworkFrame(RollbackConfirmation confirmed)
    {
        if (_match.CurrentBattleState?.Frame != confirmed.Frame || !_match.State.IsRoundLive)
            throw new InvalidOperationException("Duplicate or missing presentation frame.");
        _match.StepExact(1, _ => confirmed.Input);
        ulong hash = BattleCheckpoint.ComputeHash(_match.CurrentBattleState!);
        if (hash != confirmed.Hash)
            throw new InvalidDataException($"Offline divergence at {confirmed.Frame} ({hash:X16} vs {confirmed.Hash:X16}).");
        DrainPresentationFrames();
        SyncViewFromState();
    }

    internal void CenterNetworkCamera() => UpdateManagedCamera();

    // Predict movement without triggering sprite captures, sounds, shake or event clocks.
    // Keep animation, effects and camera tracking on the confirmed timeline.
    internal void DrawNetworkMovement(BattleState prediction, double delta)
    {
        if (!MaxActivationScreenFrozen(CurrentBattleState))
            UpdateManagedCamera(delta, snap: false);
        _stageVisual?.Advance(delta, MaxActivationScreenFrozen(CurrentBattleState));
        PositionBody(_fighter1Node!, prediction.Fighter(0));
        PositionBody(_fighter2Node!, prediction.Fighter(1));

        void PositionBody(Node2D body, FighterState fighter)
        {
            body.Position = new Vector2(_originX + (float)fighter.PositionX.ToDouble() + _shakeOffset.X,
                _groundY - (float)fighter.PositionY.ToDouble() + _shakeOffset.Y);
        }
    }
}
