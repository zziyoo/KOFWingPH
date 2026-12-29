using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceObjectPlan
{
    private sealed record OpeningRetirement(SourceControllerProgram.Controller Decision,SourceControllerProgram.Controller Reset,
        SourceControllerProgram.Controller Increment,string Flag,string Counter,JsonElement ConfigOperand)
    {
        public bool Owns(SourceControllerProgram.Controller c)=>
            ReferenceEquals(c,Decision)||ReferenceEquals(c,Reset)||ReferenceEquals(c,Increment);
    }

    private static OpeningRetirement? BindOpeningRetirement(SourcePaletteBootstrap meta,SourceObjectDefinition reader)
    {
        if(!meta.OrderedRetirement)return null;
        var p=reader.Program;
        if(!reader.IndependentOfAirDuration || p.Controllers.Count<6 || !p.UsesOpeningStart)
            throw new ArgumentException("Conditional opening retirement needs real persistent source AIR and its Start command.");
        var decision=p.Controllers[1]; var reset=p.Controllers[2]; var add=p.Controllers[3];var end=p.Controllers[^1];
        static string Kind(JsonElement node)=>SourcePaletteBootstrap.Kind(node);
        static string Op(JsonElement node)=>SourcePaletteBootstrap.Op(node);
        static JsonElement[] Args(JsonElement node)=>SourcePaletteBootstrap.Args(node);
        static bool Group(JsonElement node,string op)=>Kind(node)=="group" && Op(node)==op;
        static bool Binary(JsonElement node,string op)=>Kind(node)=="binary" && Op(node)==op;
        static bool Number(JsonElement node,out int value) {
            value=0;
            return Kind(node)=="number" && int.TryParse(Op(node),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value);
        }
        bool OneWrite(SourceControllerProgram.Controller c,string kind,int value)=>
            c.Kind==kind && c.Values.Count==1 && SourcePaletteBootstrap.Literal(c.Values.Single().Value,value);
        if(!OneWrite(decision,"varset",1)||!OneWrite(reset,"varset",0)||!OneWrite(add,"varadd",1) ||
           !SourcePaletteBootstrap.Eq(reset.Condition,"roundstate",0) ||
           !SourcePaletteBootstrap.Compare(add.Condition,">=","roundstate",1))
            throw new ArgumentException("Conditional opening retirement needs the decision and later authored phase counter reset/increment.");
        string flag=decision.Values.Single().Key,counter=reset.Values.Single().Key;
        if(flag==counter || add.Values.Single().Key!=counter || end.Kind!="terminal" || !SourcePaletteBootstrap.Eq(end.Condition,flag,1) ||
           p.InitialVariables.GetValueOrDefault(flag,-1)!=0 || p.InitialVariables.GetValueOrDefault(counter,-1)!=0 ||
           !Group(decision.Condition,"&&") || Args(decision.Condition) is not [var gate,var options] ||
           !SourcePaletteBootstrap.Compare(gate,">=","roundstate",1) || !Group(options,"||") ||
           Args(options) is not [var start,var deadline] || Kind(start)!="command" || Op(start)!="pressStart" ||
           !Binary(deadline,">=") || Args(deadline) is not [var previous,var sum] ||
           !SourcePaletteBootstrap.Scalar(previous,counter) || !Binary(sum,"+") || Args(sum) is not [var product,var offset] ||
           !Binary(product,"*") || Args(product) is not [var reference,var factor] || Kind(reference)!="currenthelpervar" ||
           Args(reference) is not [_,_,var min,var max] || !Number(factor,out int k) || !Number(offset,out int b) ||
           !Number(min,out int low) || !Number(max,out int high) || k is <1 or >60 || b is <1 or >60 ||
           low<0 || (long)high*k+b>=NewKOF.BattleCore.State.SourceOpeningTimeline.MaxOrderedIntroTicks)
            throw new ArgumentException("Unproved grouped conditional opening retirement, Start or actual local deadline.");
        return new(decision,reset,add,flag,counter,reference);
    }

    internal bool HasOrderedOpeningRetirement=>_openingProviders.Values.Any(p=>p.Retirement is not null);

    private bool AcceptsOpeningStart(SourceObjectInstance i) =>
        _openingProviders.TryGetValue(i.OwnerSeat,out var info) && info.Retirement is not null &&
        i.DefinitionId==info.Rule.TargetDefinitionId;
}
