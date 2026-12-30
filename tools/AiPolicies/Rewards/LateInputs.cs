using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.AiPolicies.ReflectionStudy;

namespace NewKOF.AiPolicies;

// Offline fixture only. Inputs already have their logical frame numbers.
internal static class LateInputs
{
    internal const int Window = 8;

    internal static (Trial Corrected, int Replayed, int Duplicates) Exercise(
        Trial truth, int firstLate, int remoteSeat)
    {
        if ((uint)firstLate >= truth.Frames.Count) throw new ArgumentOutOfRangeException(nameof(firstLate));
        var round = new Round(truth.Roster, truth.Frames[0].Before, remoteSeat);
        int end = firstLate;
        for (int i = 0; i < truth.Frames.Count; i++)
        {
            if (i == firstLate)
            {
                // Only local samples can enter the speculative suffix.
                while (end < truth.Frames.Count && end - firstLate < Window && !round.Latest.Round.IsFinished)
                {
                    round.Predict(truth.Frames[end].Step.Input.ForPlayer(1 - remoteSeat));
                    end++;
                }
            }
            var input = truth.Frames[i].Step.Input;
            round.Confirm(input);
            if (i >= firstLate && i < end) round.Confirm(input);
        }

        var corrected = round.Finish();
        if (corrected.Frames.Count != truth.Frames.Count) throw new InvalidDataException("Incomplete late replay.");
        for (int i = 0; i < corrected.Frames.Count; i++)
        {
            var (before, step) = corrected.Frames[i];
            var expected = truth.Frames[i];
            if (expected.Step.FrameBefore != i || expected.Step.FrameAfter != i + 1 ||
                !BattleCheckpoint.Write(before).AsSpan().SequenceEqual(BattleCheckpoint.Write(expected.Before)) ||
                !step.Contacts.SequenceEqual(expected.Step.Contacts) ||
                !step.ObjectContacts.SequenceEqual(expected.Step.ObjectContacts) ||
                !step.TargetAcquisitions.SequenceEqual(expected.Step.TargetAcquisitions))
                throw new InvalidDataException($"Late replay diverged at F{i}.");
            CreditAudit.CheckShadow(expected.Step, step);
        }
        return (corrected, round.Replayed, round.Duplicates);
    }

    internal sealed class Round
    {
        private readonly FightRoster _roster;
        private readonly int _remoteSeat;
        private readonly List<Frame> _confirmed = [];
        private readonly Queue<Frame> _pending = new();
        // A speculative KO can truncate the simulation ahead of already sampled local inputs.
        private readonly Queue<InputBits> _local = new();
        private BattleSimulation _simulation;

        internal BattleState Latest { get; private set; }
        internal int ConfirmedCount => _confirmed.Count;
        internal int Replayed { get; private set; }
        internal int Duplicates { get; private set; }

        internal Round(FightRoster roster, BattleState initial, int remoteSeat)
        {
            if (remoteSeat is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(remoteSeat));
            if (initial.Frame != 0 || initial.Round.IsFinished)
                throw new InvalidDataException("Late replay requires a fresh round.");
            _roster = roster;
            _remoteSeat = remoteSeat;
            _simulation = new BattleSimulation(roster);
            Latest = BattleCheckpoint.Read(BattleCheckpoint.Write(initial));
        }

        private Frame Step(FrameInput input)
        {
            if (Latest.Round.IsFinished || input.Frame != Latest.Frame)
                throw new InvalidDataException("Step outside the live sequence.");
            var frame = new Frame(Latest, _simulation.Step(Latest, input));
            Latest = frame.Step.State;
            return frame;
        }

        private FrameInput NeutralRemote(InputBits local) => _remoteSeat == 1
            ? new(Latest.Frame, local, InputBits.None)
            : new(Latest.Frame, InputBits.None, local);

        internal void Predict(InputBits local)
        {
            if (_local.Count >= Window) throw new InvalidDataException("Prediction window exhausted.");
            _pending.Enqueue(Step(NeutralRemote(local)));
            _local.Enqueue(local);
        }

        internal void Confirm(FrameInput input)
        {
            if (input.Frame < 0 || input.Frame > ConfirmedCount)
                throw new InvalidDataException("Out-of-order confirmation.");
            if (input.Frame < ConfirmedCount)
            {
                if (input != _confirmed[input.Frame].Step.Input)
                    throw new InvalidDataException("Conflicting confirmation.");
                Duplicates++;
                return;
            }
            if (_pending.Count == 0)
            {
                _confirmed.Add(Step(input));
                return;
            }
            if (input.ForPlayer(1 - _remoteSeat) != _local.Peek())
                throw new InvalidDataException("Confirmation changed a local sample.");
            if (input != _pending.Peek().Step.Input)
            {
                // Replace only the unconfirmed suffix. Unseen remote frames remain neutral.
                Latest = BattleCheckpoint.Read(BattleCheckpoint.Write(_pending.Peek().Before));
                _simulation = new BattleSimulation(_roster);
                _pending.Clear();
                foreach (var local in _local)
                {
                    if (Latest.Round.IsFinished) break;
                    _pending.Enqueue(Step(Latest.Frame == input.Frame ? input : NeutralRemote(local)));
                    Replayed++;
                }
            }
            var confirmed = _pending.Dequeue();
            _local.Dequeue();
            _confirmed.Add(confirmed);
            if (confirmed.Step.State.Round.IsFinished) _local.Clear();
        }

        internal Trial Finish()
        {
            if (_local.Count != 0 || _pending.Count != 0)
                throw new InvalidDataException("Unconfirmed prediction cannot enter the ledger.");
            return new(_roster, [.. _confirmed]);
        }
    }
}
