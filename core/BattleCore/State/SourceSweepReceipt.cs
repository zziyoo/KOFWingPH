using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

/// <summary>A single directed sweep receipt retained until authored getup.</summary>
public sealed record SourceSweepReceipt(int ContactFrame,int State,uint OriginX,uint OriginVelocityX,
    int OriginAnimation,int Facing,int ActiveTicks,SourceSweepReactionCursor Cursor);

public sealed partial record SourceOwnedRound
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceSweepReceipt? Sweep {get;init;}
}
