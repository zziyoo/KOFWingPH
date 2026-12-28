using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>One unguarded standing contact across two independently selected
/// libraries. The enclosing scheduler binds each owner to its archive,
/// verifies control and global effects, and consumes a successful activation.</summary>
internal sealed class SourceMixedContact
{
    private const string Digest = "AABB0E474442584276E19DA6498C824D9050AE9B7729C2598F6E1877231C4BD0";
    private readonly record struct Box(int Left, int Top, int Right, int Bottom)
    {
        internal static Box Parse(JsonElement row) =>
            new(row[0].GetInt32(), row[1].GetInt32(), row[2].GetInt32(), row[3].GetInt32());

        internal (float Left, float Right) World(float x, int facing) =>
            facing == 1 ? (x + Left, x + Right) : (x - Right, x - Left);
    }

    // Each AIR cursor points just past the tick that was displayed before
    // collision. The last committed tick of an element still uses its boxes.
    private sealed class Track
    {
        private readonly int[] _ends;
        private readonly Box[][] _boxes;

        internal Track(JsonElement role)
        {
            int end = 0;
            _ends = role.GetProperty("durations").EnumerateArray().Select(t => end += t.GetInt32()).ToArray();
            _boxes = role.GetProperty("boxes").EnumerateArray()
                .Select(frame => frame.EnumerateArray().Select(Box.Parse).ToArray()).ToArray();
        }

        internal Box[] At(int committed)
        {
            if (committed < 1 || committed > _ends[^1])
                throw new ArgumentException("Invalid cross-owner contact AIR clock.");
            return _boxes[Array.FindIndex(_ends, n => committed <= n)];
        }
    }

    private readonly Track _attack, _hurt;
    private readonly int _site;
    private readonly float _attackMultiplier;
    private readonly double _finalDefense;
    internal string AttackerArchive { get; }
    internal string TargetArchive { get; }
    internal int MinimumGap { get; }
    internal int TargetLife { get; }

    internal SourceMixedContact(JsonElement doc)
    {
        if (doc.ValueKind != JsonValueKind.Object ||
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(doc))) != Digest)
            throw new ArgumentException("Unproved cross-owner contact product.");

        var a = doc.GetProperty("attacker");
        var t = doc.GetProperty("target");
        AttackerArchive = a.GetProperty("archiveSha256").GetString()!;
        TargetArchive = t.GetProperty("archiveSha256").GetString()!;
        _attack = new(a);
        _hurt = new(t);
        _site = a.GetProperty("hitDefSite").GetInt32();
        int Constant(JsonElement role, string key) => role.GetProperty("constants").GetProperty(key).GetInt32();
        MinimumGap = Constant(a, "front") + Constant(t, "front") + 1;
        TargetLife = Constant(t, "life");
        _attackMultiplier = Constant(a, "attack") / 100f;
        _finalDefense = Constant(t, "defence") / 100f;
    }

    // char.go:8910-8939,11915,12938. First unguarded hit against a live
    // full-health single, with the default kill flag and no custom modifiers.
    internal int Damage(int raw)
    {
        if (raw < 0) throw new ArgumentException("Healing is outside the contact contract.");
        if (raw == 0) return 0;
        double scaled = raw * ((double)_attackMultiplier / _finalDefense);
        return checked((int)Math.Round(Math.Clamp(scaled, 1d, TargetLife), MidpointRounding.AwayFromZero));
    }

    internal bool Contact(SourceActualNeutralFrame attacker, SourceActualNeutralFrame target)
    {
        if (attacker.Attack is not { HitDefActive: true } active) return false;
        float x = BitConverter.UInt32BitsToSingle(attacker.PositionX);
        float y = BitConverter.UInt32BitsToSingle(target.PositionX);
        if (string.IsNullOrEmpty(attacker.Owner) || string.IsNullOrEmpty(target.Owner) ||
            attacker.Owner == target.Owner || attacker.State != 200 || attacker.Animation != 200 ||
            attacker.AirTime != attacker.Time || active.HitDefSite != _site ||
            active.EntryFrame < 0 || active.ActivatedFrame != active.EntryFrame ||
            attacker.ContactFreeze != 0 || attacker.Hit != null || attacker.VelocityX != 0 ||
            target.State != 0 || target.Animation != 0 || target.Attack != null ||
            target.ContactFreeze != 0 || target.Hit != null || target.VelocityX != 0 ||
            attacker.Facing is not (-1 or 1) || attacker.Facing != -target.Facing ||
            !float.IsFinite(x) || !float.IsFinite(y) || (y - x) * attacker.Facing < MinimumGap)
            throw new ArgumentException("Unproved cross-owner contact pose or activation.");

        var attack = _attack.At(attacker.AirTime);
        var hurt = _hurt.At(target.AirTime);
        // system.go:2160-2206. World-space float32 edges, touching included.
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
