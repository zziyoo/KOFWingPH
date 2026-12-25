using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceTransferBinding(int Entry,string Corpus,int[] States,int[] Returns);
public sealed record SourceReceiverAir(int Animation,FixedRect[][] Elements);
public sealed record SourceTransferDomain(int Seat,int Width,int Height,int[] EmptyReceiverAnimations,SourceTransferBinding[] Bindings,SourceReceiverAir[] ReceiverAir,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool BindingRuntime=false);

public sealed partial class SourceObjectPlan
{
    private readonly Dictionary<(int Seat,int Entry),SourceTransferBinding> _transfers=new();
    private readonly Dictionary<(int Seat,string Corpus,int State),bool> _borrowable=new();
    private readonly Dictionary<(int Seat,int Animation),IReadOnlyList<FixedRect>[]> _receiverAir=new();
    private FighterDefinition? _transferP1,_transferP2;
    internal void BindPairedFighters(FighterDefinition? p1,FighterDefinition? p2) {
        if(!HasBorrowedStates && !HasTargetBinding)return;
        if(p1 is null || p2 is null || _transferP1 is not null)throw new ArgumentException("Transfer sidecars require two isolated fighter documents.");
        // A newly started SuperPause skips the normal object commit, even with
        // zero movable ticks. Reject an interaction whose latched request would be lost.
        if(HasTargetBinding && new[]{p1,p2}.Any(f=>f.Moves.Any(m=>m.SuperPause is not null)))
            throw new ArgumentException("TargetBind does not yet admit a paired roster with SuperPause startup moves.");
        if(HasTargetBinding)foreach(var fighter in new[]{p1,p2})foreach(var move in fighter.Moves)move.SourceProgram?.ValidateBoundTargetStateReads();
        (_transferP1,_transferP2)=(p1,p2);
    }
    internal bool HasTargetBinding {get;private set;}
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
        if(domains[0].BindingRuntime!=domains[1].BindingRuntime)
            throw new ArgumentException("TargetBind requires two isolated opt-in corpora.");
        HasTargetBinding=domains[0].BindingRuntime;
        if(HasTargetBinding && domains.Any(d=>d.Bindings.Length!=0))
            throw new ArgumentException("TargetBind and borrowed TargetState need a separate combined phase proof.");
        foreach(var dom in domains) {
            var own=rules.Where(r=>r.OwnerSeat==dom.Seat).Select(r=>_defs[r.TargetDefinitionId]).Distinct().Where(d=>d.HasHitStates).ToArray();
            var programs=own.SelectMany(d=>d.Machine!.States.Values).Select(x=>x.Program).ToArray();
            if(dom.ReceiverAir.Length>128 || !programs.Select(p=>p.Animation).ToHashSet().SetEquals(dom.ReceiverAir.Select(a=>a.Animation)) ||
               !dom.EmptyReceiverAnimations.ToHashSet().SetEquals(dom.ReceiverAir.Where(a=>a.Elements.All(e=>e.Length==0)).Select(a=>a.Animation)))
                throw new ArgumentException("Paired receiver AIR collision coverage is incomplete or inconsistent.");
            foreach(var air in dom.ReceiverAir) {
                if(air.Elements.Length is <1 or >128 || programs.Any(p=>p.Animation==air.Animation && p.FrameStarts.Count!=air.Elements.Length) ||
                    air.Elements.Any(e=>e.Length>16 || e.Any(b=>b.MinX>=b.MaxX || b.MinY>=b.MaxY)) ||
                    !_receiverAir.TryAdd((dom.Seat,air.Animation),air.Elements.Select(e=>(IReadOnlyList<FixedRect>)Array.AsReadOnly(e.ToArray())).ToArray()))
                    throw new ArgumentException("Invalid or duplicate paired receiver AIR collision timeline.");
            }
            var receiverDomain=domains.Single(d=>d.Seat==1-dom.Seat);
            var targets=rules.Where(r=>r.OwnerSeat==1-dom.Seat).Select(r=>_defs[r.TargetDefinitionId]).Distinct().ToArray();
            if(HasTargetBinding && (targets.Length==0 || targets.Any(r=>!r.HasHitStates || r.Input is not null ||
                !r.Machine!.States.TryGetValue(5050,out var fall) || fall.Header!=new SourceObjectHeader("A","H","N") ||
                r.Programs.Any(p=>!BoundReceiverProgram(p)))))
                throw new ArgumentException("TargetBind requires an actual, linked receiver-owned A/H/N fall State 5050.");
            if(HasTargetBinding)foreach(var target in targets)foreach(var p in target.Programs)p.ValidateBoundTargetStateReads();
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
    private static bool BoundReceiverProgram(SourceControllerProgram p)
    {
        if(p.InitialVelocitySet || p.SourceFloatMotion)return false;
        foreach(var c in p.Controllers) {
            if(c.Kind is "null" or "varset" or "varadd" or "changestate" or "selfstate" or "terminal")continue;
            if(p.State!=5050 || c.Kind!="veladd" || c.IgnoreHitPause || c.Values.Count!=1 ||
                !c.Values.TryGetValue("y",out var y) || y.GetProperty("kind").GetString()!="fixed" ||
                !int.TryParse(y.GetProperty("value").GetString(),out int raw) || raw is <65536 or >1048576 || raw%65536!=0 ||
                !Requires(c.Condition,"gethitvar","isbound","=") || !Requires(c.Condition,"gethitvar","hitshaketime","=") ||
                !Requires(c.Condition,"symbol","posysign","<"))
                return false;
        }
        return true;
        static bool Requires(JsonElement n,string expectedKind,string expectedValue,string comparison) {
            var kind=n.GetProperty("kind").GetString();var op=n.GetProperty("value").GetString();var args=n.GetProperty("args");
            if(kind=="group" && args.GetArrayLength()==1)return Requires(args[0],expectedKind,expectedValue,comparison);
            if(op=="&&" && (kind is "binary" or "group"))return args.EnumerateArray().Any(x=>Requires(x,expectedKind,expectedValue,comparison));
            return kind=="binary" && op==comparison && args.GetArrayLength()==2 &&
                args[0].GetProperty("kind").GetString()==expectedKind && args[0].GetProperty("value").GetString()==expectedValue &&
                args[1].GetProperty("kind").GetString()=="number" && args[1].GetProperty("value").GetString()=="0";
        }
    }

    internal IReadOnlyList<FixedRect> CombatHurtboxes(SourceObjectInstance item,SourceObjectCombatPhase phase)
    {
        if(item.Flow?.BorrowedCorpus is not null)return [];
        IReadOnlyList<FixedRect> local=phase.Hurtboxes;
        var definition=_defs[item.DefinitionId];
        if(definition.StateCombat is {} actor) {
            var program=definition.Machine!.States[item.StateNumber].Program;
            local=actor[item.StateNumber].Elements[AirElement(program,item.StateTicks)];
        } else if(_receiverAir.Count>0 && definition.HasHitStates) {
            var program=definition.Machine!.States[item.StateNumber].Program;
            if(!_receiverAir.TryGetValue((item.OwnerSeat,program.Animation),out var elements))
                throw new InvalidOperationException("Unlinked paired receiver AIR collision timeline.");
            local=elements[AirElement(program,item.StateTicks)];
        }
        var body=item.Combat!.Value;
        return local.Count==0?[]:Array.AsReadOnly(local.Select(b=>SourceObjectCombatProfile.Place(b,body.X,body.Y,item.Facing)).ToArray());
    }

    private static int AirElement(SourceControllerProgram program,int stateTicks)
    {
        int tick=Math.Max(0,stateTicks-1);
        if(program.ObjectLoopTick is int start && tick>=program.TotalFrames)
            tick=start+(tick-program.TotalFrames)%(program.TotalFrames-start);
        int element=program.FrameStarts.Count-1;
        while(program.FrameStarts[element]>tick)element--;
        return element;
    }

    internal void ValidateRootTransfers(FightRoster roster) {
        if((HasBorrowedStates || HasTargetBinding) && (!ReferenceEquals(_transferP1,roster.Player1) || !ReferenceEquals(_transferP2,roster.Player2)))
            throw new ArgumentException("TargetState requires its actual roster pair, not a same-numbered fighter corpus.");
        for(int seat=0;seat<2;seat++) {
            var f=seat==0?roster.Player1:roster.Player2;
            var declared=f.Moves.Where(m=>m.SourceProgram is not null).SelectMany(m=>m.SourceProgram!.Controllers)
                .Where(c=>c.Kind=="targetstate").Select(c=>int.Parse(c.Values["value"].GetProperty("value").GetString()!,System.Globalization.CultureInfo.InvariantCulture)).ToHashSet();
            if(!HasTargetBinding && f.Moves.Any(m=>m.SourceProgram?.Controllers.Any(c=>c.Kind=="targetbind")==true))
                throw new ArgumentException("Root TargetBind requires its explicit paired binding domain.");
            if(!declared.SetEquals(_transfers.Keys.Where(k=>k.Seat==seat).Select(k=>k.Entry)))
                throw new ArgumentException("Root TargetState sites and linked donor state corpora disagree.");
        }
    }
    internal SourceObjectTransfer RequestTransfer(SourceTargetIdentity issuer,SourceObjectInstance obj,int state) {
        if(issuer.InstanceId!=0 || issuer.Seat==obj.OwnerSeat || !HasHitStates(obj) || !_transfers.TryGetValue((issuer.Seat,state),out var binding))
            throw new InvalidOperationException("TargetState recipient or owned corpus is outside the paired domain.");
        return new(issuer.Seat,binding.Corpus,state);
    }
    internal SourceObjectTargetBinding RequestBinding(SourceTargetIdentity issuer,SourceObjectInstance obj,int ticks,int x,int y) {
        if(!HasTargetBinding || issuer.InstanceId!=0 || issuer.Seat!=1-obj.OwnerSeat || !HasHitStates(obj))
            throw new InvalidOperationException("TargetBind recipient is outside the paired domain.");
        return new(issuer,ticks,x,y);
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
