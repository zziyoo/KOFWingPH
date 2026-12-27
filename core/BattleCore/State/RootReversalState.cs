using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.State;

internal enum RootContactKind { Hit, Guarded, Reversed }
internal enum RootPose { Standing, Crouching, Air }

// Raw is the signed value before the end-of-tick normalization. Count is what
// survives to the next actionRun. A header clears time without changing kind.
internal readonly record struct RootContact(RootContactKind Kind, int Frame, int Raw, int Count)
{
    internal static RootContact Fresh => new(RootContactKind.Hit, -1, 0, 0);
    internal int MoveHit => Kind == RootContactKind.Hit ? Count : 0;
    internal int MoveGuarded => Kind == RootContactKind.Guarded ? Count : 0;
    internal int MoveContact => Kind == RootContactKind.Reversed ? 0 : Count;
    internal int MoveReversed => Kind == RootContactKind.Reversed ? Count : 0;

    internal RootContact Clear() => this with { Raw = 0, Count = 0 };
    internal RootContact Advance(bool movable)
    {
        int age = Count == 0 || !movable ? Count : checked(Count + 1);
        return this with { Raw = age, Count = age };
    }

    internal void Validate(int frame, bool terminal)
    {
        if (!Enum.IsDefined(Kind) || Frame < -1 || Frame >= frame || Count < 0 ||
            (Frame == -1 ? this != Fresh : Count > frame - Frame ||
                (Raw == -1 ? Count != 1 || !terminal && Frame != frame - 1 : Raw != Count || Frame == frame - 1)))
            throw new ArgumentException("Invalid signed root contact or age.");
    }
}

// Number and CodeOwner identify the selected code even before its header.
// During that gap Pose and the animation cursor still belong to the old body.
internal sealed record RootReversalState(string Program, int Seat, int CodeOwner, int Number, int Previous,
    RootPose Pose, int Time, bool Ctrl, bool Pending, int HitPauseJumpIndex,
    int AnimationOwner, int Animation, int AnimationTime, RootContact Contact)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public RootCommandHelperState? CommandHelpers {get;init;}

    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceCommandState? SourceCommands {get;init;}

    internal static RootReversalState Birth(string program, int seat) =>
        new(program, seat, seat, 0, -1, RootPose.Standing, 0, true, false, -1, seat, 0, 0, RootContact.Fresh);

    internal static void Validate(BattleState state)
    {
        if (state.Frame < 1 || state.StateVersion != BattleState.CurrentStateVersion ||
            state.SourceObjects != null || state.PendingThrow != null || state.ThrowLock != null ||
            state.Projectiles.Count != 0 || state.RoundOutro.IsActive || state.TargetAcquisitions != null ||
            state.SourceTargets != null || state.SourceRandom != null || state.SourceGameTimeBase != null ||
            state.SourceOpening != null || state.SuperPause.MovetimeRemaining != 0 ||
            state.SuperPause.IsActive && state.ScriptedPause.IsActive)
            throw new ArgumentException("Root reversal needs an isolated ordinary duel.");
        for (int seat = 0; seat < 2; seat++)
        {
            var f = state.Fighter(seat);
            if (f.Id != seat || f.SourceLiteral != null || f.HitContext != null || f.SourceNeutral != null ||
                f.SourceAction != null || f.RootReversal is not {} root || root.Seat != seat ||
                root.Program is not { Length: 64 } || root.Program != state.Fighter(0).RootReversal?.Program ||
                root.CodeOwner is not (0 or 1) || !Enum.IsDefined(root.Pose) ||
                root.Number < 0 || root.Previous < -1 || root.Time < 0 || root.Time > state.Frame ||
                root.AnimationOwner is not (0 or 1) || root.Animation < 0 || root.AnimationTime < 0 || root.AnimationTime > state.Frame ||
                root.Pending != (root.Time == 0) || root.Pending && (root.Ctrl || root.Previous == -1 || f.IsInMove) ||
                root.CodeOwner != seat && (root.Ctrl || f.IsInMove) ||
                root.HitPauseJumpIndex < -1 || root.HitPauseJumpIndex >= 0 &&
                    (!root.Pending || f.HitstopRemainingFrames == 0 || root.Contact.MoveReversed == 0))
                throw new ArgumentException("Invalid root code owner, pending state or clock.");
            root.CommandHelpers?.Validate(state.Frame);
            root.SourceCommands?.Validate(state, root);
            root.Contact.Validate(state.Frame, state.Round.IsFinished);
            var c = root.Contact;
            // A neutral root cannot own an active contact in this dialect.
            // All move exits to neutral clear the clock; a reversal selection
            // instead commits the nonzero destination before retirement.
            if (root.Number == 0 && c.Count != 0 ||
                f.ReversedStrike is {} strike && (strike.Frame != c.Frame || c.MoveReversed == 0) ||
                c.MoveReversed > 0 && f.IsInMove && f.ReversedStrike == null ||
                c.MoveReversed > 0 && f.HitstopRemainingFrames > 0 && c.Count != 1 ||
                c.Raw == -1 && c.Kind == RootContactKind.Reversed &&
                    (f.ReversedStrike == null || state.Fighter(1 - seat).RootReversal?.Contact !=
                        new RootContact(RootContactKind.Hit, c.Frame, -1, 1)))
                throw new ArgumentException("Inconsistent root reversal provenance or frozen age.");
        }
    }
}
