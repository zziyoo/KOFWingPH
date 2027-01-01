namespace NewKOF.BattleCore.Combat;

/// <summary>Root-owned flags asserted during one source action tick. The collision host
/// must honor both juggle eligibility and the associated point debit, not just one.</summary>
[Flags]
public enum SourceRootAssertions { None=0, NoAirGuard=1, NoJuggleCheck=2, NoShadow=4, Unguardable=8, NoMusic=16 }

public static class SourceRootAssertionRules
{
    public static bool Valid(SourceRootAssertions flags)=>
        (flags & ~(SourceRootAssertions.NoAirGuard|SourceRootAssertions.NoJuggleCheck|SourceRootAssertions.NoShadow|SourceRootAssertions.Unguardable|SourceRootAssertions.NoMusic))==0;
    public static bool CanAirGuard(SourceRootAssertions flags,bool otherwiseAllowed)=>
        otherwiseAllowed && !flags.HasFlag(SourceRootAssertions.NoAirGuard);
    public static bool CanJuggle(SourceRootAssertions flags,bool otherwiseAllowed)=>
        otherwiseAllowed || flags.HasFlag(SourceRootAssertions.NoJuggleCheck);
    public static bool DebitJuggle(SourceRootAssertions flags,bool otherwiseDebit)=>
        otherwiseDebit && !flags.HasFlag(SourceRootAssertions.NoJuggleCheck);
}
