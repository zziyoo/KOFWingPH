using NewKOF.BattleCore.Input;
using System.Security.Cryptography;
using System.Text;

namespace NewKOF.BattleCore.Combat;

/// <summary>A normalized, single-step native command. No direction, charge,
/// sequence, overlapping predicates or AI admission. Same-name variants are an explicit profile capability.</summary>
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
    public SourceNativeButtonCommand(string id,InputBits press,InputBits hold,InputBits release,bool any,int bufferFrames,
        bool bufferHitPause,bool bufferPauseEnd)
    {
        var union=press|hold|release;
        if(id is not {Length:>0 and <=64} || !id.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_') ||
            union==0 || (union & ~DirectionResolver.AttackButtons)!=0 || (press&hold)!=0 || (press&release)!=0 || (hold&release)!=0 ||
            bufferFrames is <1 or >60)
            throw new ArgumentException("Unsupported normalized native button command.");
        Id=id;Press=press;Hold=hold;Release=release;Any=any;BufferFrames=bufferFrames;BufferHitPause=bufferHitPause;BufferPauseEnd=bufferPauseEnd;
    }
}

/// <summary>Per-owner command clock snapshot. Each four-bit class distinguishes
/// unsampled, fresh held, steady held, fresh released and steady released.</summary>
public sealed record SourceNativeButtonCommandState
{
    public string ProfileFingerprint { get; }
    public ushort Ages { get; }
    public IReadOnlyList<int> Remaining { get; }
    public SourceNativeButtonCommandState(string profileFingerprint,ushort ages,IReadOnlyList<int> remaining)
    {
        if(profileFingerprint is not {Length:64} || !profileFingerprint.All(c=>c is >='0' and <='9' or >='A' and <='F') ||
            remaining is null || remaining.Count is <1 or >64)throw new ArgumentException("Invalid native button command clock snapshot.");
        var timers=remaining.ToArray();
        if(timers.Any(n=>n is <0 or >62) || ages==0 && timers.Any(n=>n!=0) ||
            Enumerable.Range(0,4).Any(i=>((ages>>(4*i))&15)>4 || ages!=0 && ((ages>>(4*i))&15)==0))
            throw new ArgumentException("Invalid native button command clock snapshot.");
        ProfileFingerprint=profileFingerprint;Ages=ages;Remaining=Array.AsReadOnly(timers);
    }
    public bool Equals(SourceNativeButtonCommandState? other)=>other is not null &&
        ProfileFingerprint==other.ProfileFingerprint && Ages==other.Ages && Remaining.SequenceEqual(other.Remaining);
    public override int GetHashCode(){
        var hash=new HashCode();hash.Add(ProfileFingerprint,StringComparer.Ordinal);hash.Add(Ages);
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
    private static readonly InputBits[] Buttons=[InputBits.LightPunch,InputBits.LightKick,InputBits.HeavyPunch,InputBits.HeavyKick];
    public SourceNativeButtonCommands(IEnumerable<SourceNativeButtonCommand> definitions):this(definitions,false) {}

    public SourceNativeButtonCommands(IEnumerable<SourceNativeButtonCommand> definitions,bool allowSameNameVariants)
    {
        var rows=definitions.Take(65).ToArray();
        if(rows.Length is <1 or >64 || rows.Any(d=>d is null) || !allowSameNameVariants && rows.Select(d=>d.Id).Distinct(StringComparer.Ordinal).Count()!=rows.Length)
            throw new ArgumentException("Native button command names must have a single normalized definition.");
        Definitions=Array.AsReadOnly(rows);
        _index=rows.Select((r,i)=>(r.Id,i)).GroupBy(p=>p.Id,StringComparer.Ordinal)
            .ToDictionary(g=>g.Key,g=>g.Select(p=>p.i).ToArray(),StringComparer.Ordinal);
        // Order and every normalized command field affect the state layout.
        string canonical=string.Join("\n",rows.Select(d=>FormattableString.Invariant($"{d.Id}|{(ushort)d.Press}|{(ushort)d.Hold}|{(ushort)d.Release}|{(d.Any?1:0)}|{d.BufferFrames}|{(d.BufferHitPause?1:0)}|{(d.BufferPauseEnd?1:0)}")));
        // Explicit admission is bound into the fingerprint; all original unique-name profiles remain byte-identical.
        if(allowSameNameVariants)canonical="same-name-single-step-v1\n"+canonical;
        Fingerprint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
    public SourceNativeButtonCommandState Empty()=>new(Fingerprint,0,new int[Definitions.Count]);
    private void Validate(SourceNativeButtonCommandState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if(state.ProfileFingerprint!=Fingerprint || state.Remaining.Count!=Definitions.Count || state.Remaining.Where((n,i)=>n>Definitions[i].BufferFrames+2).Any())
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
    {
        Validate(state);
        int ordinaryExtra=hitpauseBuffered||pauseEndBuffered?1:0;
        if((heldButtons&~DirectionResolver.AttackButtons)!=0 || extraFrames!=ordinaryExtra && !(hitpauseBuffered && extraFrames==ordinaryExtra+1))
            throw new ArgumentException("Unproved native button sample context.");
        ushort ages=0;InputBits pressed=0,released=0;
        for(int i=0;i<Buttons.Length;i++){
            var bit=Buttons[i];int prior=(state.Ages>>(4*i))&15;
            bool wasHeld=prior is 1 or 2;
            int next=(heldButtons&bit)!=0?(wasHeld?2:1):(prior==0 || wasHeld?3:4);
            // A reset native buffer's first unheld sample really is age -1,
            // so a plain uncharged release predicate can match that sample.
            if(next==1)pressed|=bit;if(next==3)released|=bit;
            ages|=(ushort)(next<<(4*i));
        }
        int[] timers=new int[Definitions.Count];
        for(int i=0;i<timers.Length;i++){
            var d=Definitions[i];int remaining=state.Remaining[i];
            bool heldByPause=hitpauseBuffered&&d.BufferHitPause || pauseEndBuffered&&d.BufferPauseEnd;
            if(remaining>0 && !heldByPause)remaining--;
            // Native Command.Step clears extra time when either command buffer flag
            // is disabled, regardless of which pause supplied that credit.
            int extra=d.BufferHitPause&&d.BufferPauseEnd?extraFrames:0;
            bool match=d.Any?(pressed&d.Press)!=0 || (heldButtons&d.Hold)!=0 || (released&d.Release)!=0:
                (pressed&d.Press)==d.Press && (heldButtons&d.Hold)==d.Hold && (released&d.Release)==d.Release;
            timers[i]=match?Math.Max(remaining,d.BufferFrames+extra):remaining;
        }
        return new(Fingerprint,ages,timers);
    }
}
