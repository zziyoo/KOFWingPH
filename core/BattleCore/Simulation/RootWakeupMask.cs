using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

/// <summary>End-of-tick receiver slots written by the linked 5120 body only.</summary>
public readonly record struct RootWakeupMask(int Slot0Ticks, bool ThrowsOnly, int Slot1Ticks)
{
    public bool BlocksThrow => Slot0Ticks>0 || Slot1Ticks>0;

    // The fixed mirror has no pauses during rise. At the last element
    // slot 0 changes from all to NT/ST/HT and slot 1 gets four ticks.
    // Next actionPrepare decrements both. The final body call refreshes
    // slot 0 BEFORE the change to idle and BEFORE the HitDef check.
    internal static RootWakeupMask At(RootThrowRoute route,int contact,int tick)
    {
        if (contact<0) return default;
        int fromStand=tick-contact-(route.MaxFrames-1);
        return FromStand(fromStand,route.RecoveryBody.RiseTicks);
    }

    internal static RootWakeupMask FromStand(int fromStand,int riseTicks)
    {
        if (fromStand < -riseTicks) return default;
        return fromStand switch {
            < -1 => new(1,false,0),
            -1 => new(13,true,4),
            0 => new(1,false,3),
            1 or 2 => new(0,false,3-fromStand),
            _ => default
        };
    }
}

public sealed partial class RealThrowProgram
{
    // Keep the F6 wire. LastLeft/LastRight are contact receipts validated
    // against the receiver's LastThrowStartFrame and the execution phase.
    // A checkpoint cannot supply another independently editable timer.
    public RootWakeupMask Wakeup(BattleState state,int seat)
    {
        if (seat is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(seat));
        if (state.RootThrow?.Ledger is not {} ledger || ledger.Contract.Route.Source!=this)
            throw new ArgumentException("Expected a session linked to this program.");
        return RootWakeupMask.At(Route,seat==0 ? ledger.LastLeft : ledger.LastRight,state.Frame-1);
    }
}
