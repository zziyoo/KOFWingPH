using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Isolated settled-winner admission may observe only an already live, direct-root helper.</summary>
public sealed record SourceWinnerWaitFor(int Seat,int SourceId);

public sealed partial class SourceObjectPlan
{
    private readonly string?[] _knockoutCarry=[null,null];

    private void ValidateKnockoutCarries(IEnumerable<SourceWinnerWaitFor> waits)
    {
        foreach(var entry in waits) {
            int seat=entry.Seat, sourceId=entry.SourceId;
            if(seat is not (0 or 1) || sourceId<=0 || _knockoutCarry[seat] is not null || _winnerSelectors[seat] is not {} selector ||
                selector.FinishKinds.Count!=1 || !selector.FinishKinds.Contains(RoundEndReason.Knockout))
                throw new ArgumentException("A KO helper wait requires one unique KO-only winner selector.");
            var direct=_rules.Where(r=>r.OwnerSeat==seat).ToArray();
            var reachable=direct.Select(r=>r.TargetDefinitionId).ToHashSet(StringComparer.Ordinal);
            bool added;
            do {
                added=false;
                foreach(var r in _rules)
                    if(r.ParentDefinitionId is {} parent && reachable.Contains(parent))added|=reachable.Add(r.TargetDefinitionId);
            }while(added);
            var matches=reachable.Where(id=>_defs[id].SourceId==sourceId).ToArray();
            if(matches.Length!=1)throw new ArgumentException("A KO helper wait requires one exact locally reachable source ID.");
            var def=_defs[matches[0]];
            var sites=_rules.Where(r=>r.TargetDefinitionId==def.Id).ToArray();
            if(sites.Length!=1 || sites[0].OwnerSeat!=seat || sites[0].Phase!=SourceObjectSpawnRule.Timing.GlobalTick ||
                sites[0].PauseClock!=new SourceHelperAllowance(0,0) || !ProvesAbsence(sites[0].Condition!.Value,sourceId) ||
                _rules.Any(r=>r.ParentDefinitionId==def.Id) || !def.PersistentLifetime || def.WinnerUntilRoundEnd ||
                def.Input is not null || def.Combat is not null || def.Presentation || def.Machine?.States.Count!=2 ||
                def.Machine.States.Values.Any(r=>r.Header!=new SourceObjectHeader("S","I","N") ||
                    r.Program.HasMotion || r.Program.SourceFloatMotion || r.Program.RequiresObjectSpace))
                throw new ArgumentException("KO helper wait requires one guarded GlobalTick birth and a closed inert two-state lifecycle.");
            var c=def.Program.Controllers;
            var d=def.Machine.States.Values.Single(s=>s.Program!=def.Program).Program.Controllers;
            if(c.Count(x=>x.Kind=="changestate")!=1 || d.Count(x=>x.Kind=="terminal")!=1 ||
                c.Any(x=>x.Kind is not ("varset" or "varadd" or "changestate")) ||
                d.Any(x=>x.Kind is not ("varset" or "varadd" or "terminal")) ||
                !IsWinKO(c.Single(x=>x.Kind=="changestate").Condition) ||
                c.Concat(d).Any(x=>(x.Kind!="changestate" && !LocalOnly(x.Condition)) || x.Values.Values.Any(e=>!LocalOnly(e))))
                throw new ArgumentException("KO helper wait requires a literal WinKO state transition and a local DestroySelf; no external effects.");
            _knockoutCarry[seat]=def.Id;
        }
        if(_defs.Values.Any(d=>d.Programs.Any(p=>p.UsesObjectWinKO) && !d.Phases.HasValue && !_knockoutCarry.Contains(d.Id)))
            throw new ArgumentException("WinKO is only proved for its exact opted-in KO helper lifecycle.");
    }

    private static string Kind(JsonElement e)=>e.GetProperty("kind").GetString()!;
    private static string Op(JsonElement e)=>e.GetProperty("value").GetString()!;
    private static bool IsWinKO(JsonElement e)=>Kind(e)=="symbol" && Op(e)=="winko";
    private static bool LocalOnly(JsonElement e)=>(Kind(e) switch {
        "symbol"=>Op(e)=="time" || Op(e).StartsWith("var(",StringComparison.Ordinal) || Op(e).StartsWith("fvar(",StringComparison.Ordinal),
        "number" or "group" or "binary" or "unary" or "bounded"=>true,_=>false
    }) && e.GetProperty("args").EnumerateArray().All(LocalOnly);
    private static bool ProvesAbsence(JsonElement e,int sourceId)
    {
        var args=e.GetProperty("args");
        if(Kind(e) is "binary" or "group" && Op(e)=="&&")return ProvesAbsence(args[0],sourceId)||ProvesAbsence(args[1],sourceId);
        bool Count(JsonElement x)=>Kind(x)=="numhelper" && Op(x.GetProperty("args")[0])==sourceId.ToString(CultureInfo.InvariantCulture);
        static bool Zero(JsonElement x)=>Kind(x)=="number" && Op(x)=="0";
        return Kind(e)=="unary" && Op(e)=="!" && Count(args[0]) || Kind(e)=="binary" && Op(e)=="=" &&
            (Count(args[0])&&Zero(args[1]) || Count(args[1])&&Zero(args[0]));
    }

    internal int? KnockoutWaitSourceId(int seat)=>_knockoutCarry[seat] is {} id?_defs[id].SourceId:null;

    internal bool StillWaitingForKnockoutHelper(BattleState state,RoundOutroState outro)=>
        outro.KnockoutWaitSourceId.HasValue && state.SourceObjects?.Instances.Any(i=>IsOwnedCarry(i,outro))==true;

    private bool IsOwnedCarry(SourceObjectInstance i,RoundOutroState outro)=>
        outro.WinnerSeat is int winner && i.OwnerSeat==winner && i.DefinitionId==_knockoutCarry[winner] &&
        i.SourceId==outro.KnockoutWaitSourceId && i.CreatedFrame<outro.StartFrame;

    private SourceObjectsState? KeepKnockoutCarry(SourceObjectsState? before,RoundOutroState outro)
    {
        if(before is null)return null;
        var live=before.Instances.Where(i=>IsOwnedCarry(i,outro)).ToArray();
        if(live.Length>1)throw new ArgumentException("Ambiguous KO helper instances are not in the proved single-site population.");
        return new(before.PlanFingerprint,before.NextInstanceId,live,before.InputModel,before.CombatModel,
            before.RootVariables is null?null:OwnedRootBanks(before),before.PauseClockModel,before.SpaceModel,before.MachineModel,before.FloatMotionModel);
    }

    internal SourceObjectsState? AdvanceKnockoutCarry(BattleState state,IReadOnlyList<FighterState> next,
        RoundOutroState outro,StageDefinition stage)=>state.SourceObjects is null?null:
        Advance(state,next,new FrameInput(state.Frame,0,0),state.SuperPause.IsActive?SourceObjectPause.Super:SourceObjectPause.None,
            allowSpawns:false,stage:stage,knockoutCarry:outro);
}
