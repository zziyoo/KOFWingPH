using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceObjectPlan
{
    private readonly SourceObjectSpawnRule[][] _winnerRules=[[],[]];
    private readonly int[] _winnerDurations=[0,0];
    private readonly SourceWinnerSelector?[] _winnerSelectors=[null,null];
    private readonly Dictionary<string,SourceWinnerRootBranch>[] _winnerRootBranches=
        [new(StringComparer.Ordinal),new(StringComparer.Ordinal)];

    public bool HasWinnerRootPresentation=>_winnerRootBranches.Any(r=>r.Count!=0);
    public IReadOnlyList<SourceWinnerRootBranch> WinnerRootBranches(int seat)=>
        _winnerRootBranches[seat].Values.OrderBy(r=>r.Branch,StringComparer.Ordinal).ToArray();

    /// <summary>The first root pose is committed by the first branch tick after selection.
    /// Its one-based element aligns with child-spawn settlement on that same tick.</summary>
    public SourceWinnerRootPose? WinnerRootPose(BattleState state)
    {
        var outro=state.RoundOutro;
        if(outro.WinnerSeat is not int seat || outro.WinnerBranch is not {} choice ||
            outro.WinnerTick is not int committed || _winnerSelectors[seat] is not {} selector ||
            !_winnerRootBranches[seat].TryGetValue(choice.Branch,out var root))return null;
        int local=committed-selector.DecisionTick-2;
        if(local<0)return null;
        ValidateStart(state.SourceObjects);
        // AIR -1 is a terminal sprite, not a stopped animation clock. The
        // existing finite F31 contract keeps its legacy clamped projection.
        int animationTick=root.TerminalHold?local:Math.Min(local,root.TotalFrames-1);
        return new(root,animationTick,root.ElementAt(animationTick),state.Fighter(seat).Facing);
    }

    private void ValidateWinnerRules(SourceObjectSpawnRule[] ordered)
    {
        var all=ordered.Where(r=>r.Phase==SourceObjectSpawnRule.Timing.WinnerOutro).ToArray();
        var ids=all.Select(r=>r.TargetDefinitionId).ToHashSet(StringComparer.Ordinal);
        var roundOwned=_defs.Values.Where(d=>d.WinnerUntilRoundEnd).Select(d=>d.Id).ToHashSet(StringComparer.Ordinal);
        if(!roundOwned.IsSubsetOf(ids) || ordered.Any(r=>r.Phase!=SourceObjectSpawnRule.Timing.WinnerOutro &&
            (roundOwned.Contains(r.TargetDefinitionId) || r.ParentDefinitionId is string parent && roundOwned.Contains(parent))))
            throw new ArgumentException("A round-owned winner prop requires an exclusive WinnerOutro creation site.");
        if(ordered.Any(r=>r.Phase!=SourceObjectSpawnRule.Timing.WinnerOutro &&
            (ids.Contains(r.TargetDefinitionId) || r.ParentDefinitionId is string p && ids.Contains(p))))
            throw new ArgumentException("A winner definition cannot serve a battle or nested creation site.");
        foreach(var r in all) {
            var d=_defs.GetValueOrDefault(r.TargetDefinitionId);
            if(d is null || d.Combat is not null || d.Input is not null || d.PersistentLifetime ||
                !r.Space.HasValue || r.PauseClock!=new SourceHelperAllowance(0,0) ||
                d.Programs.Any(program=>program.ParentVariableSlots.Count!=0 || program.ParentReads.Count!=0 ||
                    program.Controllers.Any(c=>c.IgnoreHitPause || ReadsOutside(c.Condition) || c.Values.Values.Any(ReadsOutside))))
                throw new ArgumentException("A winner object must be bounded, located, neutral and self-contained.");
        }
        for(int seat=0;seat<2;seat++) {
            var local=all.Where(r=>r.OwnerSeat==seat).ToArray();
            if(_winnerSelectors[seat] is {} selector) {
                if(local.Any(r=>r.WinnerBranch is null || r.WinnerTick<=selector.DecisionTick) ||
                    !selector.Branches().SetEquals(local.Select(r=>r.WinnerBranch!)))
                    throw new ArgumentException("Each winner selector branch needs exactly its authored post-decision creation domain.");
            } else if(local.Any(r=>r.WinnerBranch is not null)) {
                throw new ArgumentException("A winner selector branch requires an explicit winner selector.");
            }
            var roots=_winnerRootBranches[seat];
            if(roots.Values.Any(r=>r.TotalFrames>(RoundExit?.MaximumTicks??SourceObjectSpawnRule.MaxWinnerFrames)))
                throw new ArgumentException("Source root AIR exceeds its proved phase budget.");
            if(roots.Count!=0){
                var selection=_winnerSelectors[seat];
                if(selection is null || !selection.Branches().SetEquals(roots.Keys) ||
                    roots.Values.Select(r=>r.SourceState).Distinct().Count()!=roots.Count ||
                    roots.Values.GroupBy(r=>r.Animation).Any(g=>g.Any(r=>r.TotalFrames!=g.First().TotalFrames ||
                        r.TerminalHold!=g.First().TerminalHold || !r.FrameStarts.SequenceEqual(g.First().FrameStarts))))
                    throw new ArgumentException("Winner root AIR needs one consistent state and timeline for every selected branch.");
                foreach(var rule in local) {
                    var root=roots[rule.WinnerBranch!];
                    int offset=selection.DecisionTick+1;
                    if(rule.WinnerAnimElem is not int elem || offset+root.TotalFrames>rule.WinnerDuration ||
                        offset+root.ElementStart(elem)!=rule.WinnerTick)
                        throw new ArgumentException("Winner root AIR birth must use its actual element and complete minimum presentation window.");
                }
            }else if(local.Any(r=>r.WinnerAnimElem is not null)){
                throw new ArgumentException("Winner root AIR element cannot be used without its root profile.");
            }
            if(local.Length==0)continue;
            if(local.Any(r=>r.WinnerDuration!=local[0].WinnerDuration))
                throw new ArgumentException("Each winner seat needs one consistent source lifetime.");
            _winnerRules[seat]=local;
            _winnerDurations[seat]=local[0].WinnerDuration!.Value;
        }
        static bool ReadsOutside(JsonElement e) {
            var k=e.GetProperty("kind").GetString();
            return k is "rootvar" or "parentvar" or "objectvar" or "objectstate" or "numhelper" or "rootpos" or "command"
                || k=="symbol" && e.GetProperty("value").GetString() is ("p2behind" or "p2behindlegacy" or "gametime" or "alive")
                || e.TryGetProperty("args",out var args) && args.EnumerateArray().Any(ReadsOutside);
        }
    }

    internal SourceObjectsState BeginWinnerDomain(SourceObjectsState? prior) => (HasPhaseContinuations && prior is not null?PhasePopulation(prior,SourceObjectPhases.WinnerOutro):prior?.Explods is not null?ClearBattleHelpers(prior):Finish(prior)) ??
        new(_fingerprint,1,[],_inputModel,_combatModel,_scopes.Count==0?null:OwnedRootBanks(null),
            _pauseClockModel,_spaceModel,_machineModel,_floatMotionModel);

    internal SourceWinnerSelector? WinnerSelector(int seat)=>_winnerSelectors[seat];

    internal int WinnerDuration(int seat,RoundEndReason reason)=>_winnerSelectors[seat] is {} selector ?
        selector.FinishKinds.Contains(reason)?_winnerDurations[seat]:0 :
        reason==RoundEndReason.Knockout?_winnerDurations[seat]:0;

    internal void ValidateWinnerOutro(BattleState s)
    {
        var outro=s.RoundOutro;
        if(outro.SourceExit is {} exit) {
            if(RoundExit is null)throw new ArgumentException("Source round exit checkpoint needs its authored exit policy.");
            exit.Validate(s.Frame,outro.StartFrame,RoundExit);
            var left=s.Fighter(0);var right=s.Fighter(1);
            bool timeout=outro.Reason is RoundEndReason.TimeOver or RoundEndReason.TimeOverDraw;
            if(timeout ? s.RoundTimerRemainingFrames!=0 || left.Health<=0 || right.Health<=0 ||
                TimeOverResolver.Resolve(left.Health,left.MaxHealth,right.Health,right.MaxHealth)!=outro.Outcome :
                RoundState.FromFinalHealth(RoundState.InProgress,left.Health,right.Health).Outcome!=outro.Outcome)
                throw new ArgumentException("Source phase exit has no matching committed health/timer verdict.");
        }
        if(outro.WinnerTick.HasValue || outro.SelectorDomain) {
            if(outro.WinnerSeat is not int winner || WinnerDuration(winner,outro.Reason)==0 ||
                outro.WinnerTick>WinnerDuration(winner,outro.Reason) || s.Fighter(winner).Health<=0)
                throw new ArgumentException("Winner clock does not match the opted-in winner or round result.");
            if(outro.SelectorDomain!=(_winnerSelectors[winner] is not null))
                throw new ArgumentException("Winner selector checkpoint plan does not match the opted-in seat.");
            if(outro.WinnerTick is null && outro.KnockoutWaitSourceId!=KnockoutWaitSourceId(winner))
                throw new ArgumentException("KO helper wait checkpoint differs from its exact admitted source and owner.");
            var first=s.Fighter(0);var second=s.Fighter(1);
            if(outro.Reason==RoundEndReason.TimeOver ?
                s.RoundTimerRemainingFrames!=0 || first.Health<=0 || second.Health<=0 ||
                    TimeOverResolver.Resolve(first.Health,first.MaxHealth,second.Health,second.MaxHealth)!=outro.Outcome :
                s.Fighter(1-winner).Health!=0)
                throw new ArgumentException("Winner presentation does not correspond to the committed finish kind.");
            if(outro.WinnerTick is int tick) {
                if(_winnerSelectors[winner] is {} selector) {
                    if(outro.WinnerBranch is not {} branch)throw new ArgumentException("Missing winner selector checkpoint.");
                    // Actual KO clears battle freezes and the settled gate waits out own hitstop.
                    // The admitted branch cannot create new freezes. Do not translate a
                    // manually restored freeze into native command sample/neutral/BufReset.
                    if(selector.UsesNamedCommands && tick<=selector.DecisionTick &&
                        (s.ScriptedPause.IsActive || s.SuperPause.IsActive || s.Fighter(winner).HitstopRemainingFrames>0))
                        throw new ArgumentException("Named winner CMD requires its proved unfrozen sampler in this checkpoint.");
                    selector.Validate(branch,tick,outro.SelectorRound!.Value,outro.StartFrame);
                } else if(outro.WinnerBranch.HasValue)throw new ArgumentException("Unexpected winner selector checkpoint.");
            }
        }
        if(_winnerDurations[0]==0 && _winnerDurations[1]==0)return;
        foreach(var item in s.SourceObjects?.Instances??[]) {
            if(item.Continuation is {} allowed){
                if(outro.IsActive && (!allowed.HasFlag(outro.WinnerTick.HasValue?SourceObjectPhases.WinnerOutro:SourceObjectPhases.RoundOutro) || (item.CreatedFrame>outro.StartFrame || item.CreatedFrame==outro.StartFrame && !SourceObjectPhaseDomain.Retained(item.Continuation))))
                    throw new ArgumentException("Source object continuation belongs to a different match phase.");
                continue;
            }
            if(_knockoutCarry[item.OwnerSeat]==item.DefinitionId && item.StateNumber!=_defs[item.DefinitionId].Program.State &&
                (!outro.KnockoutWaitSourceId.HasValue || item.Execution.StartedFrame<=outro.StartFrame))
                throw new ArgumentException("KO helper release state cannot predate the actual verdict.");
            if(outro.KnockoutWaitSourceId.HasValue) {
                if(!IsOwnedCarry(item,outro))throw new ArgumentException("Unproved KO helper survived the round verdict.");
                continue;
            }
            bool victory=item.SpawnSite is int index && _rules[index].Phase==SourceObjectSpawnRule.Timing.WinnerOutro;
            if(victory!=outro.WinnerTick.HasValue || victory && (item.CreatedFrame<=outro.StartFrame ||
                _rules[item.SpawnSite!.Value].WinnerTick>=outro.WinnerTick ||
                _rules[item.SpawnSite.Value].WinnerBranch!=outro.WinnerBranch?.Branch))
                throw new ArgumentException("Source object instance belongs to a different round phase.");
            if(_defs[item.DefinitionId].WinnerUntilRoundEnd &&
                item.StateTicks!=outro.WinnerTick!.Value-_rules[item.SpawnSite!.Value].WinnerTick!.Value)
                throw new ArgumentException("The round-owned winner prop clock disagrees with its winner creation tick.");
        }
    }

    internal SourceObjectsState AdvanceWinnerOutro(BattleState state,IReadOnlyList<FighterState> next,
        int seat,int tick,string? branch,StageDefinition stage,SourceRandomFrame? random=null) => Advance(state,next,new FrameInput(state.Frame,0,0),
            allowSpawns:false,stage:stage,global:WinnerLocalBindings(state,seat,tick,branch),winnerFrame:(seat,tick,branch),matchOver:state.RoundOutro.SourceExit?.MatchOver??false,random:random);
}
