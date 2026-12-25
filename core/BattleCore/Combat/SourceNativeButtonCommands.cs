using NewKOF.BattleCore.Input;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.Combat;

/// <summary>Post-device, actor-relative direction levels. Opposing levels are representable:
/// the caller owns SOCD and facing conversion, not this native logical clock.</summary>
[Flags]
public enum SourceNativeRelativeDirection : byte { None=0, Up=1, Down=2, Back=4, Forward=8 }

/// <summary>A normalized single-step native command: four-button predicates, explicitly
/// admitted source c/z/start levels, or one dollar-cardinal press/hold. No charge,
/// sequence, mixed direction/button predicate or AI admission.</summary>
public sealed record SourceNativeButtonCommand
{
    public string Id { get; }
    public InputBits Press { get; }
    public InputBits Hold { get; }
    public InputBits Release { get; }
    public bool Any { get; }
    public int BufferFrames { get; }
    public bool BufferHitPause { get; }
    public bool BufferPauseEnd { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public SourceNativeRelativeDirection DollarDirection { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool DollarHold { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool SourceExtraButtons { get; }
    public const InputBits ExtraButtons=InputBits.SourceC|InputBits.SourceZ|InputBits.Start;
    private static bool ValidId(string id)=>id is {Length:>0 and <=64} && id.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_');
    public SourceNativeButtonCommand(string id,InputBits press,InputBits hold,InputBits release,bool any,int bufferFrames,
        bool bufferHitPause,bool bufferPauseEnd)
        :this(id,press,hold,release,any,bufferFrames,bufferHitPause,bufferPauseEnd,0,false) {}

    public SourceNativeButtonCommand(string id,SourceNativeRelativeDirection dollarDirection,bool hold,int bufferFrames,
        bool bufferHitPause,bool bufferPauseEnd)
        :this(id,0,0,0,false,bufferFrames,bufferHitPause,bufferPauseEnd,dollarDirection,hold)
    {
        if(dollarDirection==0)throw new ArgumentException("A native dollar-cardinal command requires one direction.");
    }

    [JsonConstructor]
    public SourceNativeButtonCommand(string id,InputBits press,InputBits hold,InputBits release,bool any,int bufferFrames,
        bool bufferHitPause,bool bufferPauseEnd,SourceNativeRelativeDirection dollarDirection,bool dollarHold,bool sourceExtraButtons=false)
    {
        var union=press|hold|release;
        var allowed=DirectionResolver.AttackButtons|(sourceExtraButtons?ExtraButtons:0);
        bool valid=dollarDirection==0?
            !dollarHold && union!=0 && (union & ~allowed)==0 && sourceExtraButtons==((union&ExtraButtons)!=0) && (press&hold)==0 && (press&release)==0 && (hold&release)==0:
            union==0 && !sourceExtraButtons && !any && dollarDirection is (SourceNativeRelativeDirection.Up or SourceNativeRelativeDirection.Down or SourceNativeRelativeDirection.Back or SourceNativeRelativeDirection.Forward);
        if(!ValidId(id) || !valid || bufferFrames is <1 or >60)
            throw new ArgumentException("Unsupported normalized native button or dollar-cardinal command.");
        Id=id;Press=press;Hold=hold;Release=release;Any=any;BufferFrames=bufferFrames;BufferHitPause=bufferHitPause;BufferPauseEnd=bufferPauseEnd;
        DollarDirection=dollarDirection;DollarHold=dollarHold;SourceExtraButtons=sourceExtraButtons;
    }
}

/// <summary>Per-owner command clock snapshot. Each four-bit class distinguishes
/// unsampled, fresh held, steady held, fresh released and steady released.</summary>
public sealed record SourceNativeButtonCommandState
{
    public string ProfileFingerprint { get; }
    public ushort Ages { get; }
    public IReadOnlyList<int> Remaining { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ushort? DirectionAges { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ushort? ExtraAges { get; }
    public SourceNativeButtonCommandState(string profileFingerprint,ushort ages,IReadOnlyList<int> remaining)
        :this(profileFingerprint,ages,remaining,null) {}
    [JsonConstructor]
    public SourceNativeButtonCommandState(string profileFingerprint,ushort ages,IReadOnlyList<int> remaining,ushort? directionAges,ushort? extraAges=null)
    {
        if(profileFingerprint is not {Length:64} || !profileFingerprint.All(c=>c is >='0' and <='9' or >='A' and <='F') ||
            remaining is null || remaining.Count is <1 or >64)throw new ArgumentException("Invalid native button command clock snapshot.");
        var timers=remaining.ToArray();
        if(timers.Any(n=>n is <0 or >62) || ages==0 && timers.Any(n=>n!=0) ||
            !ValidAges(ages) || directionAges is ushort dir && (!ValidAges(dir) || (dir==0)!=(ages==0)) ||
            extraAges is ushort ext && ((ext&0xF000)!=0 || !ValidAges(ext,3) || (ext==0)!=(ages==0)))
            throw new ArgumentException("Invalid native button command clock snapshot.");
        ProfileFingerprint=profileFingerprint;Ages=ages;Remaining=Array.AsReadOnly(timers);DirectionAges=directionAges;ExtraAges=extraAges;
    }
    private static bool ValidAges(ushort ages,int count=4)=>Enumerable.Range(0,count).All(i=>
        ((ages>>(4*i))&15)<=4 && (ages==0 || ((ages>>(4*i))&15)!=0));
    public bool Equals(SourceNativeButtonCommandState? other)=>other is not null &&
        ProfileFingerprint==other.ProfileFingerprint && Ages==other.Ages && DirectionAges==other.DirectionAges && ExtraAges==other.ExtraAges && Remaining.SequenceEqual(other.Remaining);
    public override int GetHashCode(){
        var hash=new HashCode();hash.Add(ProfileFingerprint,StringComparer.Ordinal);hash.Add(Ages);if(DirectionAges.HasValue)hash.Add(DirectionAges.Value);if(ExtraAges.HasValue)hash.Add(ExtraAges.Value);
        foreach(int n in Remaining)hash.Add(n);return hash.ToHashCode();
    }
}

/// <summary>Independent normalized one-step physical-button CMD clock. It does
/// not choose when a helper executes, nor inherit or consume root input.</summary>
public sealed class SourceNativeButtonCommands
{
    public IReadOnlyList<SourceNativeButtonCommand> Definitions { get; }
    public string Fingerprint { get; }
    private readonly Dictionary<string,int[]> _index;
    private readonly bool _usesDollarDirection;
    internal bool UsesRelativeDirections=>_usesDollarDirection;
    private readonly bool _usesExtraButtons;
    internal InputBits AdmittedButtons=>DirectionResolver.AttackButtons|(_usesExtraButtons?SourceNativeButtonCommand.ExtraButtons:0);
    internal bool HasCommand(string id)=>_index.ContainsKey(id);
    private const SourceNativeRelativeDirection AllRelativeDirections=SourceNativeRelativeDirection.Up|SourceNativeRelativeDirection.Down|SourceNativeRelativeDirection.Back|SourceNativeRelativeDirection.Forward;
    private static readonly InputBits[] Buttons=[InputBits.LightPunch,InputBits.LightKick,InputBits.HeavyPunch,InputBits.HeavyKick];
    private static readonly InputBits[] Extra=[InputBits.SourceC,InputBits.SourceZ,InputBits.Start];
    public SourceNativeButtonCommands(IEnumerable<SourceNativeButtonCommand> definitions):this(definitions,false) {}

    public SourceNativeButtonCommands(IEnumerable<SourceNativeButtonCommand> definitions,bool allowSameNameVariants)
    {
        var rows=definitions.Take(65).ToArray();
        if(rows.Length is <1 or >64 || rows.Any(d=>d is null) || !allowSameNameVariants && rows.Select(d=>d.Id).Distinct(StringComparer.Ordinal).Count()!=rows.Length)
            throw new ArgumentException("Native button command names must have a single normalized definition.");
        Definitions=Array.AsReadOnly(rows);
        _usesDollarDirection=rows.Any(d=>d.DollarDirection!=0);
        _usesExtraButtons=rows.Any(d=>d.SourceExtraButtons);
        _index=rows.Select((r,i)=>(r.Id,i)).GroupBy(p=>p.Id,StringComparer.Ordinal)
            .ToDictionary(g=>g.Key,g=>g.Select(p=>p.i).ToArray(),StringComparer.Ordinal);
        // Order and every normalized command field affect the state layout.
        string canonical=string.Join("\n",rows.Select(d=>FormattableString.Invariant($"{d.Id}|{(ushort)d.Press}|{(ushort)d.Hold}|{(ushort)d.Release}|{(d.Any?1:0)}|{d.BufferFrames}|{(d.BufferHitPause?1:0)}|{(d.BufferPauseEnd?1:0)}")));
        if(_usesDollarDirection)canonical="relative-dollar-cardinal-v1\n"+canonical+"\n"+
            string.Join("\n",rows.Select(d=>FormattableString.Invariant($"{(byte)d.DollarDirection}|{(d.DollarHold?1:0)}")));
        // Explicit admission is bound into the fingerprint; all original unique-name profiles remain byte-identical.
        if(allowSameNameVariants)canonical="same-name-single-step-v1\n"+canonical;
        if(_usesExtraButtons)canonical="explicit-source-extra-keys-v1\n"+canonical;
        Fingerprint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
    public SourceNativeButtonCommandState Empty()=>new(Fingerprint,0,new int[Definitions.Count],_usesDollarDirection?(ushort)0:null,_usesExtraButtons?(ushort)0:null);
    internal void Validate(SourceNativeButtonCommandState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if(state.ProfileFingerprint!=Fingerprint || state.DirectionAges.HasValue!=_usesDollarDirection || state.ExtraAges.HasValue!=_usesExtraButtons || state.Remaining.Count!=Definitions.Count || state.Remaining.Where((n,i)=>n>Definitions[i].BufferFrames+2).Any())
            throw new ArgumentException("Native button clock is outside its bound definition.");
    }
    public bool IsActive(SourceNativeButtonCommandState state,string id)
    {
        Validate(state);if(!_index.TryGetValue(id,out var indices))throw new ArgumentException("Unknown native button command: "+id);
        // Native GetState tests every variant. ClearName(false) preserves completed
        // buffers; there is no multi-step partial progress in this restricted clock.
        return indices.Any(i=>state.Remaining[i]>0);
    }
    public SourceNativeButtonCommandState Sample(SourceNativeButtonCommandState state,InputBits heldButtons,
        bool hitpauseBuffered=false,bool pauseEndBuffered=false,int extraFrames=0)
        => SampleCore(state,heldButtons,null,hitpauseBuffered,pauseEndBuffered,extraFrames);

    public SourceNativeButtonCommandState SampleRelative(SourceNativeButtonCommandState state,InputBits heldButtons,
        SourceNativeRelativeDirection relativeDirections,bool hitpauseBuffered=false,bool pauseEndBuffered=false,int extraFrames=0)
        => SampleCore(state,heldButtons,relativeDirections,hitpauseBuffered,pauseEndBuffered,extraFrames);

    // NewKOF MAX is a host freeze, not source Pause. Observe the physical
    // edge baseline without granting matches or spending a command buffer.
    internal SourceNativeButtonCommandState ObserveSuspended(SourceNativeButtonCommandState state,InputBits heldButtons,
        SourceNativeRelativeDirection? directions)
        => SampleCore(state,heldButtons,directions,false,false,0,observeOnly:true);

    private static int NextAge(int prior,bool held)
    {
        bool wasHeld=prior is 1 or 2;
        return held?(wasHeld?2:1):(prior==0 || wasHeld?3:4);
    }
    private SourceNativeButtonCommandState SampleCore(SourceNativeButtonCommandState state,InputBits heldButtons,
        SourceNativeRelativeDirection? relativeDirections,bool hitpauseBuffered,bool pauseEndBuffered,int extraFrames,bool observeOnly=false)
    {
        Validate(state);
        if(relativeDirections.HasValue!=_usesDollarDirection ||
            relativeDirections is {} supplied && (supplied & ~AllRelativeDirections)!=0)
            throw new ArgumentException("A native dollar-cardinal profile requires an explicit valid relative sample.");
        int ordinaryExtra=hitpauseBuffered||pauseEndBuffered?1:0;
        if((heldButtons&~AdmittedButtons)!=0 || extraFrames!=ordinaryExtra && !(hitpauseBuffered && extraFrames==ordinaryExtra+1))
            throw new ArgumentException("Unproved native button sample context.");
        ushort ages=0;InputBits pressed=0,released=0;
        for(int i=0;i<Buttons.Length;i++){
            var bit=Buttons[i];int prior=(state.Ages>>(4*i))&15;
            int next=NextAge(prior,(heldButtons&bit)!=0);
            // A reset native buffer's first unheld sample really is age -1,
            // so a plain uncharged release predicate can match that sample.
            if(next==1)pressed|=bit;if(next==3)released|=bit;
            ages|=(ushort)(next<<(4*i));
        }
        ushort? extraAges=null;
        if(_usesExtraButtons){
            ushort nextExtra=0;
            for(int i=0;i<Extra.Length;i++){
                var bit=Extra[i];int prior=(state.ExtraAges!.Value>>(4*i))&15;
                int next=NextAge(prior,(heldButtons&bit)!=0);
                if(next==1)pressed|=bit;if(next==3)released|=bit;
                nextExtra|=(ushort)(next<<(4*i));
            }
            extraAges=nextExtra;
        }
        ushort? directionAges=null;
        bool changedAnyDirection=false;
        if(relativeDirections is {} levels){
            ushort nextDirections=0;
            for(int i=0;i<4;i++){
                int prior=(state.DirectionAges!.Value>>(4*i))&15;
                int next=NextAge(prior,((byte)levels&(1<<i))!=0);
                // Native dollar cardinals use min(abs(U),abs(D),abs(B),abs(F)).
                // A transition of ANY axis therefore yields age one while the
                // intended axis remains held, including release of a conflict.
                changedAnyDirection |= next is 1 or 3;
                nextDirections|=(ushort)(next<<(4*i));
            }
            directionAges=nextDirections;
        }
        if(observeOnly)return new(Fingerprint,ages,state.Remaining,directionAges,extraAges);
        int[] timers=new int[Definitions.Count];
        for(int i=0;i<timers.Length;i++){
            var d=Definitions[i];int remaining=state.Remaining[i];
            bool heldByPause=hitpauseBuffered&&d.BufferHitPause || pauseEndBuffered&&d.BufferPauseEnd;
            if(remaining>0 && !heldByPause)remaining--;
            // Native Command.Step clears extra time when either command buffer flag
            // is disabled, regardless of which pause supplied that credit.
            int extra=d.BufferHitPause&&d.BufferPauseEnd?extraFrames:0;
            bool match=d.DollarDirection!=0?
                (relativeDirections!.Value&d.DollarDirection)!=0 &&
                (d.DollarHold || changedAnyDirection):
                d.Any?(pressed&d.Press)!=0 || (heldButtons&d.Hold)!=0 || (released&d.Release)!=0:
                (pressed&d.Press)==d.Press && (heldButtons&d.Hold)==d.Hold && (released&d.Release)==d.Release;
            timers[i]=match?Math.Max(remaining,d.BufferFrames+extra):remaining;
        }
        return new(Fingerprint,ages,timers,directionAges,extraAges);
    }
}
