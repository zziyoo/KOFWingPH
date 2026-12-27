namespace NewKOF.BattleCore.State;

/// <summary>A past accepted strike/guard, not a promise that the target is still acquired.
/// Instance 0 names the round's root in that seat; positive IDs name exact source objects.
/// These value identities are never dereferenced by a Target controller.</summary>
public sealed record TargetAcquisition(int Frame, int AttackerSeat, int AttackerInstanceId,
    int AttackerCreatedFrame, int TargetSeat, int TargetInstanceId, int TargetCreatedFrame,
    int AttackStartFrame, int AttackPhaseTick, int ContactGroup, int ContactEpoch,
    string MoveId, bool Blocked, int? HitDefController = null);

/// <summary>Opt-in, round-local acquisition facts. Recovery/destruction does not erase history.
/// This archive deliberately has no live-target lookup or release operation.</summary>
public sealed class TargetAcquisitionState
{
    public const int MaxRecords = 16384;
    public IReadOnlyList<TargetAcquisition> Records { get; }

    public TargetAcquisitionState(IReadOnlyList<TargetAcquisition> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        if(records.Count > MaxRecords) throw new ArgumentException("Target acquisition archive budget exceeded.");
        Records = Array.AsReadOnly(records.ToArray());
    }

    // Repeated geometry must not produce repeated facts for one exact attack/target.
    // Blocked and Frame describe the first accepted outcome, not a second identity.
    private static TargetAcquisition Key(TargetAcquisition r) => r with { Frame = 0, Blocked = false };

    internal TargetAcquisitionState Append(IReadOnlyList<TargetAcquisition> accepted)
    {
        if(accepted.Count == 0) return this;
        var seen = Records.Select(Key).ToHashSet();
        var result = Records.ToList();
        foreach(var fact in accepted)
            if(seen.Add(Key(fact))) result.Add(fact);
        return new(result);
    }

    internal void Validate(int frame)
    {
        var seen = new HashSet<TargetAcquisition>();
        int previous = -1;
        foreach(var r in Records) {
            if(r is null || r.Frame < previous || r.Frame < 0 || r.Frame >= frame ||
                r.AttackerSeat is not (0 or 1) || r.TargetSeat != 1-r.AttackerSeat ||
                r.AttackerInstanceId < 0 || r.TargetInstanceId < 0 ||
                r.AttackerCreatedFrame < 0 || r.AttackerCreatedFrame > r.Frame ||
                r.TargetCreatedFrame < 0 || r.TargetCreatedFrame > r.Frame ||
                r.AttackerInstanceId == 0 && r.AttackerCreatedFrame != 0 ||
                r.TargetInstanceId == 0 && r.TargetCreatedFrame != 0 ||
                r.AttackStartFrame < r.AttackerCreatedFrame || r.AttackStartFrame > r.Frame ||
                r.AttackPhaseTick is < 0 or > 3599 || r.ContactGroup is < 0 or > 31 ||
                r.ContactEpoch is < 0 or > 3600 || r.HitDefController is < 0 ||
                string.IsNullOrWhiteSpace(r.MoveId) || r.MoveId.Length > 256 || !seen.Add(Key(r)))
                throw new ArgumentException("Invalid target acquisition identity, order or duplicate fact.");
            previous = r.Frame;
        }
    }
}
