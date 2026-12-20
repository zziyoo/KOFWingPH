using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceTransferBinding(int Entry,string Corpus,int[] States,int[] Returns);
public sealed record SourceTransferDomain(int Seat,int Width,int Height,int[] EmptyReceiverAnimations,SourceTransferBinding[] Bindings);

public sealed partial class SourceObjectPlan
{
    private readonly Dictionary<(int Seat,int Entry),SourceTransferBinding> _transfers=new();
    private readonly Dictionary<(int Seat,string Corpus,int State),bool> _borrowable=new();
    private FighterDefinition? _transferP1,_transferP2;
    internal void BindPairedFighters(FighterDefinition? p1,FighterDefinition? p2) {
        if(!HasBorrowedStates)return;
        if(p1 is null || p2 is null || _transferP1 is not null)throw new ArgumentException("Transfer sidecars require two isolated fighter documents.");
        (_transferP1,_transferP2)=(p1,p2);
    }
    internal bool HasBorrowedStates=>_transfers.Count>0;
    private static bool LocalBorrowedExpression(System.Text.Json.JsonElement n)
    {
        string? kind=n.GetProperty("kind").GetString(),value=n.GetProperty("value").GetString();
        return (kind=="number" || kind=="symbol" && (value=="time" || SourceControllerProgram.IsSourceVariable(value!)) ||
            kind is "group" or "binary" or "unary") && n.GetProperty("args").EnumerateArray().All(LocalBorrowedExpression);
    }
    private void LinkTransfers(SourceTransferDomain[] domains,IReadOnlyList<SourceObjectSpawnRule> rules)
    {
        if(domains.Length==0)return;
        if(domains.Length!=2 || domains.Select(d=>d.Seat).Order().SequenceEqual(new[]{0,1})==false ||
           domains.Any(d=>d.Width is <1 or >4096 || d.Height is <1 or >4096 || d.EmptyReceiverAnimations.Length>512 || d.EmptyReceiverAnimations.Any(n=>n<0) || d.EmptyReceiverAnimations.Distinct().Count()!=d.EmptyReceiverAnimations.Length) ||
           domains.Select(d=>(d.Width,d.Height)).Distinct().Count()!=1)
            throw new ArgumentException("TargetState requires a paired, equal authored localcoord.");
        foreach(var dom in domains) {
            var receiverDomain=domains.Single(d=>d.Seat==1-dom.Seat);
            var targets=rules.Where(r=>r.OwnerSeat==1-dom.Seat).Select(r=>_defs[r.TargetDefinitionId]).Distinct().ToArray();
            foreach(var d in dom.Bindings) {
                if(!rules.Any(r=>r.OwnerSeat==dom.Seat && r.TargetDefinitionId==d.Corpus) || !_defs.TryGetValue(d.Corpus,out var donor) || !donor.HasHitStates ||
                   !d.States.Contains(d.Entry) || d.States.Length is <1 or >128 || d.Returns.Length is <1 or >128 ||
                   d.States.Distinct().Count()!=d.States.Length || d.Returns.Distinct().Count()!=d.Returns.Length ||
                   targets.Length==0 || targets.Any(r=>!r.HasHitStates || r.Input is not null) || !_transfers.TryAdd((dom.Seat,d.Entry),d))
                    throw new ArgumentException("Missing or ambiguous TargetState corpus.");
                var todo=new Queue<int>();todo.Enqueue(d.Entry);var reached=new HashSet<int>();var exits=new HashSet<int>();
                while(todo.TryDequeue(out int n)) {
                    if(!reached.Add(n))continue;
                    if(!d.States.Contains(n)||!donor.Machine!.States.TryGetValue(n,out var row) ||row.Header!=new SourceObjectHeader("S","H","N"))
                        throw new ArgumentException("Borrowed state must be a closed S/H/N program.");
                    var p=row.Program;
                    foreach(var c in p.Controllers) {
                        if(c.IgnoreHitPause || c.Kind is not ("varset" or "varadd" or "changestate" or "selfstate") || !LocalBorrowedExpression(c.Condition) || c.Values.Values.Any(v=>!LocalBorrowedExpression(v)))
                            throw new ArgumentException("Unproved borrowed controller or pause admission.");
                        if(c.Kind=="changestate")todo.Enqueue(int.Parse(c.Values["target"].GetProperty("value").GetString()!,System.Globalization.CultureInfo.InvariantCulture));
                        if(c.Kind=="selfstate")exits.Add(int.Parse(c.Values["target"].GetProperty("value").GetString()!,System.Globalization.CultureInfo.InvariantCulture));
                    }
                    // Native StateDef.anim selects receiver-owned animation. Private renderer
                    // uses the receiver definition and its AIR; never substitute donor sprites.
                    foreach(var receiver in targets) {
                        var anim=receiver.Machine!.States.Values.Where(x=>x.Program.Animation==p.Animation).ToArray();
                        if(!receiver.Program.InitialVariables.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(p.InitialVariables.Keys) || p.InitialVelocitySet || p.SourceFloatMotion || !receiverDomain.EmptyReceiverAnimations.Contains(p.Animation) || p.Animation==receiver.Program.Animation || anim.Length==0 ||
                           !anim.All(x=>x.Program.TotalFrames==p.TotalFrames && x.Program.FrameStarts.SequenceEqual(p.FrameStarts) &&
                               x.Program.ObjectLoopTick==p.ObjectLoopTick))
                            throw new ArgumentException("Receiver variable bank or authored animation clock cannot accept borrowed body.");
                    }
                    _borrowable[(dom.Seat,d.Corpus,n)]=true;
                }
                if(!reached.SetEquals(d.States)||!exits.SetEquals(d.Returns) || targets.Any(r=>exits.Any(n=>!r.Machine!.States.ContainsKey(n))))
                    throw new ArgumentException("Borrowed dependency closure or receiver SelfState target is incomplete.");
            }
        }
    }
    internal void ValidateRootTransfers(FightRoster roster) {
        if(HasBorrowedStates && (!ReferenceEquals(_transferP1,roster.Player1) || !ReferenceEquals(_transferP2,roster.Player2)))
            throw new ArgumentException("TargetState requires its actual roster pair, not a same-numbered fighter corpus.");
        for(int seat=0;seat<2;seat++) {
            var f=seat==0?roster.Player1:roster.Player2;
            var declared=f.Moves.Where(m=>m.SourceProgram is not null).SelectMany(m=>m.SourceProgram!.Controllers)
                .Where(c=>c.Kind=="targetstate").Select(c=>int.Parse(c.Values["value"].GetProperty("value").GetString()!,System.Globalization.CultureInfo.InvariantCulture)).ToHashSet();
            if(!declared.SetEquals(_transfers.Keys.Where(k=>k.Seat==seat).Select(k=>k.Entry)))
                throw new ArgumentException("Root TargetState sites and linked donor state corpora disagree.");
        }
    }
    internal SourceObjectTransfer RequestTransfer(SourceTargetIdentity issuer,SourceObjectInstance obj,int state) {
        if(issuer.InstanceId!=0 || issuer.Seat==obj.OwnerSeat || !HasHitStates(obj) || !_transfers.TryGetValue((issuer.Seat,state),out var binding))
            throw new InvalidOperationException("TargetState recipient or owned corpus is outside the paired domain.");
        return new(issuer.Seat,binding.Corpus,state);
    }
    private bool ValidRequest(SourceObjectInstance obj,SourceObjectTransfer r)=>
        obj.OwnerSeat!=r.Seat && _transfers.TryGetValue((r.Seat,r.State),out var d) && d.Corpus==r.Corpus;
    private SourceObjectMachine CurrentMachine(SourceObjectDefinition def,SourceObjectInstance item)=>
        item.Flow?.BorrowedCorpus is {} id && item.Flow is {} flow ?
            _borrowable.ContainsKey((flow.StateOwnerSeat,id,item.StateNumber)) && item.OwnerSeat!=flow.StateOwnerSeat ? _defs[id].Machine! :
            throw new InvalidOperationException("Unlinked borrowed state owner or program.") : def.Machine!;
    internal SourceObjectInstance ActivateTransfer(SourceObjectInstance o,int frame) {
        if(o.PendingTransfer is not {} r)return o;
        if(!ValidRequest(o,r))throw new InvalidOperationException("Unbound pending TargetState.");
        var entry=_defs[r.Corpus].Machine!.States[r.State];
        return o with {StateNumber=r.State,StateTicks=0,PendingTransfer=null,Flow=o.Flow!.Value with {StateOwnerSeat=r.Seat,BorrowedCorpus=r.Corpus},
            Combat=o.Combat!.Value with {CombatState=r.State},Execution=new(null,frame,o.Execution.Variables,
                Enumerable.Repeat(-1,entry.Program.Controllers.Count).ToArray(),-1,entry.Program.InitialMoveType,entry.Header.ResolveType(o.Execution.StateType))};
    }
}
