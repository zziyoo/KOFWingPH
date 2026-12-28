using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // Byte admission is separate from the existing normalized Q63 owner ID.
    // Reuse that owner's real state library, AIRs, globals and friction.
    private const string ForeignReceiverDigest = "AD68574E2FE44EBDB309736BCB68C336E1533F07412DC1BC71026704EC85023A";
    internal const string ForeignReceiverOwner = "46E94964B31FB50011ECA1CC8CCA4969AA3123FDD1EA51454FCC10D5CBD47BE7";
    private bool IsForeignReceiver { get; set; }

    private static SourceActualNeutralProgram ParseForeignReceiver(byte[] document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (Convert.ToHexString(SHA256.HashData(document)) != ForeignReceiverDigest)
            throw new ArgumentException("Foreign receiver requires the exact single-normal session product.");
        using var doc = JsonDocument.Parse(document);
        var p = Parse(doc.RootElement);
        if (p.Owner != ForeignReceiverOwner || p._hitBody == null || !p.HasContactSession || !p.HasContactRecovery || !p.HasContactGeometry ||
            p.HasQuietSource || p.HasOwnedRoot || p.HasNormalSet || !p.HasHorizontalInputProof || p.AttackState != 200)
            throw new ArgumentException("Missing foreign standing receiver proof.");
        p.IsForeignReceiver = true;
        return p;
    }

    private SourceGroundHitClock ForeignHitClock(SourceActualNeutralProgram attacker, int facing, SourceDuelSeat? origin = null)
    {
        bool air=origin?.OriginState==600&&attacker._session?.Air!=null;
        if (!IsForeignReceiver || _hitBody == null || attacker._battle == null || attacker.Owner != BattleDigest ||
            attacker._archiveSha256 == _archiveSha256 || facing is not (-1 or 1) || (origin!=null && !air && origin.OriginState is not (200 or 205)))
            throw new ArgumentException("Unproved incoming contact owner or entry.");
        // SourceOwnedNormal admits standing High/Light without ground fall.
        // The facing is opposed to the attacker, giving ghv.xvel its world sign.
        var h = air?attacker._session!.Air!.AirHit:origin==null?attacker._battle.Normal.HitFor(0):
            attacker._session!.Contact.Hit(true,origin.OriginPrevious,origin.OriginState);
        if (h.Id != (origin?.OriginState??200) || (!air && (h.Shake != 1 || h.Pause != 0)) || !float.IsFinite(h.Velocity) ||
            h.Velocity is >= 0 or < -32 || h.Slide != h.GroundHitTime || h.Slide is < 1 or > 60)
            throw new ArgumentException("Unproved foreign normal hit payload.");
        var contact = new SourceGroundHitContact(1, 0, Bits(h.Velocity * facing), facing, h.Slide, _stand, _crouch);
        string owner = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { Attacker = attacker.Owner, Receiver = Owner, Contact = contact, h.Id, h.GroundHitTime, h.Shake })));
        return new(_hitBody, contact, h.Shake, checked(h.GroundHitTime + 1), h.Pause, owner);
    }

    private void ValidateForeignHit(SourceGroundHitClockFrame cursor, SourceActualNeutralProgram attacker,
        int facing, SourceDuelSeat? origin = null)
    {
        var clock = ForeignHitClock(attacker, facing, origin);
        var expected = clock.Enter(false);
        if (cursor.ActiveTicks < 0 || cursor.ActiveTicks > expected.Hit + expected.Shake || cursor.Reaction.TerminalRequested)
            throw new ArgumentException("Foreign receiver cursor beyond retirement.");
        for (int i = 0; i < cursor.ActiveTicks; i++)
        {
            var step = clock.Step(expected, false);
            if (step.Reaction.ReturnState != null) throw new ArgumentException("Foreign hit crossed return.");
            expected = step.After;
        }
        if (cursor != expected) throw new ArgumentException("Foreign hit receipt or trajectory drift.");
    }

    // The caller owns collision, queue ordering and the single life/power
    // payment. No SourceActualHit or Q63 session ledger is fabricated.
    private SourceActualNeutralFrame ActForeignReceiver(SourceActualNeutralFrame f, SourceActualNeutralFrame enemy,
        int seat, int frame, SourceRandomFrame random, List<SourceActualRequest> requests,
        SourceActualNeutralProgram attacker, ref SourceGroundHitClockFrame? cursor, SourceDuelSeat? origin=null,
        HashSet<string>? commands=null)
    {
        if (cursor is not {} rx || seat is not (0 or 1) || f.Facing != (origin?.Facing??(seat == 0 ? 1 : -1)) ||
            enemy.Facing != -f.Facing || f.Owner != Owner || enemy.Owner != attacker.Owner ||
            f.Session != null || f.Hit != null || f.Attack != null || f.Owned != null || f.ContactFreeze != 0 ||
            f.Variables.Count != 60 || f.Variables[20] != 0 || f.Variables.Any(v => v is < -1000000 or > 1000000) ||
            f.Power is < 0 or > 3000 || !SourceFloat32.Finite(f.PositionX) || frame <= rx.ActiveTicks)
            throw new ArgumentException("Unproved mixed receiver root.");
        var ground=attacker._session?.Ground;
        var hit=origin==null?null:ground?.Incoming(true,origin.OriginState);
        if(hit==null)ValidateForeignHit(rx, attacker, f.Facing, origin);
        else ground!.Receiver.Validate(true,rx,hit);
        var r = rx.Reaction;
        if (f.State != r.State || f.Time != r.Time || f.PreviousState != (r.State == 5000 ? (origin?.StruckState??0) : 5000) ||
            f.VelocityX != (rx.ActiveTicks==0 && origin!=null ? origin.StruckVelocityX:r.VelocityX) || (rx.ActiveTicks == 0
                ? hit!=null&&origin?.StruckState is 120 or 130 or 131 ? f.Animation is not (120 or 130 or 131) || f.AirTime<1 :
                  origin?.StruckState==5001 ? f.Animation is not (5000 or 5005) || f.AirTime<1 :
                    f.Animation != 0 || f.AirTime < 1 || f.AirTime > Duration(0)
                : f.Animation != r.Animation || f.AirTime != r.ControlTick))
            throw new ArgumentException("Foreign root and receiver clock disagree.");

        // Execute the original -3/-2/-1 before the hit body. This includes
        // the original Random guard and conditional PlaySnd modulo draw on
        // the shared frame RNG. Never replay those side effects on validation.
        var trace = new ActualRunTrace();
        var pass = new ForeignHitPass(hit==null?ForeignHitClock(attacker,f.Facing,origin):null,rx,seat,trace,
            hit==null?null:ground!.Receiver.Step(true,rx,hit));
        var next = ActRoot(f, enemy, commands??new(StringComparer.Ordinal), seat, frame, null, attacker.SourceFront,
            random, trace, incoming: pass);
        if (pass.Returned) Validate(next);
        requests.AddRange(trace.requests);
        cursor = pass.Returned ? null : pass.After;
        return next;
    }

    private sealed class ForeignHitPass(SourceGroundHitClock? clock, SourceGroundHitClockFrame input,
        int seat, ActualRunTrace trace,SourceGroundHitClockStep? extended=null)
    {
        internal SourceGroundHitClockFrame After { get; private set; }
        internal bool Returned => After.Reaction.TerminalRequested;

        internal SourceActualNeutralFrame Advance(SourceActualNeutralFrame f)
        {
            var step = extended??clock!.Step(input, false);
            After = step.After;
            var r = After.Reaction;
            if (step.Reaction.Feedback is {} feedback)
                trace.requests.Add(new(seat, f.State, 0, "aux")
                    { Aux = new("forcefeedback", 0, feedback.Duration, 0, 0, 0) });
            if (Returned)
            {
                if (step.Reaction.ReturnState != 0 || !r.Control || !step.Reaction.DefenceReset ||
                    step.Reaction.LocalDisplacementX != 0 || r.VelocityX != 0)
                    throw new ArgumentException("Unproved public ground hit return.");
                return f with { State = 0, PreviousState = r.State, Time = 0, VelocityX = 0 };
            }
            if (step.Reaction.ReturnState != null || r.State is not (5000 or 5001))
                throw new ArgumentException("Unproved public receiver transfer.");
            uint dx = step.Reaction.LocalDisplacementX;
            return f with { State = r.State, PreviousState = f.State == r.State ? f.PreviousState : f.State,
                Time = r.Time, Animation = r.Animation, AirTime = r.ControlTick, VelocityX = r.VelocityX,
                PositionX = SourceFloat32.Add(f.PositionX, f.Facing == 1 ? dx : SourceFloat32.Negate(dx)) };
        }

        // ActRoot ran the receiver's authored state 0 in the transfer tick.
        internal SourceActualNeutralFrame Commit(SourceActualNeutralFrame f)
        {
            if (!Returned || f.State != 0 || f.Time != 0 || f.Animation != 0 || f.AirTime != 0 || f.VelocityX != 0)
                throw new ArgumentException("Foreign standing return did not execute its authored body.");
            return f with { Time = 1, AirTime = 1 };
        }
    }
}
