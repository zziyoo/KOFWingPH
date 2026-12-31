namespace NewKOF.BattleCore.Combat;

/// <summary>Local legacy AttackMulSet value sets all four native multiplier channels equally.
/// This slice does not admit independent red-life, stun or guard-point parameters.</summary>
public readonly record struct SourceRootAttack(float Value)
{
    public bool Valid=>float.IsFinite(Value)&&Value>=0;
}
