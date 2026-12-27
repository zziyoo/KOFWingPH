using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceObjectPlan
{
    // The same closed-state executor as neutral objects, in the pre-collision action phase.
    // This capability deliberately admits no parent writes, root reads, effects or state borrowing.
    internal SourceObjectInstance? AdvanceHitActor(SourceObjectInstance item,SourceObjectsState visible,
        IReadOnlyList<FighterState> roots,StageDefinition stage,int frame,ref int scans,SourceTargetFrame? targets=null,SourceRandomFrame? random=null)
    {
        var def=_defs[item.DefinitionId];
        var body=item.Combat!.Value;
        var space=new ObjectSpaceContext(new(body.X,body.Y,body.VelocityX,body.VelocityY),item.Facing,
            roots[item.OwnerSeat].PositionX,roots[1-item.OwnerSeat].PositionX,stage.GroundY);
        int budget=_controllerBudget-scans;
        var result=RunMachine(def,item,null,InputBits.None,visible,
            (_,_,_)=>throw new InvalidOperationException("Unproved get-hit parent write."),frame,ref budget,null,space,null,
            _=>throw new InvalidOperationException("Unproved get-hit parent read."),false,targets:targets,random:random);
        scans=_controllerBudget-budget;
        if(result is null)return null;
        if(result.GetHit is {} hit) {
            int shake=result.Execution.MoveType=="H"?Math.Max(0,hit.ShakeTime-1):0;
            result=result with {GetHit=hit with {ShakeTime=shake,HitTime=shake==0 && hit.HitTime>=0?hit.HitTime-1:hit.HitTime}};
        }
        var p=space.Pose;
        return result with {Facing=space.Facing,Combat=body with {X=p.X,Y=p.Y,VelocityX=p.VelocityX,
            VelocityY=p.VelocityY,Tick=result.StateTicks-1,CombatState=result.StateNumber,
            HitGroups=def.StateCombat is not null && result.Execution.StartedFrame!=item.Execution.StartedFrame?0:body.HitGroups}};
    }

    internal SourceObjectInstance InterruptTargetBinding(SourceObjectInstance receiver,int frame)
    {
        var target=_defs[receiver.DefinitionId].Machine!.Target(receiver,true,5050);
        return receiver with {StateNumber=5050,StateTicks=0,TargetBinding=null,PendingTransfer=null,
            Flow=receiver.Flow!.Value with {BorrowedCorpus=null,StateOwnerSeat=receiver.OwnerSeat},
            Combat=receiver.Combat!.Value with {CombatState=5050},
            Execution=new(null,frame,receiver.Execution.Variables,
                Enumerable.Repeat(-1,target.Program.Controllers.Count).ToArray(),-1,"H","A")};
    }

    internal SourceObjectInstance EnterGetHit(SourceObjectInstance receiver,SourceObjectHitResponse response,int frame)
    {
        var hit=response.Data;
        var def=_defs[receiver.DefinitionId];
        if(!def.HasHitStates)throw new InvalidOperationException("No receiver-owned get-hit corpus.");
        if(response.KeepState)return receiver with {TargetBinding=null,GetHit=hit with {HitTime=receiver.GetHit?.HitTime??-1,Guarded=receiver.GetHit?.Guarded??false}};
        string type=receiver.Execution.StateType;
        int state=response.OverrideState??(hit.Guarded?(type=="A"?154:type=="C"?152:150):(type=="A"?5020:type=="C"?5010:5000));
        var target=def.Machine!.Target(receiver,true,state);
        return receiver with {StateNumber=state,StateTicks=0,GetHit=hit,TargetBinding=null,PendingTransfer=null,Flow=receiver.Flow!.Value with {BorrowedCorpus=null,StateOwnerSeat=receiver.OwnerSeat},
            // A pending H entry still carries the incoming ledger and its freeze. Tick=-1
            // is reserved for births with no contact history; H gets tick 0 on execution.
            Combat=receiver.Combat!.Value with {CombatState=state,
                HitGroups=def.StateCombat is null?receiver.Combat.Value.HitGroups:0},
            Execution=new(null,frame,receiver.Execution.Variables,
                Enumerable.Repeat(-1,target.Program.Controllers.Count).ToArray(),-1,"H",target.Header.ResolveType(type))};
    }
}
