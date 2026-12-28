using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Own-library standing High/Light receiver. The caller proves the actual
/// non-falling contact, runs globals first, applies payment and world X, and
/// executes the owned standing body immediately on the returned transfer.
/// </summary>
public sealed class SourceOwnedReceiver
{
    private const string Digest = "054E1A722D914464CFD6DFF37C5A8C2212F4726C3688E69132A1126ED2A79355";
    private static readonly JsonSerializerOptions Wire = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly Dictionary<int, JsonElement> _states = new();
    private readonly Dictionary<int, int> _air = new();
    private readonly Dictionary<int, int[]> _starts = new();
    private readonly Dictionary<int,bool> _probes=new();
    private readonly uint _stand, _crouch;

    public SourceOwnedReceiver(JsonElement doc)
    {
        if (doc.ValueKind != JsonValueKind.Object ||
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(doc, Wire))) != Digest)
            throw new ArgumentException("Unproved owned hit library.");
        foreach (var row in doc.GetProperty("states").EnumerateArray())
            _states.Add(row.GetProperty("state").GetInt32(), row.Clone());
        foreach (var row in doc.GetProperty("animations").EnumerateArray())
        {
            var times = row.GetProperty("durations").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            int id = row.GetProperty("action").GetInt32();
            _air.Add(id, times[^1] == -1 ? -1 : times.Sum());
            _starts.Add(id, Enumerable.Range(0, times.Length).Select(i => times.Take(i).Sum()).ToArray());
        }
        _probes.Add(5047,doc.GetProperty("selfAnim5047").GetBoolean());
        var friction = doc.GetProperty("friction");
        _stand = friction.GetProperty("stand.friction").GetUInt32();
        _crouch = friction.GetProperty("crouch.friction").GetUInt32();
    }

    // Only the separately authenticated mixed normal receiver can supply
    // more animations and SelfAnimExist operands. The public product,
    // entry restrictions and all of its contact fingerprints stay intact.
    internal SourceOwnedReceiver(JsonElement receiver,JsonElement reactions)
        : this(receiver.GetProperty("base"))
    {
        var probes=receiver.GetProperty("probes");
        if(probes.GetProperty("5047").GetBoolean()!=_probes[5047])
            throw new ArgumentException("Inconsistent standing receiver probe.");
        foreach(int n in new[]{5048,5049})
            _probes.Add(n,probes.GetProperty(n.ToString(CultureInfo.InvariantCulture)).GetBoolean());
        foreach(var row in reactions.EnumerateArray())
        {
            int id=row.GetProperty("action").GetInt32();
            int[] times=row.GetProperty("durations").Deserialize<int[]>()!;
            int total=times[^1]==-1 ? -1 : times.Sum();
            int[] starts=Enumerable.Range(0,times.Length).Select(i=>times.Take(i).Sum()).ToArray();
            if(_air.TryGetValue(id,out int prior))
            {
                if(prior!=total || !_starts[id].SequenceEqual(starts))
                    throw new ArgumentException("Inconsistent standing receiver AIR.");
                continue;
            }
            _air.Add(id,total);
            _starts.Add(id,starts);
        }
    }

    internal SourceGroundHitClockStep AdvanceNormal(SourceGroundHitClockFrame cursor)
    {
        if(_probes.Count!=3 || cursor.Reaction.TerminalRequested)
            throw new ArgumentException("Missing normal receiver authority.");
        return Advance(cursor);
    }

    public int Duration(int animation) => _air.TryGetValue(animation, out int d) ? d
        : throw new ArgumentException("Unknown owned hit animation.");

    public int Elements(int animation) => _starts.TryGetValue(animation, out var starts) ? starts.Length
        : throw new ArgumentException("Unknown owned hit animation.");

    public int ElementTime(int animation, int controlTick, int element)
    {
        _ = AnimTime(animation, controlTick);
        if (element < 1 || element > Elements(animation)) throw new ArgumentException("Unknown hit AIR element.");
        return controlTick - _starts[animation][element - 1];
    }

    public int AnimTime(int animation, int controlTick)
    {
        int d = Duration(animation);
        if (controlTick < 0 || (d >= 0 && controlTick > d) || controlTick > 64)
            throw new ArgumentException("Unknown owned hit AIR cursor.");
        return d < 0 ? controlTick + 1 : controlTick - d;
    }

    private static uint Orient(uint velocity, int facing) => facing == 1 ? velocity : SourceFloat32.Negate(velocity);

    /// <summary>Called once at collision. Pass raw HitDef values before MUGEN's
    /// +1 hit-time adjustment and local X before receiver facing conversion.</summary>
    public SourceGroundHitClockFrame Enter(int facing, uint localVelocityX, int slideTime, int hitTime, int shakeTime = 1)
    {
        if (facing is not (1 or -1) || !(shakeTime == 1 && slideTime == hitTime ||
                shakeTime == 10 && slideTime == 11 && hitTime is 11 or 14 && localVelocityX == BitConverter.SingleToUInt32Bits(-5f)) ||
            hitTime is < 1 or > 60 ||
            SourceFloat32.Sign(localVelocityX) >= 0)
            throw new ArgumentException("Unproved standing hit timing or direction.");
        SourceFloat32.Bound(localVelocityX, BitConverter.SingleToUInt32Bits(32f));
        var contact = new SourceGroundHitContact(1, 0, Orient(localVelocityX, facing), facing, slideTime, _stand, _crouch);
        string fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            shakeTime==1 ? (object)new { Owner = Digest, Contact = contact } : new { Owner = Digest, Contact = contact, shakeTime, hitTime }, Wire)));
        var head = _states[5000].GetProperty("header");
        if (head.GetProperty("velset").GetString() != "0,0") throw new ArgumentException("Missing hit entry reset.");
        var entry = new SourceGroundHitFrame(5000, 0, head.GetProperty("type").GetString()!,
            head.GetProperty("physics").GetString()!, 0, 0, false, 0, contact, fingerprint);
        return new(entry, 0, shakeTime, hitTime + 1, Digest);
    }

    // Checkpoints are public values. Reconstruct the complete finite cursor,
    // including the non-advancing terminal receipt, before accepting one.
    public void Validate(SourceGroundHitClockFrame cursor) => Validate(cursor,1,cursor.Reaction.Contact.SlideTime);

    internal void Validate(SourceGroundHitClockFrame cursor, int shakeTime, int hitTime)
    {
        var c = cursor.Reaction.Contact;
        var expected = Enter(c.Facing, Orient(c.WorldVelocityX, c.Facing), c.SlideTime, hitTime, shakeTime);
        if (cursor.ActiveTicks < 0 || cursor.ActiveTicks > expected.Hit + shakeTime)
            throw new ArgumentException("Unproved owned hit clock.");
        for (int i = 0; i < cursor.ActiveTicks; i++)
            expected = Advance(expected).After;
        if (cursor.Reaction.TerminalRequested) expected = Advance(expected).After;
        if (cursor != expected) throw new ArgumentException("Owned hit receipt or trajectory drift.");
    }

    public SourceGroundHitClockStep Step(SourceGroundHitClockFrame cursor) => Step(cursor,1,cursor.Reaction.Contact.SlideTime);

    internal SourceGroundHitClockStep Step(SourceGroundHitClockFrame cursor, int shakeTime, int hitTime)
    {
        Validate(cursor,shakeTime,hitTime);
        if (cursor.Reaction.TerminalRequested) throw new ArgumentException("Hit receipt was already retired.");
        return Advance(cursor);
    }

    private SourceGroundHitClockStep Advance(SourceGroundHitClockFrame cursor)
    {
        var f = cursor.Reaction;
        SourceGroundHitFeedback? feedback = null;
        bool reset = false;
        int? knockback = null;
        int writes = 0;
        static int Flag(bool value) => value ? 1 : 0;
        int Eval(JsonElement expression)
        {
            string key = expression.GetProperty("value").GetString()!;
            var args = expression.GetProperty("args");
            int E(int i) => Eval(args[i]);
            switch (expression.GetProperty("kind").GetString())
            {
                case "number": return int.Parse(key, CultureInfo.InvariantCulture);
                case "symbol": return key switch
                {
                    "time" => f.Time, "anim" => f.Animation, "animtime" => AnimTime(f.Animation, f.ControlTick),
                    "hitshakeover" => Flag(cursor.Shake <= 0), "hitover" => Flag(cursor.Hit < 0),
                    "pos y" or "ishelper" => 0,
                    _ => throw new ArgumentException("Unsupported receiver trigger.")
                };
                case "call" when key == "gethitvar": return args[0].GetProperty("value").GetString() switch
                {
                    "groundtype" => f.Contact.GroundType, "animtype" => f.Contact.AnimType,
                    "slidetime" => f.Contact.SlideTime, "yvel" or "fall" => 0,
                    _ => throw new ArgumentException("Unsupported receiver contact field.")
                };
                case "call" when key == "selfanimexist":
                    return _probes.TryGetValue(E(0),out bool present) ? Flag(present) : throw new ArgumentException("Unproved receiver AIR lookup.");
                case "call" when key == "ifelse":
                    int test = E(0), yes = E(1), no = E(2);
                    return test != 0 ? yes : no;
                case "unary" when key == "!": return Flag(E(0) == 0);
                case "interval" when key is "=[]" or "!=[]":
                    int value = E(0), lo = E(1), hi = E(2);
                    return Flag((value >= lo && value <= hi) == (key == "=[]"));
                case "binary":
                    // Legacy CNS expressions evaluate both sides. Separate
                    // trigger fields and alternative groups short-circuit.
                    int a = E(0), b = E(1);
                    return key switch
                    {
                        "=" => Flag(a == b), "!=" => Flag(a != b), ">=" => Flag(a >= b), ">" => Flag(a > b),
                        "&&" => Flag(a != 0 && b != 0), "||" => Flag(a != 0 || b != 0),
                        "+" => checked(a + b), "*" => checked(a * b),
                        _ => throw new ArgumentException("Unsupported receiver operator.")
                    };
                default: throw new ArgumentException("Unsupported receiver expression.");
            }
        }

        bool All(JsonElement group) => group.EnumerateArray().All(g => Eval(g) != 0);
        int? Run()
        {
            foreach (var row in _states[f.State].GetProperty("controllers").EnumerateArray())
            {
                if (!All(row.GetProperty("all")) || !row.GetProperty("groups").EnumerateArray().Any(All)) continue;
                var e = row.GetProperty("effect");
                int Read(string key) => Eval(e.GetProperty(key));
                switch (row.GetProperty("kind").GetString())
                {
                    case "changeanim":
                        int animation = Read("value");
                        _ = Duration(animation);
                        f = f with { Animation = animation, ControlTick = 0 };
                        writes++;
                        break;
                    case "changestate":
                        if (e.TryGetProperty("ctrl", out var ctrl)) f = f with { Control = Eval(ctrl) != 0 };
                        return Read("value");
                    case "forcefeedback":
                        // Persistent=0 permits the first activation only, even while
                        // the long shake restarts the reaction AIR on every tick.
                        if (f.Time != 0 && f.State == 5000) break;
                        if (f.Time != 0 || feedback.HasValue || row.GetProperty("persistent").GetInt32() != 0)
                            throw new ArgumentException("Unproved feedback repetition.");
                        var amp = e.GetProperty("amplitude");
                        uint? Amp(int i) => i < amp.GetArrayLength() ? amp[i].GetUInt32() : null;
                        feedback = new(f.State, f.Time, e.GetProperty("waveform").GetString()!, Read("time"),
                            Amp(0), Amp(1), Amp(2));
                        break;
                    case "hitvelset" when Read("x") == 1:
                        f = f with { VelocityX = Orient(f.Contact.WorldVelocityX, f.Contact.Facing) };
                        break;
                    case "velmul":
                        f = f with { VelocityX = SourceFloat32.Multiply(f.VelocityX, e.GetProperty("x").GetUInt32()) };
                        break;
                    case "velset" when Read("x") == 0:
                        f = f with { VelocityX = 0 };
                        break;
                    case "defencemulset" when Read("value") == 1:
                        reset = true;
                        break;
                    default: throw new ArgumentException("Unproved airborne, helper or other receiver effect.");
                }
            }
            return null;
        }

        int? transfer = Run();
        if (transfer == 5001 && f.State == 5000)
        {
            knockback = transfer;
            var header = _states[5001].GetProperty("header");
            f = f with { State = 5001, Time = 0, Physics = header.GetProperty("physics").GetString()! };
            transfer = Run();
        }
        if (transfer == 0 && f.State == 5001 && f.Control && reset && f.VelocityX == 0)
        {
            var terminal = f with { TerminalRequested = true };
            return new(cursor with { Reaction = terminal }, new(terminal, knockback, 0, 0, feedback, reset, writes));
        }
        if (transfer != null || f.Control || reset) throw new ArgumentException("Unproved receiver exit.");
        uint dx = f.VelocityX;
        uint velocity = f.Physics == "S" ? SourceFloat32.Multiply(dx, _stand) : dx;
        if (f.Physics == "S" && SourceFloat32.Compare(velocity & 0x7fffffffu, BitConverter.SingleToUInt32Bits(1f)) < 0)
            velocity = 0;
        int tick = f.ControlTick + 1;
        _ = AnimTime(f.Animation, tick);
        var after = f with { Time = f.Time + 1, ControlTick = tick, VelocityX = velocity };
        int shake = Math.Max(0, cursor.Shake - 1);
        var clock = new SourceGroundHitClockFrame(after, cursor.ActiveTicks + 1, shake,
            shake == 0 && cursor.Hit >= 0 ? cursor.Hit - 1 : cursor.Hit, cursor.Owner);
        return new(clock, new(after, knockback, null, dx, feedback, reset, writes));
    }
}
