using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Presentation;

/// <summary>One draw sample. A cancelled projectile has a final flight picture on the trade tick.</summary>
public readonly record struct ProjectileRemovalPose(ProjectileRemoval Cue, bool LastFlight, int Age)
{
    internal ProjectileAnimation? Ending => Cue.Reason switch
    {
        ProjectileRemovalReason.Hit => Cue.Animations.Hit,
        ProjectileRemovalReason.Cancel => Cue.Animations.Cancel,
        _ => Cue.Animations.Remove
    };

    public ProjectileAnimation Animation => LastFlight ? Cue.Animations.Flight : Ending!;
    public string Clip => (LastFlight ? "projectile_" : Cue.Reason switch
    {
        ProjectileRemovalReason.Hit => "projectileHit_",
        ProjectileRemovalReason.Cancel => "projectileCancel_",
        _ => "projectileRemove_"
    }) + Cue.TypeId;
}

/// <summary>
/// Consume committed frames, never wall time. To rewind visuals, restore the paired snapshot
/// or replay from before the cue. Battle checkpoints deliberately contain no presentation data.
/// </summary>
public sealed class ProjectileRemovalTimeline
{
    private int _scope, _frame, _nextId;
    private readonly List<ProjectileRemovalPose> _poses = new();
    public IReadOnlyList<ProjectileRemovalPose> Poses { get; }

    public ProjectileRemovalTimeline() => Poses = _poses.AsReadOnly();

    public void Clear()
    {
        _poses.Clear();
        _scope = _frame = _nextId = 0;
    }

    public void Observe(PresentationFrame frame, bool maxFrozen = false)
    {
        if (_scope == frame.Scope && _frame == frame.StateAfter.Frame) return;
        if (_scope != frame.Scope || _frame != frame.LogicFrame) Clear();
        _scope = frame.Scope;
        _frame = frame.StateAfter.Frame;
        _nextId = frame.StateAfter.NextProjectileId;
        if (frame.StateAfter.Round.IsFinished)
        {
            _poses.Clear();
            return;
        }

        if (!maxFrozen && !frame.StateBefore.ScriptedPause.IsActive)
        {
            for (int i = _poses.Count - 1; i >= 0; i--)
            {
                var pose = _poses[i];
                if (frame.StateBefore.SuperPause.IsActive && pose.Cue.FreezeDuringSuperPause) continue;
                int age = pose.LastFlight ? 0 : pose.Age + 1;
                if (pose.Ending is not { } ending || age >= ending.Frames) _poses.RemoveAt(i);
                else _poses[i] = new(pose.Cue, false, age);
            }
        }
        if (frame.ProjectileRemovals is null) return;
        foreach (var cue in frame.ProjectileRemovals)
        {
            bool flight = cue.Reason == ProjectileRemovalReason.Cancel;
            var pose = new ProjectileRemovalPose(cue, flight, flight ? cue.FlightAge : 0);
            if (flight || pose.Ending is not null) _poses.Add(pose);
        }
    }

    public sealed class Snapshot
    {
        internal int Scope { get; }
        internal int Frame { get; }
        internal int NextId { get; }
        internal IReadOnlyList<ProjectileRemovalPose> Rows { get; }

        internal Snapshot(ProjectileRemovalTimeline clock)
        {
            Scope = clock._scope;
            Frame = clock._frame;
            NextId = clock._nextId;
            Rows = Array.AsReadOnly(clock._poses.ToArray());
        }
    }

    public Snapshot Capture() => _scope > 0 ? new(this) : throw new InvalidOperationException("No committed frame.");

    public void Restore(Snapshot snapshot, BattleState paired, int scope)
    {
        if (snapshot.Frame != paired.Frame || snapshot.Scope != scope || snapshot.NextId != paired.NextProjectileId ||
            snapshot.Rows.Any(row => paired.Projectiles.Any(p => p.ProjectileId == row.Cue.ProjectileId)))
            throw new ArgumentException("Projectile pictures require the corresponding battle checkpoint.", nameof(paired));
        Clear();
        _scope = scope;
        _frame = snapshot.Frame;
        _nextId = snapshot.NextId;
        _poses.AddRange(snapshot.Rows);
    }
}
