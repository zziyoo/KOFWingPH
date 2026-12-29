using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.State;

public enum RecoveryInputKind { Command, Run, BackDash, ForwardHyperJump, BackHyperJump, HyperJump, Jump }

/// <summary>An immutable snapshot of one completed gameplay input, not a new key press and not an ordinary command lifetime.</summary>
public readonly record struct RecoveryBufferedInput(
    RecoveryInputKind Kind, int CompletedAt, BufferedResult? Command = null, bool Crouching = false,
    int Horizontal = 0, BufferedResult? SameThrowButton = null, bool ForwardReleased = false, Facing? ForwardFacing = null);

internal static class RecoveryInputCapture
{
    // Once a pair is complete, a third tap cannot reuse its last edge, even on the first
    // standing tick after landing. Keep the held levels for the 66 execution check.
    internal static MovementInputState ConsumeCapturedDoubleTap(MovementInputState movement, RecoveryBufferedInput? pending, int frame) =>
        pending is { } input && input.CompletedAt == frame ? input.Kind switch
        {
            RecoveryInputKind.BackDash => movement with { BackPressFrame = -1 },
            RecoveryInputKind.Run => movement with { ForwardPressFrame = -1 },
            _ => movement,
        } : movement;

    // A tap paired for 66/44 can still direct a 268/248 jump. Only jumps see
    // these timestamps, and a newer horizontal edge always takes precedence.
    internal static (int Forward, int Back) JumpEdges(MovementInputState edges, RecoveryBufferedInput? pending) =>
        pending switch
        {
            { Kind: RecoveryInputKind.Run } run => (Math.Max(edges.ForwardPressFrame, run.CompletedAt), edges.BackPressFrame),
            { Kind: RecoveryInputKind.BackDash } dash => (edges.ForwardPressFrame, Math.Max(edges.BackPressFrame, dash.CompletedAt)),
            _ => (edges.ForwardPressFrame, edges.BackPressFrame),
        };

    internal static bool OwnsSlot(FighterLogicState state) => state is
        FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.Recovery or FighterLogicState.AirAttack
        or FighterLogicState.PreJump or FighterLogicState.Airborne or FighterLogicState.Landing
        or FighterLogicState.BackDash or FighterLogicState.BackDashLanding or FighterLogicState.RunStop;

    internal static bool IsSameOwner(FighterState before, FighterState after)
    {
        bool landed = before.LogicState is FighterLogicState.Airborne or FighterLogicState.BackDash &&
            after.LogicState == FighterLogicState.Standing;
        if (after.Health == 0 || !landed && !OwnsSlot(after.LogicState))
            return false;
        if (landed)
            return true;
        if (before.IsInMove)
            return after.IsInMove && before.MoveStartedFrame == after.MoveStartedFrame ||
                before.LogicState == FighterLogicState.AirAttack && after.LogicState == FighterLogicState.Landing;
        return before.LogicState switch
        {
            FighterLogicState.PreJump => after.LogicState is FighterLogicState.PreJump or FighterLogicState.Airborne,
            FighterLogicState.Airborne => after.LogicState is FighterLogicState.Airborne or FighterLogicState.Landing,
            FighterLogicState.BackDash => after.LogicState is FighterLogicState.BackDash or FighterLogicState.BackDashLanding,
            _ => before.LogicState == after.LogicState,
        };
    }

    internal static RecoveryBufferedInput? Observe(FighterState fighter, FighterDefinition definition,
        int? frames, RecognitionState recognition, RelativeInput input, int frame)
    {
        if (frames is null or 0 || fighter.Health == 0)
            return null;

        var previous = fighter.RecoveryInput;
        bool turnedDuringRun = previous is { Kind: RecoveryInputKind.Run, ForwardReleased: false, ForwardFacing: { } capturedFacing }
            && capturedFacing != fighter.Facing;
        if (previous is { Kind: RecoveryInputKind.Run } run && (!input.Forward || turnedDuringRun))
            previous = run with { ForwardReleased = true };
        if (!OwnsSlot(fighter.LogicState))
            return fighter.LogicState == FighterLogicState.Standing ? previous : null; // first tick after a natural landing

        var edges = fighter.Movement;
        RecoveryBufferedInput? movement = null;
        if (definition.Movement.AdvancedMovement is { } advanced)
        {
            // These are the same genuine relative-direction edges and authored thresholds
            // used by ordinary 66/44 and 268/248. Never synthesize an input on recovery.
            var (forward, back) = JumpEdges(edges, previous);
            if (input.Forward && !edges.ForwardHeld) forward = frame;
            if (input.Back && !edges.BackHeld) back = frame;
            if (input.Up && !edges.UpHeld && edges.HasDownPrefix(frame, advanced.DownPrefixWindowFrames) &&
                advanced.JumpDirectionBufferFrames > 0 && Math.Max(forward, back) >= edges.DownPressFrame &&
                forward != back && frame - Math.Max(forward, back) <= advanced.JumpDirectionBufferFrames)
            {
                movement = new(forward > back ? RecoveryInputKind.ForwardHyperJump : RecoveryInputKind.BackHyperJump, frame);
            }
            else if (!input.Down && !input.Up)
            {
                if (!turnedDuringRun && edges.IsForwardDoubleTap(input.Forward, frame, advanced.DoubleTapWindowFrames))
                    movement = new(RecoveryInputKind.Run, frame, ForwardFacing: fighter.Facing);
                else if (edges.IsBackDoubleTap(input.Back, frame, advanced.DoubleTapWindowFrames))
                    movement = new(RecoveryInputKind.BackDash, frame);
            }
        }

        // A solitary Up and the native Down-then-Up vertical hyperjump are complete inputs.
        if (movement is null && input.Up && !edges.UpHeld &&
            fighter.LogicState is not (FighterLogicState.Airborne or FighterLogicState.PreJump or FighterLogicState.AirAttack))
        {
            bool hyper = definition.Movement.AdvancedMovement is { } vertical &&
                edges.HasDownPrefix(frame, vertical.DownPrefixWindowFrames);
            movement = new(hyper ? RecoveryInputKind.HyperJump : RecoveryInputKind.Jump, frame,
                Horizontal: input.Forward ? 1 : input.Back ? -1 : 0);
        }

        if (movement is { Kind: not (RecoveryInputKind.Run or RecoveryInputKind.BackDash) } jump)
            return jump; // Existing jump edge takes precedence over ground attacks.

        if (recognition.Last?.RecognizedFrame != frame)
            return movement ?? previous;
        var fresh = recognition.Buffer.Where(r => !r.Consumed && r.Match.RecognizedFrame == frame).ToArray();
        foreach (var result in fresh.OrderByDescending(r => r.Match.Priority)
            .ThenByDescending(r => r.Match.SequenceLength).ThenBy(r => r.Match.CommandId, StringComparer.Ordinal))
        {
            var match = result.Match;
            var completed = Math.Max(match.ButtonFrame, match.SequenceEndFrame);
            if (completed < 0)
                completed = frame;
            // A late resolution of a chord cannot overwrite a newer physical gesture.
            if (previous is { } retained && completed < retained.CompletedAt)
                continue;
            if (previous is { } same && completed == same.CompletedAt && !TakesSameGesturePriority(same, match))
            {
                if (same.Command is { } primary && same.SameThrowButton is null &&
                    IsOrdinaryAlternative(definition, primary.Match, match, same.Crouching))
                    previous = same with { SameThrowButton = result };
                continue;
            }

            CommandDirection direction = recognition.Directions.LastOrDefault(d => d.Frame <= completed).Direction;
            bool crouching = direction is CommandDirection.Down or CommandDirection.DownForward or CommandDirection.DownBack;
            bool contextualThrow = definition.ReservedGroundCommand(match.CommandId) is { GroundReservationTarget: not null };
            if (contextualThrow && definition.ReservedGroundCommand(match.CommandId) is { } reservation &&
                !reservation.DirectionSequence.Contains(direction))
                continue; // a frozen helper can announce a near throw even for a genuinely neutral button
            var required = crouching ? MoveAllowedStates.Crouching : MoveAllowedStates.Standing;
            var possible = definition.FindMoves(match.CommandId).Concat(definition.FindMaxModeMoves(match.CommandId))
                .Where(move => move.GuardCancel is null && (move.AllowedFrom & required) != 0).ToArray();
            if (possible.Length == 0)
                continue; // e.g. the same CD edge also offers an air-only animation
            if (movement.HasValue && match.SequenceLength < 2)
                return movement; // A complete multi-step attack wins over a direction edge inside that same motion.
            if (!possible.Any(move => ActionBufferOptions.CanQueue(move, frames)))
                return previous; // do not reinterpret its constituent buttons as a different queued action
            BufferedResult? alternative = contextualThrow
                ? fresh.Where(other => IsOrdinaryAlternative(definition, match, other.Match, crouching))
                    .Select(other => (BufferedResult?)other).FirstOrDefault()
                : null;
            return new RecoveryBufferedInput(RecoveryInputKind.Command, completed, result, crouching,
                SameThrowButton: alternative);
        }
        return movement ?? previous;
    }

    // Preserve the native meaning of a single C/D when its opportunistic near throw
    // is not legal. This is one physical gesture, never an earlier command or an AB/CD component.
    private static bool IsOrdinaryAlternative(FighterDefinition definition, CommandMatch primary,
        CommandMatch alternate, bool crouching)
    {
        if (primary.ButtonFrame < 0 || primary.ButtonFrame != alternate.ButtonFrame ||
            definition.ReservedGroundCommand(primary.CommandId) is not { GroundReservationTarget: not null } throwInput)
            return false;
        var button = throwInput.RequiredButtons;
        if (button is not (InputBits.HeavyPunch or InputBits.HeavyKick))
            return false;
        if (!definition.Commands.Any(command => command.CommandId == alternate.CommandId &&
            command.RequiredButtons == button && command.DirectionSequence.Count == 0 && !command.ReserveGroundInput))
            return false;
        var posture = crouching ? MoveAllowedStates.Crouching : MoveAllowedStates.Standing;
        return definition.FindMoves(alternate.CommandId).Any(move => ActionBufferOptions.CanQueue(move, null) &&
            move.GuardCancel is null && move.Throws.Count == 0 && (move.AllowedFrom & posture) != 0);
    }

    private static bool TakesSameGesturePriority(RecoveryBufferedInput previous, CommandMatch match)
    {
        if (previous.Command is not { } prior)
            return false;
        var old = prior.Match;
        if (match.Priority != old.Priority)
            return match.Priority > old.Priority;
        if (match.SequenceLength != old.SequenceLength)
            return match.SequenceLength > old.SequenceLength;
        return string.CompareOrdinal(match.CommandId, old.CommandId) < 0;
    }
}

