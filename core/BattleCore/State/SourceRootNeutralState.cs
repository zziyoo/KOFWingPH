using System.Text.Json.Serialization;
using System.Collections.ObjectModel;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;
// The actual pre-fight source controller transferred into its owned target at
// AnimTime=0. This is the observed old AIR, not the new standing AIR.
public sealed record NativeOpeningAnimExitReceipt(int FromState,int AtFrame,int Animation,int ControlTick);


/// <summary>Observed own-bank branch selection at the actual authored initial clock.</summary>
public sealed record NativeOpeningBranchReceipt {
    public int FromState {get;}
    public int AtFrame {get;}
    public int Index {get;}
    public int TargetState {get;}
    public IReadOnlyDictionary<string,int> Bank {get;}
    [JsonConstructor]
    public NativeOpeningBranchReceipt(int fromState,int atFrame,int index,int targetState,IReadOnlyDictionary<string,int> bank){
        if(bank is null||bank.Count>60||bank.Keys.Any(k=>!SourceControllerProgram.IsSourceVariable(k)||!k.StartsWith("var(",StringComparison.Ordinal)))
            throw new ArgumentException("Invalid actual own-branch bank snapshot.");
        FromState=fromState;AtFrame=atFrame;Index=index;TargetState=targetState;
        Bank=new ReadOnlyDictionary<string,int>(new SortedDictionary<string,int>(bank.ToDictionary(p=>p.Key,p=>p.Value),StringComparer.Ordinal));
    }
    internal void Validate(SourceRootNeutralState state){
        if(FromState is <=0 or >9_999_999 or 5900||AtFrame is <0 or >3600||Index is <-1 or >15||
           TargetState is <=0 or >9_999_999 or 5900||state.State!=TargetState||
           (Index<0?(TargetState!=FromState||state.EntryFrame!=0):(TargetState==FromState||state.EntryFrame!=AtFrame)))
            throw new ArgumentException("Invalid native opening branch selection receipt.");
    }
}

/// <summary>Committed source standing state clock and the currently displayed owner's AIR element.</summary>
public sealed record SourceRootNeutralState(string Fingerprint,int State,int Ticks,int Animation,int AnimationTick,int EntryFrame)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? AirControlTick {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public NativeOpeningAnimExitReceipt? NativeOpeningExitReceipt {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public NativeOpeningBranchReceipt? NativeOpeningBranchReceipt {get;init;}


    internal void Validate()
    {
        if(Fingerprint is not {Length:64} || Fingerprint.Any(c=>!(c is >='0' and <='9' or >='A' and <='F')) ||
            State<0 || Ticks<0 || EntryFrame<0 || Animation<0 || AnimationTick is <0 or >3599 || AirControlTick is <0 or >3600)
            throw new ArgumentException("Invalid source root-neutral snapshot.");
        if(NativeOpeningExitReceipt is {} receipt &&
            (State==receipt.FromState || State is >9_999_999 or 5900 || receipt.FromState is <=0 or >9_999_999 or 5900 || receipt.AtFrame!=EntryFrame ||
             receipt.Animation<0 || receipt.ControlTick is <1 or >3600))
            throw new ArgumentException("Invalid source animation-end transfer receipt.");
        if(NativeOpeningBranchReceipt is {} branch){
            if(NativeOpeningExitReceipt is not null)throw new ArgumentException("Competing native opening transfer receipts.");
            branch.Validate(this);
        }

    }
    internal void ValidateFrame(int frame)
    {
        Validate();
        if(EntryFrame>=frame || Ticks>frame-EntryFrame)
            throw new ArgumentException("Root-neutral clock exceeds its entry frame and elapsed round frames.");
    }
}
