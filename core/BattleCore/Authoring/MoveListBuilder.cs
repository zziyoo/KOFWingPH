using System.Text;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Authoring;

public enum MoveListCategory
{
    Normal,
    Special,
    Super,
    Throw,
    FollowUp,
    Max,
}

public enum MoveListPage
{
    Normal,
    CommandNormal,
    Special,
    Super,
}

[Flags]
public enum MoveListCondition
{
    None = 0,
    AutoDerived = 1 << 0,
    RequiresMaxMode = 1 << 1,
    RequiresNoMaxMode = 1 << 2,
    ClearsMaxMode = 1 << 3,
    HasMaxStateVariant = 1 << 4,
    MaxTier = 1 << 5,
    HasGuardCancel = 1 << 6,
    RequiresNoActiveProjectiles = 1 << 7,
    DistanceRestricted = 1 << 8,
    AirOnly = 1 << 9,
    CrouchOnly = 1 << 10,
    Charge = 1 << 11,
    PotentialTier = 1 << 12,
}

/// <summary>One loaded variant with calculated strike/emission windows and automatic chains.
/// Independent projectile lifetime and freeze time never become owner recovery.</summary>
public sealed record MoveListRow(MoveListEntry Entry, MoveDefinition Move, int ActionBufferFrames, bool IsFarVariant)
{
    public MoveListPage Page { get; init; }
    public MoveFrameData FrameData { get; init; } = MoveFrameData.From(Move);
    public IReadOnlyList<MoveChainFrameData> Chains { get; init; } = Array.Empty<MoveChainFrameData>();
    public bool AutoAirTechOnAirHit { get; init; }
    public IReadOnlyList<MoveFrameWindow> CancelWindows { get; init; } = Array.Empty<MoveFrameWindow>();
    public IReadOnlyList<MoveFrameWindow> CancelWhiffWindows { get; init; } = Array.Empty<MoveFrameWindow>();
    public IReadOnlyList<MoveFrameWindow> CancelHitWindows { get; init; } = Array.Empty<MoveFrameWindow>();
    public IReadOnlyList<MoveFrameWindow> CancelBlockWindows { get; init; } = Array.Empty<MoveFrameWindow>();
    public IReadOnlyList<MoveFrameWindow> CancelReversalWindows { get; init; } = Array.Empty<MoveFrameWindow>();
    public bool CancelCoversWholeMove { get; init; }
    public string? HitDefRounding { get; init; }
    public string? ThrowRounding { get; init; }
    public bool CancelOnly => Move.CancelOnly;
    public int StartupFrames => FrameData.StartupFrames;
    public int ActiveFrames => FrameData.ActiveFrames;
    public int RecoveryFrames => FrameData.RecoveryFrames;
}

/// <summary>One move-list row derived from the formal FighterDefinition (no second data format).</summary>
public sealed record MoveListEntry(
    MoveListCategory Category,
    string Notation,
    string Name,
    string Frames,
    int PowerCost,
    int? PowerCostInMaxMode,
    bool IsFollowUp,
    string? ParentMoveId,
    string? ParentNotation,
    IReadOnlyList<string> MoveIds,
    IReadOnlyList<string> VariantNames,
    MoveListCondition Conditions);

/// <summary>
/// Builds a complete, deduplicated move list from loaded character data. Independent commands,
/// automatic follow-ups, close/far variants and MAX-state variants stay distinct without repeating
/// the same input. Names prefer authored displayName, then localization, then a derived fallback.
/// </summary>
public static class MoveListBuilder
{
    public static IReadOnlyList<MoveListEntry> Build(FighterDefinition definition,
        Func<string, string?>? localizedText = null) => BuildCore(definition, localizedText, separateVariants: false);

    /// <summary>One row per actual move (including close/far, MAX and automatic variants).
    /// Keep the grouped authoring API intact; do not let its primary cost or name mask a variant.</summary>
    public static IReadOnlyList<MoveListRow> BuildRows(FightRoster roster, int seat,
        Func<string, string?>? localizedText = null)
    {
        ArgumentNullException.ThrowIfNull(roster);
        FighterDefinition definition = roster.Fighter(seat);
        int? playerFrames = roster.ActionBufferFramesFor(seat);
        return BuildCore(definition, localizedText, separateVariants: true).Select(entry =>
        {
            MoveDefinition move = definition.FindMoveById(entry.MoveIds.Single())!;
            // Frozen V1 research profiles use the command's original lifetime, not the V2 player queue.
            int frames = definition.UseStandardActionBuffer
                ? ActionBufferOptions.EffectiveMoveFrames(move, playerFrames)
                : definition.Commands.FirstOrDefault(c => c.CommandId == move.CommandId)?.BufferLifetimeFrames ?? 0;
            bool far = move.MaximumStartBodyDistance is null && (move.MinimumStartDistance > Numerics.FixedPoint.Zero ||
                definition.FindMoves(move.CommandId).Any(other => other.MaximumStartBodyDistance is not null &&
                    (move.AllowedFrom & other.AllowedFrom) != 0 && move.RequiresMaxMode == other.RequiresMaxMode &&
                    move.RequiresNoMaxMode == other.RequiresNoMaxMode));
            // A derived hit belongs to the same page as its initiating command, not a fifth tab.
            var origin = entry.ParentMoveId is { Length: > 0 } id ? definition.FindMoveById(id) ?? move : move;
            var placement = Placement(origin, definition.Commands.FirstOrDefault(c => c.CommandId == origin.CommandId));
            var row = new MoveListRow(entry, move, frames, far) {
                Page = placement.Page,
                HitDefRounding = definition.DamageRules?.HitDefRounding.ToString(),
                ThrowRounding = definition.DamageRules?.ThrowRounding.ToString(),
                AutoAirTechOnAirHit = roster.UsePlayerRecoveryRules && PlayerHitRecovery.IsOrdinaryNormal(definition, move) &&
                    move.Attacks.Any(hit => !(hit.LaunchesAgainst(airborne: true) && hit.ForceKnockdown)),
                Chains = move.ContactTransition is null ? Array.Empty<MoveChainFrameData>()
                    : MoveChainFrames.Build(definition, move)
            };
            var whiff = MoveCancelSummary.AvailableWindows(definition, move, CancelWindowCondition.Whiff);
            var hit = MoveCancelSummary.AvailableWindows(definition, move, CancelWindowCondition.Hit);
            var block = MoveCancelSummary.AvailableWindows(definition, move, CancelWindowCondition.Block);
            var reversal = MoveCancelSummary.AvailableWindows(definition, move, CancelWindowCondition.Reversal);
            row = row with {
                CancelWindows = MoveFrameData.Merge(whiff.Concat(hit).Concat(block).Concat(reversal)),
                CancelWhiffWindows = whiff,
                CancelHitWindows = hit,
                CancelBlockWindows = block,
                CancelReversalWindows = reversal,
                CancelCoversWholeMove = MoveCancelSummary.CoversWholeMove(move, whiff)
            };
            return (placement, row);
        }).OrderBy(item => item.placement).Select(item => item.row).ToArray();
    }

    // The pause UI has four pages. Keep the authoring categories (including Throw,
    // Max activation and FollowUp) independent of how players browse the list.
    private static (MoveListPage Page, int Group, int Variant) Placement(
        MoveDefinition move, CommandDefinition? command)
    {
        const InputBits ab = InputBits.LightPunch | InputBits.LightKick;
        const InputBits cd = InputBits.HeavyPunch | InputBits.HeavyKick;
        if (move.MaxMode is not null) return (MoveListPage.Normal, 6, 0);
        if (command?.RequiredButtons == InputBits.Taunt) return (MoveListPage.Normal, 8, 0);
        if (IsThrowOnly(move)) return (MoveListPage.Normal, 7, 0);
        if (IsSuper(move)) return (MoveListPage.Super, 0, 0);
        if (command is null || command.ChargeHoldFrames > 0) return (MoveListPage.Special, 0, 0);

        int button = command.RequiredButtons switch
        {
            InputBits.LightPunch => 0, InputBits.LightKick => 1,
            InputBits.HeavyPunch => 2, InputBits.HeavyKick => 3,
            _ => -1
        };
        if (button >= 0 && IsNormal(move, command))
        {
            int pose = move.AllowedFrom switch
            {
                MoveAllowedStates.Airborne => 3,
                MoveAllowedStates.Crouching => 2,
                _ => move.MaximumStartBodyDistance is not null ? 0 : 1
            };
            return (MoveListPage.Normal, button, pose);
        }

        // The guard-cancel versions use the same buttons, but have their own timing.
        var dirs = command.DirectionSequence;
        if (dirs is [] or [CommandDirection.Neutral] or [CommandDirection.Forward] or [CommandDirection.Back]
            or [CommandDirection.Neutral, CommandDirection.Back, CommandDirection.Forward])
        {
            if (command.RequiredButtons == cd)
                return (MoveListPage.Normal, 4, move.GuardCancel is not null ? 2
                    : move.AllowedFrom == MoveAllowedStates.Airborne ? 1 : 0);
            if (command.RequiredButtons == ab)
                return (MoveListPage.Normal, 5, (move.GuardCancel is null ? 0 : 3)
                    + (dirs is [CommandDirection.Back] ? 2 : dirs is [CommandDirection.Forward] ? 1 : 0));
        }
        return button >= 0 && dirs is [not CommandDirection.Neutral] && move.Projectiles.Count == 0
            ? (MoveListPage.CommandNormal, button, 0)
            : (MoveListPage.Special, 0, 0);
    }

    private static IReadOnlyList<MoveListEntry> BuildCore(FighterDefinition definition,
        Func<string, string?>? localizedText, bool separateVariants)
    {
        ArgumentNullException.ThrowIfNull(definition);
        localizedText ??= _ => null;
        var entries = new List<MoveListEntry>();
        CommandDefinition? Command(MoveDefinition move) =>
            definition.Commands.FirstOrDefault(c => c.CommandId == move.CommandId);

        string ParentOf(MoveDefinition move)
        {
            foreach (MoveDefinition candidate in definition.Moves)
            {
                if (ReferenceEquals(candidate, move)) continue;
                if (candidate.InputFollowUp?.TargetMoveId == move.MoveId) return candidate.MoveId;
                if (candidate.IsFollowUp) continue;
                if (candidate.ContactTransition?.TargetMoveId == move.MoveId ||
                    candidate.Cancels.Any(c => c.TargetMoveId == move.MoveId))
                    return candidate.MoveId;
            }
            return "";
        }

        var groups = new List<Group>();
        var groupIndex = new Dictionary<string, Group>(StringComparer.Ordinal);
        foreach (MoveDefinition move in definition.Moves)
        {
            MoveListCategory category;
            if (move.IsFollowUp) category = MoveListCategory.FollowUp;
            else if (move.MaxMode is not null) category = MoveListCategory.Max;
            else if (IsThrowOnly(move)) category = MoveListCategory.Throw;
            else if (IsSuper(move)) category = MoveListCategory.Super;
            else if (IsNormal(move, Command(move))) category = MoveListCategory.Normal;
            else category = MoveListCategory.Special;

            string key = separateVariants || category == MoveListCategory.FollowUp
                ? $"F:{move.MoveId}"
                : $"{category}:{move.CommandId}:{(int)move.AllowedFrom}";
            if (!groupIndex.TryGetValue(key, out Group? group))
            {
                group = new Group(category, move.CommandId, move.AllowedFrom);
                groupIndex[key] = group;
                groups.Add(group);
            }
            group.Moves.Add(move);
        }

        foreach (Group group in groups)
        {
            MoveDefinition primary = group.Moves.FirstOrDefault(m => !m.RequiresMaxMode) ?? group.Moves[0];
            CommandDefinition? command = Command(primary);
            string notation = group.Category == MoveListCategory.FollowUp
                ? ""
                : command is null ? primary.CommandId : CommandNotation(definition, command);
            string name = MoveName(primary, definition, localizedText);
            var variantNames = new List<string>();
            var moveIds = new List<string>();
            var conditions = MoveListCondition.None;
            int powerCost = 0;
            int? powerCostInMax = null;
            bool anyRequiresMax = false;
            bool anyRequiresNoMax = false;
            string? parentMoveId = null;
            string? parentNotation = null;
            if (group.Category == MoveListCategory.FollowUp)
            {
                parentMoveId = ParentOf(primary);
                MoveDefinition? parent = parentMoveId.Length == 0 ? null : definition.FindMoveById(parentMoveId);
                CommandDefinition? parentCommand = parent is null ? null : Command(parent);
                parentNotation = parent is null ? null
                    : parentCommand is null ? parent.CommandId : CommandNotation(definition, parentCommand);
                var manual = definition.Moves
                    .Where(m => m.InputFollowUp?.TargetMoveId == primary.MoveId)
                    .Select(m => m.InputFollowUp!.Notation).Distinct().ToArray();
                if (manual.Length > 0)
                {
                    notation = string.Join(" / ", manual);
                    if (parent?.IsFollowUp == true)
                        parentNotation = string.Join(" / ", manual);
                }
                else conditions |= MoveListCondition.AutoDerived;
            }
            foreach (MoveDefinition move in group.Moves)
            {
                moveIds.Add(move.MoveId);
                string variantName = MoveName(move, definition, localizedText);
                if (!string.Equals(variantName, name, StringComparison.Ordinal))
                    variantNames.Add(variantName);
                powerCost = Math.Max(powerCost, move.PowerCost);
                if (move.PowerCostInMaxMode is { } maxCost)
                    powerCostInMax = maxCost;
                if (move.RequiresMaxMode) anyRequiresMax = true;
                if (move.RequiresNoMaxMode) anyRequiresNoMax = true;
                if (move.ClearsMaxMode) conditions |= MoveListCondition.ClearsMaxMode;
                if (move.SuperTier == SuperTier.Max)
                    conditions |= MoveListCondition.MaxTier;
                if (move.SuperTier == SuperTier.Potential)
                    conditions |= MoveListCondition.PotentialTier;
                if (move.GuardCancel is not null) conditions |= MoveListCondition.HasGuardCancel;
                if (move.RequiresNoActiveProjectiles) conditions |= MoveListCondition.RequiresNoActiveProjectiles;
                if (move.MaximumStartBodyDistance is not null || move.MinimumStartDistance > Numerics.FixedPoint.Zero)
                    conditions |= MoveListCondition.DistanceRestricted;
                if ((move.AllowedFrom & MoveAllowedStates.Airborne) != 0 &&
                    (move.AllowedFrom & MoveAllowedStates.GroundIdle) == 0)
                    conditions |= MoveListCondition.AirOnly;
                else if (move.AllowedFrom == MoveAllowedStates.Crouching)
                    conditions |= MoveListCondition.CrouchOnly;
                if (Command(move) is { ChargeHoldFrames: > 0 })
                    conditions |= MoveListCondition.Charge;
            }
            if (anyRequiresMax)
            {
                if (group.Moves.All(m => m.RequiresMaxMode))
                    conditions |= MoveListCondition.RequiresMaxMode;
                else
                    conditions |= MoveListCondition.HasMaxStateVariant;
            }
            if (anyRequiresNoMax) conditions |= MoveListCondition.RequiresNoMaxMode;
            entries.Add(new MoveListEntry(group.Category, notation, name,
                string.Join(" | ", group.Moves.Select(m => $"{m.StartupFrames}/{m.ActiveFrames}/{m.RecoveryFrames}").Distinct()),
                powerCost, powerCostInMax, group.Category == MoveListCategory.FollowUp,
                parentMoveId, parentNotation, moveIds, variantNames, conditions));
        }

        return entries
            .OrderBy(entry => (int)entry.Category)
            .ToList();
    }

    public static string CommandNotation(FighterDefinition definition, CommandDefinition command)
    {
        string dirs = string.Join("", command.DirectionSequence.Select(d => d switch
        {
            CommandDirection.Forward => "→",
            CommandDirection.Back => "←",
            CommandDirection.Up => "↑",
            CommandDirection.Down => "↓",
            CommandDirection.UpForward => "↗",
            CommandDirection.UpBack => "↖",
            CommandDirection.DownForward => "↘",
            CommandDirection.DownBack => "↙",
            _ => "·",
        }));
        string primary = Buttons(command.RequiredButtons);
        var aliases = definition.Commands
            .Where(c => c.AliasOf == command.CommandId)
            .Select(c => Buttons(c.RequiredButtons))
            .Where(label => label.Length > 0 && label != primary)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        string buttons = aliases.Count == 0 ? primary : string.Join("/", new[] { primary }.Concat(aliases));
        return dirs + buttons;
    }

    public static string Buttons(InputBits bits)
    {
        var text = new StringBuilder();
        if ((bits & InputBits.LightPunch) != 0) text.Append('A');
        if ((bits & InputBits.LightKick) != 0) text.Append('B');
        if ((bits & InputBits.HeavyPunch) != 0) text.Append('C');
        if ((bits & InputBits.HeavyKick) != 0) text.Append('D');
        if ((bits & InputBits.Taunt) != 0) text.Append("START");
        return text.ToString();
    }

    /// <summary>Derived fallback name: strip fighter prefix/trailing digits, split CamelCase.</summary>
    public static string FallbackName(string moveId, string fighterId)
    {
        string text = moveId;
        if (fighterId.Length > 0 && text.StartsWith(fighterId, StringComparison.OrdinalIgnoreCase) &&
            text.Length > fighterId.Length)
            text = text[fighterId.Length..];
        text = text.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        var builder = new StringBuilder(text.Length + 4);
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch is '_' or '-')
            {
                if (builder.Length > 0 && builder[^1] != ' ') builder.Append(' ');
                continue;
            }
            if (i > 0 && char.IsUpper(ch) && (char.IsLower(text[i - 1]) ||
                (i + 1 < text.Length && char.IsLower(text[i + 1]))) && builder.Length > 0 && builder[^1] != ' ')
                builder.Append(' ');
            builder.Append(ch);
        }
        string result = builder.ToString().Trim();
        return result.Length == 0 ? moveId : result;
    }

    private static string MoveName(MoveDefinition move, FighterDefinition definition,
        Func<string, string?> localized)
    {
        if (!string.IsNullOrWhiteSpace(move.DisplayName)) return move.DisplayName!;
        string? localizedName = localized("move." + move.MoveId);
        if (!string.IsNullOrWhiteSpace(localizedName)) return localizedName!;
        return FallbackName(move.MoveId, definition.FighterId);
    }

    private static bool IsThrowOnly(MoveDefinition move) =>
        move.Throws.Count > 0 && move.Attacks.Count == 0 && move.Projectiles.Count == 0;

    private static bool IsSuper(MoveDefinition move) =>
        move.MaxMode is null &&
        (move.PowerCost > 0 || move.RequiresMaxMode || move.PowerCostInMaxMode is not null ||
         move.SuperPause is not null || move.SuperTier != SuperTier.None);

    private static bool IsNormal(MoveDefinition move, CommandDefinition? command)
    {
        if (move.Throws.Count > 0 || move.Projectiles.Count > 0) return false;
        if (command is null) return false;
        // R17 visual-only normal actions have no HitDef yet. Display grouping does not grant input rights.
        if (command.DirectionSequence.Any(d => d != CommandDirection.Neutral) &&
            !(move.AllowedFrom == MoveAllowedStates.Crouching && command.DirectionSequence is [CommandDirection.Down]))
            return false;
        if (command.ChargeHoldFrames > 0) return false;
        int buttons = System.Numerics.BitOperations.PopCount((uint)command.RequiredButtons);
        return buttons == 1 && (command.RequiredButtons & DirectionResolver.AttackButtons) != 0;
    }

    private sealed class Group
    {
        public Group(MoveListCategory category, string commandId, MoveAllowedStates allowed)
        {
            Category = category; CommandId = commandId; Allowed = allowed;
        }
        public MoveListCategory Category { get; }
        public string CommandId { get; }
        public MoveAllowedStates Allowed { get; }
        public List<MoveDefinition> Moves { get; } = new();
    }
}
