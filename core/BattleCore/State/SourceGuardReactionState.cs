using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>One committed bounded root guard contact. The legacy blockstun
/// state is only a stationary host projection; the source cursor owns time.</summary>
public sealed record SourceGuardReactionState(int AttackerSeat,string MoveId,int SourceState,
    int HitDefSite,int AttackStartFrame,int ContactFrame,SourceGuardClockFrame Clock)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceGuardPayment? Payment {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceGuardMotion? Motion {get;init;}
    [JsonIgnore]
    internal int ProjectionStun => 2 + Clock.Shake + Math.Max(0,Clock.Hit);
}


// The active clock is the payment ledger: phase 0 is pending; each later
// phase must already have applied this immutable source receipt once.
// Initial health/power values pin the observable before/after boundary.
public sealed record SourceGuardPayment(int Damage,int AttackerPower,int ReceiverPower,
    int InitialLife,int InitialAttackerPower,int InitialReceiverPower)
{
    [JsonIgnore] internal bool Valid=>Damage is >=0 and <=600&&AttackerPower is >=0 and <=600&&
        ReceiverPower is >=0 and <=600&&(Damage!=0||AttackerPower!=0||ReceiverPower!=0)&&
        InitialLife>Damage&&InitialAttackerPower is >=0 and <=FighterState.MaxPower&&
        InitialReceiverPower is >=0 and <=FighterState.MaxPower;
}


// Native float projection is authoritative, never the legacy linear
// velocity. Anchor the other root and the exact committed X.
public sealed record SourceGuardMotion(FixedPoint InitialReceiverX,FixedPoint AttackerX,FixedPoint ReceiverX);
