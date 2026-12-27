namespace NewKOF.BattleCore.Simulation;

/// <summary>
/// Single human contact after collision eligibility. Guard is the defender's
/// current guard flag. Attack already includes the source base attack factor.
/// NoKO includes the global flag. No automatic posture switching is applied.
/// </summary>
public sealed record BattleContact(string Kind, bool Guard, bool Unguardable, bool AlreadyHit,
    bool AlreadyGuarded, bool High, bool Low, bool Air, int Life, int Damage, int Chip,
    bool Kill, bool GuardKill, bool NoKO, bool NoGuardKO, float Attack, double Defence, bool Bounded);

/// <summary>A matching guard can still cause a KO. Amount is the damage to accrue once.</summary>
public sealed record ContactResult(bool Matched, bool Blocked, int Amount);

/// <summary>
/// Non-custom reaction point. Guarded includes the guard survival check,
/// and Lethal excludes local and global KO protection.
/// </summary>
public sealed record BattleReaction(string Kind, bool Grounded, bool Trip, bool Guarded,
    bool Lethal, bool ForceStand, bool ForceCrouch);

public sealed partial class SourceMotionProgram
{
    public ContactResult Resolve(BattleContact input) => ResolveContact(input);

    internal static ContactResult ResolveContact(BattleContact input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Kind is not ("S" or "C" or "A" or "L") ||
            input.Life < 0 || input.Damage < 0 || input.Chip < 0 ||
            !float.IsFinite(input.Attack) || input.Attack < 0 ||
            !double.IsFinite(input.Defence) || input.Defence < 0)
            throw new ArgumentException("Invalid single-contact facts.", nameof(input));

        bool matched = input.Guard && !input.Unguardable && (!input.AlreadyHit || input.AlreadyGuarded)
            && (input.Kind switch {
                "S" => input.High,
                "C" => input.Low,
                "A" => input.Air,
                _ => false
            });

        // Guard survival always uses bounded chip. A lethal guard uses hit
        // damage but retains the kill flag selected by the matching guard.
        bool kill = matched ? input.GuardKill : input.Kill;
        bool blocked = matched && (input.Life > Scale(input.Chip, true) || input.NoKO || input.NoGuardKO);
        return new(matched, blocked, Scale(blocked ? input.Chip : input.Damage, input.Bounded));

        int Scale(int raw, bool bounded)
        {
            if (raw == 0 || input.Attack == 0) return 0;
            // Preserve the source float32 attack and divide in float64.
            double amount = raw * ((double)input.Attack / input.Defence);
            if (amount is > 0 and < 1) amount = 1;
            if (bounded) amount = Math.Min(amount, input.Life);
            // This domain excludes healing, including the zero-life legacy quirk.
            if (!kill && amount >= input.Life) amount = Math.Max(0, input.Life - 1);
            return (int)Math.Clamp(Math.Round(amount, MidpointRounding.AwayFromZero), 0, int.MaxValue);
        }
    }

    public int React(BattleReaction input) => ReactionState(input);

    internal static int ReactionState(BattleReaction input)
    {
        ArgumentNullException.ThrowIfNull(input);
        string kind = input.Kind;
        if (kind is not ("S" or "C" or "A" or "L"))
            throw new ArgumentException("Invalid reaction posture.", nameof(input));

        if (input.Guarded) return kind switch { "S" => 150, "C" => 152, _ => 154 };
        if (kind == "L" && input.Grounded) return 5080;
        if (input.Trip) return 5070;
        if (input.ForceStand && kind == "C") kind = "S";
        else if (input.ForceCrouch && kind == "S") kind = "C";
        return kind switch {
            "S" => 5000,
            "C" => input.Lethal ? 5000 : 5010,
            _ => 5020
        };
    }
}
