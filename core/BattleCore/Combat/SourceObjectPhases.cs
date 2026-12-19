using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

[Flags]
public enum SourceObjectPhases { Battle=1, RoundOutro=2, WinnerOutro=4 }
public readonly record struct SourceRootBinding(int Remaining,int X,int Y,int Facing);
public sealed record SourceObjectSignal(int Frame,int InstanceId,int Seat,int State,int Controller,string Definition,int Group,int Number,int Channel);

public sealed partial class SourceObjectPlan
{
    private bool PhaseModel=>_defs.Values.Any(d=>d.Phases.HasValue || d.Programs.Any(p=>p.Controllers.Any(c=>c.Kind=="bindtoroot" || c.Kind=="playsnd")));
    private void ValidatePhasePrograms()
    {
        foreach(var d in _defs.Values.Where(d=>d.Phases.HasValue)) {
            if(!d.PersistentLifetime || d.Combat is not null || d.Input is not null || d.WinnerUntilRoundEnd ||
                _rules.Any(r=>r.TargetDefinitionId==d.Id && (r.OwnerSeat is null || r.Phase!=SourceObjectSpawnRule.Timing.GlobalTick || r.PauseClock is null)) ||
                _rules.Any(r=>r.ParentDefinitionId==d.Id))
                throw new ArgumentException("Phase continuation requires a closed neutral persistent direct-root object and an explicit source clock.");
        }
    }
    internal bool HasPhaseContinuations=>_defs.Values.Any(d=>d.Phases.HasValue);
    internal bool WaitingForPhaseObjects(BattleState s)=>s.SourceObjects?.Instances.Any(i=>
        i.Continuation.HasValue && i.Continuation.Value.HasFlag(SourceObjectPhases.RoundOutro))==true;

    private SourceObjectsState PhasePopulation(SourceObjectsState before,SourceObjectPhases phase)
    {
        var live=before.Instances.Where(i=>i.Continuation?.HasFlag(phase)==true).ToArray();
        return new(before.PlanFingerprint,before.NextInstanceId,live,before.InputModel,before.CombatModel,
            before.RootVariables,before.PauseClockModel,before.SpaceModel,before.MachineModel,before.FloatMotionModel) {
                Explods=before.Explods,PhaseModel=before.PhaseModel };
    }
    internal SourceObjectsState? AdvancePhase(BattleState state,IReadOnlyList<FighterState> next,
        SourceObjectPhases phase,StageDefinition stage,SourceObjectPause pause=0) =>
        state.SourceObjects is null?null:Advance(state,next,new FrameInput(state.Frame,0,0),pause,
            allowSpawns:false,stage:stage,executionPhase:phase);

    internal static SourceObjectsState ClearBattleHelpers(SourceObjectsState before) =>
        new(before.PlanFingerprint,before.NextInstanceId,[],before.InputModel,before.CombatModel,
            before.RootVariables,before.PauseClockModel,before.SpaceModel,before.MachineModel,before.FloatMotionModel) {
                Explods=before.Explods,PhaseModel=before.PhaseModel };

    internal static SourceObjectsState AdvanceOutroEffects(BattleState state,IReadOnlyList<FighterState> next,SourceObjectPause pause=0)
    {
        var before=ClearBattleHelpers(state.SourceObjects!);
        return new(before.PlanFingerprint,before.NextInstanceId,[],before.InputModel,before.CombatModel,
            before.RootVariables,before.PauseClockModel,before.SpaceModel,before.MachineModel,before.FloatMotionModel) {
                Explods=new SourceExplodFrame(before.Explods,state).Commit(state.Frame,next,[],pause),PhaseModel=before.PhaseModel };
    }
}

