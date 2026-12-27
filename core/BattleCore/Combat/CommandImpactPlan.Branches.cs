using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

// Internal capabilities only. Guard and freeze are live input choices, never
// fixture outputs. Existing parent-only installations do not opt in.
internal enum CommandBranch { Near, Training, Jump }

internal sealed partial class CommandImpactPlan
{
    internal CommandBranch? Branch { get; }

    internal void RequireBodies(FighterDefinition actor, FighterDefinition peer)
    {
        if (Branch == null) return;
        int width = Branch == CommandBranch.Training ? 12 : 18;
        if (actor.GroundBodyWidths is not {} a || a.Front != 15 || a.Back != 16 ||
            peer.GroundBodyWidths is not {} b || b.Front != width || b.Back != width ||
            Branch == CommandBranch.Jump && (peer.Movement.PreJumpFrames != 3 ||
            peer.Movement.HighJumpInitialVelocity != FixedPoint.FromFraction(83,10) ||
            peer.Movement.JumpGravity != FixedPoint.FromFraction(46,100) || !peer.Movement.VelocityBeforeGravity))
            throw new NotSupportedException("Unverified body distance or jump integral.");
    }

    private static void RequireBranch(BattleState battle, int seat, CommandBranch branch)
    {
        if (battle.Round.IsFinished || branch != CommandBranch.Training &&
            (battle.SuperPause != default || battle.ScriptedPause != default))
            throw new NotSupportedException("Unproved pause or terminal round.");
        if (battle.Frame != 0) return;
        int hp = branch == CommandBranch.Training ? 1800 : 1200;
        bool wall = branch == CommandBranch.Near && battle.Fighter(1-seat).PositionX == (seat == 0 ? 145 : -145);
        int left = wall ? (seat == 0 ? 95 : -145) : -60;
        int x = wall ? (seat == 0 ? 145 : -95) : branch == CommandBranch.Near ? -10 : 20;
        if (battle.Fighter(0) != FighterState.Create(0, seat == 0 ? 1000 : hp, left, Facing.Right) ||
            battle.Fighter(1) != FighterState.Create(1, seat == 1 ? 1000 : hp, x, Facing.Left))
            throw new NotSupportedException("Unverified first-hit opening, life or board geometry.");
    }

    private static CommandImpactState BeginBranch(BattleState state, FrameInput input, int seat, int phase,
        CommandBranch branch)
    {
        int t = state.Frame - CommandImpactState.Opening;
        var actor = state.Fighter(seat);
        var peer = state.Fighter(1-seat);
        var prior = actor.RootReversal?.SourceCommands?.Impact;
        var lane = prior?.Branch ?? new CommandBranchState(branch, false, null, null) {
            Wall = branch == CommandBranch.Near && peer.PositionX == 145 * (int)actor.Facing
        };
        var key = input.ForPlayer(1-seat);
        var back = peer.Facing == Facing.Left ? InputBits.Right : InputBits.Left;
        if (lane.Kind != branch || prior?.Receipt is { Time: > 0 } || t > 60 &&
            !(t == 61 && branch == CommandBranch.Training && lane.Super.HasValue && prior?.Receipt?.Time == 0))
            throw new NotSupportedException("Beyond the verified first settlement.");
        if (branch == CommandBranch.Near && t == 33 && key == back)
            lane = lane with { Guard = true };
        if (branch == CommandBranch.Training && t == 51 && key is InputBits.LightKick or InputBits.HeavyKick)
            lane = lane with { Super = key == InputBits.HeavyKick };

        var allowed = t switch {
            15 when branch != CommandBranch.Training => InputBits.HeavyKick,
            >= 33 when lane.Guard => back,
            51 when lane.Super is bool super => super ? InputBits.HeavyKick : InputBits.LightKick,
            >= 40 and <= 47 when branch == CommandBranch.Jump => InputBits.Up,
            _ => InputBits.None
        };
        if (key != allowed) throw new NotSupportedException("Unproved peer movement, guard or stop input.");
        // The checked rosters carry only one of the two punches. At the real
        // selection edge require precisely the bank allowed by P2BodyDist X.
        if (input.ForPlayer(seat) == InputBits.LightPunch && actor.RootReversal is { Ctrl: true })
        {
            var gap = (peer.PositionX - actor.PositionX) * (int)actor.Facing;
            int width = 15 + (branch == CommandBranch.Training ? 12 : 18);
            if ((gap - width < 23) != (branch == CommandBranch.Near))
                throw new NotSupportedException("Wrong punch range.");
        }
        var random = CommandImpactRandom.BeginBranch(state, input, seat, phase, prior?.Random, branch);
        return new(random, Passive(state.Frame, actor.HitstopRemainingFrames > 0),
            prior?.Payload, prior?.Reaction, prior?.Receipt) { Branch = lane };
    }

    internal static CommandReaction Block(int frame, CommandPayload p) =>
        new(frame, true, p.Guard, p.Get, p.Give, p.GuardShake, 17 + 1, true, default);
}
