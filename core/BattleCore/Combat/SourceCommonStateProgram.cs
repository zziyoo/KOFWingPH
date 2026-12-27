using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

// Velocity uses native local coordinates and binary32 bits. Owner, stage,
// global actions and post-physics landings are outside the positive StateDef.
public readonly record struct SourceCommonFrame(int Time, int Animation, int AnimTime,
    uint VelocityX, uint VelocityY, bool Control, bool Alive, int SystemVariable1, int Fired = 0);

public readonly record struct SourceCommonTick(SourceCommonFrame After, int? RequestedState);

/// <summary>
/// Typed local product of the selected ZSS StateDef. Does not constitute a fighter
/// or register a fallback terminal. A state transfer must resolve in the owning
/// root graph before that graph can execute in a battle.
/// </summary>
public sealed class SourceCommonStateProgram
{
    // This is an exact dialect gate over parsed, ordered source instructions,
    // independent of animation lengths and the character's movement constants.
    private const string Source = "d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0";
    private const string Stand = "ae099ce76b27de2f2443a7b6b24cfadfe6e4c816ee1dc52083beb0caed4c81b5";
    private const string Jump = "b5ac6d464b03192ec816ae578d8cbc4bc20385508faabd375840afe171c9d442";
    private static readonly JsonSerializerOptions Wire = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly Dictionary<int, int> _clocks = new();
    private readonly JsonElement _blocks;
    private readonly uint _friction, _threshold, _gravity;
    private readonly bool _descending;
    internal IEnumerable<int> AnimationIds=>_clocks.Keys;
    public int State { get; }
    internal uint GravityBits => _gravity;
    internal uint StandFrictionBits => _friction;

    public static SourceCommonStateProgram Parse(JsonElement input,bool allowDescending=false)
    {
        try { return new(input,allowDescending); }
        catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException or
                                     FormatException or OverflowException or JsonException)
        {
            throw new ArgumentException("Malformed common state program.", error);
        }
    }

    static void Fields(JsonElement value, params string[] fields)
    {
        var expected = fields.ToHashSet(StringComparer.Ordinal);
        foreach (var field in value.EnumerateObject())
            if (!expected.Remove(field.Name)) throw new ArgumentException("Unexpected or repeated common state field.");
        if (expected.Count != 0) throw new ArgumentException("Missing common state field.");
    }

    private SourceCommonStateProgram(JsonElement p,bool allowDescending)
    {
        Fields(p, "format", "sourceSha256", "line", "state", "stateType", "physics", "spritePriority",
            "movement", "animations", "blocks");
        State = p.GetProperty("state").GetInt32();
        _descending=allowDescending&&State==50;
        string axis = State == 0 ? "S" : "A";
        if (p.GetProperty("format").GetInt32() != 1 || p.GetProperty("sourceSha256").GetString() != Source ||
            State is not (0 or 50) || p.GetProperty("line").GetInt32() != (State == 0 ? 23 : 145) ||
            p.GetProperty("stateType").GetString() != axis || p.GetProperty("physics").GetString() != axis ||
            (State == 0 ? p.GetProperty("spritePriority").GetInt32() != 0 :
                          p.GetProperty("spritePriority").ValueKind != JsonValueKind.Null))
            throw new ArgumentException("Unsupported common state identity or header.");
        var blocks = p.GetProperty("blocks");
        if (blocks.GetArrayLength() != (State == 0 ? 4 : 2) || blocks.GetRawText().Length > 64 * 1024)
            throw new ArgumentException("Invalid common state block inventory.");
        var sha = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(blocks, Wire));
        if (!sha.AsSpan().SequenceEqual(Convert.FromHexString(State == 0 ? Stand : Jump)))
            throw new ArgumentException("Unproved common state instructions.");
        _blocks = blocks.Clone();

        var movement = p.GetProperty("movement");
        Fields(movement, "stand.friction", "stand.friction.threshold", "yaccel");
        uint Positive(string key, int maximum)
        {
            uint raw = movement.GetProperty(key).GetUInt32();
            if (!SourceFloat32.Finite(raw) || SourceFloat32.Sign(raw) <= 0 || SourceFloat32.Compare(raw, Bits(maximum)) > 0)
                throw new ArgumentException("Invalid movement constant.");
            return raw;
        }
        _gravity = Positive("yaccel", 16);
        _threshold = Positive("stand.friction.threshold", 16);
        _friction = Positive("stand.friction", 1);
        int[] actions = State == 0 ? [0, 5] : _descending?[41,42,43,44,45,46]:[41,42,43];
        int count=p.GetProperty("animations").GetArrayLength();
        if (_descending?count is <4 or >6:count!=actions.Length)
            throw new ArgumentException("Unsupported common animation inventory.");
        foreach (var animation in p.GetProperty("animations").EnumerateArray())
        {
            Fields(animation, "action", "durations");
            int id = animation.GetProperty("action").GetInt32();
            var times = animation.GetProperty("durations");
            if (!actions.Contains(id) || times.GetArrayLength() is < 1 or > 1024)
                throw new ArgumentException("Unexpected common animation or length.");
            int length = 0;
            for (int i = 0; i < times.GetArrayLength(); i++)
            {
                int duration = times[i].GetInt32();
                bool held = State == 50 && i == times.GetArrayLength() - 1;
                if (held ? duration != -1 : duration is < 1 or > 3600)
                    throw new ArgumentException("Unsupported common animation duration.");
                length += duration;
            }
            // Native AnimTime starts at 1 for an infinite hold, otherwise
            // at negative action duration. The trigger reads it before Update.
            _clocks.Add(id, State == 50 ? 1 : -length);
        }
        if(_descending&&!new[]{41,42,43}.All(_clocks.ContainsKey))throw new ArgumentException("Missing ascent AIR.");
    }

    static uint Bits(int value) => SourceFloat32.FromFixed(FixedPoint.FromInt(value));
    static int Flag(bool value) => value ? 1 : 0;

    // Evaluate only the instruction trees admitted above. No dynamic identifiers,
    // target redirects, source text, callbacks or generic reflection are used.
    int Eval(JsonElement expr, SourceCommonFrame f)
    {
        string key = expr[1].GetString()!;
        int Arg(int index) => Eval(expr[index + 2], f);
        if (expr[0].GetString() == "number") return int.Parse(key, CultureInfo.InvariantCulture);
        switch (key)
        {
            case "time": return f.Time;
            case "anim": return f.Animation;
            case "animtime": return f.AnimTime;
            case "alive": return Flag(f.Alive);
            case "cond": return Arg(0) != 0 ? Arg(1) : Arg(2);
            case "ifelse":
                int condition = Arg(0), whenTrue = Arg(1), whenFalse = Arg(2);
                return condition != 0 ? whenTrue : whenFalse;
            case "selfanimexist": return Flag(_clocks.ContainsKey(Arg(0)));
            case "const240p": return Arg(0); // verified 320x240 native coordinates
            case "-": return checked(-Arg(0));
            case "+": return checked(Arg(0) + Arg(1));
            case "!": return Flag(Arg(0) == 0);
            case "&&": return Flag(Arg(0) != 0 && Arg(1) != 0);
            case "||": return Flag(Arg(0) != 0 || Arg(1) != 0);
            case "=[]": return Flag(Arg(0) >= Arg(1) && Arg(0) <= Arg(2));
            case "!=": return Flag(Arg(0) != Arg(1));
            case "=": case "<": case ">":
                // Keep Time and AIR arithmetic integral. Only velocity comparisons
                // enter the source's binary32 domain.
                int cmp = expr[2][1].GetString() switch
                {
                    "vel x" => SourceFloat32.Compare(f.VelocityX, Bits(Arg(1))),
                    "vel y" => SourceFloat32.Compare(f.VelocityY, Bits(Arg(1))),
                    "abs" => SourceFloat32.Compare(f.VelocityX & 0x7fffffff, _threshold),
                    _ => Arg(0).CompareTo(Arg(1))
                };
                return Flag(key == "=" ? cmp == 0 : key == "<" ? cmp < 0 : cmp > 0);
            default: throw new InvalidOperationException("Unproved common expression.");
        }
    }

    public SourceCommonTick Execute(SourceCommonFrame f)
    {
        if (f.Time < 0 || f.Animation < 0 ||
            (_descending?f.Time==0?f.Fired!=0:f.Animation is >=44 and <=46?f.Fired!=2:f.Fired!=0:f.Fired!=0) ||
            State == 50 && f.Time != 0 && !_clocks.ContainsKey(f.Animation) ||
            !SourceFloat32.Finite(f.VelocityX) || !SourceFloat32.Finite(f.VelocityY))
            throw new ArgumentException("Unproved common actor input.");
        int bit = 1;
        foreach (var block in _blocks.EnumerateArray())
        {
            int flag = block[1].GetBoolean() ? bit : 0;
            bit <<= 1;
            if ((f.Fired & flag) != 0 || Eval(block[2], f) == 0) continue;
            f = f with { Fired = f.Fired | flag };
            foreach (var op in block[3].EnumerateArray())
            {
                int Value(int i) => Eval(op[i][1], f);
                switch (op[0].GetString())
                {
                    case "sysvar":
                        if (Value(1) != 1) throw new InvalidOperationException("Unproved system variable.");
                        f = f with { SystemVariable1 = Value(2) };
                        break;
                    case "changeanim":
                        int action = Value(1);
                        f = f with { Animation = action, AnimTime = _clocks[action] };
                        break;
                    case "velset":
                        f = op[1][0].GetString() == "x" ? f with { VelocityX = Bits(Value(1)) }
                            : f with { VelocityY = Bits(Value(1)) };
                        break;
                    case "changestate":
                        return new(f with { Control = Value(2) != 0 }, Value(1));
                    default: throw new InvalidOperationException("Unproved common instruction.");
                }
            }
        }
        return new(f, null);
    }

    /// <summary>Advance only the same-state clock and free velocity. State transfers,
    /// landing, stage positions and collisions are separate owner responsibilities.</summary>
    public SourceCommonFrame AdvanceClock(SourceCommonTick tick)
    {
        var f = tick.After;
        if (tick.RequestedState.HasValue || !_clocks.TryGetValue(f.Animation, out var start))
            throw new InvalidOperationException("Common state requires a linked transition or external animation.");
        return f with {
            Time = checked(f.Time + 1), AnimTime = checked((f.AnimTime == 0 ? start : f.AnimTime) + 1),
            VelocityX = State == 0 ? SourceFloat32.Multiply(f.VelocityX, _friction) : f.VelocityX,
            VelocityY = State == 50 ? SourceFloat32.Add(f.VelocityY, _gravity) : f.VelocityY
        };
    }
}
