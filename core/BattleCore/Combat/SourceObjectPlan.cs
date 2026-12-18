using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Named scoped definition for a non-attacking logic object, not a root action.</summary>
public sealed class SourceObjectDefinition
{
    public string Id { get; }
    public int SourceId { get; }
    public SourceControllerProgram Program { get; }
    public SourceObjectInputProfile? Input { get; }
    public SourceObjectCombatProfile? Combat { get; }
    public bool PersistentLifetime { get; }

    internal static bool ValidId(string id) => id is { Length: >0 and <=64 } &&
        id.All(c=>char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public SourceObjectDefinition(string id,int sourceId,SourceControllerProgram program,SourceObjectInputProfile? input=null,SourceObjectCombatProfile? combat=null,bool persistentLifetime=false)
    {
        if(!ValidId(id) || sourceId<0)throw new ArgumentException("Invalid source object definition identity.");
        ArgumentNullException.ThrowIfNull(program);
        program.ValidateObjectLogic(input);
        if(persistentLifetime){if(combat is not null)throw new ArgumentException("Persistent combat phase is not proved.");program.ValidatePersistentTimeline();}
        PersistentLifetime=persistentLifetime;
        if(combat is not null && combat.Phases[^1].FirstTick>=program.TotalFrames)
            throw new ArgumentException("Source object combat phase begins beyond its authored lifetime.");
        Id=id;SourceId=sourceId;Program=program;Input=input;Combat=combat;
    }
}

/// <summary>Typed, literal-target scheduling. A root move is observed once on committed entry;
/// a parent age refers to completed object ticks in the late phase. Dynamic targets are unsupported.</summary>
public sealed class SourceObjectSpawnRule
{
    public enum Timing { RoundStart, RootMoveEntry, ParentTick, GlobalTick }
    public Timing Phase { get; }
    public string TargetDefinitionId { get; }
    public int? OwnerSeat { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? Order {get;private init;}
    public string? RootMoveId { get; }
    public string? ParentDefinitionId { get; }
    public int? CompletedParentTicks { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public JsonElement? Condition { get; private init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool IgnoreHitPause { get; private init; }

    private SourceObjectSpawnRule(Timing phase,string target,int? owner=null,string? move=null,string? parent=null,int? tick=null)
    {
        if(!SourceObjectDefinition.ValidId(target) || owner is not (null or 0 or 1))
            throw new ArgumentException("Invalid literal target or owner seat.");
        Phase=phase;TargetDefinitionId=target;OwnerSeat=owner;RootMoveId=move;
        ParentDefinitionId=parent;CompletedParentTicks=tick;
    }
    public static SourceObjectSpawnRule OnRoundStart(int ownerSeat,string target) => new(Timing.RoundStart,target,ownerSeat);
    public static SourceObjectSpawnRule OnRootMoveEntry(int ownerSeat,string moveId,string target) =>
        new(Timing.RootMoveEntry,target,ownerSeat,move:!string.IsNullOrWhiteSpace(moveId) && moveId.Length<=128 ? moveId :
            throw new ArgumentException("A literal root move is required."));
    public static SourceObjectSpawnRule OnGlobalTick(int ownerSeat,string target,JsonElement condition,bool ignoreHitPause=false,int? order=null) =>
        new(Timing.GlobalTick,target,ownerSeat){Condition=condition.Clone(), IgnoreHitPause=ignoreHitPause,Order=order};
    public static SourceObjectSpawnRule OnParentTick(string parent,int completedTicks,string target) =>
        new(Timing.ParentTick,target,parent:SourceObjectDefinition.ValidId(parent) ? parent :
            throw new ArgumentException("A literal parent definition is required."),tick:completedTicks>0 ? completedTicks :
            throw new ArgumentException("Parent create requires a positive completed age."));
}

/// <summary>Per-simulation opt-in configuration. This is not a character-to-runtime linker and never grants import closure.</summary>
public sealed partial class SourceObjectPlan
{
    private readonly IReadOnlyDictionary<string,SourceObjectDefinition> _defs;
    private readonly IReadOnlyList<SourceObjectSpawnRule> _rules;
    private readonly int _maxObjects,_controllerBudget,_spawnBudget;
    private readonly string _fingerprint;
    private readonly bool _inputModel;
    private readonly bool _combatModel;
    private readonly IReadOnlyList<SourceObjectCommandRoute> _routes;

    public SourceObjectPlan(IEnumerable<SourceObjectDefinition> definitions,IEnumerable<SourceObjectSpawnRule> rules,
        int maxObjects=64,int controllerBudget=1024,int spawnBudget=64,
        IEnumerable<SourceObjectCommandRoute>? commandRoutes=null,IEnumerable<SourceRootScope>? rootScopes=null)
    {
        if(maxObjects is <1 or >SourceObjectsState.MaxSupportedInstances || controllerBudget is <1 or >16384 ||
            spawnBudget is <1 or >SourceObjectsState.MaxSupportedInstances)
            throw new ArgumentException("Source object capacity or execution budget is outside the supported bounds.");
        var list=definitions.Take(129).ToArray();var ordered=rules.Take(129).ToArray();
        if(list.Length is <1 or >128 || ordered.Length>128 || list.Any(d=>d is null) || ordered.Any(r=>r is null))
            throw new ArgumentException("Invalid source object schedule size.");
        _defs=new ReadOnlyDictionary<string,SourceObjectDefinition>(list.ToDictionary(d=>d.Id,StringComparer.Ordinal));
        foreach(var scope in rootScopes??[]) {
            if(!_scopes.TryAdd(scope.Seat,scope))throw new ArgumentException("Duplicate root scope.");
            var p=list[0].Program;
            foreach(var w in scope.Writes){ValidateScopeExpression(scope,p,w.Condition);ValidateScopeExpression(scope,p,w.Value);}
            foreach(var g in scope.Guards)ValidateScopeExpression(scope,p,g.Condition);
            var globals=ordered.Where(r=>r.OwnerSeat==scope.Seat && r.Phase==SourceObjectSpawnRule.Timing.GlobalTick).ToArray();
            if(scope.Writes.Count>0 && globals.Any(r=>r.Order is null))throw new ArgumentException("Ordered global writes require ordered creation sites.");
            var sites=scope.Writes.Select(w=>new GlobalSite(w.Order,w,null)).Concat(globals.Select((r,i)=>new GlobalSite(r.Order??i,null,r))).OrderBy(x=>x.Order).ToArray();
            if(sites.Any(x=>x.Order<0)||sites.Select(x=>x.Order).Distinct().Count()!=sites.Length)throw new ArgumentException("Invalid or ambiguous global control order.");
            _sites.Add(scope.Seat,sites);
        }
        foreach(var rule in ordered) {
            if(!_defs.ContainsKey(rule.TargetDefinitionId))
                throw new ArgumentException("Unresolved literal source object target: "+rule.TargetDefinitionId);
            var target=_defs[rule.TargetDefinitionId];
            if(rule.Condition is {} guard)ValidateScopeExpression(_scopes.GetValueOrDefault(rule.OwnerSeat!.Value),target.Program,guard);
            var writes=target.Program.ParentVariableSlots;
            if(rule.ParentDefinitionId is { } parent) {
                if(!_defs.TryGetValue(parent,out var def) || !def.PersistentLifetime && rule.CompletedParentTicks>=def.Program.TotalFrames)
                    throw new ArgumentException("Unresolved or terminal parent creation phase: "+parent);
                if(writes.Any(slot=>!def.Program.InitialVariables.ContainsKey(slot)))
                    throw new ArgumentException("Parent variable write requires a declared parent's slot.");
                if(def.Input is { } input && writes.Contains(input.Slot))
                    throw new ArgumentException("ParentVar cannot modify the parent's tracked physical input latch.");
            } else if(writes.Count>0 && (!_scopes.TryGetValue(rule.OwnerSeat!.Value,out var scope) || writes.Any(k=>!scope.Slots.Contains(k))))
                throw new ArgumentException("Root-lifetime ParentVar bank is not supported; an exact object parent is required.");
        }
        // Trace the seat of each reachable child, rather than assuming that identical
        // selectors in a different fighter's plan authorize its bank reads.
        for(int seat=0;seat<2;seat++) {
            var reachable=ordered.Where(r=>r.OwnerSeat==seat).Select(r=>r.TargetDefinitionId).ToHashSet();
            bool added;do{
                added=false;foreach(var r in ordered)
                    if(r.ParentDefinitionId is {} parent && reachable.Contains(parent))added|=reachable.Add(r.TargetDefinitionId);
            }while(added);
            foreach(var id in reachable){var p=_defs[id].Program;ValidateScopeExpression(_scopes.GetValueOrDefault(seat),p,p.Document,false);}
        }
        _rules=Array.AsReadOnly(ordered);_maxObjects=maxObjects;_controllerBudget=controllerBudget;_spawnBudget=spawnBudget;
        var routes=(commandRoutes??Array.Empty<SourceObjectCommandRoute>()).Take(129).ToArray();
        if(routes.Length>128 || routes.Any(r=>r is null ||
            !list.Any(d=>d.SourceId==r.SourceId && d.Input?.Slot==r.Slot)) ||
            routes.GroupBy(r=>(r.OwnerSeat,r.CommandId)).Any(g=>g.Count()!=1))
            throw new ArgumentException("Unresolved or duplicate source object input route.");
        _routes=Array.AsReadOnly(routes);_inputModel=list.Any(d=>d.Input is not null);
        _combatModel=list.Any(d=>d.Combat is not null);
        object config = _combatModel ? new {
            definitions=list.OrderBy(d=>d.Id,StringComparer.Ordinal).Select(d=>new {
                d.Id,d.SourceId,d.Program.TotalFrames,program=d.Program.ToJson(),d.Input,d.Combat }),
            rules=ordered,routes,maxObjects,controllerBudget,spawnBudget
        } : !_inputModel ? new {
            definitions=list.OrderBy(d=>d.Id,StringComparer.Ordinal).Select(d=>new {
                d.Id,d.SourceId,d.Program.TotalFrames,program=d.Program.ToJson() }),
            rules=ordered,maxObjects,controllerBudget,spawnBudget
        } : new {
            definitions=list.OrderBy(d=>d.Id,StringComparer.Ordinal).Select(d=>new {
                d.Id,d.SourceId,d.Program.TotalFrames,program=d.Program.ToJson(),d.Input }),
            rules=ordered,routes,maxObjects,controllerBudget,spawnBudget
        };
        if(list.Any(d=>d.PersistentLifetime))config=new {model=config,persistent=list.Where(d=>d.PersistentLifetime).Select(d=>d.Id).Order(StringComparer.Ordinal)};
        if(_scopes.Count!=0)config=new {model=config,rootScopes=_scopes.OrderBy(x=>x.Key).Select(x=>x.Value)};
        _fingerprint=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(config)));
    }

    internal void ValidateRoster(FightRoster roster)
    {
        foreach (var rule in _rules)
            if (rule.RootMoveId is { } move && !roster.Fighter(rule.OwnerSeat!.Value).Moves.Any(m=>m.MoveId==move))
                throw new ArgumentException("Unresolved root move in source object schedule: "+move);

        for(int seat=0;seat<2;seat++){
            var scope=_scopes.GetValueOrDefault(seat);
            var fighter=roster.Fighter(seat);
            foreach(var move in fighter.Moves)
                if(move.SourceProgram is {} p)ValidateScopeExpression(scope,p,p.Document,false);
            if(scope is null)continue;
            foreach(var g in scope.Guards)
                if(!fighter.UseCommandPriority || fighter.FindCommandById(g.CommandId) is null || fighter.FindMoves(g.CommandId).Count!=1)
                    throw new ArgumentException("Missing or ambiguous guarded CMD route: "+g.CommandId);
        }
        foreach(var rule in _routes) {
            var fighter=roster.Fighter(rule.OwnerSeat);
            if(!fighter.UseCommandPriority || fighter.FindCommandById(rule.CommandId) is null ||
                fighter.FindMoves(rule.CommandId).Count==0 ||
                fighter.FindMoves(rule.CommandId).Any(m=>m.GuardCancel is not null ||
                    m.AllowedFrom.HasFlag(MoveAllowedStates.Airborne)))
                throw new ArgumentException("Object route requires a ground command with supported priority/eligibility: "+rule.CommandId);
        }
    }

    internal void ValidateStart(SourceObjectsState? state)
    {
        if(state is null)return;
        if(state.PlanFingerprint!=_fingerprint || state.InputModel!=_inputModel || state.CombatModel!=_combatModel)throw new ArgumentException("Object checkpoint plan fingerprint mismatch.");
        if((_scopes.Count==0)!=(state.RootVariables is null) || state.RootVariables is {} banks && Enumerable.Range(0,2)
            .Any(seat=>banks[seat].Keys.Any(key=>!(_scopes.GetValueOrDefault(seat)?.Slots.Contains(key)??false))))
            throw new ArgumentException("Root checkpoint bank does not match seat declaration.");
        if(state.Instances.Count>_maxObjects)throw new ArgumentException("Object checkpoint exceeds plan capacity.");
        foreach(var item in state.Instances) {
            if(!_defs.TryGetValue(item.DefinitionId,out var def) || def.SourceId!=item.SourceId ||
                def.Program.State!=item.StateNumber || !def.PersistentLifetime && item.StateTicks>=def.Program.TotalFrames ||
                (def.Input is null)!=(item.Input is null) || (def.Combat is null)!=(item.Combat is null) ||
                item.Combat is { } body && (body.Health>def.Combat!.MaxHealth || body.Tick>=def.Program.TotalFrames ||
                    body.CombatState!=def.Combat.Phase(body.Tick).SourceState) ||
                item.Execution.StateType!=def.Program.InitialStateType ||
                item.Execution.FiredTicks.Count!=def.Program.Controllers.Count ||
                !item.Execution.Variables.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(def.Program.InitialVariables.Keys))
                throw new ArgumentException("Object checkpoint does not match authored definition: "+item.DefinitionId);
        }
    }

    // The authoritative root phase has finished. Existing objects advance by instance ID.
    // Created objects go to the next committed state; they never run in their spawning phase.
    internal SourceObjectsState? AdvancePaused(BattleState state,IReadOnlyList<FighterState> next,
        FrameInput input,SourceObjectPause pause) => !_inputModel || state.SourceObjects is null
            ? state.SourceObjects : Advance(state,next,input,pause,allowSpawns:false);

    // A newly requested superpause follows the pre-CMD global controller pass.
    // Commit that pass once without advancing the suspended object programs.
    internal SourceObjectsState CommitPauseEntryGlobals(BattleState s,IReadOnlyList<FighterState> next,FrameInput input,
        StageDefinition stage,GlobalFrame global)=>Advance(s,next,input,SourceObjectPause.Super,false,stage,global:global);

    internal IReadOnlyList<BufferedResult> CommandCandidates(BattleState state,int seat,FighterDefinition fighter)
    {
        if(state.SourceObjects is not { } committed || _routes.Count==0)return Array.Empty<BufferedResult>();
        var accepted=new List<BufferedResult>();
        foreach(var route in _routes) {
            if(route.OwnerSeat!=seat || committed.ReadUnique(seat,route.SourceId,route.Slot) is not
                {Kind:SourceObjectReadKind.Found,Value:>0})continue;
            var provider=committed.Instances.Single(i=>i.OwnerSeat==seat && i.SourceId==route.SourceId);
            if(_defs[provider.DefinitionId].Input?.Slot!=route.Slot ||
                provider.Input?.LastLatchFrame is not int edge || edge>=state.Frame)continue;
            if(accepted.Any(r=>r.Match.CommandId==route.CommandId))continue;
            var command=fighter.FindCommandById(route.CommandId)!;
            var match=new CommandMatch(route.CommandId,seat,state.Frame,edge,edge,edge,
                command.Priority,0,state.Frame,Array.Empty<int>());
            accepted.Add(BufferedResult.UnscopedRecognition(match,inSuperPause:false,actionBufferFrames:0));
        }
        return accepted;
    }

    internal SourceObjectCombatProfile? BodyProfile(SourceObjectInstance item) => _defs[item.DefinitionId].Combat;

    public IReadOnlyList<SourceObjectPose> CombatPoses(BattleState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateStart(state.SourceObjects);
        if(state.SourceObjects is not {CombatModel:true} domain)return Array.Empty<SourceObjectPose>();
        var poses=new List<SourceObjectPose>();
        foreach(var item in domain.Instances) {
            if(item.Combat is not { } body || BodyProfile(item) is not { } profile)continue;
            var phase=profile.Phase(body.Tick);
            poses.Add(new(item.InstanceId,item.OwnerSeat,item.DefinitionId,phase.SourceState,phase.Animation,
                Math.Max(0,body.Tick-phase.FirstTick),item.Facing,body.X,body.Y,body.Health,body.HitstopRemaining,
                Array.AsReadOnly(SourceObjectCombatProfile.Strikes(item,phase).Select(a=>a.Box).ToArray()),
                Array.AsReadOnly(phase.Hurtboxes.Select(b=>SourceObjectCombatProfile.Place(b,body.X,body.Y,item.Facing)).ToArray())));
        }
        return poses.AsReadOnly();
    }

    internal SourceObjectsState Advance(BattleState state,IReadOnlyList<FighterState> next,FrameInput input,
        SourceObjectPause pause=SourceObjectPause.None,bool allowSpawns=true,StageDefinition? stage=null,
        IReadOnlyDictionary<int,SourceObjectCombatBody>? resolvedBodies=null,GlobalFrame? global=null)
    {
        var prior=state.SourceObjects;
        var banks=_scopes.Count==0?null:CopyBanks(global?.View??prior);
        int nextId=prior?.NextInstanceId ?? 1, budget=_controllerBudget-(global?.Scans??0), spawns=0;
        var survivors=new List<SourceObjectInstance>();
        var alive=new Dictionary<int,int>();var advanced=new List<SourceObjectInstance>();
        foreach(var objectState in prior?.Instances ?? Array.Empty<SourceObjectInstance>()) {
            if(objectState.ParentInstanceId is int parent && !alive.ContainsKey(parent))continue;
            var root=state.Fighter(objectState.OwnerSeat);
            if(next[objectState.OwnerSeat].Health<=0)continue;
            var item=objectState;
            if(resolvedBodies is not null && resolvedBodies.TryGetValue(item.InstanceId,out var resolved)) {
                if(resolved.Health<=0)continue;
                item=item with {Combat=resolved};
            }
            var def=_defs[item.DefinitionId];
            bool hitstop=objectState.Combat?.HitstopRemaining>0 ||
                objectState.Combat is null && root.HitstopRemainingFrames>0;
            var blocked=pause | (hitstop ? SourceObjectPause.Hitstop : SourceObjectPause.None);
            var inputProfile=def.Input;
            var clock=item.Input;
            RelativeInput? sampled=null;bool pressed=false;
            if(inputProfile is not null) {
                var raw=input.ForPlayer(item.OwnerSeat);
                var physical=raw & DirectionResolver.AttackButtons;
                bool canSample=(blocked & ~inputProfile.SampleDuring)==0;
                if(canSample) {
                    sampled=DirectionResolver.Resolve(raw,item.Facing);
                    pressed=(physical & inputProfile.Button)!=0 && (clock!.Value.HeldButtons & inputProfile.Button)==0;
                }
                // Observe held levels even in a suspended clock, but do not issue an edge.
                clock=clock!.Value with {HeldButtons=physical};
                item=item with {Input=clock};
            }
            if((blocked & ~(inputProfile?.AdvanceDuring??SourceObjectPause.None))==0) {
                var p=def.Program;
                budget-=p.Controllers.Count;
                if(budget<0)throw new InvalidOperationException("Source object controller budget exceeded.");
                var execution=p.AdvanceObjectLogic(item,sampled,pressed,inputProfile?.Slot,global?.View??prior,WriteParent,out bool latched);
                void WriteParent(string slot,int value,bool add)
                {
                    if(item.ParentInstanceId is null && banks is not null && _scopes.TryGetValue(item.OwnerSeat,out var scope) && scope.Slots.Contains(slot)){
                        WriteBank(banks[item.OwnerSeat],slot,value,add);return;
                    }
                    if(item.ParentInstanceId is not int pid || !alive.TryGetValue(pid,out int position))
                        throw new InvalidOperationException("Source ParentVar requires a live exact parent.");
                    var parentItem=survivors[position];
                    if(!parentItem.Execution.Variables.TryGetValue(slot,out int old))
                        throw new InvalidOperationException("Source ParentVar requires an initialized exact slot.");
                    var bank=new Dictionary<string,int>(parentItem.Execution.Variables,StringComparer.Ordinal) {
                        [slot]=SourceControllerProgram.ExactVariable(slot,add?checked(old+value):value)
                    };
                    var oldAction=parentItem.Execution;
                    var current=new SourceActionState(null,oldAction.StartedFrame,bank,oldAction.FiredTicks,-1,"I",oldAction.StateType);
                    survivors[position]=parentItem with {Execution=current};
                }
                int age=checked(item.StateTicks+1);
                if(execution.TerminalRequested || !def.PersistentLifetime && age>=p.TotalFrames)continue;
                if(inputProfile is not null) {
                    if(execution.Variables[inputProfile.Slot]<=0)clock=clock!.Value with {LastLatchFrame=null};
                    else if(latched)clock=clock!.Value with {LastLatchFrame=state.Frame};
                }
                var facing=item.Facing;
                if(inputProfile?.FaceOpponent==true) {
                    var own=next[item.OwnerSeat].PositionX;var other=next[1-item.OwnerSeat].PositionX;
                    if(own!=other)facing=other>own ? Facing.Right : Facing.Left;
                }
                item=item with {StateTicks=age,Execution=execution,Input=clock,Facing=facing};advanced.Add(item);
            }
            alive.Add(item.InstanceId,survivors.Count);survivors.Add(item);
        }
        // Persistent global conditions see the committed start-of-tick population, plus
        // reservations by earlier eligible global sites. New instances still first run
        // on the next active object phase; retirement becomes visible next tick.
        Dictionary<(int Seat,int Id),int>? reserved=null;
        if(global is not null)foreach(var seat in _sites.Keys.Order())foreach(var site in _sites[seat])
            if(site.Spawn is {} r && global.Accepted.Contains(r) && next[seat].Health>0)Create(r,seat,next[seat],null);
        if(allowSpawns)foreach(var rule in _rules) {
            if(rule.OwnerSeat is int seat) {
                var root=next[seat];
                if(root.Health<=0)continue;
                if(rule.Phase==SourceObjectSpawnRule.Timing.GlobalTick) {
                    if(global is not null && _sites.ContainsKey(seat))continue;
                    if(state.Fighter(seat).HitstopRemainingFrames>0 && !rule.IgnoreHitPause)continue;
                    if(--budget<0)throw new InvalidOperationException("Source global controller budget exceeded.");
                    var definition=_defs[rule.TargetDefinitionId];
                    int Count(int id)=>(prior?.CountOwned(seat,id)??0)+(reserved?.GetValueOrDefault((seat,id))??0);
                    if(definition.Program.GlobalGuard(rule.Condition!.Value,state,seat,Count)) {
                        Create(rule,seat,root,null);
                        reserved??=new();var key=(seat,definition.SourceId);
                        reserved[key]=reserved.GetValueOrDefault(key)+1;
                    }
                    continue;
                }
                if(rule.Phase==SourceObjectSpawnRule.Timing.RoundStart ? prior is null :
                    root.MoveId==rule.RootMoveId && root.MoveStartedFrame==state.Frame)
                    Create(rule,seat,root,null);
            } else {
                foreach(var parent in advanced)
                    if(parent.DefinitionId==rule.ParentDefinitionId && parent.StateTicks==rule.CompletedParentTicks)
                        Create(rule,parent.OwnerSeat,next[parent.OwnerSeat],parent);
            }
        }
        return new(_fingerprint,nextId,survivors,_inputModel,_combatModel,banks);

        void Create(SourceObjectSpawnRule rule,int seat,FighterState root,SourceObjectInstance? parent)
        {
            if(survivors.Count>=_maxObjects)throw new InvalidOperationException("Source object capacity exceeded.");
            if(++spawns>_spawnBudget)throw new InvalidOperationException("Source object spawn budget exceeded.");
            if(nextId==int.MaxValue)throw new InvalidOperationException("Source object allocator exhausted.");
            var def=_defs[rule.TargetDefinitionId];var prog=def.Program;
            var initial=new SourceActionState(null,state.Frame,prog.InitialVariables,
                Enumerable.Repeat(-1,prog.Controllers.Count).ToArray(),-1,"I",prog.InitialStateType);
            var facing=parent?.Facing??root.Facing;
            SourceObjectCombatBody? body=null;
            if(def.Combat is { } combat) {
                if(stage is null)throw new InvalidOperationException("Combat object requires the authored stage bounds.");
                // Use the parent's actually settled position, not an earlier kickoff position.
                SourceObjectCombatBody? parentBody=parent is not null && alive.TryGetValue(parent.InstanceId,out int index)
                    ? survivors[index].Combat : null;
                var sign=facing==Facing.Right?1:-1;
                FixedPoint x=stage.ClampX((parentBody?.X??root.PositionX)+combat.SpawnX*sign);
                FixedPoint originY=(parentBody?.Y??root.PositionY)+combat.SpawnY;
                FixedPoint y=originY<stage.GroundY?stage.GroundY:originY;
                body=new(x,y,combat.VelocityX*sign,combat.VelocityY,combat.MaxHealth,CombatState:combat.Phases[0].SourceState);
            }
            survivors.Add(new(nextId++,def.SourceId,def.Id,seat,root.Id,parent?.InstanceId,prog.State,
                state.Frame,0,facing,initial,def.Input is null ? null :
                    new(input.ForPlayer(seat)&DirectionResolver.AttackButtons,null),body));
        }
    }

    internal static SourceObjectsState? Finish(SourceObjectsState? state) => state is null || state.Instances.Count==0 && (state.RootVariables is null || state.RootVariables.All(b=>b.Count==0))
        ? state : new(state.PlanFingerprint,state.NextInstanceId,Array.Empty<SourceObjectInstance>(),state.InputModel,state.CombatModel,state.RootVariables is null?null:CopyBanks(null));
}
