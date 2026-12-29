using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

/// <summary>Typed root global bank writes (legacy -2, explicit own -3). Slot declarations authorize storage, not a starting value.</summary>
public sealed record SourceRootWrite(int Order,bool Add,string Slot,JsonElement Condition,JsonElement Value,bool IgnoreHitPause=false){
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceOwnedEffectSite>? OwnedEffectSources {get;init;}
    // Zero is the legacy wire default, representing State -2.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Phase {get;init;}
}
public sealed record SourceCommandGuard(string CommandId,JsonElement Condition);
public sealed record SourceRootPaletteWrite(int Order,JsonElement Condition,SourcePaletteLiteral Tint,bool IgnoreHitPause);
public sealed class SourceRootScope
{
    public int Seat {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RootOnly {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool OwnMinusThree {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool OwnMinusThreeWithRootCreators {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedRootCreator {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedRootCreatorClock {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedRootParentWrite {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedRootParentPredicate {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedLocalPredicateStore {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedLocalHeaderDefaults {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedLocalIndependentAir {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedLocalParentSelect {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedLocalRetainedOutro {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedLocalNonretiringNeutral {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedLocalSingleTransition {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedLocalInheritedAnimation {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatOwnedLocalExplicitAnimationRestart {get;}
    internal bool IsIsolatedOwnBank=>RootOnly || OwnMinusThreeWithRootCreators;
    public IReadOnlyList<string> Slots {get;}
    public IReadOnlyList<SourceRootWrite> Writes {get;}
    public IReadOnlyList<SourceCommandGuard> Guards {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceRootIntegerBank? NativeIntegers {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourcePaletteBootstrap? OpeningPalette {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceNativeRoundEntry? RoundEntry {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceRootIdentity? Identity {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceRootPaletteWrite>? PaletteWrites {get;}
    public SourceRootScope(int seat,IEnumerable<string> slots,IEnumerable<SourceRootWrite> writes,IEnumerable<SourceCommandGuard> guards,
        SourceRootIntegerBank? nativeIntegers=null,SourcePaletteBootstrap? openingPalette=null,SourceNativeRoundEntry? roundEntry=null,SourceRootIdentity? identity=null,IEnumerable<SourceRootPaletteWrite>? paletteWrites=null,bool rootOnly=false,bool ownMinusThree=false,bool ownMinusThreeWithRootCreators=false,bool repeatOwnedRootCreator=false,bool repeatOwnedRootCreatorClock=false,bool repeatOwnedRootParentWrite=false,bool repeatOwnedRootParentPredicate=false,bool repeatOwnedLocalPredicateStore=false,bool repeatOwnedLocalHeaderDefaults=false,bool repeatOwnedLocalIndependentAir=false,bool repeatOwnedLocalParentSelect=false,bool repeatOwnedLocalRetainedOutro=false,bool repeatOwnedLocalNonretiringNeutral=false,bool repeatOwnedLocalSingleTransition=false,bool repeatOwnedLocalInheritedAnimation=false,
        bool repeatOwnedLocalExplicitAnimationRestart=false)
    {
        if(seat is not (0 or 1))throw new ArgumentException("Invalid root scope seat.");
        Seat=seat;RootOnly=rootOnly;OwnMinusThree=ownMinusThree;OwnMinusThreeWithRootCreators=ownMinusThreeWithRootCreators;RepeatOwnedRootCreator=repeatOwnedRootCreator;RepeatOwnedRootCreatorClock=repeatOwnedRootCreatorClock;RepeatOwnedRootParentWrite=repeatOwnedRootParentWrite;RepeatOwnedRootParentPredicate=repeatOwnedRootParentPredicate;RepeatOwnedLocalPredicateStore=repeatOwnedLocalPredicateStore;RepeatOwnedLocalHeaderDefaults=repeatOwnedLocalHeaderDefaults;RepeatOwnedLocalIndependentAir=repeatOwnedLocalIndependentAir;RepeatOwnedLocalParentSelect=repeatOwnedLocalParentSelect;RepeatOwnedLocalRetainedOutro=repeatOwnedLocalRetainedOutro;RepeatOwnedLocalNonretiringNeutral=repeatOwnedLocalNonretiringNeutral;RepeatOwnedLocalSingleTransition=repeatOwnedLocalSingleTransition;RepeatOwnedLocalInheritedAnimation=repeatOwnedLocalInheritedAnimation;
        RepeatOwnedLocalExplicitAnimationRestart=repeatOwnedLocalExplicitAnimationRestart;Slots=Array.AsReadOnly(slots.Take(121).Order(StringComparer.Ordinal).ToArray());
        Writes=Array.AsReadOnly(writes.Take(129).Select(w=>w with{Condition=w.Condition.Clone(),Value=w.Value.Clone(),OwnedEffectSources=w.OwnedEffectSources is {} sites?Array.AsReadOnly(sites.Take(129).ToArray()):null}).OrderBy(w=>w.Phase).ThenBy(w=>w.Order).ToArray());
        Guards=Array.AsReadOnly(guards.Take(129).Select(g=>g with{Condition=g.Condition.Clone()}).ToArray());
        RoundEntry=roundEntry;NativeIntegers=nativeIntegers;OpeningPalette=openingPalette;Identity=identity;
        if(paletteWrites is not null){
            var rows=paletteWrites.Take(129).Select(w=>w with {Condition=w.Condition.Clone()}).OrderBy(w=>w.Order).ToArray();
            if(rows.Length==0 || Writes.Count+rows.Length>128 || rows.Any(w=>w.Order<0 || w.Tint is null))
                throw new ArgumentException("Invalid static root PalFX scope or controller budget.");
            foreach(var row in rows)row.Tint.Validate();
            PaletteWrites=Array.AsReadOnly(rows);
        }
        var extended=(nativeIntegers?.FloatSlots??[]).Where(i=>i>=40).Select(i=>FormattableString.Invariant($"fvar({i})")).ToHashSet(StringComparer.Ordinal);
        if(extended.Count!=0 && Slots.Any(s=>!SourceSparseRootBank.Cell(s,out _,out _)))
            throw new ArgumentException("An extended root domain requires canonical numeric cell names.");
        if(Slots.Count>100+extended.Count || Slots.Any(s=>!SourceControllerProgram.IsSourceVariable(s) && !extended.Contains(s)) || Slots.Distinct().Count()!=Slots.Count ||
           Writes.Count>128 || Writes.Any(w=>w.Order<0 || !Slots.Contains(w.Slot)) || Guards.Count>128 ||
           NativeIntegers?.Keys.Any(k=>!Slots.Contains(k))==true || Guards.Any(g=>string.IsNullOrWhiteSpace(g.CommandId)) || Guards.Select(g=>g.CommandId).Distinct().Count()!=Guards.Count)
            throw new ArgumentException("Duplicate, invalid, or undeclared root control.");
        bool phased=OwnMinusThree || OwnMinusThreeWithRootCreators;
        if(Writes.Any(w=>w.Phase is not (0 or -3)) ||
            OwnMinusThreeWithRootCreators && (RootOnly || OwnMinusThree) ||
            RepeatOwnedRootCreator && !OwnMinusThreeWithRootCreators ||
            RepeatOwnedRootCreatorClock && !RepeatOwnedRootCreator ||
            RepeatOwnedRootParentWrite && !RepeatOwnedRootCreatorClock ||
            RepeatOwnedRootParentPredicate && !RepeatOwnedRootParentWrite ||
            RepeatOwnedLocalPredicateStore && !RepeatOwnedRootParentPredicate ||
            RepeatOwnedLocalHeaderDefaults && !RepeatOwnedLocalPredicateStore ||
            RepeatOwnedLocalIndependentAir && !RepeatOwnedLocalHeaderDefaults ||
            RepeatOwnedLocalParentSelect && !RepeatOwnedLocalIndependentAir ||
            RepeatOwnedLocalRetainedOutro && !RepeatOwnedLocalParentSelect ||
            RepeatOwnedLocalNonretiringNeutral && !RepeatOwnedLocalRetainedOutro ||
            RepeatOwnedLocalSingleTransition && !RepeatOwnedLocalNonretiringNeutral ||
            RepeatOwnedLocalInheritedAnimation && !RepeatOwnedLocalSingleTransition ||
            RepeatOwnedLocalExplicitAnimationRestart && (!RepeatOwnedLocalSingleTransition || RepeatOwnedLocalInheritedAnimation) ||
            OwnMinusThree && !RootOnly ||
            phased && (!Writes.Any(w=>w.Phase==-3) || !Writes.Any(w=>w.Phase==0)) ||
            !phased && Writes.Any(w=>w.Phase!=0))
            throw new ArgumentException("Own -3 requires an explicit isolated scope with real -3 and -2 writers.");
        if(IsIsolatedOwnBank && (NativeIntegers is null || NativeIntegers.FloatSlots is not null ||
            !Slots.ToHashSet(StringComparer.Ordinal).SetEquals(NativeIntegers.Keys) ||
            Writes.Count==0 || !Slots.ToHashSet(StringComparer.Ordinal).SetEquals(Writes.Select(w=>w.Slot)) ||
            OpeningPalette is not null || RoundEntry is not null || Identity is not null || PaletteWrites is not null ||
            Writes.Any(w=>w.OwnedEffectSources is not null)))
            throw new ArgumentException("Root-only base requires its declared and written integer cells without another runtime domain.");
    }
}
public sealed partial class SourceObjectPlan
{
    private sealed record GlobalSite(int Order,SourceRootWrite? Write,SourceObjectSpawnRule? Spawn,SourceRootPaletteWrite? Palette=null) { internal int Phase=>Write?.Phase??0; }
    internal int BufferedRootSeatMask {get; private set;}
    internal int ClockedRootSeatMask {get;private set;}
    internal bool UsesBufferedRootCommand => BufferedRootSeatMask!=0;
    private readonly Dictionary<int,SourceRootScope> _scopes=new();
    private readonly Dictionary<int,GlobalSite[]> _sites=new();
    private readonly Dictionary<int,int> _repeatOwnedIds=new();
    internal bool RequiresSourceGameTime {get;private set;}
    internal bool RequiresNativePaletteHost {get;private set;}
    internal bool HasRootPalette(int seat)=>_scopes.GetValueOrDefault(seat)?.PaletteWrites is not null;
    private bool HasRootPalettes=>_scopes.Values.Any(s=>s.PaletteWrites is not null);
    // A root-only scope already has a real authored neutral program. Use that
    // very program for checked global operands; never synthesize a Helper.
    private SourceControllerProgram GlobalProgram(int seat)=>_scopes.GetValueOrDefault(seat)?.IsIsolatedOwnBank==true
        ? _automaticPrograms[seat]!.Program : _defs.First().Value.Program;

    private void ValidateRootPaletteRoster(FightRoster roster){
        for(int seat=0;seat<2;seat++)if(HasRootPalette(seat)){
            var moves=roster.Fighter(seat).Moves;
            if(moves.Any(m=>m.SuperPause?.MoveTimeFrames>0))
                throw new ArgumentException("Root local PalFX first requires the ordinary nonmovable SuperPause scope.");
            if(moves.Any(m=>m.Projectiles.Count>0 || m.SourceProgram?.Controllers.Any(c=>c.Kind=="explod")==true))
                throw new ArgumentException("Unproved source root palette ownership for a projectile or action-created Explod.");
        }
    }
    private int _identityOpponentConsumers;
    private int _entryIdentityConsumers;
    private int _openingBranchIdentityConsumers;
    private readonly Func<string,string,bool>?[] _entryIdentityMatchers=new Func<string,string,bool>?[2];
    private readonly Func<string,string,bool>?[] _identityMatchers=new Func<string,string,bool>?[2];
    private void ValidateRootIdentityProviders(){
        // The bounded source 5900 P2 selector has exactly one eligible peer only
        // in this fresh ordinary two-actor native host. Never use Enemy as a
        // general replacement for P2 outside this entry pass.
        if(_entryIdentityConsumers!=0 && Enumerable.Range(0,2).Any(seat=>
            _scopes.GetValueOrDefault(seat) is not {RoundEntry:not null,Identity:not null}))
            throw new ArgumentException("Native entry identity needs both native root entry providers.");
        for(int seat=0;seat<2;seat++)
            if(_scopes.GetValueOrDefault(seat)?.RoundEntry?.OpeningBranches?.UsesIdentity==true)
                _openingBranchIdentityConsumers|=1<<seat;
        if(_openingBranchIdentityConsumers!=0&&Enumerable.Range(0,2).Any(seat=>
            _scopes.GetValueOrDefault(seat) is not {RoundEntry:{OpeningHost:true},Identity:not null}))
            throw new ArgumentException("Native opening branch identity needs both authored native root providers.");
        for(int seat=0;seat<2;seat++){
            if(((_entryIdentityConsumers|_openingBranchIdentityConsumers)&(1<<seat))!=0){
                int boundSeat=seat;
                _entryIdentityMatchers[seat]=(selector,literal)=>EntryIdentityMatches(boundSeat,selector,literal);
            }
            if((_identityOpponentConsumers&(1<<seat))!=0 && _scopes.GetValueOrDefault(1-seat)?.Identity is null)
                throw new ArgumentException("Source enemy identity predicate needs both bound root providers.");
            if(_scopes.GetValueOrDefault(seat)?.Identity is not null){
                int boundSeat=seat;
                _identityMatchers[seat]=(selector,literal)=>IdentityMatches(boundSeat,selector,literal);
            }
        }
    }
    private void ValidateRootIdentityRoster(FightRoster roster){
        foreach(var scope in _scopes.Values)
            if(scope.Identity is {} id && !string.Equals(id.FighterId,roster.Fighter(scope.Seat).FighterId,StringComparison.Ordinal))
                throw new ArgumentException("Source root identity belongs to a different roster fighter.");
    }
    internal Func<string,string,bool>? NativeOpeningBranchIdentityMatcher(int seat)=>
        (_openingBranchIdentityConsumers&(1<<seat))!=0?_entryIdentityMatchers[seat]:null;
    private bool IdentityMatches(int seat,string selector,string literal){
        int actor=selector.StartsWith("enemy.",StringComparison.Ordinal)?1-seat:seat;
        var target=_scopes.GetValueOrDefault(actor)?.Identity??throw new InvalidOperationException("Missing bound source root identity.");
        return target.Matches(selector,literal);
    }
    private bool EntryIdentityMatches(int seat,string selector,string literal){
        if(selector=="p2.name"){
            var actual=_scopes[1-seat].Identity!; // validated actual opposite native root
            return string.Equals(actual.Name,literal,StringComparison.OrdinalIgnoreCase);
        }
        return IdentityMatches(seat,selector,literal);
    }
    private void ValidateEntryIdentity(SourceRootScope scope,SourceControllerProgram program,JsonElement condition){
        program.ValidateGlobalGuard(condition,entryIdentity:true);
        bool found=false;
        void Visit(JsonElement n){
            string? kind=n.GetProperty("kind").GetString();
            if(kind=="identityeq"){found=true;return;}
            if(kind=="rootvar"){
                int slot=int.Parse(n.GetProperty("args")[0].GetProperty("value").GetString()!,
                    System.Globalization.CultureInfo.InvariantCulture);
                if(scope.NativeIntegers?.Slots.Contains(slot)!=true)
                    throw new ArgumentException("Native entry identity condition reads an unowned integer.");
            }
            foreach(var a in n.GetProperty("args").EnumerateArray())Visit(a);
        }
        Visit(condition);
        if(!found || scope.Identity is null)throw new ArgumentException("Native entry VarSet needs its proved identity predicate and provider.");
        _entryIdentityConsumers|=1<<scope.Seat;
    }
    internal sealed record GlobalFrame(SourceObjectsState View,HashSet<SourceObjectSpawnRule> Accepted,int InitialScans,int?[]? EntryAir=null,FighterState[]? EntryRoots=null,
        SourcePaletteLiteral?[]? PaletteUpdates=null)
    {
        internal IReadOnlyDictionary<int,SourceObjectInstance?>? PriorityActors {get;init;}
        internal int Scans {get;private set;}=InitialScans;
        internal void Charge(int budget){
            if(++Scans>budget)throw new InvalidOperationException("Source automatic controller budget exceeded.");
        }
    }
    internal GlobalFrame? BeginGlobals(BattleState state,FrameInput input,SourceTeamRoundAges? ages=null,SourceExplodFrame? effects=null,int? roundNo=null)
    {
        if(_scopes.Count==0)return null;
        if(RequiresNativePaletteHost && ages is null)throw new ArgumentException("Native palette identity/topology needs its authoritative ordinary match host.");
        var (prior,priorityActors,priorityScans)=PrepareNativePriority(state,input);
        if(_entryIdentityConsumers!=0 && state.Fighters.Any(f=>f.PendingNativeRoundAir.HasValue) &&
            (state.Frame!=0 || state.Fighters.Any(f=>!f.PendingNativeRoundAir.HasValue) || prior?.Instances.Count!=0 ||
             state.Round.IsFinished || state.RoundOutro.IsActive))
            throw new ArgumentException("Native entry P2 identity requires the fresh two-root selection host.");
        var banks=CopyBanks(prior);
        var yes=new HashSet<SourceObjectSpawnRule>();int scans=priorityScans;
        SourcePaletteLiteral?[]? paletteUpdates=HasRootPalettes?new SourcePaletteLiteral?[2]:null;
        for(int seat=0;seat<2;seat++){
            if(!_sites.TryGetValue(seat,out var sites) || state.Fighter(seat).Health<=0)continue;
            var program=GlobalProgram(seat);
            var reserved=new Dictionary<int,int>();
            int Count(int id)=>(prior?.CountOwned(seat,id)??0)+(id<=0?reserved.Values.Sum():reserved.GetValueOrDefault(id));
            int Eval(JsonElement node)=>program.GlobalValue(node,state,seat,Count,banks[seat],objectView:priorityActors is not null?prior:null);
            foreach(var site in sites) {
                if(state.Fighter(seat).HitstopRemainingFrames>0 && !(site.Write?.IgnoreHitPause??site.Palette?.IgnoreHitPause??site.Spawn!.IgnoreHitPause))continue;
                if(++scans>_controllerBudget)throw new InvalidOperationException("Source global controller budget exceeded.");
                if(site.Write is {} w) {
                    ExecuteGlobalWrite(program,w,state,seat,Count,banks[seat],input.ForPlayer(seat),objectView:priorityActors is not null?prior:null);
                }else if(site.Palette is {} palette){
                    if(program.GlobalValue(palette.Condition,state,seat,Count,banks[seat],identityMatch:_identityMatchers[seat],
                        ordinaryRootTopology:ages is not null && _scopes[seat].RoundEntry is not null)!=0)
                        paletteUpdates![seat]=palette.Tint; // complete replacement, last eligible source site wins
                } else {
                    var r=site.Spawn!;if(IsOpeningSpawn(r) || Eval(r.Condition!.Value)==0)continue;
                    int id=_defs[r.TargetDefinitionId].SourceId;yes.Add(r);reserved[id]=reserved.GetValueOrDefault(id)+1;
                }
            }
        }
        // All admitted -3/-2 sites are committed. A verified unconditional -1 prefix cannot
        // be jumped over by a preceding ChangeState. Each seat sees only its own
        // provider bank; unlike -2 ignorehitpause it never writes under hitstop.
        for(int seat=0;seat<2;seat++){
            if(state.Fighter(seat).Health<=0 || state.Fighter(seat).HitstopRemainingFrames>0 ||
               _automaticPrograms[seat]?.PrefixCopies is not {Length:>0} prefix)continue;
            foreach(var w in prefix){
                if(++scans>_controllerBudget)throw new InvalidOperationException("Source -1 controller budget exceeded.");
                if(!banks[seat].TryGetValue(w.Source,out int actual))throw new InvalidOperationException("Missing -1 prefix provider: "+w.Source);
                WriteBank(banks[seat],w.Slot,actual,false);
            }
        }
        // Every admitted early route requires ctrl, which the real reset clears.
        // Early identity is immutable and only the proved fresh two-root domain admits P2.
        // Cross-seat mutable banks and arbitrary actor selectors are not admitted.
        int?[]? entryAir=null;FighterState[]? entryRoots=HasNativeEntryLife?state.Fighters.ToArray():null;
        for(int seat=0;seat<2;seat++)if(state.Fighter(seat).PendingNativeRoundAir.HasValue){
            var program=GlobalProgram(seat);
            var entry=NativeEntry(seat)??throw new ArgumentException("Unowned native root entry.");
            if(ages is not {} age)throw new ArgumentException("Native entry needs authoritative per-side age.");
            var steps=entry.AnimationSteps;int active=entry.FirstAnimation,index=0,ep=0;
            void EmitEffects(){
                while(entry.EffectSteps is {} emissions && ep<emissions.Count && emissions[ep].BeforeInstruction==index){
                    if(effects is null || roundNo is not (>=1 and <=15))throw new ArgumentException("Opening Explod requires the current effect transaction and authoritative round.");
                    if(++scans>_controllerBudget)throw new InvalidOperationException("Source entry effect budget exceeded.");
                    int site=index+ep;var e=emissions[ep++];var root=(entryRoots??state.Fighters.ToArray())[seat];
                    var owner=new SourceExplodOwner(seat,root.Id);
                    if(e.Eligible(roundNo.Value,seat==0?age.P1:age.P2,effects,owner))
                        effects.Create(owner,null,5900,site,state.Frame,e.Operands,new(root.PositionX,root.PositionY,0,0),root.Facing,e.Controller.Screen);
                }
            }
            foreach(var instruction in entry.Instructions()){
                EmitEffects();
                if(++scans>_controllerBudget)throw new InvalidOperationException("Source native entry controller budget exceeded.");
                if(instruction.Kind=="animation"){
                    var a=steps![instruction.Index];var f=(entryRoots??state.Fighters.ToArray())[seat];
                    bool lifeOK=!a.LifeEquals.HasValue || f.Health==a.LifeEquals;
                    bool aliveOK=!a.AliveEquals.HasValue || f.SourceEntryLife is {} life && !life.KnockedOut==a.AliveEquals;
                    if(banks[seat][SourceRootIntegerBank.Key(a.Slot)]==a.EqualsValue && active!=a.Animation && lifeOK && aliveOK)active=a.Animation;
                }else if(instruction.Kind=="life"){
                    var l=entry.LifeSteps![instruction.Index];
                    if((seat==0?age.P1:age.P2)==0)ApplyOpeningLife(entryRoots!,seat,l.Value=="maximum");
                }else{
                    var row=entry.Writes[instruction.Index];
                    int sideAge=seat==0?age.P1:age.P2;
                    var entryRoot=(entryRoots??state.Fighters.ToArray())[seat];
                    if((!row.FirstTeamRound || sideAge==0) &&
                        (row.IdentityCondition is not {} condition || program.GlobalValue(condition,state,seat,_=>throw new InvalidOperationException("No live object counts in native entry identity."),
                            banks[seat],roundsExisted:sideAge,identityMatch:_entryIdentityMatchers[seat],entryLife:entryRoot.Health)!=0))
                        foreach(var k in row.Keys())WriteBank(banks[seat],k,row.Operand,false);
                }
                index++;
            }
            EmitEffects();
            if(steps is not null)(entryAir??=new int?[2])[seat]=active;
        }
        return new(new(_fingerprint,prior?.NextInstanceId??1,prior?.Instances??Array.Empty<SourceObjectInstance>(),_inputModel,_combatModel,banks,_pauseClockModel,_spaceModel,_machineModel,_floatMotionModel),yes,scans,entryAir,entryRoots,paletteUpdates){PriorityActors=priorityActors};
    }
    // The -2 transaction has accepted its direct creations, but their bodies
    // have not run. Expose only the seat-local count, never a fabricated
    // instance, bank, input sample or state body for an unmaterialized birth.
    private int CountRootReservations(GlobalFrame frame,int seat,int id) =>
        frame.View.CountOwned(seat,id)+((_orderedRootBirths || _repeatOwnedIds.ContainsKey(seat))?frame.Accepted.Count(r=>
            r.OwnerSeat==seat && (id<=0 || _defs[r.TargetDefinitionId].SourceId==id)):0);

    // Post-choice -1 tail. Every direct command is explicitly represented as earlier;
    // a successful state transition terminates the block, while a rejected choice does not.
    // A new helper is reserved here, not run until the ordinary newborn phase.
    internal GlobalFrame ReserveRootMinusOneTail(BattleState state,GlobalFrame frame,Func<int,bool> preempted,Func<int,bool> frozen)
    {
        Dictionary<string,int>[]? banks=null;
        foreach(var rule in _rootMinusOneTail) {
            int seat=rule.OwnerSeat!.Value;
            var root=state.Fighter(seat);
            if(root.Health<=0 || preempted(seat) || state.PendingThrow is not null || state.ScriptedPause.IsActive || state.SuperPause.IsActive)continue;
            if(!frozen(seat) && root.HitstopRemainingFrames==0) {
                frame.Charge(_controllerBudget);
                if(_defs[rule.TargetDefinitionId].Program.GlobalValue(rule.Condition!.Value,state,seat,
                    id=>CountRootReservations(frame,seat,id),frame.View.RootVariables![seat],objectView:frame.View)!=0)
                    frame.Accepted.Add(rule);
            }
            if(rule.Sync is not {} sync || frozen(seat) && !(root.HitstopRemainingFrames>0 && sync.IgnoreHitPause))continue;
            frame.Charge(_controllerBudget);
            // The later -1 site sees the first live own helper. A reserved birth
            // has a proved zero slot and has not executed its body; never sample it.
            if(frame.Accepted.Contains(rule))continue;
            var read=frame.View.ReadFirstLiveOwned(seat,_defs[rule.TargetDefinitionId].SourceId,sync.HelperSlot);
            if(read.Kind==SourceObjectReadKind.Uninitialized)
                throw new SourceObjectReadException(SourceHitDefFault.UninitializedSlot);
            if(read.Kind==SourceObjectReadKind.Found && read.Value is int value && value!=0)
                WriteBank((banks??=CopyBanks(frame.View))[seat],sync.RootSlot,value,false);
        }
        if(banks is null)return frame;
        var v=frame.View;
        return frame with {View=new SourceObjectsState(v.PlanFingerprint,v.NextInstanceId,v.Instances,
            v.InputModel,v.CombatModel,banks,v.PauseClockModel,v.SpaceModel,v.MachineModel,v.FloatMotionModel)};
    }
    internal bool HasNativeOpeningRandom=>_scopes.Values.Any(s=>s.RoundEntry?.OpeningNeutral?.UsesNativeOpeningRandom==true);
    // The global frame is an uncommitted transaction. Its own bank clones are
    // shared by the ordered initial state controllers; never mutate a snapshot.
    internal void ChargeNativeOpeningBranch(GlobalFrame frame)=>frame.Charge(_controllerBudget);
    internal Dictionary<string,int>[] NativeOpeningBanks(GlobalFrame frame)=>CopyBanks(frame.View);
    internal void WriteNativeOpeningRandom(GlobalFrame frame,int seat,Dictionary<string,int> bank,string slot,int value){
        var scope=_scopes[seat];var source=scope.RoundEntry?.OpeningNeutral;
        if(source?.UsesNativeOpeningRandom!=true || !source.Program.NeutralRandomSlots.Contains(slot,StringComparer.Ordinal) ||
           scope.NativeIntegers?.Keys.Contains(slot)!=true || !bank.ContainsKey(slot))
            throw new ArgumentException("Unowned or uninitialized native opening random write.");
        frame.Charge(_controllerBudget);WriteBank(bank,slot,value,false);
    }
    internal GlobalFrame CommitNativeOpeningBanks(GlobalFrame frame,Dictionary<string,int>[] banks){
        var v=frame.View;
        if(v.Instances.Count!=0||frame.Accepted.Count!=0||!HasNativeOpeningRandom)
            throw new ArgumentException("Native opening root-bank transaction cannot adopt an unproved object context.");
        return frame with {View=new SourceObjectsState(v.PlanFingerprint,v.NextInstanceId,v.Instances,
            v.InputModel,v.CombatModel,banks,v.PauseClockModel,v.SpaceModel,v.MachineModel,v.FloatMotionModel)};
    }

    private static Dictionary<string,int>[] CopyBanks(SourceObjectsState? domain)=>Enumerable.Range(0,2).Select(seat=>
        domain?.RootVariables is {} banks ? new Dictionary<string,int>(banks[seat],StringComparer.Ordinal):new(StringComparer.Ordinal)).ToArray();
    private void ExecuteGlobalWrite(SourceControllerProgram program,SourceRootWrite write,BattleState state,int seat,
        Func<int,int> count,Dictionary<string,int> bank,InputBits input,int phase=2,SourceObjectsState? objectView=null){
        if(program.GlobalValue(write.Condition,state,seat,count,bank,input,matchPhase:phase,identityMatch:_identityMatchers[seat],objectView:objectView)!=0)
            WriteBank(bank,write.Slot,program.GlobalValue(write.Value,state,seat,count,bank,matchPhase:phase,objectView:objectView),write.Add);
    }
    private static void WriteBank(Dictionary<string,int> bank,string slot,int value,bool add){
        if(add && !bank.ContainsKey(slot))throw new InvalidOperationException("Uninitialized root Add: "+slot);
        bank[slot]=SourceControllerProgram.ExactVariable(slot,add?checked(bank[slot]+value):value);
    }
    internal Func<string,bool>? CommandGate(BattleState state,int seat,GlobalFrame? frame){
        if(!_scopes.TryGetValue(seat,out var scope) || scope.Guards.Count==0)return null;
        var committed=frame?.View??state.SourceObjects;
        var program=GlobalProgram(seat);
        return id=>{
            var guard=scope.Guards.FirstOrDefault(g=>g.CommandId==id);
            if(guard is null)return true;
            try{return program.GlobalValue(guard.Condition,state,seat,n=>frame is not null && (_orderedRootBirths || _repeatOwnedIds.ContainsKey(seat))?CountRootReservations(frame,seat,n):committed?.CountOwned(seat,n)??0,committed?.RootVariables?[seat],objectView:frame?.PriorityActors is not null?committed:null)!=0;}
            catch(SourceObjectReadException){return false;} // unknown operand rejects this candidate, never zero
        };
    }
    private void ValidatePaletteGuard(SourceRootScope scope,SourceControllerProgram program,JsonElement condition){
        ValidateScopeExpression(scope,program,condition,rootIdentityPredicate:true,nativePalette:scope.RoundEntry is not null);
        void Visit(JsonElement n){
            string? kind=n.GetProperty("kind").GetString(),value=n.GetProperty("value").GetString();
            if(kind=="identityeq")return; // exact literal already validated
            if(scope.RoundEntry is not null && kind=="symbol" && value=="gametime")
                throw new ArgumentException("Native root palette requires the authoritative GameTime clock, not the legacy round-local alias.");
            bool supported=kind switch {
                "number" or "rootvar"=>true,
                "rootteammode"=>scope.RoundEntry is not null,
                "symbol"=>value is "gametime" or "sourcegametime" || scope.RoundEntry is not null && value=="sourceenemycount",
                "group"=>value is "&&" or "||","unary"=>value=="!",
                "binary"=>value is "=" or "!=" or "<" or "<=" or ">" or ">=" or "&&" or "||",
                _=>false};
            if(!supported)throw new ArgumentException("Unproved static root PalFX predicate.");
            foreach(var a in n.GetProperty("args").EnumerateArray())Visit(a);
        }
        Visit(condition);
    }
    private void ValidateScopeExpression(SourceRootScope? scope,SourceControllerProgram program,JsonElement e,bool global=true,bool liveRootHold=false,bool teamPreIntro=false,bool ownedEffectPredicate=false,bool rootIdentityPredicate=false,bool nativePalette=false,bool ownedRepeatCount=false){
        if(global)program.ValidateGlobalGuard(e,liveRootHold,teamPreIntro,scope?.NativeIntegers?.FloatSlots?.Any(i=>i>=40)==true,nativePalette:nativePalette);
        if(global && scope?.IsIsolatedOwnBank==true)CheckRootOnly(e);
        Walk(e);
        void CheckRootOnly(JsonElement n){
            var kind=n.GetProperty("kind").GetString();var op=n.GetProperty("value").GetString();
            bool pure=kind switch {
                "number"=>true,
                "rootvar"=>op=="var",
                "numhelper"=>ownedRepeatCount && scope is not null && _repeatOwnedIds.TryGetValue(scope.Seat,out int id) && IsOwnedRepeatCount(n,id),
                "symbol"=>op is "alive" or "ishelper" or "gametime" || op=="roundstate" && scope?.RepeatOwnedLocalRetainedOutro==true,
                "group"=>op is "&&" or "||",
                "unary"=>op is "!" or "+" or "-",
                "binary"=>op is "=" or "!=" or "<" or "<=" or ">" or ">=" or "&&" or "||" or "+" or "-" or "*" or "**",
                _=>false
            };
            if(!pure)throw new ArgumentException("Root-only globals require pure same-seat integer operands.");
            foreach(var child in n.GetProperty("args").EnumerateArray())CheckRootOnly(child);
        }
        void Walk(JsonElement n){
            if(n.ValueKind==JsonValueKind.Array){foreach(var v in n.EnumerateArray())Walk(v);return;}
            if(n.ValueKind!=JsonValueKind.Object)return;
            if(n.TryGetProperty("kind",out var clockKind) && clockKind.GetString()=="symbol" &&
                n.GetProperty("value").GetString()=="sourcegametime"){
                if(!global || scope?.PaletteWrites is null || scope.OpeningPalette is not null ||
                    scope.RoundEntry is not null && scope.NativeIntegers is null)
                    throw new ArgumentException("Authoritative source GameTime requires the independently bound root palette global domain.");
                RequiresSourceGameTime=true;
            }
            if(n.TryGetProperty("kind",out var identityKind) && identityKind.GetString()=="identityeq"){
                if(!global || !rootIdentityPredicate || scope?.Identity is null ||
                    scope.RoundEntry is not null && !nativePalette || scope.OpeningPalette is not null)
                    throw new ArgumentException("Identity predicates require a bound ordinary root-global writer or proved native palette owner.");
                if(nativePalette)RequiresNativePaletteHost=true;
                if(n.GetProperty("value").GetString()!.StartsWith("enemy.",StringComparison.Ordinal))
                    _identityOpponentConsumers|=1<<scope.Seat;
            }
            if(n.TryGetProperty("kind",out var topology) && (topology.GetString()=="rootteammode" ||
               topology.GetString()=="symbol" && n.GetProperty("value").GetString()=="sourceenemycount")){
                if(!global || !nativePalette || scope?.RoundEntry is null)
                    throw new ArgumentException("Source root topology needs a proved native palette owner.");
                RequiresNativePaletteHost=true;
            }
            if(global && !ownedEffectPredicate && n.TryGetProperty("kind",out var effect) && effect.GetString()=="numexplod")
                throw new ArgumentException("Global NumExplod needs its own source-proved retained writer predicate; other writes, spawn eligibility and CMD guards are not action-local operations.");
            if(n.TryGetProperty("kind",out var k)&&k.GetString() is ("rootedge" or "rootclockedge") && global && liveRootHold){
                int bit=1<<(scope??throw new ArgumentException("Missing root edge scope.")).Seat;
                BufferedRootSeatMask |= bit;
                if(k.GetString()=="rootclockedge")ClockedRootSeatMask |= bit;
            }
            if(n.TryGetProperty("kind",out k)&&k.GetString()=="rootvar"){
                int index=int.Parse(n.GetProperty("args")[0].GetProperty("value").GetString()!,System.Globalization.CultureInfo.InvariantCulture);
                var slot=FormattableString.Invariant($"{n.GetProperty("value").GetString()}({index})");
                if(scope is null || !scope.Slots.Contains(slot))throw new ArgumentException("Undeclared root slot: "+slot);
            }
            foreach(var p in n.EnumerateObject())Walk(p.Value);
        }
    }
}
