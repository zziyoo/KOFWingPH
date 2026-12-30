using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Presentation;

/// <summary>
/// Drives a disposable pose track from the corrected unconfirmed suffix. Never publishes
/// gameplay events or advances the simulation. Repainting a stalled frame costs no ticks.
/// </summary>
public sealed class PredictedPoseTimeline(Action forkConfirmed, Action<PresentationFrame> observePose)
{
    private BattleState? _head;
    public int Draws { get; private set; }
    public int SpeculativeDraws { get; private set; }
    public int MaxLead { get; private set; }
    public int ObservedSteps { get; private set; }
    public int Rebuilds { get; private set; }

    /// <returns>True when a speculative pose should be drawn over the confirmed pose.</returns>
    public bool Project(RollbackSession session, int round)
    {
        Draws++;
        int lead = session.NextFrame - session.ConfirmedState.Frame;
        if (lead == 0)
        {
            _head = null;
            return false;
        }

        MaxLead = Math.Max(MaxLead, lead);
        SpeculativeDraws++;
        // Step returns a fresh, immutable BattleState. Reference identity distinguishes
        // a replay at the SAME frame number from an unchanged prefix, even across rounds.
        var before = _head;
        if (before is null || before.Frame < session.ConfirmedState.Frame || before.Frame > session.NextFrame ||
            !ReferenceEquals(before, before.Frame == session.ConfirmedState.Frame
                ? session.ConfirmedState : session.SpeculativeStep(before.Frame - 1).State))
        {
            if (before is not null) Rebuilds++;
            forkConfirmed();
            before = session.ConfirmedState;
        }

        while (before.Frame < session.NextFrame)
        {
            var step = session.SpeculativeStep(before.Frame);
            // Only fighter poses may use speculative events. Keep effect anchors
            // and removal cues on the confirmed track, even during a corrected replay.
            observePose(new PresentationFrame(round, before.Frame, before, step.State, step.Events));
            ObservedSteps++;
            before = step.State;
        }
        _head = before;
        return true;
    }
}
