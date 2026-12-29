namespace NewKOF.BattleCore.Combat;

/// <summary>精确伤害倍率，保留离线源数据中的十进制分数。</summary>
public readonly record struct DamageRatio
{
    public DamageRatio(int numerator, int denominator)
    {
        if (numerator is < 0 or > 1_000_000)
            throw new ArgumentOutOfRangeException(nameof(numerator), "伤害倍率分子必须在 0..1000000 内。");
        if (denominator is < 1 or > 1_000_000)
            throw new ArgumentOutOfRangeException(nameof(denominator), "伤害倍率分母必须在 1..1000000 内。");
        Numerator = numerator;
        Denominator = denominator;
    }

    public int Numerator { get; }
    public int Denominator { get; }

    public static DamageRatio One { get; } = new(1, 1);
}

/// <summary>可选的近战 HitDef 伤害参数，按招式和接触组配置。</summary>
public sealed class DynamicAttackDamage
{
    public DynamicAttackDamage(int normalBase, int counterBase, bool useContactDivisor, bool useVariance = true)
    {
        if (normalBase is < 0 or > 1_000_000)
            throw new ArgumentOutOfRangeException(nameof(normalBase), "基础伤害必须在 0..1000000 内。");
        if (counterBase is < 0 or > 1_000_000)
            throw new ArgumentOutOfRangeException(nameof(counterBase), "反击基础伤害必须在 0..1000000 内。");
        NormalBase = normalBase;
        CounterBase = counterBase;
        UseContactDivisor = useContactDivisor;
        UseVariance = useVariance;
    }

    public int NormalBase { get; }
    public int CounterBase { get; }
    public bool UseContactDivisor { get; }
    public bool UseVariance { get; }
}

/// <summary>普通技脚本伤害的角色级参数与运算顺序。</summary>
public sealed class DynamicDamageRules
{
    public DynamicDamageRules(DamageRatio baseScale, DamageRatio attackMultiplier, DamageRatio defenseMultiplier,
        DamageRatio hitstunDefenseMultiplier, int varianceMaximum, int counterGraceTicks, bool counterAirAttacks = false)
    {
        if (baseScale.Numerator == 0 || attackMultiplier.Denominator == 0 ||
            defenseMultiplier.Numerator == 0 || hitstunDefenseMultiplier.Numerator == 0)
            throw new ArgumentException("伤害换算与防御倍率必须为正，攻击倍率必须为有效分数。");
        if (varianceMaximum is < 0 or > DamageScriptState.MaxVariance)
            throw new ArgumentOutOfRangeException(nameof(varianceMaximum), "伤害波动越界。");
        if (counterGraceTicks is < 0 or > DamageScriptState.MaxCounterGraceTicks)
            throw new ArgumentOutOfRangeException(nameof(counterGraceTicks), "反击延续越界。");
        BaseScale = baseScale;
        AttackMultiplier = attackMultiplier;
        DefenseMultiplier = defenseMultiplier;
        HitstunDefenseMultiplier = hitstunDefenseMultiplier;
        VarianceMaximum = varianceMaximum;
        CounterGraceTicks = counterGraceTicks;
        CounterAirAttacks = counterAirAttacks;
    }

    public DamageRatio BaseScale { get; }
    public DamageRatio AttackMultiplier { get; }
    public DamageRatio DefenseMultiplier { get; }
    public DamageRatio HitstunDefenseMultiplier { get; }
    public int VarianceMaximum { get; }
    public int CounterGraceTicks { get; }
    public bool CounterAirAttacks { get; }

    internal int Compute(DynamicAttackDamage attack, DamageScriptState script,
        DynamicDamageRules? defenderRules, bool defenderInHitReaction, DamageRatio? sourceHitDefense = null)
    {
        return ApplyPayload(EvaluatePayload(attack, script), defenderRules, defenderInHitReaction, sourceHitDefense);
    }

    // Only the pinned hidden definition uses Ceil. Its attack multiplier is one.
    internal bool CeilHitDef { get; init; }

    internal long EvaluatePayload(DynamicAttackDamage attack, DamageScriptState script)
    {
        int basis = script.CounterAge > 0 ? attack.CounterBase : attack.NormalBase;
        int divisor = attack.UseContactDivisor ? script.ContactDivisor : 1;
        int quotient = (basis - (attack.UseVariance ? script.Variance : 0)) / divisor;
        Int128 raw = (Int128)quotient * BaseScale.Numerator;
        return CeilHitDef ? (long)((Int128.Max(0, raw) + BaseScale.Denominator - 1) / BaseScale.Denominator)
            : (long)(raw / BaseScale.Denominator);
    }

    internal int ApplyPayload(long raw, DynamicDamageRules? defenderRules, bool defenderInHitReaction, DamageRatio? sourceHitDefense = null) =>
        raw == 0 || AttackMultiplier.Numerator == 0 ? 0
            : RoundAppliedDamage(raw, AttackMultiplier, defenderRules, defenderInHitReaction, sourceHitDefense);

    /// <summary>
    /// Throw damage keeps the original controller order: one floor after multiplying
    /// (base - variance) by the base scale and the attack multiplier, then the defender
    /// multiplier is applied once with nearest rounding.
    /// </summary>
    internal long EvaluateThrowPayload(DynamicAttackDamage attack, DamageScriptState script)
    {
        int basis = script.CounterAge > 0 ? attack.CounterBase : attack.NormalBase;
        int divisor = attack.UseContactDivisor ? script.ContactDivisor : 1;
        int quotient = (basis - (attack.UseVariance ? script.Variance : 0)) / divisor;
        if (quotient <= 0)
            return 0;
        return (long)((Int128)quotient * BaseScale.Numerator * AttackMultiplier.Numerator /
            ((Int128)BaseScale.Denominator * AttackMultiplier.Denominator));
    }

    internal int ApplyThrowPayload(long raw, DynamicDamageRules? defenderRules) =>
        raw == 0 ? 0 : RoundAppliedDamage(raw, DamageRatio.One, defenderRules, defenderInHitReaction: true);

    internal static int SampleEntity(DynamicAttackDamage attack, DamageScriptState owner)
    {
        int basis = owner.CounterAge > 0 ? attack.CounterBase : attack.NormalBase;
        return basis - (attack.UseVariance ? owner.Variance : 0);
    }

    internal int ComputeEntity(DynamicAttackDamage attack, DamageScriptState owner,
        DynamicDamageRules? defenderRules, bool defenderInHitReaction, DamageRatio? sourceHitDefense = null) =>
        ApplyEntitySample(SampleEntity(attack, owner), defenderRules, defenderInHitReaction, sourceHitDefense);

    internal int ApplyEntitySample(int sample, DynamicDamageRules? defenderRules, bool defenderInHitReaction,
        DamageRatio? sourceHitDefense)
    {
        Int128 raw = (Int128)sample * BaseScale.Numerator * AttackMultiplier.Numerator
            / ((Int128)BaseScale.Denominator * AttackMultiplier.Denominator);
        if (raw <= 0)
            return 0;

        return RoundAppliedDamage(raw, DamageRatio.One, defenderRules, defenderInHitReaction, sourceHitDefense);
    }

    internal static int ApplyEntityChip(int raw, DynamicDamageRules? defenderRules, bool defenderInHitReaction, DamageRatio? sourceHitDefense = null) =>
        raw == 0 ? 0 : RoundAppliedDamage(raw, DamageRatio.One, defenderRules, defenderInHitReaction, sourceHitDefense);

    // Raw static and source-evaluated HitDef damage has not passed through the dynamic rounding path.
    internal static int ApplyFixedHitDefDefense(int raw, DamageRatio? sourceHitDefense) =>
        raw == 0 || sourceHitDefense is null ? raw :
            RoundAppliedDamage(raw, DamageRatio.One, null, false, sourceHitDefense);

    private static int RoundAppliedDamage(Int128 raw, DamageRatio attack,
        DynamicDamageRules? defenderRules, bool defenderInHitReaction, DamageRatio? sourceHitDefense = null)
    {
        DamageRatio defense = defenderRules?.DefenseMultiplier ?? DamageRatio.One;
        DamageRatio reaction = defenderInHitReaction
            ? defenderRules?.HitstunDefenseMultiplier ?? DamageRatio.One : DamageRatio.One;
        Int128 numerator = raw * attack.Numerator * defense.Numerator * reaction.Numerator;
        Int128 denominator = (Int128)attack.Denominator * defense.Denominator * reaction.Denominator;
        if(sourceHitDefense is {} factor)
        {
            // Opt-in receiver definition excludes overlapping legacy defense multipliers.
            // Combine the factor before the sole final nearest rounding.
            numerator *= factor.Numerator;
            denominator *= factor.Denominator;
        }
        return (int)Int128.Clamp((2 * numerator + denominator) / (2 * denominator), 1, int.MaxValue);
    }
}

/// <summary>每席普通技伤害脚本的权威快照，默认值用于旧角色和惰性初始化。</summary>
public readonly record struct DamageScriptState(uint RandomState, int Variance = 0, int CounterAge = 0,
    int Pause = 0, int ContactDivisor = 1, bool ContactPending = false)
{
    public const uint DefaultSeed = 1337;
    private const uint Modulus = 2147483647;
    internal const int MaxVariance = 1024;
    internal const int MaxCounterGraceTicks = 120;

    public static DamageScriptState FromSeed(uint seed, int seat)
    {
        if (seat is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(seat));
        uint first = seed == 0 ? 1 : 1 + (seed - 1) % (Modulus - 1);
        return new DamageScriptState(1 + (first - 1 + (seat == 0 ? 0u : 104729u)) % (Modulus - 1));
    }

    internal bool IsValid(bool inMove) => RandomState == 0 ? this == default
        : RandomState < Modulus && Variance is >= 0 and <= MaxVariance && CounterAge is >= 0 and <= MaxCounterGraceTicks + 1 &&
            Pause is >= 0 and <= AttackDefinition.MaxHitstopFrames && ContactDivisor is >= 1 and <= 32 &&
            (inMove || Pause == 0 && ContactDivisor == 1 && !ContactPending);

    internal DamageScriptState Advance(DynamicDamageRules rules, bool targetAttacking, bool targetInHitReaction,
        bool sameMove, bool paused)
    {
        if (paused)
            return this;
        if (Pause > 0)
            return this with { Pause = Pause - 1 };

        uint random = (uint)((ulong)RandomState * 16807 % Modulus);
        int age = targetAttacking ? 1 : CounterAge > 0 && CounterAge <= rules.CounterGraceTicks ? CounterAge + 1 : 0;
        int divisor = sameMove ? ContactDivisor : 1;
        if (sameMove && ContactPending && age == 0 && targetInHitReaction)
            divisor++;
        return new DamageScriptState(random, (int)(random / (Modulus / (uint)(rules.VarianceMaximum + 1) + 1)),
            age, ContactDivisor: divisor);
    }
}
