using System.Globalization;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

/// <summary>Wire proof: bounded owned slots and the DEF-selected CNS round reset boundary, not initial values.</summary>
public sealed class SourceRootIntegerBank
{
    public IReadOnlyList<int> Slots {get;}
    public int PersistFrom {get;}
    internal string CorpusIdentity {get;}
    internal SourceRootIntegerBank(IEnumerable<int> slots,int persistFrom,string corpusIdentity)
    {
        var s=slots.Take(61).Order().ToArray();
        if(s.Length is <1 or >60 || s.Any(n=>n is <0 or >=60) || s.Distinct().Count()!=s.Length || persistFrom is <0 or >60)
            throw new ArgumentException("Invalid native source integer storage or round reset boundary.");
        Slots=Array.AsReadOnly(s);PersistFrom=persistFrom;CorpusIdentity=corpusIdentity;
    }
    internal IEnumerable<string> Keys=>Slots.Select(Key);
    internal static string Key(int slot)=>FormattableString.Invariant($"var({slot})");
}

public sealed partial class SourceObjectPlan
{
    internal bool HasNativeRootIntegers => _scopes.Values.Any(scope=>scope.NativeIntegers is not null);
    internal void ValidateNativeActionScopes(FightRoster roster)
    {
        foreach(var (seat,scope) in _scopes)if(scope.NativeIntegers is {} native)
            foreach(var move in roster.Fighter(seat).Moves)
                if(move.SourceProgram?.InitialVariables.Keys.Any(k=>k.StartsWith("var(",StringComparison.Ordinal) &&
                    k.EndsWith(')') && int.TryParse(k.AsSpan(4,k.Length-5),NumberStyles.None,CultureInfo.InvariantCulture,
                        out int index) && native.Slots.Contains(index))==true)
                    throw new ArgumentException("Action-local writer aliases the persistent root bank for "+move.MoveId);
    }

    // Old speculative banks still have no implicit entries. Only proof-bound native
    // owners materialize zero for an admitted slot; absence elsewhere remains a fault.
    private Dictionary<string,int>[] OwnedRootBanks(SourceObjectsState? previous, bool newRound=false, int carryMask=0)
    {
        var banks=CopyBanks(null);
        foreach(var (seat,scope) in _scopes)
            if(scope.NativeIntegers is {} native)
                foreach(var slot in native.Slots) {
                    string key=SourceRootIntegerBank.Key(slot);
                    bool retain=!newRound || (carryMask&(1<<seat))!=0 && slot>=native.PersistFrom;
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
