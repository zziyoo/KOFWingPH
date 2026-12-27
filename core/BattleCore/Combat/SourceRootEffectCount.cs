using System.Globalization;
using System.Text.Json;
namespace NewKOF.BattleCore.Combat;

public readonly record struct SourceOwnedEffectSite(int State,int Controller,int Animation);

public sealed partial class SourceObjectPlan
{
    private static bool OpeningInterval(JsonElement e)=>SourcePaletteBootstrap.Kind(e)=="binary" &&
        SourcePaletteBootstrap.Op(e)=="&&" && SourcePaletteBootstrap.Args(e) is [var lo,var hi] &&
        SourcePaletteBootstrap.Compare(lo,">=","roundstate",0) && SourcePaletteBootstrap.Compare(hi,"<=","roundstate",1);

    private static bool OpeningOrOwnedEffect(JsonElement e,out int id){
        id=-1;
        return SourcePaletteBootstrap.Kind(e) is "group" or "binary" && SourcePaletteBootstrap.Op(e)=="||" &&
            SourcePaletteBootstrap.Args(e) is [var opening,var eq] && OpeningInterval(opening) &&
            SourcePaletteBootstrap.Kind(eq)=="binary" && SourcePaletteBootstrap.Op(eq)=="=" &&
            SourcePaletteBootstrap.Args(eq) is [var count,var one] && SourcePaletteBootstrap.Literal(one,1) &&
            SourcePaletteBootstrap.Kind(count)=="numexplod" && SourcePaletteBootstrap.Op(count)=="" &&
            SourcePaletteBootstrap.Args(count) is [var number] && SourcePaletteBootstrap.Kind(number)=="number" &&
            int.TryParse(SourcePaletteBootstrap.Op(number),NumberStyles.None,CultureInfo.InvariantCulture,out id) && id>=0;
    }

    internal void ValidateOwnedEffectSources(FightRoster roster){
        foreach(var seat in _scopes.Keys)ValidateOwnedEffectSources(roster.Fighter(seat),seat);
    }

    internal void ValidateOwnedEffectSources(FighterDefinition fighter,int seat){
        if(!_scopes.TryGetValue(seat,out var scope))return;
        // This check is shared by sidecar registration, roster binding and direct simulation.
        if(scope.RoundEntry?.EffectSteps is not null && fighter.Moves.Any(m=>m.SourceProgram?.State==5900))
            throw new ArgumentException("An ordinary source move cannot alias its own native entry effect state.");
        foreach(var row in scope.Writes){
            if(row.OwnedEffectSources is not {} sources)continue;
            if(!_openingProviders.TryGetValue(seat,out var opening) || opening.Config?.OpeningHudWrites.LastOrDefault()!=row ||
                   !OpeningOrOwnedEffect(row.Condition,out int id))
                throw new ArgumentException("Owned effect sources require the actual retained root count writer.");
            var actual=fighter.Moves.Where(m=>m.SourceProgram is not null).Select(m=>m.SourceProgram!)
                    .SelectMany(p=>p.Controllers.Select((c,i)=>(p.State,Index:i,Row:c)))
                    .Where(x=>x.Row.Kind=="explod" && SourcePaletteBootstrap.Literal(x.Row.Values["id"],id))
                    .Select(x=>new SourceOwnedEffectSite(x.State,x.Index,int.Parse(SourcePaletteBootstrap.Op(x.Row.Values["anim"]),CultureInfo.InvariantCulture)))
                    .OrderBy(x=>x.State).ThenBy(x=>x.Controller).ToArray();
            if(actual.Length is 0 or >128 || actual.Select(x=>(x.State,x.Controller)).Distinct().Count()!=actual.Length || !actual.SequenceEqual(sources))
                throw new ArgumentException("Owned effect count must bind all actual same-seat root action producers in source order.");
        }
    }
}
