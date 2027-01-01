namespace NewKOF.Netplay;

/// <summary>Scheduling hint only. Godot 4.7.2 ENet checks unsequenced
/// commands at Flush. A rejection retires the suffix sharing its sequence
/// fields, including the refresh behind any hash requests or copies.</summary>
internal static class FriendThrottle
{
    public static bool AllowsRefresh(int limit, int counter, int queued)
    {
        // Unknown statistics or queue shape: use the usual priority order.
        if (limit is < 0 or >= 31 || counter is < 0 or >= 32 || queued is < 0 or >= 32) return true;
        for (int i = 0; i <= queued; i++)
        {
            counter = (counter + 7) % 32;
            if (counter > limit) return false;
        }
        return true;
    }
}
