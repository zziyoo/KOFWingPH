namespace NewKOF.BattleCore.Combat;

/// <summary>Failed activation carries a cause, never a fake numeric attack payload.</summary>
public enum SourceHitDefFault { None, MissingObject, ForeignObject, AmbiguousObject, UninitializedSlot, OutOfBounds }

internal sealed class SourceObjectReadException(SourceHitDefFault fault)
    : InvalidOperationException("Source object lookup failed: "+fault)
{
    public SourceHitDefFault Fault { get; } = fault;
}

/// <summary>Values captured once by the actual HitDef instruction, for this instance/controller/tick.
/// Absent fields retain their authored native attack settings; faulted captures never produce contact.</summary>
public readonly record struct EvaluatedSourceHitDef(int Controller,int Tick,int Epoch,SourceHitDefFault Fault=SourceHitDefFault.None,
    int? Damage=null,int? GuardDamage=null,int? HitPauseAttacker=null,int? HitPauseDefender=null,
    int? GuardPauseAttacker=null,int? GuardPauseDefender=null)
{
    internal void Validate(SourceActionState owner)
    {
        if(owner.MoveId is null || Controller!=owner.ActiveHitDef || Controller<0 || Controller>=owner.FiredTicks.Count ||
            Tick<0 || owner.FiredTicks[Controller]!=Tick || Epoch<0 || Epoch>owner.ContactEpoch ||
            !Enum.IsDefined(Fault) || Damage is <0 or >SourceControllerProgram.MaxEvaluatedDamage ||
            GuardDamage is <0 or >SourceControllerProgram.MaxEvaluatedDamage ||
            HitPauseAttacker is <0 or >AttackDefinition.MaxHitstopFrames || HitPauseDefender is <0 or >AttackDefinition.MaxHitstopFrames ||
            GuardPauseAttacker is <0 or >AttackDefinition.MaxHitstopFrames || GuardPauseDefender is <0 or >AttackDefinition.MaxHitstopFrames ||
            Fault!=SourceHitDefFault.None && (Damage.HasValue || GuardDamage.HasValue || HitPauseAttacker.HasValue ||
                HitPauseDefender.HasValue || GuardPauseAttacker.HasValue || GuardPauseDefender.HasValue))
            throw new ArgumentException("Invalid source HitDef capture.");
    }

    internal HitstopPair ApplyStop(HitstopPair fallback,bool guard) => guard
        ? new(GuardPauseAttacker??fallback.AttackerFrames,GuardPauseDefender??fallback.DefenderFrames)
        : new(HitPauseAttacker??fallback.AttackerFrames,HitPauseDefender??fallback.DefenderFrames);
}
