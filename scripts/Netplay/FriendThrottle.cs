using NewKOF.BattleCore.Netplay;

namespace NewKOF.Netplay;

/// <summary>Scheduling hint only. Godot 4.7.2 ENet checks unsequenced
/// commands at Flush. A rejection retires the suffix sharing its sequence
/// fields, including the refresh behind any hash requests or copies.</summary>
internal sealed class FriendThrottle
{
    // One entry per possible end frame in the input ring. Zero is unknown.
    // A positive tag means at least one attempt could have left the sender.
    // A later local drop must not erase that possibility.
    private readonly int[] _history = new int[RollbackSession.History + RollbackSession.MaxInputDelay];

    public void Open() => Array.Clear(_history);

    public void Submitted(int frame, bool? allowed)
    {
        ref int slot = ref _history[frame % _history.Length];
        int tag = frame + 1;
        if (slot != tag) slot = allowed == false ? -tag : tag;
    }

    public bool AllRetired(int end)
    {
        int start = end - DuelPacket.BundleSize + 1;
        if (start < 0) return false;
        for (int f = start; f <= end; f++)
            if (_history[f % _history.Length] != -(f + 1)) return false;
        return true;
    }

    public static bool? Predict(int limit, int counter, int queued)
    {
        if (limit is < 0 or > 32 || counter is < 0 or >= 32 || queued is < 0 or >= 32) return null;
        if (limit >= 31) return true;
        for (int i = 0; i <= queued; i++)
        {
            counter = (counter + 7) % 32;
            if (counter > limit) return false;
        }
        return true;
    }
}
