namespace NewKOF.BattleCore.State;

/// <summary>Evaluated expressions only; target context and attack/defense multipliers remain contact-time.</summary>
public readonly record struct HitDefPayload(string Identity, int ExecutedTick, long? Damage, long? GuardDamage, bool Counter, bool Disabled = false);

/// <summary>Immutable, structurally comparable payloads owned by one move instance.</summary>
public sealed class HitDefPayloadState : IEquatable<HitDefPayloadState>
{
    public HitDefPayloadState(string moveId, int attackStartFrame, IReadOnlyList<HitDefPayload> payloads)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moveId);
        ArgumentNullException.ThrowIfNull(payloads);
        if (attackStartFrame < 0 || payloads.Count == 0 || payloads.Any(p =>
            string.IsNullOrWhiteSpace(p.Identity) || p.ExecutedTick < 0) ||
            payloads.Select(p => p.Identity).Distinct().Count() != payloads.Count)
            throw new ArgumentException("Invalid retained HitDef state.");
        MoveId = moveId;
        AttackStartFrame = attackStartFrame;
        Payloads = Array.AsReadOnly(payloads.OrderBy(p => p.Identity, StringComparer.Ordinal).ToArray());
    }
    public string MoveId { get; }
    public int AttackStartFrame { get; }
    public IReadOnlyList<HitDefPayload> Payloads { get; }
    public HitDefPayload? Find(string identity) => Payloads.Where(p => p.Identity == identity).Select(p => (HitDefPayload?)p).FirstOrDefault();
    public bool Equals(HitDefPayloadState? other) => other is not null && MoveId == other.MoveId &&
        AttackStartFrame == other.AttackStartFrame && Payloads.SequenceEqual(other.Payloads);
    public override bool Equals(object? obj) => obj is HitDefPayloadState other && Equals(other);
    public override int GetHashCode()
    {
        var hash = new HashCode(); hash.Add(MoveId); hash.Add(AttackStartFrame);
        foreach (var payload in Payloads) hash.Add(payload);
        return hash.ToHashCode();
    }
}
