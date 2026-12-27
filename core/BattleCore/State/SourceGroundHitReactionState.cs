using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
namespace NewKOF.BattleCore.State;

/// <summary>One stationary ordinary contact. Native active clock owns
/// reaction and payment; generic Hitstun is a nonterminal host projection.</summary>
public sealed record SourceGroundHitReactionState(int AttackerSeat,string MoveId,int SourceState,int HitDefSite,
    int AttackStartFrame,int ContactFrame,SourceGroundHitClockFrame Clock,SourceGroundHitPayment Payment)
{
    [JsonIgnore] internal int ProjectionStun=>2+Clock.Shake+Math.Max(0,Clock.Hit);
}
public sealed record SourceGroundHitPayment(int Damage,int AttackerPower,int ReceiverPower,
    int InitialLife,int InitialAttackerPower,int InitialReceiverPower)
{
    [JsonIgnore] internal bool Valid=>Damage is >=0 and <=600&&AttackerPower is >=0 and <=600&&ReceiverPower is >=0 and <=600&&
        InitialLife>Damage&&InitialAttackerPower is >=0 and <=FighterState.MaxPower&&InitialReceiverPower is >=0 and <=FighterState.MaxPower;
}
