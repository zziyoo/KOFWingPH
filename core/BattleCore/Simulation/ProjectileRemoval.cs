using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Simulation;

public enum ProjectileRemovalReason { Hit, Cancel, Expired, Boundary }

/// <summary>Draw cue sampled at physical removal. Contains no HitDef, collider or gameplay entity.</summary>
public readonly record struct ProjectileRemoval(
    int ProjectileId, int DefinitionOwner, string TypeId, FixedPoint X, FixedPoint Y, bool Left,
    ProjectileRemovalReason Reason, int FlightAge, bool FreezeDuringSuperPause,
    ProjectileRemovalAnimations Animations);
