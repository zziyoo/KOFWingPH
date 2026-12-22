using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

/// <summary>One own-actor bounded VarRangeSet in the selected positive state. Not the native pre-state bank reset.</summary>
public sealed record SourceEntryWrite(int First,int Last,int Operand,bool Floating,bool FirstTeamRound)
{
    internal IEnumerable<string> Keys(){
        if(First<0 || Last<First || Last>=(Floating?40:60) || Floating && Math.Abs((long)Operand)>16_777_216)
            throw new ArgumentException("Unproved native root entry range.");
        return Enumerable.Range(First,Last-First+1).Select(n=>FormattableString.Invariant($"{(Floating?"fvar":"var")}({n})"));
    }
}
public sealed class SourceNativeRoundEntry
{
    public int FirstAnimation {get;}
    public int Target {get;}
    public IReadOnlyList<SourceEntryWrite> Writes {get;}
    internal SourceNativeRoundEntry(int first,int target,IEnumerable<SourceEntryWrite> writes) {
        FirstAnimation=first;Target=target;Writes=Array.AsReadOnly(writes.Take(33).ToArray());
        if(first<0 || target is <0 or >9999999 or 5900 || Writes.Count is <1 or >32)throw new ArgumentException("Unproved native root entry.");
        foreach(var w in Writes)_=w.Keys();
    }
    internal static bool OwnEarlyCondition(System.Text.Json.JsonElement expr){
        var kind=expr.GetProperty("kind").GetString();var value=expr.GetProperty("value").GetString();
        return kind switch {
            "number"=>true,"symbol"=>value=="gametime",
            "rootvar"=>value is "var" or "fvar",
            "binary" or "group" or "unary"=>expr.GetProperty("args").EnumerateArray().All(OwnEarlyCondition),
            _=>false
        };
    }
    internal void Bind(SourceRootIntegerBank? native,SourceRootNeutralProgram? neutral) {
        if(native is null || neutral is null || neutral.State!=Target || neutral.InitialAnimation!=FirstAnimation || !neutral.HasAnimation(FirstAnimation) ||
            neutral.Automatic.Length!=0 || neutral.PrefixCopies.Length!=0 || neutral.OpeningPalette is not null ||
            Writes.SelectMany(w=>w.Keys()).Except(native.Keys,StringComparer.Ordinal).Any())
            throw new ArgumentException("Unbound source root entry actor, native animation, owned writes or target.");
    }
}
public sealed partial class SourceObjectPlan
{
    internal SourceNativeRoundEntry? NativeEntry(int seat)=>_scopes.GetValueOrDefault(seat)?.RoundEntry;
    internal bool HasNativeEntries=>_scopes.Values.Any(s=>s.RoundEntry is not null);
}
