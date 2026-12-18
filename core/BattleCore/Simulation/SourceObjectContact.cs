using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Simulation;

/// <summary>Object-specific receipt. Incoming strikes name the object being hit; outgoing strikes
/// name the object doing the hitting. Seats remain the respective fighters/owners, never object IDs.</summary>
public readonly record struct SourceObjectContact(int InstanceId,int AttackerSeat,int TargetSeat,
    bool Incoming,bool Blocked,int Damage,bool Destroyed,FixedRect Box,FixedPoint X,FixedPoint Y);
