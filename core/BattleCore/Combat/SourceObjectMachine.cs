using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using System.Collections.ObjectModel;

namespace NewKOF.BattleCore.Combat;

/// <summary>Raw author declarations. Null means the pinned compiler's omitted default;
/// explicit U is a preserve instruction, never that default. Runtime only admits neutral helpers.</summary>
public sealed record SourceObjectHeader(string? Type,string? MoveType,string? Physics)
{
    internal string ResolveType(string previous)=>Type switch {null=>"S","U"=>previous,_=>Type};
    internal void Validate(SourceControllerProgram p,bool hitCapable=false)
    {
        if(Type is not (null or "U" or "S" or "C" or "A") || MoveType is not (null or "U" or "I") && !(hitCapable && MoveType=="H") ||
            Physics is not (null or "U" or "N"))
            throw new ArgumentException("Object header axis is outside the proven neutral state domain.");
        if(p.InitialStateType!=ResolveType("S") || p.InitialMoveType!=(MoveType=="H"?"H":"I") || p.InitialPhysics!="N")
            throw new ArgumentException("Raw object state header disagrees with program fields.");
    }
}

public sealed record SourceObjectStateEntry(SourceControllerProgram Program,SourceObjectHeader Header);

/// <summary>An authored state corpus. F46 binds selected borrowed bodies to a separately validated pair;
/// general readplayerid redirection is not supported. Missing state 0 is an error just like any other ID.</summary>
internal sealed class SourceObjectMachine
{
    public IReadOnlyDictionary<int,SourceObjectStateEntry> States {get;}
    private readonly Dictionary<int,HashSet<string>> _types=new();
    internal SourceObjectMachine(SourceObjectStateEntry entry,IEnumerable<SourceObjectStateEntry> additional,
        SourceObjectInputProfile? input,bool persistent,bool hitCapable=false,int? overrideEntry=null)
    {
        var rows=additional.Prepend(entry).Take(129).ToArray();
        if(rows.Length>128 || rows.Length>1 && !persistent)
            throw new ArgumentException("Multi-state logic objects require a persistent lifetime and at most 128 states.");
        var states=new Dictionary<int,SourceObjectStateEntry>();
        foreach(var row in rows) {
            var p=row.Program;row.Header.Validate(p,hitCapable);
            p.ValidateObjectLogic(input,machine:true,hitCapable:hitCapable);
            if(p.ObjectLoopTick.HasValue && !persistent)
                throw new ArgumentException("A looping authored AIR clock requires an explicit object lifecycle.");
            if(persistent)p.ValidatePersistentTimeline();
            if(!p.InitialVariables.OrderBy(x=>x.Key,StringComparer.Ordinal).SequenceEqual(
                entry.Program.InitialVariables.OrderBy(x=>x.Key,StringComparer.Ordinal)))
                throw new ArgumentException("Object states must agree on the instance's initial variable bank.");
            if(!states.TryAdd(p.State,row))throw new ArgumentException("Duplicate source object state.");
        }
        if(input is not null && input.ActiveChannels.Any(binding=>!rows.Any(row=>row.Program.Controllers.Any(c=>c.Kind=="varset" && c.Values.ContainsKey(binding.Slot)))))
            throw new ArgumentException("No reachable object input latch setter.");
        States=new ReadOnlyDictionary<int,SourceObjectStateEntry>(states);
        if(hitCapable && (entry.Program.InitialMoveType!="I" || new[]{5000,5010,5020,150,152,154}.Any(n=>
            !states.TryGetValue(n,out var s) || s.Program.InitialMoveType!="H" || s.Program.InitialStateType!=(n is 5020 or 154?"A":n is 5010 or 152?"C":"S"))))
            throw new ArgumentException("A hit-capable body requires its own complete S/C/A hit and guard state corpus.");
        foreach(var n in states.Keys)_types[n]=new();
        foreach(var row in rows)foreach(var t in row.Program.ObjectTargets())
            if(!states.ContainsKey(t))throw new ArgumentException("Unresolved object state target: "+t);
        // Finite closure on both state ID and entry posture; rejects a forged inherited posture at restore.
        var todo=new Queue<(int id,string type)>();todo.Enqueue((entry.Program.State,entry.Header.ResolveType("S")));
        if(hitCapable)foreach(var n in new[]{5000,5010,5020,150,152,154})todo.Enqueue((n,states[n].Header.ResolveType("S")));
        if(overrideEntry is int ov) {
            if(!hitCapable || !states.TryGetValue(ov,out var row) || row.Program.InitialMoveType!="H")
                throw new ArgumentException("Selected HitOverride needs its own closed H state entry.");
            todo.Enqueue((ov,row.Header.ResolveType("S")));
        }
        while(todo.TryDequeue(out var node)){
            if(!_types[node.id].Add(node.type))continue;
            foreach(var t in states[node.id].Program.ObjectTargets())todo.Enqueue((t,states[t].Header.ResolveType(node.type)));
        }
        if(_types.Any(x=>x.Value.Count==0))throw new ArgumentException("Unreachable object state in local corpus.");
    }
    internal bool Valid(SourceObjectInstance i)=>i.Flow is {} f && (f.BorrowedCorpus is not null || f.StateOwnerSeat==i.OwnerSeat) &&
        _types.TryGetValue(i.StateNumber,out var types) && types.Contains(i.Execution.StateType);
    internal SourceObjectStateEntry Target(SourceObjectInstance receiver,bool self,int state)
    {
        // ChangeState reads the currently executing state's owner. SelfState instead selects the
        // receiver's original corpus. A foreign scope must not be substituted with the root or seat 0.
        int corpus=self?receiver.OwnerSeat:receiver.Flow!.Value.StateOwnerSeat;
        if(corpus!=receiver.OwnerSeat || !States.TryGetValue(state,out var entry))
            throw new InvalidOperationException("Unavailable object state owner or target.");
        return entry;
    }
}

public sealed partial class SourceObjectPlan
{
    // One admitted local logic tick may visit several state-entry blocks; positive state changes
    // unwind the old list immediately and initialize+run the target at time=0 in this same tick.
    // The global instruction bound includes every visited block, including empty ones.
    private SourceObjectInstance? RunMachine(SourceObjectDefinition def,SourceObjectInstance item,
        RelativeInput? sampled,InputBits pressed,SourceObjectsState? visible,Action<string,int,bool> parent,
        int frame,ref int budget,HashSet<string>? latched,ObjectSpaceContext? space,IReadOnlyDictionary<string,int>? bank,Func<string,int> readParent,bool knockoutWon,SourceExplodFrame? effects=null,Func<int,int>? helperCount=null,Action<int,int,int,int,int>? signal=null,int matchPhase=2,bool timeWon=false,Action<string>? assert=null,bool matchOver=false,SourceTargetFrame? targets=null)
    {
        var machine=CurrentMachine(def,item);
        int life=checked(item.Flow!.Value.CompletedTicks+1);
        while(true) {
            var p=machine.States[item.StateNumber].Program;
            if((budget-=Math.Max(1,p.Controllers.Count))<0)throw new InvalidOperationException("Source object state transfer budget exceeded.");
            int? target=null;bool self=false;
            var action=p.AdvanceObjectLogic(item,sampled,pressed,def.Input,visible,parent,latched,
                transfer:(s,t)=>{self=s;target=t;},space:space,rootBank:bank,readParent:readParent,knockoutWon:knockoutWon,effects:effects,frame:frame,helperCount:helperCount,signal:signal,matchPhase:matchPhase,timeWon:timeWon,assert:assert,matchOver:matchOver,targets:targets);
            if(action.TerminalRequested)return null;
            if(target is null){
                int age=checked(item.StateTicks+1);
                if(!def.IndependentOfAirDuration && age>=p.TotalFrames)return null;
                return item with {Execution=action,StateTicks=age,Flow=item.Flow.Value with {CompletedTicks=life}};
            }
            var flow=item.Flow!.Value;
            if(self){machine=def.Machine!;flow=flow with {StateOwnerSeat=item.OwnerSeat,BorrowedCorpus=null};}
            if(!machine.States.TryGetValue(target.Value,out var entry) || flow.BorrowedCorpus is {} corpus &&
                !_borrowable.ContainsKey((flow.StateOwnerSeat,corpus,target.Value)))throw new InvalidOperationException("Unlinked state transition.");
            var program=entry.Program;
            item=item with {Flow=flow};
            item=item with {StateNumber=program.State,StateTicks=0,Execution=new(null,frame,
                action.Variables,Enumerable.Repeat(-1,program.Controllers.Count).ToArray(),-1,program.InitialMoveType,entry.Header.ResolveType(action.StateType))};
        }
    }
}
