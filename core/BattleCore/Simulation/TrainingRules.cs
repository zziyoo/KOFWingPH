namespace NewKOF.BattleCore.Simulation;

/// <summary>
/// Optional practice-mode rules. These are applied inside the authoritative simulation
/// after normal combat settlement, so the UI never edits fighter fields directly.
/// Default/null rules preserve every historical combat path bit-for-bit.
/// </summary>
public sealed class TrainingRules
{
    /// <summary>Never finish the round through KO/double-KO; health is clamped to at least 1.</summary>
    public bool PreventKnockout { get; set; } = true;

    /// <summary>Health restored per committed logic frame (0..100). Applied only while not in stun.</summary>
    public int HealthRecoveryPerFrame { get; set; }

    /// <summary>Last authoritative training recovery/finish adjustment (read-only diagnostics).</summary>
    public long AppliedRecoveryTotal { get; private set; }

    public void Validate()
    {
        if (HealthRecoveryPerFrame is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(HealthRecoveryPerFrame), HealthRecoveryPerFrame,
                "训练回血速度必须在 0..100 每帧。");
    }

    internal void RecordRecovery(int amount)
    {
        if (amount > 0)
            AppliedRecoveryTotal += amount;
    }

    public void ResetStats() => AppliedRecoveryTotal = 0;
}
