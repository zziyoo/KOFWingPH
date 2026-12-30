namespace NewKOF.BattleCore.Netplay;

/// <summary>
/// Recover a stalled ordered Hash stream, one round at a time. A requested
/// copy is the exact original ulong, submitted through the same Hash callback.
/// This transport never advances the simulation or confirms an input.
/// </summary>
internal sealed class DuelVerification(int round, RollbackSession session, Action<int, DuelPacket> send)
{
    private const int Capacity = RollbackSession.History;
    private const int Batch = 16;
    private const int IntervalMs = 100;
    private const int TailAttempts = 3;
    private readonly ulong[] _sent = new ulong[Capacity];
    // The session can retire a verified frame before ENet delivers the
    // original. Retain an independent receipt for that exact comparison.
    private readonly bool[] _requested = new bool[Capacity];
    private readonly ulong?[] _copies = new ulong?[Capacity];
    private int _next, _reply = -1;
    private long _requestAt, _replyAt;
    private long? _tailAt;
    private int _tailRequests, _sealedReplies;

    public int ReliableFrame { get; private set; } = -1;
    public int VerifiedFrame => session.VerifiedFrame;

    public void Sent(DuelPacket message)
    {
        if (message.Round != round || message.Frame != _next || message.Frame > session.ConfirmedFrame)
            throw new InvalidOperationException("Expected the next confirmed hash.");
        _sent[_next++ % Capacity] = message.Value;
    }

    public void Original(DuelPacket message)
    {
        int frame = message.Frame;
        if (message.Round != round || frame != ReliableFrame + 1)
            throw new InvalidDataException("Discontinuous reliable hashes.");
        int slot = frame % Capacity;
        if (_copies[slot] is ulong copy && copy != message.Value)
            throw new InvalidDataException($"Reliable hash differs from copy at frame {frame}.");
        _copies[slot] = null;
        _requested[slot] = false;
        // The callback can seal and the same poll can already contain the peer's Seal.
        ReliableFrame = frame;
    }

    public bool Receive(DuelPacket packet, Func<DuelPacket, bool> deliver)
    {
        int frame = packet.Frame;
        if (packet.Op == DuelOp.HashRequest)
        {
            // Requests cannot advance input ACKs. Coalesce repeats until flush.
            if (frame >= _next - Capacity && frame < _next) _reply = Math.Max(_reply, frame);
            return true;
        }
        if (frame > ReliableFrame)
        {
            int slot = frame % Capacity;
            if (frame - ReliableFrame > Capacity || !_requested[slot])
                throw new InvalidDataException("Unrequested hash copy.");
            if (_copies[slot] is ulong previous && previous != packet.Value)
                throw new InvalidDataException($"Conflicting hash copies at frame {frame}.");
            _copies[slot] = packet.Value;
        }
        // Copies behind the original still enter the usual live receipt check.
        return deliver(packet with { Op = DuelOp.Hash });
    }

    // After sending our Seal the peer may still be waiting for our ordered
    // hashes. Serve only the final batch of this round, never reopen delivery.
    public void FlushReply(long nowMs, bool sealedLocally)
    {
        if (_reply < 0 || nowMs < _replyAt) return;
        int first = _reply;
        _reply = -1;
        // A pending reply must still refer to the same entries at flush time.
        if (first < _next - Capacity) return;
        if (sealedLocally)
        {
            if (!session.ConfirmedState.Round.IsFinished || session.Error != null ||
                session.ConfirmedFrame != _next - 1 || VerifiedFrame != session.ConfirmedFrame ||
                ReliableFrame != VerifiedFrame || first < _next - Batch || _sealedReplies >= TailAttempts) return;
            _sealedReplies++;
        }
        for (int f = first; f < Math.Min(first + Batch, _next); f++)
            send(DuelChannels.Inputs, new(DuelOp.HashCopy, round, f, _sent[f % Capacity]));
        _replyAt = nowMs + IntervalMs;
    }

    public void Flush(long nowMs)
    {
        FlushReply(nowMs, sealedLocally: false);
        int first = VerifiedFrame + 1;
        int count = Math.Min(Batch, session.ConfirmedFrame - VerifiedFrame);
        // Only request already confirmed frames. Never recycle an outstanding
        // copy slot: when full, the original 128-frame guard remains authoritative.
        if (session.Error != null || count <= 0 || first <= ReliableFrame ||
            first + count - 1 > ReliableFrame + Capacity) return;
        if (count < Batch)
        {
            // A partial response can leave a final hole smaller than Batch.
            // Never infer an end from prediction. Give in-flight originals one
            // interval unless this slot was already requested in a full batch.
            if (!session.ConfirmedState.Round.IsFinished || _next != session.ConfirmedFrame + 1 ||
                _tailRequests >= TailAttempts) return;
            _tailAt ??= _requested[first % Capacity] ? nowMs : nowMs + IntervalMs;
            if (nowMs < _tailAt || nowMs < _requestAt) return;
            _tailRequests++;
        }
        else if (nowMs < _requestAt) return;
        for (int f = first; f < first + count; f++) _requested[f % Capacity] = true;
        send(DuelChannels.Inputs, new(DuelOp.HashRequest, round, first));
        _requestAt = nowMs + IntervalMs;
    }
}
