namespace NewKOF.BattleCore.State;

/// <summary>Accepted receiver-local get-hit data. Zero hit time does not request a state transition.</summary>
public sealed record SourceObjectGetHit(int AcceptedFrame,int HitTime,bool Guarded,int ShakeTime=0)
{
    internal void Validate(SourceObjectInstance item)
    {
        if(item.Combat is null || item.Flow is null || AcceptedFrame<item.CreatedFrame ||
            HitTime is < -1 or >3600 || ShakeTime is <0 or >60 || item.Execution.StartedFrame<AcceptedFrame)
            throw new ArgumentException("Invalid receiver-owned get-hit state.");
    }
}
