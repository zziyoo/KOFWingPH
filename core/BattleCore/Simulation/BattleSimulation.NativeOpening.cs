using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private SourceOpeningTimeline? _nativeOpeningSchedule;

    internal bool HasNativeEntrySelection=>_sourceObjects?.HasNativeEntries==true;

    // The source must itself retain ctrl=0 until FIGHT. This first host only
    // admits two stationary authored State 0 roots, not a synthetic intro
    // lock imposed on otherwise actionable source states.
    private bool SupportsNativeOpening =>
        _sourceObjects?.RequiresNativeOpeningHost==true && !RequiresTeamOpening &&
        _training is null && !_recordTargetAcquisitions && !_targetSelection && !_manageSourceTargets &&
        Enumerable.Range(0,2).All(seat=>_sourceObjects.NativeEntry(seat) is {OpeningHost:true,Target:0} &&
            _roster.Fighter(seat).SourceNeutral is {State:0});

    internal SourceOpeningTimeline BuildNativeOpening(BattleState state,int preIntro,int intro)
    {
        if(_nativeOpeningSchedule is not null || state.Frame!=0 || state.SourceOpening is not null ||
           !SupportsNativeOpening || _sourceMatch.TeamRoundAges is not {} ages)
            throw new ArgumentException("Native opening requires both opted-in authored State 0 roots in their authoritative fresh match.");
        state=InitializeNativeRootRound(state);
        var timeline=new SourceOpeningTimeline(preIntro,intro,_sourceMatch.RoundNumber,ages.P1,ages.P2){NativeRootExecution=true};
        timeline.Validate(state);
        _sourceObjects!.ValidateStart(state.SourceObjects);
        _nativeOpeningSchedule=timeline;
        return timeline;
    }

    private void RequireNativeOpeningContext(SourceOpeningTimeline timeline,BattleState state)
    {
        if(!SupportsNativeOpening || _nativeOpeningSchedule!=timeline || _sourceMatch.TeamRoundAges is not {} ages ||
            timeline.RoundNumber!=_sourceMatch.RoundNumber || timeline.P1RoundsExisted!=ages.P1 ||
            timeline.P2RoundsExisted!=ages.P2)
            throw new ArgumentException("Native opening cursor does not belong to its authoritative schedule.");
        timeline.Validate(state);
        _sourceObjects!.ValidateStart(state.SourceObjects);
        if(state.Frame<=timeline.TotalTicks){
            foreach(int seat in Enumerable.Range(0,2)){
                var f=state.Fighter(seat);var neutral=_roster.Fighter(seat).SourceNeutral!;
                if(!neutral.AdmitsMotion(f))throw new ArgumentException("Native opening needs stationary root motion.");
                if(f.SourceNeutral is {} progress)neutral.Validate(progress);
            }
        }
    }

    private BattleStepResult StepNativeOpening(BattleState state,FrameInput input,SourceOpeningTimeline timeline,SourceRandomFrame? random)
    {
        if(input.Frame!=state.Frame)throw new ArgumentException("Native opening input frame mismatch.");
        var plan=_sourceObjects!;
        if(plan.UsesBufferedRootCommand)state=SampleSourceRootCommands(state,input,false);
        var effects=new SourceExplodFrame(state.SourceObjects?.Explods,state);
        var global=plan.BeginGlobals(state,input,_sourceMatch.TeamRoundAges,effects,_sourceMatch.RoundNumber)
            ??throw new ArgumentException("Native opening needs its real root provider.");
        if(global.Accepted.Count!=0)
            throw new NotSupportedException("Active object births during native opening are not yet proved.");
        var roots=global.EntryRoots??state.Fighters.ToArray();
        for(int seat=0;seat<2;seat++){
            var before=state.Fighter(seat);var definition=_roster.Fighter(seat);var neutral=definition.SourceNeutral!;
            var cursor=before.SourceNeutral??neutral.SeedAfterEntryAnimation(state.Frame,
                global.EntryAir?[seat]??before.PendingNativeRoundAir??throw new ArgumentException("Missing native entry animation."));
            var stepped=neutral.Step(cursor,global.View.RootVariables?[seat]);
            var recognized=before.RecognitionState.Advance(input.ForPlayer(seat),before.Facing,state.Frame,seat,definition.Commands,
                useCommandPriority:definition.UseCommandPriority,globalPaused:true,actionBufferFrames:_roster.ActionBufferFramesFor(seat),
                actionInputLocked:true,airActionInputLocked:true);
            roots[seat]=roots[seat] with {PendingNativeRoundAir=null,PendingNativeRoundContext=null,SourceNeutral=stepped.State,
                Recognition=recognized,SourceLocalPaletteFx=plan.HasRootPalette(seat)?
                    SourceLocalPaletteFx.Advance(before.SourceLocalPaletteFx,global.PaletteUpdates?[seat]):null};
        }
        var objects=plan.Advance(state,roots,input,allowSpawns:false,stage:_stage,global:global,effects:effects,random:random);
        if(objects.Instances.Count!=0)throw new NotSupportedException("Native opening cannot silently run unsupported objects.");
        var next=new BattleState(checked(state.Frame+1),roots,objects.SnapshotVersion,state.Round,state.Projectiles,
            state.NextProjectileId,state.RoundTimerRemainingFrames,state.PendingThrow,state.ScriptedPause,
            state.ThrowLock,state.SuperPause,state.RoundOutro,objects){
                SourceOpening=timeline,SourceGameTimeBase=state.SourceGameTimeBase,SourceRandom=state.SourceRandom};
        timeline.Validate(next);
        next.ValidateSourceGameTime();
        return new BattleStepResult(state.Frame,next.Frame,input,next);
    }
}
