using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Rebase only movement-level inputs on a genuine ground turn.
/// Command matches are already recognised gestures; their identities and clocks never change.</summary>
internal static class DirectionalMovement
{
    internal static bool CanTurnBeforeInput(FighterState fighter) =>
        !fighter.IsAirborne && fighter.Health>0 && fighter.LaunchReaction is null &&
        (fighter.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching ||
            fighter.LogicState == FighterLogicState.Recovery && fighter.PhaseRemainingFrames == 1 ||
            fighter.LogicState is FighterLogicState.Hitstun or FighterLogicState.Blockstun or
                FighterLogicState.Landing or FighterLogicState.BackDashLanding or FighterLogicState.RunStop or
                FighterLogicState.Wakeup && fighter.StunRemainingFrames == 1 ||
            fighter.LogicState == FighterLogicState.Knockdown && fighter.StunRemainingFrames == 1 &&
                fighter.LandingWakeupFrames == 0);

    internal static FighterState Turn(FighterState fighter, FixedPoint opponentX)
    {
        if (opponentX == fighter.PositionX) return fighter;
        return Rebase(fighter, opponentX>fighter.PositionX?Facing.Right:Facing.Left);
    }

    internal static FighterState Rebase(FighterState fighter,Facing next)
    {
        if (fighter.Facing==next) return fighter;
        var m=fighter.Movement;
        // Swap axes, including held levels, so a side swap doesn't create a fresh tap.
        m=m with {ForwardPressFrame=m.BackPressFrame,BackPressFrame=m.ForwardPressFrame,
            ForwardHeld=m.BackHeld,BackHeld=m.ForwardHeld};
        var pending=fighter.RecoveryInput;
        if (pending is { } gesture)
        {
            // The same physical double tap may now be a forward or a back dash.
            // A previously released run is not turned into an actionable evade.
            pending=gesture.Kind switch {
                RecoveryInputKind.Run when gesture.ForwardReleased => null,
                RecoveryInputKind.Run => gesture with{Kind=RecoveryInputKind.BackDash,ForwardFacing=null},
                RecoveryInputKind.BackDash => gesture with{Kind=RecoveryInputKind.Run,ForwardFacing=next},
                RecoveryInputKind.ForwardHyperJump => gesture with{Kind=RecoveryInputKind.BackHyperJump},
                RecoveryInputKind.BackHyperJump => gesture with{Kind=RecoveryInputKind.ForwardHyperJump},
                RecoveryInputKind.Jump or RecoveryInputKind.HyperJump or RecoveryInputKind.Command => gesture with{Horizontal=-gesture.Horizontal},
                _=>gesture
            };
        }
        return fighter with {Facing=next,MovementInput=m,RecoveryInput=pending};
    }
    // AB is a movement gesture only if its authored command is the plain
    // neutral/forward/back chord and its move is a free, non-attacking dodge.
    // No throw, attack, super, guard-cancel or cost-bearing move qualifies.
    private static int? DodgeDirection(CommandDefinition c)
    {
        if(c.RequiredButtons!=(InputBits.LightPunch|InputBits.LightKick)||c.ChargeHoldFrames!=0)return null;
        return c.DirectionSequence.Count==0?0:c.DirectionSequence.Count!=1?null:
            c.DirectionSequence[0] switch { CommandDirection.Neutral=>0,CommandDirection.Forward=>1,
                CommandDirection.Back=>-1,_=>(int?)null };
    }
    internal static bool IsDodge(FighterDefinition definition, MoveDefinition move) =>
        move.PositionSteps.Count>0 && move.Attacks.Count==0 && move.Throws.Count==0 &&
        move.Projectiles.Count==0 && move.GuardCancel is null && move.MaxMode is null &&
        move.SuperPause is null && move.SuperTier==SuperTier.None && move.PowerCost==0 &&
        move.PowerCostInMaxMode is null && !move.RequiresMaxMode && !move.IsFollowUp &&
        definition.Commands.Any(c=>c.CommandId==move.CommandId && DodgeDirection(c).HasValue);

    internal static int CapturedDodgeDirection(FighterDefinition definition,string command,RelativeInput input)
    {
        if(!definition.FindMoves(command).Any(m=>IsDodge(definition,m)))return 0;
        return input.Forward!=input.Back?(input.Forward?1:-1):
            definition.Commands.Where(c=>c.CommandId==command).Select(DodgeDirection).FirstOrDefault()??0;
    }
    internal static string DodgeCommand(FighterDefinition definition,string original,RelativeInput input,int fallback)
    {
        if(!definition.FindMoves(original).Any(m=>IsDodge(definition,m)))return original;
        int direction=input.Forward!=input.Back?(input.Forward?1:-1):fallback;
        return definition.Commands.Where(c=>DodgeDirection(c)==direction &&
                definition.FindMoves(c.CommandId).Any(m=>IsDodge(definition,m)))
            .OrderByDescending(c=>c.Priority).ThenBy(c=>c.CommandId,StringComparer.Ordinal)
            .Select(c=>c.CommandId).FirstOrDefault()??original;
    }

    // User asked AB to be a movement pre-input, unlike a special move.
    // Missing author window uses the existing player movement buffer only
    // for this strictly detected category; explicit zero/blacklists are honored.
    internal static bool CanQueue(FighterDefinition definition,MoveDefinition move,int? frames,int age=0,bool directional=false)=>
        ActionBufferOptions.CanQueue(move,frames,age)||
        directional && frames is >0 && age<=frames && move.ActionBufferFrames is null &&
        !move.ExcludeFromActionBuffer && IsDodge(definition,move);
    internal static bool AllowsLockedInput(FighterDefinition definition,MoveDefinition move,int? frames,
        BufferedResult result,int frame,bool directional)=>
        ActionBufferOptions.AllowsLockedInput(move,frames,result,frame)||
        CanQueue(definition,move,frames,result.ActionAge(frame),directional);

}
