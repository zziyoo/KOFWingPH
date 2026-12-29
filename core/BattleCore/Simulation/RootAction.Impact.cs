using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

internal sealed partial class RootAction
{
    private readonly CommandReaction? _received;
    internal CommandReaction? PaidShot { get; private set; }

    // Pending 5000 retains the old animation through the collision tick. The
    // common body restarts the reaction while shaking, even on its exit to
    // 5001, which then inherits that animation. Neither body is HitPause.
    private void ReceiveBody(CommandReaction reaction)
    {
        if (_paused || _hitPause || !Owned) throw new NotSupportedException("Unproved stopped receiver.");
        if (_opponent == CommandBranch.Training)
        {
            if (_s.Pending) Initialize(false, 0, false);
            BodyCall();
            if (reaction.HitTime < 0) SwitchPeer(0, 0, true);
            _s = _s with { Time = _s.Time + 1 };
            return;
        }
        if (_s.Number == 150 && reaction is { Shot: true, Pending: true } && SourceGuard)
        {
            Initialize(false, 150, false);
            BodyCall();
            _s = _s with { Time = 1 };
            return;
        }
        if (_s.Number == 5000)
        {
            if (_s.Pending) Initialize(false, null, false);
            BodyCall();
            _s = _s with { Animation = _opponent == CommandBranch.Near && !reaction.Shot ? 5000 : reaction.Animation, AnimationTime = 0 };
            if (reaction.Shake == 0)
            {
                Select(_seat, 5001, null);
                Initialize(false, null, false);
            }
        }
        if (_s.Number == 5001)
        {
            BodyCall();
            if (_opponent == CommandBranch.Near && _s.Animation == 5000 && _s.AnimationTime == 8)
                _s = _s with { Animation = 5005, AnimationTime = 0 };
            if (reaction.HitTime < 0)
            {
                SwitchPeer(0, 0, true);
                if (SourceGuard) SwitchPeer(120, 120, true);
            }
        }
        _s = _s with { Time = _s.Time + 1 };
    }

    // The passive increment is a root -2 operation. The delayed additions
    // from mhv/ghv are applied only after the next actions, before collision.
    internal void Passive(FighterState[] fighters)
    {
        if (_s.SourceCommands?.Impact is not { Passive: > 0 } live) return;
        var f = fighters[_seat];
        fighters[_seat] = f with { Power = checked(f.Power + live.Passive) };
        _path.Add("power:passive");
    }

    internal void AfterAction(FighterState[] fighters, RootAction other)
    {
        if (!_hitPause && !_paused && _s.SourceCommands is { Impact: { Branch: { Wall: true } lane } push } source &&
            lane.CornerSpeed > 0)
        {
            var shooter = fighters[_seat];
            int sign = (int)shooter.Facing;
            if (push.Reaction is not { Shot: false } || fighters[1-_seat].PositionX != 145 * sign)
                throw new NotSupportedException("Unproved corner target or displacement.");
            fighters[_seat] = shooter with { PositionX = shooter.PositionX - lane.CornerSpeed * sign };
            _s = _s with { SourceCommands = source with { Impact = push with {
                Branch = lane with { CornerSpeed = CommandBranchState.Dampen(lane.CornerSpeed) }
            } } };
            _path.Add("corner:205");
        }
        if (_s.SourceCommands?.Impact?.Reaction is { Pending: true } credit)
        {
            var actor = fighters[_seat];
            fighters[_seat] = actor with { Power = checked(actor.Power + credit.Get) };
            _path.Add("power:owner");
        }
        if (_received is not {} reaction) return;
        var cmd = other._s.SourceCommands!;
        var live = cmd.Impact!;
        var target = fighters[_seat];
        if (reaction.Pending)
        {
            if (_frame != reaction.Frame + 1 || target.Health <= reaction.Damage)
                throw new NotSupportedException("Missed queue or unproved KO.");
            var payment = _plan.Roster.SettleAttackDamage(other._seat, _seat, target.Health, reaction.Damage);
            if (payment.AppliedDamage != reaction.Damage)
                throw new NotSupportedException("Unproved change to delayed command damage.");
            target = target with { Health = payment.HealthAfter };
            _path.Add("damage:peer");
        }
        var next = reaction.Tick(out var distance, _opponent == CommandBranch.Training);
        if (reaction.Shake > 0) _path.Add("shake:peer");
        if (reaction.Pending)
        {
            target = target with { Power = checked(target.Power + reaction.Give) };
            _path.Add("power:peer");
            if (reaction.Shot)
            {
                other.PaidShot = reaction;
                other.PaidGuard = live.Receipt!.Type == 1;
            }
        }
        var x = target.PositionX - distance * (int)target.Facing;
        if (live.Branch is { Wall: true }) x = x > 145 ? 145 : x < -145 ? -145 : x;
        fighters[_seat] = target with { PositionX = x };
        other._s = other._s with { SourceCommands = cmd with { Impact = live with { Reaction = next } } };
    }

    private void Retire(CommandLaunchState launch, SourceCommandState cmd, CommandImpactState live)
    {
        if (live.Receipt is not { Time: 0 } hit || launch.Projectile.RemainingHits != 0 || PaidShot == null)
            throw new NotSupportedException("Unproved projectile disposal.");
        // The ordinary D12 wire already records the spent 8110 slot in
        // its receipt. Do not add a branch or a draw clock to that wire.
        var spent = live.Branch == null ? CommandProjectileTail.Flying.Contact() : live.Branch.Tail;
        if (spent is not { Status: 1, Action: 8110 } || hit.Action != spent.Action)
            throw new NotSupportedException("Missing contact before projectile retirement.");
        var retired = spent.Advance(launch, out var moved);
        _s = _s with { SourceCommands = cmd with {
            Launch = moved,
            Impact = live with {
                Receipt = hit with { Time = 1, Action = retired.Action, Velocity = 0 },
                Branch = live.Branch == null ? null : live.Branch with { Tail = retired }
            }
        } };
        _path.Add("projectile:retire");
    }

    // Only after ordinary root arbitration. A projectile has its own
    // ProjContact register. It never overwrites the root's MoveHit history.
    internal void CommitImpact(FighterState[] fighters, RootAction other, bool melee)
    {
        var owner = fighters[_seat];
        var root = owner.RootReversal!;
        if (root.SourceCommands is not { Impact: {} live } cmd) return;
        var target = fighters[1-_seat];
        bool shot = _launchCheck is { Overlap: true };
        if (!melee && !shot) return;
        bool guarding = shot && other.SourceGuard && target.RootReversal is { Number: 130, Animation: 130 };
        if (shot && (live.Branch?.Guard ?? false) != guarding)
            throw new NotSupportedException("Guard did not reach the active header.");
        if (melee && shot || live.Reaction != null || live.Receipt != null ||
            target.RootReversal is not { Pending: false, Pose: RootPose.Standing } ||
            target.RootReversal.Number != (guarding ? 130 : 0) ||
            target.HitstopRemainingFrames != 0 || target.IsAirborne || target.IsInMove)
            throw new NotSupportedException("Competing contact or ineligible receiver.");
        CommandReaction reaction;
        if (shot)
        {
            if (cmd.Launch?.Projectile is not { RemainingHits: 0 } p || p.Owner != _seat || live.Payload == null ||
                target.LogicState != FighterLogicState.Standing || !target.RootReversal.Ctrl)
                throw new NotSupportedException("No eligible neutral overlap.");
            reaction = guarding ? CommandImpactPlan.Block(_frame, live.Payload) : CommandImpactPlan.Shot(_frame, live.Payload);
            int spark = guarding ? 8052 : 8003;
            _path.Add("projectile:queue");
            _path.Add($"spark:{spark}");
            live = live with { Receipt = new(_seat, target.Id, p.Id, _frame, 0, guarding ? 1 : 0, spark, p.Animation, 4) };
            target = target with { LogicState = guarding ? FighterLogicState.Blockstun : FighterLogicState.Hitstun,
                StunRemainingFrames = reaction.Stun, LogicStateTicks = 0,
                ComboRecord = guarding ? ComboState.None : ComboState.AfterHit(target.Combo, _seat, false) };
        }
        else
        {
            bool close = live.Branch?.Kind == CommandBranch.Near;
            if (!Own.SourceBirth!.Launch!.JabOverlaps(owner, target, live.Branch?.Kind) ||
                root.Number != (close ? 205 : 200) || root.Time != (close ? 4 : 7) || root.Contact.MoveHit != 1 ||
                target.LogicState != FighterLogicState.Hitstun || owner.HitstopRemainingFrames != 10)
                throw new NotSupportedException("Unproved jab timing, outcome or stop.");
            reaction = CommandImpactPlan.Jab(_frame, live.Random.V50);
            if (live.Branch is { Wall: true } wall)
                live = live with { Branch = wall with { CornerSpeed = CommandBranchState.Impulse } };
        }
        other._s = target.RootReversal;
        other.Select(target.Id, guarding ? 150 : 5000, null);
        fighters[target.Id] = target with { RootReversal = other._s };
        fighters[_seat] = owner with { RootReversal = root with {
            SourceCommands = cmd with { Impact = live with { Reaction = reaction } }
        } };
    }
}
