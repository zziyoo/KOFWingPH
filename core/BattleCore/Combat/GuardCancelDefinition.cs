namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Guard-cancel entry for a dedicated move: only reachable from ground Blockstun through
/// the matching command while the fighter can pay the full meter cost. The cost is returned
/// with the state transition and deducted once by the simulation (atomic).
/// </summary>
public sealed class GuardCancelDefinition
{
    public GuardCancelDefinition(string commandId, int powerCost, int minimumBlockstunTicks = 0,
        bool allowDuringBlockShake = false, bool forbidHeldDown = false)
    {
        if (string.IsNullOrWhiteSpace(commandId))
            throw new ArgumentException("Guard cancel command cannot be empty.", nameof(commandId));
        if (powerCost <= 0)
            throw new ArgumentOutOfRangeException(nameof(powerCost), powerCost, "Guard cancel power cost must be positive.");
        if (minimumBlockstunTicks < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumBlockstunTicks), minimumBlockstunTicks,
                "Minimum blockstun ticks cannot be negative.");

        CommandId = commandId;
        PowerCost = powerCost;
        MinimumBlockstunTicks = minimumBlockstunTicks;
        AllowDuringBlockShake = allowDuringBlockShake;
        ForbidHeldDown = forbidHeldDown;
    }

    public string CommandId { get; }
    public int PowerCost { get; }

    /// <summary>Ticks the fighter must already have spent in Blockstun (original HitShakeOver).</summary>
    public int MinimumBlockstunTicks { get; }

    /// <summary>Source 150/152 shake window (StateNo=150 || StateNo=152), instead of HitShakeOver-based blockstun ticks.</summary>
    public bool AllowDuringBlockShake { get; }

    /// <summary>Source CMD !holddown condition: reject this cancel while Down is held.</summary>
    public bool ForbidHeldDown { get; }
}
