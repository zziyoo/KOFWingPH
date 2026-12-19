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
        var scoped=step.State with {SourceTargetRoundSerial=before.SourceTargetRoundSerial??1};
        var rows=(before.SourceTargets??[]).Where(r=>!Disappeared(before,scoped,r.Attacker) && !Disappeared(before,scoped,r.Target));
        var state=InstallTargets(scoped,rows);
        return new(step.FrameBefore,step.FrameAfter,step.Input,state,step.Contacts,step.Events,step.EventAnchors,
            step.ContactBoxes,step.ObjectContacts,step.TargetAcquisitions);
    }
    private static bool Disappeared(BattleState before,BattleState after,SourceTargetIdentity identity)=>
        SourceTargetRelations.Resolve(before,identity) is not null && SourceTargetRelations.Resolve(after,identity) is null;
    private static BattleState InstallTargets(BattleState state,IEnumerable<SourceTargetRelation> rows)
    {
        var forward=SourceTargetRelations.Forward(rows);
        var result=state with {SourceTargets=forward,SourceTargetedBy=SourceTargetRelations.Reverse(forward)};
        SourceTargetRelations.Validate(result);return result;
    }
    private BattleState CommitTargetPhases(BattleState before,BattleState after,FighterState[] actionRoots,
        CombatSettlement?[] accepted,ObjectCombatFrame? objects)
    {
        if(!TracksTargets(before))return after;
        after=after with {SourceTargetRoundSerial=before.SourceTargetRoundSerial??1};
        var rows=new List<SourceTargetRelation>();
        foreach(var relation in before.SourceTargets??[]) {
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
            Add(attacker,SourceTargetIdentity.Root(before,seat));
        }
        foreach(var id in objects?.IncomingHits.Where(p=>p.Value.OverrideState is null).Select(p=>p.Key)??Enumerable.Empty<int>()) {
            var receiver=objects!.Active.Single(i=>i.InstanceId==id);
            Add(SourceTargetIdentity.Root(before,1-receiver.OwnerSeat),SourceTargetIdentity.Object(receiver,before.SourceTargetRoundSerial??1));
        }
        return InstallTargets(after,rows);

        void Add(SourceTargetIdentity attacker,SourceTargetIdentity target) {
            // Acceptance on an old bounded body's final tick may have a receipt but no live
            // entity at commit. Destruction invalidates both directions, not the history.
            if(SourceTargetRelations.Resolve(after,attacker) is null || SourceTargetRelations.Resolve(after,target) is null)return;
            if(!rows.Any(r=>r.Attacker==attacker && r.Target==target))rows.Add(new(attacker,target,before.Frame));
        }
    }
}
