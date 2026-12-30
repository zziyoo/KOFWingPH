using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

// Physical direction edges relative to the original owner. The recovered child
// slot and the first command must both survive the next -1 transfer.
public sealed record SourceWhiffRecast(int First=-1,int FirstTurn=-1,int FirstPress=-1,int LastWalk=-1,
    int Back=-1,int Turn=-1,int Miss=-1,int Return=-1,int Fresh=-1,SourceActualAttackFrame? Attack=null,SourceBodyPush? Push=null);

public sealed partial record SourceRecast
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceWhiffRecast? Interlude {get;init;}
}
