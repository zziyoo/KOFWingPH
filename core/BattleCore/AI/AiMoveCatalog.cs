using System.Runtime.CompilerServices;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.AI;

/// <summary>
/// Derived, immutable AI view of one fighter definition. It never adds a combat rule:
/// plans come from <see cref="AiCommandPlanner"/> and eligibility mirrors the public
/// start conditions in the formal loader/state machine so input-only policies can avoid
/// commands that would be buffered and wasted.
/// </summary>
internal sealed class AiMoveCatalog
{
    private static readonly ConditionalWeakTable<FighterDefinition, AiMoveCatalog> Cache = new();

    internal sealed class MoveInfo
    {
        public required MoveDefinition Move { get; init; }
        public required CommandDefinition Command { get; init; }
        public required AiCommandStep[] BasePlan { get; init; }
        public required AiCommandStep[] PlanStanding { get; init; }
        public required AiCommandStep[] PlanCrouching { get; init; }
        public required AiCommandStep[] PlanAir { get; init; }
        public required int PressIndex { get; init; }
        public required bool Supported { get; init; }
        public required bool UsesUp { get; init; }
        public required int FirstHitTick { get; init; }
        public required int TotalFrames { get; init; }
        public required int EstimatedDamage { get; init; }
        public required int MaxHitstun { get; init; }
        public required int MaxBlockstun { get; init; }
        public required int MaxKnockdown { get; init; }
        public required bool Launches { get; init; }
        public required bool HasInvulnerability { get; init; }
        public required bool IsMovementOnly { get; init; }
        public required bool IsMaxActivation { get; init; }
        public required bool IsSuper { get; init; }
        public required bool IsGuardCancel { get; init; }
        public required FixedPoint MaxStrikeReach { get; init; }
        public required FixedPoint ProjectileReach { get; init; }
        public required FixedPoint ThrowRange { get; init; }
        public required double Weight { get; init; }
        public required int HintRisk { get; init; }
        public required bool AllowActive { get; init; }
        public required double? MinDistance { get; init; }
        public required double? MaxDistance { get; init; }
        public required int ComboPriority { get; init; }
        public required AiMoveContext Contexts { get; init; }
        public bool HasStrike => Move.Attacks.Count > 0;
        public bool HasProjectile => Move.Projectiles.Count > 0;
        public bool HasThrow => Move.Throws.Count > 0;
    }

    private readonly Dictionary<string, MoveInfo> _byId;
    private readonly List<MoveInfo> _all;
    private readonly List<MoveInfo> _airMoves;
    private readonly List<MoveInfo> _evasiveMoves;

    public IReadOnlyList<MoveInfo> All => _all;
    public IReadOnlyList<MoveInfo> AirMoves => _airMoves;
    public IReadOnlyList<MoveInfo> EvasiveMoves => _evasiveMoves;
    public int MaxModePowerCost { get; }
    public int CheapestMaxModeSuperCost { get; }
    public bool HasMaxModeMoves { get; }
    public int MaxStrikeReachUnits { get; }
    public int MaxThrowRangeUnits { get; }
    public bool HasProjectile { get; }

    public static AiMoveCatalog For(FighterDefinition definition) =>
        Cache.GetValue(definition, static d => new AiMoveCatalog(d));

    private AiMoveCatalog(FighterDefinition definition)
    {
        var commands = new Dictionary<string, CommandDefinition>(StringComparer.Ordinal);
        foreach (CommandDefinition command in definition.Commands)
            commands.TryAdd(command.CommandId, command);

        var list = new List<MoveInfo>(definition.Moves.Count);
        var byId = new Dictionary<string, MoveInfo>(StringComparer.Ordinal);
        int maxModeCost = 0;
        int cheapestMaxSuper = int.MaxValue;
        bool hasMaxMoves = false;
        int maxStrike = 0;
        int maxThrow = 0;
        bool hasProjectile = false;

        foreach (MoveDefinition move in definition.Moves)
        {
            CommandDefinition command = commands[move.CommandId];
            IReadOnlyList<AiCommandStep> basePlan = AiCommandPlanner.Plan(command);
            AiCommandStep[] baseArray = basePlan.ToArray();
            int pressIndex = -1;
            for (int i = 0; i < baseArray.Length; i++)
                if ((baseArray[i].Buttons & DirectionResolver.AttackButtons) != 0)
                    pressIndex = i;
            bool usesUp = command.DirectionSequence.Any(d =>
                d is CommandDirection.Up or CommandDirection.UpForward or CommandDirection.UpBack);
            bool supported = baseArray.Length > 0 && pressIndex >= 0 && !usesUp;

            CommandDirection finalDirection = pressIndex >= 0 ? baseArray[pressIndex].Direction : CommandDirection.Neutral;
            bool finalDown = finalDirection is CommandDirection.Down or CommandDirection.DownForward or CommandDirection.DownBack;
            bool allowsStanding = (move.AllowedFrom & MoveAllowedStates.Standing) != 0;
            bool allowsCrouching = (move.AllowedFrom & MoveAllowedStates.Crouching) != 0;

            AiCommandStep[] standingPlan = Array.Empty<AiCommandStep>();
            AiCommandStep[] crouchingPlan = Array.Empty<AiCommandStep>();
            AiCommandStep[] airPlan = supported && (move.AllowedFrom & MoveAllowedStates.Airborne) != 0
                ? Trim(baseArray, pressIndex) : Array.Empty<AiCommandStep>();
            if (supported && allowsStanding)
            {
                if (!finalDown)
                    standingPlan = Trim(baseArray, pressIndex);
                else if (!allowsCrouching)
                    standingPlan = Array.Empty<AiCommandStep>(); // down-held input can only idle crouching
            }
            if (supported && allowsCrouching)
            {
                if (finalDown)
                    crouchingPlan = Trim(baseArray, pressIndex);
                else if (command.DirectionSequence.Count == 0)
                {
                    AiCommandStep[] custom = Trim(baseArray, pressIndex);
                    custom[^1] = new AiCommandStep(CommandDirection.Down, baseArray[pressIndex].Buttons);
                    crouchingPlan = custom;
                }
            }

            int invuln = move.InvulnerableFrames > 0 || move.InvulnerabilityWindows.Count > 0 ? 1 : 0;
            bool hasAttack = move.Attacks.Count > 0;
            bool projectileFlag = move.Projectiles.Count > 0;
            bool hasThrow = move.Throws.Count > 0;
            bool isMaxActivation = move.MaxMode is not null;
            bool isGuardCancel = move.GuardCancel is not null;
            bool isFollowUp = move.IsFollowUp;
            bool isSuper = move.PowerCost > 0 || move.PowerCostInMaxMode is not null ||
                move.RequiresMaxMode || move.SuperPause is not null;
            bool movementOnly = !isMaxActivation && !hasAttack && !projectileFlag && !hasThrow &&
                (move.PositionSteps.Count > 0 || move.AirMotion is not null || invuln != 0);
            if (move.MaxMode is { } maxMode)
            {
                if (maxMode.PowerCost > 0) maxModeCost = maxModeCost == 0 ? maxMode.PowerCost : Math.Min(maxModeCost, maxMode.PowerCost);
                if (maxMode.DurationFrames > 0) hasMaxMoves = true;
            }
            if (move.RequiresMaxMode && move.PowerCost > 0)
            {
                hasMaxMoves = true;
                cheapestMaxSuper = Math.Min(cheapestMaxSuper, move.PowerCost);
            }
            if (move.PowerCostInMaxMode is not null)
            {
                hasMaxMoves = true;
                cheapestMaxSuper = Math.Min(cheapestMaxSuper, move.PowerCostInMaxMode.Value);
            }

            int firstHit = int.MaxValue;
            int maxHit = 0;
            int totalHit = 0;
            void AddDamage(int value)
            {
                if (value <= 0) return;
                totalHit += value;
                if (value > maxHit) maxHit = value;
            }
            int hitstun = 0;
            int blockstun = 0;
            int knockdown = 0;
            bool launches = false;
            FixedPoint maxStrikeReach = FixedPoint.Zero;
            FixedPoint projectileReach = FixedPoint.Zero;
            FixedPoint throwRange = FixedPoint.Zero;
            foreach (AttackDefinition attack in move.Attacks)
            {
                firstHit = Math.Min(firstHit, move.StartupFrames + attack.FirstActiveFrame);
                AddDamage(EstimateAttackDamage(attack, definition.DamageRules));
                hitstun = Math.Max(hitstun, attack.HitstunFrames);
                blockstun = Math.Max(blockstun, attack.BlockstunFrames);
                knockdown = Math.Max(knockdown, attack.KnockdownFrames);
                launches |= attack.Launches;
                FixedPoint reach = attack.OffsetForward + attack.HalfWidth + FighterBoxes.HurtboxHalfWidth;
                if (reach > maxStrikeReach) maxStrikeReach = reach;
            }
            foreach (ProjectileDefinition projectile in move.Projectiles)
            {
                projectileFlag = true;
                FixedPoint reach;
                int spawn = move.StartupFrames + projectile.SpawnAtActiveFrame;
                if (projectile.Timeline is { } timeline && timeline.HitSpans.Count > 0)
                {
                    int spanStart = int.MaxValue;
                    FixedPoint localReach = FixedPoint.Zero;
                    foreach (ProjectileHitSpan span in timeline.HitSpans)
                    {
                        spanStart = Math.Min(spanStart, span.FirstFrame);
                        FixedPoint right = span.LocalHitbox.MaxX;
                        if (right > localReach) localReach = right;
                        AddDamage(EstimateAttackDamage(span.Hit, definition.DamageRules, span.DynamicDamage));
                        hitstun = Math.Max(hitstun, span.Hit.HitstunFrames);
                        blockstun = Math.Max(blockstun, span.Hit.BlockstunFrames);
                        knockdown = Math.Max(knockdown, span.Hit.KnockdownFrames);
                        launches |= span.Hit.Launches;
                    }
                    firstHit = Math.Min(firstHit, spawn + (spanStart == int.MaxValue ? 0 : spanStart));
                    reach = localReach + FighterBoxes.HurtboxHalfWidth;
                }
                else
                {
                    firstHit = Math.Min(firstHit, spawn);
                    int lifetime = Math.Max(1, projectile.LifetimeFrames);
                    FixedPoint travel = projectile.SpeedX > FixedPoint.Zero
                        ? projectile.SpeedX * lifetime
                        : FixedPoint.Zero;
                    reach = travel + FighterBoxes.HurtboxHalfWidth + FixedPoint.FromInt(40);
                    AddDamage(EstimateAttackDamage(projectile.Hit, definition.DamageRules));
                    hitstun = Math.Max(hitstun, projectile.Hit.HitstunFrames);
                    blockstun = Math.Max(blockstun, projectile.Hit.BlockstunFrames);
                    knockdown = Math.Max(knockdown, projectile.Hit.KnockdownFrames);
                    launches |= projectile.Hit.Launches;
                }
                if (reach > projectileReach) projectileReach = reach;
            }
            foreach (ThrowDefinition thr in move.Throws)
            {
                firstHit = Math.Min(firstHit, move.StartupFrames + thr.FirstActiveFrame);
                if (thr.Range > throwRange) throwRange = thr.Range;
                int throwDamage = thr.Damage;
                if (throwDamage == 0 && thr.Timeline is { } timeline)
                {
                    foreach (ThrowDamageEvent evt in timeline.DamageEvents)
                        throwDamage += EstimateDynamicDamage(evt.Damage, definition.DamageRules);
                }
                AddDamage(throwDamage > 0 ? throwDamage : 40);
                knockdown = Math.Max(knockdown, thr.KnockdownFrames);
            }
            if (isMaxActivation)
                firstHit = Math.Min(firstHit, move.MaxMode?.EffectivePowerCostFrame ?? 0);
            if (firstHit == int.MaxValue) firstHit = move.StartupFrames;
            if (supported && !isFollowUp && !isGuardCancel && !move.CancelOnly)
            {
                int reachUnits = (int)maxStrikeReach.ToDouble();
                if (reachUnits > maxStrike) maxStrike = reachUnits;
                if (throwRange > FixedPoint.Zero) maxThrow = Math.Max(maxThrow, (int)throwRange.ToDouble());
                hasProjectile |= projectileFlag;
            }

            MoveAiHints? hints = definition.AiHints?.Moves.GetValueOrDefault(move.MoveId);
            var info = new MoveInfo
            {
                Move = move,
                Command = command,
                BasePlan = baseArray,
                PlanStanding = standingPlan,
                PlanCrouching = crouchingPlan,
                PlanAir = airPlan,
                PressIndex = pressIndex,
                Supported = supported,
                UsesUp = usesUp,
                FirstHitTick = firstHit,
                TotalFrames = move.TotalFrames,
                EstimatedDamage = Math.Min(400, maxHit + (totalHit - maxHit) / 4),
                MaxHitstun = hitstun,
                MaxBlockstun = blockstun,
                MaxKnockdown = knockdown,
                Launches = launches,
                HasInvulnerability = invuln != 0,
                IsMovementOnly = movementOnly,
                IsMaxActivation = isMaxActivation,
                IsSuper = isSuper,
                IsGuardCancel = isGuardCancel,
                MaxStrikeReach = maxStrikeReach,
                ProjectileReach = projectileReach,
                ThrowRange = throwRange,
                Weight = hints?.Weight ?? 1.0,
                HintRisk = hints?.Risk ?? 0,
                AllowActive = hints?.AllowActive ?? true,
                MinDistance = hints?.MinDistance,
                MaxDistance = hints?.MaxDistance,
                ComboPriority = hints?.ComboPriority ?? 0,
                Contexts = hints?.Contexts ?? AiMoveContext.None,
            };
            list.Add(info);
            byId.TryAdd(move.MoveId, info);
        }

        _all = list;
        _byId = byId;
        _airMoves = list.Where(m => m.Supported && m.PlanAir.Length > 0 && (m.HasStrike || m.HasProjectile) &&
            !m.IsGuardCancel && !m.Move.IsFollowUp && !m.Move.CancelOnly).ToArray().ToList();
        _evasiveMoves = list.Where(m => m.Supported && m.IsMovementOnly && m.HasInvulnerability &&
            !m.IsGuardCancel && !m.Move.IsFollowUp && !m.Move.CancelOnly && PickPlanStatic(m) is not null).ToArray().ToList();
        MaxModePowerCost = maxModeCost;
        CheapestMaxModeSuperCost = cheapestMaxSuper == int.MaxValue ? 0 : cheapestMaxSuper;
        HasMaxModeMoves = hasMaxMoves;
        MaxStrikeReachUnits = maxStrike;
        MaxThrowRangeUnits = maxThrow;
        HasProjectile = hasProjectile;
    }

    public MoveInfo? Find(string moveId) => _byId.GetValueOrDefault(moveId);

    public AiCommandStep[]? PlanFor(MoveInfo info, bool crouching)
    {
        AiCommandStep[] plan = crouching ? info.PlanCrouching : info.PlanStanding;
        return plan.Length == 0 ? null : plan;
    }

    private static AiCommandStep[]? PickPlanStatic(MoveInfo info) =>
        info.PlanStanding.Length > 0 ? info.PlanStanding :
        info.PlanCrouching.Length > 0 ? info.PlanCrouching : null;

    private static AiCommandStep[] Trim(AiCommandStep[] steps, int pressIndex)
    {
        var result = new AiCommandStep[pressIndex + 1];
        Array.Copy(steps, result, result.Length);
        return result;
    }

    internal static int EstimateAttackDamage(AttackDefinition attack, DynamicDamageRules? rules,
        DynamicAttackDamage? overrideDynamic = null)
    {
        if (attack.Damage > 0) return attack.Damage;
        DynamicAttackDamage? dynamic = overrideDynamic ?? attack.DynamicDamage;
        return dynamic is null ? 0 : EstimateDynamicDamage(dynamic, rules);
    }

    private static int EstimateDynamicDamage(DynamicAttackDamage dynamic, DynamicDamageRules? rules)
    {
        double value = dynamic.NormalBase;
        if (rules is not null)
        {
            value *= rules.BaseScale.Numerator / (double)rules.BaseScale.Denominator;
            value *= rules.AttackMultiplier.Numerator / (double)rules.AttackMultiplier.Denominator;
        }
        return rules?.HitDefRounding == HitDefDamageRounding.Ceil
            ? Math.Max(0, (int)Math.Ceiling(value))
            : Math.Max(1, (int)Math.Round(value));
    }
}
