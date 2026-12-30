using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

public sealed record SourceBorrowedNormalReceipt(int ContactFrame,int State,SourceBorrowedNormalCursor Cursor);

public sealed partial record SourceOwnedRound
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceBorrowedNormalReceipt? BorrowedNormal {get;init;}
}
