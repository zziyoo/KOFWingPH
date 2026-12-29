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
    // admits two stationary authored opening roots, not a synthetic intro
    // lock imposed on otherwise actionable source states.
    private bool SupportsNativeOpening =>
        _sourceObjects?.RequiresNativeOpeningHost==true && !RequiresTeamOpening &&
        _training is null && !_recordTargetAcquisitions && !_targetSelection && !_manageSourceTargets &&
        Enumerable.Range(0,2).All(seat=>_sourceObjects.NativeEntry(seat) is {OpeningHost:true} &&
            _roster.Fighter(seat).SourceNeutral is {State:0});

    internal SourceOpeningTimeline BuildNativeOpening(BattleState state,int preIntro,int intro)
    {
        if(_nativeOpeningSchedule is not null || state.Frame!=0 || state.SourceOpening is not null ||
           !SupportsNativeOpening || _sourceMatch.TeamRoundAges is not {} ages)
            throw new ArgumentException("Native opening requires both opted-in authored opening roots in their authoritative fresh match.");
        state=InitializeNativeRootRound(state);
        var timeline=new SourceOpeningTimeline(preIntro,intro,_sourceMatch.RoundNumber,ages.P1,ages.P2){NativeRootExecution=true,
            P1NativeOpeningState=_sourceObjects!.NativeEntry(0)!.Target,P2NativeOpeningState=_sourceObjects.NativeEntry(1)!.Target,
            P1NativeExitTick=_sourceObjects.NativeEntry(0)!.OpeningExitTick,P2NativeExitTick=_sourceObjects.NativeEntry(1)!.OpeningExitTick,
            P1NativeExitOnAnimEnd=_sourceObjects.NativeEntry(0)!.OpeningExitOnAnimEnd,P2NativeExitOnAnimEnd=_sourceObjects.NativeEntry(1)!.OpeningExitOnAnimEnd,
            P1NativeExitTarget=_sourceObjects.NativeEntry(0)!.OpeningExitTarget,P2NativeExitTarget=_sourceObjects.NativeEntry(1)!.OpeningExitTarget,
            P1NativeBranchTick=_sourceObjects.NativeEntry(0)!.OpeningBranches?.Tick,P2NativeBranchTick=_sourceObjects.NativeEntry(1)!.OpeningBranches?.Tick,
            P1NativeBranchCount=_sourceObjects.NativeEntry(0)!.OpeningBranches?.Count??0,P2NativeBranchCount=_sourceObjects.NativeEntry(1)!.OpeningBranches?.Count??0,
            P1NativeBranchReturns=_sourceObjects.NativeEntry(0)!.OpeningBranches?.HasReturns==true,
            P2NativeBranchReturns=_sourceObjects.NativeEntry(1)!.OpeningBranches?.HasReturns==true};
        timeline.Validate(state);
        _sourceObjects!.ValidateStart(state.SourceObjects);
        _nativeOpeningSchedule=timeline;
        return timeline;
    }

    private void RequireNativeOpeningContext(SourceOpeningTimeline timeline,BattleState state)
    {
        if(!SupportsNativeOpening || _nativeOpeningSchedule!=timeline || _sourceMatch.TeamRoundAges is not {} ages ||
            timeline.RoundNumber!=_sourceMatch.RoundNumber || timeline.P1RoundsExisted!=ages.P1 ||
            timeline.P2RoundsExisted!=ages.P2 ||
            Enumerable.Range(0,2).Any(seat=>timeline.NativeStateForSeat(seat)!=_sourceObjects!.NativeEntry(seat)!.Target ||
                timeline.NativeExitForSeat(seat)!=_sourceObjects.NativeEntry(seat)!.OpeningExitTick ||
                timeline.NativeAnimEndForSeat(seat)!=_sourceObjects.NativeEntry(seat)!.OpeningExitOnAnimEnd ||
                timeline.NativeExitTargetForSeat(seat)!=_sourceObjects.NativeEntry(seat)!.OpeningExitTarget||
                timeline.NativeBranchTickForSeat(seat)!=_sourceObjects.NativeEntry(seat)!.OpeningBranches?.Tick||
                timeline.NativeBranchCountForSeat(seat)!=(_sourceObjects.NativeEntry(seat)!.OpeningBranches?.Count??0)||
                timeline.NativeBranchReturnsForSeat(seat)!=(_sourceObjects.NativeEntry(seat)!.OpeningBranches?.HasReturns==true)))
            throw new ArgumentException("Native opening cursor does not belong to its authoritative schedule.");
        timeline.Validate(state);
        _sourceObjects!.ValidateStart(state.SourceObjects);
        for(int seat=0;seat<2;seat++)if(state.Fighter(seat).SourceNeutral?.NativeOpeningExitReceipt is {} receipt &&
            _sourceObjects.NativeEntry(seat)!.OpeningNeutral?.IsExactAnimEnd(receipt.Animation,receipt.ControlTick)!=true)
            throw new ArgumentException("Animation-end transfer receipt does not match the actual source AIR clock.");
        for(int seat=0;seat<2;seat++)if(state.Fighter(seat).SourceNeutral?.NativeOpeningBranchReceipt is {} branch)
            (_sourceObjects.NativeEntry(seat)!.OpeningBranches??throw new ArgumentException("Unowned native branch receipt.")).Verify(branch,_sourceObjects.NativeOpeningBranchIdentityMatcher(seat),state.Frame);
        if(state.Frame<=timeline.TotalTicks){
            foreach(int seat in Enumerable.Range(0,2)){
                var f=state.Fighter(seat);var neutral=NativeOpeningProgram(seat,f.SourceNeutral?.State);
                if(!neutral.AdmitsMotion(f))throw new ArgumentException("Native opening needs stationary root motion.");
                if(f.SourceNeutral is {} progress)neutral.Validate(progress);
            }
        }
    }

    private SourceRootNeutralProgram NativeOpeningProgram(int seat,int? currentState)
    {
        var entry=_sourceObjects!.NativeEntry(seat)!;int actual=currentState??entry.Target;
        return actual==0?_roster.Fighter(seat).SourceNeutral!:
            actual==entry.Target&&entry.OpeningNeutral is {} intro?intro:
            entry.OpeningSuccessor is {} target&&actual==target.State?target:
            entry.OpeningBranches?.Program(actual)??
                throw new ArgumentException("Unowned current native opening state.");
    }

    // Native System.stepRoundState grants ctrl before actionRun. Only roots
    // still in a different state receive a fresh State 0 entry; its implicit
    // AIR continues the exact owned cursor, its explicit AIR restarts.
    private BattleState EnterPlayableNativeStanding(BattleState state,SourceOpeningTimeline timeline,out SourceRootNeutralState?[]? freshSeeds)
    {
        freshSeeds=null;
        if(state.Frame!=timeline.TotalTicks || state.Fighters.All(f=>f.SourceNeutral?.State==0))return state;
        var roots=state.Fighters.ToArray();freshSeeds=new SourceRootNeutralState?[2];
        for(int seat=0;seat<2;seat++){
            if(roots[seat].SourceNeutral?.State==0)continue;
            var prior=roots[seat].SourceNeutral!;
            var neutral=_roster.Fighter(seat).SourceNeutral!;
            // A fresh state entry is an intra-step fact, not a committed
            // cursor at a frame that has not yet run. Carry it to the
            // existing source positive-state phase after input arbitration.
            freshSeeds[seat]=neutral.Seed(state.Frame,prior.Animation,prior.AnimationTick);
            roots[seat]=roots[seat] with {SourceNeutral=null};
        }
        return WithSourceObjectDomain(state,state.SourceObjects!,state.StateVersion,roots);
    }

    private (SourceRootNeutralState State,bool StopVelocity) StepNativeOpeningBranchTarget(int seat,int frame,
        SourceRootNeutralProgram neutral,SourceRootNeutralState cursor,IReadOnlyDictionary<string,int>? bank,
        SourceNativeOpeningBranches branches)
    {
        if(cursor.NativeOpeningBranchReceipt is not {Index:>=0,Return:null} receipt||branches.ReturnFor(cursor.State) is not {} rule)
            return neutral.Step(cursor,bank);
        var prepared=neutral.PrepareFinite(cursor,bank);
        bool end=rule.AnimationEnd&&neutral.IsExactAnimEnd(prepared.Animation,prepared.ControlTick);
        if(rule.Tick==cursor.Ticks||end){
            var terminal=end?new NativeOpeningBranchReturnReceipt(frame,prepared.Animation,prepared.ControlTick):new NativeOpeningBranchReturnReceipt(frame);
            var standing=NativeOpeningProgram(seat,0);
            var seed=standing.SeedAfterNativeOpeningTransfer(frame,prepared) with {NativeOpeningBranchReceipt=receipt with {Return=terminal}};
            return standing.Step(seed,bank);
        }
        return neutral.CommitPreparedFinite(cursor,prepared);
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
        var openingBanks=plan.HasNativeOpeningRandom?plan.NativeOpeningBanks(global):null;
        for(int seat=0;seat<2;seat++){
            var before=state.Fighter(seat);var definition=_roster.Fighter(seat);var neutral=NativeOpeningProgram(seat,before.SourceNeutral?.State);
            var cursor=before.SourceNeutral??neutral.SeedAfterEntryAnimation(state.Frame,
                global.EntryAir?[seat]??before.PendingNativeRoundAir??throw new ArgumentException("Missing native entry animation."));
            IReadOnlyDictionary<string,int>? bank=openingBanks?[seat]??global.View.RootVariables?[seat];
            var entry=plan.NativeEntry(seat)!;
            Action<string,int>? writeRoot=neutral.UsesNativeOpeningRandom?
                (slot,value)=>plan.WriteNativeOpeningRandom(global,seat,openingBanks![seat],slot,value):null;
            (SourceRootNeutralState State,bool StopVelocity) stepped;
            if(cursor.State==entry.Target&&entry.OpeningBranches is {} branches&&cursor.Ticks==branches.Tick){
                var prepared=neutral.PrepareFinite(cursor,bank,random,writeRoot);
                var receipt=branches.Choose(state.Frame,cursor.Ticks,bank,()=>plan.ChargeNativeOpeningBranch(global),plan.NativeOpeningBranchIdentityMatcher(seat));
                if(receipt.Index>=0){
                    neutral=NativeOpeningProgram(seat,receipt.TargetState);
                    cursor=neutral.SeedAfterNativeOpeningTransfer(state.Frame,prepared) with {NativeOpeningBranchReceipt=receipt};
                    stepped=StepNativeOpeningBranchTarget(seat,state.Frame,neutral,cursor,bank,branches);
                }else{
                    stepped=neutral.CommitPreparedFinite(cursor,prepared);
                    stepped=(stepped.State with {NativeOpeningBranchReceipt=receipt},stepped.StopVelocity);
                }
            }else if(cursor.State==entry.Target&&cursor.State!=0&&(entry.OpeningExitTick.HasValue||entry.OpeningExitOnAnimEnd)){
                var prepared=neutral.PrepareFinite(cursor,bank,random,writeRoot);
                bool end=entry.OpeningExitOnAnimEnd&&neutral.IsExactAnimEnd(prepared.Animation,prepared.ControlTick);
                if(entry.OpeningExitTick==cursor.Ticks||end){
                    NativeOpeningAnimExitReceipt? receipt=end?new(cursor.State,state.Frame,prepared.Animation,prepared.ControlTick):null;
                    neutral=NativeOpeningProgram(seat,entry.OpeningExitTarget);
                    cursor=neutral.SeedAfterNativeOpeningTransfer(state.Frame,prepared,receipt);
                    stepped=neutral.Step(cursor,bank);
                }else stepped=neutral.CommitPreparedFinite(cursor,prepared);
            }else if(entry.OpeningBranches is {} chosen&&chosen.HasReturns&&cursor.NativeOpeningBranchReceipt is {Index:>=0,Return:null})
                stepped=StepNativeOpeningBranchTarget(seat,state.Frame,neutral,cursor,bank,chosen);
            else stepped=neutral.Step(cursor,bank,random,writeRoot);
            var recognized=before.RecognitionState.Advance(input.ForPlayer(seat),before.Facing,state.Frame,seat,definition.Commands,
                useCommandPriority:definition.UseCommandPriority,globalPaused:true,actionBufferFrames:_roster.ActionBufferFramesFor(seat),
                actionInputLocked:true,airActionInputLocked:true, sourceHistory: true);
            // The admitted Turn is the last controller in the actual State 0.
            // Current pre-FIGHT native states retain ctrl=0 by their source
            // entries, whereas FIGHT grants ctrl before ordinary actionRun.
            // Keep this source turn separate from the input sample's old facing
            // and the ordinary post-combat automatic facing step.
            var actor=roots[seat];
            if(stepped.State.State==0 && NativeOpeningProgram(seat,0).ShouldNativeStandingTurn(
                false,"single",bank,actor,roots[1-seat]))
                actor=actor with {Facing=actor.Facing==Facing.Right?Facing.Left:Facing.Right};
            roots[seat]=actor with {PendingNativeRoundAir=null,PendingNativeRoundContext=null,SourceNeutral=stepped.State,
                Recognition=recognized,SourceLocalPaletteFx=plan.HasRootPalette(seat)?
                    SourceLocalPaletteFx.Advance(before.SourceLocalPaletteFx,global.PaletteUpdates?[seat]):null};
        }
        if(openingBanks is not null)global=plan.CommitNativeOpeningBanks(global,openingBanks);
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
