using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

// Physical direction edges relative to the original owner. The recovered child
// slot and the first command must both survive the next -1 transfer.
public sealed record SourceWhiffRecast(int First=-1,int FirstTurn=-1,int FirstPress=-1,int LastWalk=-1,
    int Back=-1,int Turn=-1,int Miss=-1,int Return=-1,int Fresh=-1,SourceActualAttackFrame? Attack=null,SourceBodyPush? Push=null)
{
    // Only the low-stock continuation needs to distinguish the two possible
    // walk spans and recheck the ordinary contact against the retired miss.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceWhiffOrigin? Approach {get;init;}
}

public sealed record SourceWhiffOrigin(uint OwnerX,uint PeerX);

// A real, independent normal may fund the next cast. The active hit is
// owned by the receiver until its final controller returns to standing.
public sealed record SourceHitFunding(int Normal=-1,SourceActualHit? Receipt=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceFundingWindow? Window {get;init;}
}

// Skipped counts only disabled receiver slots while the paid ground
// reaction is live. Exit belongs to the last reaction controller.
public sealed record SourceFundingWindow(int Skipped=0,int Exit=-1)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool ContinueSlots {get;init;}
    // Evidence bound on receiver actions on either side of its return.
    // This does not set the physical command window or the hit duration.
    internal int OverlapSlots=>ContinueSlots?2:1;
}

public sealed partial record SourceRecast
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceWhiffRecast? Interlude {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceHitFunding? Funding {get;init;}
    internal bool FundingActive=>Earlier==null && Funding is {Normal:>=0,Receipt:null};
    internal bool FundingSuspended=>Earlier!=null && Funding is {Window:not null,Receipt:null};
}
