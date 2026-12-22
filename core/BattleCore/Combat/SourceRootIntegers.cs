using System.Globalization;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

/// <summary>Wire proof: bounded owned slots and the DEF-selected CNS round reset boundary, not initial values.</summary>
public sealed class SourceRootIntegerBank
{
    public IReadOnlyList<int> Slots {get;}
    public int PersistFrom {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<int>? FloatSlots {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? FloatPersistFrom {get;}
    internal string CorpusIdentity {get;}
    internal SourceRootIntegerBank(IEnumerable<int> slots,int persistFrom,string corpusIdentity,IEnumerable<int>? floatSlots=null,int? floatPersistFrom=null)
    {
        var s=slots.Take(61).Order().ToArray();
        if(s.Length is <1 or >60 || s.Any(n=>n is <0 or >=60) || s.Distinct().Count()!=s.Length || persistFrom is <0 or >60)
            throw new ArgumentException("Invalid native source integer storage or round reset boundary.");
        if((floatSlots is null)!=(floatPersistFrom is null))throw new ArgumentException("Incomplete native float policy.");
        if(floatSlots is not null){
            var f=floatSlots.Take(61).Order().ToArray();
            int window=f.Any(i=>i>=40)?60:40;
            if(f.Length is <1 or >60 || f.Any(i=>i is <0 or >=60) || f.Distinct().Count()!=f.Length || floatPersistFrom<0 || floatPersistFrom>window)
                throw new ArgumentException("Invalid bounded source float storage.");
            FloatSlots=Array.AsReadOnly(f);FloatPersistFrom=floatPersistFrom;
        }
        Slots=Array.AsReadOnly(s);PersistFrom=persistFrom;CorpusIdentity=corpusIdentity;
    }
    internal IEnumerable<(string Key,bool Persists)> Cells=>Slots.Select(n=>(Key(n),n>=PersistFrom))
        .Concat((FloatSlots??[]).Select(n=>(FormattableString.Invariant($"fvar({n})"),n>=FloatPersistFrom!.Value)));
    internal IEnumerable<string> Keys=>Cells.Select(c=>c.Key);
    internal static bool SafeFloatWrite(System.Text.Json.JsonElement node) {
        if(node.GetProperty("kind").GetString()=="unary" && node.GetProperty("value").GetString()=="-" && node.GetProperty("args").GetArrayLength()==1)
            node=node.GetProperty("args")[0];
        return node.GetProperty("kind").GetString()=="number" && node.GetProperty("args").GetArrayLength()==0 &&
            int.TryParse(node.GetProperty("value").GetString(),NumberStyles.None,CultureInfo.InvariantCulture,out var n) && n<=16777216;
    }
    internal bool ContainsAlias(string s){
        bool f=s.StartsWith("fvar(",StringComparison.Ordinal);
        int offset=f?5:4;
        return (f||s.StartsWith("var(",StringComparison.Ordinal)) && s.EndsWith(')') &&
            int.TryParse(s.AsSpan(offset,s.Length-offset-1),NumberStyles.None,CultureInfo.InvariantCulture,out int n)
            && (f?FloatSlots?.Contains(n)==true:Slots.Contains(n));
    }
    internal static string Key(int slot)=>FormattableString.Invariant($"var({slot})");
}

public sealed partial class SourceObjectPlan
{
    internal bool HasNativeRootIntegers => _scopes.Values.Any(scope=>scope.NativeIntegers is not null);
    internal void ValidateNativeActionScopes(FightRoster roster)
    {
        foreach(var (seat,scope) in _scopes)if(scope.NativeIntegers is {} native)
            foreach(var move in roster.Fighter(seat).Moves)
                if(move.SourceProgram?.InitialVariables.Keys.Any(k=>native.ContainsAlias(k) ||
                    native.FloatSlots?.Any(n=>n>=40)==true && !SourceSparseRootBank.Cell(k,out _,out _))==true)
                    throw new ArgumentException("Action-local writer aliases the persistent root bank for "+move.MoveId);
    }

    // Old speculative banks still have no implicit entries. Only proof-bound native
    // owners materialize zero for an admitted slot; absence elsewhere remains a fault.
    private Dictionary<string,int>[] OwnedRootBanks(SourceObjectsState? previous, bool newRound=false, int carryMask=0)
    {
        var banks=CopyBanks(null);
        foreach(var (seat,scope) in _scopes)
            if(scope.NativeIntegers is {} native)
                foreach(var (key,persists) in native.Cells) {
                    bool retain=!newRound || (carryMask&(1<<seat))!=0 && persists;
                    banks[seat].Add(key,retain && previous?.RootVariables?[seat].TryGetValue(key,out int value)==true?value:0);
                }
        return banks;
    }
    internal SourceObjectsState? RetainNativeVerdictGlobals(SourceObjectsState? previous,GlobalFrame? globals)
    {
        if(previous is null || globals is null || !HasNativeRootIntegers)return previous;
        var banks=CopyBanks(previous);
        foreach(var (seat,scope) in _scopes)
            if(scope.NativeIntegers is {} native)
                foreach(var key in native.Keys)
                    banks[seat][key]=globals.View.RootVariables![seat][key];
        return new(previous.PlanFingerprint,previous.NextInstanceId,previous.Instances,previous.InputModel,previous.CombatModel,
            banks,previous.PauseClockModel,previous.SpaceModel,previous.MachineModel,previous.FloatMotionModel) {
            PhaseModel=previous.PhaseModel,Explods=previous.Explods,Signals=previous.Signals,Assertions=previous.Assertions,BarAssertion=previous.BarAssertion};
    }
    internal SourceObjectsState BirthRootIntegerDomain(SourceObjectsState? previous,SourceObjectPlan? previousPlan,int carryMask)
    {
        if(!HasNativeRootIntegers)throw new InvalidOperationException("This source plan has no native root integer storage.");
        if(previous is null || previousPlan is null)carryMask=0;
        else {
            // An old whole-roster envelope is valid only against its old plan.
            // Compare each seat's exact root corpus separately: a changed
            // opponent must not wipe the untouched logical combatant's tail.
            previousPlan.ValidateStart(previous);
            for(int seat=0;seat<2;seat++) {
                string? oldIdentity=previousPlan._scopes.GetValueOrDefault(seat)?.NativeIntegers?.CorpusIdentity;
                string? currentIdentity=_scopes.GetValueOrDefault(seat)?.NativeIntegers?.CorpusIdentity;
                if(oldIdentity is null || !String.Equals(currentIdentity,oldIdentity,StringComparison.Ordinal))
                    carryMask&=~(1<<seat);
            }
        }
        return new(_fingerprint,1,[],_inputModel,_combatModel,OwnedRootBanks(previous,true,carryMask),
            _pauseClockModel,_spaceModel,_machineModel,_floatMotionModel) {PhaseModel=PhaseModel};
    }
}
