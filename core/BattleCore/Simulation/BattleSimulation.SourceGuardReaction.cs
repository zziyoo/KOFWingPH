using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    // This scope isolates one immobile, ordinary zero-payment contact.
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

    private (int Seat,SourceGuardReactionState? Next,SourceRootNeutralState? Returned)? PrepareSourceGuardReaction(BattleState state,FrameInput input)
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
            source.Site(p.SourceState)!=p.HitDefSite||!source.IsZeroPayment(p.SourceState)||
            (input.ForPlayer(seat)&~(InputBits.Down|(f.Facing==Facing.Right?InputBits.Left:InputBits.Right)))!=0||
            input.ForPlayer(1-seat)!=InputBits.None)
            throw new ArgumentException("Unproved isolated source guard continuation.");
        var bound=source.Bind(p.SourceState,receiver);
        // Native char.tick consumes one count on the contact tick. Thus
        // remaining following frozen actions = max(1, authored+1)-1.
        if(enemy.HitstopRemainingFrames!=Math.Max(0,bound.InitialAttackerPause-1-p.Clock.ActiveTicks))
            throw new ArgumentException("Source guard attacker pause clock drift.");
        var step=bound.Step(p.Clock,false,(input.ForPlayer(seat)&InputBits.Down)!=0);
        if((step.Reaction.LocalDisplacementX&0x7fffffffu)!=0||(step.After.Reaction.VelocityX&0x7fffffffu)!=0)
            throw new ArgumentException("Unproved source guard displacement.");
        if(step.Reaction.ReturnState is int terminal)
        {
            var relative=DirectionResolver.Resolve(input.ForPlayer(seat),f.Facing);
            var returned=d.SourceNeutral!.StepGuardHitReturn(f,state.Frame,relative,HasGuardThreat(state,seat),
                step.After.Reaction,terminal);
            return (seat,null,returned);
        }
        return (seat,p with{Clock=step.After},null);
    }
}

/// <summary>Historical Q31 boundary diagnostic; the restricted Q32 return no longer raises it.</summary>
public sealed class SourceGuardReactionBoundaryException : ArgumentException
{
    public int ReturnState {get;}
    internal SourceGuardReactionBoundaryException(int target):base("Source guard hit return not yet linked.") => ReturnState=target;
}
