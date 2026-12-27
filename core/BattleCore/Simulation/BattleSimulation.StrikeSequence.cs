using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    // E5's native opponent is either the same linked definition or the
    // isolated strike / single / repeated SP probe. A reflectable flag alone
    // must not authorize a different character, damage rule or object program.
    private static void RequireSequenceRoster(FightRoster roster)
    {
        foreach (var f in new[] { roster.Player1, roster.Player2 })
        {
            if (f.Sequence != null) continue;
            if (f.Moves.Count != 1 || f.Commands.Count != 1 || f.DamageRules != null ||
                f.OutgoingDamageMultiplier != 1 || f.IncomingDamageMultiplier != 1 ||
                f.HitDefOnHitDefenseMultiplier != null || f.Movement.AutomaticAirTechRise != FixedPoint.Zero)
                throw new NotSupportedException("Unknown opponent for the measured sequence.");
            var move = f.Moves[0];
            if (move is { StartupFrames: 1, ActiveFrames: 1, RecoveryFrames: 2, Projectiles.Count: 0,
                Attacks.Count: 1 } && move.Attacks[0] is { Damage: 43, HitstunFrames: 10, CounterHitBonus: null } strike &&
                strike.OffsetForward == 185 && strike.OffsetUp == 65 && strike.HalfWidth == 45 && strike.HalfHeight == 5)
                continue;
            if (move is not { StartupFrames: 1, ActiveFrames: 3, RecoveryFrames: 60, Attacks.Count: 0,
                    Projectiles.Count: 1 or 2 })
                throw new NotSupportedException("Unmeasured incoming action.");
            for (int i = 0; i < move.Projectiles.Count; i++)
            {
                var p = move.Projectiles[i];
                var hit = p.Hit;
                bool joint = move.Projectiles.Count == 1 && hit.OffsetForward == -155 && hit.OffsetUp == 125;
                if (p.ProjectileTypeId != (i == 0 ? "8100" : "8102") || p.SpawnAtActiveFrame != i * 2 ||
                    p.LifetimeFrames != 48 || p.SpeedX != 10 || p.SpeedY != FixedPoint.Zero || p.Timeline != null ||
                    p.Interaction != new ProjectileInteractionProfile(reflectable: true, clashesWithProjectiles: false) ||
                    !joint && (hit.OffsetForward != 25 || hit.OffsetUp != 65) || hit.HalfWidth != 5 ||
                    hit.HalfHeight != 5 || hit.Damage != 43 || hit.HitstopFrames != 2 || hit.HitstunFrames != 10 ||
                    hit.CounterHitBonus != null)
                    throw new NotSupportedException("Unmeasured incoming projectile.");
            }
        }
    }

    // The loader bounds this feature to a single verified ground sequence. Its
    // controller clock is the move clock, not the global frame or a replay row.
    private static int Activation(StrikeSequenceProfile profile, int index)
    {
        var segment = profile.Segments[index];
        return profile.Action.Durations.Take(segment.Element-1).Sum() + segment.Offset;
    }

    private static int Payload(StrikeSequenceProfile profile, StrikeSequenceState chain)
    {
        var d = profile.Damage;
        int units = Math.Max(d.Minimum, d.Base >> chain.Count);
        return (units * d.Numerators[chain.Guard ? 1 : 0] + d.Denominator-1) / d.Denominator;
    }

    private static FixedPoint Units(decimal value) => FixedPoint.FromFraction((long)(value*1000),1000);

    private static FixedRect SequenceBox(FighterState actor, StrikeSequenceProfile profile)
    {
        var box = profile.StrikeBox;
        return actor.Facing == Facing.Right
            ? new(actor.PositionX+box.MinX, actor.PositionX+box.MaxX, box.MinY, box.MaxY)
            : new(actor.PositionX-box.MaxX, actor.PositionX-box.MinX, box.MinY, box.MaxY);
    }

    private void CheckSequence(BattleState state, int seat)
    {
        var a = state.Fighter(seat);
        var b = state.Fighter(1-seat);
        var profile = _roster.Fighter(seat).Sequence;
        if (a.StrikeSequence is not { } chain)
        {
            if (a.Var9Latch)
                throw new InvalidOperationException("Detached sequence latch.");
            if (profile != null && a.MoveId != null && a.MoveId != profile.MoveId &&
                !state.Round.IsFinished && !state.RoundOutro.IsActive)
            {
                // The native controls end at entry, or at the observed cancel.
                // Do not run unproved follow-through from the donor's other moves.
                int limit = a.MoveId switch
                {
                    "CloneZero2000Normal215" => 6,
                    "CloneZero2000Normal210" => 14,
                    "CloneZero2000Normal250" => 10,
                    _ => 0
                };
                if (limit == 0 || a.MoveElapsedFrames > limit)
                    throw new NotSupportedException("Only the entry of this control was measured.");
            }
            if (profile != null && a.MoveId == profile.MoveId && !state.Round.IsFinished && !state.RoundOutro.IsActive)
                throw new InvalidOperationException("Sequence clock missing from active move.");
            return;
        }
        if (state.StateVersion != BattleState.StrikeSequenceVersion || profile == null || profile.MoveId != chain.MoveId || chain.Source != seat ||
            a.MaxModeActive || b.MaxModeActive || b.ReflectionHelper != null ||
            chain.Segment < -1 || chain.Segment >= profile.Segments.Count ||
            chain.Count >= profile.Segments.Count || chain.Low && !chain.Guard ||
            chain.Segment == -1 && (chain.Count != 0 || chain.Guard) ||
            chain.Contact != 0 && (chain.Segment < 0 || !chain.Close))
            throw new InvalidOperationException("Sequence does not match the active roster.");
        var target = b.SequenceReaction;
        if (a.MoveId == chain.MoveId)
        {
            int tick = a.MoveElapsedFrames;
            if (tick >= profile.Action.Durations.Sum() || tick > state.Frame - chain.StartFrame)
                throw new InvalidOperationException("Sequence clock exceeds elapsed time.");
            int index = profile.Segments.Count - 1;
            while (index >= 0 && tick < Activation(profile,index)) index--;
            if (a.MoveStartedFrame != chain.StartFrame || chain.Segment != index ||
                chain.Close && index >= 0 && (chain.Contact != tick - Activation(profile,index) + 1 ||
                    chain.Count != Math.Min(index + (chain.Pending ? 0 : 1),profile.Segments.Count-1)) ||
                !chain.Close && (chain.Contact != 0 || chain.Count != 0))
                throw new InvalidOperationException("Inconsistent segment clock or debit.");
        }
        else if (!chain.Close || chain.Count != profile.Segments.Count - 1 || chain.Contact != 0 ||
                 chain.Segment != profile.Segments.Count - 1)
            throw new InvalidOperationException("Detached strike sequence.");
        if (target == null)
        {
            if (a.Var9Latch || b.LastReceivedHitDefId == profile.Redirect.TargetId ||
                chain.Close && b.LaunchReaction is { Phase:not LaunchReactionPhase.Wakeup })
                throw new InvalidOperationException("Missing sequence receiver during recovery.");
            bool guarding = chain.Guard && chain.Segment == profile.Segments.Count - 1 &&
                chain.Contact <= profile.Redirect.GuardDurations.Sum() + (chain.Low ? 2 : 1);
            if (chain.Pending || chain.Close && chain.Contact >= 2 &&
                (!chain.Guard || chain.Contact == 2 || guarding))
                throw new InvalidOperationException("Missing registered target.");
            return;
        }
        if (!chain.Close || chain.Segment < 0 || target.Source != seat || IsReleased(profile,target) ||
            target.OriginX != a.PositionX + 40*(int)a.Facing || a.Facing == b.Facing || target.HitId != profile.Segments[chain.Segment].Id ||
            target.Guard != chain.Guard || target.HitId == profile.Redirect.TargetId &&
            !chain.Pending && !target.Borrowed && target.Landing < 0 ||
            target.Borrowed && (target.HitId != profile.Redirect.TargetId || chain.Pending) ||
            a.Var9Latch != (target is { Guard:false, Borrowed:true } || target.Landing == 0) ||
            b.LastReceivedHitDefId != target.HitId)
            throw new InvalidOperationException("Invalid recipient or reaction owner.");
        ValidateReaction(profile, chain, target, b);
    }

    // A guard is an occupied response to the incoming ground strike. Keep the
    // physical input for recognition and replay, do not walk away during guard.
    private static bool SequenceGuard(BattleState state, int seat, InputBits bits)
    {
        var source = state.Fighter(1-seat);
        if (source.StrikeSequence is not { Close:true } chain || source.MoveId != chain.MoveId ||
            state.Fighter(seat).SequenceReaction != null || !chain.Guard && chain.Count > 0 ||
            source.PositionX - state.Fighter(seat).PositionX != -40 * (int)source.Facing)
            return false;
        InputBits back = source.Facing == Facing.Right ? InputBits.Right : InputBits.Left;
        return bits == back || bits == (back | InputBits.Down);
    }

    private static bool IsReleased(StrikeSequenceProfile profile, SequenceReaction body) =>
        body.Landing >= profile.Observed.LandingReaction[^2][0];

    private static SequenceReaction? NextReaction(StrikeSequenceProfile profile, SequenceReaction body)
    {
        var redirect = profile.Redirect;
        if (body.Landing >= 0)
        {
            int next = body.Landing + 1;
            var schedule = profile.Observed.LandingReaction;
            return next >= schedule[^1][0] ? null : body with
            {
                Landing = next, Script = schedule.Last(point => point[0] <= next)[1]
            };
        }
        if (body.Script == redirect.Hit)
        {
            if (body.Vy > 0 && body.Height >= 0)
                return body with { Landing = 0, Script = profile.Observed.LandingReaction[0][1], Age = 0, Vx = 0, Vy = 0 };
            if (body.Age == redirect.HitLaunchTime)
                body = body with { Vx = redirect.HitVelocity[0], Vy = redirect.HitVelocity[1] };
            if (body.Age >= redirect.HitLaunchTime)
            {
                decimal vy = body.Vy + redirect.Gravity;
                body = body with { Vy = vy, Height = body.Height + vy };
            }
        }
        else if (body.Borrowed)
        {
            // The crouching redirect declares standing on entry.
            if (body.Script == redirect.Guard["C"] && body.Age > 0)
                body = body with { Script = redirect.Guard["S"], Age = 0 };
            var spans = redirect.GuardDurations;
            if (body.Age == spans.Sum()) return null;
            if (body.Age >= spans.Take(2).Sum() && body.Age < spans.Take(4).Sum())
                body = body with { Vx = redirect.GuardVelocity };
        }
        else if (body.Guard && body.Age == 1)
            return null;
        return body with { Age = body.Age + 1, Travel = body.Travel - body.Vx };
    }

    private static SequenceReaction RedirectTo(StrikeSequenceProfile p, StrikeSequenceState chain, SequenceReaction body) =>
        body with { Script = chain.Guard ? p.Redirect.Guard[chain.Low ? "C" : "S"] : p.Redirect.Hit };

    private void ValidateReaction(StrikeSequenceProfile p, StrikeSequenceState chain,
        SequenceReaction body, FighterState receiver)
    {
        var expected = new SequenceReaction(chain.Source, body.HitId, body.OriginX, Guard: chain.Guard);
        if (body.HitId == p.Redirect.TargetId && !chain.Pending)
            expected = RedirectTo(p, chain, expected);
        // Reject impossible trajectories and forged ownership on restoration.
        // Every supported path is finite, including SelfState and wakeup.
        if (chain.Contact > 0)
        {
            // The contact clock independently constrains the incoming debit,
            // crouch-to-stand transition and borrowed motion before recovery.
            for (int t = 1; t < chain.Contact && expected != null; t++)
                expected = NextReaction(p,expected);
        }
        else
        {
            // The attacker has returned to idle. Only the tail of a full
            // launch and its own-bank landing can still be active.
            int limit = p.Observed.LandingReaction[^1][0] + p.Action.Durations.Sum();
            int earliest = p.Action.Durations.Sum() - Activation(p,chain.Segment);
            if (body.Guard || body.Landing < 0 && body.Age < earliest)
                throw new InvalidOperationException("Early return from target state.");
            for (int step = 0; step < limit && expected != null && expected != body; step++)
                expected = NextReaction(p,expected);
        }
        if (expected != body)
            throw new InvalidOperationException("Unreachable sequence clock.");
        var physical = ApplyReaction(receiver,body,p);
        if (receiver.LaunchReaction != physical.LaunchReaction || body.Age == 0 && body.Landing < 0 && !chain.Pending ||
            !body.Borrowed && body.Landing < 0 && body.Age != chain.Contact-1 ||
            receiver.PositionX != physical.PositionX || receiver.PositionY != physical.PositionY ||
            receiver.LogicState != physical.LogicState || receiver.VelocityX != physical.VelocityX ||
            receiver.VelocityY != physical.VelocityY || receiver.StunRemainingFrames != physical.StunRemainingFrames)
            throw new InvalidOperationException("Unreachable sequence reaction.");
    }

    private FighterState ApplyReaction(FighterState b, SequenceReaction? body, StrikeSequenceProfile profile)
    {
        if (body == null)
            return b with { SequenceReaction = null, LogicState = FighterLogicState.Standing,
                VelocityX = default, VelocityY = default, StunRemainingFrames = 0, KnockbackFriction = default };
        bool air = body.Height != 0 || body.Vy != 0;
        if (body.Landing >= 0)
        {
            // SelfState: transfer horizontal momentum to the existing validated
            // common 5100/5101 ground reaction. No move or roster swap.
            var motion = _roster.Fighter(body.Source).SequenceLanding!;
            var vx = Units(profile.Redirect.HitVelocity[0])*(int)b.Facing;
            var impact = new LaunchReactionState(motion,LaunchReactionPhase.Impact,1,
                ImpactHorizontalVelocity:vx*motion.GroundSlam!.ImpactHorizontalRetention);
            var restored = b with
            {
                SequenceReaction = body,
                LogicState = FighterLogicState.Knockdown, StunRemainingFrames = motion.ImpactFrames,
                PositionX = body.OriginX - Units(body.Travel)*(int)b.Facing, PositionY = default,
                VelocityX = default, VelocityY = default, LaunchReaction = impact
            };
            // Nonzero only when validating a previously committed snapshot.
            for (int t = 0; t < body.Landing; t++)
                restored = ScriptedLaunchLanding.Advance(restored,false);
            return restored;
        }
        var phase = air ? FighterLogicState.AirHitstun : body.Guard ? FighterLogicState.Blockstun : FighterLogicState.Hitstun;
        return b with
        {
            SequenceReaction = body,
            LogicState = phase, StunRemainingFrames = air ? 0 : 1,
            MoveId = null, MoveStartedFrame = -1, MoveElapsedFrames = 0, PhaseRemainingFrames = 0,
            HitConfirmFrame = -1, BlockConfirmFrame = -1, LastContactMoveTick = null, ProjectileSpawnMask = 0,
            PositionX = body.OriginX - Units(body.Travel)*(int)b.Facing, PositionY = -Units(body.Height),
            VelocityX = air ? Units(body.Vx)*(int)b.Facing : default, VelocityY = -Units(body.Vy),
            KnockbackFriction = default, CrouchReturnTicks = 0
        };
    }

    private bool IsIncomingCast(BattleState state, FighterState target, int seat)
    {
        var cast = _roster.Fighter(seat).FindMoveById(target.MoveId!);
        if (cast == null || cast.Attacks.Count != 0 || cast.Throws.Count != 0 ||
            cast.Projectiles.Count != 1 || state.Projectiles.Count != 1)
            return false;
        var shot = state.Projectiles[0];
        var definition = cast.Projectiles[0];
        return shot.SourceMoveId == target.MoveId && shot.OwnerFighterId == seat &&
            shot.DefinitionOwner == seat && shot.ReflectionCount == 0 && !shot.IsHelperReturn &&
            definition.ReflectionHelper == null && definition.Interaction?.Reflectable == true &&
            definition.Timeline == null && definition.SpeedX == 10 && definition.SpeedY == FixedPoint.Zero;
    }

    private void StepSequence(BattleState state, FrameInput input, FighterState[] fighters,
        CombatSettlement?[] outcomes, AttackActiveSnapshot[] active, ref IReadOnlyList<AttackContact> contacts)
    {
        for (int seat = 0; seat < 2; seat++)
        {
            if (_roster.Fighter(seat).Sequence is not { } p) continue;
            int other = 1-seat;
            var before = state.Fighter(seat);
            var a = fighters[seat];
            var b = fighters[other];
            if (a.MoveId == p.MoveId && a.MoveStartedFrame == state.Frame)
            {
                if (b.MoveId != null && b.MoveId == _roster.Fighter(other).Sequence?.MoveId ||
                    b.SequenceReaction != null || a.SequenceReaction != null || b.ReflectionHelper != null ||
                    a.MaxModeActive || b.MaxModeActive || a.IsAirborne || state.ThrowLock != null || state.PendingThrow != null)
                    throw new NotSupportedException("Unverified competing sequence or throw.");
                var gap = (b.PositionX - a.PositionX)*(int)a.Facing;
                fighters[seat] = a with { StrikeSequence = new(p.MoveId,state.Frame,seat,gap == 40) };
                continue;
            }
            if (before.StrikeSequence is not { } chain) continue;
            var body = b.SequenceReaction;
            bool executing = before.MoveId == p.MoveId;
            if (!executing && body == null)
            {
                if (a.IsInMove || b.IsInMove)
                    fighters[seat] = a with { StrikeSequence = null };
                continue;
            }
            if (state.SuperPause.IsActive && body != null &&
                state.SuperPause.Frozen(seat) != state.SuperPause.Frozen(other))
                throw new NotSupportedException("Unverified split pause during target reaction.");
            if (state.SuperPause.Frozen(seat) || before.HitstopRemainingFrames > 0) continue;
            if (executing && before.MoveElapsedFrames == 0)
            {
                var gap = (b.PositionX - a.PositionX)*(int)a.Facing;
                if (gap != 40 && gap != 220 && gap != 230 || b.IsAirborne || before.Var9Latch ||
                    state.Fighter(other).LogicState.IsHitReaction() || state.Fighter(other).LogicState == FighterLogicState.Blockstun)
                    throw new NotSupportedException("Unverified sequence follow-through.");
            }
            if (chain.Close && body != null)
            {
                var keys = input.ForPlayer(other);
                var back = a.Facing == Facing.Right ? InputBits.Right : InputBits.Left;
                if (keys != InputBits.None && keys != back && keys != (back | InputBits.Down) ||
                    a.PositionX != before.PositionX || b.Facing == a.Facing)
                    throw new NotSupportedException("Competing input during sequence reaction.");
            }
            if (body != null && (a.Health != before.Health || b.Health != state.Fighter(other).Health ||
                a.PendingReturn != null || b.PendingReturn != null || contacts.Count != 0 || a.IsInMove && !executing))
                throw new NotSupportedException("Conflicting receiver ownership.");

            // actionRun pays the previously registered HitDef. TargetState must
            // change the receiver's collision bank before the projectile pass.
            if (chain.Pending)
            {
                var segment = p.Segments[chain.Segment];
                int kind = chain.Guard ? 1 : 0;
                var (health, applied) = _roster.SettleAttackDamage(seat, other, b.Health, Payload(p, chain));
                b = GrantPower(b with { Health = health },p.Common.Give[kind]);
                a = GrantPower(a,p.Common.Get[kind]);
                outcomes[other] = new CombatSettlement(chain.Guard,applied,1,p.MoveId,chain.StartFrame,
                    0, ContactBox: new AttackContactBox(seat,p.MoveId,
                        SequenceBox(a,p),Blocked:chain.Guard));
                if (segment.Increment) chain = chain with { Count = chain.Count+1 };
                if (segment.Id == p.Redirect.TargetId)
                    body = RedirectTo(p,chain,body!);
            }
            if (body is { Landing: >= 0 })
            {
                // The receiver's own LaunchReaction already advanced in the
                // movement pass. Only maintain the target link and release it.
                body = NextReaction(p,body);
                if (body != null && IsReleased(p,body))
                {
                    if (b.LaunchReaction?.Phase != LaunchReactionPhase.Wakeup)
                        throw new InvalidOperationException("Unexpected wakeup clock.");
                    body = null;
                }
                b = b with { SequenceReaction = body };
            }
            else if (body != null)
            {
                if (body.Borrowed && body.Guard && state.Projectiles.Count != 0)
                    throw new NotSupportedException("Unverified projectile during borrowed guard.");
                body = NextReaction(p,body);
                b = ApplyReaction(b,body,p);
                if (b.PositionX != _stage.ClampX(b.PositionX))
                    throw new NotSupportedException("Unverified stage edge during target motion.");
            }
            if (chain.Contact != 0) chain = chain with { Contact = chain.Contact+1 };
            int next = chain.Segment+1;
            if (executing && next < p.Segments.Count && before.MoveElapsedFrames+1 == Activation(p,next))
            {
                var segment = p.Segments[next];
                chain = chain with { Segment = next };
                var box = SequenceBox(a,p);
                if (next == 0) active[seat] = new(true,p.MoveId);
                bool overlaps = FighterBoxes.GetHurtboxes(b,_roster.Fighter(other)).Any(box.Overlaps);
                if (overlaps != chain.Close || overlaps && (b.IsAirborne || chain.Count != next ||
                    b.PendingReturn != null || contacts.Count != 0 || body?.Borrowed == true))
                    throw new NotSupportedException("Unverified sequence contact.");
                if (overlaps)
                {
                    if (body == null && b.LogicState is not (FighterLogicState.Standing or FighterLogicState.Crouching)
                            && !(b.IsInMove && IsIncomingCast(state,b,other)) ||
                        b.LaunchReaction != null || b.MaxModeActive ||
                        IsMoveInvulnerable(_roster.Fighter(other), b, HitImmunity.Strike))
                        throw new NotSupportedException("Unverified occupied or immune target.");
                    var keys = input.ForPlayer(other);
                    var back = a.Facing == Facing.Right ? InputBits.Right : InputBits.Left;
                    bool guard = (keys & back) != 0;
                    bool low = guard && (keys & InputBits.Down) != 0;
                    if (keys != InputBits.None && keys != back && keys != (back | InputBits.Down) ||
                        next > 0 && (guard != chain.Guard || low != chain.Low) ||
                        guard && state.Projectiles.Count != 0 || b.Facing == a.Facing)
                        throw new NotSupportedException("Mixed guard or projectile response.");
                    contacts = Array.AsReadOnly(new[] { new AttackContact(seat,other,p.MoveId,next) });
                    b = b with { ComboRecord = guard ? ComboState.None :
                        ComboState.AfterHit(b.Combo,seat,b.LogicState.IsHitReaction()) };
                    body = new SequenceReaction(seat,segment.Id,b.PositionX,Guard:guard);
                    b = ApplyReaction(b,body,p);
                    chain = chain with { Contact = 1, Guard = guard, Low = low };
                    a = a with { HitConfirmFrame = guard ? -1 : state.Frame,
                        BlockConfirmFrame = guard ? state.Frame : -1, LastContactMoveTick = a.MoveElapsedFrames };
                }
            }
            if (a.MoveId != chain.MoveId)
                chain = chain with { Contact = 0 };
            fighters[seat] = a with
            {
                StrikeSequence = a.MoveId == chain.MoveId || body != null || chain.Count != 0 ? chain : null,
                Var9Latch = body is { Guard:false, Borrowed:true } || body?.Landing == 0
            };
            fighters[other] = b;
        }
    }
}
