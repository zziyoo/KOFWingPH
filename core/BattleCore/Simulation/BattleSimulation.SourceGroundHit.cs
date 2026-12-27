using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    // A normal outcome involving this new opt-in may never silently use
    // legacy hitstun. No partial payment/state is returned on refusal.
    private void RejectUnlinkedGroundHit(BattleState state,FighterCandidate[] candidates,CombatSettlement?[] outcomes,FighterState[] next)
    {
        for(int i=0;i<2;i++)
        {
            if(outcomes[i] is not {} hit||hit.Blocked)continue;
            int other=1-i;var a=_roster.Fighter(other);var d=_roster.Fighter(i);
            var own=a.SourceNeutral?.GroundHitContactOwner;var target=d.SourceNeutral?.GroundHitContactOwner;
            if(own is null&&target is null)continue;
            var prior=state.Fighter(i);int facing=prior.Facing==Facing.Right?1:-1;
            var cursor=candidates[i].PublicWalkCursor??prior.SourceNeutral;
            if(own is not null&&target is not null&&AdmitsSourceGuardHost(state)&&NeutralGuardDamage(a,d)&&
                state.Fighters.All(f=>f.HitstopRemainingFrames==0&&f.DamageScript.RandomState==0&&f.SourceGuardReaction is null)&&
                outcomes[other] is null&&!hit.AirHit&&!hit.Launch&&!hit.ForceKnockdown&&hit.SourceObjectId is null&&hit.ContactBox.HasValue&&
                cursor is {State:0 or 11,CommonWalkVelocityBits:null,CommonRunVelocityBits:null,CommonBackdashCursor:null,CommonGuardCursor:null}&&
                prior.MoveId is null&&candidates[i].MoveId is null&&
                prior.LogicState==candidates[i].LogicState&&candidates[i].LogicState==(cursor.State==11?FighterLogicState.Crouching:FighterLogicState.Standing)&&
                candidates[i].PositionX==prior.PositionX&&candidates[i].PositionY==prior.PositionY&&
                next[i].Health>0&&a.FindMoveById(hit.MoveId)?.SourceProgram is {} p&&
                next[other].SourceAction is {} action&&action.MoveId==hit.MoveId&&action.StartedFrame==hit.AttackStartFrame&&
                action.ActiveHitDef==own.Site(p.State)&&hit.AcquisitionHitDefController==action.ActiveHitDef&&
                hit.KnockbackX==own.Velocity(p.State,facing)&&own.Payment(p.State)==(hit.Damage,hit.AttackerPower,hit.DefenderPower))
            {
                var clock=own.Bind(p.State,target,facing);
                throw new SourceGroundHitBoundaryException(state.Frame,other,p.State,action.ActiveHitDef,own.Payment(p.State),clock,clock.Enter(cursor.State==11));
            }
            throw new ArgumentException("Unproved ordinary source hit/reaction.");
        }
    }
}
