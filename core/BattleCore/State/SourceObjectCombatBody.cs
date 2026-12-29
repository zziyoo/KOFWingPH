using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>Object-private pose, health, freeze and two separate contact histories. Incoming
/// history is keyed to the opposing fighter's move instance; outgoing history is keyed to this
/// object's identity plus authored phase, against the opposing fighter.
/// Both of those seats are immutable over one 1v1 round.</summary>
public readonly record struct SourceObjectCombatBody(FixedPoint X,FixedPoint Y,FixedPoint VelocityX,FixedPoint VelocityY,
    int Health,int Tick=-1,int HitstopRemaining=0,ulong HitGroups=0,int IncomingAttackStart=-1,ulong IncomingGroups=0,
    int CombatState=0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int IncomingContactEpoch {get;init;}
    internal void Validate(bool hitCapable=false)
    {
        if(IncomingContactEpoch is <0 or >3600 || IncomingAttackStart<0 && IncomingContactEpoch!=0 ||
            Health < (hitCapable?0:1) || Health>100_000 || Tick < -1 || !hitCapable && Tick>3599 || HitstopRemaining is <0 or >AttackDefinition.MaxHitstopFrames ||
            ((HitGroups|IncomingGroups)>>33)!=0 || IncomingAttackStart< -1 || (IncomingAttackStart<0)!=(IncomingGroups==0) ||
            (Tick<0 && (HitGroups!=0 || IncomingGroups!=0 || HitstopRemaining!=0)) || CombatState<0)
            throw new ArgumentException("Invalid authoritative source object body or hit ledger.");
    }
}
