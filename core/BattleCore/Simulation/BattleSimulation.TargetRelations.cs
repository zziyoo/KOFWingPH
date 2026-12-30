using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private bool TracksTargets(BattleState s)=>_manageSourceTargets && (s.Frame==0 || s.SourceTargets is not null);
    internal bool ManagesSourceTargets=>_manageSourceTargets;
    private static bool HoldsOrdinaryTarget(SourceTargetEntity receiver)=>receiver.Object is {} obj
        ? obj.Execution.MoveType=="H" && obj.StateNumber!=5150
        : receiver.Fighter!.Value.LogicState is FighterLogicState.Hitstun or FighterLogicState.Blockstun or
            FighterLogicState.AirHitstun or FighterLogicState.AirBlockstun or FighterLogicState.Knockdown;

    // Frozen/paused paths do not acquire or infer an update phase. Actual removal is still
    // handled as destruction, independently from an ordinary receiver state exit.
    private BattleStepResult FinishTargetEnvelope(BattleState before,BattleStepResult step)
    {
        if(!TracksTargets(before) || step.State.SourceTargets is not null)return step;
        var scoped=step.State with {SourceTargetSelection=_targetSelection?true:null,SourceTargetRoundSerial=before.SourceTargetRoundSerial??1};
        var rows=(before.SourceTargets??[]).Where(r=>!Disappeared(before,scoped,r.Attacker) && !Disappeared(before,scoped,r.Target));
        var state=InstallTargets(scoped,rows);
        return new(step.FrameBefore,step.FrameAfter,step.Input,state,step.Contacts,step.Events,step.EventAnchors,
            step.ContactBoxes,step.ObjectContacts,step.TargetAcquisitions, step.ProjectileRemovals);
    }
    private static bool Disappeared(BattleState before,BattleState after,SourceTargetIdentity identity)=>
        SourceTargetRelations.Resolve(before,identity) is not null && SourceTargetRelations.Resolve(after,identity) is null;
    private static BattleState InstallTargets(BattleState state,IEnumerable<SourceTargetRelation> rows)
    {
        if(state.SourceTargetSelection==true)rows=rows.GroupBy(r=>r.Attacker).SelectMany(g=>g.OrderBy(r=>r.SelectionOrder).Select((r,i)=>r with {SelectionOrder=i}));
        var forward=SourceTargetRelations.Forward(rows);
        var result=state with {SourceTargets=forward,SourceTargetedBy=SourceTargetRelations.Reverse(forward)};
        SourceTargetRelations.Validate(result);return result;
    }
    private BattleState CommitTargetPhases(BattleState before,BattleState after,FighterState[] actionRoots,
        CombatSettlement?[] accepted,ObjectCombatFrame? objects,SourceTargetFrame? targets)
    {
        if(!TracksTargets(before))return after;
        after=after with {SourceTargetSelection=_targetSelection?true:null,SourceTargetRoundSerial=before.SourceTargetRoundSerial??1};
        var rows=new List<SourceTargetRelation>();
        foreach(var relation in targets?.Rows??PreparedTargetRows(before)) {
            // prepare reads committed receiver state. Missing IDs remain retained raw data,
            // never a fake root entity; explicit destruction below removes known entities.
            var receiver=SourceTargetRelations.Resolve(before,relation.Target);
            if(receiver is not null && !HoldsOrdinaryTarget(receiver))continue;
            // update observes state controllers that ran this frame, before collision reacquisition.
            if(receiver?.Object is {} old) {
                if(objects?.Actors.TryGetValue(old.InstanceId,out var actor)==true) {
                    if(actor is null || !HoldsOrdinaryTarget(new(null,actor)))continue;
                }
            } else if(receiver?.Fighter is not null && !HoldsOrdinaryTarget(new(actionRoots[relation.TargetSeat],null)))continue;
            if(Disappeared(before,after,relation.Attacker) || Disappeared(before,after,relation.Target))continue;
            rows.Add(relation);
        }
        for(int seat=0;seat<2;seat++) {
            if(accepted[seat] is not {} contact)continue;
            var attacker=contact.SourceObjectId is int id
                ? SourceTargetIdentity.Object(objects!.Active.Single(i=>i.InstanceId==id),before.SourceTargetRoundSerial??1)
                : SourceTargetIdentity.Root(before,1-seat);
            int hitId=contact.SourceObjectId is int objectId?_sourceObjects!.TargetSelectionId(objects!.Active.Single(i=>i.InstanceId==objectId)):
                _roster.Fighter(1-seat).FindMoveById(contact.MoveId)?.SourceProgram?.TargetSelectionId(actionRoots[1-seat].SourceAction)??0;
            Add(attacker,SourceTargetIdentity.Root(before,seat),hitId);
        }
        foreach(var id in objects?.IncomingHits.Select(p=>p.Key)??Enumerable.Empty<int>()) {
            var receiver=objects!.Active.Single(i=>i.InstanceId==id);
            var f=actionRoots[1-receiver.OwnerSeat];
            int hitId=_roster.Fighter(1-receiver.OwnerSeat).FindMoveByIdOrNull(f.MoveId)?.SourceProgram?.TargetSelectionId(f.SourceAction)??0;
            Add(SourceTargetIdentity.Root(before,1-receiver.OwnerSeat),SourceTargetIdentity.Object(receiver,before.SourceTargetRoundSerial??1),hitId,objects.IncomingHits[id].OverrideState is null);
        }
        return InstallTargets(after,rows);

        void Add(SourceTargetIdentity attacker,SourceTargetIdentity target,int hitId,bool acquire=true) {
            if(_targetSelection)for(int i=0;i<rows.Count;i++)if(rows[i].Target==target)rows[i]=rows[i] with {HitId=hitId};
            if(!acquire)return;
            // Acceptance on an old bounded body's final tick may have a receipt but no live
            // entity at commit. Destruction invalidates both directions, not the history.
            if(SourceTargetRelations.Resolve(after,attacker) is null || SourceTargetRelations.Resolve(after,target) is null)return;
            if(!rows.Any(r=>r.Attacker==attacker && r.Target==target))rows.Add(new(attacker,target,before.Frame){HitId=_targetSelection?hitId:null,SelectionOrder=_targetSelection?rows.Count(r=>r.Attacker==attacker):null});
        }
    }

    // Native prepare uses last-item replacement; receiver update uses stable removal.
    // Snapshot sorting is never the Target redirect traversal order.
    private IEnumerable<SourceTargetRelation> PreparedTargetRows(BattleState before)
    {
        if(!_targetSelection)return before.SourceTargets??[];
        var result=new List<SourceTargetRelation>();
        foreach(var group in (before.SourceTargets??[]).GroupBy(r=>r.Attacker)) {
            var rows=group.OrderBy(r=>r.SelectionOrder).ToList();int i=0;
            while(i<rows.Count) {
                var receiver=SourceTargetRelations.Resolve(before,rows[i].Target);
                if(receiver is not null && !HoldsOrdinaryTarget(receiver)) {rows[i]=rows[^1];rows.RemoveAt(rows.Count-1);}
                else i++;
            }
            result.AddRange(rows.Select((r,n)=>r with {SelectionOrder=n}));
        }
        return result;
    }
}
