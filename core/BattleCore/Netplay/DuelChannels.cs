namespace NewKOF.BattleCore.Netplay;

/// <summary>
/// Connection totals at the application boundary. No packet is dropped, ordered or
/// acknowledged here. ENet retries and UDP datagram losses are not observable at this layer.
/// </summary>
public sealed class DuelDelivery
{
    // Remain within the same live interval as RollbackSession. A very old copy must not
    // evict a newer stamp. Frame + 1 reserves zero for "not seen in this round".
    private const int Capacity = RollbackSession.History + RollbackSession.MaxLead + 1;
    private readonly int[] _inputs = new int[Capacity], _bundles = new int[Capacity];
    private int _sampleCount, _highestBundle = -1, _repairs;
    private long _repairAgeMs;

    public int FreshInputs { get; private set; }
    public int CopyFirst { get; private set; }
    public int RepairFirst { get; private set; }
    public int DuplicateInputs { get; private set; }
    public int DuplicateRepairs { get; private set; }
    public int ExpiredInputs { get; private set; }
    public int LateInputs { get; private set; }
    public int MaxLateFrames { get; private set; }
    public int MaxHashLagFrames { get; private set; }
    public int OutOfOrderBundles { get; private set; }
    public int DuplicateBundles { get; private set; }
    public int MaxReorderFrames { get; private set; }
    public int MaxPendingRepairs { get; private set; }
    public int MaxRepairBurst { get; private set; }
    public long RepairAgeMaxMs { get; private set; }
    public double RepairAgeMeanMs => _repairs == 0 ? 0 : (double)_repairAgeMs / _repairs;

    internal void Open()
    {
        Array.Clear(_inputs);
        Array.Clear(_bundles);
        _sampleCount = 0;
        _highestBundle = -1;
    }

    internal void Sent(int sampled, int pending)
    {
        _sampleCount = Math.Max(_sampleCount, sampled);
        MaxPendingRepairs = Math.Max(MaxPendingRepairs, pending);
    }

    internal void Repaired(long ageMs, int burst)
    {
        _repairs++;
        _repairAgeMs += ageMs;
        RepairAgeMaxMs = Math.Max(RepairAgeMaxMs, ageMs);
        MaxRepairBurst = Math.Max(MaxRepairBurst, burst);
    }

    internal void Hash(int frame) =>
        MaxHashLagFrames = Math.Max(MaxHashLagFrames, _sampleCount - 1 - frame);

    private bool Live(int frame) => frame >= 0 && frame >= _sampleCount - RollbackSession.History &&
        frame <= _sampleCount + RollbackSession.MaxLead;

    private static bool Repeated(int[] stamps, int frame)
    {
        ref int stamp = ref stamps[frame % Capacity];
        if (stamp == frame + 1) return true;
        stamp = frame + 1;
        return false;
    }

    internal void Bundle(int frame)
    {
        if (!Live(frame)) return;
        if (Repeated(_bundles, frame)) { DuplicateBundles++; return; }
        if (frame < _highestBundle)
        {
            OutOfOrderBundles++;
            MaxReorderFrames = Math.Max(MaxReorderFrames, _highestBundle - frame);
        }
        else _highestBundle = frame;
    }

    internal void Input(int frame, bool copy, bool repair)
    {
        if (!Live(frame)) { ExpiredInputs++; return; }
        if (Repeated(_inputs, frame))
        {
            DuplicateInputs++;
            if (repair) DuplicateRepairs++;
            return;
        }
        FreshInputs++;
        if (copy) CopyFirst++;
        if (repair) RepairFirst++;
        if (frame < _sampleCount)
        {
            LateInputs++;
            MaxLateFrames = Math.Max(MaxLateFrames, _sampleCount - frame);
        }
    }
}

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
    private DuelVerification? _verification;
    public int VerifiedHashFrame => _verification?.VerifiedFrame ?? -1;
    public int ReliableHashFrame => _verification?.ReliableFrame ?? -1;
    private int _round, _delay, _pairedSpan, _nextInput, _nextRepair;
    private bool _opened, _sealed, _retriedAtRest;
    private int _unacknowledged, _lastRefresh, _sweep, _copyEnd;
    private long _refreshAt, _oldestRetryAt;
    public int RefreshSent { get; private set; }

    /// <summary>Optional adapter hint for the last frame of a priority bundle.
    /// A veto keeps the regular refresh and saves the one turn for later.
    /// This is never a receipt and cannot suppress a packet.</summary>
    public Func<int, bool>? CanPrioritizeRefresh { get; init; }

    /// <summary>Optional adapter hint for ongoing sampling. Offer the earliest
    /// outstanding block only when all of its prior covers were retired locally.
    /// Arguments are the two candidate end frames, priority and regular.</summary>
    public Func<int, int, bool>? RecoverRetiredRefresh { get; init; }

    public DuelTransport Transport { get; }
    public DuelDelivery Delivery { get; } = new();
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

    /// <summary>Bind a live room to its confirmation clock when emitting Open.</summary>
    public void OpenRound(DuelPacket opening, RollbackSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (opening.Op != DuelOp.Open || session.NextFrame != 0 || session.InputDelay != _delay)
            throw new InvalidOperationException("Expected a fresh round with the negotiated delay.");
        Send(opening, 0);
        _verification = new DuelVerification(_round, session, _send);
    }

    public void Send(DuelPacket message, long nowMs)
    {
        switch (message.Op)
        {
            case DuelOp.Hello:
                if (message.Transport != Transport) throw new InvalidOperationException("Local transport mismatch.");
                _delay = message.Delay;
                _pairedSpan = 2 * (message.Window + _delay);
                break;
            case DuelOp.Open:
                if (message.Round != _round + 1 || message.Round > DuelPacket.MaxRound)
                    throw new InvalidOperationException("Round numbers must increase without reuse.");
                _verification = null;
                _round = message.Round;
                _nextInput = _nextRepair = _unacknowledged = _delay;
                _lastRefresh = _sweep = -1;
                _copyEnd = _delay + 1;
                _refreshAt = _oldestRetryAt = 0;
                _opened = _sealed = _retriedAtRest = false;
                _early.Clear();
                Delivery.Open();
                break;
            case DuelOp.Hash:
                _verification?.Sent(message);
                break;
            case DuelOp.HashCopy:
            case DuelOp.HashRequest:
                throw new InvalidOperationException("Only the transport may request or copy hashes.");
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
        if (message.Op == DuelOp.Input) Delivery.Sent(message.Frame - _delay + 1, 0);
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

        SendHistory(frame);
        Delivery.Sent(_nextInput - _delay, _nextInput - _nextRepair);
    }

    private void SendHistory(int frame)
    {
        ulong bits = 0;
        for (int age = 0; age < DuelPacket.BundleSize && frame - age >= _delay; age++)
            bits |= (ulong)_samples[(frame - age) % _samples.Length].Bits << (age * 16);
        _send(Inputs, new(DuelOp.InputBundle, _round, frame, bits));
        UnreliableSent++;
    }

    // The four copies in consecutive bundles can all disappear in one burst.
    // Interleave older four-frame blocks on the same unsequenced channel. At a
    // standstill sweep outstanding samples newest first, without waiting for an
    // ordered hash or moving the reliable fallback cursor. At most one per flush.
    private void Refresh(long nowMs)
    {
        int newest = _nextInput - 1;
        if (newest < _unacknowledged) return;
        // A reliable repair may already have left the ring. Never read an
        // overwritten slot, including the oldest of the four bundled values.
        int oldestEnd = Math.Max(_unacknowledged,
            _nextInput - _samples.Length + DuelPacket.BundleSize - 1);
        bool advanced = newest != _lastRefresh;
        if (advanced)
        {
            _lastRefresh = newest;
            _retriedAtRest = false;
            _refreshAt = nowMs + 25;
            _sweep = newest;
        }

        // A slow draw can put six inputs in one flush, followed immediately by
        // four more. Advance a cursor over the actual history, never over the
        // parity of the last sampled frame. Skip ACKed or overwritten blocks.
        if (_copyEnd < oldestEnd) _copyEnd += (oldestEnd - _copyEnd + 1) / 2 * 2;
        bool interleave = _copyEnd <= newest - DuelPacket.BundleSize &&
            nowMs - _samples[_copyEnd % _samples.Length].SentAt >= 32;
        bool retry = newest - _unacknowledged >= 2 * DuelPacket.BundleSize &&
            nowMs >= _oldestRetryAt && _unacknowledged >= _nextInput - _samples.Length;
        // Lend at most one already-due refresh per stop. An interleave
        // that has passed the oldest gap cannot cover it again. Measure
        // the stop from sampling, not the sliding idle sweep deadline.
        bool stopped = !advanced && retry && !_retriedAtRest;
        bool lendCopy = stopped && interleave &&
            _copyEnd >= _unacknowledged + DuelPacket.BundleSize &&
            nowMs - _samples[newest % _samples.Length].SentAt >= 25;

        // If we sampled N times, we needed their inputs through N-W-1.
        // They have thus sampled at least N-W-D times and needed our
        // inputs through N-2W-D-1. With _nextInput=N+D, both windows
        // can be full at the gap below, even if hashes still lag behind.
        // Reorder a sweep only while its next block is well ahead of
        // this gap. This bound is never an ACK or a reason to skip work.
        int gap = _nextInput - _pairedSpan;
        bool lendSweep = stopped && !interleave && nowMs >= _refreshAt &&
            gap >= _unacknowledged && _sweep >= gap + 2 * DuelPacket.BundleSize - 1;
        int retryEnd = (lendSweep ? gap : _unacknowledged) + DuelPacket.BundleSize - 1;
        bool atRest = (lendCopy || lendSweep) && CanPrioritizeRefresh?.Invoke(retryEnd) != false;
        // While still advancing we can pass an entire hole without any
        // copy reaching the wire. Borrow a due interleave only while the
        // gap is possible, before reliable repair and on the same cooldown.
        // Keep the displaced cursor for the next turn. No receipt is inferred.
        bool restore = advanced && interleave && retry && _copyEnd > retryEnd &&
            _unacknowledged >= gap && _nextRepair == _unacknowledged &&
            RecoverRetiredRefresh?.Invoke(retryEnd, _copyEnd) == true;
        if (interleave && !atRest && !restore)
        {
            SendHistory(_copyEnd);
            _copyEnd += 2;
            _refreshAt = nowMs + 25;
        }
        else if (atRest || (advanced && retry))
        {
            _retriedAtRest = atRest;
            _refreshAt = nowMs + 25;
            SendHistory(retryEnd);
            _oldestRetryAt = nowMs + 1000L * DuelPacket.BundleSize / BattleCoreInfo.LogicFrameRate;
        }
        else
        {
            if (advanced || nowMs < _refreshAt) return;
            _refreshAt = nowMs + 25;
            if (_sweep < oldestEnd) _sweep = newest;
            SendHistory(_sweep);
            _sweep -= DuelPacket.BundleSize;
        }
        RefreshSent++;
    }

    /// <summary>Run even if the prediction window is exhausted or a speculative KO stops sampling.
    /// A peer's confirmed hash acknowledges both actual inputs through that frame. Once handed
    /// to reliable ENet a repair needs no further application-level retransmissions.</summary>
    public void Repair(long nowMs, double rttMs)
    {
        if (Transport != DuelTransport.Redundant || !_opened || _sealed) return;
        if (_verification != null)
        {
            // A contiguous *matched* digest proves receipt of the input just
            // like its original. Never ACK a request or an unchecked copy.
            Acknowledge(_verification.VerifiedFrame);
            _verification.Flush(nowMs);
        }
        Refresh(nowMs);
        // A peer cannot confirm frame f until its own delayed timeline reaches f.
        double timeout = Math.Clamp(2 * rttMs + 40, 110, 500)
            + _delay * 1000.0 / BattleCoreInfo.LogicFrameRate;
        for (int n = 0; n < 8 && _nextRepair < _nextInput; n++)
        {
            Sample sample = _samples[_nextRepair % _samples.Length];
            if (nowMs - sample.SentAt < timeout) break;
            _send(Control, new(DuelOp.Input, _round, _nextRepair++, sample.Bits));
            RepairsSent++;
            Delivery.Repaired(nowMs - sample.SentAt, n + 1);
        }
    }

    private void Acknowledge(int frame)
    {
        if (frame >= _nextInput) return;
        _nextRepair = Math.Max(_nextRepair, frame + 1);
        _unacknowledged = Math.Max(_unacknowledged, frame + 1);
    }

    public bool Receive(int channel, DuelPacket message, Func<DuelPacket, bool> deliver)
    {
        if (message.Op is DuelOp.HashRequest or DuelOp.HashCopy)
        {
            if (Transport != DuelTransport.Redundant || channel != Inputs)
                throw new InvalidDataException("Unexpected verification channel.");
            if (message.Round < _round || message.Round == _round && _sealed) return true;
            if (message.Round != _round || message.Frame < 0 ||
                message.Frame > _nextInput - _delay + RollbackSession.MaxLead)
                throw new InvalidDataException("Invalid verification round or frame.");
            if (!_opened) return true;
            if (_verification == null) throw new InvalidDataException("No active verification stream.");
            return _verification.Receive(message, deliver);
        }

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
            Delivery.Bundle(message.Frame);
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

        if (message.Op == DuelOp.Hash) _verification?.Original(message);
        if (Transport == DuelTransport.Redundant)
        {
            if (message.Op == DuelOp.Input) RepairsReceived++;
            if (message.Op == DuelOp.Hash && message.Round == _round) Acknowledge(message.Frame);
        }
        if (message.Round == _round)
        {
            if (message.Op == DuelOp.Input)
                Delivery.Input(message.Frame, copy: false, repair: Transport == DuelTransport.Redundant);
            if (message.Op == DuelOp.Hash) Delivery.Hash(message.Frame);
        }
        return deliver(message);
    }

    private bool DeliverBundle(DuelPacket bundle, Func<DuelPacket, bool> deliver)
    {
        // Older first, so a recovered gap is settled before any subsequent prediction.
        for (int age = Math.Min(DuelPacket.BundleSize - 1, bundle.Frame - _delay); age >= 0; age--)
        {
            ushort bits = (ushort)(bundle.Value >> (age * 16));
            Delivery.Input(bundle.Frame - age, copy: age > 0, repair: false);
            if (!deliver(new(DuelOp.Input, bundle.Round, bundle.Frame - age, bits))) return false;
        }
        return true;
    }
}
