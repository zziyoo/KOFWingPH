using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private static (string Tag, string Active, string Recovery, string Cancel, string Block, string Hit)
        MoveSummary(MoveListRow row, FighterDefinition? fighter = null)
    {
        var data = row.FrameData;
        // Count the owner's active intervals. A shot may have many possible contacts
        // on its own clock, none of which extend the owner's active frames.
        int count = data.StrikeWindows.Count + data.ThrowWindows.Count + data.EmissionWindows.Count;
        string active = count > 1 ? string.Format(L10n.T("move.activeParts"), row.ActiveFrames, count)
            : row.ActiveFrames.ToString();
        string cancel = row.CancelWindows.Count switch
        {
            0 => "—",
            1 when row.CancelCoversWholeMove => $"{L10n.T("move.cancelWholeColumn")} {row.CancelWindows[0]}",
            1 => row.CancelWindows[0].ToString(),
            _ => $"{row.CancelWindows[0]} +{row.CancelWindows.Count - 1}"
        };
        return (MoveTag(row, fighter), active,
            data.RecoveryUntilLanding ? L10n.T("move.untilLand") : row.RecoveryFrames.ToString(),
            cancel, StunSummary(data.StunWindows.Select(BlockText)), StunSummary(data.StunWindows.Select(HitText)));
    }

    private static string BlockText(MoveStunWindow span) =>
        span.BlockstunFrames?.ToString() ?? L10n.T("move.unblockable");

    private static string HitText(MoveStunWindow span) => span.UntilLanding ? L10n.T("move.untilLand")
        : span.HitstunFrames?.ToString() ?? L10n.T("move.knockdown");

    // These values describe alternatives or successive contacts. Never sum them.
    private static string StunSummary(IEnumerable<string> values)
    {
        var changes = new List<string>();
        foreach (string value in values)
            if (changes.Count == 0 || changes[^1] != value) changes.Add(value);
        return changes.Count switch
        {
            0 => "—",
            1 or 2 => string.Join("/", changes),
            _ => $"{changes[0]} +{changes.Count - 1}"
        };
    }

    // Guard-cancel moves can share a command with an ordinary dodge or blowback.
    // They never compete for neutral input, so they do not define a far variant.
    private static FixedPoint? NearThreshold(MoveListRow row, FighterDefinition? fighter)
    {
        if (!row.IsFarVariant || fighter is null) return null;
        var move = row.Move;
        return fighter.FindMoves(move.CommandId).Where(other => other.GuardCancel is null &&
            (move.AllowedFrom & other.AllowedFrom) != 0 && move.RequiresMaxMode == other.RequiresMaxMode &&
            move.RequiresNoMaxMode == other.RequiresNoMaxMode).Max(other => other.MaximumStartBodyDistance);
    }

    private static string MoveTag(MoveListRow row, FighterDefinition? fighter)
    {
        var entry = row.Entry;
        var flags = entry.Conditions;
        if (entry.IsFollowUp) return L10n.T("move.tag.follow");
        if (row.Move.GuardCancel is not null) return L10n.T("move.tag.guard");
        if (entry.Category == MoveListCategory.Throw) return L10n.T("move.category.throw");
        if (row.Move.MaximumStartBodyDistance is not null) return L10n.T("move.close");
        if (row.Move.MinimumStartDistance > 0 || (fighter is null ? row.IsFarVariant : NearThreshold(row, fighter) is not null))
            return L10n.T("move.far");
        if (flags.HasFlag(MoveListCondition.AirOnly)) return L10n.T("move.tag.air");
        if (flags.HasFlag(MoveListCondition.CrouchOnly)) return L10n.T("move.tag.crouch");
        if (flags.HasFlag(MoveListCondition.PotentialTier)) return L10n.T("move.tag.potential");
        if (flags.HasFlag(MoveListCondition.RequiresMaxMode)) return L10n.T("move.tag.maxOnly");
        if (flags.HasFlag(MoveListCondition.MaxTier) || row.Move.MaxMode is not null) return "MAX";
        if (flags.HasFlag(MoveListCondition.Charge)) return L10n.T("move.tag.charge");
        if (row.Move.Projectiles.Count > 0) return L10n.T("move.tag.shot");
        if (row.Move.Attacks.Count > 0 && row.Move.Attacks.All(a => a.Height == AttackHeight.Low))
            return L10n.T("move.tag.low");
        return "";
    }

    private static IEnumerable<(string Title, string Text)> MoveDetails(MoveListRow row, FighterDefinition? fighter = null)
    {
        var data = row.FrameData;
        var move = row.Move;
        string Windows(string key, IReadOnlyList<MoveFrameWindow> spans) =>
            L10n.T(key) + " " + (spans.Count == 0 ? "—" : "F" + string.Join(", F", spans));
        // The summary column already says "—" when every condition is empty.
        // For a conditional window keep the other gates explicit, including whiff.
        if (row.CancelWindows.Count > 0)
        {
            var cancels = new List<string>
            {
                Windows("move.cancelWhiff", row.CancelWhiffWindows),
                Windows("move.cancelHit", row.CancelHitWindows),
                Windows("move.cancelBlock", row.CancelBlockWindows)
            };
            if (row.CancelReversalWindows.Count > 0)
                cancels.Add(Windows("move.cancelReversal", row.CancelReversalWindows));
            yield return (L10n.T("move.detail.cancel"), string.Join("   ·   ", cancels));
        }

        string conditions = string.Join("   ·   ", MoveConditions(row, fighter));
        if (conditions.Length > 0) yield return (L10n.T("move.detail.start"), conditions);

        var state = new List<string> { string.Format(L10n.T("move.stateTotal"), data.TotalFrames) };
        if (move.ControlReturnsAt is { } frames)
            state.Add(string.Format(L10n.T("move.detail.control"), frames));
        if (move.SuperPause is { } pause)
            state.Add(string.Format(L10n.T("move.detail.pause"), pause.TimeFrames, pause.MoveTimeFrames));
        if (data.RecoveryUntilLanding) state.Add(L10n.T("move.airRecovery"));
        foreach (var chain in row.Chains.Where(c => c.Outcome == "whiff"))
            state.Add(string.Format(L10n.T("move.chainWhiff"), chain.TotalFrames, chain.RecoveryFrames));
        yield return (L10n.T("move.detail.time"), string.Join("   ·   ", state));

        if (move.InputFollowUp is { } input)
            yield return (L10n.T("move.detail.follow"), string.Format(L10n.T("move.detail.input"),
                input.Notation.Replace("66", "→→"), new MoveFrameWindow(input.CaptureFirst + 1, input.Last + 1),
                new MoveFrameWindow(input.ExecuteFirst + 1, input.Last + 1)));
        if (row.Chains.Any(c => c.ContactTick.HasValue))
        {
            // Keep each connection's own total/recovery pair. Independent min/max
            // ranges lose which result belongs to which contact frame.
            var paths = row.Chains.Where(c => c.ContactTick.HasValue)
                .GroupBy(c => (c.TotalFrames, c.RecoveryFrames))
                .Select(g => "F" + string.Join(", F", g.Select(c => c.ContactTick!.Value + 1)
                    .Order().Select((frame, index) => (frame, run: frame - index))
                    .GroupBy(x => x.run, x => x.frame)
                    .Select(run => new MoveFrameWindow(run.First(), run.Last()))) +
                    $" → {g.Key.TotalFrames}/{g.Key.RecoveryFrames}");
            string label = move.ContactTransition?.RequiresHit == true ? "move.detail.onHit" : "move.detail.onContact";
            yield return (L10n.T(label), L10n.T("move.detail.chain") + "  " + string.Join("   ·   ", paths));
        }
        string protection = string.Join("   ·   ", MoveProtection(move));
        if (protection.Length > 0) yield return (L10n.T("move.detail.protect"), protection);

        if (!data.HasOffense) yield return (L10n.T("move.detail.active"), L10n.T("move.noAttack"));
        var attacks = move.Attacks.OrderBy(a => a.FirstActiveFrame).ToArray();
        int strike = 0;
        for (int i = 0; i < data.StunWindows.Count; i++)
        {
            var span = data.StunWindows[i];
            var parts = new List<string> { $"F{span.OwnerFrames}" };
            string title = L10n.T(span.Source switch
            {
                MoveStunSource.Projectile => "move.emit",
                MoveStunSource.Throw => "move.grab",
                _ => "move.strike"
            });
            if (span.ProjectileAge is { } age)
            {
                // Adjacent, equivalent projectile outcomes share a line, while
                // preserving every age interval, including age zero on spawn.
                var ages = new List<MoveFrameWindow> { age };
                while (i + 1 < data.StunWindows.Count && data.StunWindows[i + 1] is { ProjectileAge: { } next } other &&
                       other == (span with { ProjectileAge = next }))
                {
                    ages.Add(next);
                    i++;
                }
                parts.Add(string.Format(L10n.T("move.detail.age"), string.Join(", ", ages)));
            }
            bool autoTech = false;
            if (span.Source == MoveStunSource.Strike)
            {
                // Strike windows follow the same stable chronological order as attacks.
                var hit = attacks[strike++];
                autoTech = row.AutoAirTechOnAirHit && !(hit.LaunchesAgainst(airborne: true) && hit.ForceKnockdown);
                parts.Add(L10n.T(hit.Height switch
                {
                    AttackHeight.High => "move.detail.stand",
                    AttackHeight.Low => "move.detail.crouch",
                    _ => "move.detail.either"
                }));
            }
            parts.Add($"{L10n.T("move.col.blockstun")} {BlockText(span)}");
            parts.Add($"{L10n.T("move.col.hitstun")} {HitText(span)}");
            if (span.Source == MoveStunSource.Throw)
            {
                if (span.UntilLanding) parts.Add(L10n.T("move.throwRelease"));
            }
            else
            {
                if (autoTech) parts.Add(L10n.T("move.autoAirTech"));
                else if (span.AllowsAirTech) parts.Add(L10n.T("move.canAirTech"));
                else parts.Add(L10n.T(span.LaunchOnAirborneOnly || span.UntilLanding ? "move.airLaunch" : "move.airHit"));
            }
            yield return (title, string.Join("   ·   ", parts));
        }
    }

    private static IEnumerable<string> MoveConditions(MoveListRow row, FighterDefinition? fighter)
    {
        var entry = row.Entry;
        var flags = entry.Conditions;
        var move = row.Move;
        if (entry.IsFollowUp)
        {
            string Source(MoveDefinition parent)
            {
                string name = DisplayMoveName(fighter, parent);
                if (parent.IsFollowUp || fighter is null) return name;
                var command = fighter.Commands.FirstOrDefault(c => c.CommandId == parent.CommandId);
                return command is null ? name : $"{name} ({MoveListBuilder.CommandNotation(fighter, command)})";
            }
            var parents = fighter?.Moves.Where(m => m.InputFollowUp?.TargetMoveId == move.MoveId ||
                m.ContactTransition?.TargetMoveId == move.MoveId || m.MoveId == entry.ParentMoveId)
                .Select(Source).Distinct().ToArray();
            string? origin = parents is { Length: > 0 } ? string.Join(" / ", parents) : entry.ParentNotation;
            if (!string.IsNullOrEmpty(origin)) yield return string.Format(L10n.T("move.cond.parent"), origin);
        }
        if (move.GuardCancel is { } guard)
            yield return string.Format(L10n.T("move.detail.guard"), guard.MinimumBlockstunTicks, guard.PowerCost);
        else
        {
            if (move.MaximumStartBodyDistance is { } limit)
                yield return $"{L10n.T("move.detail.body")} ≤ {limit}";
            if (NearThreshold(row, fighter) is { } near)
                yield return $"{L10n.T("move.detail.body")} > {near}";
            if (move.MinimumStartDistance > 0)
                yield return $"{L10n.T("move.detail.center")} ≥ {move.MinimumStartDistance}";
        }
        foreach (var grab in move.Throws)
        {
            yield return $"{L10n.T("move.detail.reach")} ≤ {grab.Range}";
            if (grab.Timeline is { } timeline)
                yield return string.Format(L10n.T("move.detail.capture"), timeline.CaptureTicks, timeline.TechWindowTicks);
        }
        if (move.MaxMode is { } max)
            yield return string.Format(L10n.T("move.detail.max"), max.EffectivePowerCostFrame + 1, max.PowerCost, max.DurationFrames);
        if (entry.PowerCost > 0) yield return string.Format(L10n.T("move.cond.cost"), entry.PowerCost);
        if (entry.PowerCostInMaxMode is { } cost && cost != entry.PowerCost)
            yield return string.Format(L10n.T("move.cond.costMax"), cost);
        if (flags.HasFlag(MoveListCondition.RequiresMaxMode)) yield return L10n.T("move.cond.requiresMax");
        if (flags.HasFlag(MoveListCondition.RequiresNoMaxMode)) yield return L10n.T("move.cond.requiresNoMax");
        if (flags.HasFlag(MoveListCondition.ClearsMaxMode)) yield return L10n.T("move.cond.clearsMax");
        if (flags.HasFlag(MoveListCondition.MaxTier)) yield return L10n.T("move.cond.maxTier");
        if (flags.HasFlag(MoveListCondition.PotentialTier)) yield return L10n.T("move.cond.potentialTier");
        if (flags.HasFlag(MoveListCondition.RequiresNoActiveProjectiles)) yield return L10n.T("move.cond.noProjectiles");
        if (flags.HasFlag(MoveListCondition.AirOnly)) yield return L10n.T("move.cond.air");
        if (flags.HasFlag(MoveListCondition.CrouchOnly)) yield return L10n.T("move.cond.crouch");
        if (flags.HasFlag(MoveListCondition.Charge))
        {
            var command = fighter?.Commands.FirstOrDefault(c => c.CommandId == move.CommandId);
            yield return command is null ? L10n.T("move.cond.charge") : string.Format(L10n.T("move.detail.charge"), command.ChargeHoldFrames);
        }
        if (entry.VariantNames.Count > 0)
            yield return string.Format(L10n.T(flags.HasFlag(MoveListCondition.HasMaxStateVariant)
                ? "move.cond.maxVariant" : "move.cond.variants"), string.Join("/", entry.VariantNames));
    }

    private static IEnumerable<string> MoveProtection(MoveDefinition move)
    {
        if (move.InvulnerableFrames > 0)
            yield return $"{L10n.T("move.strike")}/{L10n.T("move.tag.shot")} F1–{move.InvulnerableFrames}";
        if (move.MaxMode is { ActivationEffectFrames: > 0 } max)
            yield return $"{L10n.T("move.detail.all")} F1–{max.ActivationEffectFrames}";
        foreach (var window in move.InvulnerabilityWindows)
        {
            var kinds = new List<string>();
            if (window.Immunity.HasFlag(HitImmunity.Strike)) kinds.Add(L10n.T("move.strike"));
            if (window.Immunity.HasFlag(HitImmunity.Throw)) kinds.Add(L10n.T("move.grab"));
            if (window.Immunity.HasFlag(HitImmunity.Projectile)) kinds.Add(L10n.T("move.tag.shot"));
            string kind = window.Immunity == HitImmunity.All ? L10n.T("move.detail.all") : string.Join("/", kinds);
            yield return $"{kind} F{new MoveFrameWindow(window.FirstFrame + 1, window.LastFrame + 1)}";
        }
        foreach (var reversal in move.Reversals)
            yield return $"{L10n.T("move.detail.reversal")} F{new MoveFrameWindow(reversal.FirstFrame + 1, reversal.LastFrame + 1)}";
    }
}
