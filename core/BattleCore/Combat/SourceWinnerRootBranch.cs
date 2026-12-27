using System.Text.Json.Serialization;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Exact source AIR used by an isolated settled-winner branch, not a new combat action.</summary>
public sealed class SourceWinnerRootBranch
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceWinnerIntegerWrite>? TimeWinIntegerWrites {get;}
    public int Seat { get; }
    public string Branch { get; }
    public int SourceState { get; }
    public int Animation { get; }
    /// <summary>Finite length, or positive prefix plus the first visible terminal tick.</summary>
    public int TotalFrames { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool TerminalHold { get; }
    public IReadOnlyList<int> FrameStarts { get; }
    [JsonIgnore] public string Clip => $"sourceWinnerRoot_{Animation}";

    public SourceWinnerRootBranch(int seat,string branch,int sourceState,int animation,int totalFrames,IEnumerable<int> frameStarts,
        bool terminalHold=false,bool extended=false,IEnumerable<SourceWinnerIntegerWrite>? timeWinIntegerWrites=null)
    {
        int limit=extended?SourceRoundExitPolicy.MaximumContentTicks:SourceObjectSpawnRule.MaxWinnerFrames;
        var starts=frameStarts.Take(limit+1).ToArray();
        if(seat is not (0 or 1) || !SourceObjectDefinition.ValidId(branch) || sourceState<0 || animation<0 ||
            totalFrames<1 || totalFrames>limit || starts.Length==0 ||
            starts[0]!=0 || starts[^1]>=totalFrames || starts.Zip(starts.Skip(1)).Any(a=>a.First>=a.Second) ||
            terminalHold && (starts.Length<2 || starts[^1]!=totalFrames-1))
            throw new ArgumentException("Invalid winner root AIR branch, source identity or positive frame timeline.");
        if(timeWinIntegerWrites is not null){
            var w=timeWinIntegerWrites.Take(17).ToArray();
            if(w.Length is <1 or >16 || w.Any(x=>x.Controller<0 || x.Slot is <0 or >59 || x.First<0 || x.Last<x.First || x.Last>=limit || x.Value!=1) ||
                w.Zip(w.Skip(1)).Any(x=>x.First.Controller>=x.Second.Controller))
                throw new ArgumentException("Unproved timed winner root integer write operands or order.");
            TimeWinIntegerWrites=Array.AsReadOnly(w);
        }
        Seat=seat;Branch=branch;SourceState=sourceState;Animation=animation;TotalFrames=totalFrames;
        FrameStarts=Array.AsReadOnly(starts);TerminalHold=terminalHold;
    }

    internal int ElementStart(int element) => element>0 && element<=FrameStarts.Count ? FrameStarts[element-1] :
        throw new ArgumentException("Winner root AIR creation refers to a missing 1-based element.");

    internal int ElementAt(int tick)
    {
        int index=FrameStarts.Count-1;
        while(FrameStarts[index]>tick)index--;
        return index+1;
    }
}

/// <summary>Read-only authoritative view. The underlying fighter's move, position and collision rules are not replaced.</summary>
public readonly record struct SourceWinnerRootPose(SourceWinnerRootBranch Profile,int AnimationTick,int AnimElem,Facing Facing)
{
    public int Seat=>Profile.Seat;
    public string Branch=>Profile.Branch;
    public int SourceState=>Profile.SourceState;
    public int Animation=>Profile.Animation;
    public int ElementElapsed=>AnimationTick-Profile.ElementStart(AnimElem);
    public string Clip=>Profile.Clip;
}
