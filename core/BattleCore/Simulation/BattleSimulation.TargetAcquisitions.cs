using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private static IReadOnlyList<TargetAcquisition> CaptureRootAcquisitions(BattleState before,
        CombatSettlement?[] outcomes,ObjectCombatFrame? objects)
    {
        var records=new List<TargetAcquisition>();
        for(int target=0;target<outcomes.Length;target++) {
            if(outcomes[target] is not {SourceObjectId:null} accepted)continue;
            records.Add(new(before.Frame,1-target,0,0,target,0,0,accepted.AttackStartFrame,0,
                accepted.AcquisitionContactGroup,accepted.ContactEpoch,accepted.MoveId,accepted.Blocked,
                accepted.AcquisitionHitDefController));
        }
        if(objects?.Acquisitions is {} acquired)records.AddRange(acquired);
        return records;
    }
}
