using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

[Flags]
public enum SourceObjectPause { None=0, Hitstop=1, Scripted=2, Super=4, MaxActivation=8 }

/// <summary>One authored neutral-object input binding. Each concurrent pause reason must be opted in.
/// Physical levels are always observed for edge baseline only, even when the program cannot sample.</summary>
public sealed record SourceObjectInputProfile
{
    private const SourceObjectPause All=SourceObjectPause.Hitstop|SourceObjectPause.Scripted|
        SourceObjectPause.Super|SourceObjectPause.MaxActivation;
    public InputBits Button { get; }
    public string Slot { get; }
    public bool FaceOpponent { get; }
    public SourceObjectPause SampleDuring { get; }
    public SourceObjectPause AdvanceDuring { get; }

    public SourceObjectInputProfile(InputBits button,string slot,bool faceOpponent=false,
        SourceObjectPause sampleDuring=SourceObjectPause.None,SourceObjectPause advanceDuring=SourceObjectPause.None)
    {
        if(button is not (InputBits.LightPunch or InputBits.HeavyPunch or InputBits.LightKick or InputBits.HeavyKick) ||
            !SourceControllerProgram.IsSourceVariable(slot) || (sampleDuring & ~All)!=0 || (advanceDuring & ~All)!=0)
            throw new ArgumentException("Unsupported object button, slot or pause capability.");
        Button=button;Slot=slot;FaceOpponent=faceOpponent;SampleDuring=sampleDuring;AdvanceDuring=advanceDuring;
    }
}

/// <summary>Physical baseline and the actual frame of the source-controlled latch write.</summary>
public readonly record struct SourceObjectInputState(InputBits HeldButtons,int? LastLatchFrame);

/// <summary>Expose a positive unique owner's latch as a same-frame alternative to its normal command.</summary>
public sealed record SourceObjectCommandRoute
{
    public int OwnerSeat { get; }
    public int SourceId { get; }
    public string Slot { get; }
    public string CommandId { get; }

    public SourceObjectCommandRoute(int ownerSeat,int sourceId,string slot,string commandId)
    {
        if(ownerSeat is not (0 or 1) || sourceId<0 || !SourceControllerProgram.IsSourceVariable(slot) ||
            string.IsNullOrWhiteSpace(commandId))
            throw new ArgumentException("Invalid literal object command route.");
        OwnerSeat=ownerSeat;SourceId=sourceId;Slot=slot;CommandId=commandId;
    }
}
