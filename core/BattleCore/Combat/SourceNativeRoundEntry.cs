using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

/// <summary>One own-actor bounded VarRangeSet in the selected positive state. Not the native pre-state bank reset.</summary>
public sealed record SourceEntryWrite(int First,int Last,int Operand,bool Floating,bool FirstTeamRound)
{
    internal IEnumerable<string> Keys(){
        if(First<0 || Last<First || Last>=60 || Floating && Math.Abs((long)Operand)>16_777_216)
            throw new ArgumentException("Unproved native root entry range.");
        return Enumerable.Range(First,Last-First+1).Select(n=>FormattableString.Invariant($"{(Floating?"fvar":"var")}({n})"));
    }
}
public sealed record SourceEntryAnimation(int BeforeWrite,int Slot,int EqualsValue,int Animation);
public sealed class SourceNativeRoundEntry
{
    public int FirstAnimation {get;}
    public int Target {get;}
    public IReadOnlyList<SourceEntryWrite> Writes {get;}
    // Omit this optional field from the legacy plan identity when no entry animation was authored.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceEntryAnimation>? AnimationSteps {get;}
    internal SourceNativeRoundEntry(int first,int target,IEnumerable<SourceEntryWrite> writes,IEnumerable<SourceEntryAnimation>? animations=null) {
        FirstAnimation=first;Target=target;Writes=Array.AsReadOnly(writes.Take(33).ToArray());
        if(first<0 || target is <0 or >9999999 or 5900 || Writes.Count is <1 or >32)throw new ArgumentException("Unproved native root entry.");
        foreach(var w in Writes)_=w.Keys();
        if(animations is not null) {
            var a=animations.Take(33).ToArray();
            if(a.Length==0 || Writes.Count+a.Length>32 || a.Any(r=>r.BeforeWrite<0 || r.BeforeWrite>Writes.Count ||
                r.Slot is <0 or >=60 || r.EqualsValue is <0 or >9999999 || r.Animation is <0 or >9999999) ||
                a.Zip(a.Skip(1)).Any(pair=>pair.First.BeforeWrite>pair.Second.BeforeWrite))
                throw new ArgumentException("Unproved native root animation order or guard.");
            AnimationSteps=Array.AsReadOnly(a);
        }
    }
    internal static bool OwnEarlyCondition(System.Text.Json.JsonElement expr){
        var kind=expr.GetProperty("kind").GetString();var value=expr.GetProperty("value").GetString();
        return kind switch {
            "number"=>true,
            "rootvar"=>value is "var" or "fvar",
            "binary" or "group" or "unary"=>expr.GetProperty("args").EnumerateArray().All(OwnEarlyCondition),
            _=>false
        };
    }
    internal void Bind(SourceRootIntegerBank? native,SourceRootNeutralProgram? neutral) {
        if(native is null || neutral is null || neutral.State!=Target || neutral.InitialAnimation!=FirstAnimation || !neutral.HasAnimation(FirstAnimation) ||
            neutral.Automatic.Length!=0 || neutral.PrefixCopies.Length!=0 || neutral.OpeningPalette is not null ||
            Writes.SelectMany(w=>w.Keys()).Except(native.Keys,StringComparer.Ordinal).Any() ||
            AnimationSteps?.Any(r=>!native.Slots.Contains(r.Slot) || !neutral.HasAnimation(r.Animation))==true)
            throw new ArgumentException("Unbound source root entry actor, native animation, owned writes or target.");
    }
}
public sealed partial class SourceObjectPlan
{
    internal SourceNativeRoundEntry? NativeEntry(int seat)=>_scopes.GetValueOrDefault(seat)?.RoundEntry;
    internal bool HasNativeEntries=>_scopes.Values.Any(s=>s.RoundEntry is not null);
}
