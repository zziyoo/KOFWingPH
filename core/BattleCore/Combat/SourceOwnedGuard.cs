using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Own-CNS standing guard. Requires two opposed, grounded human roots,
/// var(59)=0, no vertical input, unit scale and no external pause. The
/// host proves the previous threat, global pass and the actual HitDef.
/// </summary>
public sealed partial class SourceOwnedGuard
{
    private const string Digest = "42A07325530FAA9D029947B1F38644427E4B67A5E53D785A4453CB86CE9F5338";
    private static readonly JsonSerializerOptions Wire = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly Dictionary<int, JsonElement> _states = new();
    private readonly Dictionary<int, (int[] Times, int[][][] Boxes)> _air = new();
    private readonly uint _stand, _crouch;

    public SourceOwnedGuard(JsonElement doc)
    {
        if (doc.ValueKind != JsonValueKind.Object ||
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(doc, Wire))) != Digest)
            throw new ArgumentException("Unproved owned guard source.");
        foreach (var s in doc.GetProperty("states").EnumerateArray())
            _states.Add(s.GetProperty("state").GetInt32(), s.Clone());
        foreach (var a in doc.GetProperty("animations").EnumerateArray())
            _air.Add(a.GetProperty("action").GetInt32(), (a.GetProperty("durations").Deserialize<int[]>()!,
                a.GetProperty("boxes").Deserialize<int[][][]>()!));
        var friction = doc.GetProperty("friction");
        _stand = friction.GetProperty("stand.friction").GetUInt32();
        _crouch = friction.GetProperty("crouch.friction").GetUInt32();
    }

    private int[] Times(int animation) => _air.TryGetValue(animation, out var a) ? a.Times
        : throw new ArgumentException("Unknown guard animation.");
    public int Duration(int animation) => Times(animation).Sum();
    public int Elements(int animation) => Times(animation).Length;
    public int AnimTime(int animation, int controlTick)
    {
        int d = Duration(animation);
        if (controlTick is < 0 or > 600 || d >= 0 && controlTick > d)
            throw new ArgumentException("Invalid guard animation clock.");
        return d < 0 ? controlTick + 1 : controlTick - d;
    }
    public int ElementTime(int animation, int controlTick, int element)
    {
        _ = AnimTime(animation, controlTick);
        if (element < 1 || element > Elements(animation)) throw new ArgumentException("Invalid guard element.");
        return controlTick - Times(animation).Take(element - 1).Sum();
    }

    private int[][] Boxes(int animation, int committed)
    {
        if (committed < 1) throw new ArgumentException("Guard collision before actionRun.");
        var air = _air[animation];
        for (int i = 0; i < air.Times.Length; i++)
            if (air.Times[i] < 0 || (committed -= air.Times[i]) <= 0) return air.Boxes[i];
        throw new ArgumentException("Collision beyond guard AIR.");
    }

    // This contact test uses the just-executed element of each actor. Attack
    // activation, guard eligibility, same owner and payment belong to the host.
    public bool Contact(int attackAirTick, uint attackerX, int attackerFacing, SourceCommonGuardFrame guard, uint defenderX)
    {
        Validate(guard);
        float x = BitConverter.UInt32BitsToSingle(attackerX), y = BitConverter.UInt32BitsToSingle(defenderX);
        if (guard.State is not (120 or 130) || guard.Time == 0 || attackerFacing is not (-1 or 1) ||
            !float.IsFinite(x) || !float.IsFinite(y) || (y - x) * attackerFacing <= 0)
            throw new ArgumentException("Unproved guard collision.");
        foreach (var a in Boxes(200, attackAirTick))
        foreach (var b in Boxes(guard.Animation, guard.ControlTick))
        {
            float al = attackerFacing == 1 ? x + a[0] : x - a[2];
            float ar = attackerFacing == 1 ? x + a[2] : x - a[0];
            float bl = attackerFacing == 1 ? y - b[2] : y + b[0];
            float br = attackerFacing == 1 ? y - b[0] : y + b[2];
            if (ar >= bl && br >= al && a[3] >= b[1] && b[3] >= a[1]) return true;
        }
        return false;
    }

    // Private mutable registers only during one actionRun. All outward clocks
    // and requests are the existing immutable guard records.
    private sealed class Cursor(int state, int time, int animation, int tick, bool control, uint velocity)
    {
        internal int State = state, Time = time, Animation = animation, Tick = tick, Writes;
        internal bool Control = control;
        internal string Posture = "S", Physics = "S";
        internal uint Velocity = velocity;
        internal SourceCommonFeedbackRequest? Feedback;
        internal void ChangeAnim(int id) { Animation = id; Tick = 0; Writes++; }
    }

    private static uint Orient(uint v, int facing) => facing == 1 ? v : SourceFloat32.Negate(v);
    private JsonElement Header(int state) => _states[state].GetProperty("header");
    private int? Run(Cursor f, bool back, bool threat, SourceGuardClockFrame? hit, bool down = false)
    {
        static int Flag(bool v) => v ? 1 : 0;
        int Eval(JsonElement node)
        {
            var args = node.GetProperty("args");
            string key = node.GetProperty("value").GetString()!;
            int E(int i) => Eval(args[i]);
            string Value(int i) => args[i].GetProperty("value").GetString()!;
            switch (node.GetProperty("kind").GetString())
            {
                case "number": return int.Parse(key, CultureInfo.InvariantCulture);
                case "symbol": return key switch
                {
                    "time" => f.Time, "anim" => f.Animation, "animtime" => AnimTime(f.Animation, f.Tick),
                    "inguarddist" => Flag(threat), "hitshakeover" => Flag(hit!.Value.Shake <= 0),
                    "hitover" => Flag(hit!.Value.Hit < 0),
                    _ => throw new ArgumentException("Unexpected human guard symbol.")
                };
                case "call" when key == "var" && E(0) == 59: return 0;
                case "call" when key == "gethitvar": return Value(0) switch
                {
                    "slidetime" => hit!.Value.Reaction.Contact.SlideTime,
                    "ctrltime" => hit!.Value.Reaction.Contact.CtrlTime,
                    _ => throw new ArgumentException("Unproved guard contact field.")
                };
                case "call" when key == "ifelse":
                    int condition = E(0), yes = E(1), no = E(2);
                    return condition != 0 ? yes : no;
                case "unary" when key == "!": return Flag(E(0) == 0);
                case "binary":
                    if (key is "=" or "!=" && args[1].GetProperty("kind").GetString() == "string")
                    {
                        bool equals;
                        if (args[0].GetProperty("kind").GetString() == "redirect")
                        {
                            var redirected = args[0].GetProperty("args");
                            if (redirected[0].GetProperty("value").GetString() != "enemynear" ||
                                redirected[1].GetProperty("value").GetString() != "statetype")
                                throw new ArgumentException("Unproved guard redirect.");
                            equals = Value(1) == "S"; // Opposed standing attacker, including eager IfElse.
                        }
                        else equals = Value(0) switch
                        {
                            "command" when Value(1) == "holdback" => back,
                            "command" when Value(1) == "holddown" => down,
                            "statetype" => Value(1) == f.Posture,
                            "p2statetype" => Value(1) == "S",
                            _ => throw new ArgumentException("Unproved guard command.")
                        };
                        return Flag(equals == (key == "="));
                    }
                    int a = E(0), b = E(1);
                    return key switch
                    {
                        "=" => Flag(a == b), "!=" => Flag(a != b), ">=" => Flag(a >= b),
                        "&&" => Flag(a != 0 && b != 0), "||" => Flag(a != 0 || b != 0),
                        "+" => checked(a + b), "*" => checked(a * b),
                        _ => throw new ArgumentException("Unproved guard operator.")
                    };
                default: throw new ArgumentException("Unsupported guard expression.");
            }
        }

        bool All(JsonElement group) => group.EnumerateArray().All(g => Eval(g) != 0);
        foreach (var row in _states[f.State].GetProperty("controllers").EnumerateArray())
        {
            // The AI-only groups remain in the proof and are skipped only
            // when the preceding source triggerall (var 59) actually fails.
            if (!All(row.GetProperty("all")) || !row.GetProperty("groups").EnumerateArray().Any(All)) continue;
            var effect = row.GetProperty("effect");
            int Read(string k) => Eval(effect.GetProperty(k));
            switch (row.GetProperty("kind").GetString())
            {
                case "changeanim":
                    int animation = Read("value");
                    _ = Duration(animation);
                    f.ChangeAnim(animation);
                    break;
                case "changestate":
                    if (effect.TryGetProperty("ctrl", out var ctrl)) f.Control = Eval(ctrl) != 0;
                    return Read("value");
                case "statetypeset" when _low:
                    if (effect.TryGetProperty("statetype", out var type)) f.Posture = type.GetString()!;
                    f.Physics = effect.GetProperty("physics").GetString()!;
                    break;
                case "statetypeset" when effect.GetProperty("physics").GetString() == "S":
                    break; // Header U inherits S. The only admitted write keeps S.
                case "forcefeedback":
                    f.Feedback = new(f.State, f.Time, effect.GetProperty("waveform").GetString()!, Read("time"));
                    break;
                case "hitvelset" when hit is {} h && Read("x") == 1:
                    f.Velocity = Orient(h.Reaction.Contact.GroundHitVelocityX, h.Reaction.Contact.Facing);
                    break;
                case "velset" when Read("x") == 0: f.Velocity = 0; break;
                case "ctrlset": f.Control = Read("value") != 0; break;
                default: throw new ArgumentException("Crouching or unproved guard operation.");
            }
        }
        return null;
    }

    public SourceCommonGuardFrame Enter() => new(120, 0, "S", "S", 0, 0, false);

    public void Validate(SourceCommonGuardFrame f)
    {
        if (_low) { ValidatePose(f); return; }
        if (f == Enter()) return;
        if (f.State is not (120 or 130 or 140) || f.Posture != "S" || f.Physics != "S" ||
            f.Animation != f.State || f.ControlTick != f.Time || f.Time is < 1 or > 600 ||
            f.Control != (f.State == 140) || f.TerminalRequested)
            throw new ArgumentException("Invalid guard posture or clock.");
        _ = AnimTime(f.Animation, f.ControlTick);
    }

    public SourceCommonGuardStep Step(SourceCommonGuardFrame f, bool holdBack, bool inGuardDist)
    {
        if (_low) return Step(f, holdBack, inGuardDist, false);
        Validate(f);
        return Pose(new(f.State, f.Time, f.Animation, f.ControlTick, f.Control, 0), holdBack, inGuardDist);
    }

    private SourceCommonGuardStep Pose(Cursor f, bool holdBack, bool inGuardDist)
    {
        int? first = null, second = null;
        while (true)
        {
            if (f.Time == 0) f.Control = Header(f.State).GetProperty("ctrl").GetString() == "1";
            var transfer = Run(f, holdBack, inGuardDist, null);
            if (transfer == null) break;
            if (transfer is not (130 or 140) || second.HasValue) throw new ArgumentException("Unproved guard transfer.");
            if (first == null) first = transfer; else second = transfer;
            f.State = transfer.Value;
            f.Time = 0;
        }
        // char.go 12515 checks StateTime after the body, before posUpdate.
        if (f.State == 140 && f.Time >= Duration(f.Animation))
            return new(new(140, f.Time, "S", "S", f.Animation, f.Tick, f.Control, true), first, second, 0);
        var result = new SourceCommonGuardFrame(f.State, f.Time + 1, "S", "S", f.Animation, f.Tick + 1, f.Control);
        Validate(result);
        return new(result, first, second, null);
    }

    public SourceGuardClockFrame EnterHit(SourceCommonGuardFrame guard, int facing, uint localVelocityX,
        int slideTime, int ctrlTime, int shakeTime = 1)
    {
        Validate(guard);
        if (_low) return BeginGuardHit(guard, facing, localVelocityX, slideTime, ctrlTime, shakeTime);
        if (guard.State != 130) throw new ArgumentException("Guard contact requires the owned hold.");
        return ContactStart(facing, localVelocityX, slideTime, ctrlTime, shakeTime);
    }

    private SourceGuardClockFrame ContactStart(int facing, uint localVelocityX, int slide, int ctrl, int shake)
    {
        if (facing is not (-1 or 1) || shake != 1 || slide is < 1 or > 60 || ctrl < 0 || ctrl > slide ||
            SourceFloat32.Sign(localVelocityX) >= 0 || Header(150).GetProperty("velset").GetString() != "0,0")
            throw new ArgumentException("Unproved standing guard contact.");
        SourceFloat32.Bound(localVelocityX, BitConverter.SingleToUInt32Bits(32f));
        var c = new SourceCommonGuardHitContact(Orient(localVelocityX, facing), facing, slide, ctrl, _stand, _crouch);
        string hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Digest, Contact = c })));
        // MUGEN default guard hit time is ground.slidetime. Unlike an
        // unguarded hit there is no +1 adjustment (char.go 937, 11654).
        return new(new(150, 0, "S", "N", 130, 0, false, 0, c), 0, shake, slide, hash);
    }

    public void ValidateHit(SourceGuardClockFrame f)
    {
        if (_low) { ValidateGuardHit(f); return; }
        var c = f.Reaction.Contact;
        var expected = ContactStart(c.Facing, Orient(c.GroundHitVelocityX, c.Facing), c.SlideTime, c.CtrlTime, 1);
        if (f.ActiveTicks < 0 || f.ActiveTicks > c.SlideTime + 1) throw new ArgumentException("Unknown guard hit age.");
        for (int i = 0; i < f.ActiveTicks; i++) expected = AdvanceHit(expected).After;
        if (f.Reaction.TerminalRequested) expected = AdvanceHit(expected).After;
        if (f != expected) throw new ArgumentException("Guard hit receipt or trajectory drift.");
    }

    public SourceGuardClockStep StepHit(SourceGuardClockFrame f)
    {
        if (_low) return StepHit(f, false);
        ValidateHit(f);
        if (f.Reaction.TerminalRequested) throw new ArgumentException("Already retired guard hit.");
        return AdvanceHit(f);
    }

    private SourceGuardClockStep AdvanceHit(SourceGuardClockFrame clock)
    {
        var r = clock.Reaction;
        var f = new Cursor(r.State, r.Time, r.Animation, r.ControlTick, r.Control, r.VelocityX);
        int? knockback = null;
        int? target = Run(f, false, false, clock);
        if (target == 151 && f.State == 150)
        {
            knockback = f.State = target.Value;
            f.Time = 0;
            f.ChangeAnim(int.Parse(Header(f.State).GetProperty("anim").GetString()!, CultureInfo.InvariantCulture));
            target = Run(f, false, false, clock);
        }
        if (target == 130 && f.State == 151 && f.Control && f.Velocity == 0)
        {
            var end = r with { Control = true, VelocityX = 0, TerminalRequested = true };
            return new(clock with { Reaction = end }, new(end, knockback, 130, 0, f.Feedback, f.Writes));
        }
        if (target.HasValue) throw new ArgumentException("Unproved guard hit transfer.");
        uint dx = f.Velocity;
        string physics = Header(f.State).GetProperty("physics").GetString()!;
        uint v = physics == "N" ? dx : SourceFloat32.Multiply(dx, _stand);
        if (physics == "S" && SourceFloat32.Compare(v & 0x7fffffffu, BitConverter.SingleToUInt32Bits(1f)) < 0) v = 0;
        var after = new SourceCommonGuardHitFrame(f.State, f.Time + 1, "S", physics, f.Animation, f.Tick + 1,
            f.Control, v, r.Contact);
        int shake = Math.Max(0, clock.Shake - 1);
        int hit = shake == 0 && clock.Hit >= 0 ? clock.Hit - 1 : clock.Hit;
        return new(new(after, clock.ActiveTicks + 1, shake, hit, clock.ReceiptFingerprint),
            new(after, knockback, null, dx, f.Feedback, f.Writes));
    }

    public SourceCommonGuardStep FromHitReturn(SourceGuardClockFrame terminal, bool holdBack, bool inGuardDist)
    {
        if (_low) return FromHitReturn(terminal, holdBack, inGuardDist, false);
        ValidateHit(terminal);
        var f = terminal.Reaction;
        if (!f.TerminalRequested) throw new ArgumentException("Premature guard return.");
        // The 151 transfer grants ctrl, then the receiver's actual 130
        // header clears it again. 140 may be entered on this same tick.
        return Pose(new(130, 0, f.Animation, f.ControlTick, f.Control, 0), holdBack, inGuardDist);
    }
}
