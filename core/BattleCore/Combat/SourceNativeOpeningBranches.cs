using System.Collections.ObjectModel;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>One final bounded sequence of actual same-Time own ChangeState sites.
/// Every listed target is independently owned; evaluation stops at the first true site.</summary>
internal sealed class SourceNativeOpeningBranches
{
    private sealed record Row(int Target,JsonElement Condition);
    private readonly Row[] _rows;
    private readonly IReadOnlyDictionary<int,SourceRootNeutralProgram> _states;
    private readonly SourceRootNeutralProgram _initial;
    internal int Tick {get;}
    internal int Count=>_rows.Length;
    internal bool UsesIdentity {get;}
    internal IReadOnlyList<string> ReadSlots {get;}
    internal IEnumerable<SourceRootNeutralProgram> Programs=>_states.Values;

    internal SourceNativeOpeningBranches(JsonElement document,SourceRootNeutralProgram initial) {
        UsesIdentity=document.TryGetProperty("identity",out var identity);
        if(UsesIdentity){
            Fields(document,"tick","rows","states","identity");
            if(identity.ValueKind!=JsonValueKind.True)throw new ArgumentException("Native opening branch identity needs explicit proof.");
        }else Fields(document,"tick","rows","states");
        _initial=initial;Tick=document.GetProperty("tick").GetInt32();
        if(Tick is <0 or >3600)throw new ArgumentException("Invalid native opening branch clock.");
        var states=new Dictionary<int,SourceRootNeutralProgram>();
        foreach(var state in document.GetProperty("states").EnumerateArray()){
            var p=SourceRootNeutralProgram.Parse(state);
            if(states.Count>=8||p.State is 0 or 5900||p.State==initial.State||!states.TryAdd(p.State,p))
                throw new ArgumentException("Invalid distinct native opening branch state.");
        }
        if(states.Count<2)throw new ArgumentException("Native opening branches need at least two real state programs.");
        _states=new ReadOnlyDictionary<int,SourceRootNeutralProgram>(states);
        var rows=new List<Row>();var slots=new SortedSet<string>(StringComparer.Ordinal);
        foreach(var r in document.GetProperty("rows").EnumerateArray()){
            Fields(r,"target","condition");int target=r.GetProperty("target").GetInt32();var condition=r.GetProperty("condition").Clone();
            if(rows.Count>=16||!states.ContainsKey(target))throw new ArgumentException("Native opening branch lacks its actual destination.");
            slots.UnionWith(initial.Program.ValidateNativeOpeningBranch(condition,Tick,UsesIdentity));
            rows.Add(new(target,condition));
        }
        if(rows.Count<2||!states.Keys.ToHashSet().SetEquals(rows.Select(r=>r.Target)))
            throw new ArgumentException("Native opening branch table has an unowned or unused program.");
        if(UsesIdentity!=rows.Any(r=>SourceControllerProgram.HasNativeOpeningBranchIdentity(r.Condition)))
            throw new ArgumentException("Native opening branch identity proof does not match its actual predicates.");
        _rows=rows.ToArray();ReadSlots=Array.AsReadOnly(slots.ToArray());
    }

    internal SourceRootNeutralProgram? Program(int state)=>_states.GetValueOrDefault(state);
    private int Select(IReadOnlyDictionary<string,int> bank,Action? charge=null,Func<string,string,bool>? identityMatch=null){
        if(UsesIdentity&&identityMatch is null)throw new ArgumentException("Missing actual paired native opening identity.");
        for(int i=0;i<_rows.Length;i++){
            charge?.Invoke();
            if(_initial.Program.EvaluateNativeOpeningBranch(_rows[i].Condition,Tick,bank,identityMatch))return i;
        }
        return -1;
    }

    internal NativeOpeningBranchReceipt Choose(int frame,int stateTick,IReadOnlyDictionary<string,int>? bank,Action charge,Func<string,string,bool>? identityMatch=null){
        if(stateTick!=Tick||frame!=Tick||bank is null)throw new ArgumentException("Native opening branch is outside its real initial state clock.");
        var captured=new SortedDictionary<string,int>(StringComparer.Ordinal);
        foreach(string slot in ReadSlots){
            if(!bank.TryGetValue(slot,out int value))throw new ArgumentException("Missing actual own integer branch operand.");
            captured.Add(slot,value);
        }
        int index=Select(captured,charge,identityMatch);
        return new(_initial.State,frame,index,index<0?_initial.State:_rows[index].Target,captured);
    }

    // This is a reproducible source predicate receipt, not an authenticated
    // external history. Retain the real observed own values so the ordered
    // choice is verified rather than trusting a serialized target/index.
    internal void Verify(NativeOpeningBranchReceipt receipt,Func<string,string,bool>? identityMatch=null){
        if(receipt.FromState!=_initial.State||receipt.AtFrame!=Tick||!ReadSlots.SequenceEqual(receipt.Bank.Keys))
            throw new ArgumentException("Native opening branch receipt belongs to a different owned clock or bank.");
        int index;
        try{index=Select(receipt.Bank,identityMatch:identityMatch);}
        catch(SourceObjectReadException error){throw new ArgumentException("Native opening branch receipt has an out-of-domain integer operand.",error);}
        if(receipt.Index!=index||receipt.TargetState!=(index<0?_initial.State:_rows[index].Target))
            throw new ArgumentException("Native opening branch receipt does not match the first actual eligible site.");
    }

    private static void Fields(JsonElement row,params string[] fields){
        if(row.ValueKind!=JsonValueKind.Object||row.EnumerateObject().Count()!=fields.Length||
           !row.EnumerateObject().Select(x=>x.Name).ToHashSet(StringComparer.Ordinal).SetEquals(fields))
            throw new ArgumentException("Invalid native opening branch fields.");
    }
}
