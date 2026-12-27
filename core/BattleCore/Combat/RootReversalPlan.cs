using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// Small authored IR. No archive loader produces this until the preceding
// controllers and the entire destination bodies have been proved.
internal sealed record RootMove(string Id, int Number, int Animation,
    int? BorrowOnHit = null, int? OwnOnGuard = null);
internal sealed record RootAnimationBranch(int Previous, int Animation);
internal sealed record RootHeader(int Number, bool Ctrl, int? Animation = null, bool MoveHitPersist = false,
    int? ChangeAnimation = null, int? Next = null, int? ExceptPrevious = null,
    RootAnimationBranch? Alternate = null);

internal abstract record RootRule(int Index, bool IgnoreHitPause);
internal enum RootQuery { MoveReversed, MoveHit, MoveGuarded, MoveContact }
internal sealed record RootRead(int Slot, bool DuringStop = true, RootQuery Query = RootQuery.MoveReversed)
    : RootRule(Slot, DuringStop)
{
    internal int Read(RootContact c) => Query switch {
        RootQuery.MoveReversed => c.MoveReversed, RootQuery.MoveHit => c.MoveHit,
        RootQuery.MoveGuarded => c.MoveGuarded, RootQuery.MoveContact => c.MoveContact,
        _ => throw new NotSupportedException("Unproved contact trigger.")
    };
}
internal sealed record RootSelf(int Slot, int Palette, int Standing, int Crouching, int Air)
    : RootRule(Slot, true);
internal sealed record RootOverride(int Slot, InputBits Button, int Number) : RootRule(Slot, false);
internal sealed record RootBufferedRoute(int Slot,int Number) : RootRule(Slot,false);
internal sealed record RootFreeze(int Slot, InputBits Button, int Duration, bool Super) : RootRule(Slot, true);

internal sealed class RootBank
{
    internal int Palette { get; }
    internal RootCommandHelperPlan? CommandHelpers { get; }
    internal SourceObjectPlan.CommandBirth? SourceBirth { get; }
    internal bool HasFreeze => _lists.Any(l => l.Any(r => r is RootFreeze));
    private readonly Dictionary<string, RootMove> _moves;
    private readonly Dictionary<int, RootHeader> _headers;
    private readonly RootRule[][] _lists;
    private readonly HashSet<int> _singleHolds;
    internal int AdvanceAnimation(int animation, int clock) =>
        _singleHolds.Contains(animation) ? 1 : checked(clock + 1);
    internal RootMove Move(string id) => _moves[id];
    internal RootHeader Header(int number) => _headers[number];
    internal ReadOnlySpan<RootRule> List(int number) => _lists[number + 3];

    internal RootBank(int palette, RootMove[] moves, RootHeader[] headers, RootRule[]? minus3 = null,
        RootRule[]? minus2 = null, RootRule[]? minus1 = null, int[]? singleHolds = null,
        RootCommandHelperPlan? commandHelpers = null, SourceObjectPlan.CommandBirth? sourceBirth = null)
    {
        Palette = palette;CommandHelpers = commandHelpers;
        SourceBirth = sourceBirth;
        if (sourceBirth is {} birth && (commandHelpers != null || palette != 12 ||
            minus3 is { Length: > 0 } || minus2 is { Length: > 0 } ||
            minus1 is not [RootBufferedRoute route] || route.Index != birth.Slice.CommandOrdinal ||
            route.Number != birth.Slice.TargetState || headers is not [var only] ||
            only != new RootHeader(route.Number, false, route.Number) ||
            (birth.Impact?.Branch == CommandBranch.Near
                ? moves is not [{Number: 205, Animation: 205, BorrowOnHit: null, OwnOnGuard: null}]
                : moves is not [{Number: 200, Animation: 200, BorrowOnHit: null, OwnOnGuard: null}]) ||
            singleHolds is {Length: > 0}))
            throw new NotSupportedException("Cannot mix a reviewed birth slice with unrelated root rules.");
        _singleHolds = (singleHolds ?? []).ToHashSet();
        _moves = moves.ToDictionary(m => m.Id);
        _headers = headers.ToDictionary(h => h.Number);
        _lists = [minus3?.ToArray() ?? [], minus2?.ToArray() ?? [], minus1?.ToArray() ?? []];
        if (_singleHolds.Any(i => i < 0) || palette is < 1 or > 12 || moves.Any(m => m.Number <= 0 || m.Animation < 0) ||
            moves.Select(m => m.Number).Distinct().Count() != moves.Length ||
            headers.Any(h => h.Number <= 0 || h.Animation < 0 || h.ChangeAnimation < 0 ||
                h.ExceptPrevious.HasValue && h.Next == null || h.Alternate?.Animation < 0 ||
                h.Alternate != null && (h.ChangeAnimation == null || !_headers.ContainsKey(h.Alternate.Previous))) ||
            moves.Any(m => _headers.ContainsKey(m.Number)))
            throw new ArgumentException("Ambiguous or unsupported root bank.");
        foreach (var h in headers)
        {
            var seen = new HashSet<int>();
            for (int? n = h.Number; n is int current; n = Header(current).Next)
                if (!seen.Add(current) || !_headers.ContainsKey(current))
                    throw new ArgumentException("Missing or cyclic root body.");
        }
        for (int list = -3; list <= -1; list++)
        {
            int last = -1;
            foreach (var rule in List(list))
            {
                if (rule.Index <= last || !(rule switch {
                    RootRead r => Enum.IsDefined(r.Query),
                    RootSelf s => list == -2 && s.Palette is >= 1 and <= 12 &&
                        new[] { s.Standing, s.Crouching, s.Air }.All(_headers.ContainsKey),
                    RootOverride c => list == -1 && SingleButton(c.Button) && _headers.ContainsKey(c.Number),
                    RootBufferedRoute b => list == -1 && (CommandHelpers!=null || SourceBirth!=null) && _headers.ContainsKey(b.Number),
                    RootFreeze p => list == -2 && SingleButton(p.Button) &&
                        p.Duration is >= 1 and <= ScriptedPauseState.ResetCounter,
                    _ => false
                })) throw new ArgumentException("Unproved trigger, order or SelfState destination.");
                last = rule.Index;
            }
        }
    }

    private static bool SingleButton(InputBits b) =>
        b is InputBits.LightKick or InputBits.HeavyKick or InputBits.LightPunch or InputBits.HeavyPunch;

    internal object Bind(FighterDefinition fighter, RootBank peer)
    {
        if (fighter.SourceNeutral != null || fighter.LiteralRoot != null || fighter.Moves.Count != _moves.Count)
            throw new NotSupportedException("Incomplete or mixed root action domain.");
        foreach (var m in fighter.Moves)
        {
            if (!_moves.TryGetValue(m.MoveId, out var binding) ||
                m.AllowedFrom is not (MoveAllowedStates.Standing or MoveAllowedStates.Crouching or MoveAllowedStates.Airborne) ||
                m.SourceProgram != null || m.InputFollowUp != null || m.ContactTransition != null ||
                m.Throws.Count != 0 || m.Projectiles.Count != 0 || m.Cancels.Count != 0 || m.ReservedCancels.Count != 0 || m.MaxMode != null ||
                m.GuardCancel != null || m.SuperPause != null || m.AirMotion != null || m.StrikeCapture != null ||
                m.Reversals.Any(r => r.ProjectileResponse != ProjectileResponse.LegacyReversal) ||
                m.Attacks.Any(a => a.ForceKnockdown || a.LaunchReaction != null || a.LaunchVelocityY != Numerics.FixedPoint.Zero ||
                    a.RetainedHitDef != null || a.DynamicDamage != null || a.DynamicGuardDamage != null) ||
                binding.BorrowOnHit is int target &&
                    (!_headers.TryGetValue(target, out var body) || body.Ctrl || body.Next != null || m.Attacks.Count != 1) ||
                binding.OwnOnGuard is int guard && !peer._headers.ContainsKey(guard))
                throw new NotSupportedException("Only bound root melee actions and validated hit transfers are supported.");
        }
        if (CommandHelpers is {} helper && (!fighter.Commands.Any(c=>c.CommandId==helper.CommandId)||
            fighter.Moves.Any(m=>m.CommandId==helper.CommandId)))
            throw new NotSupportedException("The root buffer command must have a distinct recognized input.");
        var ordinary = new {
            Fighter = fighter, Palette, Holds = _singleHolds.Order(), Moves = _moves.Values, Headers = _headers.Values,
            Lists = _lists.Select(list => list.Select(r => new { Kind = r.GetType().Name, Rule = (object)r }))
        };
        if (SourceBirth is {} birth)
        {
            var motion = fighter.Commands.SingleOrDefault(c => c.CommandId == SourceObjectPlan.CommandBirth.Motion);
            if (JsonSerializer.Serialize(motion) != JsonSerializer.Serialize(birth.Command()) ||
                fighter.Commands.Count != 2 || fighter.Moves.Any(m =>
                    m.CommandId == SourceObjectPlan.CommandBirth.Motion || m.Reversals.Count != 0 ||
                    m.AllowedFrom != MoveAllowedStates.Standing ||
                    m.Attacks is not [{ HitstopFrames: SourceCommandState.Hitstop, HitstopByOutcome: null }]) ||
                peer._moves.Count != 1 || peer._moves.Values.Any(m => m.BorrowOnHit != null || m.OwnOnGuard != null) ||
                peer.SourceBirth != null || peer.CommandHelpers != null ||
                peer._lists.Any(list => list.Length != 0) || peer._headers.Count != 0)
                throw new NotSupportedException("Unproved command, mirror or competing source domain.");
            if (birth.Impact is {} impact)
            {
                impact.Bind(fighter, peer.Palette);
                return new { Root = ordinary, SourceBirth, Launch = birth.Launch!.Program, Impact = impact.Program };
            }
            if (birth.Launch is {} launch)
                return new { Root = ordinary, SourceBirth, Launch = launch.Program };
            return new { Root = ordinary, SourceBirth };
        }
        return CommandHelpers is null ? ordinary : new { Root = ordinary, CommandHelpers };
    }

    internal void Validate(RootReversalState s, FighterState f, bool finished)
    {
        // A lethal settlement can interrupt the attack after its last body.
        // The frozen verdict has no next header or further controller reads.
        if (finished && f.Health == 0 && !s.Pending && !s.Ctrl && !f.IsInMove &&
            s.CodeOwner == s.Seat && _moves.Values.Any(m => m.Number == s.Number && m.Animation == s.Animation))
            return;
        if (s.Number == 0 ? s.CodeOwner != s.Seat || s.Pending || f.IsInMove :
            f.MoveId is string id ? s.CodeOwner != s.Seat || !_moves.TryGetValue(id, out var move) ||
                move.Number != s.Number || s.Ctrl || s.Time != f.MoveElapsedFrames + 1 || s.Animation != move.Animation :
                !_headers.TryGetValue(s.Number, out var h) || !s.Pending && h.Ctrl != s.Ctrl)
            throw new ArgumentException("Selected root does not match its code bank or active move.");
        if (s.CodeOwner != s.Seat && !_moves.Values.Any(m => m.BorrowOnHit == s.Number) ||
            s.CodeOwner == s.Seat && s.AnimationOwner != s.Seat ||
            s.Pending && s.CodeOwner == s.Seat && s.Contact.MoveReversed > 0 &&
                (f.HitstopRemainingFrames != 0) != (s.HitPauseJumpIndex >= 0))
            throw new ArgumentException("Invalid transfer or lost hit-pause controller index.");
        if (s.HitPauseJumpIndex >= 0 && !_lists[1].OfType<RootSelf>().Any(rule =>
                rule.Index == s.HitPauseJumpIndex && rule.Palette == Palette && Destination(rule, s.Pose) == s.Number))
            throw new ArgumentException("HitPause jump does not belong to this root.");
    }

    internal static int Destination(RootSelf s, RootPose pose) => pose switch {
        RootPose.Standing => s.Standing, RootPose.Crouching => s.Crouching, RootPose.Air => s.Air,
        _ => throw new NotSupportedException("Unproved SelfState posture.")
    };
}

internal sealed class RootReversalPlan
{
    internal FightRoster Roster { get; }
    private readonly RootBank[] _banks;
    internal RootBank Bank(int seat) => _banks[seat];
    internal string Key { get; }

    // Only the D program fingerprint uses the pre-main spelling of these
    // defaults. Any non-default control, hurtbox or multiplier must change Key.
    private static readonly JsonSerializerOptions KeyOptions = CreateKeyOptions();

    private static JsonSerializerOptions CreateKeyOptions()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Type == typeof(CommandDefinition))
                info.Properties.Single(p => p.Name == nameof(CommandDefinition.KeyboardWing426))
                    .ShouldSerialize = (_, value) => value is not false;
            if (info.Type != typeof(FighterDefinition)) return;
            foreach (var property in info.Properties)
            {
                if (property.Name == nameof(FighterDefinition.DirectionalAirHurtboxes))
                    property.ShouldSerialize = (_, value) => value != null;
                if (property.Name is nameof(FighterDefinition.OutgoingDamageMultiplier)
                    or nameof(FighterDefinition.IncomingDamageMultiplier))
                    property.ShouldSerialize = (_, value) => value is not 1m;
            }
        });
        return new JsonSerializerOptions { TypeInfoResolver = resolver };
    }

    internal RootReversalPlan(FightRoster roster, RootBank first, RootBank second)
    {
        Roster = roster;
        _banks = [first, second];
        if (roster.UsePlayerRecoveryRules || roster.ActionBufferFramesOverride != null ||
            (_banks.Any(b => b.CommandHelpers is not null || b.SourceBirth is not null) && _banks.Any(b => b.HasFreeze)))
            throw new NotSupportedException("Only ordinary two-root rounds.");
        // Both delayed receipts and the validated meter/life history are
        // measured at unit attack and defence. Even reciprocal custom factors
        // are outside this program. Reject them before any cursor advances.
        if (_banks.Any(b => b.SourceBirth?.Impact != null) &&
            (roster.Player1.OutgoingDamageMultiplier != 1m || roster.Player1.IncomingDamageMultiplier != 1m ||
             roster.Player2.OutgoingDamageMultiplier != 1m || roster.Player2.IncomingDamageMultiplier != 1m))
            throw new NotSupportedException("Command impact requires the measured unit multipliers.");
        if (_banks.Any(b => b.SourceBirth?.Impact != null) &&
            new[] { roster.Player1, roster.Player2 }.Any(f => f.Movement.AutomaticAirTechRise.RawValue != 0 ||
                f.Moves.Any(m => m.GuardThreatBox != null || m.Attacks.Any(a => a.CounterHitBonus != null) ||
                    m.Projectiles.Any(p => p.Timeline?.GuardThreatBox != null || p.Hit.CounterHitBonus != null ||
                        p.Timeline?.HitSpans.Any(s => s.Hit.CounterHitBonus != null) == true))))
            throw new NotSupportedException("Command impact does not admit alternate guard, counter or recovery settings.");
        for (int i = 0; i < 2; ++i)
            Bank(i).SourceBirth?.Impact?.RequireBodies(roster.Fighter(i), roster.Fighter(1-i));
        // Compatibility check, never a whitelist or a source of controller results.
        var bound = new {
            P1 = first.Bind(roster.Player1, second), P2 = second.Bind(roster.Player2, first),
            roster.FacingGroundSeparation, P1Tech = roster.AirTechAnimationFramesFor(0), P2Tech = roster.AirTechAnimationFramesFor(1)
        };
        Key = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(bound, KeyOptions)));
    }

    internal void Require(BattleState state)
    {
        if (state.RoundTimerRemainingFrames.HasValue && _banks.Any(b => b.SourceBirth?.Launch != null))
            throw new NotSupportedException("Timeout during an unresolved command launch is not supported.");
        for (int seat = 0; seat < 2; ++seat)
            Bank(seat).SourceBirth?.Impact?.RequireRound(state, seat);
        if (state.Frame == 0)
        {
            if (state.Round.IsFinished || state.ScriptedPause != default || state.SuperPause != default ||
                state.StateVersion != BattleState.CurrentStateVersion || state.SourceObjects != null ||
                state.PendingThrow != null || state.ThrowLock != null || state.Projectiles.Count != 0 ||
                state.RoundOutro.IsActive || state.SourceRandom != null || state.SourceOpening != null ||
                state.SourceGameTimeBase != null || state.SourceTargets != null || state.TargetAcquisitions != null ||
                state.Fighters.Where((f, i) => f.Id != i || f.LogicState != FighterLogicState.Standing ||
                    f.Health <= 0 || f.SourceAction != null || f.RootReversal != null || f.HitstopRemainingFrames != 0 ||
                    f.ReversedStrike != null || f.HitConfirmFrame != -1 || f.BlockConfirmFrame != -1).Any())
                throw new ArgumentException("Root history starts only at a fresh round.");
            return;
        }
        RootReversalState.Validate(state);
        if (_banks.Any(b => b.CommandHelpers is not null || b.SourceBirth is not null) &&
            (state.ScriptedPause.IsActive || state.SuperPause.IsActive))
        {
            int seat = Array.FindIndex(_banks, b => b.SourceBirth?.Launch != null);
            if (seat < 0)
                throw new NotSupportedException("Global freezes are not proved for command helpers.");
            Bank(seat).SourceBirth!.Launch!.RequireStop(state, seat);
        }
        foreach (var f in state.Fighters)
        {
            var root = f.RootReversal!;
            if (root.Program != Key) throw new ArgumentException("Root checkpoint belongs to a different program.");
            // The two common get-hit states belong exclusively to the live receiver.
            // CommandImpactState validates this pair jointly, including the pending header.
            if (state.Fighter(1-root.Seat).RootReversal!.SourceCommands?.Impact is not
                ({ Reaction: not null } or { Branch: not null }))
                Bank(root.CodeOwner).Validate(root, f, state.Round.IsFinished);
            var source = Bank(root.Seat).SourceBirth;
            if ((source is null) != (root.SourceCommands is null))
                throw new ArgumentException("Missing or unexpected command object domain.");
            source?.Require(root, state.Frame);
            if (root.SourceCommands is { Launch: {} flight } && source?.Impact?.Branch == null)
                source!.Launch!.RequireHistory(flight, state.Fighter(1-root.Seat));
            var helper=Bank(root.Seat).CommandHelpers;
            if((helper is null)!=(root.CommandHelpers is null))throw new ArgumentException("Missing or unexpected root command-helper state.");
            if(helper is not null)helper.Validate(root.CommandHelpers!,state.Frame,state.Round.IsFinished);
        }
    }
}
