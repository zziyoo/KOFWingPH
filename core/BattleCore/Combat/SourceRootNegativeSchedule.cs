namespace NewKOF.BattleCore.Combat;

// Pinned legacy native root action order after the -4/pause decision. Root
// -2 is independent of borrowed state ownership and input control; -3 and
// -1 re-read the current owner at their actual execution boundary. This
// enumeration is intentionally lazy so a preceding phase may transfer state.
public static class SourceRootNegativeSchedule
{
    public static IEnumerable<int> Phases(Func<bool> ownState,Func<bool> keyControl,bool globalPaused,bool includeSelection)
    {
        ArgumentNullException.ThrowIfNull(ownState);ArgumentNullException.ThrowIfNull(keyControl);
        if(globalPaused)yield break;
        if(ownState())yield return -3;
        yield return -2;
        if(includeSelection&&ownState()&&keyControl())yield return -1;
    }
}
