using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Optional low guard extension of the same owned common library. A prior
/// guard flag, the actual opponent's AIR, guard mask, attack pause and payment
/// remain host responsibilities. The defender does not inherit attack pause.
/// </summary>
public sealed partial class SourceOwnedGuard
{
    private const string LowDigest = "0CCF811B6EF8245AE6368489A7A32C8B4C0132B52C917E2709891C6B6FC1B01D";
    private readonly bool _low;

    public SourceOwnedGuard(JsonElement standing, JsonElement low) : this(standing)
    {
        AddLow(low);
        _low = true;
    }

    private SourceOwnedGuard(SourceOwnedGuard standing, JsonElement low)
    {
        if (standing._low) throw new ArgumentException("Guard extension already installed.");
        _stand = standing._stand;
        _crouch = standing._crouch;
        foreach (var (key, state) in standing._states) _states.Add(key, state);
        foreach (var (key, air) in standing._air) _air.Add(key, air);
        AddLow(low);
        _low = true;
    }

    public SourceOwnedGuard WithLow(JsonElement low) => new(this, low);

    private void AddLow(JsonElement low)
    {
        if (low.ValueKind != JsonValueKind.Object ||
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(low, Wire))) != LowDigest ||
            low.GetProperty("baseSha256").GetString() != Digest.ToLowerInvariant())
            throw new ArgumentException("Unproved low guard library.");
        foreach (var s in low.GetProperty("states").EnumerateArray())
            _states.Add(s.GetProperty("state").GetInt32(), s.Clone());
        foreach (var a in low.GetProperty("animations").EnumerateArray())
            _air.Add(a.GetProperty("action").GetInt32(), (a.GetProperty("durations").Deserialize<int[]>()!,
                a.GetProperty("boxes").Deserialize<int[][][]>()!));
    }

    private void ValidatePose(SourceCommonGuardFrame f)
    {
        if (f == Enter()) return;
        if (f.Posture is not ("S" or "C") || f.Physics != f.Posture ||
            f.Time is < 1 or > 600 || f.ControlTick != f.Time || f.TerminalRequested ||
            f.Control != (f.State == 140) || !(f.State switch
            {
                120 => f.Animation == 120, // Entered from the standing back walk.
                130 => f.Animation == 130 && f.Posture == "S",
                131 => f.Animation == 131 && f.Posture == "C",
                140 => f.Animation is 140 or 141,
                _ => false
            }))
            throw new ArgumentException("Invalid human guard posture or clock.");
        _ = AnimTime(f.Animation, f.ControlTick);
    }

    private void ApplyHeader(Cursor f)
    {
        var h = Header(f.State);
        if (h.GetProperty("type").GetString() is "S" or "C") f.Posture = h.GetProperty("type").GetString()!;
        if (h.GetProperty("physics").GetString() != "U") f.Physics = h.GetProperty("physics").GetString()!;
        if (h.TryGetProperty("ctrl", out var c)) f.Control = c.GetString() == "1";
        if (h.TryGetProperty("anim", out var a)) f.ChangeAnim(int.Parse(a.GetString()!, CultureInfo.InvariantCulture));
    }

    // char.go posUpdate moves first, then applies friction. Only standing
    // physics has a unit-speed cutoff at the proved 320-pixel local scale.
    private uint Damp(string physics, uint velocity)
    {
        if (!SourceFloat32.Finite(velocity)) throw new ArgumentException("Non-finite guard speed.");
        if (physics == "N") return velocity;
        uint v = SourceFloat32.Multiply(velocity, physics == "C" ? _crouch : _stand);
        return physics == "S" && SourceFloat32.Compare(v & 0x7fffffffu, BitConverter.SingleToUInt32Bits(1)) < 0 ? 0 : v;
    }

    public uint AfterFriction(SourceCommonGuardFrame f, uint velocity)
    {
        Validate(f);
        return Damp(f.Physics, velocity);
    }

    public SourceCommonGuardStep Step(SourceCommonGuardFrame f, bool holdBack, bool inGuardDist, bool holdDown)
    {
        if (!_low) throw new ArgumentException("Missing low guard proof.");
        ValidatePose(f);
        return GuardPose(new(f.State, f.Time, f.Animation, f.ControlTick, f.Control, 0)
            { Posture = f.Posture, Physics = f.Physics }, holdBack, inGuardDist, holdDown);
    }

    private SourceCommonGuardStep GuardPose(Cursor f, bool back, bool threat, bool down)
    {
        int? first = null, second = null;
        while (true)
        {
            if (f.Time == 0) ApplyHeader(f);
            int? next = Run(f, back, threat, null, down);
            if (next == null) break;
            if (next is not (130 or 131 or 140) || second.HasValue)
                throw new ArgumentException("Unproved ground guard transition.");
            if (!first.HasValue) first = next; else second = next;
            f.State = next.Value;
            f.Time = 0;
        }
        // 140 chooses AIR before StateTypeSet. A low release can play
        // AIR 141 in standing physics and therefore return to 0, not 11.
        if (f.State == 140 && f.Time >= Duration(f.Animation))
            return new(new(140, f.Time, f.Posture, f.Physics, f.Animation, f.Tick, f.Control, true),
                first, second, f.Posture == "C" ? 11 : 0);
        var pose = new SourceCommonGuardFrame(f.State, f.Time + 1, f.Posture, f.Physics,
            f.Animation, f.Tick + 1, f.Control);
        ValidatePose(pose);
        return new(pose, first, second, null);
    }

    // Only the proved standing opponent's 10-shake, 11-slide normal is
    // admitted here. The separate Q69 same-owner path keeps its own receipt.
    private SourceGuardClockFrame BeginGuardHit(SourceCommonGuardFrame pose, int facing, uint velocity,
        int slide, int ctrl, int shake, SourceGroundHit? normal=null)
    {
        if (pose.State is not (120 or 130 or 131) || pose.Time == 0 || facing is not (-1 or 1) ||
            normal==null && (velocity != BitConverter.SingleToUInt32Bits(-5f) || slide != 11 || ctrl != slide || shake != 10))
            throw new ArgumentException("Unproved cross-owner guard contact.");
        if(normal!=null)
        {
            SourceCommonGuardContactProgram.CheckNormal(normal,pose.Posture=="C");
            var h=normal.Payment;
            if(!_low || velocity!=BitConverter.SingleToUInt32Bits(h.Velocity) || slide!=h.Slide ||
               ctrl!=h.GuardCtrlTime || shake!=h.GuardShake)
                throw new ArgumentException("Wrong incoming normal guard contact.");
        }
        int state = pose.Posture == "C" ? 152 : 150;
        var contact = new SourceCommonGuardHitContact(Orient(velocity, facing), facing, slide, ctrl, _stand, _crouch);
        var r = new SourceCommonGuardHitFrame(state, 0, pose.Posture, "N", pose.Animation,
            pose.ControlTick, false, 0, contact);
        string origin = FormattableString.Invariant($"{pose.Animation}.{pose.ControlTick}.{pose.Posture}.");
        return new(r, 0, shake, slide, Receipt(contact, origin, normal));
    }

    // Retain the initial AIR and the bounded sequence of down decisions.
    // The immutable clock can reconstruct posture changes during hitshake
    // and the differing slide trajectories without a mutable side table.
    private static string Receipt(SourceCommonGuardHitContact c, string path, SourceGroundHit? normal=null)
    {
        string digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            normal==null ? (object)new { LowDigest, Contact = c, Path = path } :
            new { LowDigest, Contact = c, Path = path, Normal = normal })));
        return path + "." + digest;
    }

    private void ValidateGuardHit(SourceGuardClockFrame f, SourceGroundHit? normal=null)
    {
        int shake=normal?.Payment.GuardShake??10;
        if (f.ActiveTicks<0 || f.ActiveTicks>shake+(normal?.Payment.Slide??11) ||
            f.ReceiptFingerprint==null || f.ReceiptFingerprint.Length>(normal==null?100:192))
            throw new ArgumentException("Invalid owned guard hit age.");
        var parts = f.ReceiptFingerprint.Split('.');
        if (parts.Length != 5 || !int.TryParse(parts[0], out int air) || !int.TryParse(parts[1], out int tick) ||
            parts[3].Length != f.ActiveTicks + (f.Reaction.TerminalRequested ? 1 : 0) ||
            parts[3].Any(x => x is not ('0' or '1')))
            throw new ArgumentException("Invalid guard contact trace.");
        var pose = new SourceCommonGuardFrame(air, tick, parts[2], parts[2], air, tick, false);
        bool repeated=normal is {ControllerLine:>0,GuardFlag:"ma"}&&
            (air==150&&parts[2]=="S"||air==151&&parts[2]=="C");
        if(tick is >=1 and <=60&&(repeated||air==150&&parts[2]=="S"&&normal?.GuardFlag=="ha"))
            pose=pose with{State=parts[2]=="S"?130:131};
        else ValidatePose(pose);
        var c = f.Reaction.Contact;
        var current = BeginGuardHit(pose, c.Facing, Orient(c.GroundHitVelocityX, c.Facing), c.SlideTime, c.CtrlTime, shake, normal);
        foreach (char down in parts[3])
        {
            if (current.Reaction.TerminalRequested) throw new ArgumentException("Guard trace crossed return.");
            current = AdvanceGuardHit(current, down == '1', normal).After;
        }
        if (current != f) throw new ArgumentException("Guard contact trace or trajectory drift.");
    }

    public SourceGuardClockStep StepHit(SourceGuardClockFrame hit, bool holdDown)
    {
        if (!_low || hit.Reaction.TerminalRequested) throw new ArgumentException("Inactive owned hit guard.");
        ValidateGuardHit(hit);
        return AdvanceGuardHit(hit, holdDown);
    }

    private SourceGuardClockStep AdvanceGuardHit(SourceGuardClockFrame hit, bool down, SourceGroundHit? normal=null)
    {
        var r = hit.Reaction;
        var f = new Cursor(r.State, r.Time, r.Animation, r.ControlTick, r.Control, r.VelocityX)
            { Posture = r.Posture, Physics = r.Physics };
        if (f.Time == 0) ApplyHeader(f);
        int? knockback = null;
        int? next = Run(f, false, false, hit, down);
        if (next is 151 or 153 && f.State is 150 or 152)
        {
            knockback = f.State = next.Value;
            f.Time = 0;
            ApplyHeader(f);
            next = Run(f, false, false, hit, down);
        }
        string path = hit.ReceiptFingerprint[..hit.ReceiptFingerprint.LastIndexOf('.')] + (down ? "1" : "0");
        var receipt = Receipt(r.Contact, path, normal);
        if (next.HasValue)
        {
            if ((f.State, next.Value) is not ((151, 130) or (153, 131)) || !f.Control || f.Velocity != 0)
                throw new ArgumentException("Unproved guard hit transfer.");
            var end = r with { Posture = f.Posture, Physics = f.Physics, Control = true,
                VelocityX = 0, TerminalRequested = true };
            return new(hit with { Reaction = end, ReceiptFingerprint = receipt },
                new(end, knockback, next, 0, f.Feedback, f.Writes));
        }
        var after = new SourceCommonGuardHitFrame(f.State, f.Time + 1, f.Posture, f.Physics, f.Animation, f.Tick + 1,
            f.Control, Damp(f.Physics, f.Velocity), r.Contact);
        int shake = Math.Max(0, hit.Shake - 1);
        int remaining = shake == 0 && hit.Hit >= 0 ? hit.Hit - 1 : hit.Hit;
        return new(new(after, hit.ActiveTicks + 1, shake, remaining, receipt),
            new(after, knockback, null, f.Velocity, f.Feedback, f.Writes));
    }

    internal SourceGuardClockFrame EnterHit(SourceCommonGuardFrame guard,int facing,SourceGroundHit hit)
    {
        ValidatePose(guard);
        var h=hit.Payment;
        return BeginGuardHit(guard,facing,BitConverter.SingleToUInt32Bits(h.Velocity),
            h.Slide,h.GuardCtrlTime,h.GuardShake,hit);
    }

    // A later activation interrupts an existing guard reaction. Preserve
    // its outgoing AIR and clock through the new shake, including AIR 150.
    internal SourceGuardClockFrame ReenterHit(SourceGuardClockFrame prior,int facing,SourceGroundHit hit)
    {
        var r=prior.Reaction;
        bool low=r.State==153&&r.Animation==151&&r.Posture=="C";
        bool high=r.State==151&&r.Animation==150&&r.Posture=="S";
        if(prior.Shake!=0||!(high&&hit.GuardFlag=="ha"||
            (high||low)&&hit.GuardFlag=="ma"&&hit.ControllerLine>0))
            throw new ArgumentException("Unproved chained guard.");
        var h=hit.Payment;
        return BeginGuardHit(new(low?131:130,r.ControlTick,r.Posture,r.Posture,r.Animation,r.ControlTick,false),
            facing,BitConverter.SingleToUInt32Bits(h.Velocity),h.Slide,h.GuardCtrlTime,h.GuardShake,hit);
    }

    internal void ValidateHit(SourceGuardClockFrame frame,SourceGroundHit hit)=>ValidateGuardHit(frame,hit);

    internal SourceGuardClockStep StepHit(SourceGuardClockFrame frame,bool holdDown,SourceGroundHit hit)
    {
        ValidateGuardHit(frame,hit);
        if(frame.Reaction.TerminalRequested)
            throw new ArgumentException("Retired normal guard hit.");
        return AdvanceGuardHit(frame,holdDown,hit);
    }

    public SourceCommonGuardStep FromHitReturn(SourceGuardClockFrame terminal, bool holdBack, bool inGuardDist, bool holdDown)
        => FromHitReturn(terminal,holdBack,inGuardDist,holdDown,null);

    internal SourceCommonGuardStep FromHitReturn(SourceGuardClockFrame terminal, bool holdBack,
        bool inGuardDist, bool holdDown, SourceGroundHit? hit)
    {
        if (!_low || !terminal.Reaction.TerminalRequested) throw new ArgumentException("Premature guard return.");
        ValidateGuardHit(terminal,hit);
        var r = terminal.Reaction;
        int target = r.State == 153 ? 131 : 130;
        return GuardPose(new(target, 0, r.Animation, r.ControlTick, r.Control, 0), holdBack, inGuardDist, holdDown);
    }
}
