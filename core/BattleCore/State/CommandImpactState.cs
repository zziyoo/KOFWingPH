using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

// Immutable expressions evaluated at the launch site, before the peer's later
// draws. No contact callback may re-read the actor's current var(50).
internal sealed record CommandPayload(int Ratio, int Hit, int Guard, int Get, int Give, int Shake, int GuardShake);

// ProjContact has its own clock. It does not set MoveHit on the firing root.
// A spent slot still exists. The original animNo is distinct from the action
// installed on the first removal update.
internal sealed record CommandReceipt(int Owner, int Target, int Id, int Frame, int Time,
    int Type, int Spark, int Action, int Velocity);

internal sealed record CommandReaction(int Frame, bool Shot, int Damage, int Get, int Give,
    int Shake, int HitTime, bool Pending, FixedPoint Speed)
{
    internal int Animation => Shot ? 5012 : 5010;
    internal int Stun => Shake + HitTime + (Shake == 0 ? 2 : 1);

    // The incoming impulse belongs to common 5001, after the shaking body.
    // Use Q16 for world motion. The original's multiplicative damping differs
    // from the ordinary Core jab's constant deceleration.
    internal CommandReaction? Tick(out FixedPoint distance, bool stationary = false)
    {
        distance = default;
        if (HitTime < 0) return null;
        int shake = Math.Max(0, Shake - 1);
        FixedPoint speed = Speed;
        if (Shake == 0 && !stationary)
        {
            if (Shot) throw new NotSupportedException("Unproved projectile recoil.");
            distance = Speed == 0 ? FixedPoint.FromFraction(500, 85) : Speed;
            if (HitTime <= 0) distance = distance * 60 / 100;
            speed = distance * 85 / 100;
            if (speed < 1) speed = 0;
        }
        return this with { Pending = false, Shake = shake, Speed = speed,
            HitTime = shake == 0 ? HitTime - 1 : HitTime };
    }
}

internal sealed record CommandImpactState(CommandImpactRandom Random, int Passive,
    CommandPayload? Payload, CommandReaction? Reaction, CommandReceipt? Receipt)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CommandBranchState? Branch { get; init; }

    internal const int Opening = 29 + 356;
    private const int Jab = Opening + 8 + 6;
    private const int Enter = Opening + 8 + 20 + SourceCommandState.Hitstop + 1;
    private const int Launch = Enter + 13;
    private const int Hit = Launch + CommandLaunchState.Limit;

    // This reconstruction is admission only. The live pass uses actual
    // contact arbitration, signed box motion and the live shared cursor.
    internal void Validate(BattleState battle, RootReversalState root)
    {
        if (Branch != null) { Branch.Validate(battle, root, this); return; }
        var cmd = root.SourceCommands!;
        int seat = root.Seat, frame = battle.Frame - 1;
        var owner = battle.Fighter(seat);
        var peer = battle.Fighter(1-seat);
        var target = peer.RootReversal;
        if (Random == null || frame < 0 || frame > Hit + 1 || cmd.LaunchHold != null ||
            battle.ScriptedPause != default || battle.SuperPause != default || battle.Round.IsFinished ||
            target == null || target.SourceCommands != null || target.CommandHelpers != null ||
            target.CodeOwner != 1-seat || target.AnimationOwner != 1-seat || target.Contact != RootContact.Fresh ||
            target.Pose != RootPose.Standing || target.HitPauseJumpIndex != -1 || owner.IsAirborne ||
            owner.MaxModeRemainingFrames != 0 || peer.MaxModeRemainingFrames != 0 ||
            owner.VelocityX != 0 || peer.VelocityX != 0 || peer.GroundReaction != default ||
            peer.GroundGuardCrouching != null || owner.GroundGuardCrouching != null ||
            root.Number != 200 && owner.LogicState != FighterLogicState.Standing ||
            peer.IsInMove || peer.IsAirborne || owner.Facing != (seat == 0 ? Facing.Right : Facing.Left) ||
            peer.Facing == owner.Facing || owner.PositionX != (seat == 0 ? -60 : 20) ||
            owner.PositionY != 0 || peer.PositionY != 0 || peer.HitstopRemainingFrames != 0 ||
            owner.Health != 1000 || owner.MaxHealth != 1000 || peer.MaxHealth != 1200)
            throw new ArgumentException("Invalid human command impact domain.");
        Random.Validate(battle, root);

        int gauge = 0, passive = 0;
        for (int i = Opening; i <= frame; ++i)
        {
            passive = CommandImpactPlan.Passive(i, i > Jab && i <= Jab + SourceCommandState.Hitstop);
            gauge += passive;
        }
        int life = 1200, given = 0;
        FixedPoint x = seat == 0 ? 20 : -60;
        CommandReaction? reaction = null;
        if (frame >= Jab)
        {
            reaction = CommandImpactPlan.Jab(Jab, CommandImpactRandom.RatioAt(seat, Jab));
            if (frame > Jab)
            {
                gauge += reaction.Get;
                given += reaction.Give;
                life -= reaction.Damage;
            }
            for (int i = Jab; i < frame && reaction != null; ++i)
            {
                reaction = reaction.Tick(out var dx);
                x += dx * (int)owner.Facing;
            }
        }
        var payload = frame < Launch ? null : CommandImpactPlan.Latch(CommandImpactRandom.RatioAt(seat, Launch));
        CommandReceipt? receipt = null;
        if (frame >= Hit)
        {
            receipt = new(seat, 1-seat, 1100, Hit, frame-Hit, 0, 8003, frame == Hit ? 8110 : 8111, frame == Hit ? 4 : 0);
            reaction = CommandImpactPlan.Shot(Hit, payload!);
            if (frame > Hit)
            {
                gauge += reaction.Get;
                given += reaction.Give;
                life -= reaction.Damage;
                reaction = reaction.Tick(out _);
            }
        }
        // A signed Hit on the sole jab survives ten stopped ticks. The
        // recovery exit clears its active age one tick before 1100. The
        // projectile has a separate receipt and cannot refresh MoveHit.
        int age = frame >= Enter - 1 ? 0 : 1 + Math.Max(0, frame - Jab - SourceCommandState.Hitstop);
        var contact = frame < Jab ? RootContact.Fresh :
            new RootContact(RootContactKind.Hit, Jab, frame == Jab ? -1 : age, age);
        if (owner.Power != gauge || peer.Power != given || peer.Health != life || peer.PositionX != x ||
            Passive != passive || Reaction != reaction || Payload != payload || Receipt != receipt ||
            owner.HitstopRemainingFrames != (frame < Jab ? 0 : Math.Max(0, Jab + SourceCommandState.Hitstop - frame)) ||
            root.Contact != contact || owner.BlockConfirmFrame != -1 ||
            owner.HitConfirmFrame != (frame >= Jab && frame < Enter - 1 ? Jab : -1) ||
            cmd.LastRecognitionFrame != (frame < Opening + 18 ? -1 : Opening + 18) ||
            (frame >= Enter) != (root.Number == 1100) || frame >= Enter && root.Time != frame - Enter + 1 ||
            (frame >= Launch ? cmd.Launch?.Projectile?.Born != Launch : cmd.Launch != null))
            throw new ArgumentException("Inconsistent projectile history, launch expression or deferred ledger.");

        if (reaction == null)
        {
            if (peer.LogicState != FighterLogicState.Standing || !target.Ctrl || target.Number != 0 ||
                target.Animation != 0 || target.AnimationTime != target.Time ||
                (frame > Jab ? target.Time != Random.PeerTime || target.Previous != 5001 : target.Time != frame + 1))
                throw new ArgumentException("Unexpected opponent before first contact.");
            return;
        }
        int elapsed = frame - reaction.Frame;
        bool slide = !reaction.Shot && elapsed > 11;
        int time = slide ? elapsed - 11 : elapsed;
        if (peer.LogicState != FighterLogicState.Hitstun || peer.StunRemainingFrames != reaction.Stun ||
            peer.Combo.Count != 1 || peer.Combo.AttackerId != seat || target.Ctrl ||
            target.Number != (slide ? 5001 : 5000) || target.Previous != (slide ? 5000 : 0) ||
            target.Time != time || target.Pending != reaction.Pending ||
            target.Animation != (reaction.Pending ? 0 : reaction.Animation) ||
            !reaction.Pending && target.AnimationTime != (slide ? time : 1) ||
            reaction.Pending && target.AnimationTime != (reaction.Shot ? 24 : Jab + 1))
            throw new ArgumentException("Invalid deferred receiver, shake or common clock.");
    }
}
