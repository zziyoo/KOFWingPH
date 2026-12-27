using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

internal sealed partial class RootAction
{
    private CommandBranch? _opponent;
    internal bool PaidGuard { get; private set; }
    internal bool SourceGuard { get; private set; }
    internal int StopBuffer { get; private set; }

    private void ObservePeer(BattleState battle, InputBits bits)
    {
        _opponent = _plan.Bank(1-_seat).SourceBirth?.Impact?.Branch;
        if (_opponent == null) return;
        var actor = battle.Fighter(_seat);
        if (_opponent == CommandBranch.Near)
        {
            SourceGuard = DirectionResolver.Resolve(bits, actor.Facing).Back &&
                battle.Fighter(1-_seat).RootReversal is { Number: 1100, CodeOwner: var owner } && owner != _seat &&
                (battle.Fighter(owner).PositionX - actor.PositionX) * (int)actor.Facing < 150;
        }
        // Authored peer.cmd -1, two one-key edges. Fresh press, no movetime.
        // The opening gate independently limits these to the measured pose.
        if (_opponent == CommandBranch.Training &&
            bits is InputBits.LightKick or InputBits.HeavyKick && (bits & actor.RecognitionState.HeldAttacks) == 0)
        {
            if (!_s.Ctrl || _s.Number != 0 || !Owned || _hitPause)
                throw new NotSupportedException("Unproved stop issuer.");
            bool super = bits == InputBits.HeavyKick;
            Freeze = new(super ? 2 : 1, bits, 7, super);
            StopBuffer = 2;
            _gates.Add(new(-1, Freeze.Index, super ? "super" : "pause", null));
        }
    }

    private void SwitchPeer(int state, int animation, bool ctrl, RootPose pose = RootPose.Standing)
    {
        Select(_seat, state, null);
        Initialize(ctrl, animation, false);
        _s = _s with { Pose = pose };
        BodyCall();
    }

    // Source 40 and 50 follow Core's actual prejump and launch. In particular,
    // an up input by itself cannot make the projectile miss.
    private bool PeerBody(FighterState candidate)
    {
        if (_opponent == CommandBranch.Jump && candidate.LogicState is FighterLogicState.PreJump or FighterLogicState.Airborne)
        {
            if (_s.Number == 0 && candidate.LogicState == FighterLogicState.PreJump)
                SwitchPeer(40, 40, false);
            else if (_s.Number == 40 && _s.AnimationTime == 3 && candidate.IsAirborne && candidate.JumpKind == JumpKind.HighJump)
                SwitchPeer(50, 41, true, RootPose.Air);
            else if (_s.Number == (candidate.IsAirborne ? 50 : 40)) BodyCall();
            else throw new NotSupportedException("Unproved jump or landing.");
        }
        else if (SourceGuard && _s.Number == 120)
        {
            if (_s.AnimationTime == 2) SwitchPeer(130, 130, true);
            else BodyCall();
        }
        else return false;
        _s = _s with { Time = _s.Time + 1 };
        return true;
    }

    private void CheckBranch(CommandShotPlan plan, CommandLaunchState launch, SourceCommandState commands,
        CommandImpactState active, CommandBranchState lane, FighterState[] fighters, RootAction other)
    {
        var peer = fighters[1-_seat];
        var owner = fighters[_seat];
        if (peer.Health <= 0 || peer.IsInMove || peer.HitstopRemainingFrames != 0 ||
            peer.Facing == owner.Facing || owner.PositionX != launch.Effect.X ||
            (peer.PositionX - owner.PositionX) * (int)owner.Facing <= 0)
            throw new NotSupportedException("Unproved contact pair.");
        var tail = lane.Tail ?? (launch.Age == 0 ? CommandProjectileTail.Flying :
            throw new InvalidOperationException("Missing launch history."));
        tail = tail.Advance(launch, out var moved);
        if (active.Receipt is {} hit)
        {
            if (hit.Time != 0 || PaidShot == null || tail is not { Status: 1, Action: 8111 })
                throw new NotSupportedException("Unproved removal tick.");
            active = active with { Receipt = hit with { Time = 1, Velocity = 0, Action = tail.Action } };
            _path.Add("projectile:retire");
        }
        else
        {
            if (!tail.CanCollide) throw new NotSupportedException("Outside the proved flight.");
            if (peer.IsAirborne)
            {
                if (lane.Kind != CommandBranch.Jump || peer.PositionY <= 0 || peer.JumpKind != JumpKind.HighJump)
                    throw new NotSupportedException("Unproved aerial branch.");
                _path.Add("projectile:air-ineligible"); // hitflag M
            }
            else
            {
                if (peer.LogicState != FighterLogicState.Standing || peer.PositionY != 0)
                    throw new NotSupportedException("Invalid grounded collision.");
                // The committed FighterState still has the prior tick's header here.
                // Read the live body which may have entered 130 this very tick.
                bool guarded = other.SourceGuard && other._s is { Number: 130, Animation: 130, Pending: false };
                if (guarded != lane.Guard || !guarded && other._s.Number != 0)
                    throw new NotSupportedException("Unproved collision pose.");
                bool overlap = plan.BranchOverlap(moved.Projectile, peer, lane.Kind, guarded);
                _launchCheck = new(peer.Id, moved.Projectile.X, overlap);
                _path.Add("projectile:check");
                if (overlap)
                {
                    tail = tail.Contact();
                    moved = moved with { Projectile = moved.Projectile with { RemainingHits = 0 } };
                }
            }
            moved = moved with { CheckedPeerX = peer.PositionX };
        }
        _s = _s with { SourceCommands = commands with {
            Launch = moved, Impact = active with { Branch = lane with { Tail = tail } }
        } };
    }
}
