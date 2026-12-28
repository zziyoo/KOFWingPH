using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Two selected root libraries in the same unscaled ground plane.
/// The host schedules controllers, resolves guard eligibility and priority,
/// and consumes each activation after its first accepted contact.</summary>
internal sealed class SourceDuelContact
{
    private const string Digest = "55919AA8A1A6FCADFB6431B3C2A9ADA4833CB8663694EE83F2B91C8DA1B9DEBE";
    private static readonly JsonSerializerOptions Wire = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly record struct Box(int Left, int Top, int Right, int Bottom)
    {
        internal static Box Read(JsonElement b) =>
            new(b[0].GetInt32(), b[1].GetInt32(), b[2].GetInt32(), b[3].GetInt32());

        internal (float Left, float Right) World(float x, int facing) =>
            facing == 1 ? (x + Left, x + Right) : (x - Right, x - Left);
    }

    private sealed class Track
    {
        private readonly int[] _times;
        private readonly Box[][] _attack, _hurt;
        internal int Duration { get; }

        internal Track(JsonElement row)
        {
            Box[][] Boxes(string key) => row.GetProperty(key).EnumerateArray()
                .Select(f => f.EnumerateArray().Select(Box.Read).ToArray()).ToArray();
            _times = row.GetProperty("durations").EnumerateArray().Select(n => n.GetInt32()).ToArray();
            _attack = Boxes("attack");
            _hurt = Boxes("hurt");
            Duration = _times[^1] == -1 ? -1 : _times.Sum();
        }

        // The committed clock is one past the executed tick. Resolve each
        // element individually, including a finite lead-in before a held -1.
        internal Box[] At(int committed, bool attack)
        {
            if (committed < 1) throw new ArgumentException("Collision before the first AIR element.");
            for (int i = 0; i < _times.Length; i++)
                if (_times[i] == -1 || (committed -= _times[i]) <= 0)
                    return (attack ? _attack : _hurt)[i];
            throw new ArgumentException("Collision past a finite AIR action.");
        }
    }

    private sealed class Bank
    {
        private readonly Dictionary<int, Track> _air;
        internal readonly string Archive;
        internal readonly int Life, Front, AttackDistance;
        internal readonly float Attack;
        internal readonly double Defense;

        internal Bank(JsonElement row)
        {
            Archive = row.GetProperty("archiveSha256").GetString()!;
            AttackDistance = row.GetProperty("attackDistance").GetInt32();
            int Constant(string name) => row.GetProperty("constants").GetProperty(name).GetInt32();
            Life = Constant("life");
            Front = Constant("front");
            Attack = Constant("attack") / 100f;
            Defense = Constant("defence") / 100f;
            _air = row.GetProperty("animations").EnumerateArray()
                .ToDictionary(r => r.GetProperty("action").GetInt32(), r => new Track(r));
        }

        internal Track Air(int action) => _air.TryGetValue(action, out var track) ? track :
            throw new ArgumentException("Unlinked duel AIR action.");
    }

    private sealed record Move(int Animation, int HitDefSite, int Activation, int Juggle, int SpritePriority,
        SourceOwnedHitDef Hit, SourceOwnedNormal? Body = null);

    private readonly Bank _owned, _peer;
    private readonly Dictionary<(bool Zero, int State), Move> _moves = new();

    internal SourceDuelContact(JsonElement doc)
    {
        if (doc.ValueKind != JsonValueKind.Object ||
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(doc, Wire))) != Digest)
            throw new ArgumentException("Unproved duel contact product.");
        var owned = doc.GetProperty("owned");
        var peer = doc.GetProperty("peer");
        _owned = new(owned);
        _peer = new(peer);
        foreach (var n in owned.GetProperty("normals").EnumerateArray())
        {
            var body = new SourceOwnedNormal(n);
            var header = n.GetProperty("header");
            int Value(string k) => int.Parse(header.GetProperty(k).GetString()!, CultureInfo.InvariantCulture);
            int site = n.GetProperty("controllers").EnumerateArray()
                .Single(c => c.GetProperty("kind").GetString() == "hitdef").GetProperty("line").GetInt32();
            _moves.Add((true, n.GetProperty("state").GetInt32()), new(Value("anim"), site, 0,
                header.TryGetProperty("juggle", out _) ? Value("juggle") : 0, Value("sprpriority"), body.Hit, body));
        }
        foreach (var n in peer.GetProperty("normals").EnumerateArray())
        {
            int Value(string k) => n.GetProperty(k).GetInt32();
            int Pair(string k, int i) => n.GetProperty(k)[i].GetInt32();
            // char.go:1027-1042. Truncate each hit award first, then
            // compute the guard awards from those integers.
            int Power(string k) => checked((int)(doc.GetProperty(k).GetSingle() * Value("damage")));
            int attack = Power("attackPowerMul"), receive = Power("receivePowerMul");
            // The shared record uses Slide and Velocity for guards too.
            // This is valid for the selected MUGEN inheritance rules only.
            if (Value("guardDamage") != 0 || Value("guardSlide") != Value("slide") ||
                Value("guardHitTime") != Value("slide") || Value("guardVelocity") != Value("velocity"))
                throw new ArgumentException("Unsupported guard overrides.");
            var hit = new SourceOwnedHitDef(Value("id"), Value("priority"), Value("damage"),
                Pair("pause", 0), Pair("pause", 1), Value("groundHitTime"), Value("slide"),
                Value("velocity"), attack, receive, Pair("hitSound", 0), Pair("hitSound", 1),
                Value("spark"), Pair("sparkXY", 0), Pair("sparkXY", 1), Pair("guardPause", 0),
                Pair("guardPause", 1), Value("guardCtrlTime"), attack / 2, receive / 2,
                Pair("guardSound", 0), Pair("guardSound", 1), Value("guardSpark"), Value("airHitTime"),
                Pair("airVelocity", 0), Pair("airVelocity", 1), n.GetProperty("yAccel").GetSingle());
            _moves.Add((false, Value("state")), new(Value("animation"), Value("hitDefSite"),
                Value("activation"), Value("juggle"), Value("spritePriority"), hit));
        }
    }

    private Bank Library(bool zero) => zero ? _owned : _peer;
    private Move Normal(bool zero, int state) => _moves.TryGetValue((zero, state), out var move)
        ? move : throw new ArgumentException("Foreign normal for this owner.");

    internal string Archive(bool zero) => Library(zero).Archive;
    internal int MinimumGap => _owned.Front + _peer.Front + 1;
    internal int Duration(bool zero, int animation) => Library(zero).Air(animation).Duration;
    internal SourceOwnedNormal Owned(int state) => Normal(true, state).Body!;

    // Pause and shake are raw source values. Only the host converts the
    // attacker's WinMUGEN pause to remaining ticks after the collision.
    internal SourceOwnedHitDef Hit(bool zero, int previousState = 0, int state = 200)
    {
        var move = Normal(zero, state);
        return move.Body?.HitFor(previousState) ?? move.Hit;
    }

    internal int GuardDistance(bool zero, int committed, int state = 200)
    {
        var move = Normal(zero, state);
        if (committed < 0 || committed > Duration(zero, move.Animation))
            throw new ArgumentException("Invalid normal guard clock.");
        return move.Body?.GuardDistance(committed) ?? _peer.AttackDistance;
    }

    // char.go:8910-8939,11915,12938. The host admits only non-lethal hits
    // in single mode at unit global multipliers and checks remaining life.
    internal int Damage(bool zero, int raw)
    {
        if (raw < 0) throw new ArgumentException("Healing is outside the normal contact contract.");
        if (raw == 0) return 0;
        var target = Library(!zero);
        double scaled = raw * (Library(zero).Attack / target.Defense);
        return checked((int)Math.Round(Math.Clamp(scaled, 1d, target.Life), MidpointRounding.AwayFromZero));
    }

    private bool Pose(bool zero, SourceActualNeutralFrame target) => target.State switch
    {
        0 => target.Animation == 0,
        10 or 11 or 12 => target.Animation == target.State,
        20 => target.Animation is 20 or 21,
        // Guard posture can switch before the entry AIR changes. Collision
        // follows the displayed animation, not a synthetic standing box.
        120 => target.Animation is 120 or 121,
        130 or 131 => target.Animation is 130 or 131 or 150 or 151,
        140 => target.Animation is 140 or 141,
        150 or 151 or 152 or 153 => target.Animation is 130 or 131 or 150 or 151,
        5000 or 5001 => target.Animation is 5000 or 5005,
        5010 or 5011 => target.Animation is 5010 or 5015,
        200 or 201 or 205 => target.Attack != null && target.Animation == Normal(zero, target.State).Animation,
        _ => false
    };

    // Geometry for this direction only. A fresh HitDef can re-hit a
    // reacting target but the host must first clear the old activation
    // (bytecode.go:8610, char.go:865-868,14159-14164).
    internal bool Contact(bool zero, SourceActualNeutralFrame attacker, SourceActualNeutralFrame target)
    {
        if (attacker.Attack is not { HitDefActive: true } active) return false;
        var move = Normal(zero, attacker.State);
        float x = BitConverter.UInt32BitsToSingle(attacker.PositionX);
        float y = BitConverter.UInt32BitsToSingle(target.PositionX);
        if (string.IsNullOrEmpty(attacker.Owner) || string.IsNullOrEmpty(target.Owner) ||
            attacker.Owner == target.Owner || (attacker.Owned != null) != zero || (target.Owned != null) == zero ||
            attacker.Animation != move.Animation || attacker.Time != attacker.AirTime ||
            attacker.Time <= move.Activation || active.EntryFrame < 0 ||
            active.ActivatedFrame != checked(active.EntryFrame + move.Activation) ||
            active.HitDefSite != move.HitDefSite || active.Juggle != move.Juggle ||
            active.SpritePriority != move.SpritePriority || attacker.VelocityX != 0 ||
            attacker.Facing is not (-1 or 1) || attacker.Facing != -target.Facing ||
            !float.IsFinite(x) || !float.IsFinite(y) || (y - x) * attacker.Facing < MinimumGap ||
            !Pose(!zero, target))
            throw new ArgumentException("Unproved mixed normal activation, direction or target pose.");
        var attack = Library(zero).Air(attacker.Animation).At(attacker.AirTime, true);
        var hurt = Library(!zero).Air(target.Animation).At(target.AirTime, false);
        // Native system.go:2160-2206 compares float32 edges inclusively.
        foreach (var a in attack)
        foreach (var b in hurt)
        {
            if (a.Bottom < b.Top || b.Bottom < a.Top) continue;
            var from = a.World(x, attacker.Facing);
            var to = b.World(y, target.Facing);
            if (from.Right >= to.Left && to.Right >= from.Left) return true;
        }
        return false;
    }
}
