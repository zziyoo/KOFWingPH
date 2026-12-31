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
        bool alreadyVerified = packet.Op == DuelOp.Hash && packet.Frame <= channels.VerifiedHashFrame;
        if (!channels.Receive(channel, packet, received)) return false;
        if (alreadyVerified) _matched++;
        return true;
    }
}
