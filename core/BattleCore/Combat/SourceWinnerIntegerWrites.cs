using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

/// <summary>Inclusive ticks of the selected winner's own source state, not AIR time, result time or elapsed world time.</summary>
public readonly record struct SourceWinnerIntegerWrite(int Controller,int Slot,int First,int Last,int Value);

public sealed partial class SourceObjectPlan {
    internal bool HasResultBankHosts => _resultBankSeat.Any(v=>v);
    private readonly bool[] _resultBankSeat = new bool[2];
    private readonly int[] _resultBankAnchor=[-1,-1],_resultBankTerminal=[-1,-1];
    private readonly bool[] _timedWinnerSeat = new bool[2];

    private void BindWinnerIntegerWrites(IEnumerable<(int Seat,int Anchor,int Terminal)> resultBankSeats) {
        foreach(var (seat,anchor,end) in resultBankSeats){
            if(seat is not (0 or 1) || anchor<0 || end<0 || anchor==end || _resultBankSeat[seat] || _winnerRootBranches[seat].Count==0 || HasPhaseContinuations ||
               !_openingProviders.TryGetValue(seat,out var op) || op.Config?.OpeningHudWrites is not [var first,var last] || first.Slot!=last.Slot)
                throw new ArgumentException("Settled root bank host has no complete source -2 pair and winner lifecycle.");
            _resultBankSeat[seat]=true;_resultBankAnchor[seat]=anchor;_resultBankTerminal[seat]=end;
        }
        foreach(int seat in new[]{0,1}){
            foreach(var root in _winnerRootBranches[seat].Values){
                if(root.TimeWinIntegerWrites is not {} writes)continue;
                if(!_resultBankSeat[seat] || HasPhaseContinuations || _winnerSelectors[seat] is not {} selector || !selector.FinishKinds.Contains(RoundEndReason.TimeOver) ||
                   !_scopes.TryGetValue(seat,out var scope) || scope.NativeIntegers is not {} native ||
                   !_openingProviders.TryGetValue(seat,out var opening) || opening.Config is not {} config ||
                   config.OpeningHudWrites is not [var clear,var set] || clear.Slot!=set.Slot)
                    throw new ArgumentException("Winner clock write needs its own proven timeout selector and complete retained root provider.");
                int sites=_winnerRules[seat].Count(r=>r.WinnerBranch==root.Branch)+writes.Count;
                if(writes.Any(w=>w.Controller>=sites || SourceRootIntegerBank.Key(w.Slot)!=clear.Slot || w.Slot<native.PersistFrom ||
                        !native.Slots.Contains(w.Slot) || w.Last>_winnerDurations[seat]-selector.DecisionTick-2))
                    throw new ArgumentException("Winner clock write does not fit its actual branch, owned retained slot or source controller corpus.");
                _timedWinnerSeat[seat]=true;
            }
        }
    }

    private int WinnerGlobalScans => _resultBankSeat.Count(active=>active)*2;

    private static SourceObjectsState WithWinnerBanks(SourceObjectsState before,Dictionary<string,int>[] banks)=>
        new(before.PlanFingerprint,before.NextInstanceId,before.Instances,before.InputModel,before.CombatModel,banks,before.PauseClockModel,before.SpaceModel,before.MachineModel,before.FloatMotionModel){
            PhaseModel=before.PhaseModel,Explods=before.Explods,Signals=before.Signals,Assertions=before.Assertions,BarAssertion=before.BarAssertion};

    // Only the two completely proven retained (-2) writers run here. All other global rows in
    // this domain are either opening births or proved battle-only. No extrapolation of Alive,
    // arbitrary StateNo, enemy ownership, or source RoundState ordinals beyond the established host scope.
    internal SourceObjectsState PrepareWinnerIntegerGlobals(BattleState state){
        var before=state.SourceObjects??throw new ArgumentException("Missing authored root winner bank.");
        if(WinnerGlobalScans>_controllerBudget)throw new InvalidOperationException("Source object controller budget exceeded.");
        var banks=CopyBanks(before);int phase=state.RoundOutro.WinnerTick.HasValue?4:3;
        for(int seat=0;seat<2;seat++)if(_resultBankSeat[seat]){
            var config=_openingProviders[seat].Config!;
            foreach(var write in config.OpeningHudWrites){
                if(!write.IgnoreHitPause && state.Fighter(seat).HitstopRemainingFrames>0)continue;
                ExecuteGlobalWrite(_defs[config.Rule.TargetDefinitionId].Program,write,state,seat,
                    id=>before.CountOwned(seat,id),banks[seat],InputBits.None,phase);
            }
        }
        return WithWinnerBanks(before,banks);
    }

    private GlobalFrame? WinnerLocalBindings(BattleState state,int seat,int tick,string? branch){
        if(!HasResultBankHosts)return null;
        var untouched=new GlobalFrame(state.SourceObjects!,[],WinnerGlobalScans);
        if(!_timedWinnerSeat[seat] || branch is null ||
           state.RoundOutro.WinnerSeat!=seat || state.RoundOutro.Reason!=RoundEndReason.TimeOver ||
           !_winnerRootBranches[seat].TryGetValue(branch,out var root) || root.TimeWinIntegerWrites is not {} writes ||
           state.Fighter(seat).HitstopRemainingFrames>0 || state.ScriptedPause.IsActive || state.SuperPause.IsActive)return untouched;
        int local=tick-_winnerSelectors[seat]!.DecisionTick-1;
        if(local<0)return untouched;
        var before=state.SourceObjects!;var banks=CopyBanks(before);
        foreach(var w in writes)if(local>=w.First && local<=w.Last)
            WriteBank(banks[seat],SourceRootIntegerBank.Key(w.Slot),w.Value,false);
        return new(WithWinnerBanks(before,banks),[],WinnerGlobalScans+writes.Count);
    }
}
