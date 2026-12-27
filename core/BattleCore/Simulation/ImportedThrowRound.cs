using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed record RootThrowContact(int Round, int Frame, int Start, int Issuer, int Receiver,
    int HitId, int Ordinal, int Before, FixedPoint From, FixedPoint To)
{
    internal FixedPoint Destination(RootThrowPackage pair) =>
        From + (Issuer == 0 ? 1 : -1) * pair.Bank(Issuer).Sequence.Bind.X;

    internal bool Fits(RootThrowPackage pair)
    {
        var x = Destination(pair);
        return x >= -pair.Edge && x <= pair.Edge;
    }
}
public sealed record ThrowAddress(int Library, int Number, int Time);
public enum BorrowPhase { Pending, Held, Transferred, Returned, Rising, Knockout, Finished }

public sealed record ThrowPayment(RootThrowContact Contact, int Frame, int Operation,
    int Request, int Defense, int NativeDamage, bool Kill, int Applied, int After)
{
    // Authored defense is an integer percentage divisor. Positive midpoint ties
    // round up. A nonlethal payment reserves one life after scaling.
    internal static int Native(ThrowDebitOp op, ThrowBank receiver) =>
        Math.Max(1, (-op.Request * 100 + receiver.Defense / 2) / receiver.Defense);

    internal static ThrowPayment Settle(RootThrowContact contact, ThrowDebitOp op, ThrowBank receiver, FightRoster? roster = null)
    {
        int damage = Native(op, receiver);
        // A null roster is used only by the independent, unit-scale history verifier.
        int available = contact.Before - (op.Kill ? 0 : 1);
        int applied = roster == null ? Math.Min(damage, available) :
            roster.SettleAttackDamage(contact.Issuer, contact.Receiver, available, damage).AppliedDamage;
        return new(contact, checked(contact.Frame + 1 + op.At), 0, op.Request, receiver.Defense,
            damage, op.Kill, applied, contact.Before - applied);
    }
}

public sealed record ImportedThrowBody(RootThrowContact Contact, BorrowPhase Phase, ThrowAddress? Actor,
    ThrowAddress? Victim, int BindRemaining, int PauseRemaining, ThrowPayment? Paid, FixedPoint X, FixedPoint Y)
{
    internal bool Retained => Phase is BorrowPhase.Pending or BorrowPhase.Held or
        BorrowPhase.Transferred or BorrowPhase.Returned;

    // The only clock is the committed battle tick. Interval boundaries are
    // local to the issuer until TargetState, then local to the borrowed body,
    // then local to the receiver's own exported landing. No stage camera clock.
    internal static ImportedThrowBody At(RootThrowPackage pair, RootThrowContact g, int frame,
        ThrowPayment? previous = null, FightRoster? roster = null)
    {
        var issuer = pair.Bank(g.Issuer);
        var receiver = pair.Bank(g.Receiver);
        var seq = issuer.Sequence;
        var op = seq.Debit;
        int age = frame - g.Frame;
        if (age < 0) throw new ArgumentException("Future contact.");
        if (age == 0)
            return new(g, BorrowPhase.Pending, new(g.Issuer, seq.Action, 0),
                new(g.Issuer, seq.Hold, 0), 0, 0, null, g.To, 0);

        var payment = age > op.At ? previous ?? ThrowPayment.Settle(g, op, receiver, roster) : null;
        int pause = payment is { After: > 0 } ? op.Pause : 0;
        int frozen = Math.Clamp(age - 1 - op.At, 0, pause);
        int tick = age - 1 - frozen;
        int remaining = pause - frozen;
        var bind = seq.Bind;
        int duration = tick < bind.At ? 0 : Math.Max(0, bind.At + bind.Duration - tick);
        var x = tick < bind.At ? g.To : g.Destination(pair);
        var actor = new ThrowAddress(g.Issuer, seq.Action, tick);
        if (tick < seq.TargetAt)
            return new(g, BorrowPhase.Held, actor, new(g.Issuer, seq.Hold, tick),
                duration, remaining, payment, x, duration > 0 ? bind.Y : 0);

        int borrowed = tick - seq.TargetAt;
        if (borrowed < issuer.Transfer.ReturnAt)
            return new(g, BorrowPhase.Transferred, actor, new(g.Issuer, issuer.Transfer.Number, borrowed),
                0, 0, payment, x, 0);

        int ownTime = borrowed - issuer.Transfer.ReturnAt;
        var own = receiver.Own;
        if (ownTime < own.Down)
            return new(g, BorrowPhase.Returned, null, new(g.Receiver, own.Landing, ownTime),
                0, 0, payment, x, 0);

        int exit = ownTime - own.Down;
        if (payment!.After == 0)
        {
            if (exit != 0) throw new ArgumentException("KO cannot advance.");
            return new(g, BorrowPhase.Knockout, null, new(g.Receiver, own.KO, 0), 0, 0, payment, x, 0);
        }
        if (exit < own.RiseTicks)
            return new(g, BorrowPhase.Rising, null, new(g.Receiver, own.Rise, exit), 0, 0, payment, x, 0);
        return new(g, BorrowPhase.Finished, null, null, 0, 0, payment, x, 0);
    }

    internal FighterState Project(RootThrowPackage pair, FighterState f)
    {
        if (f.Id == Contact.Issuer)
        {
            var issuer = pair.Bank(f.Id);
            int time = Actor?.Time ?? 0;
            return f with {
                PositionX = Contact.From, PositionY = 0, VelocityX = 0, VelocityY = 0,
                LogicState = Actor == null ? FighterLogicState.Standing : FighterLogicState.Recovery,
                LogicStateTicks = time, HitConfirmFrame = Actor == null ? -1 : Contact.Frame,
                MoveId = Actor == null ? null : issuer.Move, LastContactMoveTick = null,
                MoveStartedFrame = Actor == null ? -1 : Contact.Start,
                PhaseRemainingFrames = Actor == null ? 0 : issuer.Sequence.TargetAt + issuer.Transfer.ReturnAt - time,
                MoveElapsedFrames = Actor == null ? 0 : issuer.Entry.Startup + 1 + time
            };
        }
        var logic = Phase switch
        {
            BorrowPhase.Finished => FighterLogicState.Standing,
            BorrowPhase.Rising => FighterLogicState.Wakeup,
            BorrowPhase.Returned or BorrowPhase.Knockout => FighterLogicState.Knockdown,
            _ => FighterLogicState.Thrown
        };
        return f with {
            PositionX = X, PositionY = Y, VelocityX = 0, VelocityY = 0,
            LogicState = logic, LogicStateTicks = Victim?.Time ?? 0,
            Health = Paid?.After ?? Contact.Before, LandingWakeupFrames = 0,
            StunRemainingFrames = logic switch
            {
                FighterLogicState.Knockdown => 1,
                FighterLogicState.Wakeup => pair.Bank(f.Id).Own.RiseTicks - Victim!.Time,
                _ => 0
            }
        };
    }
}

public sealed record ImportedThrowRound(RootThrowPackage Package, int LeftReceived = 0,
    int RightReceived = 0, ImportedThrowBody? Body = null)
{
    internal int Count(int seat) => seat == 0 ? LeftReceived : RightReceived;

    internal void Validate(BattleState s)
    {
        if (Package == null) throw new ArgumentException("Missing linked banks.");
        Package.Validate();
        if (s.RootThrow != null || s.SourceGameTimeBase != null || s.SourceObjects != null ||
            s.SourceOpening != null || s.SourceRandom != null || s.TargetAcquisitions != null ||
            s.Projectiles.Count != 0 || s.NextProjectileId != 1 || s.PendingThrow != null || s.ThrowLock != null ||
            s.RoundTimerRemainingFrames != null || s.ScriptedPause.IsActive || s.SuperPause.IsActive ||
            s.RoundOutro.IsActive || s.StateVersion != BattleState.CurrentStateVersion ||
            s.Frame > BattleEvent.MaxFrameForEventIds || LeftReceived < 0 || RightReceived < 0 ||
            (long)LeftReceived + RightReceived > s.Frame || s.Fighter(0).PositionX < -Package.Edge ||
            s.Fighter(1).PositionX > Package.Edge || s.Fighter(1).PositionX - s.Fighter(0).PositionX < Package.Gap)
            throw new ArgumentException("Invalid two-root match.");
        SourceTargetRelations.Validate(s);
        var g = Body?.Contact;
        if (Body != null)
        {
            if (g == null || g.Round != Package.Round || g.Issuer is not (0 or 1) || g.Receiver != 1-g.Issuer ||
                g.Ordinal != Count(g.Receiver) || g.Ordinal < 1 || g.Frame >= s.Frame || g.Start < 0 ||
                g.Frame - (long)g.Start != Package.Bank(g.Issuer).Entry.Startup ||
                g.HitId != Package.Bank(g.Issuer).Entry.HitId ||
                g.From < -Package.Edge || g.From > Package.Edge || g.To < -Package.Edge || g.To > Package.Edge ||
                s.Fighter(g.Receiver).LastThrowStartFrame != g.Start ||
                s.Fighter(g.Issuer).LastThrowStartFrame >= g.Start)
                throw new ArgumentException("Wrong acquisition key.");
            var gap = g.Issuer == 0 ? g.To - g.From : g.From - g.To;
            if (gap < Package.Gap || gap > Package.Bank(g.Issuer).Entry.Range || !g.Fits(Package) ||
                Body.Phase == BorrowPhase.Finished || Body != ImportedThrowBody.At(Package, g, s.Frame - 1))
                throw new ArgumentException("Invalid contact distance, state library, binding or payment.");
        }

        if (Body?.Retained == true)
        {
            if (s.SourceTargetRoundSerial != Package.Round || s.SourceTargetSelection != true ||
                s.SourceTargets is not { Count: 1 } links ||
                links[0] != new SourceTargetRelation(SourceTargetIdentity.Root(s, g!.Issuer),
                    SourceTargetIdentity.Root(s, g.Receiver), g.Frame) { HitId = g.HitId, SelectionOrder = 0 })
                throw new ArgumentException("Missing retained root ownership.");
        }
        else if (s.SourceTargets != null || s.SourceTargetedBy != null || s.SourceTargetRoundSerial != null ||
                 s.SourceTargetSelection != null)
            throw new ArgumentException("Target outside its lifetime.");
        var outcome = Body?.Phase == BorrowPhase.Knockout ?
            RoundState.ForOutcome(g!.Issuer == 0 ? RoundOutcome.P1Win : RoundOutcome.P2Win) : RoundState.InProgress;
        if (s.Round != outcome) throw new ArgumentException("Wrong terminal outcome.");
        // Fully completed actions cannot overlap each other or the current
        // startup. Check their minimum elapsed budget without replaying inputs.
        long occupied = 0;
        int latestEnd = g?.Start ?? s.Frame;
        for (int seat = 0; seat < 2; seat++)
        {
            var f = s.Fighter(seat);
            var bank = Package.Bank(seat);
            var other = Package.Bank(1-seat);
            int n = Count(seat);
            bool receiving = g?.Receiver == seat;
            var op = other.Sequence.Debit;
            if (s.Frame == 0 && f != Package.SpawnRoot(seat))
                throw new ArgumentException("Initial root differs from package.");
            int span = other.Entry.Startup + 2 + other.Sequence.TargetAt + other.Transfer.ReturnAt +
                op.Pause + bank.Own.Down + bank.Own.RiseTicks;
            int completed = n - (receiving ? 1 : 0);
            occupied += (long)completed * span;
            if (occupied > latestEnd || !receiving && n > 0 && (long)f.LastThrowStartFrame + span > latestEnd)
                throw new ArgumentException("Insufficient time for completed throw history.");
            long balance = bank.Life - (long)(n - (receiving ? 1 : 0)) * ThrowPayment.Native(op, bank);
            int before = (int)Math.Max(op.Kill ? 0 : 1, balance);
            if (f.Id != seat || f.MaxHealth != bank.MaxLife || f.Facing != (seat == 0 ? Facing.Right : Facing.Left) ||
                f.RecognitionState.LastObservedFrame != s.Frame - 1 || before == 0 ||
                (n == 0 ? f.LastThrowStartFrame != -1 : f.LastThrowStartFrame < 0 ||
                 (long)f.LastThrowStartFrame + other.Entry.Startup >= s.Frame) ||
                (receiving ? g!.Before != before : f.Health != before))
                throw new ArgumentException("Inconsistent root history or life balance.");
            if (Body != null)
            {
                if (Body.Project(Package, f) != f) throw new ArgumentException("Invalid bound fighter.");
            }
            else ValidateFree(f, bank, s.Frame);
        }
        if (Body == null && s.Fighters.Any(f => f.IsInMove && f.MoveStartedFrame < occupied))
            throw new ArgumentException("Overlapping startup and committed throw.");
    }

    private static void ValidateFree(FighterState f, ThrowBank bank, int frame)
    {
        if (f.PositionY != 0 || f.VelocityY != 0)
            throw new ArgumentException("Expected grounded roots.");
        if (f.LogicState == FighterLogicState.Standing) return;
        int t = frame - 1 - f.MoveStartedFrame;
        var move = bank.Entry;
        int remaining = t < move.Startup ? move.Startup - t : t == move.Startup ? 1 : move.Startup + 1 + move.Recovery - t;
        if (f.MoveStartedFrame < 0 || f.MoveId != bank.Move || t < 0 || remaining <= 0 ||
            f.MoveElapsedFrames != t || f.PhaseRemainingFrames != remaining ||
            f.LogicState != (t < move.Startup ? FighterLogicState.Startup :
                t == move.Startup ? FighterLogicState.Active : FighterLogicState.Recovery))
            throw new ArgumentException("Unreachable free root action.");
    }
}
