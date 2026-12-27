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
    /// <summary>Opt-in, inert victory presentation; round settlement owns removal, not AIR duration.</summary>
    public bool WinnerUntilRoundEnd { get; }
    internal bool IndependentOfAirDuration => PersistentLifetime || WinnerUntilRoundEnd;
    public SourceObjectPhases? Phases {get;}
    internal bool NativePriorityActor => Input?.NativeCommands is not null && Program.InitialMoveType=="A";
    public bool Presentation {get;}
    internal SourceObjectMachine? Machine {get;}
    internal IReadOnlyDictionary<int,SourceObjectStateCombat>? StateCombat {get;}
    /// <summary>Explicit local state corpus plus combat body. Never inferred from the root's library.</summary>
    public bool HasHitStates => Combat is not null && Machine is not null;
    internal bool UsesPreContactOwnFilter => Combat is not null && Program.OwnHitFilter is not null;
    public SourceObjectHitOverride? HitOverride {get;}
    internal IEnumerable<SourceControllerProgram> Programs => Machine is {} m ? m.States.Values.Select(s=>s.Program) : [Program];

    internal static bool ValidId(string id) => id is { Length: >0 and <=64 } &&
        id.All(c=>char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public SourceObjectDefinition(string id,int sourceId,SourceControllerProgram program,SourceObjectInputProfile? input=null,SourceObjectCombatProfile? combat=null,bool persistentLifetime=false,
        SourceObjectHeader? header=null,IEnumerable<SourceObjectStateEntry>? states=null,bool presentation=false,bool winnerUntilRoundEnd=false,SourceObjectPhases? phases=null,SourceObjectHitOverride? hitOverride=null,
        IEnumerable<SourceObjectStateCombat>? stateCombat=null)
    {
        if(!ValidId(id) || sourceId<0)throw new ArgumentException("Invalid source object definition identity.");
        ArgumentNullException.ThrowIfNull(program);
        if(input?.NativeCommands is not null && (combat is not null || header is not null || states is not null || phases is not null || presentation || winnerUntilRoundEnd))
            throw new ArgumentException("Native helper input currently needs a single neutral nonpresentation battle object.");
        if(winnerUntilRoundEnd && (persistentLifetime || input is not null || combat is not null || !presentation ||
            header != new SourceObjectHeader("S","I","N") || states is not null || program.HasMotion ||
            program.SourceFloatMotion || program.ObjectLoopTick is not null || program.Controllers.Count!=0 ||
            program.InitialVariables.Count!=0))
            throw new ArgumentException("A round-owned winner prop requires one inert visible S/I/N state with no motion, loop, variables or controllers.");
        if(stateCombat is not null) {
            var rows=stateCombat.Take(129).ToArray();
            if(header is null || combat is null || hitOverride is not null || rows.Length is <1 or >128 ||
                combat.SpawnY!=FixedPoint.Zero || combat.VelocityX!=FixedPoint.Zero || combat.VelocityY!=FixedPoint.Zero || combat.Gravity!=FixedPoint.Zero ||
                rows.Select(r=>r.Phase.SourceState).Distinct().Count()!=rows.Length)
                throw new ArgumentException("Owned A/H needs a unique stationary hit-capable local corpus.");
            StateCombat=new ReadOnlyDictionary<int,SourceObjectStateCombat>(rows.ToDictionary(r=>r.Phase.SourceState));
        }
        if(header is not null){
            if(combat is not null && (!persistentLifetime || input is not null || phases is not null || combat.Phases.Count!=1 ||
                combat.Phases[0].SourceState!=program.State || combat.Phases[0].Attacks.Count!=0 || combat.Phases[0].SourceHitDefController.HasValue || combat.Phases[0].SourceNotHitBy is not null))
                throw new ArgumentException("Hit-capable objects need an explicit persistent local corpus and one static body phase.");
            Machine=new(new(program,header),states??[],input,persistentLifetime,hitCapable:combat is not null,overrideEntry:hitOverride?.TargetState,stateCombat:StateCombat);
            if(combat is not null && Machine.States.Values.Any(r=>r.Program.Controllers.Any(c=>
                c.Kind is not ("null" or "varset" or "varadd" or "changestate" or "selfstate" or "terminal" or "velset" or "veladd" or "turn") &&
                !(c.Kind=="hitdef" && StateCombat?.GetValueOrDefault(r.Program.State)?.Phase.SourceHitDefController is not null)) ||
                r.Program.ParentReads.Count!=0 || r.Program.SourceFloatMotion))
                throw new ArgumentException("Get-hit local corpus contains an unproved controller or scope.");
        }else{
            if(states is not null)throw new ArgumentException("Additional object states require entry headerAxes.");
            if(combat?.Phases.Any(p=>p.SourceHitDefController.HasValue)==true && (combat.Phases.Count!=1 ||
                combat.Phases[0].SourceState!=program.State))throw new ArgumentException("Dynamic object requires one closed attack state.");
            if(combat?.Phases[0].SourceNotHitBy is {} filter &&
                (combat.Phases[0].SourceState!=program.State || filter.Start+filter.Duration>program.TotalFrames))
                throw new ArgumentException("Source contact filter exceeds its owning state's lifetime or identity.");
            program.ValidateObjectLogic(input,actor:combat?.Phases[0]);
        }
        if((program.BarController.HasValue || Machine?.States.Values.Any(entry=>entry.Program.BarController.HasValue)==true) && (!persistentLifetime || !program.BarController.HasValue ||
            input is not null || combat is not null || phases is not null || Machine?.States.Count>1 ||
            program.Controllers.Any(c=>c.Kind is "changestate" or "selfstate" or "terminal")))
            throw new ArgumentException("Global bar owner must be one persistent neutral, independently clocked source helper.");
        if((program.OwnProjection is not null || Machine?.States.Values.Any(e=>e.Program.OwnProjection is not null)==true) &&
           (!persistentLifetime || input is not null || combat is not null || phases is not null ||
            Machine?.States.Count>1 || program.InitialStateType!="S" || program.InitialMoveType!="I" ||
            program.InitialPhysics!="N" || program.Controllers.Any(c=>c.Kind is "changestate" or "selfstate")))
            throw new ArgumentException("Own presentation requires a single persistent neutral non-contact helper.");
        if(program.OwnHitFilter is not null || Machine?.States.Values.Any(e=>e.Program.OwnHitFilter is not null)==true) {
            if(program.OwnHitFilter is not {} filter || input is not null || phases is not null ||
               program.InitialStateType!="S" || program.InitialMoveType!="I" || program.InitialPhysics!="N" ||
               program.Controllers.Any(c=>c.Kind is "changestate" or "selfstate"))
                throw new ArgumentException("Own NotHitBy requires a stable single local program.");
            if(combat is null) {
                if(filter.Mask.EmptyPositive)
                    throw new ArgumentException("Empty HitBy requires the actual owned melee contact bridge.");
                if(!persistentLifetime || Machine?.States.Count>1 || filter.RefreshThrough)
                    throw new ArgumentException("Own NotHitBy requires a single persistent neutral non-contact helper.");
            } else {
                if(persistentLifetime || Machine is not null || program.InitialVelocitySet ||
                   combat.Phases is not [var phase] || phase.SourceState!=program.State || phase.Hurtboxes.Count==0 ||
                   phase.SourceNotHitBy is not null || (filter.Mask.ClassMask&~7)!=0 ||
                   !filter.RefreshThrough && filter.Schedule.LocalTick.HasValue)
                    throw new ArgumentException("Own pre-contact NotHitBy requires a single actual melee body and one unstacked slot.");
                program.ValidateOwnMeleePass();
            }
        }
        if(persistentLifetime){if(combat is not null && Machine is null)throw new ArgumentException("Persistent combat phase is not proved.");program.ValidatePersistentTimeline();}
        PersistentLifetime=persistentLifetime; WinnerUntilRoundEnd=winnerUntilRoundEnd;
        if(combat is not null && combat.Phases[^1].FirstTick>=program.TotalFrames)
            throw new ArgumentException("Source object combat phase begins beyond its authored lifetime.");
        if(phases is {} f && !SourceObjectPhaseDomain.Valid(f))throw new ArgumentException("Invalid explicit object execution phases.");
        if(hitOverride is {} ov && (combat is null || Machine is null || ov.Slot!=0 || ov.Time!=-1 || ov.Postures!="SCA" ||
            ov.Classes!="NA,SA,HA" || ov.ForceAir || ov.ForceGuard || ov.KeepState))
            throw new ArgumentException("Unproved HitOverride option: only an explicit permanent all-melee local slot is supported.");
        HitOverride=hitOverride;Phases=phases;Presentation=presentation;Id=id;SourceId=sourceId;Program=program;Input=input;Combat=combat;
    }
}

/// <summary>Raw signed, per-creation-site native Helper allowances. An omitted policy selects legacy behavior.</summary>
public sealed record SourceActionCreation(int Seat,string MoveId,int Site,FighterState Creator)
{
    internal SourceBirthInvocation? Invocation { get; init; }

    internal static SourceActionCreation AtSite(int seat, string move, int site, FighterState fighter,
        FixedPoint dx, FixedPoint dy, SourceBirthInvocation call)
    {
        int x = call.X, y = call.Y, facing = call.Facing;
        int sign = fighter.Facing == Facing.Right ? 1 : -1;
        var pose = fighter with {
            PositionX = fighter.PositionX + dx * sign + FixedPoint.FromInt(x) * sign,
            PositionY = fighter.PositionY - dy - FixedPoint.FromInt(y),
            Facing = facing == 1 ? fighter.Facing : fighter.Facing == Facing.Right ? Facing.Left : Facing.Right
        };
        return new(seat, move, site, pose) { Invocation = call };
    }
}

/// <summary>Immutable selected bank. Slot identity matters even when two ACTs have identical bytes.</summary>
public sealed record SourceBirthPalette
{
    public int Slot { get; }
    public string ActSha256 { get; }
    public string SffSha256 { get; }

    public SourceBirthPalette(int slot, string actSha256, string sffSha256)
    {
        static bool Digest(string s) => s is { Length: 64 } && s.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
        if (slot is < 1 or > 12 || !Digest(actSha256) || !Digest(sffSha256))
            throw new ArgumentException("Invalid selected birth palette identity.");
        Slot = slot;
        ActSha256 = actSha256;
        SffSha256 = sffSha256;
    }
}

public readonly record struct SourceSpawnSpace(int X,int Y,int FacingFactor=1);

/// <summary>One later -1 controller: own first-live Helper integer, nonzero copy.</summary>
public sealed record SourceRootMinusOneSync(int Order,string HelperSlot,string RootSlot,bool IgnoreHitPause);

public readonly record struct SourceHelperAllowance(int PauseMoveTime,int SuperMoveTime);

/// <summary>Typed, literal-target scheduling. A root move is observed once on committed entry;
/// a parent age refers to completed object ticks in the late phase. Dynamic targets are unsupported.</summary>
public sealed class SourceObjectSpawnRule
{
    public enum Timing { RoundStart, RootMoveEntry, ParentTick, GlobalTick, RootController, WinnerOutro, RootMinusOneTail }
    internal const int MaxWinnerFrames=120;
    public Timing Phase { get; }
    public string TargetDefinitionId { get; }
    public int? OwnerSeat { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? Order {get;private init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<string>? EarlierCommandIds {get;private init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceRootMinusOneSync? Sync {get;private init;}
    // Explicit subset of the same seat's direct -2 I actors that execute
    // the shared -1 creation site before their own existing body.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<string>? SharedIdleCreators {get;private init;}
    public string? RootMoveId { get; }
    public string? ParentDefinitionId { get; }
    public int? CompletedParentTicks { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? WinnerTick { get; private init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? WinnerDuration { get; private init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? WinnerBranch { get; private init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? WinnerAnimElem { get; private init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? ControllerSite {get;private init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public JsonElement? Condition { get; private init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool IgnoreHitPause { get; private init; }

    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceHelperAllowance? PauseClock {get;private set;}
    public SourceObjectSpawnRule WithPauseClock(SourceHelperAllowance allowance)
    {
        var result=(SourceObjectSpawnRule)MemberwiseClone();
        result.PauseClock=allowance;
        return result;
    }

    /// <summary>Explicit independently owned color on the actual direct Helper birth.
    /// Absence does not prove independence when the root has local PalFX.</summary>
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? PaletteOwnership {get;private set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceBirthPalette? BirthPalette {get;private set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceBirthClock? BirthClock {get;private set;}
    internal SourceObjectSpawnRule WithIndependentPalette(SourceBirthPalette? selection = null, SourceBirthClock? clock = null)
    {
        var result=(SourceObjectSpawnRule)MemberwiseClone();
        result.PaletteOwnership="independent";
        if ((selection is null) != (clock is null))
            throw new ArgumentException("Selected independent birth requires its own AIR clock.");
        result.BirthPalette=selection;
        result.BirthClock=clock;
        return result;
    }

    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceSpawnSpace? Space {get;private set;}
    public SourceObjectSpawnRule WithSpace(SourceSpawnSpace value)
    {
        if(value.X is < -1_000_000 or >1_000_000 || value.Y is < -1_000_000 or >1_000_000 || value.FacingFactor is not (-1 or 1))
            throw new ArgumentException("Unsupported source helper birth offset or facing.");
        var result=(SourceObjectSpawnRule)MemberwiseClone(); result.Space=value; return result;
    }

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
    public static SourceObjectSpawnRule OnRootController(int seat,string move,int site,string target) =>
        new(Timing.RootController,target,seat,move:!string.IsNullOrWhiteSpace(move)?move:throw new ArgumentException("Missing move.")) {
            ControllerSite=site is >=0 and <128?site:throw new ArgumentException("Invalid creation site.")};
    public static SourceObjectSpawnRule OnWinnerOutro(int seat,string target,int tick,int duration,string? branch=null,int? animElem=null,bool extended=false)
    {
        if(duration<1 || duration>(extended?SourceRoundExitPolicy.MaximumContentTicks:MaxWinnerFrames) || tick<0 || tick>=duration)
            throw new ArgumentException("Invalid bounded winner presentation clock.");
        if(branch is not null && !SourceObjectDefinition.ValidId(branch))
            throw new ArgumentException("Invalid winner selector branch identifier.");
        if(animElem is not null && (animElem<1 || branch is null))
            throw new ArgumentException("Winner root AIR element requires a selected branch and a positive index.");
        return new(Timing.WinnerOutro,target,seat){WinnerTick=tick,WinnerDuration=duration,WinnerBranch=branch,WinnerAnimElem=animElem};
    }
    public static SourceObjectSpawnRule OnGlobalTick(int ownerSeat,string target,JsonElement condition,bool ignoreHitPause=false,int? order=null) =>
        new(Timing.GlobalTick,target,ownerSeat){Condition=condition.Clone(), IgnoreHitPause=ignoreHitPause,Order=order};
    /// <summary>A single authored -1 creation site after all declared earlier direct ChangeState choices.
    /// It is never evaluated by the -2 GlobalTick pass.</summary>
    public static SourceObjectSpawnRule OnRootMinusOneTail(int seat,string target,JsonElement condition,int order,
        IEnumerable<string> earlierCommandIds,SourceRootMinusOneSync? sync=null,IEnumerable<string>? sharedIdleCreators=null)
    {
        var earlier=earlierCommandIds.Take(129).ToArray();
        var shared=sharedIdleCreators?.Take(129).ToArray();
        if(shared is not null && (shared.Length is <1 or >128 || shared.Any(id=>!SourceObjectDefinition.ValidId(id)) ||
            shared.Distinct(StringComparer.Ordinal).Count()!=shared.Length))
            throw new ArgumentException("Invalid shared -1 I creator coverage.");
        if(earlier.Length is <1 or >128 || order<earlier.Length || order>9_999_999 ||
           earlier.Any(string.IsNullOrWhiteSpace) || earlier.Distinct(StringComparer.Ordinal).Count()!=earlier.Length)
            throw new ArgumentException("Invalid authored -1 creation tail order or earlier command coverage.");
        return new(Timing.RootMinusOneTail,target,seat){Condition=condition.Clone(),Order=order,
            EarlierCommandIds=Array.AsReadOnly(earlier),Sync=sync,
            SharedIdleCreators=shared is null?null:Array.AsReadOnly(shared)};
    }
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
    private readonly SourceObjectSpawnRule[] _rootMinusOneTail;
    internal bool HasRootMinusOneTail=>_rootMinusOneTail.Length!=0;
    private readonly bool _orderedRootBirths;
    private readonly bool _mixedNativeIdle;
    internal bool HasNativeTailRoundState=>_defs.Values.Any(d=>d.Program.UsesNativePriorityRoundState);
    private readonly int _maxObjects,_controllerBudget,_spawnBudget;
    private readonly string _fingerprint;
    private readonly SourceRootNeutralProgram?[] _automaticPrograms;
    private readonly bool _inputModel;
    private readonly bool _combatModel;
    internal bool HasHitStateBodies=>_defs.Values.Any(d=>d.HasHitStates);
    private readonly bool _pauseClockModel,_spaceModel,_machineModel,_floatMotionModel;
    private readonly Dictionary<SourceObjectSpawnRule,int> _clockSites=new();
    private readonly (int Seat,int Lifetime)? _retiringPeer;
    private readonly Dictionary<string,(SourceControllerProgram Source,SourceControllerProgram Destination,int Edge,int Tick)> _singleTransitions=new(StringComparer.Ordinal);

    private readonly IReadOnlyList<SourceObjectCommandRoute> _routes;
    private readonly Dictionary<(int Seat,int State),SourceControllerProgram> _rootEffectPrograms=new();

    // In the isolated -1 host only the sync destination is a native cell.
    // All other bank/entry/neutral policies keep their previous restrictions.
    private static bool NativeTailBank(SourceRootScope scope,IEnumerable<SourceObjectSpawnRule> rules)
    {
        if(scope.NativeIntegers is not {} native || native.FloatSlots is not null || native.Slots.Count!=1 ||
           scope.Slots.Count!=1 || scope.Writes.Count!=0 || scope.RoundEntry is not null ||
           scope.OpeningPalette is not null || scope.PaletteWrites is not null || scope.Identity is not null)return false;
        var sites=rules.Where(r=>r.OwnerSeat==scope.Seat).ToArray();
        var tails=sites.Where(r=>r.Phase==SourceObjectSpawnRule.Timing.RootMinusOneTail).ToArray();
        return tails.Length==1 && sites.All(r=>r.Phase is SourceObjectSpawnRule.Timing.GlobalTick or SourceObjectSpawnRule.Timing.RootMinusOneTail) &&
            tails[0].Sync is {} sync && sync.RootSlot==scope.Slots[0] && sync.RootSlot==SourceRootIntegerBank.Key(native.Slots[0]);
    }

    public SourceObjectPlan(IEnumerable<SourceObjectDefinition> definitions,IEnumerable<SourceObjectSpawnRule> rules,
        int maxObjects=64,int controllerBudget=1024,int spawnBudget=64,
        IEnumerable<SourceObjectCommandRoute>? commandRoutes=null,IEnumerable<SourceRootScope>? rootScopes=null,
        IEnumerable<SourceWinnerSelector>? winnerSelectors=null,IEnumerable<SourceWinnerRootBranch>? winnerRootBranches=null,
        IEnumerable<SourceWinnerWaitFor>? winnerWaits=null,SourceRoundExitPolicy? roundExit=null,IEnumerable<SourceTransferDomain>? targetStateDomains=null,
        IReadOnlyList<SourceRootNeutralProgram?>? automaticPrograms=null,IEnumerable<(int Seat,int Anchor,int Terminal)>? resultBankSeats=null)
    {
        if(maxObjects is <1 or >SourceObjectsState.MaxSupportedInstances || controllerBudget is <1 or >16384 ||
            spawnBudget is <1 or >SourceObjectsState.MaxSupportedInstances)
            throw new ArgumentException("Source object capacity or execution budget is outside the supported bounds.");
        var list=definitions.Take(129).ToArray();var ordered=rules.Take(129).ToArray();
        var scopes=(rootScopes??[]).Take(3).ToArray();
        bool rootOnly=scopes.Any(s=>s?.RootOnly==true);
        if(scopes.Length>2 || scopes.Any(s=>s is null) ||
           rootOnly && (list.Length!=0 || ordered.Length!=0 || scopes.Any(s=>!s.RootOnly) ||
                commandRoutes?.Any()==true || winnerSelectors?.Any()==true || winnerRootBranches?.Any()==true ||
                winnerWaits?.Any()==true || roundExit is not null || targetStateDomains?.Any()==true || resultBankSeats?.Any()==true))
            throw new ArgumentException("Root-only source domains cannot contain or mix object/lifecycle plans.");
        bool ownCreatorPhase=scopes.Any(s=>s.OwnMinusThreeWithRootCreators);
        if(ownCreatorPhase){
            if(scopes.Any(s=>!s.OwnMinusThreeWithRootCreators) ||
               scopes.Any(s=>s.RepeatOwnedLocalRetainedOutro) && scopes.Any(s=>!s.RepeatOwnedLocalRetainedOutro) || list.Length!=scopes.Length || ordered.Length!=scopes.Length ||
               list.Any(d=>d is null) || ordered.Any(r=>r is null) ||
               commandRoutes?.Any()==true || winnerSelectors?.Any()==true || winnerRootBranches?.Any()==true ||
               winnerWaits?.Any()==true || roundExit is not null || targetStateDomains?.Any()==true || resultBankSeats?.Any()==true)
                throw new ArgumentException("Own -3 creator scopes cannot mix unrelated object/lifecycle plans.");
            foreach(var scope in scopes){
                var sites=ordered.Where(r=>r.OwnerSeat==scope.Seat).ToArray();
                if(sites.Length!=1 || sites[0] is not { Phase:SourceObjectSpawnRule.Timing.GlobalTick, Order:not null,
                       PauseClock:{}, Condition:{} guard,
                       Space:{X:0,Y:0,FacingFactor:1}, PaletteOwnership:null } ||
                   (!scope.RepeatOwnedRootCreatorClock && sites[0] is not {PauseClock:{PauseMoveTime:0,SuperMoveTime:0},IgnoreHitPause:false}) ||
                   (!scope.RepeatOwnedRootCreator && !HasSingleGameTimeGate(guard)))
                    throw new ArgumentException("Own -3 creator requires one direct birth with its admitted clock and mandatory gate.");
                var candidates=list.Where(d=>d.Id==sites[0].TargetDefinitionId).ToArray();
                if(candidates.Length!=1)throw new ArgumentException("Own -3 creator requires a unique local body.");
                var def=candidates[0];
                if(scope.RepeatOwnedRootCreator){
                    if(def.SourceId<=0 || !HasSingleOwnedRepeatGate(guard,def.SourceId))
                        throw new ArgumentException("Repeat creator needs exactly one mandatory positive owned NumHelper(id)=0 gate.");
                    _repeatOwnedIds.Add(scope.Seat,def.SourceId);
                }
                if( ordered.Count(r=>r.TargetDefinitionId==def.Id)!=1 ||
                   def.Input is not null || def.Combat is not null ||
                   def.Phases!=(scope.RepeatOwnedLocalRetainedOutro?SourceObjectPhaseDomain.RetainedNeutral:(SourceObjectPhases?)null) || def.WinnerUntilRoundEnd ||
                   def.Programs.Count()!=(scope.RepeatOwnedLocalSingleTransition?2:1) || def.Program.InitialStateType!="S" || def.Program.InitialMoveType!="I" ||
                   def.Program.InitialPhysics!="N" || def.Program.HasMotion || def.Program.SourceFloatMotion ||
                   def.Program.UsesRandom || def.Program.UsesTargetConsumers || def.Program.HasTargetSelectionId ||
                   def.Program.ParentReads.Count!=0 || def.Program.OwnProjection is not null || def.Program.OwnHitFilter is not null ||
                   def.Program.BarController is not null || def.Program.InitialVariables.Any(kv=>!kv.Key.StartsWith("var(",StringComparison.Ordinal) || kv.Value!=0) ||
                   def.Program.Controllers.Any(c=>(c.Kind is not ("null" or "varset" or "varadd" or "terminal") &&
                            !(scope.RepeatOwnedRootParentWrite && c.Kind=="parentvarset") && !(scope.RepeatOwnedLocalSingleTransition && c.Kind=="changestate")) || c.IgnoreHitPause ||
                       c.Values.Keys.Any(k=>!k.StartsWith("var(",StringComparison.Ordinal) && !(scope.RepeatOwnedLocalSingleTransition && c.Kind=="changestate" && k=="target")) ||
                       !IsLocalPhaseHelperExpression(c.Condition,def.Program) ||
                       c.Values.Values.Any(v=>!IsLocalPhaseHelperExpression(v,def.Program))))
                    throw new ArgumentException("Own -3 creator requires one stationary independent local integer body.");
                int predicateLimit=def.Program.TotalFrames;
                if(scope.RepeatOwnedLocalIndependentAir){
                    if(!def.PersistentLifetime || def.Program.ObjectLoopTick!=0)
                        throw new ArgumentException("Independent AIR needs a persistent default-loop body.");
                    predicateLimit=scope.RepeatOwnedLocalSingleTransition?3601:scope.RepeatOwnedLocalNonretiringNeutral?ValidateNonretiringNeutral(def.Program):IndependentAirRetirement(def.Program)+1;
                    if(scope.RepeatOwnedLocalSingleTransition)_singleTransitions.Add(def.Id,ValidateSingleTransition(def,scope));
                    if(!scope.RepeatOwnedLocalNonretiringNeutral && scopes.Any(s=>s.RepeatOwnedLocalSingleTransition))
                        _retiringPeer=(scope.Seat,predicateLimit); // terminal Time + 1
                    if(def.Program.Controllers.Any(c=>c.Kind=="null" && !ExactOwnedParentPredicate(c.Condition,def.Program,predicateLimit)))
                        throw new ArgumentException("Independent AIR null needs a proved local predicate.");
                }
                if(scope.RepeatOwnedLocalRetainedOutro){
                    if(def.Program.Controllers.Any(c=>c.Kind=="parentvarset") ||
                       !ExactBattleOnlyGuard(guard) ||
                       scope.Writes.Any(w=>!ExactBattleOnlyGuard(w.Condition)||SourcePaletteBootstrap.ReadsRoundState(w.Value)) ||
                       scope.Guards.Any(g=>SourcePaletteBootstrap.ReadsRoundState(g.Condition)))
                        throw new ArgumentException("Retained neutral requires every root site guarded by exact RoundState=2 and no local parent write.");
                }
                if(scope.RepeatOwnedRootParentWrite)ValidateRepeatParentWrites(scope,def.Program,guard,predicateLimit);
                if(scope.RepeatOwnedLocalPredicateStore && !scope.RepeatOwnedLocalSingleTransition)ValidateRepeatLocalStores(def.Program,predicateLimit);
                if(scope.RepeatOwnedLocalHeaderDefaults &&
                    (def.Machine is not {} machine || machine.States.Count!=(scope.RepeatOwnedLocalSingleTransition?2:1) ||
                     machine.States.Values.Any(e=>e.Header is not { Type:null or "S", MoveType:null or "I", Physics:null or "N" })))
                    throw new ArgumentException("Repeat header defaults require one raw stationary S/I/N header, not inheritance.");
            }
        }
        if((list.Length==0 && !rootOnly) || list.Length>128 || ordered.Length>128 || list.Any(d=>d is null) || ordered.Any(r=>r is null))
            throw new ArgumentException("Invalid source object schedule size.");
        if(roundExit is null && ordered.Any(r=>r.WinnerDuration>SourceObjectSpawnRule.MaxWinnerFrames))throw new ArgumentException("Extended source duration requires a bounded round exit policy.");
        RoundExit=roundExit;
        _automaticPrograms=automaticPrograms?.ToArray()??new SourceRootNeutralProgram?[2];
        if(_automaticPrograms.Length!=2)throw new ArgumentException("Invalid automatic fighter seats.");
        _defs=new ReadOnlyDictionary<string,SourceObjectDefinition>(list.ToDictionary(d=>d.Id,StringComparer.Ordinal));
        foreach(var scope in scopes) {
            if(scope.IsIsolatedOwnBank && (_automaticPrograms[scope.Seat] is not {} neutral ||
               neutral.RootModeSlots.Count==0 || neutral.RootModeSlots.Any(k=>!scope.Slots.Contains(k)) ||
               neutral.PrefixCopies.Length!=0 || neutral.Automatic.Length!=0 || neutral.OpeningPalette is not null ||
               neutral.UsesNativeOpeningRandom || neutral.NativeStandingTurn is not null))
                throw new ArgumentException("Root-only scope requires its genuine owned neutral integer consumer.");
            if(scope.NativeIntegers is {} native &&
               _automaticPrograms[scope.Seat]?.RootModeSlots.Intersect(native.Slots.Select(SourceRootIntegerBank.Key)).Any()!=true &&
               !(_automaticPrograms[scope.Seat] is null && NativeTailBank(scope,ordered)))
                throw new ArgumentException("Native source integers require a bound authored root mode or isolated -1 sync consumer.");
            if(!_scopes.TryAdd(scope.Seat,scope))throw new ArgumentException("Duplicate root scope.");
            var p=GlobalProgram(scope.Seat);
            if(scope.RoundEntry is {} entry){
                entry.Bind(scope.NativeIntegers,_automaticPrograms[scope.Seat]);
                foreach(var w in entry.Writes)
                    if(w.IdentityCondition is {} identity)ValidateEntryIdentity(scope,p,identity);
                if(ordered.Any(r=>r.OwnerSeat==scope.Seat && r.Phase is SourceObjectSpawnRule.Timing.RoundStart or SourceObjectSpawnRule.Timing.GlobalTick))
                    throw new ArgumentException("Unproved early object creation before native 5900.");
                if(scope.Writes.Any(w=>!SourceNativeRoundEntry.OwnEarlyCondition(w.Condition) || !SourceNativeRoundEntry.OwnEarlyCondition(w.Value)))
                    throw new ArgumentException("Unproved root-global observation before native 5900.");
            }
            if(scope.NativeIntegers?.FloatSlots is {} floated){
                if(scope.Slots.Any(k=>scope.NativeIntegers.ContainsAlias(k) && !scope.NativeIntegers.Keys.Contains(k,StringComparer.Ordinal)))
                    throw new ArgumentException("A padded root selector aliases a native cell in a typed root scope.");
                var ownedFloats=floated.Select(n=>FormattableString.Invariant($"fvar({n})")).ToHashSet(StringComparer.Ordinal);
                if(ownedFloats.Any(k=>!scope.Writes.Any(w=>w.Slot==k) && scope.RoundEntry?.Writes.Any(w=>w.Keys().Contains(k))!=true)) throw new ArgumentException("Source float storage needs its authored root writer.");
                foreach(var w in scope.Writes.Where(w=>ownedFloats.Contains(w.Slot)))
                    if(w.Add || !SourceRootIntegerBank.SafeFloatWrite(w.Value))throw new ArgumentException("Root float birth supports exact integral literal stores only.");
            }
            foreach(var w in scope.Writes){
                // The count license belongs to this complete source predicate, never to the seat or to a whole program.
                // BindOpeningPaletteProviders and the later actual-fighter bind check the writer identity and its full source corpus.
                ValidateScopeExpression(scope,p,w.Condition,liveRootHold:!w.IgnoreHitPause,
                    ownedEffectPredicate:w.OwnedEffectSources is {Count:>0} && OpeningOrOwnedEffect(w.Condition,out _),
                    rootIdentityPredicate:true,ownedRepeatCount:true);
                ValidateScopeExpression(scope,p,w.Value);
            }
            foreach(var w in scope.PaletteWrites??[])ValidatePaletteGuard(scope,p,w.Condition);
            foreach(var g in scope.Guards)ValidateScopeExpression(scope,p,g.Condition,ownedRepeatCount:true);
            var globals=ordered.Where(r=>r.OwnerSeat==scope.Seat && r.Phase==SourceObjectSpawnRule.Timing.GlobalTick).ToArray();
            if((scope.Writes.Count>0 || scope.PaletteWrites is not null) && globals.Any(r=>r.Order is null))throw new ArgumentException("Ordered global writes require ordered creation sites.");
            var sites=scope.Writes.Select(w=>new GlobalSite(w.Order,w,null))
                .Concat((scope.PaletteWrites??[]).Select(w=>new GlobalSite(w.Order,null,null,w)))
                .Concat(globals.Select((r,i)=>new GlobalSite(r.Order??i,null,r))).OrderBy(x=>x.Phase).ThenBy(x=>x.Order).ToArray();
            if(sites.Any(x=>x.Order<0)||sites.Select(x=>(x.Phase,x.Order)).Distinct().Count()!=sites.Length)throw new ArgumentException("Invalid or ambiguous global control order.");
            _sites.Add(scope.Seat,sites);
        }
        if(HasRootPalettes){
            bool native=_scopes.Values.Any(s=>s.RoundEntry is not null);
            if(_scopes.Values.Any(s=>s.OpeningPalette is not null) || winnerSelectors?.Any()==true || winnerRootBranches?.Any()==true ||
               (!native && (_scopes.Values.Any(s=>s.NativeIntegers is not null) || _automaticPrograms.Any(p=>p is not null))) ||
               (native && (_scopes.Values.Any(s=>(s.PaletteWrites is not null || s.NativeIntegers is not null) && s.RoundEntry is null) ||
                 Enumerable.Range(0,2).Any(seat=>_automaticPrograms[seat] is not null && _scopes.GetValueOrDefault(seat)?.RoundEntry is null))))
                throw new ArgumentException("Static root PalFX requires the ordinary battle or separately bound native entry host.");
        }
        ValidateRootIdentityProviders();
        foreach(var selector in winnerSelectors??[]) {
            if(_winnerSelectors[selector.Seat] is not null)
                throw new ArgumentException("Duplicate winner selector seat.");
            _winnerSelectors[selector.Seat]=selector;
        }
        foreach(var root in winnerRootBranches??[]) {
            if(_winnerRootBranches[root.Seat].Count>=17 || !_winnerRootBranches[root.Seat].TryAdd(root.Branch,root))
                throw new ArgumentException("Duplicate or oversized winner root AIR corpus.");
        }
        ValidateWinnerRules(ordered);
        _pauseClockModel=ordered.Any(rule=>rule.PauseClock.HasValue);
        _machineModel=list.Any(d=>d.Machine is not null);
        _floatMotionModel=list.Any(d=>d.Programs.Any(p=>p.SourceFloatMotion));
        if(list.Any(d=>d.Programs.Select(p=>p.SourceFloatMotion).Distinct().Count()>1))throw new ArgumentException("A source object corpus must use one numeric model.");
        _spaceModel=ordered.Any(rule=>rule.Space.HasValue);
        if(_pauseClockModel || _spaceModel)for(int i=0;i<ordered.Length;i++)_clockSites.TryAdd(ordered[i],i);
        var selections = new Dictionary<int, SourceBirthPalette>();
        foreach(var rule in ordered) {
            if(!_defs.ContainsKey(rule.TargetDefinitionId))
                throw new ArgumentException("Unresolved literal source object target: "+rule.TargetDefinitionId);
            var target=_defs[rule.TargetDefinitionId];
            if (rule.BirthPalette is { } selected)
            {
                if (rule.OwnerSeat is not int seat || rule.PaletteOwnership != "independent" ||
                    rule.Phase != SourceObjectSpawnRule.Timing.RootController || HasRootPalette(seat) ||
                    rule.Space is not { X: 0, Y: 0, FacingFactor: 1 } ||
                    rule.PauseClock is not { PauseMoveTime: 0, SuperMoveTime: 0 } ||
                    target.Input is not null || !target.Presentation ||
                    target.Programs.Any(p => p.Controllers.Any(c => c.Kind is not
                        ("posset" or "posadd" or "velset" or "veladd" or "velmul" or "turn" or "changestate" or "null"))) ||
                    selections.TryGetValue(seat, out var prior) && prior != selected)
                    throw new ArgumentException("Unproved direct selected-palette birth.");
                selections[seat] = selected;
            }
            if(rule.PaletteOwnership is not null &&
                (rule.PaletteOwnership!="independent" || rule.OwnerSeat is not int paletteOwner ||
                 (rule.BirthPalette is null && !HasRootPalette(paletteOwner)) || rule.ParentDefinitionId is not null ||
                 rule.Phase is not (SourceObjectSpawnRule.Timing.GlobalTick or SourceObjectSpawnRule.Timing.RootController or SourceObjectSpawnRule.Timing.RootMoveEntry) ||
                 target.Combat is not null || target.Programs.Any(p=>p.Controllers.Any(c=>c.Kind=="explod"))))
                throw new ArgumentException("Unproved independently colored direct Helper birth.");
            if(rule.Condition is {} guard) {
                var ownerScope=_scopes.GetValueOrDefault(rule.OwnerSeat!.Value);
                ValidateScopeExpression(ownerScope,target.Program,guard,teamPreIntro:
                    ownerScope?.OpeningPalette is {FirstTeamSidePreIntro:true} opening && opening.SourceId==target.SourceId,ownedRepeatCount:true);
            }
            if(rule.PauseClock.HasValue) {
                if(target.Combat is not null || target.Input is {} binding && (binding.SampleDuring!=0 || binding.AdvanceDuring!=0))
                    throw new ArgumentException("Source clock with combat/contact or legacy input pause overrides is not proven.");
            }
            if(target.Input?.NativeCommands is not null &&
                (rule.PauseClock is null || rule.ParentDefinitionId is not null ||
                 rule.OwnerSeat is not int ownerSeat || rule.Phase is not (SourceObjectSpawnRule.Timing.RoundStart or SourceObjectSpawnRule.Timing.GlobalTick or SourceObjectSpawnRule.Timing.RootMinusOneTail) ||
                 _scopes.Values.Any(scope=>scope.RoundEntry is not null || scope.OpeningPalette is not null) || HasRootPalette(ownerSeat)))
                throw new ArgumentException("Native helper input requires direct battle-only creation and explicit independent budgets.");
            if(target.Input?.ResetOnBirth==true && !rule.PauseClock.HasValue)
                throw new ArgumentException("A reset input baseline needs an independent native clock on every creation site.");
            if(!rule.PauseClock.HasValue && target.Programs.Any(p=>p.RequiresObjectSpace && p.Controllers.Any(c=>c.IgnoreHitPause)))
                throw new ArgumentException("Helper spatial hitpause overrides need a proved native independent clock.");
            if(target.Program.OwnProjection is not null &&
               (rule.PauseClock is null || rule.OwnerSeat is null || rule.ParentDefinitionId is not null))
                throw new ArgumentException("Own projection requires the direct actor's independent native clock on every creator.");
            if(target.Program.OwnHitFilter is not null &&
               (rule.OwnerSeat is null || rule.ParentDefinitionId is not null || rule.Phase==SourceObjectSpawnRule.Timing.WinnerOutro ||
                (rule.PauseClock is null)!=target.UsesPreContactOwnFilter))
                throw new ArgumentException("Own NotHitBy requires a direct creator with the proved clock for its actual body.");
            if(target.Presentation && !rule.Space.HasValue)throw new ArgumentException("Visible objects require actual source coordinates on every entry.");
            if(target.Programs.Any(p=>p.RequiresObjectSpace) && !target.HasHitStates && (!rule.Space.HasValue || target.Combat is not null))
                throw new ArgumentException("Helper spatial controllers require a neutral, located instance on every creation path.");
            if(rule.Space.HasValue && target.Combat is {} cp && (cp.SpawnX!=FixedPoint.Zero || cp.SpawnY!=FixedPoint.Zero))
                throw new ArgumentException("Ambiguous combat and source birth offsets.");
            if(rule.Space.HasValue && rule.ParentDefinitionId is {} origin && _defs.TryGetValue(origin,out var parentDef) &&
                parentDef.Combat is null && ordered.Any(r=>r.TargetDefinitionId==origin && r.Space is null))
                throw new ArgumentException("P1-relative birth requires a known space at every possible parent creation site.");
            var writes=target.Programs.SelectMany(p=>p.ParentVariableSlots).Distinct(StringComparer.Ordinal).ToArray();
            if(rule.ParentDefinitionId is null && rule.OwnerSeat is int owner &&
                _scopes.GetValueOrDefault(owner)?.NativeIntegers?.FloatSlots is {} rootFloats &&
                rootFloats.Any(n=>writes.Contains(FormattableString.Invariant($"fvar({n})"))))
                throw new ArgumentException("Unproved direct helper write to a persistent source root float.");
            var accessed=writes.Concat(target.Programs.SelectMany(p=>p.ParentReads)).Distinct(StringComparer.Ordinal).ToArray();
            if(rule.ParentDefinitionId is { } parent) {
                if(!_defs.TryGetValue(parent,out var def) || !def.PersistentLifetime && rule.CompletedParentTicks>=def.Program.TotalFrames)
                    throw new ArgumentException("Unresolved or terminal parent creation phase: "+parent);
                if(accessed.Any(slot=>!def.Program.InitialVariables.ContainsKey(slot)))
                    throw new ArgumentException("Parent variable access requires a declared parent's slot.");
                if(def.Input is { } input && writes.Any(input.Tracks))
                    throw new ArgumentException("ParentVar cannot modify the parent's tracked physical input latch.");
            } else if(accessed.Length>0 && (!_scopes.TryGetValue(rule.OwnerSeat!.Value,out var scope) || accessed.Any(k=>!scope.Slots.Contains(k))))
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
            bool IndependentVisual(string id){
                var births=ordered.Where(r=>r.TargetDefinitionId==id &&
                    (r.OwnerSeat==seat || r.ParentDefinitionId is {} parent && reachable.Contains(parent))).ToArray();
                return births.Length>0 && births.All(r=>r.PaletteOwnership=="independent");
            }
            if(HasRootPalette(seat) && reachable.Any(id=>_defs[id].Presentation && !IndependentVisual(id) ||
                _defs[id].Combat is not null || _defs[id].Programs.Any(p=>p.Controllers.Any(c=>c.Kind=="explod"))))
                throw new ArgumentException("Unproved source root palette ownership for a reachable visual, combat or Explod object.");
            foreach(var id in reachable)foreach(var p in _defs[id].Programs)ValidateScopeExpression(_scopes.GetValueOrDefault(seat),p,p.Document,false);
        }
        // The extra mixed domain is specifically a direct, ordered -2 I
        // population and a native A -1 tail. Legacy, nested, and other
        // mixed populations retain the original fail-closed restrictions.
        _mixedNativeIdle=list.Any(d=>d.NativePriorityActor) &&
            list.Any(NativeIdleCandidate) &&
            ordered.Any(r=>r.Phase==SourceObjectSpawnRule.Timing.RootMinusOneTail) &&
            ordered.Any(r=>r.Phase==SourceObjectSpawnRule.Timing.GlobalTick);
        bool AdmittedPriorityPopulation(SourceObjectDefinition d)=>d.NativePriorityActor ||
            _mixedNativeIdle && NativeIdleCandidate(d);
        if(list.Any(d=>d.NativePriorityActor) &&
            (list.Any(d=>!AdmittedPriorityPopulation(d) || d.PersistentLifetime) || ordered.Any(r=>r.OwnerSeat is not int seat ||
                !_scopes.ContainsKey(seat) || r.Space is not null || r.Phase is not (SourceObjectSpawnRule.Timing.RoundStart or SourceObjectSpawnRule.Timing.GlobalTick or SourceObjectSpawnRule.Timing.RootMinusOneTail)) ||
             _scopes.Values.Any(scope=>scope.NativeIntegers is not null && !NativeTailBank(scope,ordered) || scope.RoundEntry is not null || scope.OpeningPalette is not null || scope.PaletteWrites is not null) ||
             _automaticPrograms.Any(p=>p is not null) || winnerSelectors?.Any()==true || winnerRootBranches?.Any()==true ||
             winnerWaits?.Any()==true || roundExit is not null || targetStateDomains?.Any()==true || resultBankSeats?.Any()==true || commandRoutes?.Any()==true))
            throw new ArgumentException("Unproved native A helper priority population, stage or root scope.");
        // Every admitted root read must be bound on every possible creator, not
        // merely to a variable name in some scope. Only the single, direct,
        // owned native sync cell is supported in the priority domain. The exact
        // identity/escape pair uses this same direct birth domain.
        foreach(var def in list.Where(d=>d.Program.NativePriorityRootReads.Count!=0 || d.Program.UsesNativePriorityRoundState || d.Program.UsesNativePriorityHelperIdentity || d.Program.NativeInvisibleController.HasValue)){
            var creators=ordered.Where(r=>r.TargetDefinitionId==def.Id).ToArray();
            if(creators.Length==0 || creators.Any(r=>r.OwnerSeat is not int seat ||
                !_scopes.TryGetValue(seat,out var scope) || !NativeTailBank(scope,ordered) ||
                r.Phase!=SourceObjectSpawnRule.Timing.RootMinusOneTail || r.Sync is not {} sync ||
                def.Program.NativePriorityRootReads.Any(slot=>slot!=sync.RootSlot)))
                throw new ArgumentException("Native A helper root reads or RoundState require the exact own native -1 sync cell on every creator.");
        }
        _rootMinusOneTail=ordered.Where(r=>r.Phase==SourceObjectSpawnRule.Timing.RootMinusOneTail).ToArray();
        if(HasRootMinusOneTail) {
            _orderedRootBirths=ordered.Any(r=>r.Phase==SourceObjectSpawnRule.Timing.GlobalTick);
            // Only direct, noncontact A actors and an explicitly ordered -2
            // prefix followed by a single -1 tail per seat are admitted.
            if(ordered.Any(r=>r.Phase is not (SourceObjectSpawnRule.Timing.RootMinusOneTail or SourceObjectSpawnRule.Timing.GlobalTick) ||
                r.OwnerSeat is not int seat || !_scopes.ContainsKey(seat) || r.IgnoreHitPause || r.Space is not null || r.PauseClock is null ||
                r.PaletteOwnership is not null || !AdmittedPriorityPopulation(_defs[r.TargetDefinitionId]) ||
                r.Phase==SourceObjectSpawnRule.Timing.RootMinusOneTail && !_defs[r.TargetDefinitionId].NativePriorityActor) ||
               list.Any(d=>!AdmittedPriorityPopulation(d)) ||
               ordered.GroupBy(r=>r.OwnerSeat).Any(g=>g.Count(r=>r.Phase==SourceObjectSpawnRule.Timing.RootMinusOneTail)!=1))
                throw new ArgumentException("Unproved mixed population or creation site in -1 tail.");
            if(_orderedRootBirths)ValidateOrderedRootBirths(ordered);
            if(_mixedNativeIdle)ValidateMixedNativeIdle(list,ordered);
            foreach(var rule in _rootMinusOneTail) {
                var scope=_scopes[rule.OwnerSeat!.Value];
                int id=_defs[rule.TargetDefinitionId].SourceId;
                if(rule.Sync is {} sync) {
                    bool IntegerSlot(string slot)=>slot.StartsWith("var(",StringComparison.Ordinal) &&
                        SourceControllerProgram.IsSourceVariable(slot);
                    if(id<=0 || sync.Order<=rule.Order!.Value || sync.Order>9_999_999 ||
                       !IntegerSlot(sync.HelperSlot) || !IntegerSlot(sync.RootSlot) ||
                       !scope.Slots.Contains(sync.RootSlot) || scope.Writes.Any(w=>w.Slot==sync.RootSlot) ||
                       !_defs[rule.TargetDefinitionId].Program.InitialVariables.TryGetValue(sync.HelperSlot,out int initial) || initial!=0)
                        throw new ArgumentException("Unproved -1 sync order, bank ownership or Helper zero birth.");
                }
                static string Kind(JsonElement n)=>n.GetProperty("kind").GetString()!;
                static string Value(JsonElement n)=>n.GetProperty("value").GetString()!;
                static bool Literal(JsonElement n,int value)=>Kind(n)=="number" &&
                    int.Parse(Value(n),System.Globalization.CultureInfo.InvariantCulture)==value;
                bool OwnCount(JsonElement n)=>Kind(n)=="numhelper" && Literal(n.GetProperty("args")[0],id);
                bool RequiresAbsence(JsonElement node) {
                    string kind=Kind(node),op=Value(node);
                    var args=node.GetProperty("args");
                    if(kind=="group" && op=="&&")return RequiresAbsence(args[0])||RequiresAbsence(args[1]);
                    return kind=="unary" && op=="!" && OwnCount(args[0]) ||
                        kind=="binary" && op=="=" && ((OwnCount(args[0]) && Literal(args[1],0)) ||
                                                       (OwnCount(args[1]) && Literal(args[0],0)));
                }
                void LocalGuard(JsonElement node) {
                    string kind=Kind(node);
                    if(kind is not ("number" or "binary" or "unary" or "group" or "numhelper" or "rootvar") ||
                       kind=="rootvar" && Value(node)!="var" || kind=="numhelper" && !OwnCount(node))
                        throw new ArgumentException("Root -1 creation tail admits only its own Helper ID and integer bank operands.");
                    if(kind=="rootvar") {
                        var slot=FormattableString.Invariant($"var({int.Parse(Value(node.GetProperty("args")[0]),System.Globalization.CultureInfo.InvariantCulture)})");
                        if(scope.NativeIntegers?.Keys.Contains(slot)!=true){
                            var provider=scope.Writes.FirstOrDefault(w=>w.Slot==slot);
                            if(provider is null || provider.Add || !Literal(provider.Condition,1) || Kind(provider.Value)!="number")
                                throw new ArgumentException("Root -1 tail needs a proved native cell or unconditional integer initializer: "+slot);
                        }
                    }
                    foreach(var child in node.GetProperty("args").EnumerateArray())LocalGuard(child);
                }
                LocalGuard(rule.Condition!.Value);
                if(!RequiresAbsence(rule.Condition.Value))
                    throw new ArgumentException("Root -1 tail requires a conjunctive own-helper absence predicate.");
                if(NativeTailBank(scope,ordered)){
                    int rootSlot=scope.NativeIntegers!.Slots[0];
                    bool OwnCell(JsonElement n)=>Kind(n)=="rootvar" && Value(n)=="var" && Literal(n.GetProperty("args")[0],rootSlot);
                    bool RequiresZero(JsonElement node){
                        string kind=Kind(node),op=Value(node);var args=node.GetProperty("args");
                        if(kind=="group" && op=="&&")return RequiresZero(args[0])||RequiresZero(args[1]);
                        return kind=="unary" && op=="!" && OwnCell(args[0]) ||
                            kind=="binary" && op=="=" && ((OwnCell(args[0])&&Literal(args[1],0)) ||
                            (OwnCell(args[1])&&Literal(args[0],0)));
                    }
                    if(!RequiresZero(rule.Condition.Value))
                        throw new ArgumentException("Native -1 sync bank requires the conjunctive own zero gate.");
                    if(rule.SharedIdleCreators is {} parents){
                        // This is the exact two-term shared source gate, not a
                        // generic root predicate transplanted into an I body.
                        var condition=rule.Condition.Value;
                        var terms=condition.GetProperty("args").EnumerateArray().ToArray();
                        if(!_mixedNativeIdle || rule.Sync is not {} sharedSync ||
                            Kind(condition)!="group" || Value(condition)!="&&" || terms.Length!=2 ||
                            terms.Any(n=>Kind(n)=="group") ||
                            !(RequiresAbsence(terms[0])&&RequiresZero(terms[1]) ||
                              RequiresAbsence(terms[1])&&RequiresZero(terms[0])))
                            throw new ArgumentException("Shared -1 requires the precise own count and local integer-zero gate.");
                        foreach(string parentId in parents){
                            if(!_defs.TryGetValue(parentId,out var parent) || !NativeIdleCandidate(parent) ||
                                ordered.Count(r=>r.TargetDefinitionId==parentId &&
                                    r.OwnerSeat==rule.OwnerSeat && r.Phase==SourceObjectSpawnRule.Timing.GlobalTick)!=1 ||
                                !parent.Program.InitialVariables.TryGetValue(sharedSync.RootSlot,out int initialLocal) || initialLocal!=0)
                                throw new ArgumentException("Shared -1 needs a same-seat direct I creator with its distinct local zero cell.");
                        }
                        // Only a child proved to terminate in its own appended
                        // first body when the root is already nonzero is admitted.
                        // It may never become a committed child with a dead parent.
                        bool NonzeroRootExit(SourceControllerProgram.Controller c){
                            if(c.Kind!="terminal" || c.Persistent!=1 || c.IgnoreHitPause || Kind(c.Condition)!="group" ||
                                Value(c.Condition)!="&&")return false;
                            var exitTerms=c.Condition.GetProperty("args").EnumerateArray().ToArray();
                            return exitTerms.Length==2 && Kind(exitTerms[0])=="symbol" && Value(exitTerms[0])=="ishelper" &&
                                exitTerms[0].GetProperty("args").GetArrayLength()==0 && OwnCell(exitTerms[1]);
                        }
                        if(!_defs[rule.TargetDefinitionId].Program.Controllers.Any(NonzeroRootExit))
                            throw new ArgumentException("Shared -1 child lacks its proved actual root-nonzero terminal controller.");
                    }
                }else if(rule.SharedIdleCreators is not null)
                    throw new ArgumentException("Shared -1 requires the isolated typed own sync cell.");
            }
        }
        _rules=Array.AsReadOnly(ordered);_maxObjects=maxObjects;_controllerBudget=controllerBudget;_spawnBudget=spawnBudget;
        BindOpeningPaletteProviders();
        BindWinnerIntegerWrites(resultBankSeats??[]);
        ValidateKnockoutCarries(winnerWaits??[]);
        ValidatePhasePrograms();
        var routes=(commandRoutes??Array.Empty<SourceObjectCommandRoute>()).Take(129).ToArray();
        if(routes.Length>128 || routes.Any(r=>r is null ||
            !list.Any(d=>d.SourceId==r.SourceId && d.Input?.Tracks(r.Slot)==true)) ||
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
        if(list.Any(d=>d.WinnerUntilRoundEnd))config=new {model=config,winnerUntilRoundEnd=list.Where(d=>d.WinnerUntilRoundEnd).Select(d=>d.Id).Order(StringComparer.Ordinal)};
        if(_scopes.Count!=0)config=new {model=config,rootScopes=_scopes.OrderBy(x=>x.Key).Select(x=>x.Value)};
        if(list.Any(d=>d.Presentation))config=new {model=config,presentation=list.Where(d=>d.Presentation).Select(d=>d.Id).Order(StringComparer.Ordinal)};
        if(HasResultBankHosts)config=new {model=config,resultBankHosts=_resultBankSeat,resultBankAnchor=_resultBankAnchor,resultBankTerminal=_resultBankTerminal};
        if(_winnerSelectors.Any(s=>s is not null))config=new {model=config,winnerSelectors=_winnerSelectors};
        if(HasWinnerRootPresentation)config=new {model=config,winnerRootBranches=
            _winnerRootBranches.SelectMany(seat=>seat.Values.OrderBy(r=>r.Branch,StringComparer.Ordinal))};
        if(_knockoutCarry.Any(s=>s is not null))config=new {model=config,knockoutCarry=_knockoutCarry};
        if(RoundExit is not null)config=new {model=config,roundExit=RoundExit};
        if(PhaseModel)config=new {model=config,phases=list.Where(d=>d.Phases.HasValue).Select(d=>new{d.Id,d.Phases})};
        if(_machineModel)config=new {model=config,machines=list.Where(d=>d.Machine is not null).OrderBy(d=>d.Id,StringComparer.Ordinal)
            .Select(d=>new {d.Id,states=d.Machine!.States.OrderBy(x=>x.Key).Select(x=>new {x.Value.Header,x.Value.Program.TotalFrames,program=x.Value.Program.ToJson()})})};
        if(list.Any(d=>d.HitOverride is not null))config=new {model=config,hitOverrides=list.Where(d=>d.HitOverride is not null).OrderBy(d=>d.Id,StringComparer.Ordinal).Select(d=>new{d.Id,d.HitOverride})};
        if(list.Any(d=>d.StateCombat is not null))config=new {model=config,ownedStateCombat=list.Where(d=>d.StateCombat is not null)
            .OrderBy(d=>d.Id,StringComparer.Ordinal).Select(d=>new{d.Id,rows=d.StateCombat!.OrderBy(t=>t.Key).Select(t=>t.Value)})};
        var transferDomains=(targetStateDomains??[]).ToArray();
        if(transferDomains.Length!=0 && list.Any(d=>d.StateCombat is not null))throw new ArgumentException("Owned A/H is not a borrowed TargetState domain.");
        if(transferDomains.Length!=0 && list.Any(d=>d.UsesPreContactOwnFilter))
            throw new ArgumentException("The owned pre-contact NotHitBy bridge does not admit a paired transfer domain.");
        LinkTransfers(transferDomains,ordered);
        if(!HasTargetBinding && list.Any(d=>d.Programs.Any(p=>p.UsesTargetBindingStatus)))
            throw new ArgumentException("GetHitVar(isbound) requires the paired TargetBind domain.");
        if(transferDomains.Length!=0)config=new {model=config,transferDomains};
        if(_automaticPrograms.Any(p=>p?.RequiresRootProvider==true))
            config=new {model=config,automaticRoots=_automaticPrograms.Select(p=>p?.RequiresRootProvider==true?p.AutomaticIdentity:null).ToArray()};
        if(HasNativeRootIntegers)config=new {model=config,nativeRootCorpora=Enumerable.Range(0,2)
            .Select(seat=>_scopes.GetValueOrDefault(seat)?.NativeIntegers?.CorpusIdentity)};
        _fingerprint=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(config)));
    }

    // This is not the native opening host, nor shared -1 execution by a
    // helper. Restrict the -2 prefix to its own singleton count predicates.
    // No observer of a created actor's variables or body is licensed here.
    private void ValidateOrderedRootBirths(SourceObjectSpawnRule[] rules)
    {
        static string Kind(JsonElement n)=>n.GetProperty("kind").GetString()!;
        static string Value(JsonElement n)=>n.GetProperty("value").GetString()!;
        static bool Literal(JsonElement n,int value)=>Kind(n)=="number" &&
            int.TryParse(Value(n),System.Globalization.NumberStyles.Integer,System.Globalization.CultureInfo.InvariantCulture,out int number) && number==value;
        static bool OwnCount(JsonElement n,int id)=>Kind(n)=="numhelper" && Literal(n.GetProperty("args")[0],id);
        static bool Absent(JsonElement n,int id){
            var args=n.GetProperty("args");
            return Kind(n)=="unary" && Value(n)=="!" && OwnCount(args[0],id) ||
                Kind(n)=="binary" && Value(n)=="=" &&
                (OwnCount(args[0],id) && Literal(args[1],0) || OwnCount(args[1],id) && Literal(args[0],0));
        }
        foreach(var group in rules.GroupBy(r=>r.OwnerSeat!.Value)){
            var scope=_scopes[group.Key];
            var tail=group.Single(r=>r.Phase==SourceObjectSpawnRule.Timing.RootMinusOneTail);
            var globals=group.Where(r=>r.Phase==SourceObjectSpawnRule.Timing.GlobalTick).ToArray();
            var ids=group.Select(r=>_defs[r.TargetDefinitionId].SourceId).ToHashSet();
            if(ids.Contains(0) || group.GroupBy(r=>_defs[r.TargetDefinitionId].SourceId)
                    .Any(g=>g.Select(r=>r.TargetDefinitionId).Distinct(StringComparer.Ordinal).Count()!=1) ||
               globals.GroupBy(r=>r.TargetDefinitionId).Any(g=>g.Count()!=1) ||
               globals.Any(r=>r.Order is null || !Absent(r.Condition!.Value,_defs[r.TargetDefinitionId].SourceId)) ||
               tail.Sync is not null && globals.Any(r=>r.TargetDefinitionId==tail.TargetDefinitionId))
                throw new ArgumentException("Unproved ordered root birth identity, singleton predicate or sync source.");
            if(scope.Identity is not null || scope.Writes.Any(w=>w.Add || w.IgnoreHitPause ||
                    !Literal(w.Condition,1) || Kind(w.Value)!="number"))
                throw new ArgumentException("Ordered root birth bank writes need unconditional integer initializers.");
            bool CountOrInteger(JsonElement n){
                string kind=Kind(n);
                if(kind=="numhelper")return ids.Any(id=>OwnCount(n,id));
                return kind is ("number" or "rootvar" or "unary" or "binary" or "group") &&
                    n.GetProperty("args").EnumerateArray().All(CountOrInteger);
            }
            if(scope.Guards.Any(g=>!CountOrInteger(g.Condition)))
                throw new ArgumentException("Ordered root birth command guards cannot observe a deferred actor body.");
        }
    }

    private static bool NativeIdleCandidate(SourceObjectDefinition def)=>
        def.Input?.NativeCommands is not null && def.Program.InitialMoveType=="I";

    private void ValidateMixedNativeIdle(SourceObjectDefinition[] definitions,SourceObjectSpawnRule[] rules)
    {
        foreach(var def in definitions.Where(NativeIdleCandidate)){
            var p=def.Program;
            if(def.PersistentLifetime || def.Combat is not null || def.Presentation || def.Machine is not null ||
               def.Input!.FaceOpponent || p.InitialStateType!="S" || p.InitialPhysics!="N" ||
               p.HasMotion || p.RequiresObjectSpace || p.UsesRandom ||
               p.Controllers.Any(c=>c.IgnoreHitPause || c.Kind is not ("null" or "varset" or "varadd" or "terminal")))
                throw new ArgumentException("Mixed native I helper requires a bounded stationary, local noncontact body.");
            var creators=rules.Where(r=>r.TargetDefinitionId==def.Id).ToArray();
            if(creators.Length==0 || creators.Any(r=>r.Phase!=SourceObjectSpawnRule.Timing.GlobalTick ||
                r.OwnerSeat is not int seat || !NativeTailBank(_scopes[seat],rules)))
                throw new ArgumentException("Mixed native I helper needs a direct ordered -2 site with the exact own typed -1 bank.");
            foreach(var creator in creators){
                int seat=creator.OwnerSeat!.Value;
                var rootSlot=_scopes[seat].NativeIntegers!.Slots[0];
                var ids=rules.Where(r=>r.OwnerSeat==seat).Select(r=>_defs[r.TargetDefinitionId].SourceId).ToHashSet();
                void Local(JsonElement node){
                    string kind=node.GetProperty("kind").GetString()!,value=node.GetProperty("value").GetString()!;
                    var args=node.GetProperty("args");
                    if(kind=="rootvar"){
                        if(value!="var" || !Literal(args[0],rootSlot))
                            throw new ArgumentException("Mixed native I helper may read only the proved own sync cell.");
                        return;
                    }
                    if(kind=="numhelper"){
                        if(!ids.Any(id=>id>0 && Literal(args[0],id)))
                            throw new ArgumentException("Mixed native I helper count needs a declared positive own singleton ID.");
                        return;
                    }
                    if(kind is not ("number" or "string" or "symbol" or "binary" or "unary" or "group" or "bounded" or "call" or "helpercommand") ||
                       kind=="symbol" && value is not ("time" or "movetype" or "statetype" or "ctrl") && !p.InitialVariables.ContainsKey(value))
                        throw new ArgumentException("Mixed native I helper body contains an unproved nonlocal operand.");
                    foreach(var child in args.EnumerateArray())Local(child);
                }
                foreach(var c in p.Controllers){
                    Local(c.Condition);
                    foreach(var v in c.Values.Values)Local(v);
                }
            }
        }
        static bool Literal(JsonElement n,int value)=>n.GetProperty("kind").GetString()=="number" &&
            int.TryParse(n.GetProperty("value").GetString(),System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,out int actual) && actual==value;
    }

    // This scope never changes the pre-CMD interval proof: the direct late
    // helper can publish only into an independently written integer cell.
    private readonly Dictionary<(int Seat,string Slot),(int Min,int Max)> _repeatParentIntervals=new();
    private static bool ExactParentLiteral(JsonElement node,out int value)
    {
        value=0;
        if(node.ValueKind==JsonValueKind.Object && node.TryGetProperty("kind",out var kind) &&
           kind.ValueKind==JsonValueKind.String && kind.GetString()=="number" &&
           node.TryGetProperty("args",out var args) && args.ValueKind==JsonValueKind.Array && args.GetArrayLength()==0 &&
           node.TryGetProperty("value",out var raw) && raw.ValueKind==JsonValueKind.String)
            return int.TryParse(raw.GetString(),System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,out value);
        return false;
    }
    private static bool RootParentLiteral(JsonElement node,out int value)
    {
        if(ExactParentLiteral(node,out value))return true;
        if(node.ValueKind!=JsonValueKind.Object || !node.TryGetProperty("kind",out var kind) ||
            kind.ValueKind!=JsonValueKind.String || kind.GetString()!="unary" ||
            !node.TryGetProperty("args",out var args) || args.ValueKind!=JsonValueKind.Array || args.GetArrayLength()!=1 ||
            !node.TryGetProperty("value",out var op) || op.ValueKind!=JsonValueKind.String || op.GetString() is not ("+" or "-") ||
            !ExactParentLiteral(args[0],out int magnitude) || magnitude<0)
            return false;
        value=op.GetString()=="-"?-magnitude:magnitude;
        return true;
    }
    private static IEnumerable<JsonElement> ParentRootReads(JsonElement node)
    {
        if(node.ValueKind==JsonValueKind.Object){
            if(node.TryGetProperty("kind",out var k) && k.ValueKind==JsonValueKind.String && k.GetString()=="rootvar")yield return node;
            foreach(var p in node.EnumerateObject())foreach(var read in ParentRootReads(p.Value))yield return read;
        }else if(node.ValueKind==JsonValueKind.Array)
            foreach(var child in node.EnumerateArray())foreach(var read in ParentRootReads(child))yield return read;
    }
    private static string ParentRootReadSlot(JsonElement read)
    {
        if(!read.TryGetProperty("args",out var args) || args.ValueKind!=JsonValueKind.Array || args.GetArrayLength()!=3 ||
           !ExactParentLiteral(args[0],out int index) || index is <0 or >=60 ||
           !read.TryGetProperty("value",out var kind) || kind.ValueKind!=JsonValueKind.String || kind.GetString()!="var")
            throw new ArgumentException("Repeat parent scope requires a canonical owned integer read.");
        return SourceRootIntegerBank.Key(index);
    }

    private static bool ExactParentWriteClock(JsonElement node,int total)
    {
        if(ExactParentLiteral(node,out int constant))return constant==1;
        var args=node.GetProperty("args");
        return node.GetProperty("kind").GetString()=="binary" && node.GetProperty("value").GetString()=="=" &&
            args.GetArrayLength()==2 && args[0].GetProperty("kind").GetString()=="symbol" &&
            args[0].GetProperty("value").GetString()=="time" && args[0].GetProperty("args").GetArrayLength()==0 &&
            ExactParentLiteral(args[1],out int tick) && tick>=0 && tick<total;
    }
    private static int IndependentAirRetirement(SourceControllerProgram program)
    {
        // The animation's first pass is not a state clock. In this bounded
        // opt-in domain the final literal DestroySelf is the only lifetime limit.
        var rows=program.Controllers;
        if(rows.Count==0 || rows.Count(c=>c.Kind=="terminal")!=1 || rows[^1] is not {Kind:"terminal",Persistent:0 or 1,IgnoreHitPause:false} terminal ||
           !ExactParentWriteClock(terminal.Condition,3601) ||
           terminal.Condition.GetProperty("kind").GetString()!="binary" ||
           !ExactParentLiteral(terminal.Condition.GetProperty("args")[1],out int tick) || tick<program.TotalFrames)
            throw new ArgumentException("Independent AIR requires one final exact bounded retirement.");
        return tick;
    }
    // The bound belongs to authored trigger ages, not to the actor's lifetime.
    // Exact one-shot local rows can be verified without replaying arbitrary
    // years of state Time or fabricating a retirement controller.
    private static int ValidateNonretiringNeutral(SourceControllerProgram program)
    {
        const int predicateLimit=3601;
        if(program.Controllers.Count==0 || program.Controllers.Any(c=>
            c.Kind is not ("varset" or "null") || c.Persistent is not (0 or 1) || c.IgnoreHitPause ||
            c.Condition.GetProperty("kind").GetString()!="binary" ||
            !ExactParentWriteClock(c.Condition,predicateLimit) ||
            (c.Kind=="null" && c.Values.Count!=0)))
            throw new ArgumentException("Nonretiring neutral needs only exact-clock local literal stores and Null rows.");
        return predicateLimit;
    }
    private static void ValidateNonretiringCheckpoint(SourceControllerProgram program,SourceObjectInstance item)
    {
        if(item.Flow is not {} flow || flow.CompletedTicks!=item.StateTicks || flow.BorrowedCorpus is not null ||
           item.Execution.StartedFrame!=item.CreatedFrame || item.Execution.StateType!="S" ||
           item.Execution.RepeatCounters is not null || item.Execution.RangeTeamAge is not null)
            throw new ArgumentException("Nonretiring neutral checkpoint has an unproved local state clock.");
        for(int i=0;i<program.Controllers.Count;i++) {
            ExactParentLiteral(program.Controllers[i].Condition.GetProperty("args")[1],out int tick);
            if(item.Execution.FiredTicks[i]!=(item.StateTicks>tick?tick:-1))
                throw new ArgumentException("Nonretiring neutral checkpoint lacks its exact local row firing.");
        }
    }
    // One directed literal edge: source Time=t advances destination Time=0 in
    // the same tick. The destination owns the inherited local bank, not a
    // second actor. No cycles, parent/remote operands or dynamic conditions.
    private static (SourceControllerProgram Source,SourceControllerProgram Destination,int Edge,int Tick) ValidateSingleTransition(SourceObjectDefinition def,SourceRootScope scope)
    {
        if(def.Machine is not {} machine || machine.States.Count!=2)
            throw new ArgumentException("Single neutral transition requires exactly two own states.");
        var source=def.Program;
        var dest=machine.States.Values.Single(e=>e.Program.State!=source.State).Program;
        var edges=source.Controllers.Select((c,i)=>(c,i)).Where(x=>x.c.Kind=="changestate").ToArray();
        bool sameAir=scope.RepeatOwnedLocalInheritedAnimation || scope.RepeatOwnedLocalExplicitAnimationRestart;
        if(scope.RepeatOwnedLocalExplicitAnimationRestart && (source.Animation<=0 || source.State<=0 || dest.State<=0))
            throw new ArgumentException("Explicit AIR restart requires positive authored states and action.");
        if(edges.Length!=1 || dest.Controllers.Count==0 || source.Animation<0 || dest.Animation<0 ||
           (sameAir
                ? dest.Animation!=source.Animation || dest.TotalFrames!=source.TotalFrames ||
                  !dest.FrameStarts.SequenceEqual(source.FrameStarts) || dest.ObjectLoopTick!=source.ObjectLoopTick
                : dest.Animation==source.Animation))
            throw new ArgumentException("Single neutral transition needs exactly one edge and a proved explicit or inherited AIR timeline.");
        var (edge,edgeIndex)=edges[0];
        if(!edge.Values.TryGetValue("target",out var target) || edge.Values.Count!=1 ||
           !ExactParentLiteral(target,out int targetId) || targetId!=dest.State ||
           edge.Condition.GetProperty("kind").GetString()!="binary" || !ExactParentWriteClock(edge.Condition,3601) ||
           !ExactParentLiteral(edge.Condition.GetProperty("args")[1],out int tick) || tick<=0)
            throw new ArgumentException("Single neutral transition needs one bounded exact Time edge to its own successor.");
        var writers=new HashSet<string>(StringComparer.Ordinal);
        foreach(var p in new[]{source,dest}){
            if(p.InitialStateType!="S" || p.InitialMoveType!="I" || p.InitialPhysics!="N" ||
               p.ObjectLoopTick!=0 || p.HasMotion || p.SourceFloatMotion || p.UsesRandom || p.UsesTargetConsumers ||
               p.HasTargetSelectionId || p.ParentReads.Count!=0 || p.OwnProjection is not null || p.OwnHitFilter is not null ||
               p.BarController is not null || p.InitialVariables.Any(kv=>kv.Value!=0 || !Enumerable.Range(0,60).Any(i=>kv.Key==SourceRootIntegerBank.Key(i))))
                throw new ArgumentException("Single neutral transition requires stationary default AIR and an owned zero bank.");
            foreach(var c in p.Controllers){
                if(c.Persistent is not (0 or 1) || c.IgnoreHitPause || c.Condition.GetProperty("kind").GetString()!="binary" ||
                   !ExactParentWriteClock(c.Condition,3601))
                    throw new ArgumentException("Single neutral transition requires exact local controller clocks.");
                if(c.Kind=="changestate" && ReferenceEquals(c,edge))continue;
                if(c.Kind=="null" && c.Values.Count==0)continue;
                if(c.Kind!="varset" || c.Values.Count!=1)
                    throw new ArgumentException("Single neutral transition only admits local literal stores, Null and its edge.");
                var (slot,value)=c.Values.Single();
                if(!p.InitialVariables.ContainsKey(slot) || !ExactParentLiteral(value,out _))
                    throw new ArgumentException("Single neutral transition needs canonical owned literal stores.");
                writers.Add(slot);
            }
        }
        if(!writers.SetEquals(source.InitialVariables.Keys))
            throw new ArgumentException("Single neutral transition bank requires an authored writer for every cell.");
        return(source,dest,edgeIndex,tick);
    }

    private void ValidateSingleTransitionCheckpoint(SourceObjectDefinition def,SourceObjectInstance item,int? worldFrame)
    {
        var (source,dest,edge,tick)=_singleTransitions[def.Id];
        bool entered=item.StateNumber==dest.State;
        if(item.Space is not {} pose || pose.VelocityX!=FixedPoint.Zero || pose.VelocityY!=FixedPoint.Zero)
            throw new ArgumentException("Stationary single-transition Helper cannot restore motion.");
        if(item.Flow is not {} flow || flow.BorrowedCorpus is not null ||
           item.PendingTransfer is not null || item.Execution.StateType!="S" ||
           item.Execution.RepeatCounters is not null || item.Execution.RangeTeamAge is not null ||
           // Both the global birth and the edge execute Time=0 on the same tick.
           item.StateTicks<1 || (!entered && (item.StateTicks>tick || item.Execution.StartedFrame!=item.CreatedFrame)) ||
           (entered && (long)item.Execution.StartedFrame-item.CreatedFrame<tick) ||
           (worldFrame is int frame && item.StateTicks>(long)frame-item.Execution.StartedFrame) ||
           flow.CompletedTicks!=(long)item.StateTicks+(entered?tick:0))
            throw new ArgumentException("Single neutral transition checkpoint has an unreachable state clock.");
        // HelperGrant spends at most one positive balance per admitted tick.
        // The edge resets StateTicks, but neither the balances nor the lifetime.
        if(item.PauseClock is not {} clock || item.SpawnSite is not int site ||
           _rules[site].PauseClock is not {} allowance ||
           (long)allowance.PauseMoveTime-clock.PauseRemaining +
               ((long)allowance.SuperMoveTime-clock.SuperRemaining)>flow.CompletedTicks)
            throw new ArgumentException("Single neutral transition spent more pause grants than completed ticks.");
        var values=source.InitialVariables.ToDictionary(kv=>kv.Key,_=>0,StringComparer.Ordinal);
        void Apply(SourceControllerProgram p,int age,bool beforeEdge,bool checkFired){
            var due=new List<(int Tick,int Index,string Slot,int Value)>();
            for(int i=0;i<p.Controllers.Count;i++){
                var c=p.Controllers[i];ExactParentLiteral(c.Condition.GetProperty("args")[1],out int t);
                bool fired=t<age && (!beforeEdge || t<tick || t==tick && i<edge);
                if(checkFired && item.Execution.FiredTicks[i]!=(fired?t:-1))
                    throw new ArgumentException("Single neutral transition checkpoint has an impossible local firing.");
                if(fired && c.Kind=="varset"){
                    var (slot,value)=c.Values.Single();ExactParentLiteral(value,out int n);due.Add((t,i,slot,n));
                }
            }
            foreach(var w in due.OrderBy(w=>w.Tick).ThenBy(w=>w.Index))values[w.Slot]=w.Value;
        }
        if(entered){Apply(source,tick+1,true,false);Apply(dest,item.StateTicks,false,true);}
        else Apply(source,item.StateTicks,false,true);
        if(values.Any(kv=>item.Execution.Variables[kv.Key]!=kv.Value))
            throw new ArgumentException("Single neutral transition checkpoint lost its exact inherited local bank.");
    }
    private static bool ExactOwnedParentPredicate(JsonElement node,SourceControllerProgram program,int predicateLimit)
    {
        if(ExactParentLiteral(node,out int literal))return literal is 0 or 1;
        bool Local(JsonElement n){
            if(n.GetProperty("kind").GetString()!="symbol" || n.GetProperty("args").GetArrayLength()!=0)return false;
            var v=n.GetProperty("value").GetString();
            return v is not null && program.InitialVariables.ContainsKey(v) &&
                Enumerable.Range(0,60).Any(i=>v==SourceRootIntegerBank.Key(i));
        }
        if(Local(node))return true;
        var kind=node.GetProperty("kind").GetString();
        var op=node.GetProperty("value").GetString();
        var args=node.GetProperty("args");
        if(kind=="unary" && op=="!" && args.GetArrayLength()==1)
            return ExactOwnedParentPredicate(args[0],program,predicateLimit);
        if(kind is "group" or "binary" && op is "&&" or "||" && args.GetArrayLength()==2)
            return args.EnumerateArray().All(n=>ExactOwnedParentPredicate(n,program,predicateLimit));
        if(kind=="binary" && op is "=" or "!=" && args.GetArrayLength()==2)
            return ExactParentWriteClock(node,predicateLimit) ||
                Local(args[0]) && ExactParentLiteral(args[1],out _) ||
                Local(args[1]) && ExactParentLiteral(args[0],out _);
        return false;
    }
    private static void ValidateRepeatLocalStores(SourceControllerProgram program,int predicateLimit)
    {
        bool terminalSeen=false;
        var writers=new HashSet<string>(StringComparer.Ordinal);
        foreach(var c in program.Controllers){
            if(c.Kind=="terminal")terminalSeen=true;
            if(c.Kind=="varadd")throw new ArgumentException("Repeat local literal stores cannot mix a VarAdd.");
            if(c.Kind!="varset")continue;
            var (slot,value)=c.Values.Single();
            if(terminalSeen || c.Persistent is not (0 or 1) || c.IgnoreHitPause ||
               !program.InitialVariables.ContainsKey(slot) || !Enumerable.Range(0,60).Any(i=>slot==SourceRootIntegerBank.Key(i)) ||
               !ExactParentLiteral(value,out _) || !ExactOwnedParentPredicate(c.Condition,program,predicateLimit))
                throw new ArgumentException("Repeat local store needs a canonical declared cell, literal value and proved local predicate before retirement.");
            writers.Add(slot);
        }
        if(!writers.SetEquals(program.InitialVariables.Keys))
            throw new ArgumentException("Repeat local store bank requires an actual authored literal writer for each cell.");
    }
    private static void ValidateRepeatLocalCheckpoint(SourceControllerProgram program,SourceActionState execution,int age,bool exactClockedStores)
    {
        // No transition, arithmetic or competing writers is admitted in this scope.
        // Within a tick, later source order wins; across ticks, latest firing wins.
        var latest=program.InitialVariables.ToDictionary(kv=>kv.Key,_=>(Tick:-1,Value:0),StringComparer.Ordinal);
        for(int i=0;i<program.Controllers.Count;i++){
            var c=program.Controllers[i];
            int tick=execution.FiredTicks[i];
            if(c.Kind!="varset")continue;
            // The specialized parent selector is valid only with its real preceding
            // literal writers, not with forged snapshots which omit those firings.
            if(exactClockedStores && c.Condition.GetProperty("kind").GetString()=="binary" &&
               ExactParentWriteClock(c.Condition,3601) &&
               ExactParentLiteral(c.Condition.GetProperty("args")[1],out int authoredTick) &&
               tick!=(age>authoredTick?authoredTick:-1))
                throw new ArgumentException("Parent selection checkpoint lacks an exact clocked store firing.");
            if(tick<0)continue;
            var (slot,value)=c.Values.Single();
            ExactParentLiteral(value,out int n);
            if(tick>=latest[slot].Tick)latest[slot]=(tick,n);
        }
        if(latest.Any(kv=>execution.Variables[kv.Key]!=kv.Value.Value))
            throw new ArgumentException("Repeat local checkpoint value does not match its last fired literal writer.");
    }
    private void ValidateRepeatParentWrites(SourceRootScope scope,SourceControllerProgram program,JsonElement creatorGuard,int predicateLimit)
    {
        bool terminalSeen=false;
        foreach(var controller in program.Controllers){
            if(controller.Kind=="terminal")terminalSeen=true;
            if(controller.Kind!="parentvarset")continue;
            if(terminalSeen || controller.Persistent is not (0 or 1) || !(scope.RepeatOwnedRootParentPredicate?ExactOwnedParentPredicate(controller.Condition,program,predicateLimit):ExactParentWriteClock(controller.Condition,program.TotalFrames)))
                throw new ArgumentException("Repeat ParentVarSet needs a proved local predicate or clock before retirement.");
            var (slot,expr)=controller.Values.Single();
            var rootWriters=scope.Writes.Where(w=>w.Slot==slot).ToArray();
            if(scope.NativeIntegers?.Keys.Contains(slot)!=true || rootWriters.Length==0 ||
               rootWriters.Any(w=>w.Add || !RootParentLiteral(w.Value,out _)) ||
               scope.Writes.SelectMany(w=>ParentRootReads(w.Value)).Any(r=>ParentRootReadSlot(r)==slot) ||
               !ExactParentLiteral(expr,out int value))
                throw new ArgumentException("Repeat ParentVarSet requires an independently written literal root integer interval.");
            int min=0,max=0;
            foreach(var writer in rootWriters){
                RootParentLiteral(writer.Value,out int n);
                min=Math.Min(min,n);max=Math.Max(max,n);
            }
            if(value<min || value>max)
                throw new ArgumentException("Repeat ParentVarSet is outside its declared root integer interval.");
            _repeatParentIntervals[(scope.Seat,slot)]=(min,max);
        }
        foreach(var write in scope.Writes){
            ValidateRepeatParentReads(scope.Seat,write.Condition);
            ValidateRepeatParentReads(scope.Seat,write.Value);
        }
        foreach(var row in scope.Guards)ValidateRepeatParentReads(scope.Seat,row.Condition);
        ValidateRepeatParentReads(scope.Seat,creatorGuard);
    }
    private void ValidateRepeatParentReads(int seat,JsonElement document)
    {
        if(!_repeatParentIntervals.Keys.Any(k=>k.Seat==seat))return;
        foreach(var node in ParentRootReads(document))
            if(_repeatParentIntervals.TryGetValue((seat,ParentRootReadSlot(node)),out var bounds)){
                var args=node.GetProperty("args");
                if(args.GetArrayLength()!=3 || !ExactParentLiteral(args[1],out int lo) ||
                   !ExactParentLiteral(args[2],out int hi) || lo>bounds.Min || hi<bounds.Max)
                    throw new ArgumentException("Repeat parent reader does not cover its independently proved integer interval.");
            }
    }

    private static bool IsLocalPhaseHelperExpression(JsonElement n,SourceControllerProgram program){
        string? k=n.GetProperty("kind").GetString(),v=n.GetProperty("value").GetString();
        var args=n.GetProperty("args");
        return k switch {
            "number"=>args.GetArrayLength()==0 && int.TryParse(v,out _),
            "symbol"=>args.GetArrayLength()==0 && (v=="time" || v is not null && program.InitialVariables.ContainsKey(v)),
            "group" or "binary" or "unary"=>
                v is "&&" or "||" or "=" or "!=" or ">" or ">=" or "<" or "<=" or "+" or "-" or "*" or "!" &&
                args.EnumerateArray().All(a=>IsLocalPhaseHelperExpression(a,program)),
            _=>false
        };
    }

    private static bool ExactRepeatLiteral(JsonElement node,int value)=>
        node.GetProperty("kind").GetString()=="number" &&
        node.GetProperty("args").GetArrayLength()==0 &&
        node.GetProperty("value").GetString()==value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static bool IsOwnedRepeatCount(JsonElement node,int id){
        try {
            return node.GetProperty("kind").GetString()=="numhelper" && node.GetProperty("value").GetString()=="" &&
                node.GetProperty("args").GetArrayLength()==1 && ExactRepeatLiteral(node.GetProperty("args")[0],id);
        } catch(Exception e) when(e is KeyNotFoundException or InvalidOperationException){return false;}
    }
    private static bool ExactBattleOnlyGuard(JsonElement expression)
    {
        bool Gate(JsonElement n)=>SourcePaletteBootstrap.Kind(n)=="binary" &&
            SourcePaletteBootstrap.Op(n)=="=" && SourcePaletteBootstrap.Args(n) is [var a,var b] &&
            SourcePaletteBootstrap.Scalar(a,"roundstate") && SourcePaletteBootstrap.Args(a).Length==0 &&
            ExactRepeatLiteral(b,2);
        var terms=SourcePaletteBootstrap.Terms(expression).ToArray();
        return terms.Count(Gate)==1 && terms.Where(t=>!Gate(t)).All(t=>!SourcePaletteBootstrap.ReadsRoundState(t));
    }
    private static bool HasSingleOwnedRepeatGate(JsonElement expr,int id){
        static IEnumerable<JsonElement> Terms(JsonElement n){
            if(n.GetProperty("kind").GetString() is "group" or "binary" && n.GetProperty("value").GetString()=="&&")
                return n.GetProperty("args").EnumerateArray().SelectMany(Terms);
            return [n];
        }
        try {
            return Terms(expr).Count(n=>n.GetProperty("kind").GetString()=="binary" &&
                n.GetProperty("value").GetString()=="=" && n.GetProperty("args").GetArrayLength()==2 &&
                IsOwnedRepeatCount(n.GetProperty("args")[0],id) && ExactRepeatLiteral(n.GetProperty("args")[1],0))==1;
        } catch(Exception e) when(e is KeyNotFoundException or InvalidOperationException){return false;}
    }

    private static bool HasSingleGameTimeGate(JsonElement expr){
        static IEnumerable<JsonElement> Terms(JsonElement n) {
            if(n.GetProperty("kind").GetString() is "group" or "binary" && n.GetProperty("value").GetString()=="&&")
                return n.GetProperty("args").EnumerateArray().SelectMany(Terms);
            return [n];
        }
        static bool Tick(JsonElement n)=>n.GetProperty("kind").GetString()=="number" &&
            int.TryParse(n.GetProperty("value").GetString(),out int t) && t is >=0 and <=999_999_999;
        try {
            return Terms(expr).Count(n=>n.GetProperty("kind").GetString()=="binary" &&
                n.GetProperty("value").GetString()=="=" && n.GetProperty("args").GetArrayLength()==2 &&
                n.GetProperty("args")[0].GetProperty("kind").GetString()=="symbol" &&
                n.GetProperty("args")[0].GetProperty("value").GetString()=="gametime" && Tick(n.GetProperty("args")[1]))==1;
        } catch(Exception e) when(e is KeyNotFoundException or InvalidOperationException) {
            return false;
        }
    }

    internal void ValidateRootOnlyFighter(FighterDefinition fighter,int seat)
    {
        if(_scopes.GetValueOrDefault(seat)?.IsIsolatedOwnBank!=true)return;
        if(fighter.SourceNeutral is not {} neutral || !ReferenceEquals(neutral,_automaticPrograms[seat]) ||
           fighter.WinnerClockCorpus is not null || fighter.Moves.Count==0)
            throw new ArgumentException("Root-only source plan requires its authored root fighter.");
        if(_scopes[seat].RepeatOwnedLocalExplicitAnimationRestart){
            var site=_rules.Single(r=>r.OwnerSeat==seat);
            var states=_defs[site.TargetDefinitionId].Machine!.States;
            if(states.ContainsKey(neutral.Program.State) || fighter.Moves.Any(m=>m.SourceProgram is {} p && states.ContainsKey(p.State)))
                throw new ArgumentException("Explicit AIR restart requires two Helper states exclusive of root programs.");
        }
        ValidateRepeatParentReads(seat,neutral.Program.Document);
        foreach(var move in fighter.Moves)
            if(move.SourceProgram is {} program)ValidateRepeatParentReads(seat,program.Document);
        static bool ForeignRead(JsonElement n)=>n.ValueKind switch {
            JsonValueKind.Array=>n.EnumerateArray().Any(ForeignRead),
            JsonValueKind.Object=>
                n.TryGetProperty("kind",out var k) && k.ValueKind==JsonValueKind.String &&
                    k.GetString() is ("numhelper" or "objectvar" or "objectstate" or "currenthelpervar" or "numexplod" or "targetread" or "numtarget" or "gethitvar" or "parentvar" or "helpercommand" or "randomrange")
                || n.EnumerateObject().Any(p=>ForeignRead(p.Value)),
            _=>false
        };
        if(fighter.Moves.Any(m=>m.SourceProgram is not {} p || p.UsesRandom || p.UsesTargetConsumers ||
            p.HasTargetSelectionId || ForeignRead(p.Document) ||
            p.Controllers.Any(c=>c.Kind is not ("null" or "varset" or "varadd" or "hitdef" or "posadd" or "posset" or "velset" or "veladd" or "velmul" or "changeanim")) ||
            m.Projectiles.Count!=0 || m.Throws.Count!=0 || m.Reversals.Count!=0 || m.StrikeCapture is not null ||
            m.SuperPause is not null || m.MaxMode is not null))
            throw new ArgumentException("Root-only source fighter contains an unproved object, target or nonlocal action.");
    }

    internal void ValidateRoster(FightRoster roster)
    {
        for(int seat=0;seat<2;seat++)ValidateRootOnlyFighter(roster.Fighter(seat),seat);
        ValidateNativeActionScopes(roster);
        ValidateRootIdentityRoster(roster);
        ValidateRootPaletteRoster(roster);
        ValidateOwnedEffectSources(roster);
        if(_defs.Values.Any(d=>d.NativePriorityActor) && new[]{roster.Player1,roster.Player2}.Any(f=>
            f.Moves.Any(m=>m.SuperPause?.MoveTimeFrames>0)))
            throw new ArgumentException("Native A helper priority does not yet admit a root moving during SuperPause.");

        if(HasRootMinusOneTail) {
            if(_orderedRootBirths && new[]{roster.Player1,roster.Player2}.Any(f=>f.Moves.Any(m=>m.MaxMode is not null)))
                throw new ArgumentException("Ordered -2/-1 reservations do not admit the early MAX cut-in transaction.");
            // The explicit tail follows every ordinary direct command transition.
            // Other transition and contact/pause domains require independent ordering proof.
            if(new[]{roster.Player1,roster.Player2}.Any(f=>f.Moves.Any(m=>m.SuperPause is not null ||
                m.InputFollowUp is not null || m.ContactTransition is not null || m.IsFollowUp ||
                m.StrikeCapture is not null || m.ReservedCancels.Count!=0 || m.Throws.Count!=0 ||
                m.Attacks.Count!=0 || m.Projectiles.Count!=0)))
                throw new ArgumentException("Root -1 creation tail excludes unproved contact, pause and follow-up paths.");
            // Reservations are materialized after the root body. This bounded
            // stage does not license a current-state observer of a newborn.
            static bool ObservesDeferred(JsonElement node)=>node.ValueKind switch {
                JsonValueKind.Array=>node.EnumerateArray().Any(ObservesDeferred),
                JsonValueKind.Object=>
                    node.TryGetProperty("kind",out var kind) && kind.ValueKind==JsonValueKind.String &&
                    kind.GetString() is ("numhelper" or "objectvar" or "objectstate" or "currenthelpervar" or "helper") ||
                    node.EnumerateObject().Any(p=>ObservesDeferred(p.Value)),
                _=>false
            };
            if(new[]{roster.Player1,roster.Player2}.Any(f=>f.Moves.Any(m=>
                m.SourceProgram is {} p && ObservesDeferred(p.Document))))
                throw new ArgumentException("Root -1 creation tail does not yet materialize newborns for current-state readers.");
            foreach(var rule in _rootMinusOneTail) {
                var fighter=roster.Fighter(rule.OwnerSeat!.Value);
                if(!rule.EarlierCommandIds!.ToHashSet(StringComparer.Ordinal).SetEquals(fighter.Commands.Select(c=>c.CommandId)))
                    throw new ArgumentException("Root -1 tail must cover the complete earlier command corpus.");
            }
        }

        for(int seat=0;seat<2;seat++)ValidateWinnerSourceCorpus(roster.Fighter(seat),seat);
        if(_defs.Values.Any(d=>d.HitOverride is not null) && new[]{roster.Player1,roster.Player2}.Any(f=>
            f.Moves.Any(m=>m.Attacks.Count>0 && (m.SourceProgram is null || m.Attacks.Any(a=>a.SourceHitAttr is null)))))
            throw new ArgumentException("HitOverride matching requires actual source posture and explicit incoming HitDef attributes.");
        if(HasOwnMeleeContactFilter) {
            // F44-C3 may keep a receiver with its own proved get-hit library. B2 excludes
            // that library and has no object-to-root adapter. Inspect the controllers that
            // actually own contact, on both seats and on every combat body, before stepping.
            var rootMoves=new[]{roster.Player1,roster.Player2}.SelectMany(f=>f.Moves);
            if(rootMoves.Any(m=>m.SourceProgram is {} p && p.AttackOwners.Any(p.HitDefKeepsReceiverState)) ||
               _defs.Values.Any(d=>d.Combat?.Phases.Any(p=>p.SourceHitDefController is int site &&
                   d.Program.HitDefKeepsReceiverState(site))==true))
                throw new ArgumentException("Own pre-contact NotHitBy cannot pair with KeepState on a root or object HitDef.");
            var rootAttacks=rootMoves.SelectMany(m=>m.Attacks);
            var objectAttacks=_defs.Values.Where(d=>d.Combat is not null).SelectMany(d=>d.Combat!.Phases).SelectMany(p=>p.Attacks);
            if(rootAttacks.Concat(objectAttacks).Any(a=>a.DynamicDamage is not null || a.DynamicGuardDamage is not null ||
                    a.RetainedHitDef is not null || a.DamageAfterPriorContact.HasValue || a.CounterDamage.HasValue || a.CounterHitBonus != null))
                throw new ArgumentException("Own pre-contact NotHitBy does not admit legacy damage adapters.");
        }
        if(_defs.Values.Any(d=>d.UsesPreContactOwnFilter || d.Combat?.Phases.Any(p=>p.SourceNotHitBy!=null)==true))
            foreach(var fighter in new[]{roster.Player1,roster.Player2})
                foreach(var move in fighter.Moves)
                    if(move.Attacks.Any(a=>a.SourceHitAttr is null || move.SourceProgram is null))
                        throw new ArgumentException("A source contact filter needs a sourced HitDef and a live posture on every incoming root melee.");
        foreach (var rule in _rules)
            if (rule.RootMoveId is { } move && !roster.Fighter(rule.OwnerSeat!.Value).Moves.Any(m=>m.MoveId==move))
                throw new ArgumentException("Unresolved root move in source object schedule: "+move);

        foreach(var rule in _rules.Where(r=>r.Phase==SourceObjectSpawnRule.Timing.RootController)) {
            var program=roster.Fighter(rule.OwnerSeat!.Value).FindMoveById(rule.RootMoveId!)?.SourceProgram;
            if(program is null || !program.Controllers.Any(c=>c.Kind=="helper" && int.Parse(c.Values["site"].GetProperty("value").GetString()!)==rule.ControllerSite))
                throw new ArgumentException("Source creation rule has no executing controller.");
            rule.BirthClock?.ValidateLink(program, rule.ControllerSite!.Value);
        }
        for(int seat=0;seat<2;seat++){
            var scope=_scopes.GetValueOrDefault(seat);
            var fighter=roster.Fighter(seat);
            foreach(var move in fighter.Moves)
                if(move.SourceProgram is {} p){
                    ValidateScopeExpression(scope,p,p.Document,false);
                    if(p.Controllers.Any(c=>c.Kind=="explod"))_rootEffectPrograms[(seat,p.State)]=p;
                }
            if(scope is null)continue;
            foreach(var g in scope.Guards)
                if(!fighter.UseCommandPriority || fighter.FindCommandById(g.CommandId) is null || fighter.FindMoves(g.CommandId).Count!=1)
                    throw new ArgumentException("Missing or ambiguous guarded CMD route: "+g.CommandId);
                else if(_defs.Values.Any(d=>d.NativePriorityActor) && fighter.FindMoves(g.CommandId).Any(m=>m.MaxMode is not null))
                    throw new ArgumentException("Native A helper preview cannot gate a MAX activation.");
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

    private void ValidateRetirements(SourceObjectsState state,int? worldFrame)
    {
        // A single edge requires retained scopes on both seats. Only the other
        // seat can have a terminal, and its NumHelper gate prevents overlap.
        if(_retiringPeer is not {} peer)
            throw new ArgumentException("Retained checkpoint lost an allocated Helper.");
        var live=state.Instances.FirstOrDefault(h=>h.OwnerSeat==peer.Seat);
        // Time starts at zero. Every gap needs a whole lifetime before the
        // current peer was born, or before this frame if it has retired.
        int missing=state.NextInstanceId-1-state.Instances.Count;
        if((live?.CreatedFrame??worldFrame) is int end && (long)missing*peer.Lifetime>end)
            throw new ArgumentException("Checkpoint lost more Helpers than could have retired.");
    }

    internal void ValidateStart(SourceObjectsState? state,int? worldFrame=null)
    {
        if(state is null)return;
        if(state.PhaseModel!=PhaseModel || state.PlanFingerprint!=_fingerprint || state.InputModel!=_inputModel || state.CombatModel!=_combatModel || state.PauseClockModel!=_pauseClockModel || state.SpaceModel!=_spaceModel || state.MachineModel!=_machineModel || state.FloatMotionModel!=_floatMotionModel)throw new ArgumentException("Object checkpoint plan fingerprint mismatch.");
        if(_singleTransitions.Count!=0 && state.NextInstanceId!=state.Instances.Count+1)
            ValidateRetirements(state,worldFrame);
        if(_repeatOwnedIds.Any(kv=>state.Instances.Count(i=>i.OwnerSeat==kv.Key)>1))
            throw new ArgumentException("Repeat creator checkpoint exceeds its single owned Helper population.");
        if(state.BarAssertion is {} bar) {
            var producer=state.Instances.FirstOrDefault(i=>i.InstanceId==bar.Emitter);
            if(producer is null || !_defs.TryGetValue(producer.DefinitionId,out var hud) ||
               !IsOpeningConfigProvider(producer) || hud.Program.BarController is not int site ||
               producer.StateTicks<=0 || site>=producer.Execution.FiredTicks.Count || producer.Execution.FiredTicks[site]!=producer.StateTicks-1)
                throw new ArgumentException("HUD assertion witness is not an executed eligible configuration controller.");
        }
        if((_scopes.Count==0)!=(state.RootVariables is null) || state.RootVariables is {} banks && Enumerable.Range(0,2)
            .Any(seat=>banks[seat].Keys.Any(key=>!(_scopes.GetValueOrDefault(seat)?.Slots.Contains(key)??false)) ||
                _scopes.GetValueOrDefault(seat)?.NativeIntegers?.Keys.Any(key=>!banks[seat].ContainsKey(key))==true))
            throw new ArgumentException("Root checkpoint bank does not match seat declaration.");
        foreach(var (key,bounds) in _repeatParentIntervals)
            if(!state.RootVariables![key.Seat].TryGetValue(key.Slot,out int value) || value<bounds.Min || value>bounds.Max)
                throw new ArgumentException("Repeat parent checkpoint is outside the authored root interval.");
        foreach(var effect in state.Explods?.Instances??[]) {
            SourceControllerProgram? source=null;
            SourceControllerProgram.Controller? c=null;
            if(effect.CreatorDefinition is {} name) {
                if(!_defs.TryGetValue(name,out var creator) || effect.Owner.HelperId>=state.NextInstanceId)
                    throw new ArgumentException("Unknown Explod helper creator.");
                source=creator.Programs.FirstOrDefault(p=>p.State==effect.SourceState);
            } else _rootEffectPrograms.TryGetValue((effect.Owner.Seat,effect.SourceState),out source);
            if(source is not null && effect.ControllerSite<source.Controllers.Count && source.Controllers[effect.ControllerSite] is {Kind:"explod"} declared)c=declared;
            if(effect.CreatorDefinition is null && effect.SourceState==5900 && NativeEntry(effect.Owner.Seat)?.EffectController(effect.ControllerSite) is {} opening){
                if(effect.CreatedFrame!=0)throw new ArgumentException("Native entry effects must retain their actual fresh-round birth frame.");
                c=opening;
            }
            if(c is null)
                throw new ArgumentException("Unknown Explod creation site.");
            int V(string key)=>int.Parse(c.Values[key].GetProperty("value").GetString()!,System.Globalization.CultureInfo.InvariantCulture);
            if(effect.ScreenLeftTop!=c.Screen ||
                effect.TerminalHold!=c.Values.ContainsKey("terminalhold") || effect.SourceId!=V("id") || effect.Animation!=V("anim") || effect.AnimationLength!=V("length") ||
                effect.LoopStart!=V("loopstart") || effect.RemoveTime!=V("removetime") || effect.OffsetX!=V("x") || effect.OffsetY!=V("y") ||
                effect.FacingFactor!=V("facing") || effect.Facing!=(effect.FacingFactor==1?effect.AnchorFacing:effect.AnchorFacing==Facing.Left?Facing.Right:Facing.Left) || effect.BindTarget!=V("target") || effect.PauseMoveTime!=V("pausemovetime") || effect.SuperMoveTime!=V("supermovetime") ||
                effect.IgnoreHitPause!=(V("ignorehitpause")!=0) || (V("bindtime")==-1 ? effect.BindTime!=-1 : effect.BindTime<0 || effect.BindTime>V("bindtime")))
                throw new ArgumentException("Explod checkpoint does not match its compiled source operands.");
        }
        foreach(var signal in state.Signals??[]) {
            var p=_defs.GetValueOrDefault(signal.Definition)?.Programs.FirstOrDefault(p=>p.State==signal.State);
            if(p is null || signal.Controller>=p.Controllers.Count || p.Controllers[signal.Controller] is not {Kind:"playsnd"} c ||
                int.Parse(c.Values["group"].GetProperty("value").GetString()!)!=signal.Group || int.Parse(c.Values["number"].GetProperty("value").GetString()!)!=signal.Number ||
                int.Parse(c.Values["channel"].GetProperty("value").GetString()!)!=signal.Channel)
                throw new ArgumentException("Object sound checkpoint has no matching source event site.");
        }
        if(state.Instances.Count>_maxObjects)throw new ArgumentException("Object checkpoint exceeds plan capacity.");
        foreach(var item in state.Instances) {
            if(item.Input?.HeldNativeStart==true && !AcceptsOpeningStart(item))
                throw new ArgumentException("Snapshot Start input belongs to no actual opening helper.");
            if(item.TargetBinding is {} lease) {
                FighterDefinition? issuer=lease.Issuer.Seat==0?_transferP1:_transferP2;
                bool proved=HasTargetBinding && HasHitStates(item) && issuer?.Moves.Any(m=>
                    m.SourceProgram?.Controllers.Any(c=>c.Kind=="targetbind" &&
                        Value(c,"x")==lease.X && Value(c,"y")==lease.Y && Value(c,"time")>lease.Remaining)==true)==true;
                if(!proved)throw new ArgumentException("Unknown TargetBind checkpoint lease source.");
                static int Value(SourceControllerProgram.Controller c,string field)=>
                    int.Parse(c.Values[field].GetProperty("value").GetString()!,System.Globalization.CultureInfo.InvariantCulture);
            }
            if(item.RootBinding is {} b) {
                if(!_defs.TryGetValue(item.DefinitionId,out var boundDef) || !boundDef.Programs.SelectMany(p=>p.Controllers).Any(c=>
                    c.Kind=="bindtoroot" && int.Parse(c.Values["x"].GetProperty("value").GetString()!)==b.X && int.Parse(c.Values["y"].GetProperty("value").GetString()!)==b.Y &&
                    int.Parse(c.Values["facing"].GetProperty("value").GetString()!)==b.Facing && (b.Remaining==-1 ? int.Parse(c.Values["time"].GetProperty("value").GetString()!)==-1 : b.Remaining>0 && b.Remaining<=int.Parse(c.Values["time"].GetProperty("value").GetString()!))))
                    throw new ArgumentException("Object binding checkpoint has no admitted source site.");
            }
            if(item.SpawnSite is int index) {
                if(index<0 || index>=_rules.Count)throw new ArgumentException("Unknown helper clock site.");
                var site=_rules[index];
                if(site.TargetDefinitionId!=item.DefinitionId || site.OwnerSeat is int seat && seat!=item.OwnerSeat ||
                    (site.ParentDefinitionId is null)!=(item.ParentInstanceId is null) ||
                    site.ParentDefinitionId is string p && !state.Instances.Any(i=>i.InstanceId==item.ParentInstanceId && i.DefinitionId==p) ||
                    (site.Space.HasValue && item.Combat is null)!=item.Space.HasValue ||
                    site.PauseClock.HasValue!=item.PauseClock.HasValue ||
                    site.PauseClock is {} allowance && item.PauseClock is {} clock &&
                        (!ValidBalance(clock.PauseRemaining,allowance.PauseMoveTime) || !ValidBalance(clock.SuperRemaining,allowance.SuperMoveTime)))
                    throw new ArgumentException("Helper clock does not match the authored spawn site.");
            }
            if(!_defs.TryGetValue(item.DefinitionId,out var def) || item.Continuation!=def.Phases || (item.Flow is null)!=(def.Machine is null) ||
                def.Machine is not null && (!CurrentMachine(def,item).Valid(item) || item.PendingTransfer is {} request && !ValidRequest(item,request)))
                throw new ArgumentException("Invalid source object state owner, entry or header.");
            if(def.Program.SourceFloatMotion!=item.FloatMotion.HasValue)throw new ArgumentException("Object numeric model missing from checkpoint.");
            var current=def.Machine is null?def.Program:CurrentMachine(def,item).States[item.StateNumber].Program;
            if(item.Combat is {} actualBody && ContactPhase(item) is {} cp && cp.SourceHitDefController is int binding) {
                int activation=cp.Attacks.Min(a=>a.FirstActiveFrame);
                bool activated=actualBody.Tick>=activation;
                if(item.Execution.FiredTicks.Count!=current.Controllers.Count ||
                    item.Execution.FiredTicks[binding]!=(activated?activation:-1) ||
                    item.Execution.ActiveHitDef!=(activated?binding:-1) ||
                    item.Execution.EvaluatedHitDef is {} payload && payload.Tick!=activation)
                    throw new ArgumentException("Object snapshot missing or inconsistent with authored activation.");
                current.ValidateCapture(item.Execution,actualBody.Tick);
            } else if(item.Execution.ActiveHitDef>=0)throw new ArgumentException("Static object cannot contain a dynamic capture.");
            if(def.SourceId!=item.SourceId || current.State!=item.StateNumber || !def.IndependentOfAirDuration && item.StateTicks>=def.Program.TotalFrames ||
                (def.Input is null)!=(item.Input is null) || (def.Combat is null)!=(item.Combat is null) ||
                (def.Input?.Channels is null)!=(item.Input?.LatchFrames is null) ||
                item.Input?.LatchFrames is {} stamps && stamps.Keys.Any(slot=>!def.Input!.Tracks(slot) || item.Execution.Variables.GetValueOrDefault(slot)<=0) ||
                item.Combat is { } body && (body.Health>def.Combat!.MaxHealth || !def.HasHitStates && (body.Tick>=def.Program.TotalFrames ||
                    body.CombatState!=def.Combat.Phase(body.Tick).SourceState) || def.HasHitStates && (body.CombatState!=item.StateNumber ||
                    body.Health==0 && item.GetHit is null || def.StateCombat is not null &&
                    (item.StateTicks>0 && body.Tick!=item.StateTicks-1 || item.StateTicks==0 && item.GetHit is null && body.Tick!=-1))) ||
                item.GetHit is not null && !def.HasHitStates || def.HasHitStates && item.Execution.MoveType!=current.InitialMoveType ||
                def.Machine is null && item.Execution.StateType!=current.InitialStateType ||
                item.Execution.FiredTicks.Count!=current.Controllers.Count ||
                !item.Execution.Variables.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(def.Program.InitialVariables.Keys))
                throw new ArgumentException("Object checkpoint does not match authored definition: "+item.DefinitionId);
            if(_scopes.GetValueOrDefault(item.OwnerSeat)?.RepeatOwnedLocalSingleTransition==true)
                ValidateSingleTransitionCheckpoint(def,item,worldFrame);
            else if(_scopes.GetValueOrDefault(item.OwnerSeat)?.RepeatOwnedLocalNonretiringNeutral==true)
                ValidateNonretiringCheckpoint(current,item);
            else if(_scopes.GetValueOrDefault(item.OwnerSeat)?.RepeatOwnedLocalIndependentAir==true &&
                (item.StateTicks>IndependentAirRetirement(current) || item.Flow?.CompletedTicks!=item.StateTicks ||
                 item.Execution.FiredTicks[^1]!=-1))
                throw new ArgumentException("Independent AIR snapshot exceeds its single authored state lifetime.");
            if(_scopes.GetValueOrDefault(item.OwnerSeat) is {RepeatOwnedLocalPredicateStore:true,RepeatOwnedLocalSingleTransition:false})
                ValidateRepeatLocalCheckpoint(current,item.Execution,item.StateTicks,_scopes[item.OwnerSeat].RepeatOwnedLocalParentSelect);
            if(def.Input?.NativeCommands is {} commands) {
                var nativeClock=item.Input?.NativeClock??throw new ArgumentException("Native helper command clock missing from checkpoint.");
                commands.Validate(nativeClock);
                if(item.Execution.MoveType!=current.InitialMoveType)throw new ArgumentException("Native helper authored move type differs from checkpoint.");
                if(item.StateTicks>1 && nativeClock.Ages==0)throw new ArgumentException("An advancing helper must have sampled its native command clock.");
            }
            else if(item.Input?.NativeClock is not null)
                throw new ArgumentException("Unexpected native helper command clock in legacy profile.");
            if(current.OwnProjection is {} projection &&
               item.Execution.FiredTicks[projection.Controller]!=projection.ExpectedFiring(item.StateTicks))
                throw new ArgumentException("Object projection firing is not consistent with its own authored clock.");
            if(current.NativeInvisibleController is int invisible &&
               item.Execution.FiredTicks[invisible]!=item.StateTicks-1)
                throw new ArgumentException("Native Invisible firing is not consistent with its own authored clock.");
            if(item.LastBarEmissionFrame.HasValue && (!IsOpeningConfigProvider(item) || current.BarController is not int hudSite ||
               item.Execution.FiredTicks[hudSite]<0))
                throw new ArgumentException("HUD world-frame evidence is not attached to its executed source program.");
            if(current.OwnHitFilter is {} filter && item.Execution.FiredTicks[filter.Schedule.Controller]!=
               filter.ExpectedFiring(item.StateTicks))
                throw new ArgumentException("Object hit-slot firing is not consistent with its own authored clock.");
        }
    }

    private static bool ValidBalance(int current,int initial) => initial<0 ? current==initial : current>=0 && current<=initial;

    // The authoritative root phase has finished. Existing objects advance by instance ID.
    // On a global freeze, only explicitly eligible clocks run; ordinary root global scans do not.
    internal SourceObjectsState? AdvancePaused(BattleState state,IReadOnlyList<FighterState> next,
        FrameInput input,SourceObjectPause pause,StageDefinition stage,bool requestedSuper=false,SourceExplodFrame? effects=null,SourceRandomFrame? random=null) =>
            state.RoundOutro.IsActive && HasPhaseContinuations ? AdvancePhase(state,next,
                state.RoundOutro.WinnerTick.HasValue?SourceObjectPhases.WinnerOutro:SourceObjectPhases.RoundOutro,stage,pause,random) :
            (!_inputModel && !_pauseClockModel && state.SourceObjects?.Explods is null) || state.SourceObjects is null && !(requestedSuper && _pauseClockModel)
            ? state.SourceObjects : Advance(state,next,input,pause,allowSpawns:false,stage:stage,requestedSuper:requestedSuper,effects:effects,random:random);

    // A newly requested superpause follows the pre-CMD global controller pass.
    // Commit once. Legacy programs suspend immediately; native-clock programs see the request on the next committed step.
    internal SourceObjectsState CommitPauseEntryGlobals(BattleState s,IReadOnlyList<FighterState> next,FrameInput input,
        StageDefinition stage,GlobalFrame global,IReadOnlyList<SourceActionCreation>? actionCreations=null,SourceExplodFrame? effects=null,SourceRandomFrame? random=null)=>Advance(s,next,input,SourceObjectPause.Super,false,stage,global:global,requestedSuper:true,actionCreations:actionCreations,effects:effects,random:random);

    internal IReadOnlyList<BufferedResult> CommandCandidates(BattleState state,int seat,FighterDefinition fighter)
    {
        if(state.SourceObjects is not { } committed || _routes.Count==0)return Array.Empty<BufferedResult>();
        var accepted=new List<BufferedResult>();
        foreach(var route in _routes) {
            if(route.OwnerSeat!=seat || committed.ReadUnique(seat,route.SourceId,route.Slot) is not
                {Kind:SourceObjectReadKind.Found,Value:>0})continue;
            var provider=committed.Instances.Single(i=>i.OwnerSeat==seat && i.SourceId==route.SourceId);
            if(_defs[provider.DefinitionId].Input?.Tracks(route.Slot)!=true ||
                provider.Input?.LatchFrame(route.Slot) is not int edge || edge>=state.Frame)continue;
            if(accepted.Any(r=>r.Match.CommandId==route.CommandId))continue;
            var command=fighter.FindCommandById(route.CommandId)!;
            var match=new CommandMatch(route.CommandId,seat,state.Frame,edge,edge,edge,
                command.Priority,0,state.Frame,Array.Empty<int>());
            accepted.Add(BufferedResult.UnscopedRecognition(match,inSuperPause:false,actionBufferFrames:0));
        }
        return accepted;
    }

    // The established actor runs one ordered object-local pass before contact:
    // on a dynamic HitDef activation tick, or every eligible tick of a proved
    // live NotHitBy row. Later commitment reuses this execution. External
    // mutation, nonlocal conditions and input channels are out of that bridge.
    internal SourceActionState PrepareActivation(SourceObjectInstance actor,SourceObjectsState visible,ref int scans,SourceTargetFrame? targets=null,SourceRandomFrame? random=null) {
        var p=_defs[actor.DefinitionId].Program;
        if((scans+=p.Controllers.Count)>_controllerBudget)throw new InvalidOperationException("Source object controller budget exceeded.");
        return p.AdvanceObjectLogic(actor,null,InputBits.None,null,visible,
            (_,_,_)=>throw new InvalidOperationException("Unproved object attack-actor parent write."),null,targets:targets,random:random);
    }

    internal SourceObjectCombatProfile? BodyProfile(SourceObjectInstance item) => _defs[item.DefinitionId].Combat;
    internal bool HasOwnMeleeContactFilter => _defs.Values.Any(d=>d.UsesPreContactOwnFilter);
    internal bool NeedsOwnPreContactPass(SourceObjectInstance item) => _defs[item.DefinitionId].UsesPreContactOwnFilter;
    internal SourceOwnHitMask? PreparedOwnHitFilter(SourceObjectInstance item) =>
        _defs[item.DefinitionId].UsesPreContactOwnFilter
            ? _defs[item.DefinitionId].Program.OwnHitFilterAt(item.Execution,item.Combat!.Value.Tick) : null;
    internal SourceOwnHitMask? ActiveOwnHitFilter(SourceObjectInstance item) =>
        _defs[item.DefinitionId].Program.ActiveOwnHitFilter(item);
    internal bool HasOwnedActorStates(SourceObjectInstance item)=>_defs[item.DefinitionId].StateCombat is not null;
    internal SourceObjectCombatPhase ContactPhase(SourceObjectInstance item)=>
        _defs[item.DefinitionId].StateCombat?.GetValueOrDefault(item.StateNumber)?.Phase??BodyProfile(item)!.Phase(item.Combat!.Value.Tick);
    internal bool HasHitStates(SourceObjectInstance item)=>_defs[item.DefinitionId].HasHitStates;
    internal bool UsesTargetConsumers=>_defs.Values.Any(d=>d.Programs.Any(p=>p.UsesTargetConsumers));
    internal bool UsesRandom=>_defs.Values.Any(d=>d.Programs.Any(p=>p.UsesRandom))||HasNativeOpeningRandom;
    internal int TargetSelectionId(SourceObjectInstance item)=>(_defs[item.DefinitionId].Machine is null?_defs[item.DefinitionId].Program:CurrentMachine(_defs[item.DefinitionId],item).States[item.StateNumber].Program).TargetSelectionId(item.Execution);
    internal SourceObjectHitOverride? HitOverride(SourceObjectInstance item)=>_defs[item.DefinitionId].HitOverride;
    internal bool KeepsReceiverState(SourceObjectInstance item)=>_defs[item.DefinitionId].Program.KeepsReceiverState(item.Execution);

    public IReadOnlyList<SourceObjectPose> VisualPoses(BattleState state)
    {
        var poses=CombatPoses(state).ToList();
        foreach(var item in state.SourceObjects?.Instances??[]) {
            var definition=_defs[item.DefinitionId];
            if(item.Combat is not null || !definition.Presentation)continue;
            var program=definition.Machine?.States[item.StateNumber].Program??definition.Program;
            if(program.HidesOwnBody(item))continue;
            var pose=item.Space??throw new InvalidOperationException("Visible source object requires its actual world pose.");
            // Both explicit StateDef forms (same or different AIR) start on destination Time=0.
            int visualTick=Math.Max(0,item.StateTicks-1);
            // For the proved single edge with omitted anim, logical State Time resets but
            // the same default-loop AIR continues from the actor's independently clocked total.
            if(_scopes.GetValueOrDefault(item.OwnerSeat)?.RepeatOwnedLocalInheritedAnimation==true &&
               _singleTransitions.TryGetValue(item.DefinitionId,out var inherited) &&
               item.StateNumber==inherited.Destination.State)
                visualTick=Math.Max(0,item.Flow!.Value.CompletedTicks-1);
            if(definition.WinnerUntilRoundEnd)visualTick=Math.Min(visualTick,program.TotalFrames-1);
            poses.Add(new(item.InstanceId,item.OwnerSeat,item.DefinitionId,item.StateNumber,program.Animation,
                visualTick,item.Facing,pose.X,pose.Y,0,0,[],[]) {
                BirthPalette = item.SpawnSite is int site ? _rules[site].BirthPalette : null
            });
        }
        return poses.OrderBy(p=>p.InstanceId).ToArray();
    }
    public IReadOnlyList<SourceObjectPose> CombatPoses(BattleState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateStart(state.SourceObjects,state.Frame);
        if(state.SourceObjects is not {CombatModel:true} domain)return Array.Empty<SourceObjectPose>();
        var poses=new List<SourceObjectPose>();
        foreach(var item in domain.Instances) {
            if(item.Combat is not { } body || BodyProfile(item) is not { } profile)continue;
            var phase=ContactPhase(item);
            var current=_defs[item.DefinitionId].HasHitStates?CurrentMachine(_defs[item.DefinitionId],item).States[item.StateNumber].Program:null;
            poses.Add(new(item.InstanceId,item.OwnerSeat,item.DefinitionId,current?.State??phase.SourceState,current?.Animation??phase.Animation,
                current is null?Math.Max(0,body.Tick-phase.FirstTick):Math.Max(0,item.StateTicks-1),item.Facing,body.X,body.Y,body.Health,body.HitstopRemaining,
                current is not null && (item.Flow?.BorrowedCorpus is not null || current.State!=phase.SourceState)?[]:
                    Array.AsReadOnly(SourceObjectCombatProfile.Strikes(item,phase).Select(a=>a.Box).ToArray()),
                CombatHurtboxes(item,phase)));
        }
        return poses.AsReadOnly();
    }

    internal SourceObjectsState Advance(BattleState state,IReadOnlyList<FighterState> next,FrameInput input,
        SourceObjectPause pause=SourceObjectPause.None,bool allowSpawns=true,StageDefinition? stage=null,
        IReadOnlyDictionary<int,SourceObjectCombatBody>? resolvedBodies=null,GlobalFrame? global=null,bool requestedSuper=false,IReadOnlyList<SourceActionCreation>? actionCreations=null,(int Seat,int Tick,string? Branch)? winnerFrame=null,RoundOutroState? knockoutCarry=null,SourceExplodFrame? effects=null,SourceObjectPhases? executionPhase=null,bool matchOver=false,IReadOnlyDictionary<int,SourceActionState>? preparedActivations=null,int activationScans=0,
        IReadOnlyDictionary<int,SourceObjectInstance?>? preparedActors=null,IReadOnlyDictionary<int,SourceObjectHitResponse>? incomingHits=null,SourceTargetFrame? targets=null,int interruptedBinders=0,int? openingPhase=null,SourceRandomFrame? random=null)
    {
        bool openingPalette=openingPhase.HasValue;
        effects??=new SourceExplodFrame(state.SourceObjects?.Explods,state);
        var prior=executionPhase is {} phase && state.SourceObjects is {} phaseBefore?PhasePopulation(phaseBefore,phase):
            knockoutCarry is null?state.SourceObjects:KeepKnockoutCarry(state.SourceObjects,knockoutCarry);
        var signals=new List<SourceObjectSignal>();
        HashSet<int>? firedBars=null;
        bool roundNotOver=false,roundNotSkip=false;
        var discarded=new HashSet<int>();
        var banks=_scopes.Count==0?null:CopyBanks(global?.View??prior);
        int nextId=prior?.NextInstanceId ?? 1, budget=_controllerBudget-(global?.Scans??0)-activationScans, spawns=0;
        if(budget<0)throw new InvalidOperationException("Source object controller budget exceeded.");
        var survivors=new List<SourceObjectInstance>();
        var alive=new Dictionary<int,int>();var advanced=new List<SourceObjectInstance>();
        // A SuperPause requested by the current root action enters the native source clock next frame.
        var sourcePause=requestedSuper ? pause & ~SourceObjectPause.Super : pause;
        // Same-seat native A helpers precede I helpers even when an active
        // root ran before A. Newborns still append in birth order below.
        // Persist the allocator order, not this action-pass order.
        bool rootBirthsMaterialized=false;
        var sharedReservations=new List<(SourceObjectSpawnRule Rule,SourceObjectInstance Creator)>();
        var sharedBornIds=new HashSet<int>();
        IEnumerable<SourceObjectInstance> actionOrder=prior?.Instances??Array.Empty<SourceObjectInstance>();
        if(_mixedNativeIdle)actionOrder=actionOrder.OrderByDescending(h=>_defs[h.DefinitionId].NativePriorityActor).ThenBy(h=>h.InstanceId);
        foreach(var objectState in actionOrder) {
            if(objectState.ParentInstanceId is int parent && !alive.ContainsKey(parent))continue;
            var root=state.Fighter(objectState.OwnerSeat);
            if(next[objectState.OwnerSeat].Health<=0 && executionPhase is null)continue;
            if(global?.PriorityActors is {} early && early.TryGetValue(objectState.InstanceId,out var committedActor)) {
                if(committedActor is null){discarded.Add(objectState.InstanceId);continue;}
                alive.Add(committedActor.InstanceId,survivors.Count);survivors.Add(committedActor);
                continue; // Already sampled/executed in the priority transaction; never tick twice.
            }
            var item=objectState;
            bool prepared=false;
            if(preparedActors is not null && preparedActors.TryGetValue(item.InstanceId,out var actor)) {
                if(actor is null)continue;
                item=actor;prepared=true;
            }
            if(resolvedBodies is not null && resolvedBodies.TryGetValue(item.InstanceId,out var resolved)) {
                if(resolved.Health<=0 && !_defs[item.DefinitionId].HasHitStates)continue;
                item=item with {Combat=resolved};
            }
            var def=_defs[item.DefinitionId];
            if(executionPhase==SourceObjectPhases.WinnerOutro && item.SpawnSite is int winSite && _rules[winSite].Phase==SourceObjectSpawnRule.Timing.WinnerOutro &&
                state.RoundOutro.WinnerTick>=WinnerDuration(item.OwnerSeat,state.RoundOutro.Reason)) {
                alive.Add(item.InstanceId,survivors.Count);survivors.Add(item);continue;
            }
            bool hitstop=objectState.Combat?.HitstopRemaining>0 ||
                objectState.Combat is null && root.HitstopRemainingFrames>0;
            var blocked=pause | (hitstop ? SourceObjectPause.Hitstop : SourceObjectPause.None);
            var inputProfile=def.Input;
            bool sampleAllowed=(blocked & ~(inputProfile?.SampleDuring??SourceObjectPause.None))==0;
            bool executeAllowed=(blocked & ~(inputProfile?.AdvanceDuring??SourceObjectPause.None))==0;
            if(item.PauseClock is {} remaining) {
                // This domain admits only neutral helpers: root hitstop isn't their own hitstop.
                // No body, physics, animation player, contacts or incoming hitpause can be fabricated.
                var grant=HelperGrant(remaining,sourcePause,birth:false);
                sampleAllowed=grant.MaySample;
                executeAllowed=grant.MayRun;
                item=item with {PauseClock=grant.Next};
            }
            var clock=item.Input;
            RelativeInput? sampled=null;InputBits pressed=InputBits.None;
            if(inputProfile is not null) {
                var raw=input.ForPlayer(item.OwnerSeat);
                var physical=raw & DirectionResolver.AttackButtons;
                bool heldStart=openingPalette && AcceptsOpeningStart(item) && (raw&InputBits.Start)!=0;
                if(inputProfile.NativeCommands is {} native) {
                    if(openingPalette)throw new InvalidOperationException("Native helper input not admitted in opening phase.");
                    clock=SampleNativeClock(native,item,raw,sourcePause,executeAllowed,state);
                } else {
                    if(sampleAllowed) {
                        sampled=DirectionResolver.Resolve(raw,item.Facing);
                        pressed=physical & ~clock!.Value.HeldButtons;
                        if(inputProfile.Channels is null)pressed&=inputProfile.Button;
                        if(heldStart && !clock.Value.HeldNativeStart)pressed|=InputBits.Start;
                    }
                    // Observe held levels even in a suspended clock, but do not issue an edge.
                    clock=clock!.Value with {HeldButtons=physical,HeldNativeStart=heldStart};
                }
                item=item with {Input=clock};
            }
            if(executeAllowed && !prepared) {
                // The actual existing I creator executes its shared -1
                // site before its local body (which may destroy it).
                ReserveSharedIdleBirth(item);
                var space=Context(item);
                var latched=inputProfile is null || inputProfile.NativeCommands is not null?null:new HashSet<string>(StringComparer.Ordinal);
                var updated=Tick(def,item,sampled,pressed,latched,space);
                if(updated is null){discarded.Add(item.InstanceId);continue;}
                item=updated;
                var execution=item.Execution;
                if(inputProfile is not null)clock=clock!.Value.Commit(inputProfile,execution,latched,state.Frame);
                space?.AdvanceMotion();
                var facing=space?.Facing??item.Facing;
                if(inputProfile?.FaceOpponent==true && space?.Turned!=true) {
                    var own=space?.Pose.X??next[item.OwnerSeat].PositionX;var other=next[1-item.OwnerSeat].PositionX;
                    if(own!=other)facing=other>own ? Facing.Right : Facing.Left;
                }
                item=item with {Input=clock,Facing=facing,Space=space?.Pose??item.Space,FloatMotion=space?.FloatMotion??item.FloatMotion,RootBinding=space?.Binding};advanced.Add(item);
            }
            // Local H exit and a fresh receiver contact clear the old bind
            // before native post-collision binder interruption is consulted.
            if(incomingHits is not null && incomingHits.TryGetValue(item.InstanceId,out var incomingHit))item=EnterGetHit(item,incomingHit,state.Frame);
            if(item.TargetBinding is {} lease) {
                if(item.Execution.MoveType!="H" || item.StateNumber==5150)item=item with {TargetBinding=null};
                else if((interruptedBinders & (1<<lease.Issuer.Seat))!=0)item=InterruptTargetBinding(item,state.Frame);
                else if(prepared)item=item with {TargetBinding=lease with {Remaining=lease.Remaining-1}};
            }
            alive.Add(item.InstanceId,survivors.Count);survivors.Add(item);
        }
        // Persistent global conditions see the committed start-of-tick population, plus
        // reservations by earlier eligible global sites. Retirement becomes visible next tick.
        Dictionary<(int Seat,int Id),int>? reserved=null;
        Queue<SourceObjectInstance>? newborns=_pauseClockModel?new():null;
        if(global is not null)foreach(var seat in _sites.Keys.Order())foreach(var site in _sites[seat])
            if(site.Spawn is {} r && global.Accepted.Contains(r) && (next[seat].Health>0 ||
                executionPhase==SourceObjectPhases.RoundOutro && SourceObjectPhaseDomain.Retained(_defs[r.TargetDefinitionId].Phases) && state.Fighter(seat).Health>0))
                Create(r,seat,_orderedRootBirths?state.Fighter(seat):next[seat],null);
        // The tail is reserved only after the actual root command choice. It has
        // no late GlobalTick fallback; birth inherits the pre-body root identity/facing.
        if(global is not null)foreach(var rule in _rootMinusOneTail)
            if(global.Accepted.Contains(rule) && next[rule.OwnerSeat!.Value].Health>0)
                Create(rule,rule.OwnerSeat.Value,state.Fighter(rule.OwnerSeat.Value),null);
        rootBirthsMaterialized=true;
        foreach(var reservation in sharedReservations){
            // Use the actual creator identity even if its later own body
            // retired it. This child must execute and terminate this tick.
            sharedBornIds.Add(nextId);
            Create(reservation.Rule,reservation.Creator.OwnerSeat,state.Fighter(reservation.Creator.OwnerSeat),reservation.Creator);
        }
        foreach(var request in actionCreations??[]) {
            var rule=_rules.SingleOrDefault(r=>r.Phase==SourceObjectSpawnRule.Timing.RootController && r.OwnerSeat==request.Seat && r.RootMoveId==request.MoveId && r.ControllerSite==request.Site)
                ??throw new InvalidOperationException("Unresolved executed source creation site.");
            if (rule.BirthClock is { } clock &&
                (request.Invocation is not { } call || !clock.Accepts(call)))
                throw new ArgumentException("Selected birth does not match its source controller.");
            Create(rule,request.Seat,request.Creator,null);
        }
        if(winnerFrame is {} winner)foreach(var rule in _winnerRules[winner.Seat]) {
            if(rule.WinnerTick==winner.Tick && rule.WinnerBranch==winner.Branch)Create(rule,winner.Seat,next[winner.Seat],null);
        }
        if(winnerFrame is null && knockoutCarry is null && executionPhase is null && (allowSpawns || _pauseClockModel))foreach(var rule in _rules) {
            if(rule.Phase is SourceObjectSpawnRule.Timing.RootController or SourceObjectSpawnRule.Timing.WinnerOutro or SourceObjectSpawnRule.Timing.RootMinusOneTail)continue;
            if(rule.OwnerSeat is int seat) {
                if(!allowSpawns && !(requestedSuper && rule.PauseClock.HasValue))continue;
                var root=next[seat];
                if(root.Health<=0)continue;
                if(rule.Phase==SourceObjectSpawnRule.Timing.GlobalTick) {
                    if(_scopes.GetValueOrDefault(seat)?.OwnMinusThreeWithRootCreators==true ||
                       global is not null && _sites.ContainsKey(seat))continue;
                    if(state.Fighter(seat).HitstopRemainingFrames>0 && !rule.IgnoreHitPause)continue;
                    if(--budget<0)throw new InvalidOperationException("Source global controller budget exceeded.");
                    var definition=_defs[rule.TargetDefinitionId];
                    int Count(int id)=>(prior?.CountOwned(seat,id)??0)+(id<=0?reserved?.Where(p=>p.Key.Seat==seat).Sum(p=>p.Value)??0:reserved?.GetValueOrDefault((seat,id))??0);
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
                    if((allowSpawns || parent.PauseClock.HasValue) && parent.DefinitionId==rule.ParentDefinitionId && (parent.Flow?.CompletedTicks??parent.StateTicks)==rule.CompletedParentTicks)
                        Create(rule,parent.OwnerSeat,next[parent.OwnerSeat],parent);
            }
        }
        // Native commandUpdate already ran. Newly allocated helpers run their first
        // neutral row after older instances, without synthesizing an input edge.
        // Allocate first, then execute in monotone ID order (also for nested births).
        // Legacy objects retain their prior next-frame activation contract.
        HashSet<int>? retired=null;
        while(newborns is not null && newborns.TryDequeue(out var born)) {
            if(born.ParentInstanceId is int parent && retired?.Contains(parent)==true){retired.Add(born.InstanceId);continue;}
            var def=_defs[born.DefinitionId];
            var grant=HelperGrant(born.PauseClock!.Value,sourcePause,birth:true);
            bool sharedBirth=sharedBornIds.Contains(born.InstanceId);
            if(!grant.MayRun){
                if(sharedBirth)throw new NotSupportedException("Shared -1 child must execute its actual first body.");
                continue;
            }
            // This stage does not execute creations from newly born I
            // actors. If their precise shared predicate would succeed,
            // fail closed instead of silently omitting a real creation.
            ReserveSharedIdleBirth(born,newborn:true);
            var space=Context(born);
            var advancedBirth=Tick(def,born,null,InputBits.None,null,space);
            if(advancedBirth is null){
                (retired??=new()).Add(born.InstanceId);
                if(_mixedNativeIdle)discarded.Add(born.InstanceId); // mark before later appended bodies
                continue;
            }
            if(sharedBirth)throw new NotSupportedException("Shared -1 child cannot survive its proved root-nonzero first body.");
            space?.AdvanceMotion();
            var init=advancedBirth with {PauseClock=grant.Next,Space=space?.Pose??advancedBirth.Space,FloatMotion=space?.FloatMotion??advancedBirth.FloatMotion,RootBinding=space?.Binding,Facing=space?.Facing??advancedBirth.Facing};
            survivors[alive[born.InstanceId]]=init;
            foreach(var site in _rules)if(site.ParentDefinitionId==born.DefinitionId && site.CompletedParentTicks==1)
                Create(site,born.OwnerSeat,next[born.OwnerSeat],init);
        }
        if(retired is not null)survivors.RemoveAll(i=>retired.Contains(i.InstanceId));
        SourceBarAssertion? bars=null;
        if(firedBars is not null) {
            for(int index=0;index<survivors.Count;index++) {
                var actor=survivors[index];
                if(!firedBars.Contains(actor.InstanceId))continue;
                survivors[index]=actor with {LastBarEmissionFrame=state.Frame};
                bars??=new(state.Frame,actor.InstanceId);
            }
        }
        if(_mixedNativeIdle)survivors.Sort((x,y)=>x.InstanceId.CompareTo(y.InstanceId));
        return new(_fingerprint,nextId,survivors,_inputModel,_combatModel,banks,_pauseClockModel,_spaceModel,_machineModel,_floatMotionModel) {Explods=effects.Commit(state.Frame,next,survivors,pause),PhaseModel=PhaseModel,BarAssertion=bars,Signals=signals.Count==0?null:signals.AsReadOnly(),Assertions=roundNotOver||roundNotSkip?new(state.Frame,roundNotOver,roundNotSkip):null};

        // Existing live/retired bodies and previously accepted births share
        // one count transaction. Reservation is never a fabricated sampled
        // instance or variable bank.
        int LiveHelperCount(int seat,int id)=>survivors.Count(i=>i.OwnerSeat==seat && (id<=0 || i.SourceId==id) &&
                (!_mixedNativeIdle || !discarded.Contains(i.InstanceId)))+
            (prior?.Instances.Count(i=>i.OwnerSeat==seat && (id<=0 || i.SourceId==id) && !alive.ContainsKey(i.InstanceId) && !discarded.Contains(i.InstanceId))??0)+
            (_mixedNativeIdle && !rootBirthsMaterialized && global is not null?
                global.Accepted.Count(r=>r.OwnerSeat==seat && (id<=0 || _defs[r.TargetDefinitionId].SourceId==id)):0)+
            (!rootBirthsMaterialized?sharedReservations.Count(r=>r.Creator.OwnerSeat==seat &&
                (id<=0 || _defs[r.Rule.TargetDefinitionId].SourceId==id)):0);

        void ReserveSharedIdleBirth(SourceObjectInstance creator,bool newborn=false)
        {
            if(!_mixedNativeIdle)return;
            var site=_rootMinusOneTail.FirstOrDefault(r=>r.OwnerSeat==creator.OwnerSeat &&
                r.SharedIdleCreators?.Contains(creator.DefinitionId,StringComparer.Ordinal)==true);
            if(site is null)return;
            if(--budget<0)throw new InvalidOperationException("Shared -1 controller budget exceeded.");
            var sync=site.Sync!;
            if(creator.Execution.Variables[sync.RootSlot]!=0 ||
                LiveHelperCount(creator.OwnerSeat,_defs[site.TargetDefinitionId].SourceId)!=0)return;
            if(newborn)throw new NotSupportedException("A newborn I's eligible shared -1 creation is not admitted.");
            // The source gate is creator-local zero. The separate root
            // nonzero precondition limits this implementation to a proved
            // terminal ghost. An otherwise eligible root-zero creation
            // could survive and is NOT silently skipped or replaced.
            if(banks is null || banks[creator.OwnerSeat][sync.RootSlot]==0 ||
                state.Round.IsFinished || state.RoundOutro.IsActive || state.SourceOpening is not null ||
                executionPhase is not null || knockoutCarry is not null)
                throw new NotSupportedException("Shared -1 creator would enter an unproved child survival or opening domain.");
            sharedReservations.Add((site,creator));
        }

        SourceObjectInstance? Tick(SourceObjectDefinition def,SourceObjectInstance receiver,RelativeInput? sample,InputBits edge,HashSet<string>? latched,ObjectSpaceContext? space)
        {
            void Assert(string flag){if(flag=="roundnotover")roundNotOver=true;else if(flag=="roundnotskip")roundNotSkip=true;else if(flag=="nobardisplay")(firedBars??=[]).Add(receiver.InstanceId);}
            int MatchPhase()=>openingPhase??(state.RoundOutro.IsActive?(state.RoundOutro.WinnerTick.HasValue?4:3):2);
            if(def.Program.UsesNativePriorityRoundState && (MatchPhase()!=2 || state.Round.IsFinished || state.SourceOpening is not null))
                throw new NotSupportedException("Native -1 RoundState reader has only its ordinary live battle host.");
            var bank=banks?[receiver.OwnerSeat];
            int HelperCount(int id)=>LiveHelperCount(receiver.OwnerSeat,id);
            void Signal(int sourceState,int site,int group,int number,int channel){
                if(signals.Count>=128)throw new InvalidOperationException("Source object event budget exceeded.");
                signals.Add(new(state.Frame,receiver.InstanceId,receiver.OwnerSeat,sourceState,site,receiver.DefinitionId,group,number,channel));
            }
            int ParentRead(string slot){
                if(receiver.ParentInstanceId is not int id)
                    return bank is not null && bank.TryGetValue(slot,out var rootValue)?rootValue:throw new SourceObjectReadException(SourceHitDefFault.UninitializedSlot);
                if(!alive.TryGetValue(id,out var index))throw new SourceObjectReadException(SourceHitDefFault.MissingObject);
                var actual=survivors[index];
                if(actual.OwnerSeat!=receiver.OwnerSeat || actual.RootFighterId!=receiver.RootFighterId)
                    throw new SourceObjectReadException(SourceHitDefFault.ForeignObject);
                return actual.Execution.Variables.TryGetValue(slot,out var value)?value:throw new SourceObjectReadException(SourceHitDefFault.UninitializedSlot);
            }
            Func<int,string,int>? readCurrent=openingPalette && def.Program.UsesCurrentHelperRead?
                (id,slot)=>ReadOpeningConfig(receiver,id,slot,survivors):null;
            if(def.Machine is not null)return RunMachine(def,receiver,sample,edge,global?.View??prior,(k,v,a)=>WriteParent(receiver,k,v,a),state.Frame,ref budget,latched,space,bank,ParentRead,
                state.RoundOutro.IsActive && state.RoundOutro.Reason==RoundEndReason.Knockout && state.RoundOutro.WinnerSeat==receiver.OwnerSeat,effects,HelperCount,Signal,MatchPhase(),state.RoundOutro.Reason==RoundEndReason.TimeOver && state.RoundOutro.WinnerSeat==receiver.OwnerSeat,Assert,matchOver,targets,OpeningPaletteFor(receiver,openingPalette),readCurrent,random);
            var p=def.Program;
            if(preparedActivations is not null && preparedActivations.TryGetValue(receiver.InstanceId,out var executed)) {
                int completed=checked(receiver.StateTicks+1);
                return executed.TerminalRequested || completed>=p.TotalFrames ? null : receiver with {Execution=executed,StateTicks=completed};
            }
            if((budget-=p.Controllers.Count)<0)throw new InvalidOperationException("Source object controller budget exceeded.");
            var execution=p.AdvanceObjectLogic(receiver,sample,edge,def.Input,global?.View??prior,(k,v,a)=>WriteParent(receiver,k,v,a),latched,space:space,rootBank:bank,readParent:ParentRead,effects:effects,frame:state.Frame,helperCount:HelperCount,signal:Signal,matchPhase:MatchPhase(),timeWon:state.RoundOutro.Reason==RoundEndReason.TimeOver && state.RoundOutro.WinnerSeat==receiver.OwnerSeat,knockoutWon:state.RoundOutro.IsActive && state.RoundOutro.Reason==RoundEndReason.Knockout && state.RoundOutro.WinnerSeat==receiver.OwnerSeat,assert:Assert,matchOver:matchOver,targets:targets,sourcePalette:OpeningPaletteFor(receiver,openingPalette),readCurrentHelper:readCurrent,random:random);
            int age=checked(receiver.StateTicks+1);
            return execution.TerminalRequested || !def.IndependentOfAirDuration && age>=p.TotalFrames ? null : receiver with {Execution=execution,StateTicks=age};
        }

        ObjectSpaceContext? Context(SourceObjectInstance item) => item.Space is {} pose ?
            new(pose,item.Facing,next[item.OwnerSeat].PositionX,next[1-item.OwnerSeat].PositionX,
                stage?.GroundY??throw new InvalidOperationException("Source helper position requires an authored ground."),item.FloatMotion) {Binding=item.RootBinding,RootY=next[item.OwnerSeat].PositionY,RootFacing=next[item.OwnerSeat].Facing} : null;

        void WriteParent(SourceObjectInstance item,string slot,int value,bool add)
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
            var current=new SourceActionState(null,oldAction.StartedFrame,bank,oldAction.FiredTicks,-1,oldAction.MoveType,oldAction.StateType);
            survivors[position]=parentItem with {Execution=current};
        }

        void Create(SourceObjectSpawnRule rule,int seat,FighterState root,SourceObjectInstance? parent)
        {
            if(survivors.Count>=_maxObjects)throw new InvalidOperationException("Source object capacity exceeded.");
            if(++spawns>_spawnBudget)throw new InvalidOperationException("Source object spawn budget exceeded.");
            if(nextId==int.MaxValue)throw new InvalidOperationException("Source object allocator exhausted.");
            var def=_defs[rule.TargetDefinitionId];var prog=def.Program;
            var initial=new SourceActionState(null,state.Frame,prog.InitialVariables,
                Enumerable.Repeat(-1,prog.Controllers.Count).ToArray(),-1,def.NativePriorityActor?"A":"I",prog.InitialStateType);
            // A GlobalTick site is evaluated from the committed pre-CMD root. Allocation is deferred
            // for determinism, but its explicit P1 birth offset must not see the later movement or
            // post-settlement turn. Keep legacy (no space) plans' original spawn behavior.
            var creatorRoot=rule.Phase==SourceObjectSpawnRule.Timing.GlobalTick && rule.Space.HasValue ? state.Fighter(seat) : root;
            var facing=parent?.Facing??creatorRoot.Facing;
            // P1 is the actual creator. Store world coordinates immediately; there is no ongoing follow.
            var creator=parent is not null && alive.TryGetValue(parent.InstanceId,out int pi) ? survivors[pi] : parent;
            SourceObjectSpace? bornSpace=null;
            if(rule.Space is {} birth) {
                SourceObjectSpace basis=creator is null ? new(creatorRoot.PositionX,creatorRoot.PositionY,0,0) :
                    creator.WorldPose??throw new InvalidOperationException("Unlocated helper birth parent.");
                int sign=facing==Facing.Right?1:-1;
                bornSpace=new(basis.X+FixedPoint.FromInt(birth.X)*sign,basis.Y-FixedPoint.FromInt(birth.Y),0,0);
                if(birth.FacingFactor<0)facing=facing==Facing.Right?Facing.Left:Facing.Right;
            }
            if(prog.SourceFloatMotion)bornSpace=SourceObjectFloatMotion.From(bornSpace??throw new InvalidOperationException("Missing source birth coordinates.")).Project();
            SourceObjectCombatBody? body=null;
            if(def.Combat is { } combat) {
                if(stage is null)throw new InvalidOperationException("Combat object requires the authored stage bounds.");
                // Use the parent's actually settled position, not an earlier kickoff position.
                var origin=creator?.WorldPose;
                var sign=facing==Facing.Right?1:-1;
                FixedPoint x=stage.ClampX(bornSpace?.X??((origin?.X??root.PositionX)+combat.SpawnX*sign));
                FixedPoint originY=bornSpace?.Y??((origin?.Y??root.PositionY)+combat.SpawnY);
                FixedPoint y=originY<stage.GroundY?stage.GroundY:originY;
                body=new(x,y,combat.VelocityX*sign,combat.VelocityY,combat.MaxHealth,CombatState:combat.Phases[0].SourceState);
            }
            var generated=new SourceObjectInstance(nextId++,def.SourceId,def.Id,seat,root.Id,parent?.InstanceId,prog.State,
                state.Frame,0,facing,initial,def.Input is null ? null :
                    // The palette host or an explicit independently clocked input profile owns a reset baseline.
                    // Birth itself never samples. A hold continuing through the first real
                    // helper sample is consequently a fresh edge for this controller only.
                    new SourceObjectInputState(openingPalette||def.Input.ResetOnBirth?InputBits.None:input.ForPlayer(seat)&DirectionResolver.AttackButtons,null) {
                        LatchFrames=def.Input.Channels is null?null:new ReadOnlyDictionary<string,int>(new Dictionary<string,int>()),
                        NativeClock=def.Input.NativeCommands?.Empty() },body,
                rule.PauseClock is {} a ? new(a.PauseMoveTime,a.SuperMoveTime) : null,
                (_pauseClockModel||_spaceModel)?_clockSites[rule]:null,body is null?bornSpace:null){Continuation=def.Phases,Flow=def.Machine is null?null:new(seat,0),FloatMotion=prog.SourceFloatMotion?SourceObjectFloatMotion.From(bornSpace??throw new InvalidOperationException("Unlocated source motion.")):null};
            alive.Add(generated.InstanceId,survivors.Count);survivors.Add(generated);
            if(generated.PauseClock.HasValue)newborns!.Enqueue(generated);
        }
    }

    private static SourceObjectInputState SampleNativeClock(SourceNativeButtonCommands native,SourceObjectInstance item,InputBits raw,
        SourceObjectPause sourcePause,bool executeAllowed,BattleState state)
    {
        // This authored mode consumes the real NewKOF relative/SOCD
        // output at the helper's own facing, not root recognition.
        var relative=DirectionResolver.Resolve(raw,item.Facing);
        SourceNativeRelativeDirection dirs=(relative.Up?SourceNativeRelativeDirection.Up:0) |
            (relative.Down?SourceNativeRelativeDirection.Down:0) | (relative.Back?SourceNativeRelativeDirection.Back:0) |
            (relative.Forward?SourceNativeRelativeDirection.Forward:0);
        var clock=item.Input!.Value;
        var stateClock=clock.NativeClock??throw new InvalidOperationException("Missing native input clock.");
        // Native commandUpdate still samples an existing independent
        // helper after its action budget expires. Only the explicit
        // pause-end window buffers; root hitstop is not own hitpause.
        // Super takes precedence, including when both pauses apply.
        bool max=(sourcePause&SourceObjectPause.MaxActivation)!=0;
        bool endBuffered=!executeAllowed && ((sourcePause&SourceObjectPause.Super)!=0?
            state.SuperPause.IsActive && state.SuperPause.RemainingFrames<=state.SuperPause.EndCommandBufferFrames:
            (sourcePause&SourceObjectPause.Scripted)!=0 && state.ScriptedPause.BufferSourceCommandsThisTick);
        int extra=endBuffered?1:0;
        // The caller supplies source logical levels explicitly. No
        // Taunt or four-button macro is promoted to source c/z/start.
        var nativeHeld=raw&native.AdmittedButtons;
        var nextClock=max?native.ObserveSuspended(stateClock,nativeHeld,native.UsesRelativeDirections?dirs:null):
            native.UsesRelativeDirections?native.SampleRelative(stateClock,nativeHeld,dirs,pauseEndBuffered:endBuffered,extraFrames:extra):
                native.Sample(stateClock,nativeHeld,pauseEndBuffered:endBuffered,extraFrames:extra);
        return clock with {NativeClock=nextClock};
    }

    // Before the root -2 pass, preview only already-live priority-5 helpers;
    // their optional own native root cell comes from the previous committed bank.
    // Same-seat root A runs first (the lower native root ID); ordinary legacy moves
    // conservatively retain late visibility when their native move-type is not authored.
    // Cross-seat reorder is observationally irrelevant within this isolated local corpus.
    private (SourceObjectsState? View,Dictionary<int,SourceObjectInstance?>? Actors,int Scans) PrepareNativePriority(BattleState state,FrameInput input)
    {
        var prior=state.SourceObjects;
        if(prior is null || !_defs.Values.Any(d=>d.NativePriorityActor))return(prior,null,0);
        var early=new Dictionary<int,SourceObjectInstance?>();var population=new List<SourceObjectInstance>();int scans=0;
        foreach(var actor in prior.Instances){
            var root=state.Fighter(actor.OwnerSeat);
            bool idlePriority=root.MoveId is null || root.SourceAction is {MoveType:"I"} source &&
                source.MoveId==root.MoveId && source.StartedFrame==root.MoveStartedFrame;
            if(!_defs[actor.DefinitionId].NativePriorityActor || !idlePriority || root.Health<=0){
                population.Add(actor);continue;
            }
            var def=_defs[actor.DefinitionId];var native=def.Input!.NativeCommands!;
            if(def.Program.UsesNativePriorityRoundState && (state.Round.IsFinished || state.RoundOutro.IsActive || state.SourceOpening is not null))
                throw new NotSupportedException("Native -1 RoundState reader has only its ordinary live battle host.");
            if((scans+=def.Program.Controllers.Count)>_controllerBudget)throw new InvalidOperationException("Source priority controller budget exceeded.");
            var sampled=actor with {Input=SampleNativeClock(native,actor,input.ForPlayer(actor.OwnerSeat),SourceObjectPause.None,true,state)};
            var execution=def.Program.AdvanceObjectLogic(sampled,null,InputBits.None,def.Input,prior,
                (_,_,_)=>throw new InvalidOperationException("Priority actor cannot write another actor."),null,
                rootBank:def.Program.NativePriorityRootReads.Count==0?null:prior.RootVariables![actor.OwnerSeat],matchPhase:2);
            int age=checked(actor.StateTicks+1);
            SourceObjectInstance? after=execution.TerminalRequested || age>=def.Program.TotalFrames?null:
                sampled with {Execution=execution,StateTicks=age};
            early.Add(actor.InstanceId,after);
            if(after is not null)population.Add(after);
        }
        if(early.Count==0)return(prior,null,0);
        return(new SourceObjectsState(prior.PlanFingerprint,prior.NextInstanceId,population,prior.InputModel,prior.CombatModel,
            prior.RootVariables,prior.PauseClockModel,prior.SpaceModel,prior.MachineModel,prior.FloatMotionModel),early,scans);
    }

    // The active native source global chooses Super first. Check the PRE-debit balance
    // (one unit grants that tick); positive alone decrements. No refill on pause enter/exit.
    // MAX is a distinct engine freeze; it does not run the source clock or spend a balance.
    // Birth bypasses the state gate once (unbound cmd at initialization), but never samples.
    private static (bool MayRun,bool MaySample,SourceHelperClock Next) HelperGrant(
        SourceHelperClock c,SourceObjectPause reasons,bool birth)
    {
        if((reasons&SourceObjectPause.MaxActivation)!=0)return(false,false,c);
        bool super=(reasons&SourceObjectPause.Super)!=0,normal=!super && (reasons&SourceObjectPause.Scripted)!=0;
        int balance=super?c.SuperRemaining:normal?c.PauseRemaining:-1;
        bool allowed=balance!=0;
        if(balance>0)c=super ? c with {SuperRemaining=balance-1} : c with {PauseRemaining=balance-1};
        return(birth||allowed,!birth&&allowed,c);
    }

    internal SourceObjectsState? Finish(SourceObjectsState? state) => state is null || state.Instances.Count==0 && state.Signals is null && state.Assertions is null && state.BarAssertion is null && (state.Explods is null || state.Explods.Instances.Count==0) && (state.RootVariables is null || state.RootVariables.All(b=>b.Count==0))
        ? state : new(state.PlanFingerprint,state.NextInstanceId,state.Instances.Where(i=>SourceObjectPhaseDomain.Retained(i.Continuation)).ToArray(),state.InputModel,state.CombatModel,state.RootVariables is null?null:OwnedRootBanks(state),state.PauseClockModel,state.SpaceModel,state.MachineModel,state.FloatMotionModel) {Explods=state.Explods?.Finish(),PhaseModel=state.PhaseModel};
}
