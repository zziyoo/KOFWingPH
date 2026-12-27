using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    // This scope isolates one isolated, ordinary nonlethal guard contact.
    // No other root, object, pause, KO, or input-cancel semantics are claimed.
    private bool AdmitsSourceGuardHost(BattleState state) =>
        _sourceObjects is null && _training is null && !_hasReflection && ReversalPlan is null &&
        _hitProbe is null && _literalSeat is null && !_targetSelection && !_recordTargetAcquisitions &&
        state.StateVersion==BattleState.CurrentStateVersion && state.SourceObjects is null && state.Projectiles.Count==0 && state.PendingThrow is null &&
        state.ThrowLock is null && !state.ScriptedPause.IsActive && !state.SuperPause.IsActive &&
        !state.Round.IsFinished && !state.RoundOutro.IsActive &&
        state.Fighters.All(f=>f.Health>0&&f.PositionY==FixedPoint.Zero&&f.VelocityX==FixedPoint.Zero&&
            f.VelocityY==FixedPoint.Zero&&f.MaxModeRemainingFrames==0) &&
        state.Fighter(0).PositionX!=state.Fighter(1).PositionX &&
        state.Fighter(0).Facing!=state.Fighter(1).Facing &&
        (state.Fighter(0).Facing==Facing.Right)==(state.Fighter(0).PositionX<state.Fighter(1).PositionX);

    private static bool NeutralGuardDamage(FighterDefinition a,FighterDefinition d)=>
        a.OutgoingDamageMultiplier==1m&&a.IncomingDamageMultiplier==1m&&
        d.OutgoingDamageMultiplier==1m&&d.IncomingDamageMultiplier==1m&&
        a.DamageRules is null&&d.DamageRules is null;

    // Called before the old immediate settlement mutates life or power.
    // Unproved cases remain on the rejection path: they must not obtain
    // a nonzero-payment source reaction authorization.
    private SourceGuardPayment? TryDeferSourceGuardPayment(BattleState state,FighterState[] fighters,
        FighterCandidate[] candidates,CombatSettlement?[] outcomes,int seat,CombatSettlement hit)
    {
        int other=1-seat;var a=_roster.Fighter(other);var d=_roster.Fighter(seat);
        var f=fighters[seat];var enemy=fighters[other];
        if(!AdmitsSourceGuardHost(state)||state.Fighters.Any(x=>x.SourceGuardReaction!=null)||
            !hit.Blocked||hit.SourceObjectId.HasValue||outcomes[other].HasValue||!hit.ContactBox.HasValue||
            candidates[seat].PublicWalkCursor?.CommonGuardCursor is null||
            state.Fighter(other).HitstopRemainingFrames!=0||f.PositionX!=state.Fighter(seat).PositionX||
            enemy.PositionX!=state.Fighter(other).PositionX||enemy.DamageScript.RandomState!=0||f.DamageScript.RandomState!=0||
            !NeutralGuardDamage(a,d)||a.SourceNeutral?.GuardContactOwner is not {} own||
            d.SourceNeutral?.GuardContactOwner is not {} receiver||!own.NeutralPaymentBase||!receiver.NeutralPaymentBase||
            a.FindMoveById(hit.MoveId)?.SourceProgram is not {} program||
            enemy.SourceAction is not {} action||action.MoveId!=hit.MoveId||action.StartedFrame!=hit.AttackStartFrame||
            own.Site(program.State)!=action.ActiveHitDef||hit.AcquisitionHitDefController!=action.ActiveHitDef||
            hit.KnockbackX!=GuardDescriptorX(own,program.State,f.Facing))
            return null;
        var source=own.Payment(program.State);
        if(source==(0,0,0)||source!=(hit.Damage,hit.AttackerPower,hit.DefenderPower))
            return null;
        // Mugen neutral attack/defense and no life cap/guard KO on this
        // admitted path. The raw literal is also the actual settled amount.
        var payment=new SourceGuardPayment(source.Damage,source.AttackerPower,source.ReceiverPower,
            f.Health,enemy.Power,f.Power);
        return payment.Valid?payment:null;
    }

    private static FixedPoint GuardDescriptorX(SourceGuardContactOwner owner,int sourceState,Facing facing)=>
        facing==Facing.Right?-owner.Knockback(sourceState):owner.Knockback(sourceState);

    private static FixedPoint ExactGuardFloat(uint bits)
    {
        var projected=SourceFloat32.Project(bits);
        if((bits&0x7fffffffu)!=0&&SourceFloat32.FromFixed(projected)!=bits)
            throw new ArgumentException("Source guard displacement is not exactly projectable.");
        return projected;
    }

    private (int Seat,SourceGuardReactionState? Next,SourceRootNeutralState? Returned,SourceGuardReactionState? PayNow,FixedPoint ExpectedX)? PrepareSourceGuardReaction(BattleState state,FrameInput input)
    {
        int seat=state.Fighter(0).SourceGuardReaction is not null?0:
            state.Fighter(1).SourceGuardReaction is not null?1:-1;
        if(seat<0)
        {
            for(int i=0;i<2;i++)
                if(_roster.Fighter(i).SourceNeutral?.GuardContactOwner is not null&&
                    _roster.Fighter(1-i).SourceNeutral?.GuardContactOwner is not null&&
                    state.Fighter(i).LogicState==FighterLogicState.Blockstun)
                    throw new ArgumentException("Source guard reaction lost its owner.");
            return null;
        }
        var f=state.Fighter(seat);var p=f.SourceGuardReaction!;
        var enemy=state.Fighter(1-seat);
        var a=_roster.Fighter(1-seat);var d=_roster.Fighter(seat);
        if(!AdmitsSourceGuardHost(state)||enemy.SourceGuardReaction is not null||
            p.AttackerSeat!=1-seat||p.AttackStartFrame!=f.LastHitAttackStartFrame||f.LastHitContactGroups==0||
            (enemy.MoveId is not null&&(enemy.MoveId!=p.MoveId||enemy.MoveStartedFrame!=p.AttackStartFrame))||
            state.Frame!=p.ContactFrame+1+p.Clock.ActiveTicks||
            f.HitstopRemainingFrames!=0||f.StunRemainingFrames!=p.ProjectionStun||
            f.LogicState!=FighterLogicState.Blockstun||f.SourceNeutral!=null||
            p.Clock.Reaction.Contact.Facing!=(f.Facing==Facing.Right?1:-1)||
            a.SourceNeutral?.GuardContactOwner is not {} source||
            d.SourceNeutral?.GuardContactOwner is not {} receiver||
            a.FindMoveById(p.MoveId)?.SourceProgram is not {} program||program.State!=p.SourceState||
            source.Site(p.SourceState)!=p.HitDefSite||
            (input.ForPlayer(seat)&~(InputBits.Down|(f.Facing==Facing.Right?InputBits.Left:InputBits.Right)))!=0||
            input.ForPlayer(1-seat)!=InputBits.None)
            throw new ArgumentException("Unproved isolated source guard continuation.");
        SourceGuardReactionState? payNow=null;
        if(p.Payment is {} debit)
        {
            bool paid=p.Clock.ActiveTicks>0;
            if(!debit.Valid||!NeutralGuardDamage(a,d)||!source.NeutralPaymentBase||!receiver.NeutralPaymentBase||
                source.Payment(p.SourceState)!=(debit.Damage,debit.AttackerPower,debit.ReceiverPower)||
                f.Health!=debit.InitialLife-(paid?debit.Damage:0)||
                f.Power!=Math.Min(FighterState.MaxPower,debit.InitialReceiverPower+(paid?debit.ReceiverPower:0))||
                enemy.Power!=Math.Min(FighterState.MaxPower,debit.InitialAttackerPower+(paid?debit.AttackerPower:0)))
                throw new ArgumentException("Source guard payment receipt drift.");
            if(!paid)payNow=p;
        }
        else if(!source.IsZeroPayment(p.SourceState))
            throw new ArgumentException("Source guard payment owner missing.");
        bool moving=source.Knockback(p.SourceState)!=FixedPoint.Zero;
        if(moving!=(p.Motion is not null)||p.Motion is {} anchor&&
            (anchor.ReceiverX!=f.PositionX||anchor.AttackerX!=enemy.PositionX||
             p.Clock.ActiveTicks==0&&anchor.InitialReceiverX!=f.PositionX||
             (f.Facing==Facing.Right?(anchor.InitialReceiverX< anchor.ReceiverX||anchor.InitialReceiverX>=anchor.AttackerX):
                 (anchor.InitialReceiverX>anchor.ReceiverX||anchor.InitialReceiverX<=anchor.AttackerX))))
            throw new ArgumentException("Source guard motion owner drift.");
        var bound=source.Bind(p.SourceState,receiver);
        // Native char.tick consumes one count on the contact tick. Thus
        // remaining following frozen actions = max(1, authored+1)-1.
        if(enemy.HitstopRemainingFrames!=Math.Max(0,bound.InitialAttackerPause-1-p.Clock.ActiveTicks))
            throw new ArgumentException("Source guard attacker pause clock drift.");
        var step=bound.Step(p.Clock,false,(input.ForPlayer(seat)&InputBits.Down)!=0);
        var expected=f.PositionX;
        SourceGuardMotion? motionAfter=p.Motion;
        if(moving)
        {
            uint world=f.Facing==Facing.Right?step.Reaction.LocalDisplacementX:SourceFloat32.Negate(step.Reaction.LocalDisplacementX);
            var delta=ExactGuardFloat(world);
            _=ExactGuardFloat(step.After.Reaction.VelocityX);
            var priorBits=SourceFloat32.FromFixed(f.PositionX);
            if(ExactGuardFloat(priorBits)!=f.PositionX)
                throw new ArgumentException("Source guard origin is not exactly projectable.");
            expected=ExactGuardFloat(SourceFloat32.Add(priorBits,world));
            if(expected!=f.PositionX+delta||expected<_stage.MinX||expected>_stage.MaxX||
                (delta!=FixedPoint.Zero&&(f.Facing==Facing.Right?delta>FixedPoint.Zero:delta<FixedPoint.Zero)))
                throw new ArgumentException("Source guard motion crosses stage or exact projection boundary.");
            motionAfter=p.Motion! with{ReceiverX=expected};
        }
        else if((step.Reaction.LocalDisplacementX&0x7fffffffu)!=0||(step.After.Reaction.VelocityX&0x7fffffffu)!=0)
            throw new ArgumentException("Unproved source guard displacement.");
        if(step.Reaction.ReturnState is int terminal)
        {
            var relative=DirectionResolver.Resolve(input.ForPlayer(seat),f.Facing);
            var returned=d.SourceNeutral!.StepGuardHitReturn(f,state.Frame,relative,HasGuardThreat(state,seat),
                step.After.Reaction,terminal);
            return (seat,null,returned,payNow,expected);
        }
        return (seat,p with{Clock=step.After,Motion=motionAfter},null,payNow,expected);
    }
}

/// <summary>Historical Q31 boundary diagnostic; the restricted Q32 return no longer raises it.</summary>
public sealed class SourceGuardReactionBoundaryException : ArgumentException
{
    public int ReturnState {get;}
    internal SourceGuardReactionBoundaryException(int target):base("Source guard hit return not yet linked.") => ReturnState=target;
}
