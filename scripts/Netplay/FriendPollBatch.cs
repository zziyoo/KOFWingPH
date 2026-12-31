using NewKOF.BattleCore.Netplay;

namespace NewKOF.Netplay;

/// <summary>One ENet poll. Keep the hard event ceiling independent of
/// the voluntary yield when draining a verified reliable backlog.</summary>
internal struct FriendPollBatch(DuelChannels channels, Func<DuelPacket, bool> received)
{
    private int _events, _matched;

    public bool Next()
    {
        if (_events == 256) throw new InvalidDataException("Packet budget exceeded.");
        if (_matched == RollbackSession.History / 2) return false;
        _events++;
        return true;
    }

    public bool Receive(int channel, DuelPacket packet)
    {
        if (!channels.Receive(channel, packet, received)) return false;
        // Count the original only after the callback compared it. A released
        // backlog mixes previously copied receipts and newly matched hashes
        // with input repairs. Copies and unconfirmed claims earn no yield.
        if (packet.Op == DuelOp.Hash && packet.Frame <= channels.VerifiedHashFrame) _matched++;
        return true;
    }
}
