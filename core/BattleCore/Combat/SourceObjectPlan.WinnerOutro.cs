using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceObjectPlan
{
    private readonly SourceObjectSpawnRule[][] _winnerRules=[[],[]];
    private readonly int[] _winnerDurations=[0,0];

    private void ValidateWinnerRules(SourceObjectSpawnRule[] ordered)
    {
        var all=ordered.Where(r=>r.Phase==SourceObjectSpawnRule.Timing.WinnerOutro).ToArray();
        var ids=all.Select(r=>r.TargetDefinitionId).ToHashSet(StringComparer.Ordinal);
        var roundOwned=_defs.Values.Where(d=>d.WinnerUntilRoundEnd).Select(d=>d.Id).ToHashSet(StringComparer.Ordinal);
        if(!roundOwned.IsSubsetOf(ids) || ordered.Any(r=>r.Phase!=SourceObjectSpawnRule.Timing.WinnerOutro &&
            (roundOwned.Contains(r.TargetDefinitionId) || r.ParentDefinitionId is string parent && roundOwned.Contains(parent))))
            throw new ArgumentException("A round-owned winner prop requires an exclusive WinnerOutro creation site.");
        if(all.Length==0)return;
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

    internal SourceObjectsState BeginWinnerDomain(SourceObjectsState? prior) => Finish(prior) ??
        new(_fingerprint,1,[],_inputModel,_combatModel,_scopes.Count==0?null:CopyBanks(null),
            _pauseClockModel,_spaceModel,_machineModel,_floatMotionModel);

    internal int WinnerDuration(int seat)=>_winnerDurations[seat];

    internal void ValidateWinnerOutro(BattleState s)
    {
        var outro=s.RoundOutro;
        if(outro.WinnerTick is int tick && (outro.WinnerSeat is not int winner || WinnerDuration(winner)==0 ||
            tick>WinnerDuration(winner) || s.Fighter(winner).Health<=0 || s.Fighter(1-winner).Health!=0))
            throw new ArgumentException("Winner clock does not match the opted-in winner or round result.");
        if(_winnerDurations[0]==0 && _winnerDurations[1]==0)return;
        foreach(var item in s.SourceObjects?.Instances??[]) {
            bool victory=item.SpawnSite is int index && _rules[index].Phase==SourceObjectSpawnRule.Timing.WinnerOutro;
            if(victory!=outro.WinnerTick.HasValue || victory && (item.CreatedFrame<=outro.StartFrame ||
                _rules[item.SpawnSite!.Value].WinnerTick>=outro.WinnerTick))
                throw new ArgumentException("Source object instance belongs to a different round phase.");
            if(_defs[item.DefinitionId].WinnerUntilRoundEnd &&
                item.StateTicks!=outro.WinnerTick!.Value-_rules[item.SpawnSite!.Value].WinnerTick!.Value)
                throw new ArgumentException("The round-owned winner prop clock disagrees with its winner creation tick.");
        }
    }

    internal SourceObjectsState AdvanceWinnerOutro(BattleState state,IReadOnlyList<FighterState> next,
        int seat,int tick,StageDefinition stage) => Advance(state,next,new FrameInput(state.Frame,0,0),
            allowSpawns:false,stage:stage,winnerFrame:(seat,tick));
}
