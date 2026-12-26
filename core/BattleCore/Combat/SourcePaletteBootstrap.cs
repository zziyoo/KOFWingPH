using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Exact selected ACT identity sealed in both isolated fighter and matching source sidecar.</summary>
public sealed record SourcePaletteBootstrap(int SourceId,int SelectedAct,int ModeSlot,string ActSha256,string VisualId)
{
    // Optional only for persisted instant/inert F54 metadata. Timed input
    // requires the compiler's explicit authored control/birth eligibility proof.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ControlLockedOnEntry { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool FirstTeamSidePreIntro { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? OpeningConfigSourceId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool OrderedRetirement { get; init; }
    internal static SourcePaletteBootstrap Read(JsonElement row)
    {
        if(row.ValueKind!=JsonValueKind.Object)throw new ArgumentException("Invalid opening palette metadata.");
        string[] keys=["sourceId","selectedAct","modeSlot","actSha256","visualId"];
        bool hasControl=row.TryGetProperty("controlLockedOnEntry",out var control);
        bool hasPreIntro=row.TryGetProperty("firstTeamSidePreIntro",out var preIntro);
        bool hasConfig=row.TryGetProperty("openingConfigSourceId",out var config);
        bool hasRetirement=row.TryGetProperty("orderedRetirement",out var retirement);
        string[] known=[..keys,..(hasControl?new[]{"controlLockedOnEntry"}:[]),
            ..(hasPreIntro?new[]{"firstTeamSidePreIntro"}:[]),..(hasConfig?new[]{"openingConfigSourceId"}:[]),
            ..(hasRetirement?new[]{"orderedRetirement"}:[])];
        if(row.EnumerateObject().Count()!=known.Length ||
           !row.EnumerateObject().Select(p=>p.Name).ToHashSet(StringComparer.Ordinal).SetEquals(known) ||
           hasControl && control.ValueKind!=JsonValueKind.True ||
           hasPreIntro && (!hasControl || preIntro.ValueKind!=JsonValueKind.True) ||
           hasConfig && (!hasPreIntro || config.ValueKind!=JsonValueKind.Number || !config.TryGetInt32(out int id) || id<=0) ||
           hasRetirement && (!hasConfig || retirement.ValueKind!=JsonValueKind.True))
            throw new ArgumentException("Invalid opening palette metadata/control proof.");
        var result=new SourcePaletteBootstrap(row.GetProperty(keys[0]).GetInt32(),row.GetProperty(keys[1]).GetInt32(),
            row.GetProperty(keys[2]).GetInt32(),row.GetProperty(keys[3]).GetString()??"",row.GetProperty(keys[4]).GetString()??"")
            { ControlLockedOnEntry=hasControl, FirstTeamSidePreIntro=hasPreIntro,OpeningConfigSourceId=hasConfig?config.GetInt32():null,OrderedRetirement=hasRetirement };
        if(result.SourceId<0 || result.OpeningConfigSourceId==result.SourceId || result.SelectedAct is <1 or >12 || result.ModeSlot is <0 or >=60 ||
           result.ActSha256 is not {Length:64} || result.ActSha256.Any(c=>c is not (>= '0' and <= '9' or >= 'a' and <= 'f')) ||
           !SourceObjectDefinition.ValidId(result.VisualId))
            throw new ArgumentException("Opening palette needs a valid source helper, selected ACT and visual binding.");
        return result;
    }

    internal static string Kind(JsonElement n)=>n.GetProperty("kind").GetString()!;
    internal static string Op(JsonElement n)=>n.GetProperty("value").GetString()!;
    internal static JsonElement[] Args(JsonElement n)=>n.GetProperty("args").EnumerateArray().ToArray();
    internal static bool Literal(JsonElement n,int i) =>
        Kind(n)=="number" && int.TryParse(Op(n),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int value) && value==i;
    internal static bool Scalar(JsonElement n,string symbol)=>Kind(n)=="symbol" && Op(n)==symbol;
    internal static bool Eq(JsonElement n,string symbol,int value)=>Compare(n,"=",symbol,value);
    internal static bool Compare(JsonElement n,string op,string symbol,int value)=>
        Kind(n)=="binary" && Op(n)==op && Args(n) is [var a,var b] && Scalar(a,symbol) && Literal(b,value);
    internal static bool TryTime(JsonElement n,out int tick)
    {
        tick=0;
        return Kind(n)=="binary" && Op(n)=="=" && Args(n) is [var a,var b] && Scalar(a,"time") &&
            Kind(b)=="number" && int.TryParse(Op(b),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out tick);
    }
    internal static IEnumerable<JsonElement> Terms(JsonElement n)=>
        (Kind(n) is "binary" or "group") && Op(n)=="&&"?Args(n).SelectMany(Terms):[n];
    internal static bool ReadsPalette(JsonElement n)=>Scalar(n,"palno") || Args(n).Any(ReadsPalette);
    internal static bool ReadsRoundState(JsonElement n)=>Scalar(n,"roundstate") || Args(n).Any(ReadsRoundState);
    internal static bool ModeZero(JsonElement n,int slot)=>
        Kind(n)=="binary" && Op(n)=="=" && Args(n) is [var a,var b] && Kind(a)=="rootvar" && Op(a)=="var" &&
        Args(a) is [var i,var lo,var hi] && Literal(i,slot) && Literal(b,0) &&
        int.Parse(Op(lo),CultureInfo.InvariantCulture)<=0 && int.Parse(Op(hi),CultureInfo.InvariantCulture)>0;
    internal static bool MissingHelper(JsonElement n,int id)=>
        Kind(n)=="binary" && Op(n)=="=" && Args(n) is [var a,var b] && Kind(a)=="numhelper" &&
        Args(a) is [var i] && Literal(i,id) && Literal(b,0);
    internal static bool RootOnly(JsonElement n)=>
        Kind(n)=="unary" && Op(n)=="!" && Args(n) is [var a] && Scalar(a,"ishelper");
    internal static bool FitsModeDomain(JsonElement n,int slot,int largestMode)
    {
        var a=Args(n);
        if(Kind(n)=="rootvar" && Op(n)=="var" && a is [var index,var lo,var hi] && Literal(index,slot))
            return int.Parse(Op(lo),CultureInfo.InvariantCulture)<=0 &&
                   int.Parse(Op(hi),CultureInfo.InvariantCulture)>=largestMode;
        return a.All(child=>FitsModeDomain(child,slot,largestMode));
    }
}

public sealed partial class SourceObjectPlan
{
    private sealed record OpeningProvider(SourceObjectSpawnRule Rule,SourcePaletteBootstrap Palette,
        IReadOnlySet<int> ProvenModes,bool InputWindow,OpeningConfig? Config,OpeningRetirement? Retirement);
    private readonly Dictionary<int,OpeningProvider> _openingProviders=new();

    // The loader rejects bypasses in the complete executable sidecar as well
    // as the source compile. Other -2 programs are not run by opening input.
    private void BindOpeningPaletteProviders()
    {
        for(int seat=0;seat<2;seat++){
            var scope=_scopes.GetValueOrDefault(seat);
            if(scope?.OpeningPalette is not {} meta)continue;
            var slot=SourceRootIntegerBank.Key(meta.ModeSlot);
            if(scope.NativeIntegers?.Slots.Contains(meta.ModeSlot)!=true ||
               _automaticPrograms[seat]?.OpeningPalette!=meta || _automaticPrograms[seat]?.RootModeSlots.Contains(slot)!=true)
                throw new ArgumentException("Opening palette requires the matching source root owner and owned mode slot.");
            var candidates=_rules.Where(r=>r.OwnerSeat==seat && _defs[r.TargetDefinitionId].SourceId==meta.SourceId).ToArray();
            if(candidates is not [var rule] || rule.Phase!=SourceObjectSpawnRule.Timing.GlobalTick ||
               rule.IgnoreHitPause || rule.PauseClock is not {} allowance || rule.Condition is not {} guard)
                throw new ArgumentException("Opening palette requires one exact ordinary direct GlobalTick Helper.");
            var clauses=SourcePaletteBootstrap.Terms(guard).ToArray();
            int openingPhase=meta.FirstTeamSidePreIntro?0:1;
            if(meta.FirstTeamSidePreIntro && (!meta.ControlLockedOnEntry || meta.ModeSlot<scope.NativeIntegers.PersistFrom))
                throw new ArgumentException("First-team-side pre-intro requires a timed bootstrap with a retained native mode slot.");
            if(clauses.Length!=5 || !clauses.Any(c=>SourcePaletteBootstrap.Eq(c,"roundstate",openingPhase)) ||
               !(meta.FirstTeamSidePreIntro?clauses.Any(c=>SourcePaletteBootstrap.Eq(c,"roundsexisted",0)):
                   clauses.Any(c=>SourcePaletteBootstrap.ModeZero(c,meta.ModeSlot))) ||
               !clauses.Any(c=>SourcePaletteBootstrap.MissingHelper(c,meta.SourceId)) ||
               !clauses.Any(c=>SourcePaletteBootstrap.RootOnly(c)) || !clauses.Any(c=>SourcePaletteBootstrap.Scalar(c,"alive")))
                throw new ArgumentException("Unproved opening palette creator RoundState or root/slot guard.");
            var def=_defs[rule.TargetDefinitionId];
            if(def.Combat is not null || def.Phases is not null || def.Machine?.States.Count>1 ||
               def.Program.InitialStateType!="S" || def.Program.InitialPhysics!="N" || def.Program.InitialMoveType!="I" ||
               def.Program.HasMotion || def.Program.SourceFloatMotion ||
               _rules.Any(r=>r.ParentDefinitionId==def.Id) || def.Program.Controllers.Count<2 ||
               def.Program.Controllers[^1] is not {Kind:"terminal"})
                throw new ArgumentException("Opening palette must use one independent inert helper birth and retirement.");
            if(def.Program.Controllers.Any(c=>c.Persistent!=1 || c.IgnoreHitPause))
                throw new ArgumentException("Opening palette must use the ordinary birth controller phase.");
            var retirement=BindOpeningRetirement(meta,def);
            if(!SourcePaletteBootstrap.TryTime(def.Program.Controllers[^1].Condition,out int end) && retirement is null)
                throw new ArgumentException("Opening palette needs its proved authored retirement condition.");
            var config=BindOpeningConfig(seat,meta,rule,def,retirement);
            bool inputWindow=def.Input is not null;
            if(meta.ControlLockedOnEntry!=inputWindow)
                throw new ArgumentException("Timed opening requires exactly its authored Helper control and birth -1 proof.");
            string? latch=null;
            int firstWriter=0;
            if(inputWindow){
                if(retirement is null && (end<1 || end>=BattleSession.MaxOpeningInputSamples) || allowance.PauseMoveTime<0 || allowance.SuperMoveTime<0 ||
                   rule.Space is {FacingFactor:not 1} ||
                   !def.IndependentOfAirDuration && end>=def.Program.TotalFrames ||
                   def.Input is not {FaceOpponent:false,SampleDuring:SourceObjectPause.None,AdvanceDuring:SourceObjectPause.None,Channels:[var channel]})
                    throw new ArgumentException("Input opening needs explicit finite clocks, parent birth and a bounded authored opening window.");
                var setter=def.Program.Controllers[0];
                latch=channel.Slot;
                var setTerms=SourcePaletteBootstrap.Terms(setter.Condition).ToArray();
                bool Command(JsonElement node,string token)=>SourcePaletteBootstrap.Kind(node)=="command" &&
                    SourcePaletteBootstrap.Op(node)==token && SourcePaletteBootstrap.Args(node).Length==0;
                if(setter.Kind!="varset" || setter.Values.Count!=1 || !setter.Values.TryGetValue(latch,out var latchValue) ||
                   !SourcePaletteBootstrap.Literal(latchValue,1) || setTerms.Length!=2 ||
                   !setTerms.Any(t=>Command(t,channel.Edge)) || !setTerms.Any(t=>Command(t,"holdfwd")) ||
                   def.Program.InitialVariables.Count!=(retirement is not null?3:config is null?1:2) ||
                   latch==retirement?.Flag || latch==retirement?.Counter || latch==config?.CaptureSlot ||
                   def.Program.InitialVariables.GetValueOrDefault(latch,-1)!=0)
                    throw new ArgumentException("Input opening requires one actual zero-based independent latch and physical command.");
                firstWriter=1;
            }
            else if(end!=0 || allowance!=new SourceHelperAllowance(0,0))
                throw new ArgumentException("Inert palette opening needs the ordinary zero-budget birth phase.");
            var modes=new Dictionary<(int Palette,bool Input),int>();
            foreach(var c in def.Program.Controllers.Skip(firstWriter).Take(def.Program.Controllers.Count-1-firstWriter)){
                if(retirement?.Owns(c)==true || config is not null && ReferenceEquals(c,config.Capture))continue;
                if(!inputWindow && c.Kind=="varset" && c.Values.Count==1 &&
                   c.Values.Values.All(v=>SourcePaletteBootstrap.Kind(v)=="number") &&
                   (SourcePaletteBootstrap.Literal(c.Condition,1) || SourcePaletteBootstrap.Eq(c.Condition,"time",0)))
                    continue; // literal local helper variable; deliberately not a root writer
                var terms=SourcePaletteBootstrap.Terms(c.Condition).ToArray();
                var palettes=Enumerable.Range(1,12).Where(p=>terms.Any(t=>SourcePaletteBootstrap.Eq(t,"palno",p))).ToArray();
                bool requested=latch is not null && terms.Any(t=>SourcePaletteBootstrap.Compare(t,">",latch,0));
                if(c.Kind!="parentvarset" || c.Values.Count!=1 || !c.Values.TryGetValue(slot,out var value) ||
                   SourcePaletteBootstrap.Kind(value)!="number" || !int.TryParse(SourcePaletteBootstrap.Op(value),out int mode) || mode<=0 ||
                   terms.Length!=(inputWindow?3:2) || !terms.Any(t=>retirement is not null?SourcePaletteBootstrap.Eq(t,retirement.Flag,1):SourcePaletteBootstrap.Eq(t,"time",end)) ||
                   inputWindow && !requested && !terms.Any(t=>SourcePaletteBootstrap.Eq(t,latch!,0)) ||
                   palettes is not [var palette] || !modes.TryAdd((palette,requested),mode))
                    throw new ArgumentException("Opening palette needs an actual positive parent write per disjoint palette/input branch.");
            }
            if(!modes.TryGetValue((meta.SelectedAct,false),out _) ||
               inputWindow && modes.Keys.Any(k=>!modes.ContainsKey((k.Palette,!k.Input))))
                throw new ArgumentException("Selected ACT has no total opening parent mode writer set.");
            var selectedModes=modes.Where(kv=>kv.Key.Palette==meta.SelectedAct).Select(kv=>kv.Value).ToHashSet();
            int largest=modes.Values.Max();
            if(!SourcePaletteBootstrap.FitsModeDomain(guard,meta.ModeSlot,largest) ||
               !_automaticPrograms[seat]!.Program.NeutralExpressions.All(e=>SourcePaletteBootstrap.FitsModeDomain(e,meta.ModeSlot,largest)))
                throw new ArgumentException("Opening mode operands do not admit the actually authored parent value range.");
            bool LiveOnly(JsonElement e)=>SourcePaletteBootstrap.Terms(e).Any(t=>SourcePaletteBootstrap.Eq(t,"roundstate",2));
            if(scope.Writes.Any(w=>w.Slot==slot || config?.ParentSlots.Contains(w.Slot)==true || !LiveOnly(w.Condition) && config?.OpeningHudWrites.Contains(w)!=true) ||
               _rules.Any(r=>r.OwnerSeat==seat && r.Phase==SourceObjectSpawnRule.Timing.GlobalTick && !ReferenceEquals(r,rule) &&
                   !ReferenceEquals(r,config?.Rule) && !LiveOnly(r.Condition!.Value)) ||
               _rules.Any(r=>!ReferenceEquals(r,rule) && !ReferenceEquals(r,config?.Rule) && r.OwnerSeat==seat &&
                   _defs[r.TargetDefinitionId].Programs.Any(p=>p.Controllers.Any(c=>
                       (c.Kind is "parentvarset" or "parentvaradd") &&
                       c.Values.Keys.Any(k=>k==slot || config?.ParentSlots.Contains(k)==true)))))
                throw new ArgumentException("Opening palette needs live-only unrelated controls and no competing parent mode writer.");
            _openingProviders.Add(seat,new(rule,meta,selectedModes,inputWindow,config,retirement));
        }
        foreach(var def in _defs.Values) {
            if(def.Programs.Any(p=>p.BarController.HasValue) &&
               (!_rules.Any(r=>r.TargetDefinitionId==def.Id) ||
                _rules.Where(r=>r.TargetDefinitionId==def.Id).Any(r=>r.OwnerSeat is not int owner ||
                    !_openingProviders.TryGetValue(owner,out var proof) || !ReferenceEquals(proof.Config?.Rule,r))))
                throw new ArgumentException("Global bar assertion requires an exact independently clocked configuration owner on each seat.");
            if(def.Programs.Any(p=>p.UsesOpeningStart) &&
               !_openingProviders.Values.Any(p=>p.Retirement is not null && p.Rule.TargetDefinitionId==def.Id))
                throw new ArgumentException("Physical Start is only admitted by an actual ordered opening decision.");
            if(def.Programs.Any(p=>p.UsesCurrentHelperRead) &&
               !_openingProviders.Values.Any(p=>p.Config is not null && p.Rule.TargetDefinitionId==def.Id))
                throw new ArgumentException("A current Helper variable read needs the exact earlier own opening configuration.");
            if(def.Programs.Any(p=>p.Controllers.Any(c=>SourcePaletteBootstrap.ReadsPalette(c.Condition) ||
                   c.Values.Values.Any(SourcePaletteBootstrap.ReadsPalette))) &&
               !_openingProviders.Values.Any(p=>p.Rule.TargetDefinitionId==def.Id))
                throw new ArgumentException("PalNo is only admitted on the exact selected-ACT opening provider.");
        }
        foreach(var (seat,sites) in _sites)
            if(!_openingProviders.ContainsKey(seat) && _scopes[seat].RepeatOwnedLocalRetainedOutro!=true && (sites.Any(s=>s.Write is {} w?
                SourcePaletteBootstrap.ReadsRoundState(w.Condition) || SourcePaletteBootstrap.ReadsRoundState(w.Value):
                SourcePaletteBootstrap.ReadsRoundState(s.Palette?.Condition??s.Spawn!.Condition!.Value)) ||
                _scopes[seat].Guards.Any(g=>SourcePaletteBootstrap.ReadsRoundState(g.Condition))))
                throw new ArgumentException("Global RoundState is only admitted with a proved opening owner.");
    }

    internal bool HasOpeningPaletteBootstrap=>_openingProviders.Count>0;
    internal bool HasTeamPreIntroBootstrap=>_openingProviders.Values.Any(p=>p.Palette.FirstTeamSidePreIntro);
    private bool IsOpeningSpawn(SourceObjectSpawnRule rule) =>
        rule.OwnerSeat is int seat && _openingProviders.TryGetValue(seat,out var proof) && ReferenceEquals(rule,proof.Rule);
    private bool IsOpeningProvider(SourceObjectInstance item) =>
        _openingProviders.TryGetValue(item.OwnerSeat,out var proof) && proof.Rule.TargetDefinitionId==item.DefinitionId;
    private bool OpeningComplete(BattleState state,int seat,OpeningProvider proof) =>
        state.SourceObjects?.RootVariables?[seat].TryGetValue(SourceRootIntegerBank.Key(proof.Palette.ModeSlot),out int mode)==true &&
        proof.ProvenModes.Contains(mode) &&
        (!proof.InputWindow || !state.SourceObjects.Instances.Any(o=>o.OwnerSeat==seat && IsOpeningProvider(o)));
    internal void RequireOpeningPalette(BattleState state)
    {
        foreach(var (seat,proof) in _openingProviders)
            if(!OpeningComplete(state,seat,proof))
                throw new ArgumentException("The required authored opening palette helper has not completed for this root.");
    }
    internal SourceObjectsState? AdvanceOpeningPalette(BattleState state,FrameInput input,StageDefinition stage,
        int matchPhase=1,SourceTeamRoundAges? ages=null,SourceRandomFrame? random=null)
    {
        if(!HasOpeningPaletteBootstrap)return state.SourceObjects;
        if(state.SuperPause.IsActive || state.ScriptedPause.IsActive){
            // Pre-fight PrimeOpeningInputs does not advance the host's global
            // pause countdowns. Do not run the helper against an unthawable
            // synthetic freeze. This domain does not claim a full intro host.
            if(_openingProviders.Any(p=>p.Value.InputWindow && !OpeningComplete(state,p.Key,p.Value)))
                throw new NotSupportedException("Input opening does not admit active global pause before its authored completion.");
            return state.SourceObjects;
        }
        if(state.Fighters.Any(f=>f.SourceNeutral is not null || f.IsInMove || f.HitstopRemainingFrames>0))
            return state.SourceObjects;
        var prior=state.SourceObjects;
        ValidateStart(prior);
        if(prior is null || prior.Instances.Any(i=>!IsOpeningConfigProvider(i) && (!IsOpeningProvider(i) || !_openingProviders[i.OwnerSeat].InputWindow)))
            throw new ArgumentException("Opening palette requires real root birth and only its authored opening helper population.");
        var accepted=new HashSet<SourceObjectSpawnRule>();
        Dictionary<string,int>[]? authoredBanks=null;
        int scans=0;
        foreach(var (seat,provider) in _openingProviders.OrderBy(p=>p.Key)){
            var counts=(int id)=>prior.CountOwned(seat,id);
            foreach(var site in _sites[seat]){
                if(site.Write is {} writer && provider.Config?.OpeningHudWrites.Contains(writer)==true){
                    if(++scans>_controllerBudget)throw new InvalidOperationException("Source opening controller budget exceeded.");
                    authoredBanks??=CopyBanks(prior);
                    ExecuteGlobalWrite(_defs[provider.Config.Rule.TargetDefinitionId].Program,writer,state,seat,
                        counts,authoredBanks[seat],input.ForPlayer(seat),matchPhase);
                    continue;
                }
                if(site.Spawn is not {} r ||
                   (!ReferenceEquals(r,provider.Rule) && !ReferenceEquals(r,provider.Config?.Rule)))continue;
                if(++scans>_controllerBudget)throw new InvalidOperationException("Source opening controller budget exceeded.");
                if(ReferenceEquals(r,provider.Rule) && matchPhase!=(provider.Palette.FirstTeamSidePreIntro?0:1))continue;
                if(_defs[r.TargetDefinitionId].Program.GlobalValue(r.Condition!.Value,state,seat,counts,
                    authoredBanks is null?prior.RootVariables![seat]:authoredBanks[seat],matchPhase:matchPhase,roundsExisted:ages?.ForSeat(seat))!=0)
                    accepted.Add(r);
            }
        }
        if(accepted.Count==0 && prior.Instances.Count==0 && authoredBanks is null)return prior;
        var view=authoredBanks is null?prior:new SourceObjectsState(_fingerprint,prior.NextInstanceId,prior.Instances,_inputModel,
            _combatModel,authoredBanks,_pauseClockModel,_spaceModel,_machineModel,_floatMotionModel) {
                Explods=prior.Explods,PhaseModel=prior.PhaseModel,Signals=prior.Signals,Assertions=prior.Assertions,BarAssertion=prior.BarAssertion};
        var after=Advance(state,state.Fighters,input,allowSpawns:false,stage:stage,
            global:new(view,accepted,scans),openingPhase:matchPhase,random:random);
        if(after.Instances.Any(i=>!IsOpeningConfigProvider(i) && (!IsOpeningProvider(i) || !_openingProviders[i.OwnerSeat].InputWindow)))
            throw new InvalidOperationException("Opening palette helper did not complete its authored lifetime.");
        return after;
    }
    private int? OpeningPaletteFor(SourceObjectInstance receiver,bool opening) =>
        opening && _openingProviders.TryGetValue(receiver.OwnerSeat,out var proof) && proof.Rule.TargetDefinitionId==receiver.DefinitionId
            ?proof.Palette.SelectedAct:null;
}
