using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.State;

/// <summary>Committed source standing state clock and the currently displayed owner's AIR element.</summary>
public sealed record SourceRootNeutralState(string Fingerprint,int State,int Ticks,int Animation,int AnimationTick,int EntryFrame)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? AirControlTick {get;init;}

    internal void Validate()
    {
        if(Fingerprint is not {Length:64} || Fingerprint.Any(c=>!(c is >='0' and <='9' or >='A' and <='F')) ||
            State<0 || Ticks<0 || EntryFrame<0 || Animation<0 || AnimationTick is <0 or >3599 || AirControlTick is <0 or >3600)
            throw new ArgumentException("Invalid source root-neutral snapshot.");
    }
    internal void ValidateFrame(int frame)
    {
        Validate();
        if(EntryFrame>=frame || Ticks>frame-EntryFrame)
            throw new ArgumentException("Root-neutral clock exceeds its entry frame and elapsed round frames.");
    }
}
