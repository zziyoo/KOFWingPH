using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceObjectPlan
{
    private sealed record OpeningConfig(SourceObjectSpawnRule Rule,int SourceId,string? CaptureSlot,string ReadSlot,
        SourceControllerProgram.Controller? Capture,IReadOnlySet<string> ParentSlots,IReadOnlyList<SourceRootWrite> OpeningHudWrites);

    private OpeningConfig? BindOpeningConfig(int seat,SourcePaletteBootstrap meta,SourceObjectSpawnRule readerRule,
        SourceObjectDefinition reader,OpeningRetirement? retirement)
    {
        if(meta.OpeningConfigSourceId is not int id)return null;
        var sites=_sites[seat];
        var calls=sites.Where(s=>s.Spawn is {} r && _defs[r.TargetDefinitionId].SourceId==id).ToArray();
        if(calls is not [var creator] || creator.Spawn is not {} rule ||
           sites.Single(s=>ReferenceEquals(s.Spawn,readerRule)).Order<=creator.Order ||
           _rules.Count(r=>r.OwnerSeat==seat && _defs[r.TargetDefinitionId].SourceId==id)!=1 ||
           rule.IgnoreHitPause || rule.PauseClock is not {} clock || clock.PauseMoveTime<0 || clock.SuperMoveTime<0 ||
           rule.Space is {FacingFactor:not 1} || rule.Condition is not {} condition)
            throw new ArgumentException("Opening configuration needs one ordinary same-owner creator before its exact reader.");
        var terms=SourcePaletteBootstrap.Terms(condition).ToArray();
        if(terms.Length!=3 || !terms.Any(t=>SourcePaletteBootstrap.MissingHelper(t,id)) ||
           !terms.Any(SourcePaletteBootstrap.RootOnly) || !terms.Any(t=>SourcePaletteBootstrap.Scalar(t,"alive")))
            throw new ArgumentException("Opening configuration requires the actual direct living-root and own population guard.");
        var config=_defs[rule.TargetDefinitionId];
        var p=config.Program;
        if(config.Input is not null || config.Combat is not null ||
           (config.Presentation && p.OwnProjection is not {LocalTick:null}) || config.Phases is not null ||
           config.Machine?.States.Count>1 || !config.IndependentOfAirDuration || p.InitialStateType!="S" ||
           p.InitialMoveType!="I" || p.InitialPhysics!="N" || p.InitialVelocitySet || p.HasMotion ||
           _rules.Any(r=>r.ParentDefinitionId==config.Id))
            throw new ArgumentException("Opening configuration requires an independent persistent idle own program.");

        var reads=reader.Program.Controllers.Where(c=>HasCurrentHelperRead(c.Condition)||
            c.Values.Values.Any(HasCurrentHelperRead)).ToArray();
        if(reads is not [var read] || (retirement is null ? HasCurrentHelperRead(read.Condition) || read.Kind!="varset" ||
           !SourcePaletteBootstrap.Literal(read.Condition,1) || read.Values.Count!=1 : !ReferenceEquals(read,retirement.Decision)))
            throw new ArgumentException("Opening configuration requires one ordered capture into its own slot.");
        string? capture=retirement is null?read.Values.Single().Key:null;
        var operand=retirement?.ConfigOperand??read.Values.Single().Value;
        if(SourcePaletteBootstrap.Kind(operand)!="currenthelpervar" ||
           SourcePaletteBootstrap.Args(operand) is not [var source,var index,var lo,var hi] ||
           !SourcePaletteBootstrap.Literal(source,id) || (capture is not null && reader.Program.InitialVariables.GetValueOrDefault(capture,-1)!=0) ||
           reader.Program.InitialVariables.Keys.Any(k=>!OpeningIntegerSlot(k)))
            throw new ArgumentException("Opening configuration reader needs its true initialized own actor and integer slot.");
        string key="var("+SourcePaletteBootstrap.Op(index)+")";
        var written=new HashSet<string>(StringComparer.Ordinal);
        var parent=new HashSet<string>(StringComparer.Ordinal);
        var values=new List<int>{0};
        IReadOnlyList<SourceRootWrite> openingHudWrites=[];
        bool initialized=false;
        for(int site=0;site<p.Controllers.Count;site++){
            var c=p.Controllers[site];
            if(p.OwnProjection is {} own && own.Controller==site) {
                if(own.LocalTick is not null)throw new ArgumentException("Opening configuration requires unconditional own presentation.");
                continue;
            }
            if(p.OwnHitFilter is {} filter && filter.Schedule.Controller==site) {
                if(filter.Schedule.LocalTick is not null)throw new ArgumentException("Opening configuration requires unconditional own NotHitBy.");
                continue;
            }
            if(p.BarController==site) {
                var hudSlot=p.BarRootSlot!;
                var scope=_scopes[seat];
                var writes=scope.Writes.Where(w=>w.Slot==hudSlot).ToArray();
                var owned=_rules.Where(r=>r.OwnerSeat==seat).Select(r=>r.TargetDefinitionId).ToHashSet(StringComparer.Ordinal);
                int before;
                do {
                    before=owned.Count;
                    foreach(var siteRule in _rules)
                        if(siteRule.ParentDefinitionId is {} parentId && owned.Contains(parentId))owned.Add(siteRule.TargetDefinitionId);
                } while(owned.Count!=before);
                if(scope.NativeIntegers is not {} native || !native.Keys.Contains(hudSlot) ||
                   !writes.Any(w=>SourcePaletteBootstrap.Literal(w.Value,1)) ||
                   writes.Any(w=>w.Add || !(SourcePaletteBootstrap.Literal(w.Value,0) || SourcePaletteBootstrap.Literal(w.Value,1))) ||
                   owned.SelectMany(id=>_defs[id].Programs).SelectMany(q=>q.Controllers)
                       .Any(row=>(row.Kind is "parentvarset" or "parentvaradd") && row.Values.ContainsKey(hudSlot)))
                    throw new ArgumentException("Global bar assertion needs an actual binary same-seat root writer with native initialization.");
                if(native.Slots.Any(index=>index>=native.PersistFrom && SourceRootIntegerBank.Key(index)==hudSlot)){
                    if(writes is not [var clear,var set] || clear.IgnoreHitPause || !set.IgnoreHitPause ||
                       !SourcePaletteBootstrap.Literal(clear.Condition,1) || !SourcePaletteBootstrap.Literal(clear.Value,0) ||
                       !SourcePaletteBootstrap.Literal(set.Value,1) || SourcePaletteBootstrap.Kind(set.Condition)!="binary" ||
                       SourcePaletteBootstrap.Op(set.Condition)!="&&" || SourcePaletteBootstrap.Args(set.Condition) is not [var loPhase,var hiPhase] ||
                       !SourcePaletteBootstrap.Compare(loPhase,">=","roundstate",0) || !SourcePaletteBootstrap.Compare(hiPhase,"<=","roundstate",1))
                        throw new ArgumentException("Retained HUD root requires the complete ordered ordinary clear and ignore-hitpause opening interval.");
                    openingHudWrites=Array.AsReadOnly(writes);
                }
                continue;
            }
            bool unconditional=SourcePaletteBootstrap.Literal(c.Condition,1);
            bool exact=SourcePaletteBootstrap.TryTime(c.Condition,out int tick) && tick is >=0 and <=3600;
            bool after=SourcePaletteBootstrap.Kind(c.Condition)=="binary" && SourcePaletteBootstrap.Op(c.Condition)==">=" &&
                SourcePaletteBootstrap.Args(c.Condition) is [var a,var b] &&
                SourcePaletteBootstrap.Scalar(a,"time") && SourcePaletteBootstrap.Kind(b)=="number" &&
                int.TryParse(SourcePaletteBootstrap.Op(b),out int at) && at is >=0 and <=3600;
            if(c.Kind is not ("varset" or "parentvarset") || c.Persistent!=1 || c.IgnoreHitPause ||
               c.Values.Count!=1 || !(unconditional||exact||after))
                throw new ArgumentException("Unproved opening configuration controller or numeric cadence.");
            var (slot,val)=c.Values.Single();
            if(!OpeningIntegerSlot(slot))
                throw new ArgumentException("Opening configuration writer requires an actual canonical integer slot.");
            int number=0;
            bool literal=SourcePaletteBootstrap.Kind(val)=="number" && int.TryParse(SourcePaletteBootstrap.Op(val),
                NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out number);
            if(!literal && (c.Kind!="varset" || !unconditional || !TryOpeningPowerEquality(val,out number)))
                throw new ArgumentException("Opening configuration needs a literal value or unconditional local checked integer power equality.");
            if(c.Kind=="parentvarset") {
                string mode=SourceRootIntegerBank.Key(meta.ModeSlot);
                if(!unconditional || slot==mode || _scopes[seat].NativeIntegers?.Keys.Contains(slot)!=true || !parent.Add(slot))
                    throw new ArgumentException("Opening configuration requires an unconditional unique native parent write outside the mode slot.");
                continue;
            }
            if(p.InitialVariables.GetValueOrDefault(slot,-1)!=0)
                throw new ArgumentException("Opening configuration local writer requires its own initialized slot.");
            written.Add(slot);
            if(slot!=key)continue;
            values.Add(number);
            initialized|=unconditional || exact && tick==0;
        }
        if(!initialized || !written.SetEquals(p.InitialVariables.Keys) || !SourcePaletteBootstrap.Literal(lo,values.Min()) ||
           !SourcePaletteBootstrap.Literal(hi,values.Max()))
            throw new ArgumentException("Opening configuration read range must match its actual initialized writer values.");
        return new(rule,id,capture,key,retirement is null?read:null,parent,openingHudWrites);
    }

    private static bool TryOpeningPowerEquality(JsonElement expression,out int number)
    {
        number=0;
        if(SourcePaletteBootstrap.Kind(expression)!="binary" || SourcePaletteBootstrap.Op(expression)!="=" ||
           SourcePaletteBootstrap.Args(expression) is not [var power,var compare] ||
           SourcePaletteBootstrap.Kind(power)!="binary" || SourcePaletteBootstrap.Op(power)!="**" ||
           SourcePaletteBootstrap.Args(power) is not [var baseValue,var exponentValue] ||
           !Atom(baseValue,out int n) || !Atom(exponentValue,out int exponent) || !Atom(compare,out int expected) ||
           !SourceControllerProgram.TryCheckedSourcePower(n,exponent,out int powerValue))return false;
        // This result witnesses the provider envelope; the VM still executes
        // the literal power and equality in the actual authored controller.
        number=powerValue==expected?1:0;
        return true;

        static bool Atom(JsonElement e,out int value) {
            value=0;
            string token=SourcePaletteBootstrap.Op(e);
            return SourcePaletteBootstrap.Kind(e)=="number" && SourcePaletteBootstrap.Args(e).Length==0 &&
                int.TryParse(token,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value) &&
                value!=int.MinValue && token==value.ToString(CultureInfo.InvariantCulture);
        }
    }

    private static bool OpeningIntegerSlot(string slot) => slot.Length is 6 or 7 &&
        slot.StartsWith("var(",StringComparison.Ordinal) && slot[^1]==')' &&
        int.TryParse(slot.AsSpan(4,slot.Length-5),NumberStyles.None,CultureInfo.InvariantCulture,out int n) &&
        n is >=0 and <60 && slot=="var("+n.ToString(CultureInfo.InvariantCulture)+")";

    private static bool HasCurrentHelperRead(JsonElement expression) =>
        SourcePaletteBootstrap.Kind(expression)=="currenthelpervar" || SourcePaletteBootstrap.Args(expression).Any(HasCurrentHelperRead);

    private bool IsOpeningConfigProvider(SourceObjectInstance item) =>
        _openingProviders.TryGetValue(item.OwnerSeat,out var info) && info.Config?.Rule.TargetDefinitionId==item.DefinitionId;

    private int ReadOpeningConfig(SourceObjectInstance reader,int sourceId,string slot,IReadOnlyList<SourceObjectInstance> actors)
    {
        if(!_openingProviders.TryGetValue(reader.OwnerSeat,out var owner) || owner.Config is not {} config ||
           reader.DefinitionId!=owner.Rule.TargetDefinitionId || config.SourceId!=sourceId || config.ReadSlot!=slot)
            throw new SourceObjectReadException(SourceHitDefFault.ForeignObject);
        SourceObjectInstance? found=null;
        bool other=false;
        foreach(var actor in actors){
            if(actor.SourceId!=sourceId)continue;
            if(actor.OwnerSeat!=reader.OwnerSeat){other=true;continue;}
            if(found is not null)throw new SourceObjectReadException(SourceHitDefFault.AmbiguousObject);
            found=actor;
        }
        if(found is null)throw new SourceObjectReadException(other?SourceHitDefFault.ForeignObject:SourceHitDefFault.MissingObject);
        if(found.DefinitionId!=config.Rule.TargetDefinitionId || found.RootFighterId!=reader.RootFighterId)
            throw new SourceObjectReadException(SourceHitDefFault.ForeignObject);
        if(found.InstanceId>=reader.InstanceId || found.StateTicks<1 ||
           !found.Execution.Variables.TryGetValue(slot,out int value))
            throw new SourceObjectReadException(SourceHitDefFault.UninitializedSlot);
        return value;
    }
}
