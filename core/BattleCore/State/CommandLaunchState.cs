using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

// An isolated flight. The optional impact lane keeps the spent slot through
// the first update of its removal action. It never enters the ordinary projectile pool.
internal sealed record LaunchProjectile(int Owner, int Born, Facing Facing, int Id, int Animation,
    FixedPoint X, int Y, int Priority, int RemainingHits);
internal readonly record struct CommandLaunchCheck(int Target, FixedPoint X, bool Overlap);
internal sealed record LaunchEffect(int Owner, int Id, int Animation, FixedPoint X, int Y, int OffsetX, int OffsetY,
    int Priority, bool OwnPal);
internal sealed record CommandLaunchState(LaunchProjectile Projectile, LaunchEffect Effect, int Age,
    FixedPoint? CheckedPeerX)
{
    internal const int Limit = 7;
    internal void Validate(BattleState battle, RootReversalState root)
    {
        var actor = battle.Fighter(root.Seat);
        var peer = battle.Fighter(1-root.Seat);
        int sign = (int)actor.Facing;
        bool spent = root.SourceCommands?.Impact?.Receipt != null;
        if (Projectile is not { Id: 1100, Animation: 8110, Priority: 10, Y: 1 } p ||
            Effect is not { Id: 0, Animation: 8109, Priority: 5, Y: 3, OffsetY: 4, OwnPal: true } e ||
            (spent ? p.RemainingHits != 0 || Age is not (8 or 9) : p.RemainingHits != 1 || Age is < 1 or > Limit) ||
            p.Born != battle.Frame - Age || p.Born < 0 ||
            root.Number != 1100 || root.Time != 13 + Age || root.Ctrl || root.Pending ||
            actor.Health == 0 || actor.PositionY != 0 || actor.HitstopRemainingFrames != 0 ||
            (!spent && (peer.LogicState != FighterLogicState.Standing || peer.RootReversal is not { Number: 0, Ctrl: true })) ||
            peer.IsInMove || peer.IsAirborne || peer.Health == 0 || peer.HitstopRemainingFrames != 0 ||
            peer.PositionY != 0 || peer.Facing == actor.Facing || CheckedPeerX != peer.PositionX ||
            !Enum.IsDefined(actor.Facing) || !Enum.IsDefined(peer.Facing) ||
            (peer.PositionX - actor.PositionX) * sign <= 0 ||
            p.Owner != root.Seat || e.Owner != root.Seat || actor.Facing != p.Facing ||
            e.X != actor.PositionX || e.OffsetX != 27 * sign || p.X != actor.PositionX + (60 + 4 * Math.Min(Age, Limit + 1)) * sign)
            throw new ArgumentException("Invalid launch owner, frame, animation or trajectory.");
    }
}

internal sealed record CommandLaunchHold(bool Super, int Spent)
{
    internal void Validate(BattleState battle, RootReversalState root)
    {
        if (root.Number != 1100 || root.Time < 13 || Spent is < 1 or > 7 ||
            Spent < 7 && root.Time != 13 ||
            (Super ? battle.ScriptedPause.IsActive || battle.SuperPause.RemainingFrames != 7 - Spent
                : battle.SuperPause.IsActive || battle.ScriptedPause.ForSeat(1-root.Seat) != 7 - Spent ||
                  battle.ScriptedPause.IsActive != (Spent < 7)))
            throw new ArgumentException("Invalid suspension at the launch boundary.");
    }
}
