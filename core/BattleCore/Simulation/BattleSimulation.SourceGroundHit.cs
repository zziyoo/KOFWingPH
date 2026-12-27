using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Input;
namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private bool AdmitsGroundHitContact(BattleState state,FighterCandidate[] candidates,CombatSettlement?[] outcomes,FighterState[] roots,
        int seat,CombatSettlement hit,out SourceGroundHitClock? clock,out SourceGroundHitClockFrame initial)
    {
        clock=null;initial=default;
        int other=1-seat;var a=_roster.Fighter(other);var d=_roster.Fighter(seat);
        var own=a.SourceNeutral?.GroundHitContactOwner;var target=d.SourceNeutral?.GroundHitContactOwner;
        var prior=state.Fighter(seat);int facing=prior.Facing==Facing.Right?1:-1;
        var cursor=candidates[seat].PublicWalkCursor??prior.SourceNeutral;
        if(own is null||target is null||!AdmitsSourceGuardHost(state)||!NeutralGuardDamage(a,d)||
            state.Fighters.Any(f=>f.HitstopRemainingFrames!=0||f.DamageScript.RandomState!=0||f.SourceGuardReaction!=null||f.SourceGroundHitReaction!=null)||
            outcomes[other] is not null||hit.Blocked||hit.AirHit||hit.Launch||hit.ForceKnockdown||hit.NativeCounter||hit.SourceObjectId is not null||!hit.ContactBox.HasValue||
            cursor is not {State:0 or 11,CommonWalkVelocityBits:null,CommonRunVelocityBits:null,CommonBackdashCursor:null,CommonGuardCursor:null}||
            prior.MoveId is not null||candidates[seat].MoveId is not null||prior.LogicState!=candidates[seat].LogicState||
            candidates[seat].LogicState!=(cursor.State==11?FighterLogicState.Crouching:FighterLogicState.Standing)||
            candidates[seat].PositionX!=prior.PositionX||candidates[seat].PositionY!=prior.PositionY||
            roots[seat].PositionX!=prior.PositionX||roots[other].PositionX!=state.Fighter(other).PositionX||
            a.FindMoveById(hit.MoveId)?.SourceProgram is not {} p||
            roots[other].SourceAction is not {} action||action.MoveId!=hit.MoveId||action.StartedFrame!=hit.AttackStartFrame||
            action.ActiveHitDef!=own.Site(p.State)||hit.AcquisitionHitDefController!=action.ActiveHitDef||
            hit.KnockbackX!=FixedPoint.Zero||own.Velocity(p.State,facing)!=FixedPoint.Zero)
            return false;
        clock=own.Bind(p.State,target,facing);initial=clock.Enter(cursor.State==11);return true;
    }

    private SourceGroundHitPayment? TryDeferGroundHitPayment(BattleState state,FighterState[] roots,FighterCandidate[] candidates,
        CombatSettlement?[] outcomes,int seat,CombatSettlement hit)
    {
        if(!AdmitsGroundHitContact(state,candidates,outcomes,roots,seat,hit,out _,out _))return null;
        var a=_roster.Fighter(1-seat);var own=a.SourceNeutral!.GroundHitContactOwner!;
        var value=own.Payment(a.FindMoveById(hit.MoveId)!.SourceProgram!.State);
        if(value!=(hit.Damage,hit.AttackerPower,hit.DefenderPower))return null;
        var payment=new SourceGroundHitPayment(value.Damage,value.AttackerPower,value.ReceiverPower,roots[seat].Health,roots[1-seat].Power,roots[seat].Power);
        return payment.Valid?payment:null;
    }

    private (int Seat,SourceGroundHitReactionState? Next,SourceRootNeutralState? Returned,SourceGroundHitReactionState? PayNow)? PrepareSourceGroundHit(BattleState state,FrameInput input)
    {
        int seat=state.Fighter(0).SourceGroundHitReaction is not null?0:state.Fighter(1).SourceGroundHitReaction is not null?1:-1;
        if(seat<0)
        {
            for(int i=0;i<2;i++)
                if(state.Fighter(i).LogicState==FighterLogicState.Hitstun&&
                    (_roster.Fighter(i).SourceNeutral?.GroundHitContactOwner is not null||_roster.Fighter(1-i).SourceNeutral?.GroundHitContactOwner is not null))
                    throw new ArgumentException("Ordinary source hit lost its owner.");
            return null;
        }
        var f=state.Fighter(seat);var enemy=state.Fighter(1-seat);var p=f.SourceGroundHitReaction!;
        var a=_roster.Fighter(1-seat);var d=_roster.Fighter(seat);
        if(!AdmitsSourceGuardHost(state)||!NeutralGuardDamage(a,d)||enemy.SourceGroundHitReaction!=null||enemy.SourceGuardReaction!=null||
            p.AttackerSeat!=1-seat||p.AttackStartFrame!=f.LastHitAttackStartFrame||f.LastHitContactGroups==0||
            (enemy.MoveId is not null&&(enemy.MoveId!=p.MoveId||enemy.MoveStartedFrame!=p.AttackStartFrame))||
            state.Frame!=p.ContactFrame+1+p.Clock.ActiveTicks||f.LogicState!=FighterLogicState.Hitstun||f.SourceNeutral is not null||
            f.HitstopRemainingFrames!=0||f.StunRemainingFrames!=p.ProjectionStun||
            p.Clock.Reaction.Contact.Facing!=(f.Facing==Facing.Right?1:-1)||
            a.SourceNeutral?.GroundHitContactOwner is not {} source||d.SourceNeutral?.GroundHitContactOwner is not {} target||
            a.FindMoveById(p.MoveId)?.SourceProgram is not {} program||program.State!=p.SourceState||source.Site(p.SourceState)!=p.HitDefSite||
            (input.ForPlayer(seat)&~InputBits.Down)!=0||input.ForPlayer(1-seat)!=InputBits.None)
            throw new ArgumentException("Unproved ordinary isolated source continuation.");
        var debit=p.Payment;bool paid=p.Clock.ActiveTicks>0;
        if(!debit.Valid||source.Payment(p.SourceState)!=(debit.Damage,debit.AttackerPower,debit.ReceiverPower)||
            f.Health!=debit.InitialLife-(paid?debit.Damage:0)||f.Power!=Math.Min(FighterState.MaxPower,debit.InitialReceiverPower+(paid?debit.ReceiverPower:0))||
            enemy.Power!=Math.Min(FighterState.MaxPower,debit.InitialAttackerPower+(paid?debit.AttackerPower:0)))
            throw new ArgumentException("Ordinary source payment drift.");
        var bound=source.Bind(p.SourceState,target,f.Facing==Facing.Right?1:-1);
        if(enemy.HitstopRemainingFrames!=Math.Max(0,bound.InitialAttackerPause-1-p.Clock.ActiveTicks))
            throw new ArgumentException("Ordinary source attacker pause drift.");
        var step=bound.Step(p.Clock,false);
        if((step.Reaction.LocalDisplacementX&0x7fffffffu)!=0||(step.After.Reaction.VelocityX&0x7fffffffu)!=0)
            throw new ArgumentException("Ordinary source movement outside scope.");
        if(step.Reaction.ReturnState is int ret)
            return(seat,null,d.SourceNeutral!.StepGroundHitReturn(f,state.Frame,step.After.Reaction,ret),paid?null:p);
        return(seat,p with{Clock=step.After},null,paid?null:p);
    }

    private void CommitGroundHit(BattleState state,FighterCandidate[] candidates,CombatSettlement?[] outcomes,FighterState[] roots,
        (int Seat,SourceGroundHitReactionState? Next,SourceRootNeutralState? Returned,SourceGroundHitReactionState? PayNow)? advance,bool finished)
    {
        for(int seat=0;seat<2;seat++)
        {
            if(outcomes[seat] is not {} hit||hit.Blocked)continue;
            int other=1-seat;var a=_roster.Fighter(other);var d=_roster.Fighter(seat);
            var own=a.SourceNeutral?.GroundHitContactOwner;var target=d.SourceNeutral?.GroundHitContactOwner;
            if(own is null&&target is null)continue;
            if(!finished&&advance is null&&hit.SourceGroundHitPayment is {} debit&&hit.Damage==0&&
                AdmitsGroundHitContact(state,candidates,outcomes,roots,seat,hit,out var clock,out var initial)&&
                own is not null&&clock is not null&&debit.Valid&&
                roots[seat].Health==debit.InitialLife&&roots[seat].Power==debit.InitialReceiverPower&&roots[other].Power==debit.InitialAttackerPower)
            {
                var p=a.FindMoveById(hit.MoveId)!.SourceProgram!;
                if(own.Payment(p.State)!=(debit.Damage,debit.AttackerPower,debit.ReceiverPower))
                    throw new ArgumentException("Ordinary source payment owner drift.");
                var pending=new SourceGroundHitReactionState(other,hit.MoveId,p.State,own.Site(p.State),hit.AttackStartFrame,state.Frame,initial,debit);
                roots[seat]=roots[seat] with{SourceNeutral=null,SourceGroundHitReaction=pending,GroundReaction=default,
                    HitstopRemainingFrames=0,StunRemainingFrames=pending.ProjectionStun,VelocityX=FixedPoint.Zero,KnockbackFriction=FixedPoint.Zero};
                roots[other]=roots[other] with{HitstopRemainingFrames=clock.InitialAttackerPause-1};
                continue;
            }
            throw new ArgumentException("Unproved ordinary source hit/reaction.");
        }
        if(advance is not {} adv)return;
        int i=adv.Seat;var before=state.Fighter(i);var after=roots[i];
        if(outcomes.Any(o=>o.HasValue)||finished||after.LogicState!=FighterLogicState.Hitstun||after.MoveId!=null||after.HitstopRemainingFrames!=0||
            after.PositionX!=before.PositionX||after.PositionY!=before.PositionY||after.Facing!=before.Facing||
            after.Health!=before.Health||after.Power!=before.Power||roots[1-i].PositionX!=state.Fighter(1-i).PositionX)
            throw new ArgumentException("Competing ordinary source continuation.");
        if(adv.Returned is {} idle)
            roots[i]=after with{SourceGroundHitReaction=null,SourceNeutral=idle,LogicState=idle.State==11?FighterLogicState.Crouching:FighterLogicState.Standing,
                LogicStateTicks=1,StunRemainingFrames=0,GroundReaction=default,CrouchReturnTicks=0,ComboRecord=ComboState.None};
        else if(adv.Next is {} next)
            roots[i]=after with{SourceGroundHitReaction=next,SourceNeutral=null,StunRemainingFrames=next.ProjectionStun,GroundReaction=default};
        else throw new ArgumentException("Missing ordinary source continuation.");
        if(adv.PayNow?.Payment is {} payment)
        {
            if(roots[1-i].Power!=payment.InitialAttackerPower)throw new ArgumentException("Competing ordinary source attacker payment.");
            roots[i]=GrantPower(roots[i] with{Health=payment.InitialLife-payment.Damage},payment.ReceiverPower);
            roots[1-i]=GrantPower(roots[1-i],payment.AttackerPower);
        }
    }
}
