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
    // If the peer stops with NextFrame=N and its oldest missing hash is
    // N-History, its last sampled input targets N-1+D. We may already have
    // confirmed through that frame. Keep this inclusive *outgoing* interval.
    // Neither the session guard nor the outstanding original ledger grows.
    private readonly ulong[] _sent = new ulong[Capacity + session.InputDelay];
    // The session can retire a verified frame before ENet delivers the
    // original. Retain an independent receipt for that exact comparison.
    private readonly bool[] _requested = new bool[Capacity];
    private readonly ulong?[] _copies = new ulong?[Capacity];
    private int _next, _reply, _replyEnd;
    private long _requestAt, _replyAt;

    public int ReliableFrame { get; private set; } = -1;
    public int VerifiedFrame => session.VerifiedFrame;

    public void Sent(DuelPacket message)
    {
        if (message.Round != round || message.Frame != _next || message.Frame > session.ConfirmedFrame)
            throw new InvalidOperationException("Expected the next confirmed hash.");
        _sent[_next++ % _sent.Length] = message.Value;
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
            // A last-batch retry can overlap up to 15 receipts already
            // verified and since retired by this sender. Queue just the
            // live suffix, keeping the original exclusive end. Coalesce
            // repeats and never let an older request replace a newer one.
            int first = Math.Max(frame, _next - _sent.Length);
            int end = frame + Batch;
            if (first < _next && first < end && end >= _replyEnd)
            {
                _reply = first;
                _replyEnd = end;
            }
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

    public void Flush(long nowMs)
    {
        if (_replyEnd > 0 && nowMs >= _replyAt)
        {
            // More confirmations can retire the prefix while the reply
            // waits for its turn. Intersect again, keeping the original
            // exclusive end. Never read a wrapped slot or extend the batch.
            int live = Math.Max(_reply, _next - _sent.Length);
            for (int f = live; f < Math.Min(_replyEnd, _next); f++)
                send(DuelChannels.Inputs, new(DuelOp.HashCopy, round, f, _sent[f % _sent.Length]));
            _replyEnd = 0;
            _replyAt = nowMs + IntervalMs;
        }

        int missing = VerifiedFrame + 1;
        int last = ReliableFrame + Capacity;
        // Only request already confirmed frames. Never recycle an outstanding
        // copy slot: when full, the original 128-frame guard remains authoritative.
        if (nowMs < _requestAt || session.ConfirmedFrame - VerifiedFrame < Batch ||
            missing <= ReliableFrame || missing > last) return;
        // The sender can return a short batch, or its suffix can be lost. If
        // fewer than 16 slots remain, overlap the previously verified prefix
        // instead of giving up or requesting beyond the last legal receipt.
        int first = Math.Min(missing, last - Batch + 1);
        for (int f = first; f < first + Batch; f++) _requested[f % Capacity] = true;
        send(DuelChannels.Inputs, new(DuelOp.HashRequest, round, first));
        _requestAt = nowMs + IntervalMs;
    }
}
