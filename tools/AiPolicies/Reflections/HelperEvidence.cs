using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.AiPolicies;

internal sealed partial class CreditRound
{
    // Separate from an in-place turn. Only the isolated, uninterrupted two-ID
    // path is supported. Neither a coincident spawn nor a queued hit is a debit.
    private sealed record Queued(int Frame, ReflectionHelperState Sensor, Origin Cast, Origin Response);
    private sealed record Deferred(int Frame, PendingReturnDamage Hit, ReturnDebit Debit);
    private Queued? _queued;
    private Deferred? _deferred;

    private bool QueueReturn(BattleState before, BattleStepResult step, ProjectileState p, Shot shot, BattleEvent turn)
    {
        int seat = 1 - p.OwnerFighterId;
        var actor = before.Fighter(seat);
        if (p.IsHelperReturn || p.ReflectionCount != 0 || before.SuperPause.IsActive ||
            before.Projectiles.Count != 1 || step.State.Projectiles.Count != 0 ||
            step.State.NextProjectileId != before.NextProjectileId ||
            turn.SourceFighterId != seat || turn.TargetFighterId != p.OwnerFighterId ||
            turn.MoveId != p.TypeId || turn.Amount != 0 || turn.SourceObjectId != null ||
            actor.ReflectionHelper is not { Returning: false } sensor || sensor.Owner != seat ||
            sensor.SourceMoveId != actor.MoveId || sensor.MoveStartedFrame != actor.MoveStartedFrame ||
            before.Fighter(1 - seat).ReflectionHelper != null ||
            step.State.Fighter(seat).ReflectionHelper is not { } queued ||
            queued != (sensor with { Time = 0, ConsumedProjectileId = p.ProjectileId }) ||
            !_moves.TryGetValue(new(seat, sensor.MoveStartedFrame, sensor.SourceMoveId), out var response) ||
            response.Button == null || shot.Origin.Button == null) return false;

        var move = _roster.Fighter(seat).FindMoveById(sensor.SourceMoveId)!;
        var def = _roster.Fighter(p.DefinitionOwner).FindMoveById(p.SourceMoveId)!.Projectiles[0];
        if (move.Projectiles.Count != 1 || move.Projectiles[0].ReflectionHelper is not { } profile ||
            sensor.Time >= profile.ListeningFrames || def.Interaction?.ClashHitbox != null ||
            BattleSimulation.ProjectileHitboxForDisplay(p with
            {
                PositionX = p.PositionX + p.VelocityX, PositionY = p.PositionY + p.VelocityY
            }, def) is not { } incoming) return false;
        var local = profile.SensorAt(sensor.Time);
        bool right = sensor.Facing == Facing.Right;
        var world = new FixedRect(sensor.X + (right ? local.MinX : -local.MaxX),
            sensor.X + (right ? local.MaxX : -local.MinX), sensor.Y + local.MinY, sensor.Y + local.MaxY);
        if (!world.Overlaps(incoming)) return false;
        _shots.Remove(p.ProjectileId);
        _queued = new(step.FrameAfter, queued, shot.Origin, response);
        return true;
    }

    private bool BindReturn(BattleState before, BattleState after, ProjectileState p)
    {
        int seat = p.OwnerFighterId;
        if (_queued is not { } q || q.Frame != before.Frame || q.Sensor.Owner != seat ||
            before.SuperPause.IsActive || before.Fighter(seat).ReflectionHelper != q.Sensor ||
            before.Projectiles.Count != 0 || after.Projectiles.Count != 1 ||
            p.ProjectileId != before.NextProjectileId || after.NextProjectileId != p.ProjectileId + 1 ||
            p.SourceMoveId != q.Sensor.SourceMoveId || p.SpawnFacing != q.Sensor.Facing ||
            p.DefinitionOwnerFighterId != seat || p.ReflectionCount != 1) return false;
        var def = _roster.Fighter(seat).FindMoveById(q.Sensor.SourceMoveId)!.Projectiles[0];
        var speed = q.Sensor.Facing == Facing.Right ? def.SpeedX : -def.SpeedX;
        var offset = q.Sensor.Facing == Facing.Right ? def.Hit.OffsetForward : -def.Hit.OffsetForward;
        if (p.TypeId != def.ProjectileTypeId || p.RemainingLifetime != def.LifetimeFrames ||
            p.VelocityX != speed || p.PositionX != q.Sensor.X + offset + speed ||
            p.PositionY != q.Sensor.Y + def.Hit.OffsetUp) return false;
        _shots.Add(p.ProjectileId, new(q.Cast, p.TypeId, before.Frame, p, q.Response, q.Sensor.ConsumedProjectileId));
        Seats[seat].BoundBirths++;
        _queued = null;
        return true;
    }

    private bool ObserveDeferredHit(BattleState before, BattleStepResult step, int target, BattleEvent[] hits, int lost)
    {
        int seat = 1 - target;
        var counts = Seats[seat];
        var next = step.State.Fighter(target).PendingReturn;
        if (before.SuperPause.IsActive || before.Fighter(seat).PendingReturn != null ||
            step.State.Fighter(seat).PendingReturn != null) return false;
        if (before.Fighter(target).PendingReturn is { } pending)
        {
            if (_deferred is not { } d || d.Frame != before.Frame || d.Hit != pending ||
                next != null || lost != pending.Damage || hits.Length != 0 || step.ContactBoxes.Count != 0)
                return false;
            counts.MoveDamage += lost;
            counts.CommandDamage += lost;
            counts.ProjectileDamage += lost;
            _returns.Add(d.Debit);
            _deferred = null;
            return true;
        }

        if (next == null || lost != 0 || hits.Length != 1 || step.ContactBoxes.Count != 1 ||
            before.Projectiles.Count != 1 || step.State.Projectiles.Count != 0 ||
            hits[0] is not { Type: BattleEventType.ProjectileHit, Amount: > 0, SourceObjectId: null,
                ProjectileId: int id } hit || hit.SourceFighterId != seat ||
            step.ContactBoxes[0] is not { Blocked: false, SourceObjectId: null } box ||
            box.ProjectileId != id || box.AttackerSeat != seat ||
            !_shots.TryGetValue(id, out var shot) || shot.Consumed is not int parent ||
            shot.Verified is not { IsHelperReturn: true } p || shot.LastReflect is not { } response ||
            p.OwnerFighterId != seat || p.TypeId != hit.MoveId || p.SourceMoveId != box.MoveId ||
            next != new PendingReturnDamage(seat, id, p.SourceMoveId, hit.Amount) || !ContactFits(p, box))
            return false;
        _shots.Remove(id);
        counts.ProjectileHits++;
        _deferred = new(step.FrameAfter, next, new(id, shot.Origin.Move, response.Move, 1, hit.Amount, parent));
        return true;
    }
}
