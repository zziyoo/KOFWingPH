namespace NewKOF.BattleCore.Netplay;

/// <summary>
/// Application messages enter as single-frame inputs in either mode. The ENet adapter sends
/// channel 0 reliably and channel 1 unsequenced. No clocks or packet ordering enter Core state.
/// </summary>
public sealed class DuelChannels
{
    public const int Control = 0;
    public const int Inputs = 1;
    private readonly Action<int, DuelPacket> _send;
    private readonly record struct Sample(ushort Bits, long SentAt);
    // The live room stops sampling when 128 consecutive hashes are missing. Delay adds
    // at most eight further sampled inputs. Keep the last three even after acknowledgment.
    private readonly Sample[] _samples = new Sample[RollbackSession.History + RollbackSession.MaxInputDelay];
    private readonly SortedDictionary<int, DuelPacket> _early = new();
    private int _round, _delay, _nextInput, _nextRepair;
    private bool _opened, _sealed;

    public DuelTransport Transport { get; }
    public int UnreliableSent { get; private set; }
    public int RepairsSent { get; private set; }
    public int RepairsReceived { get; private set; }
    public int RedundantReceived { get; private set; }
    public int StaleBundles { get; private set; }
    public int BufferedBundles { get; private set; }

    public DuelChannels(DuelTransport transport, Action<int, DuelPacket> send)
    {
        if (!Enum.IsDefined(transport)) throw new ArgumentOutOfRangeException(nameof(transport));
        ArgumentNullException.ThrowIfNull(send);
        Transport = transport;
        _send = send;
    }

    public void Send(DuelPacket message, long nowMs)
    {
        switch (message.Op)
        {
            case DuelOp.Hello:
                if (message.Transport != Transport) throw new InvalidOperationException("Local transport mismatch.");
                _delay = message.Delay;
                break;
            case DuelOp.Open:
                if (message.Round != _round + 1 || message.Round > DuelPacket.MaxRound)
                    throw new InvalidOperationException("Round numbers must increase without reuse.");
                _round = message.Round;
                _nextInput = _nextRepair = _delay;
                _opened = _sealed = false;
                _early.Clear();
                break;
            case DuelOp.Seal:
                _sealed = true;
                break;
            case DuelOp.Input when Transport == DuelTransport.Redundant:
                SendBundle(message, nowMs);
                return;
            case DuelOp.InputBundle:
                throw new InvalidOperationException("Only the transport constructs bundles.");
        }
        _send(Control, message);
    }

    private void SendBundle(DuelPacket message, long nowMs)
    {
        int frame = message.Frame;
        if (!_opened || _sealed || message.Round != _round || frame < _delay ||
            frame > RollbackSession.MaxFrame || message.Value > (ushort)RollbackSession.AllowedInputs)
            throw new InvalidOperationException("Invalid outgoing input.");

        if (frame == _nextInput)
        {
            if (_nextInput - _nextRepair >= _samples.Length)
                throw new InvalidOperationException("Unsent repair would be overwritten.");
            _samples[frame % _samples.Length] = new Sample((ushort)message.Value, nowMs);
            _nextInput++;
        }
        else if (frame != _nextInput - 1 || _samples[frame % _samples.Length].Bits != message.Value)
            throw new InvalidOperationException("Non-contiguous or conflicting outgoing input.");

        ulong bits = 0;
        for (int age = 0; age < DuelPacket.BundleSize && frame - age >= _delay; age++)
            bits |= (ulong)_samples[(frame - age) % _samples.Length].Bits << (age * 16);
        _send(Inputs, new(DuelOp.InputBundle, _round, frame, bits));
        UnreliableSent++;
    }

    /// <summary>Run even if the prediction window is exhausted or a speculative KO stops sampling.
    /// A peer's confirmed hash acknowledges both actual inputs through that frame. Once handed
    /// to reliable ENet a repair needs no further application-level retransmissions.</summary>
    public void Repair(long nowMs, double rttMs)
    {
        if (Transport != DuelTransport.Redundant || !_opened || _sealed) return;
        // A peer cannot confirm frame f until its own delayed timeline reaches f.
        double timeout = Math.Clamp(2 * rttMs + 40, 110, 500)
            + _delay * 1000.0 / BattleCoreInfo.LogicFrameRate;
        for (int n = 0; n < 8 && _nextRepair < _nextInput; n++)
        {
            Sample sample = _samples[_nextRepair % _samples.Length];
            if (nowMs - sample.SentAt < timeout) break;
            _send(Control, new(DuelOp.Input, _round, _nextRepair++, sample.Bits));
            RepairsSent++;
        }
    }

    public bool Receive(int channel, DuelPacket message, Func<DuelPacket, bool> deliver)
    {
        if (message.Op == DuelOp.InputBundle)
        {
            if (Transport != DuelTransport.Redundant || channel != Inputs)
                throw new InvalidDataException("Unexpected input channel.");
            if (message.Round < _round || (message.Round == _round && _sealed))
            {
                StaleBundles++;
                return true;
            }
            if (message.Round != _round || message.Frame < _delay ||
                message.Frame > _nextInput - _delay + RollbackSession.MaxLead)
                throw new InvalidDataException("Unexpected round or out-of-range frame.");
            int available = message.Frame - _delay + 1;
            if (available < DuelPacket.BundleSize && message.Value >> (16 * available) != 0)
                throw new InvalidDataException("Non-neutral input before the delay prefix.");
            RedundantReceived++;
            if (_opened) return DeliverBundle(message, deliver);

            // A channel-1 datagram may overtake this round's reliable Open. The frame bound
            // above limits this ordered stash to at most MaxLead + 1 distinct bundles.
            if (_early.TryGetValue(message.Frame, out var previous) && previous != message)
                throw new InvalidDataException("Conflicting early input bundle.");
            _early[message.Frame] = message;
            BufferedBundles++;
            return true;
        }

        if (channel != Control) throw new InvalidDataException("Unexpected control channel.");
        if (message.Op == DuelOp.Hello && message.Transport != Transport)
            throw new InvalidDataException("Incompatible transport mode.");
        if (message.Op == DuelOp.Open)
        {
            if (_opened || message.Round != _round) throw new InvalidDataException("Unexpected round opening.");
            if (!deliver(message)) return false;
            _opened = true;
            foreach (var pending in _early.Values)
                if (!DeliverBundle(pending, deliver)) return false;
            _early.Clear();
            return true;
        }

        if (Transport == DuelTransport.Redundant)
        {
            if (message.Op == DuelOp.Input) RepairsReceived++;
            if (message.Op == DuelOp.Hash && message.Round == _round && message.Frame < _nextInput)
                _nextRepair = Math.Max(_nextRepair, message.Frame + 1);
        }
        return deliver(message);
    }

    private bool DeliverBundle(DuelPacket bundle, Func<DuelPacket, bool> deliver)
    {
        // Older first, so a recovered gap is settled before any subsequent prediction.
        for (int age = Math.Min(DuelPacket.BundleSize - 1, bundle.Frame - _delay); age >= 0; age--)
        {
            ushort bits = (ushort)(bundle.Value >> (age * 16));
            if (!deliver(new(DuelOp.Input, bundle.Round, bundle.Frame - age, bits))) return false;
        }
        return true;
    }
}
