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

    /// <summary>Restore meter per committed logic frame (0..3000).</summary>
    public int PowerRecoveryPerFrame { get; set; }

    /// <summary>Clamp both fighters to max meter after every settlement.</summary>
    public bool InfinitePower { get; set; }

    /// <summary>Last authoritative training recovery/finish adjustment (read-only diagnostics).</summary>
    public long AppliedRecoveryTotal { get; private set; }

    private int? _powerP1;
    private int? _powerP2;

    public void RequestPower(int? p1, int? p2)
    {
        if (p1.HasValue)
            _powerP1 = p1;
        if (p2.HasValue)
            _powerP2 = p2;
    }

    internal bool TryTakePowerRequest(out int? p1, out int? p2)
    {
        p1 = _powerP1;
        p2 = _powerP2;
        bool any = p1.HasValue || p2.HasValue;
        _powerP1 = null;
        _powerP2 = null;
        return any;
    }

    public void Validate()
    {
        if (HealthRecoveryPerFrame is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(HealthRecoveryPerFrame), HealthRecoveryPerFrame,
                "训练回血速度必须在 0..100 每帧。");
        if (PowerRecoveryPerFrame is < 0 or > 3000)
            throw new ArgumentOutOfRangeException(nameof(PowerRecoveryPerFrame), PowerRecoveryPerFrame,
                "训练回气速度必须在 0..3000 每帧。");
    }

    internal void RecordRecovery(int amount)
    {
        if (amount > 0)
            AppliedRecoveryTotal += amount;
    }

    public void ResetStats() => AppliedRecoveryTotal = 0;
}
