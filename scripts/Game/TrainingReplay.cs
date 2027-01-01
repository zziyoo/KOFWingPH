using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.Game;

internal readonly record struct TrainingReplayEntry(
    PresentationFrame Frame, FrameInput Input, MeterFrame Meter, int? AdvantageP1);

/// <summary>
/// One local practice round. Each committed, immutable StateBefore is a seek point.
/// Only the effective inputs cross into replay, never the live input buffer, AI or recorder.
/// </summary>
internal sealed class TrainingReplay(FightRoster roster, StageDefinition stage,
    SourceMatchContext context, bool playRoundEndOutro = true)
{
    internal const int Capacity = 600;
    private readonly Sample[] _samples = new Sample[Capacity];
    private int _next;
    private int? _requestedP1, _requestedP2;

    private readonly record struct Sample(TrainingReplayEntry Entry, bool PreventKo,
        int HealthRegen, int PowerRegen, bool InfinitePower, int? P1, int? P2);

    internal int Count { get; private set; }
    internal BattleSession? LastVerifiedSession { get; private set; }
    internal TrainingReplayEntry this[int index] => _samples[Slot(index)].Entry;

    private int Slot(int index) => index >= 0 && index < Count
        ? (_next + Capacity - Count + index) % Capacity
        : throw new ArgumentOutOfRangeException(nameof(index));

    internal void Reset()
    {
        Array.Clear(_samples);
        _next = Count = 0;
        LastVerifiedSession = null;
        // ResetTrainingState keeps the same TrainingRules. ResetStats there also
        // leaves power requests pending until the next ordinary settlement.
    }

    internal void RequestPower(int? p1, int? p2)
    {
        _requestedP1 = p1 ?? _requestedP1;
        _requestedP2 = p2 ?? _requestedP2;
    }

    internal void Observe(PresentationFrame frame, FrameInput input, TrainingRules rules,
        MeterFrame meter, int? advantageP1)
    {
        if (Count > 0)
        {
            var previous = this[Count - 1].Frame;
            if (ReferenceEquals(previous.StateAfter, frame.StateAfter)) return;
            if (previous.Scope != frame.Scope || previous.LogicFrame + 1 != frame.LogicFrame ||
                !ReferenceEquals(previous.StateAfter, frame.StateBefore))
                Reset();
        }

        LastVerifiedSession = null;
        // Decline an unpaired observation instead of attaching another tick's input or meter.
        if (frame.Scope != context.RoundNumber || input.Frame != frame.LogicFrame || meter.Frame != frame.LogicFrame)
            Reset();
        else
        {
            _samples[_next] = new Sample(new TrainingReplayEntry(frame, input, meter, advantageP1),
                rules.PreventKnockout, rules.HealthRecoveryPerFrame, rules.PowerRecoveryPerFrame,
                rules.InfinitePower, _requestedP1, _requestedP2);
            _next = (_next + 1) % Capacity;
            Count = Math.Min(Capacity, Count + 1);
        }

        // StepCore returns before TryTakePowerRequest on a scripted stop or a
        // MAX cut-in. Hitstop and SuperPause still run ordinary settlement.
        if ((_requestedP1.HasValue || _requestedP2.HasValue) &&
            !frame.StateBefore.ScriptedPause.IsActive &&
            !BattleSimulation.IsMaxActivationScreenFrozen(roster, frame.StateAfter))
            _requestedP1 = _requestedP2 = null;
    }

    // Count the meter cells actually seen through this instant. An interrupted move,
    // an exhausted hit group or a freeze must not be replaced with authored totals.
    internal (int Startup, int Active, int Recovery)? ObservedMove(int index, int seat)
    {
        var actor = this[index].Frame.StateAfter.Fighter(seat);
        int begin = actor.MoveStartedFrame - this[0].Frame.LogicFrame;
        if (!actor.IsInMove || begin < 0 || begin > index) return null;
        int startup = 0, active = 0, recovery = 0;
        for (int i = begin; i <= index; i++)
        {
            var entry = this[i];
            var step = entry.Frame.StateAfter.Fighter(seat);
            if (step.MoveId != actor.MoveId || step.MoveStartedFrame != actor.MoveStartedFrame) return null;
            var cell = entry.Meter.Side(seat);
            if (cell.Frozen) continue;
            switch (cell.Phase)
            {
                case MeterPhase.Startup: startup++; break;
                case MeterPhase.Active: active++; break;
                case MeterPhase.Recovery: recovery++; break;
            }
        }
        return (startup, active, recovery);
    }

    internal bool TryReplay(int index, out PresentationFrame frame)
    {
        frame = default;
        LastVerifiedSession = null;
        if (index < 0 || index >= Count) return false;

        var sample = _samples[Slot(index)];
        var original = sample.Entry.Frame;
        var rules = new TrainingRules
        {
            PreventKnockout = sample.PreventKo,
            HealthRecoveryPerFrame = sample.HealthRegen,
            PowerRecoveryPerFrame = sample.PowerRegen,
            InfinitePower = sample.InfinitePower
        };
        rules.RequestPower(sample.P1, sample.P2);
        try
        {
            var simulation = new BattleSimulation(roster, stage, rules, playRoundEndOutro,
                winnerRoundNumber: context.RoundNumber, sourceMatch: context);
            var session = new BattleSession(original.StateBefore, simulation: simulation);
            session.StepExact(1, _ => sample.Entry.Input);
            var step = session.LastCommittedStep!;
            if (!step.Events.SequenceEqual(original.Events) ||
                !step.EventAnchors.SequenceEqual(original.EventAnchors) ||
                !step.ObjectContacts.SequenceEqual(original.ObjectContacts) ||
                !BattleCheckpoint.Write(step.State).AsSpan().SequenceEqual(BattleCheckpoint.Write(original.StateAfter)))
                return false;

            frame = new PresentationFrame(original.Scope, original.LogicFrame, original.StateBefore,
                step.State, step.Events, step.EventAnchors, step.ObjectContacts);
            LastVerifiedSession = session;
            return true;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or
            NotSupportedException or System.Text.Json.JsonException or OverflowException)
        {
            // Incompatible state or checkpoint. Never present the live session as a replay.
            return false;
        }
    }
}
