using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

/// <summary>One committed zero-payment root guard contact. The legacy blockstun
/// state is only a stationary host projection; the source cursor owns time.</summary>
public sealed record SourceGuardReactionState(int AttackerSeat,string MoveId,int SourceState,
    int HitDefSite,int AttackStartFrame,int ContactFrame,SourceGuardClockFrame Clock)
{
    [JsonIgnore]
    internal int ProjectionStun => 2 + Clock.Shake + Math.Max(0,Clock.Hit);
}
