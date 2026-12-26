using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

[Flags]
public enum SourceObjectPhases { Battle=1, RoundOutro=2, WinnerOutro=4, RetainUntilReset=8 }
internal static class SourceObjectPhaseDomain
{
    internal const SourceObjectPhases RetainedNeutral=SourceObjectPhases.Battle|SourceObjectPhases.RoundOutro|SourceObjectPhases.RetainUntilReset;
    internal static bool Valid(SourceObjectPhases phases)=>phases==RetainedNeutral ||
        (phases.HasFlag(SourceObjectPhases.Battle) && ((int)phases&~7)==0 && phases!=SourceObjectPhases.Battle);
    internal static bool Retained(SourceObjectPhases? phases)=>phases==RetainedNeutral;
}
public readonly record struct SourceRootBinding(int Remaining,int X,int Y,int Facing);
public sealed record SourceObjectSignal(int Frame,int InstanceId,int Seat,int State,int Controller,string Definition,int Group,int Number,int Channel);

public sealed partial class SourceObjectPlan
{
    public SourceRoundExitPolicy? RoundExit {get;}
    private bool PhaseModel=>RoundExit is not null ||_defs.Values.Any(d=>d.Phases.HasValue || d.Programs.Any(p=>p.Controllers.Any(c=>c.Kind=="bindtoroot" || c.Kind=="playsnd")));
    private void ValidatePhasePrograms()
    {
        foreach(var d in _defs.Values)foreach(var p in d.Programs) {
            bool roundFlags=p.Controllers.Any(c=>c.Kind=="assertspecial" && c.Values.Keys.Any(k=>k is "roundnotover" or "roundnotskip"));
            if(roundFlags && (!d.Phases.HasValue || RoundExit is null) || p.ToJson().Contains("\"matchover\"",StringComparison.Ordinal) && RoundExit is null)
                throw new ArgumentException("Round assertions and MatchOver need an explicit finite phase policy.");
        }
        foreach(var d in _defs.Values.Where(d=>d.Phases.HasValue)) {
            if(SourceObjectPhaseDomain.Retained(d.Phases) &&
               !_rules.Any(r=>r.TargetDefinitionId==d.Id && r.OwnerSeat is int seat &&
                    _scopes.GetValueOrDefault(seat)?.RepeatOwnedLocalRetainedOutro==true))
                throw new ArgumentException("Retained phase mask requires its exact isolated neutral scope.");
            if(!d.PersistentLifetime || d.Combat is not null || d.Input is not null || d.WinnerUntilRoundEnd ||
                _rules.Any(r=>r.TargetDefinitionId==d.Id && (r.OwnerSeat is null || r.Phase!=SourceObjectSpawnRule.Timing.GlobalTick || r.PauseClock is null)) ||
                _rules.Any(r=>r.ParentDefinitionId==d.Id))
                throw new ArgumentException("Phase continuation requires a closed neutral persistent direct-root object and an explicit source clock.");
        }
    }
    internal bool HasPhaseContinuations=>_defs.Values.Any(d=>d.Phases.HasValue);
    internal bool HasRetainedNeutralOutro=>_scopes.Values.Any(s=>s.RepeatOwnedLocalRetainedOutro);
    // Root writes and accepted creations already executed during the real live
    // fight pass. Do not discard them or eliminate a dying owner's neutral
    // helper when KO is adjudicated later on the same committed tick.
    internal SourceObjectsState AdvanceRetainedVerdict(BattleState state,IReadOnlyList<FighterState> next,
        StageDefinition stage,SourceObjectPause pause,GlobalFrame? globals,SourceRandomFrame? random)=>
        Advance(state,next,FrameInput.Empty(state.Frame),pause,allowSpawns:false,stage:stage,global:globals,
            executionPhase:SourceObjectPhases.RoundOutro,random:random);
    internal bool WaitingForPhaseObjects(BattleState s)=>s.SourceObjects?.Instances.Any(i=>
        i.Continuation.HasValue && i.Continuation.Value.HasFlag(SourceObjectPhases.RoundOutro) &&
        !SourceObjectPhaseDomain.Retained(i.Continuation))==true;

    private SourceObjectsState PhasePopulation(SourceObjectsState before,SourceObjectPhases phase)
    {
        var live=before.Instances.Where(i=>i.Continuation?.HasFlag(phase)==true || phase==SourceObjectPhases.WinnerOutro && i.SpawnSite is int site && _rules[site].Phase==SourceObjectSpawnRule.Timing.WinnerOutro).ToArray();
        return new(before.PlanFingerprint,before.NextInstanceId,live,before.InputModel,before.CombatModel,
            before.RootVariables,before.PauseClockModel,before.SpaceModel,before.MachineModel,before.FloatMotionModel) {
                Explods=before.Explods,PhaseModel=before.PhaseModel };
    }
    internal SourceObjectsState? AdvancePhase(BattleState state,IReadOnlyList<FighterState> next,
        SourceObjectPhases phase,StageDefinition stage,SourceObjectPause pause=0,SourceRandomFrame? random=null) =>
        state.SourceObjects is null?null:Advance(state,next,new FrameInput(state.Frame,0,0),pause,
            allowSpawns:false,stage:stage,executionPhase:phase,matchOver:state.RoundOutro.SourceExit?.MatchOver??false,random:random);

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
