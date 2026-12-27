using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.State;

// Super is null until an actual request, false for Pause, true for SuperPause.
// This reconstructs permitted post-step invariants. No field from this check
// is fed back into movement, input recognition, arbitration or the live RNG.
internal sealed record CommandBranchState(CommandBranch Kind, bool Guard, bool? Super, CommandProjectileTail? Tail)
{
    public bool Wall { get; init; }
    public FixedPoint CornerSpeed { get; init; }

    // 205 ground.cornerpush.veloff = -5.5 / .7. The two exact-wall
    // controls are already clamped. No partial gap or camera scroll here.
    internal static FixedPoint Impulse => FixedPoint.FromFraction(55,7);
    internal static FixedPoint Dampen(FixedPoint speed) => speed * 7 / 10 < 1 ? 0 : speed * 7 / 10;

    internal void Validate(BattleState battle, RootReversalState root, CommandImpactState live)
    {
        const int opening = CommandImpactState.Opening;
        int frame = battle.Frame - 1, seat = root.Seat, t = frame - opening;
        var cmd = root.SourceCommands!;
        var owner = battle.Fighter(seat);
        var peer = battle.Fighter(1-seat);
        bool near = Kind == CommandBranch.Near, training = Kind == CommandBranch.Training;
        int peerHp = training ? 1800 : 1200;
        int right = near ? -10 : 20, sign = seat == 0 ? 1 : -1;
        int jab = near ? 11 : 14, enter = near ? jab + SourceCommandState.Hitstop + 1 : 39;
        int spent = Super.HasValue ? Math.Clamp(t-51, 0, 7) : 0;
        int held = Super.HasValue ? 7 - spent : 0;
        int born = enter + 13 + (Super.HasValue ? 7 : 0);
        int hit = near ? born : training ? born + 1 : int.MaxValue;
        FixedPoint start = Wall ? 95 * sign : seat == 0 ? -60 : right;
        FixedPoint push = Wall && t >= jab ? Impulse : 0;
        for (int tick = jab + 1 + SourceCommandState.Hitstop; tick <= t && push > 0; tick++)
        {
            start -= push * sign;
            push = Dampen(push);
        }
        if (Wall && !near || CornerSpeed != push || !Enum.IsDefined(Kind) || battle.Round.IsFinished || Guard && (!near || t < jab + 22) ||
            Super != null && (!training || t < 51) || peer.RootReversal is not {} b ||
            b.CodeOwner != 1-seat || b.AnimationOwner != 1-seat || b.Contact != RootContact.Fresh ||
            b.SourceCommands != null || b.CommandHelpers != null || b.HitPauseJumpIndex != -1 ||
            owner.Health != 1000 || owner.MaxHealth != 1000 || peer.MaxHealth != peerHp ||
            owner.MaxModeRemainingFrames != 0 || peer.MaxModeRemainingFrames != 0 ||
            owner.PositionX != start || owner.PositionY != 0 || owner.IsAirborne ||
            owner.VelocityX != 0 || peer.VelocityX != 0 || (int)owner.Facing != sign || (int)peer.Facing != -sign ||
            peer.IsInMove || peer.HitstopRemainingFrames != 0 || peer.GroundReaction != default ||
            root.Pose != RootPose.Standing || root.Contact.Frame != (t < jab ? -1 : opening + jab) ||
            owner.HitstopRemainingFrames != (t < jab ? 0 : Math.Max(0, jab + 10 - t)) ||
            cmd.LastRecognitionFrame != (t < 18 ? -1 : opening + 18))
            throw new ArgumentException($"Invalid command pair, opening or contact history t{t} x={owner.PositionX}/{peer.PositionX} jab={root.Contact.Frame} pause={owner.HitstopRemainingFrames} command={cmd.LastRecognitionFrame}.");
        if (cmd.LaunchHold != (spent == 0 ? null : new CommandLaunchHold(Super!.Value, spent)) ||
            battle.SuperPause != (held > 0 && Super == true ? new SuperPauseState(1-seat,held,0) { EndCommandBufferFrames = 2 } : default) ||
            battle.ScriptedPause != (held > 0 && Super == false ? new ScriptedPauseState(seat == 1 ? held : 0,seat == 0 ? held : 0,true) : default))
            throw new ArgumentException("Invalid measured freeze, owner or quota.");

        CommandImpactRandom At(int tick) => CommandImpactRandom.RebuildBranch(Kind, seat, opening + tick, Guard, Super != null);
        if (live.Random != At(t)) throw new ArgumentException("Changed shared cursor or peer clock.");
        bool punching = t >= 8 && t < (near ? enter : enter - 1);
        int punch = near ? 205 : 200;
        int expected = t >= enter ? 1100 : punching ? punch : 0;
        int time = t >= enter ? t-enter+1-spent : punching ? t-7-Math.Clamp(t-jab,0,10) : t < 8 ? frame+1 : 1;
        var contact = t < jab ? RootContact.Fresh :
            new RootContact(RootContactKind.Hit, jab + opening, t == jab ? -1 :
                punching ? 1 + Math.Max(0,t-jab-10) : 0, punching ? 1 + Math.Max(0,t-jab-10) : 0);
        if (root.Number != expected || root.Animation != expected || root.Time != time || root.AnimationTime != time ||
            owner.BlockConfirmFrame != -1 || owner.HitConfirmFrame != (punching && t >= jab ? opening + jab : -1) ||
            root.Contact != contact || root.Ctrl != (expected == 0) ||
            root.Previous != (t < 8 ? -1 : punching ? 0 : t < enter || near ? punch : 0) ||
            !punching && owner.LogicState != FighterLogicState.Standing)
            throw new ArgumentException("Inconsistent source punch, cancellation or launch clock.");
        if (t >= 18)
        {
            int timer = t <= 28 ? (t-17)%11 : Math.Min(10,t-28);
            if (cmd.Parent(seat) != (t == 28 || t >= 39 ? 0 : 30) ||
                cmd.Objects.Instances.Count != 2 ||
                cmd.Objects.Instances[0].Execution.Variables.GetValueOrDefault("var(2)") != (t >= 39 ? 0 : timer) ||
                cmd.Objects.Instances[1].Execution.Variables.GetValueOrDefault("var(2)") != timer)
                throw new ArgumentException("Lost ordered parent writes or local timeout.");
        }

        int gauge = 0, passive = 0, life = peerHp, received = 0;
        for (int i=0; i<=t; ++i)
        {
            passive = CommandImpactPlan.Passive(opening+i, i > jab && i <= jab+10 || Super != null && i is >= 52 and < 59);
            gauge += passive;
        }
        FixedPoint x = Wall ? 145 * sign : seat == 0 ? right : -60;
        CommandReaction? reaction = null;
        if (t >= jab)
        {
            reaction = CommandImpactPlan.Jab(opening+jab, At(jab).V50);
            if (t > jab)
            {
                gauge += reaction.Get;
                received += reaction.Give;
                life -= reaction.Damage;
            }
            for (int i=jab; i<t && reaction != null; ++i)
            {
                reaction = reaction.Tick(out var dx, training);
                if (!Wall) x += dx * sign;
            }
        }
        CommandPayload? payload = null;
        CommandReceipt? receipt = null;
        CommandLaunchState? flight = null;
        CommandProjectileTail? slot = null;
        if (t >= born)
        {
            int age = t-born+1;
            payload = CommandImpactPlan.Latch(At(born).V50);
            var p = new LaunchProjectile(seat,opening+born,owner.Facing,1100,8110,
                owner.PositionX + (60+4*(Math.Min(t,hit)-born+1))*sign,1,10,t >= hit ? 0 : 1);
            flight = new(p,new(seat,0,8109,owner.PositionX,3,27*sign,4,5,true),age,x);
            slot = CommandProjectileTail.Flying;
            if (t >= hit)
            {
                bool paid = t > hit;
                receipt = new(seat,1-seat,1100,opening+hit,t-hit,Guard ? 1 : 0,Guard ? 8052 : 8003,
                    paid ? 8111 : 8110,paid ? 0 : 4);
                slot = new(1,receipt.Action,0,false);
                reaction = Guard ? CommandImpactPlan.Block(opening+hit,payload) : CommandImpactPlan.Shot(opening+hit,payload);
                if (paid)
                {
                    gauge += reaction.Get;
                    received += reaction.Give;
                    life -= reaction.Damage;
                    reaction = reaction.Tick(out _, training);
                }
            }
        }
        if (live.Payload != payload || live.Reaction != reaction || live.Receipt != receipt || cmd.Launch != flight ||
            Tail != slot || live.Passive != passive || owner.Power != gauge || peer.Power != received ||
            peer.Health != life || peer.PositionX != x)
            throw new ArgumentException("Invalid first-hit latch, payment, slot or recoil.");
        ValidatePeer(t,jab,b,peer,live.Random,reaction,training,near);
    }

    private void ValidatePeer(int t, int jab, RootReversalState b, FighterState peer, CommandImpactRandom rng,
        CommandReaction? reaction, bool training, bool near)
    {
        int elapsed = t-jab;
        bool pending = reaction?.Pending == true, blocked = Guard && reaction?.Shot == true;
        int number = elapsed < 0 ? 0 : pending ? blocked ? 150 : 5000 : rng.PeerState;
        int time = elapsed < 0 ? CommandImpactState.Opening+t+1 : pending ? 0 : rng.PeerTime;
        int previous = elapsed < 0 ? -1 : pending ? rng.PeerState : number switch {
            0 => training ? 5000 : 5001, 5001 => 5000, 50 => 40, 150 => 130, _ => 0
        };
        int action = pending ? rng.PeerState : number switch {
            5000 when training => 0, 5000 when reaction?.Shot == true => 5012,
            5001 when near && time > 8 => 5005, 5000 or 5001 => near ? 5000 : 5010,
            50 => 41, _ => number
        };
        int clock = pending ? reaction!.Shot ? rng.PeerTime : CommandImpactState.Opening+jab+1 :
            action is 5010 or 5000 && number == 5000 ? 1 : action == 5005 ? time-8 : time;
        bool jump = number == 50;
        FixedPoint gravity = FixedPoint.FromFraction(46,100), launch = FixedPoint.FromFraction(83,10);
        var logic = reaction != null ? blocked ? FighterLogicState.Blockstun : FighterLogicState.Hitstun :
            jump ? FighterLogicState.Airborne : number == 40 ? FighterLogicState.PreJump : FighterLogicState.Standing;
        if (b.Number != number || b.Previous != previous || b.Time != time || b.Pending != pending ||
            b.Animation != action || b.AnimationTime != clock || b.Ctrl != (number is 0 or 120 or 50) ||
            b.Pose != (jump ? RootPose.Air : RootPose.Standing) || peer.LogicState != logic ||
            peer.PositionY != (jump ? launch*time-gravity*(time*(time-1)/2) : 0) ||
            peer.VelocityY != (jump ? launch-gravity*time : 0) ||
            peer.JumpKind != (jump ? JumpKind.HighJump : JumpKind.None) ||
            peer.StunRemainingFrames != (reaction?.Stun ?? 0) ||
            peer.Combo.Count != (reaction == null || blocked ? 0 : 1) ||
            peer.Combo.IsActive && peer.Combo.AttackerId != 1-peer.Id ||
            number == 40 && peer.PhaseRemainingFrames != 4-time ||
            peer.JumpHyper || peer.PreJumpBufferedHorizontal != null ||
            peer.UpHeldLastFrame != (Kind == CommandBranch.Jump && t is >= 40 and <= 47) ||
            training && t == 51 && peer.RecognitionState.HeldAttacks !=
                (Super == null ? InputBits.None : Super.Value ? InputBits.HeavyKick : InputBits.LightKick))
            throw new ArgumentException("Inconsistent peer body, control, shake or trajectory.");
    }
}
