using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.Combat;

[Flags]
public enum SourceObjectPause { None=0, Hitstop=1, Scripted=2, Super=4, MaxActivation=8 }

public sealed record SourceObjectInputChannel(InputBits Button,string Slot)
{
    internal string Edge => Button switch {
        InputBits.LightPunch=>"pressA", InputBits.LightKick=>"pressB",
        InputBits.HeavyPunch=>"pressC", InputBits.HeavyKick=>"pressD",
        _=>throw new InvalidOperationException("Unknown physical button.") };
}

/// <summary>Authored neutral-object input bindings. Each concurrent pause reason must be opted in.
/// Physical levels are always observed for edge baseline only, even when the program cannot sample.</summary>
public sealed record SourceObjectInputProfile
{
    private const SourceObjectPause All=SourceObjectPause.Hitstop|SourceObjectPause.Scripted|
        SourceObjectPause.Super|SourceObjectPause.MaxActivation;
    public InputBits Button { get; }
    public string Slot { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceObjectInputChannel>? Channels { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceNativeButtonCommands? NativeCommands {get;}
    internal IReadOnlyList<SourceObjectInputChannel> ActiveChannels {get;}
    internal bool Tracks(string slot)=>ActiveChannels.Any(b=>b.Slot==slot);
    /// <summary>Start the independently clocked helper with an empty physical edge baseline.
    /// This is not a general native CMD matcher or a new pause policy.</summary>
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool ResetOnBirth { get; }
    public bool FaceOpponent { get; }
    public SourceObjectPause SampleDuring { get; }
    public SourceObjectPause AdvanceDuring { get; }

    public SourceObjectInputProfile(InputBits button,string slot,bool faceOpponent=false,
        SourceObjectPause sampleDuring=SourceObjectPause.None,SourceObjectPause advanceDuring=SourceObjectPause.None,bool resetOnBirth=false)
    {
        if(button is not (InputBits.LightPunch or InputBits.HeavyPunch or InputBits.LightKick or InputBits.HeavyKick) ||
            !SourceControllerProgram.IsSourceVariable(slot) || (sampleDuring & ~All)!=0 || (advanceDuring & ~All)!=0)
            throw new ArgumentException("Unsupported object button, slot or pause capability.");
        Button=button;Slot=slot;FaceOpponent=faceOpponent;SampleDuring=sampleDuring;AdvanceDuring=advanceDuring;ResetOnBirth=resetOnBirth;
        ActiveChannels=Array.AsReadOnly(new[]{new SourceObjectInputChannel(button,slot)});
    }

    public SourceObjectInputProfile(SourceNativeButtonCommands nativeCommands,bool faceOpponent=false)
    {
        NativeCommands=nativeCommands??throw new ArgumentNullException(nameof(nativeCommands));
        Button=InputBits.None;Slot=string.Empty;FaceOpponent=faceOpponent;ResetOnBirth=true;
        ActiveChannels=Array.Empty<SourceObjectInputChannel>();
    }

    public SourceObjectInputProfile(IEnumerable<SourceObjectInputChannel> channels,bool faceOpponent=false,bool resetOnBirth=false)
    {
        var bindings=channels.Take(61).ToArray();
        if(bindings.Length is <1 or >60 || bindings.Any(b=>b is null ||
            b.Button is not (InputBits.LightPunch or InputBits.HeavyPunch or InputBits.LightKick or InputBits.HeavyKick) ||
            !SourceControllerProgram.IsSourceVariable(b.Slot)) || bindings.Select(b=>b.Slot).Distinct(StringComparer.Ordinal).Count()!=bindings.Length)
            throw new ArgumentException("Each object latch needs a distinct declared slot and a physical button.");
        Button=bindings[0].Button;Slot=bindings[0].Slot;FaceOpponent=faceOpponent;ResetOnBirth=resetOnBirth;
        Channels=ActiveChannels=Array.AsReadOnly(bindings);
    }
}

/// <summary>Physical baseline and the actual frame of the source-controlled latch write.</summary>
public readonly record struct SourceObjectInputState(InputBits HeldButtons,int? LastLatchFrame)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string,int>? LatchFrames {get;init;}

    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool HeldNativeStart { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceNativeButtonCommandState? NativeClock { get; init; }

    internal int? LatchFrame(string slot)=>LatchFrames is null ? LastLatchFrame :
        LatchFrames.TryGetValue(slot,out int frame) ? frame : null;

    internal SourceObjectInputState Commit(SourceObjectInputProfile profile,SourceActionState action,HashSet<string>? writes,int frame)
    {
        if(profile.NativeCommands is not null)return this;
        ArgumentNullException.ThrowIfNull(writes);
        if(profile.Channels is null){
            return this with {LastLatchFrame=action.Variables[profile.Slot]<=0 ? null :
                writes.Contains(profile.Slot) ? frame : LastLatchFrame};
        }
        var next=new SortedDictionary<string,int>(StringComparer.Ordinal);
        foreach(var binding in profile.ActiveChannels){
            if(action.Variables[binding.Slot]<=0)continue;
            int? written=writes.Contains(binding.Slot)?frame:LatchFrame(binding.Slot);
            if(written is int stamp)next.Add(binding.Slot,stamp);
        }
        return this with {LatchFrames=new ReadOnlyDictionary<string,int>(next)};
    }
}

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
