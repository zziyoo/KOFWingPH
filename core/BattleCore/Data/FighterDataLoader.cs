using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Data;

/// <summary>一份待加载的角色 JSON（来源名用于错误信息，不参与战斗确定性）。</summary>
public readonly record struct FighterDataDocument(string SourceName, string Json);

/// <summary>单份文档的加载结果（含 UI 显示名与权威配置）。</summary>
public readonly record struct FighterDataResult(
    string FighterId, string DisplayName, FighterDefinition Definition)
{
    internal int SchemaVersion { get; init; }
}

/// <summary>
/// <b>角色 JSON → 权威 FighterDefinition 加载器</b>（阶段 09D，D113/D114）。
///
/// <para><b>职责分离</b>：JSON 只存数据；本类负责反序列化、字段校验与转换；
/// 最终的 <c>FighterDefinition</c> 仍由既有构造器承担全部战斗不变式
/// （指令/招式唯一性、取消目标存在、生效帧范围、D95 摩擦、击飞倒地自洽、Hitstop 上限等）。
/// <c>BattleSimulation</c> 完全不知道 JSON 存在；加载只在开赛前做一次。</para>
///
/// <para><b>Schema v1 约定</b>：</para>
/// <list type="bullet">
/// <item>必填字段：schemaVersion / fighterId / displayName / movement / commands / moves，
///       以及各层所有字段；<b>缺失或显式 null 立即失败</b>，不用默认值掩盖。</item>
/// <item>唯一例外：<c>lastActiveFrame</c> 允许 null，表示哨兵「直到 Active 末帧」(int.MaxValue)。</item>
/// <item>定点数 = <c>{"numerator": long, "denominator": long}</c>；分母必须为正，
///       负号只能写在分子；由 <see cref="FixedPoint.FromFraction"/> 做 Q16.16 范围校验；
///       不使用 double、不读 NaN/Infinity、不受文化区域影响。</item>
/// <item>枚举用精确名称（区分大小写）：方向 / 攻击键 / 高度 / 允许状态 / 取消阶段 / 投技目标状态；
///       Flags 用逗号分隔组合。未知枚举值立即失败。</item>
/// <item>数组顺序即配置顺序（与 C# 定义一致）；<b>未知字段一律拒绝</b>
///       （<see cref="JsonUnmappedMemberHandling.Disallow"/>）。</item>
/// <item>版本兼容：v1 保持旧版爆气默认无停顿，v2 默认使用标准停顿。
///       两个版本均可显式覆盖 activationEffectFrames；不按文件路径或角色名猜测。</item>
/// </list>
/// </summary>
public static partial class FighterDataLoader
{
    /// <summary>当前支持的 JSON 格式版本。</summary>
    public const int SupportedSchemaVersion = 3;
    private const int LegacySchemaVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
    };

    /// <summary>Non-throwing form for editors: validate a document and return its diagnostic.</summary>
    public static bool TryLoadDocument(string json, string sourceName,
        out FighterDataResult result, out FighterDataException? error)
    {
        try
        {
            result = LoadDocument(json, sourceName);
            error = null;
            return true;
        }
        catch (FighterDataException ex)
        {
            result = default;
            error = ex;
            return false;
        }
    }

    /// <summary>从字符串加载单个角色配置。</summary>
    /// <exception cref="FighterDataException">格式/字段/构造期校验失败。</exception>
    public static FighterDefinition Load(string json, string sourceName = "fighters/<inline>.json") =>
        LoadDocument(json, sourceName).Definition;

    /// <summary>从流加载单个角色配置（Godot 层可传 FileAccess 的字节流）。</summary>
    public static FighterDefinition Load(Stream stream, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new StreamReader(stream);
        return Load(reader.ReadToEnd(), sourceName);
    }

    /// <summary>加载单份文档，同时返回显示名（供角色目录使用）。</summary>
    public static FighterDataResult LoadDocument(string json, string sourceName) =>
        LoadDocumentCore(json, sourceName, null);

    /// <summary>Experimental pinned single-root fixture only. No catalog registration.</summary>
    public static FighterDataResult LoadExperimentalLiteralRoot(string json, string sourceName)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var program = new SourceLiteralProgram(root);
            return LoadDocumentCore(root.GetProperty("fighter").GetRawText(), sourceName, program);
        }
        catch (Exception e) when (e is ArgumentException or JsonException)
        {
            throw new FighterDataException(sourceName, "literalRoot", e.Message, e);
        }
    }

    private static FighterDataResult LoadDocumentCore(string json, string sourceName, SourceLiteralProgram? program,
        StrikeSequenceProfile? sequence = null, LaunchReactionProfile? landing = null, bool reflectionProbe = false)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw Fail(sourceName, "<json>", "内容为空或 null。");

        FighterDocumentDto dto;
        try
        {
            dto = JsonSerializer.Deserialize<FighterDocumentDto>(json, Options)
                ?? throw Fail(sourceName, "<json>", "JSON 根节点为 null。");
        }
        catch (FighterDataException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            throw new FighterDataException(sourceName, "<json>",
                $"JSON 格式错误（含未知字段、类型不符或多余逗号）：{ex.Message}", ex);
        }

        if (!reflectionProbe && sequence == null && dto.Moves?.Any(m => m?.Cancels?.Any(c => c?.RequiresWhiff == true) == true) == true)
            throw Fail(sourceName, "requiresWhiff", "Only measured hidden cancel windows are supported.");
        int schema = RequiredInt(dto.SchemaVersion, sourceName, "schemaVersion");
        if (schema is < LegacySchemaVersion or > SupportedSchemaVersion)
            throw Fail(sourceName, "schemaVersion",
                $"不支持的格式版本 {schema}（当前支持 v{LegacySchemaVersion} 至 v{SupportedSchemaVersion}）。");

        string fighterId = RequiredString(dto.FighterId, sourceName, "fighterId");
        string displayName = RequiredString(dto.DisplayName, sourceName, "displayName");
        if (schema == LegacySchemaVersion && dto.Ai is not null)
            throw Fail(sourceName, "ai", "AI hints require schemaVersion 2.");

        if (dto.Movement is null)
            throw Fail(sourceName, "movement", "必填对象缺失或为 null。");
        MovementDefinition movement = BuildMovement(dto.Movement, sourceName);

        CommandDefinition[] commands = BuildArray(
            dto.Commands, sourceName, "commands", BuildCommand);
        MoveDefinition[] moves = BuildArray(
            dto.Moves, sourceName, "moves",
            (move, source, path) => BuildMove(move, source, path, schema));
        GroundHurtboxes? groundHurtboxes = dto.GroundHurtboxes is { } boxes
            ? Guard(() => new GroundHurtboxes(
                BuildArray(boxes.Standing, sourceName, "groundHurtboxes.standing", BuildHurtbox),
                BuildArray(boxes.Crouching, sourceName, "groundHurtboxes.crouching", BuildHurtbox),
                boxes.StandingOnCrouchEntry,
                boxes.Hitstun is null ? null : BuildArray(boxes.Hitstun, sourceName, "groundHurtboxes.hitstun", BuildHurtbox),
                boxes.HitstunRecoveryFrames,
                boxes.CrouchRise is null ? null : BuildArray(boxes.CrouchRise, sourceName, "groundHurtboxes.crouchRise", BuildMoveHurtboxSpan),
                boxes.LightHitstun is null ? null : BuildArray(boxes.LightHitstun, sourceName, "groundHurtboxes.lightHitstun", BuildMoveHurtboxSpan),
                boxes.HeavyHitstun is null ? null : BuildArray(boxes.HeavyHitstun, sourceName, "groundHurtboxes.heavyHitstun", BuildMoveHurtboxSpan),
                boxes.CrouchingHeavyHitstun is null ? null : BuildArray(boxes.CrouchingHeavyHitstun, sourceName,
                    "groundHurtboxes.crouchingHeavyHitstun", BuildMoveHurtboxSpan),
                boxes.CrouchingLightHitstun is null ? null : BuildArray(boxes.CrouchingLightHitstun, sourceName,
                    "groundHurtboxes.crouchingLightHitstun", BuildMoveHurtboxSpan),
                boxes.LowHeavyHitstun is null ? null : BuildArray(boxes.LowHeavyHitstun, sourceName,
                    "groundHurtboxes.lowHeavyHitstun", BuildMoveHurtboxSpan),
                GuardBoxes(boxes.StandingGuard, "standingGuard"), GuardBoxes(boxes.CrouchingGuard, "crouchingGuard"),
                GuardBoxes(boxes.StandingGuardReady, "standingGuardReady"), GuardBoxes(boxes.CrouchingGuardReady, "crouchingGuardReady"),
                boxes.TripFall is null ? null : BuildArray(boxes.TripFall, sourceName, "groundHurtboxes.tripFall", BuildMoveHurtboxSpan),
                GuardBoxes(boxes.LaunchAir, "launchAir"),
                boxes.StandingLightHitstun is null ? null : BuildArray(boxes.StandingLightHitstun, sourceName,
                    "groundHurtboxes.standingLightHitstun", BuildMoveHurtboxSpan)),
                sourceName, "groundHurtboxes")
            : null;

        IReadOnlyList<FixedRect>? GuardBoxes(List<HurtboxDto>? list, string key) =>
            list is null ? null : BuildArray(list, sourceName, $"groundHurtboxes.{key}", BuildHurtbox);

        GroundBodyWidths? groundBodyWidths = dto.GroundBodyWidths is { } widths
            ? BuildBodyWidths(widths, sourceName, "groundBodyWidths") : null;
        GroundBodyWidths? airBodyWidths = dto.AirBodyWidths is { } airWidths
            ? BuildBodyWidths(airWidths, sourceName, "airBodyWidths") : null;
        IReadOnlyList<FixedRect>? neutralAirHurtboxes = dto.NeutralAirHurtboxes is { } airBoxes
            ? BuildArray(airBoxes, sourceName, "neutralAirHurtboxes", BuildHurtbox) : null;
        IReadOnlyList<FixedRect>? directionalAirHurtboxes = dto.DirectionalAirHurtboxes is { } directionalBoxes
            ? BuildArray(directionalBoxes, sourceName, "directionalAirHurtboxes", BuildHurtbox) : null;
        DynamicDamageRules? damageRules = dto.DamageRules is { } rules
            ? BuildDamageRules(rules, sourceName, sequence != null || reflectionProbe) : null;
        OriginalPushDefinition? originalPush = dto.OriginalPush is { } push
            ? Guard(() => new OriginalPushDefinition(
                Fraction(push.Height, sourceName, "originalPush.height"),
                push.AirCrossoverClearance is { } clearance
                    ? Fraction(clearance, sourceName, "originalPush.airCrossoverClearance") : null,
                push.WallKnockbackTransfer, push.SweepAirCrossover),
                sourceName, "originalPush")
            : null;

        FighterDefinition definition = Guard(
            () => new FighterDefinition(fighterId, commands, moves, movement, groundHurtboxes, groundBodyWidths,
                airBodyWidths, neutralAirHurtboxes, damageRules, dto.UseCommandPriority, dto.AllowStrikeClash,
                dto.ForwardGuardDistance is { } guard ? Fraction(guard, sourceName, "forwardGuardDistance") : null,
                dto.RetainProjectileGuard, dto.PreserveGuardEntryMomentum, dto.ProjectileGuardRecoveryFrames,
                dto.ProtectGroundHitstunExit, dto.UseOrderedGroundHitstunExit, dto.ProtectGroundBlockstunExit,
                dto.HoldGroundBlockstunExitPosition, dto.ResetPauseClockOnCrouchEntry,
                originalPush, dto.ContinueGroundGuardWhileHeld,
                useStandardActionBuffer: schema != LegacySchemaVersion,
                aiHints: BuildAiHints(dto.Ai, moves, sourceName), directionalAirHurtboxes: directionalAirHurtboxes,
                outgoingDamageMultiplier: ReadMultiplier(dto.OutgoingDamageMultiplier, sourceName, "outgoingDamageMultiplier"),
                incomingDamageMultiplier: ReadMultiplier(dto.IncomingDamageMultiplier, sourceName, "incomingDamageMultiplier"),
                sourceNeutral:dto.SourceNeutral is {} neutral
                    ? schema==LegacySchemaVersion?throw new ArgumentException("Root-neutral requires schema v2 or later."):SourceRootNeutralProgram.Parse(neutral):null,
                winnerClockCorpus:dto.WinnerClockSource is {} owned ? SourceWinnerClockCorpus.Parse(owned):null,
                hitDefOnHitDefenseMultiplier:dto.HitDefOnHitDefenseMultiplier is {} defense
                    ? DamageFraction(defense,sourceName,"hitDefOnHitDefenseMultiplier"):null) { LiteralRoot = program, Sequence = sequence, SequenceLanding = landing,
                    ReflectionProbe = reflectionProbe },
            sourceName, "<definition>");
        var reflectors = moves.Where(m => m.Projectiles.Any(p => p.ReflectionHelper != null)).ToArray();
        if (reflectors.Length != 0 && sequence is null && !reflectionProbe)
            throw Fail(sourceName, "reflectionHelper", "Reflection requires the verified hidden envelope.");
        if (sequence != null && (reflectors.Length != 1 || reflectors[0].MoveId != sequence.MoveId ||
            reflectors[0].Projectiles.Count != 1 || !reflectors[0].RequiresNoActiveProjectiles ||
            reflectors[0].Attacks.Count != 0 || reflectors[0].Throws.Count != 0 ||
            reflectors[0].TotalFrames != sequence.Action.Durations.Sum() || landing == null))
            throw Fail(sourceName, "sequence", "Missing verified sequence action.");
        return new FighterDataResult(fighterId, displayName, definition) { SchemaVersion = schema };
    }

    private static decimal ReadMultiplier(JsonElement element, string source, string path)
    {
        if (element.ValueKind == JsonValueKind.Undefined)
            return 1m;
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDecimal(out decimal value))
            throw Fail(source, path, "伤害倍率必须为有限的 JSON 数值。");

        // TryGetDecimal 可能舍去超长尾数。10.000000 最多占八位，另核对原始
        // 有效数字，避免刚好超界或超精度的配置被舍入为合法值（含指数写法）。
        string raw = element.GetRawText();
        int exponent = raw.AsSpan().IndexOfAny('e', 'E');
        string digits = (exponent < 0 ? raw : raw[..exponent]).Replace(".", "").Trim('0');
        if (digits.Length > 8 || !FighterDefinition.IsValidDamageMultiplier(value))
            throw Fail(source, path, FighterDefinition.MultiplierRangeError);
        return value;
    }

    private static FighterAiHints? BuildAiHints(FighterAiDto? dto, MoveDefinition[] moves, string source)
    {
        if (dto is null) return null;
        FixedPoint? preferred = dto.PreferredDistance is { } pd
            ? Fraction(pd, source, "ai.preferredDistance") : null;
        if (dto.Moves is null) return new FighterAiHints(preferred);
        var moveIds = new HashSet<string>(moves.Select(m => m.MoveId), StringComparer.Ordinal);
        var result = new Dictionary<string, MoveAiHints>(StringComparer.Ordinal);
        foreach (var pair in dto.Moves)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
                throw Fail(source, "ai.moves", "Move id cannot be empty.");
            if (!moveIds.Contains(pair.Key))
                throw Fail(source, $"ai.moves.{pair.Key}", $"Unknown moveId {pair.Key}.");
            MoveAiDto m = pair.Value ?? throw Fail(source, $"ai.moves.{pair.Key}", "AI hint cannot be null.");
            double weight = m.Weight is null ? 1.0 : Fraction(m.Weight, source, $"ai.moves.{pair.Key}.weight").ToDouble();
            if (weight is < 0 or > 4)
                throw Fail(source, $"ai.moves.{pair.Key}.weight", "weight must be within 0..4.");
            int risk = m.Risk ?? 0;
            if (risk is < 0 or > 100)
                throw Fail(source, $"ai.moves.{pair.Key}.risk", "risk must be within 0..100.");
            int comboPriority = m.ComboPriority ?? 0;
            if (comboPriority is < 0 or > 100)
                throw Fail(source, $"ai.moves.{pair.Key}.comboPriority", "comboPriority must be within 0..100.");
            double? minD = m.MinDistance is { } min ? Fraction(min, source, $"ai.moves.{pair.Key}.minDistance").ToDouble() : null;
            double? maxD = m.MaxDistance is { } max ? Fraction(max, source, $"ai.moves.{pair.Key}.maxDistance").ToDouble() : null;
            if (minD is < 0 || maxD is < 0)
                throw Fail(source, $"ai.moves.{pair.Key}", "distance hints cannot be negative.");
            if (minD is { } lo && maxD is { } hi && lo > hi)
                throw Fail(source, $"ai.moves.{pair.Key}.minDistance", "minDistance cannot exceed maxDistance.");
            AiMoveContext contexts = ParseAiContexts(m.Contexts, source, $"ai.moves.{pair.Key}.contexts");
            result[pair.Key] = new MoveAiHints(weight, risk, m.AllowActive ?? true, minD, maxD, comboPriority, contexts);
        }
        return new FighterAiHints(preferred, result);
    }

    private static AiMoveContext ParseAiContexts(string? text, string source, string path)
    {
        if (string.IsNullOrWhiteSpace(text)) return AiMoveContext.None;
        AiMoveContext result = AiMoveContext.None;
        foreach (string raw in text.Split(',', StringSplitOptions.TrimEntries))
        {
            if (raw.Length == 0) continue;
            if (!Enum.TryParse<AiMoveContext>(raw, ignoreCase: false, out AiMoveContext value) ||
                value == AiMoveContext.None || (value & (value - 1)) != 0)
                throw Fail(source, path, $"Unknown AI context {raw}.");
            result |= value;
        }
        return result;
    }

    private static int? MoveBufferFrames(int? value, string source, string path, int schema)
    {
        if (value is null) return null;
        if (schema == LegacySchemaVersion)
            throw Fail(source, path, "actionBufferFrames requires schemaVersion 2.");
        if (value is < 0 or > ActionBufferOptions.MaximumFrames)
            throw Fail(source, path, $"actionBufferFrames must be 0..{ActionBufferOptions.MaximumFrames}.");
        return value;
    }

    private static string? MoveDisplayName(string? value, string source, string path, int schema)
    {
        if (value is null) return null;
        if (schema == LegacySchemaVersion)
            throw Fail(source, path, "displayName requires schemaVersion 2.");
        string trimmed = value.Trim();
        if (trimmed.Length == 0 || trimmed.Length > 80)
            throw Fail(source, path, "displayName length must be 1..80.");
        return trimmed;
    }

    private static GroundBodyWidths BuildBodyWidths(GroundBodyWidthsDto dto, string source, string path) =>
        Guard(() => new GroundBodyWidths(Fraction(dto.Front, source, path + ".front"),
            Fraction(dto.Back, source, path + ".back")), source, path);

    private static DynamicDamageRules BuildDamageRules(DamageRulesDto dto, string source, bool ceil)
    {
        const string path = "damageRules";
        return Guard(() => new DynamicDamageRules(
            DamageFraction(dto.BaseScale, source, path + ".baseScale"),
            DamageFraction(dto.AttackMultiplier, source, path + ".attackMultiplier"),
            DamageFraction(dto.DefenseMultiplier, source, path + ".defenseMultiplier"),
            DamageFraction(dto.HitstunDefenseMultiplier, source, path + ".hitstunDefenseMultiplier"),
            RequiredInt(dto.VarianceMaximum, source, path + ".varianceMaximum"),
            RequiredInt(dto.CounterGraceTicks, source, path + ".counterGraceTicks"), dto.CounterAirAttacks) { CeilHitDef = ceil }, source, path);
    }

    private static DamageRatio DamageFraction(FractionDto? dto, string source, string path)
    {
        long numerator = RequiredLong(dto?.Numerator, source, path + ".numerator");
        long denominator = RequiredLong(dto?.Denominator, source, path + ".denominator");
        if (numerator is < 0 or > 1_000_000 || denominator is < 1 or > 1_000_000)
            throw Fail(source, path, "伤害倍率要求分子 0..1000000、分母 1..1000000。");
        return new DamageRatio((int)numerator, (int)denominator);
    }

    /// <summary>
    /// 从多份文档构建 <see cref="FighterCatalog"/>（角色目录 → 选人 → FightRoster 的入口）。
    /// 重复 ID 由 <c>FighterCatalog</c> 构造期拒绝。
    /// </summary>
    public static FighterCatalog LoadCatalog(IEnumerable<FighterDataDocument> documents)
    {
        ArgumentNullException.ThrowIfNull(documents);
        var entries = new List<FighterCatalogEntry>();
        int index = 0;
        foreach (FighterDataDocument document in documents)
        {
            string source = string.IsNullOrWhiteSpace(document.SourceName)
                ? $"fighters/[{index}].json"
                : document.SourceName;
            FighterDataResult result = LoadDocument(document.Json, source);
            entries.Add(new FighterCatalogEntry(
                result.FighterId, result.DisplayName, source, result.Definition));
            index++;
        }
        return new FighterCatalog(entries);
    }

    // ── 顶层构造 ────────────────────────────────────────────────────

    // Explicit object sidecars use the same strict DTOs and physical units as fighter attacks.
    internal static FixedRect SourceHurtbox(JsonElement e,string s,string path) =>
        BuildHurtbox(e.Deserialize<HurtboxDto>(Options) ?? throw Fail(s,path,"Missing hurtbox."),s,path);
    internal static FixedPoint SourceFraction(JsonElement e,string s,string path) =>
        Fraction(e.Deserialize<FractionDto>(Options),s,path);
    internal static AttackDefinition SourceAttack(JsonElement e,string s,string path) =>
        BuildAttack(e.Deserialize<AttackDto>(Options) ?? throw Fail(s,path,"Missing attack."),s,path);

    private static FixedRect BuildHurtbox(HurtboxDto dto, string source, string path) => Guard(
        () => new FixedRect(
            Fraction(dto.MinX, source, path + ".minX"), Fraction(dto.MaxX, source, path + ".maxX"),
            Fraction(dto.MinY, source, path + ".minY"), Fraction(dto.MaxY, source, path + ".maxY")),
        source, path);

    private static MovementDefinition BuildMovement(MovementDto dto, string source) => Guard(
        () => new MovementDefinition(
            walkForwardSpeed: Fraction(dto.WalkForwardSpeed, source, "movement.walkForwardSpeed"),
            walkBackwardSpeed: Fraction(dto.WalkBackwardSpeed, source, "movement.walkBackwardSpeed"),
            preJumpFrames: Fraction(dto.PreJumpFrames, source, "movement.preJumpFrames"),
            shortHopInitialVelocity: Fraction(dto.ShortHopInitialVelocity, source,
                "movement.shortHopInitialVelocity"),
            highJumpInitialVelocity: Fraction(dto.HighJumpInitialVelocity, source,
                "movement.highJumpInitialVelocity"),
            jumpGravity: Fraction(dto.JumpGravity, source, "movement.jumpGravity"),
            horizontalJumpSpeed: Fraction(dto.HorizontalJumpSpeed, source,
                "movement.horizontalJumpSpeed"),
            groundReaction: dto.GroundReaction is { } reaction
                ? Guard(() => new GroundReactionMovement(
                    Fraction(reaction.VelocityRetention, source, "movement.groundReaction.velocityRetention"),
                    Fraction(reaction.LastHitStepScale, source, "movement.groundReaction.lastHitStepScale"),
                    reaction.CrouchGuardVelocityRetention is { } crouch
                        ? Fraction(crouch, source, "movement.groundReaction.crouchGuardVelocityRetention") : null,
                    reaction.CrouchHitVelocityRetention is { } crouchHit
                        ? Fraction(crouchHit, source, "movement.groundReaction.crouchHitVelocityRetention") : null),
                    source, "movement.groundReaction")
                : null, shortHopCanGuard: dto.ShortHopCanGuard,
            velocityBeforeGravity: dto.VelocityBeforeGravity,
            advancedMovement: BuildAdvancedMovement(dto.AdvancedMovement, source),
            noAirGuard: dto.NoAirGuard,
            automaticAirTechRise: dto.AutomaticAirTechRise is { } rise
                ? Fraction(rise, source, "movement.automaticAirTechRise") : null),
        source, "movement");

    private static AdvancedMovementDefinition? BuildAdvancedMovement(AdvancedMovementDto? dto, string source)
    {
        if (dto is null)
            return null;
        return Guard(() => new AdvancedMovementDefinition(
            runForwardSpeed: Fraction(dto.RunForwardSpeed, source, "movement.advancedMovement.runForwardSpeed"),
            runStartupFrames: RequiredInt(dto.RunStartupFrames, source, "movement.advancedMovement.runStartupFrames"),
            runStopFrames: RequiredInt(dto.RunStopFrames, source, "movement.advancedMovement.runStopFrames"),
            runMinimumFrames: RequiredInt(dto.RunMinimumFrames, source, "movement.advancedMovement.runMinimumFrames"),
            doubleTapWindowFrames: RequiredInt(dto.DoubleTapWindowFrames, source,
                "movement.advancedMovement.doubleTapWindowFrames"),
            backDashHorizontalSpeed: Fraction(dto.BackDashHorizontalSpeed, source,
                "movement.advancedMovement.backDashHorizontalSpeed"),
            backDashVerticalSpeed: Fraction(dto.BackDashVerticalSpeed, source,
                "movement.advancedMovement.backDashVerticalSpeed"),
            backDashGravity: Fraction(dto.BackDashGravity, source, "movement.advancedMovement.backDashGravity"),
            backDashHorizontalRetention: Fraction(dto.BackDashHorizontalRetention, source,
                "movement.advancedMovement.backDashHorizontalRetention"),
            backDashStartupFrames: RequiredInt(dto.BackDashStartupFrames, source,
                "movement.advancedMovement.backDashStartupFrames"),
            backDashLandingFrames: RequiredInt(dto.BackDashLandingFrames, source,
                "movement.advancedMovement.backDashLandingFrames"),
            downPrefixWindowFrames: RequiredInt(dto.DownPrefixWindowFrames, source,
                "movement.advancedMovement.downPrefixWindowFrames"),
            hyperJumpHorizontalMultiplier: Fraction(dto.HyperJumpHorizontalMultiplier, source,
                "movement.advancedMovement.hyperJumpHorizontalMultiplier"),
            jumpDirectionBufferFrames: dto.JumpDirectionBufferFrames ?? 0),
            source, "movement.advancedMovement");
    }

    private static CommandDefinition BuildCommand(CommandDto dto, string source, string path) => Guard(
        () => new CommandDefinition(
            commandId: RequiredString(dto.CommandId, source, path + ".commandId"),
            directionSequence: BuildDirections(dto.Directions, source, path + ".directions"),
            requiredButtons: BuildButtons(dto.Buttons, source, path + ".buttons", allowTaunt: true),
            maxSequenceFrames: RequiredInt(dto.MaxSequenceFrames, source, path + ".maxSequenceFrames"),
            buttonToleranceFrames: RequiredInt(dto.ButtonToleranceFrames, source,
                path + ".buttonToleranceFrames"),
            priority: RequiredInt(dto.Priority, source, path + ".priority"),
            bufferLifetimeFrames: RequiredInt(dto.BufferLifetimeFrames, source,
                path + ".bufferLifetimeFrames"),
            chargeHoldFrames: RequiredInt(dto.ChargeHoldFrames, source, path + ".chargeHoldFrames"),
            chargeReleaseToleranceFrames: RequiredInt(dto.ChargeReleaseToleranceFrames, source,
                path + ".chargeReleaseToleranceFrames"),
            bufferPolicy: dto.BufferPolicy is { } buffer
                ? new CommandBufferPolicy(buffer.PreserveDuringHitPause,
                    RequiredInt(buffer.HelperTicks, source, path + ".bufferPolicy.helperTicks"),
                    RequiredInt(buffer.HelperHeldDecay, source, path + ".bufferPolicy.helperHeldDecay"),
                    RequiredInt(buffer.HelperReleasedDecay, source, path + ".bufferPolicy.helperReleasedDecay"),
                    buffer.HelperRunsDuringGlobalPause)
                : null,
            matchHeldMotion: dto.MatchHeldMotion, reserveGroundInput: dto.ReserveGroundInput,
            matchCompletedMotion: dto.MatchCompletedMotion, reserveOnEdgeDirection: dto.ReserveOnEdgeDirection,
            groundReservationTarget: dto.GroundReservationTarget is { } target
                ? new GroundReservationTarget(Fraction(target.MaximumBodyDistance, source,
                    path + ".groundReservationTarget.maximumBodyDistance"), target.RequiresGroundedNonHitstun) : null,
            matchInitialCardinalRelease: dto.MatchInitialCardinalRelease,
            matchHeldDirection: dto.MatchHeldDirection,
            aliasOf: dto.AliasOf,
            keyboardOverlapDirections: dto.KeyboardOverlapDirections,
            keyboardNeutralGapFrames: dto.KeyboardNeutralGapFrames,
            keyboardWing246: dto.KeyboardWing246,
            keyboardWing426: dto.KeyboardWing426,
            neutralGapFrames: dto.NeutralGapFrames,
            neutralGapEntries: dto.NeutralGapEntries,
            exactButtons: dto.ExactButtons,
            matchHeldChord: dto.MatchHeldChord,
            chordWindowFrames: dto.ChordWindowFrames,
            transitionGapFrames: dto.TransitionGapFrames,
            transitionGapEntries: dto.TransitionGapEntries,
            rollingChordFrames: dto.RollingChordFrames, chargeDownDiagonals: dto.ChargeDownDiagonals),
        source, path);

    private static MoveDefinition BuildMove(MoveDto dto, string source, string path, int schema) => Guard(
        () => new MoveDefinition(
            moveId: RequiredString(dto.MoveId, source, path + ".moveId"),
            sourceProgram: dto.SourceProgram is {} program ? SourceControllerProgram.Parse(program,dto.Attacks?.Count??0,
                (dto.StartupFrames??0)+(dto.ActiveFrames??0)+(dto.RecoveryFrames??0)) : null,
            commandId: RequiredString(dto.CommandId, source, path + ".commandId"),
            startupFrames: RequiredInt(dto.StartupFrames, source, path + ".startupFrames"),
            activeFrames: RequiredInt(dto.ActiveFrames, source, path + ".activeFrames"),
            recoveryFrames: RequiredInt(dto.RecoveryFrames, source, path + ".recoveryFrames"),
            allowedFrom: ParseFlags(
                RequiredString(dto.AllowedFrom, source, path + ".allowedFrom"),
                source, path + ".allowedFrom", MoveAllowedStates.GroundIdle | MoveAllowedStates.Airborne),
            attacks: BuildMeleeAttacks(dto, source, path, schema),
            cancels: BuildArray(dto.Cancels, source, path + ".cancels", BuildCancel),
            throws: BuildArray(dto.Throws, source, path + ".throws", BuildThrow),
            projectiles: BuildArray(dto.Projectiles, source, path + ".projectiles", BuildProjectile),
            minimumStartDistance: dto.MinimumStartDistance is { } distance
                ? Fraction(distance, source, path + ".minimumStartDistance") : FixedPoint.Zero,
            hurtboxTimeline: dto.HurtboxTimeline is { } timeline
                ? BuildArray(timeline, source, path + ".hurtboxTimeline", BuildMoveHurtboxSpan) : null,
            maximumStartBodyDistance: dto.MaximumStartBodyDistance is { } bodyDistance
                ? Fraction(bodyDistance, source, path + ".maximumStartBodyDistance") : null,
            guardThreatFrames: dto.GuardThreatFrames,
            guardThreatBox: dto.GuardThreatBox is { } guardBox ? BuildHurtbox(guardBox, source, path + ".guardThreatBox") : null,
            returnsToCrouch: dto.ReturnsToCrouch,
            reservedCancels: dto.ReservedCancels is { } reserved
                ? BuildArray(reserved, source, path + ".reservedCancels", BuildReservedCancel) : null,
            walkOnCrouchRecovery: dto.WalkOnCrouchRecovery,
            positionSteps: dto.PositionSteps is { } steps
                ? BuildArray(steps, source, path + ".positionSteps", BuildMovePositionStep) : null,
            faceOpponentOnStart: dto.FaceOpponentOnStart,
            deferCrouchOnNaturalExit: dto.DeferCrouchOnNaturalExit,
            airMotion: dto.AirMotion is { } motion ? BuildMoveAirMotion(motion, source, path + ".airMotion") : null,
            invulnerableFrames: dto.InvulnerableFrames,
            playerPushOffFromFrame: dto.PlayerPushOffFromFrame ?? -1,
            reversals: dto.Reversals is { } reversals ? BuildArray(reversals, source, path + ".reversals", BuildMoveReversal) : null,
            contactResetTicks: dto.ContactResetTicks,
            requiresNoActiveProjectiles: dto.RequiresNoActiveProjectiles,
            guardCancel: dto.GuardCancel is { } guardCancel
                ? new GuardCancelDefinition(
                    RequiredString(guardCancel.CommandId, source, path + ".guardCancel.commandId"),
                    RequiredInt(guardCancel.PowerCost, source, path + ".guardCancel.powerCost"),
                    guardCancel.MinimumBlockstunTicks ?? 0)
                : null,
            maxMode: dto.MaxMode is { } maxMode
                ? new MaxModeDefinition(
                    RequiredInt(maxMode.PowerCost, source, path + ".maxMode.powerCost"),
                    RequiredInt(maxMode.PowerCostFrame, source, path + ".maxMode.powerCostFrame"),
                    RequiredInt(maxMode.DurationFrames, source, path + ".maxMode.durationFrames"),
                    maxMode.ActivationEffectFrames ??
                        (schema == LegacySchemaVersion ? 0 : MaxModeDefinition.DefaultActivationEffectFrames))
                : null,
            powerCost: dto.PowerCost ?? 0,
            powerGainOnStart: dto.PowerGainOnStart,
            inputFollowUp: dto.InputFollowUp is { } follow ? new MoveFollowUp(
                RequiredString(follow.Target, source, path + ".inputFollowUp.target"),
                BuildButtons(follow.Chord ?? new List<string>{RequiredString(follow.Button, source, path + ".inputFollowUp.button")},
                    source, path + ".inputFollowUp.button"),
                follow.MotionTicks, follow.CaptureFirst, follow.ExecuteFirst, follow.Last, follow.CarryTicks,
                follow.CarryRetention is { } retention ? Fraction(retention, source, path + ".inputFollowUp.carryRetention") : default,
                follow.Ai is { } ai ? ParseEnum<AiFollowUpCondition>(ai, source, path + ".inputFollowUp.ai") : AiFollowUpCondition.None) : null,
            powerCostFrame: dto.PowerCostFrame ?? 0,
            requiresNoMaxMode: dto.RequiresNoMaxMode,
            superPause: dto.SuperPause is { } superPause
                ? new SuperPauseDefinition(
                    RequiredInt(superPause.Time, source, path + ".superPause.time"),
                    RequiredInt(superPause.Movetime, source, path + ".superPause.movetime"),superPause.EndCommandBufferFrames??0)
                : null,
            invulnerabilityWindows: dto.InvulnerabilityWindows is { } windows
                ? BuildArray(windows, source, path + ".invulnerabilityWindows", BuildInvulnerabilityWindow)
                : null,
            powerCostInMaxMode: dto.PowerCostInMaxMode,
            clearsMaxMode: dto.ClearsMaxMode,
            requiresMaxMode: dto.RequiresMaxMode,
            contactTransition: dto.ContactTransition is { } transition
                ? new MoveContactTransition(
                    RequiredString(transition.TargetMoveId, source, path + ".contactTransition.targetMoveId"),
                    transition.EarliestTick ?? 0,
                    transition.LatestTick ?? int.MaxValue, transition.WhiffTick, transition.RequiresHit, transition.RetainContactDivisor, transition.OrderedSourceRoute)
                : null,
            strikeCapture: dto.StrikeCapture is { } bind ? new StrikeCaptureProfile(bind.FirstHitTick,
                Fraction(bind.AirOffsetX, source, path + ".strikeCapture.airOffsetX"),
                Fraction(bind.AirOffsetY, source, path + ".strikeCapture.airOffsetY"),
                Fraction(bind.GroundOffsetX, source, path + ".strikeCapture.groundOffsetX"), bind.GroundTicks,
                RequiredString(bind.AttackerClip, source, path + ".strikeCapture.attackerClip"),
                RequiredString(bind.TargetClip, source, path + ".strikeCapture.targetClip"),
                RequiredString(bind.TargetGroundClip, source, path + ".strikeCapture.targetGroundClip")) : null,
            controlReturnsAt: dto.ControlReturnsAt,
            isFollowUp: dto.IsFollowUp,
            compressProjectileFormation: dto.CompressProjectileFormation,
            superTier: BuildSuperTier(dto.SuperTier, source, path + ".superTier"),
            actionBufferFrames: MoveBufferFrames(dto.ActionBufferFrames, source, path + ".actionBufferFrames", schema),
            excludeFromActionBuffer: schema != LegacySchemaVersion && dto.ExcludeFromActionBuffer,
            displayName: MoveDisplayName(dto.DisplayName, source, path + ".displayName", schema),
            maxModeCommandIds: dto.MaxModeCommandIds is { Count: > 0 }
                ? dto.MaxModeCommandIds.Select(id => RequiredString(id, source, path + ".maxModeCommandIds"))
                    .ToArray()
                : null),
        source, path);

    private static MoveInvulnerabilityWindow BuildInvulnerabilityWindow(
        InvulnerabilityWindowDto dto, string source, string path) => Guard(
        () => new MoveInvulnerabilityWindow(
            RequiredInt(dto.FirstFrame, source, path + ".firstFrame"),
            RequiredInt(dto.LastFrame, source, path + ".lastFrame"),
            ParseFlags(RequiredString(dto.Immunity, source, path + ".immunity"),
                source, path + ".immunity", HitImmunity.All)),
        source, path);

    private static SuperTier BuildSuperTier(string? value, string source, string path)
    {
        if (value is null)
            return SuperTier.None;
        if (!Enum.GetNames<SuperTier>().Contains(value, StringComparer.Ordinal))
            throw Fail(source, path, $"无效超必杀演出等级 '{value}'。");
        return Enum.Parse<SuperTier>(value);
    }

    private static MoveAirMotion BuildMoveAirMotion(MoveAirMotionDto dto, string source, string path) =>
        new(RequiredInt(dto.TakeoffFrame, source, path + ".takeoffFrame"),
            RequiredInt(dto.LandingFrame, source, path + ".landingFrame"),
            Fraction(dto.ForwardVelocity, source, path + ".forwardVelocity"),
            Fraction(dto.UpwardVelocity, source, path + ".upwardVelocity"),
            Fraction(dto.Gravity, source, path + ".gravity"),
            Fraction(dto.HorizontalRetention, source, path + ".horizontalRetention"),
            dto.ClampAtGround ?? false);

    private static MoveReversal BuildMoveReversal(MoveReversalDto dto, string source, string path) =>
        new(RequiredInt(dto.FirstFrame, source, path + ".firstFrame"),
            RequiredInt(dto.LastFrame, source, path + ".lastFrame"),
            BuildArray(dto.Boxes, source, path + ".boxes", BuildHurtbox),
            RequiredInt(dto.SourceHitstop, source, path + ".sourceHitstop"),
            RequiredInt(dto.TargetHitstop, source, path + ".targetHitstop"),
            dto.ProjectileResponse is { } response
                ? ParseEnum<ProjectileResponse>(response, source, path + ".projectileResponse")
                : ProjectileResponse.LegacyReversal,
            dto.ReflectionDamageMultiplier.ValueKind == JsonValueKind.Undefined ? null :
                ReadMultiplier(dto.ReflectionDamageMultiplier, source, path + ".reflectionDamageMultiplier"));

    private static MovePositionStep BuildMovePositionStep(MovePositionStepDto dto, string source, string path) =>
        new(RequiredInt(dto.Frame, source, path + ".frame"), Fraction(dto.X, source, path + ".x"));

    private static MoveHurtboxSpan BuildMoveHurtboxSpan(MoveHurtboxSpanDto dto, string source, string path) => Guard(
        () => new MoveHurtboxSpan(RequiredInt(dto.Frames, source, path + ".frames"),
            BuildArray(dto.Boxes, source, path + ".boxes", BuildHurtbox)), source, path);

    private static AttackDefinition[] BuildMeleeAttacks(MoveDto move, string source, string path, int schema)
    {
        string lockPath = path + ".contactLock";
        bool specified = move.ContactLock.ValueKind != JsonValueKind.Undefined;
        if (specified && schema < 3)
            throw Fail(source, lockPath, "contactLock 仅适用于 schemaVersion 3。");
        if (specified && move.Attacks is not { Count: > 0 })
            throw Fail(source, lockPath, "没有本体攻击框的招式不能设置 contactLock。");
        if (specified && (move.ContactLock.ValueKind != JsonValueKind.String ||
            move.ContactLock.GetString() is not ("HitOnly" or "HitOrBlock")))
            throw Fail(source, lockPath, "contactLock 必须为 HitOnly 或 HitOrBlock。");

        bool hitOnly = schema >= 3 && move.Attacks is { Count: > 0 } &&
            (!specified || move.ContactLock.GetString() == "HitOnly");
        if (hitOnly && (move.SourceProgram is not null || move.Throws is { Count: > 0 } ||
            move.Projectiles is { Count: > 0 } || move.Attacks!.Any(a => a?.RetainedHitDef is not null)))
            throw Fail(source, lockPath, "源程序、保留 HitDef 或混合投技、飞行道具的招式必须显式设置 HitOrBlock。");

        return BuildArray(move.Attacks, source, path + ".attacks", (attack, name, field) =>
        {
            int segment = attack.ContactSegment;
            if (hitOnly && !attack.HasContactSegment && move.Attacks!.Count == 1)
                segment = 1;
            if (hitOnly && segment is < 1 or > 31)
                throw Fail(name, field + ".contactSegment", "HitOnly 的段号必须为 1..31，多攻击框时每个框都要显式填写。");
            if (schema >= 3 && !hitOnly && segment != 0)
                throw Fail(name, field + ".contactSegment", "HitOrBlock 不能使用非零段号。");
            return BuildAttack(attack, name, field, segment);
        });
    }

    private static AttackDefinition BuildAttack(AttackDto dto, string source, string path, int? segment = null) => Guard(
        () => new AttackDefinition(
            offsetForward: Fraction(dto.OffsetForward, source, path + ".offsetForward"),
            offsetUp: Fraction(dto.OffsetUp, source, path + ".offsetUp"),
            halfWidth: Fraction(dto.HalfWidth, source, path + ".halfWidth"),
            halfHeight: Fraction(dto.HalfHeight, source, path + ".halfHeight"),
            firstActiveFrame: RequiredInt(dto.FirstActiveFrame, source, path + ".firstActiveFrame"),
            lastActiveFrame: SentinelOrValue(dto.LastActiveFrame),
            height: ParseEnum<AttackHeight>(
                RequiredString(dto.Height, source, path + ".height"), source, path + ".height"),
            damage: RequiredInt(dto.Damage, source, path + ".damage"),
            hitstunFrames: RequiredInt(dto.HitstunFrames, source, path + ".hitstunFrames"),
            blockstunFrames: RequiredInt(dto.BlockstunFrames, source, path + ".blockstunFrames"),
            groundKnockback: Fraction(dto.GroundKnockback, source, path + ".groundKnockback"),
            groundKnockbackFriction: Fraction(dto.GroundKnockbackFriction, source,
                path + ".groundKnockbackFriction"),
            blockKnockback: Fraction(dto.BlockKnockback, source, path + ".blockKnockback"),
            launchVelocityX: Fraction(dto.LaunchVelocityX, source, path + ".launchVelocityX"),
            launchVelocityY: Fraction(dto.LaunchVelocityY, source, path + ".launchVelocityY"),
            knockdownFrames: RequiredInt(dto.KnockdownFrames, source, path + ".knockdownFrames"),
            wakeupFrames: RequiredInt(dto.WakeupFrames, source, path + ".wakeupFrames"),
            hitstopFrames: RequiredInt(dto.HitstopFrames, source, path + ".hitstopFrames"),
            hitstopByOutcome: dto.HitstopByOutcome is { } outcome
                ? new HitstopByOutcome(
                    BuildHitstopPair(outcome.Hit, source, path + ".hitstopByOutcome.hit"),
                    BuildHitstopPair(outcome.Block, source, path + ".hitstopByOutcome.block"))
                : null,
            contactOnEdge: dto.ContactOnEdge,
            counterDamage: dto.CounterDamage,
            counterHitBonus: dto.CounterHitBonus is { } counter
                ? BuildCounterHitBonus(counter, source, path + ".counterHitBonus") : null,
            contactGroup: dto.ContactGroup,
            contactSegment: segment ?? dto.ContactSegment,
            damageAfterPriorContact: dto.DamageAfterPriorContact,
            dynamicDamage: BuildDynamicDamage(dto.DynamicDamage, source, path + ".dynamicDamage"),
            lightGroundReaction: dto.LightGroundReaction,
            groundHitReaction: dto.GroundHitReaction is { } reaction
                ? ParseEnum<GroundHitReaction>(reaction, source, path + ".groundHitReaction") : GroundHitReaction.Standard,
            launchGravity: dto.LaunchGravity is { } gravity ? Fraction(gravity, source, path + ".launchGravity") : null,
            launchReaction: dto.LaunchReaction is { } launch ? BuildLaunchReaction(launch, source, path + ".launchReaction") : null,
            rejectsLyingTargets: dto.RejectsLyingTargets,
            rejectsFallingTargets: dto.RejectsFallingTargets,
            retainsGroundGuardOnFollowup: dto.RetainsGroundGuardOnFollowup,
            groundGuardOnly: dto.GroundGuardOnly,
            respectsAirFollowupRestriction: dto.RespectsAirFollowupRestriction,
            launchOnAirborneOnly: dto.LaunchOnAirborneOnly,
            guardDamage: dto.GuardDamage,
            dynamicGuardDamage: BuildDynamicDamage(dto.DynamicGuardDamage, source, path + ".dynamicGuardDamage"),
            retainedHitDef: dto.RetainedHitDef is { } execution ? new HitDefExecution(
                RequiredString(execution.Identity, source, path + ".retainedHitDef.identity"),
                execution.Ticks ?? throw Fail(source, path + ".retainedHitDef.ticks", "Required execution ticks missing."),
                execution.OnlyWhileUnconfirmed) : null,
            getPowerHit: dto.GetPowerHit ?? 0,
            getPowerGuard: dto.GetPowerGuard ?? 0,
            givePowerHit: dto.GivePowerHit ?? 0,
            givePowerGuard: dto.GivePowerGuard ?? 0,
            universalFollowUp: dto.UniversalFollowUp,
            forceKnockdown: dto.ForceKnockdown,
            groundLaunchSpeedY: dto.GroundLaunchSpeedY is { } lift ? Fraction(lift, source, path + ".groundLaunchSpeedY") : null,
            maxModeImpactSpeedBonus: dto.MaxModeImpactSpeedBonus is { } bonus
                ? Fraction(bonus, source, path + ".maxModeImpactSpeedBonus") : FixedPoint.Zero, sourceHitAttr:dto.SourceHitAttr, hitPriority:dto.HitPriority),
        source, path);

    private static CounterHitBonus BuildCounterHitBonus(CounterHitBonusDto dto, string source, string path) => Guard(
        () => new CounterHitBonus(dto.ExtraDamage, dto.ExtraHitstunFrames, dto.ExtraHitstopFrames,
            dto.Launch is { } launch ? new CounterLaunch(
                Fraction(launch.VelocityX, source, path + ".launch.velocityX"),
                Fraction(launch.VelocityY, source, path + ".launch.velocityY"),
                RequiredInt(launch.KnockdownFrames, source, path + ".launch.knockdownFrames"),
                launch.WakeupFrames) : null), source, path);

    private static DynamicAttackDamage? BuildDynamicDamage(DynamicAttackDamageDto? damage, string source, string path) =>
        damage is null ? null : new DynamicAttackDamage(
            RequiredInt(damage.NormalBase, source, path + ".normalBase"),
            RequiredInt(damage.CounterBase, source, path + ".counterBase"), damage.UseContactDivisor,
            damage.UseVariance ?? true);

    private static HitstopPair BuildHitstopPair(HitstopPairDto? dto, string source, string path)
    {
        if (dto is null)
            throw Fail(source, path, "必填停顿对象缺失或为 null。");

        int Frames(int? value, string field)
        {
            int frames = RequiredInt(value, source, field);
            if (frames is < 0 or > AttackDefinition.MaxHitstopFrames)
                throw Fail(source, field, $"停顿帧数必须在 0..{AttackDefinition.MaxHitstopFrames} 内。");
            return frames;
        }

        return new HitstopPair(
            Frames(dto.AttackerFrames, path + ".attackerFrames"),
            Frames(dto.DefenderFrames, path + ".defenderFrames"));
    }

    private static CancelDefinition BuildCancel(CancelDto dto, string source, string path) => Guard(
        () => new CancelDefinition(
            targetMoveId: RequiredString(dto.TargetMoveId, source, path + ".targetMoveId"),
            windowFirstFrame: RequiredInt(dto.WindowFirstFrame, source, path + ".windowFirstFrame"),
            windowLastFrame: RequiredInt(dto.WindowLastFrame, source, path + ".windowLastFrame"),
            phases: ParseFlags(
                RequiredString(dto.Phases, source, path + ".phases"),
                source, path + ".phases", MoveCancelPhases.Startup | MoveCancelPhases.Active | MoveCancelPhases.Recovery),
            requiresHitConfirm: RequiredBool(dto.RequiresHitConfirm, source,
                path + ".requiresHitConfirm"),
            requiresBlockConfirm: RequiredBool(dto.RequiresBlockConfirm, source,
                path + ".requiresBlockConfirm"),
            allowWhiff: RequiredBool(dto.AllowWhiff, source, path + ".allowWhiff") || dto.RequiresWhiff,
            allowSameMove: dto.AllowSameMove,
            standingInputOnly: dto.StandingInputOnly,
            maximumInputAge: dto.MaximumInputAge,
            retainBufferedMotionHelper: dto.RetainBufferedMotionHelper,
            maximumContactAge: dto.MaximumContactAge,
            requiresReversalConfirm: dto.RequiresReversalConfirm,
            requireFreshMotion: dto.RequireFreshMotion,
            maximumBodyDistance: dto.MaximumBodyDistance is {} max ? Fraction(max,source,path+".maximumBodyDistance") : null,
            orderedSourceRoute: dto.OrderedSourceRoute) { RequiresWhiff = dto.RequiresWhiff },
        source, path);

    private static ReservedCancelDefinition BuildReservedCancel(ReservedCancelDto dto, string source, string path) => Guard(
        () => new ReservedCancelDefinition(
            RequiredString(dto.CommandId, source, path + ".commandId"),
            RequiredInt(dto.WindowFirstFrame, source, path + ".windowFirstFrame"),
            RequiredInt(dto.WindowLastFrame, source, path + ".windowLastFrame"),
            ParseFlags(RequiredString(dto.Phases, source, path + ".phases"),
                source, path + ".phases", MoveCancelPhases.Startup | MoveCancelPhases.Active | MoveCancelPhases.Recovery),
            dto.RequiresHitConfirm, dto.RequiresBlockConfirm, dto.MaximumContactAge, dto.RequiresReversalConfirm, dto.RequireFreshMotion),
        source, path);

    private static ThrowDefinition BuildThrow(ThrowDto dto, string source, string path) => Guard(
        () => new ThrowDefinition(
            throwId: RequiredString(dto.ThrowId, source, path + ".throwId"),
            range: Fraction(dto.Range, source, path + ".range"),
            firstActiveFrame: RequiredInt(dto.FirstActiveFrame, source, path + ".firstActiveFrame"),
            lastActiveFrame: SentinelOrValue(dto.LastActiveFrame),
            damage: RequiredInt(dto.Damage, source, path + ".damage"),
            knockdownFrames: RequiredInt(dto.KnockdownFrames, source, path + ".knockdownFrames"),
            wakeupFrames: RequiredInt(dto.WakeupFrames, source, path + ".wakeupFrames"),
            pushDistance: Fraction(dto.PushDistance, source, path + ".pushDistance"),
            hitstopFrames: RequiredInt(dto.HitstopFrames, source, path + ".hitstopFrames"),
            targetStates: ParseFlags(
                RequiredString(dto.TargetStates, source, path + ".targetStates"),
                source, path + ".targetStates", ThrowTargetStates.All),
            techable: dto.Techable,
            timeline: dto.Timeline is { } timeline ? BuildThrowTimeline(timeline, source, path + ".timeline") : null),
        source, path);

    private static ThrowTimeline BuildThrowTimeline(ThrowTimelineDto dto, string source, string path) => Guard(
        () => new ThrowTimeline(
            captureTicks: RequiredInt(dto.CaptureTicks, source, path + ".captureTicks"),
            techWindowTicks: RequiredInt(dto.TechWindowTicks, source, path + ".techWindowTicks"),
            binds: BuildArray(dto.Binds, source, path + ".binds", BuildThrowBind),
            damageEvents: BuildArray(dto.DamageEvents, source, path + ".damageEvents", BuildThrowDamage),
            release: dto.Release is { } release
                ? new ThrowRelease(
                    Fraction(release.VelocityX, source, path + ".release.velocityX"),
                    Fraction(release.VelocityY, source, path + ".release.velocityY"),
                    Fraction(release.Gravity, source, path + ".release.gravity"),
                    RequiredInt(release.KnockdownFrames, source, path + ".release.knockdownFrames"),
                    RequiredInt(release.WakeupFrames, source, path + ".release.wakeupFrames"))
                : throw Fail(source, path + ".release", "Required object missing."),
            targetCaptureClip: RequiredString(dto.TargetCaptureClip, source, path + ".targetCaptureClip"),
            targetReleaseClip: RequiredString(dto.TargetReleaseClip, source, path + ".targetReleaseClip"),
            attackerHoldClip: RequiredString(dto.AttackerHoldClip, source, path + ".attackerHoldClip"),
            attackerSteps: dto.AttackerSteps is null
                ? null
                : BuildArray(dto.AttackerSteps, source, path + ".attackerSteps", BuildThrowAttackerStep),
            techAttackerRecoveryFrames: dto.TechAttackerRecoveryFrames ?? 0),
        source, path);

    private static ThrowBindSegment BuildThrowBind(ThrowBindSegmentDto dto, string source, string path) => Guard(
        () => new ThrowBindSegment(
            RequiredInt(dto.FirstTick, source, path + ".firstTick"),
            RequiredInt(dto.LastTick, source, path + ".lastTick"),
            Fraction(dto.OffsetX, source, path + ".offsetX"),
            Fraction(dto.OffsetY, source, path + ".offsetY")),
        source, path);

    private static ThrowDamageEvent BuildThrowDamage(ThrowDamageEventDto dto, string source, string path) => Guard(
        () => new ThrowDamageEvent(
            RequiredInt(dto.Tick, source, path + ".tick"),
            BuildDynamicDamage(dto.Damage, source, path + ".damage")
                ?? throw Fail(source, path + ".damage", "Required object missing.")),
        source, path);

    private static ThrowAttackerStep BuildThrowAttackerStep(ThrowAttackerStepDto dto, string source, string path) => Guard(
        () => new ThrowAttackerStep(
            RequiredInt(dto.Tick, source, path + ".tick"),
            Fraction(dto.DeltaX, source, path + ".deltaX")),
        source, path);

    private static ProjectileRemovalAnimations BuildRemovalAnimations(
        ProjectileRemovalAnimationsDto dto, string source, string path)
    {
        ProjectileAnimation? Clip(ProjectileAnimationDto? clip, string name) => clip is null ? null : new(
            RequiredInt(clip.Action, source, path + name + ".action"),
            RequiredInt(clip.Frames, source, path + name + ".frames"));
        return Guard(() => new ProjectileRemovalAnimations(
            Clip(dto.Flight, ".flight") ?? throw Fail(source, path + ".flight", "Missing flight action."),
            Clip(dto.Hit, ".hit"), Clip(dto.Remove, ".remove"), Clip(dto.Cancel, ".cancel")), source, path);
    }

    private static ProjectileDefinition BuildProjectile(
        ProjectileDto dto, string source, string path) => Guard(
        () => new ProjectileDefinition(
            projectileTypeId: RequiredString(dto.ProjectileTypeId, source,
                path + ".projectileTypeId"),
            hit: BuildAttack(
                dto.Hit ?? throw Fail(source, path + ".hit", "必填对象缺失或为 null。"),
                source, path + ".hit"),
            speedX: Fraction(dto.SpeedX, source, path + ".speedX"),
            speedY: Fraction(dto.SpeedY, source, path + ".speedY"),
            lifetimeFrames: RequiredInt(dto.LifetimeFrames, source, path + ".lifetimeFrames"),
            maxAlive: RequiredInt(dto.MaxAlive, source, path + ".maxAlive"),
            spawnAtActiveFrame: RequiredInt(dto.SpawnAtActiveFrame, source,
                path + ".spawnAtActiveFrame"),
            timeline: dto.Timeline is { } timeline ? new ProjectileTimeline(
                RequiredInt(timeline.MovementFrames, source, path + ".timeline.movementFrames"),
                BuildArray(timeline.HitSpans, source, path + ".timeline.hitSpans", BuildProjectileHitSpan),
                timeline.RequestPauseOnHit, timeline.GuardThreatFrames, timeline.RespectsAirFollowupRestriction,
                timeline.ContactOnSpawnFrame, timeline.RemoveAfterFirstContact,
                timeline.ProjectileClash, timeline.LatchesDynamicDamageAtSpawn,
                timeline.GuardThreatBox is { } guardBox ? BuildHurtbox(guardBox, source, path + ".timeline.guardThreatBox") : null) : null,
            edgeBound: dto.EdgeBound is { } edge ? Fraction(edge, source, path + ".edgeBound") : null,
            interaction: dto.Interaction is { } interaction ? new ProjectileInteractionProfile(
                interaction.Reflectable, interaction.DestructibleByStrikes, interaction.ClashesWithProjectiles,
                interaction.ClashHits, interaction.Priority, interaction.FreezeDuringSuperPause,
                interaction.ClashHitbox is { } box ? BuildHurtbox(box, source, path + ".interaction.clashHitbox") : null,
                interaction.MaxReflections) : null,
            reflectionHelper: dto.ReflectionHelper is { } helper ? new ReflectionHelperProfile(
                BuildHurtbox(helper.Sensor ?? throw Fail(source, path + ".reflectionHelper.sensor", "Missing sensor."),
                    source, path + ".reflectionHelper.sensor"),
                RequiredInt(helper.ListeningFrames, source, path + ".reflectionHelper.listeningFrames"),
                RequiredInt(helper.ReturnFrames, source, path + ".reflectionHelper.returnFrames"),
                helper.SensorTimeline is null ? null : BuildArray(helper.SensorTimeline, source,
                    path + ".reflectionHelper.sensorTimeline", BuildMoveHurtboxSpan)) : null,
            sourceProjectileId: dto.SourceProjectileId,
            sourcePriorityPoints: dto.SourcePriorityPoints,
            removalAnimations: dto.RemovalAnimations is { } clips
                ? BuildRemovalAnimations(clips, source, path + ".removalAnimations") : null,
            spawnWhenEmpty: dto.SpawnWhenEmpty is { } rule
                ? Enum.IsDefined(typeof(ProjectileSpawnGate), rule)
                    ? ParseEnum<ProjectileSpawnGate>(rule, source, path + ".spawnWhenEmpty")
                    : throw Fail(source, path + ".spawnWhenEmpty", "Unknown projectile count rule.")
                : null),
        source, path);

    private static ProjectileHitSpan BuildProjectileHitSpan(ProjectileHitSpanDto dto, string source, string path) => Guard(
        () => new ProjectileHitSpan(
            RequiredInt(dto.FirstFrame, source, path + ".firstFrame"),
            RequiredInt(dto.LastFrame, source, path + ".lastFrame"),
            BuildHurtbox(dto.LocalHitbox ?? throw Fail(source, path + ".localHitbox", "必填对象缺失或为 null。"),
                source, path + ".localHitbox"),
            BuildAttack(dto.Hit ?? throw Fail(source, path + ".hit", "必填对象缺失或为 null。"),
                source, path + ".hit"),
            dto.GuardDamage, BuildDynamicDamage(dto.DynamicDamage, source, path + ".dynamicDamage"), dto.ContactOnEdge,
            dto.LaunchGravity is { } gravity ? Fraction(gravity, source, path + ".launchGravity") : null,
            dto.LaunchReaction is { } reaction ? BuildLaunchReaction(reaction, source, path + ".launchReaction") : null,
            dto.ClashHitbox is { } clash ? BuildHurtbox(clash, source, path + ".clashHitbox") : null,
            dto.RequiresTargetAheadOfOwner,
            dto.AirLaunchReaction is { } airReaction ? BuildLaunchReaction(airReaction, source, path + ".airLaunchReaction") : null),
        source, path);

    private static LaunchReactionProfile BuildLaunchReaction(LaunchReactionDto dto, string source, string path) => Guard(
        () => new LaunchReactionProfile(
            RequiredInt(dto.ImpactFrames, source, path + ".impactFrames"),
            Fraction(dto.BounceHorizontalRetention, source, path + ".bounceHorizontalRetention"),
            Fraction(dto.BounceVerticalVelocity, source, path + ".bounceVerticalVelocity"),
            Fraction(dto.BounceGravity, source, path + ".bounceGravity"),
            RequiredInt(dto.LieDownFrames, source, path + ".lieDownFrames"),
            RequiredInt(dto.WakeupFrames, source, path + ".wakeupFrames"),
            RequiredInt(dto.RiseFrames, source, path + ".riseFrames"),
            RequiredInt(dto.LieImpactFrames, source, path + ".lieImpactFrames"),
            RequiredInt(dto.TransitionGravitySteps, source, path + ".transitionGravitySteps"), dto.StartInFall,
            dto.GroundTech is { } tech ? BuildGroundTech(tech, source, path + ".groundTech") : null,
            dto.SuppressOwnerProjectilesDuringFall, dto.AllowOwnerProjectilesOnCounter,
            dto.AnimationType is { } animation ? ParseEnum<LaunchAnimationType>(animation, source, path + ".animationType")
                : LaunchAnimationType.Standard, dto.LiftFrames,
            dto.AirTech is { } air ? BuildAirTech(air, source, path + ".airTech") : null,
            dto.Slide is { } slide ? new LaunchSlide(Fraction(slide.Speed, source, path + ".slide.speed"),
                Fraction(slide.Retention, source, path + ".slide.retention"), slide.StopTick, slide.Duration,
                slide.ProtectsFlight, slide.ProtectsSlide) : null,
            dto.DiveSlamBounceSpeedX is { } rebound ? new LaunchDiveSlam(Fraction(rebound, source, path + ".diveSlamBounceSpeedX")) : null),
        source, path);

    private static GroundTechProfile BuildGroundTech(GroundTechDto dto, string source, string path) => Guard(
        () => new GroundTechProfile(
            RequiredInt(dto.InputBufferFrames, source, path + ".inputBufferFrames"),
            RequiredInt(dto.DurationFrames, source, path + ".durationFrames"),
            RequiredInt(dto.SlideFrames, source, path + ".slideFrames"),
            Fraction(dto.InitialSpeed, source, path + ".initialSpeed"),
            Fraction(dto.VelocityRetention, source, path + ".velocityRetention"), dto.ProtectionFrames,
            dto.PostRecoveryProtectionFrames, dto.Buttons is null ? InputBits.LightPunch | InputBits.LightKick
                : BuildButtons(dto.Buttons, source, path + ".buttons"), dto.RequireAllButtonEdges),
        source, path);

    private static AirTechProfile BuildAirTech(AirTechDto dto, string source, string path) => Guard(
        () => new AirTechProfile(BuildButtons(dto.Buttons, source, path + ".buttons"),
            RequiredInt(dto.MinimumReactionFrames, source, path + ".minimumReactionFrames"),
            Fraction(dto.MinimumHeight, source, path + ".minimumHeight"),
            RequiredInt(dto.DurationFrames, source, path + ".durationFrames"),
            RequiredInt(dto.ProtectionFrames, source, path + ".protectionFrames"),
            Fraction(dto.HorizontalSpeed, source, path + ".horizontalSpeed"),
            Fraction(dto.UpwardSpeed, source, path + ".upwardSpeed"),
            Fraction(dto.Gravity, source, path + ".gravity"), dto.DescendingOnly), source, path);

    // ── 字段级校验 ──────────────────────────────────────────────────

    private static FixedPoint Fraction(FractionDto? dto, string source, string path)
    {
        if (dto is null)
            throw Fail(source, path, "必填定点数字段缺失或为 null。");
        long numerator = RequiredLong(dto.Numerator, source, path + ".numerator");
        long denominator = RequiredLong(dto.Denominator, source, path + ".denominator");
        if (denominator <= 0)
            throw Fail(source, path + ".denominator",
                $"分母必须为正（收到 {denominator}）；负号只能写在分子上。");

        try
        {
            return FixedPoint.FromFraction(numerator, denominator);
        }
        catch (Exception ex) when (ex is DivideByZeroException or OverflowException
            or ArgumentException or ArgumentOutOfRangeException)
        {
            throw new FighterDataException(source, path,
                $"非法定点分数 {numerator}/{denominator}（超出 Q16.16 范围或格式错误）：{ex.Message}", ex);
        }
    }

    private static T[] BuildArray<TDto, T>(
        List<TDto>? list, string source, string path,
        Func<TDto, string, string, T> build)
    {
        if (list is null)
            throw Fail(source, path, "必填数组缺失或为 null。");

        var result = new T[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] is null)
                throw Fail(source, $"{path}[{i}]", "数组元素为 null。");
            result[i] = build(list[i], source, $"{path}[{i}]");
        }
        return result;
    }

    private static CommandDirection[] BuildDirections(
        List<string>? list, string source, string path)
    {
        if (list is null)
            throw Fail(source, path, "必填数组缺失或为 null。");
        var result = new CommandDirection[list.Count];
        for (int i = 0; i < list.Count; i++)
            result[i] = ParseEnum<CommandDirection>(list[i], source, $"{path}[{i}]");
        return result;
    }

    private static InputBits BuildButtons(List<string>? list, string source, string path, bool allowTaunt = false)
    {
        if (list is null)
            throw Fail(source, path, "必填数组缺失或为 null。");
        InputBits bits = InputBits.None;
        for (int i = 0; i < list.Count; i++)
        {
            InputBits button = ParseEnum<InputBits>(list[i], source, $"{path}[{i}]");
            if (button == InputBits.None || (button & ~(DirectionResolver.AttackButtons | (allowTaunt ? InputBits.Taunt : 0))) != InputBits.None)
                throw Fail(source, $"{path}[{i}]",
                    $"只允许攻击键名（{DirectionResolver.AttackButtons}），收到 '{list[i] ?? "null"}'。");
            bits |= button;
        }
        return bits;
    }

    private static int SentinelOrValue(int? value) => value ?? int.MaxValue;

    private static T ParseEnum<T>(string? text, string source, string path) where T : struct, Enum
    {
        if (text is null)
            throw Fail(source, path, "必填枚举字段缺失或为 null。");
        if (!Enum.TryParse(text, ignoreCase: false, out T parsed) || !Enum.IsDefined(parsed))
            throw Fail(source, path,
                $"无效枚举值 '{text}'（允许：{string.Join(", ", Enum.GetNames<T>())}）。");
        return parsed;
    }

    private static T ParseFlags<T>(string? text, string source, string path, T allMask)
        where T : struct, Enum
    {
        if (text is null)
            throw Fail(source, path, "必填枚举字段缺失或为 null。");
        if (!Enum.TryParse(text, ignoreCase: false, out T parsed))
            throw Fail(source, path,
                $"无效枚举组合 '{text}'（允许位：{allMask}）。");

        long value = Convert.ToInt64(parsed);
        long allowed = Convert.ToInt64(allMask);
        if (value == 0 || (value & ~allowed) != 0)
            throw Fail(source, path,
                $"无效枚举组合 '{text}'（不允许空组合或越界位；允许位：{allMask}）。");
        return parsed;
    }

    private static string RequiredString(string? value, string source, string path) =>
        !string.IsNullOrWhiteSpace(value)
            ? value
            : throw Fail(source, path, "必填字符串缺失、为 null 或空白。");

    private static int RequiredInt(int? value, string source, string path) =>
        value ?? throw Fail(source, path, "必填整数字段缺失或为 null。");

    private static long RequiredLong(long? value, string source, string path) =>
        value ?? throw Fail(source, path, "必填整数字段缺失或为 null。");

    private static bool RequiredBool(bool? value, string source, string path) =>
        value ?? throw Fail(source, path, "必填布尔字段缺失或为 null。");

    private static T Guard<T>(Func<T> factory, string source, string path)
    {
        try
        {
            return factory();
        }
        catch (FighterDataException)
        {
            throw;
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException
            or InvalidOperationException or OverflowException or DivideByZeroException)
        {
            throw new FighterDataException(source, path, $"构造期校验失败：{ex.Message}", ex);
        }
    }

    private static FighterDataException Fail(string source, string path, string reason) =>
        new(source, path, reason);
}
