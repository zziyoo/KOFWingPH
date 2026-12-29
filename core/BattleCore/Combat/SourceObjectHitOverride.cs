namespace NewKOF.BattleCore.Combat;

/// <summary>Explicit permanent local slot for the closed ordinary-melee domain.
/// Unsupported options are rejected when linking the definition.</summary>
public sealed record SourceObjectHitOverride(int TargetState,int Slot=0,int Time=-1,string Postures="SCA",
    string Classes="NA,SA,HA",bool ForceAir=false,bool ForceGuard=false,bool KeepState=false);
