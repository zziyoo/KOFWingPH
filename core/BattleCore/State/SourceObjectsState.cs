using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Input;
using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.State;

public enum SourceObjectReadKind { Missing, Foreign, Ambiguous, Uninitialized, Found }

/// <summary>Only Found carries a value; a real zero is not a failure sentinel.</summary>
public readonly record struct SourceObjectRead(SourceObjectReadKind Kind, int? Value = null);

/// <summary>Authoritative neutral instance. SourceId is a script selector, not the runtime identity.
/// RootFighterId identifies the owning root; null ParentInstanceId means the root is the immediate parent.</summary>
public sealed record SourceObjectInstance(int InstanceId, int SourceId, string DefinitionId,
    int OwnerSeat, int RootFighterId, int? ParentInstanceId, int StateNumber,
    int CreatedFrame, int StateTicks, Facing Facing, SourceActionState Execution,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceObjectInputState? Input = null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceObjectCombatBody? Combat = null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceHelperClock? PauseClock = null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? SpawnSite = null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceObjectSpace? Space = null)
{
    // Local state time can stay fixed through hitstop/pause. The actual world
    // tick of the latest positive firing cannot be inferred from that clock.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? LastBarEmissionFrame {get;init;}
    // Combat bodies retain the existing collision-authoritative pose. Never serialize two competing coordinates.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceObjectPhases? Continuation {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceRootBinding? RootBinding {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceObjectFlow? Flow {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceObjectFloatMotion? FloatMotion {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceObjectGetHit? GetHit {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceObjectTransfer? PendingTransfer {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceObjectTargetBinding? TargetBinding {get;init;}
    // TargetState commits a new script-visible number before hitstop permits its body to enter.
    internal int StateNumberForController(bool useCombatPhase=false) =>
        PendingTransfer?.State??(useCombatPhase?Combat?.CombatState:null)??StateNumber;
    [JsonIgnore] public SourceObjectSpace? WorldPose => Combat is {} b ? new(b.X,b.Y,b.VelocityX,b.VelocityY) : Space;
}

public readonly record struct SourceObjectFlow(int StateOwnerSeat,int CompletedTicks)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? BorrowedCorpus {get;init;}
}
public sealed record SourceObjectTargetBinding(SourceTargetIdentity Issuer,int Remaining,int X,int Y);
public sealed record SourceObjectTransfer(int Seat,string Corpus,int State);
public readonly record struct SourceObjectSpace(FixedPoint X,FixedPoint Y,FixedPoint VelocityX,FixedPoint VelocityY);

/// <summary>Balances belong to an instance, not to its definition or to a pause episode.
/// A source negative stays unchanged (not a large positive sentinel). The owning instance separately records its exact spawn site.</summary>
public readonly record struct SourceHelperClock(int PauseRemaining,int SuperRemaining);

/// <summary>Immutable state of one round's logic objects. Instance IDs are not reused during a round.</summary>
public sealed record SourceBarAssertion(int Frame,int Emitter);

public sealed class SourceObjectsState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceExplodsState? Explods {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool PhaseModel {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceObjectSignal>? Signals {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceRoundAssertions? Assertions {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceBarAssertion? BarAssertion {get;init;}
    public const int MaxSupportedInstances = 128;
    public string PlanFingerprint { get; }
    public int NextInstanceId { get; }
    public IReadOnlyList<SourceObjectInstance> Instances { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool InputModel { get; }

    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool CombatModel { get; }
    [JsonPropertyName("RootVariables"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<IReadOnlyDictionary<string,int>>? RootStorage {get;}
    [JsonIgnore] public IReadOnlyList<IReadOnlyDictionary<string,int>>? RootVariables {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceRootPresence?>? RootPresence {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool PauseClockModel {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool SpaceModel {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool MachineModel {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool FloatMotionModel {get;}
    [JsonIgnore] internal int SnapshotVersion => PhaseModel ? BattleState.SourceObjectPhasesVersion : Explods is not null ? BattleState.SourceExplodsVersion : FloatMotionModel ? BattleState.SourceFloatMotionVersion : MachineModel ? BattleState.SourceObjectMachineVersion : SpaceModel ? BattleState.SourceObjectSpaceStateVersion : PauseClockModel ? BattleState.SourcePauseClockStateVersion : RootVariables is not null ? BattleState.SourceGlobalsStateVersion : CombatModel ? BattleState.SourceObjectCombatStateVersion :
        InputModel ? BattleState.SourceObjectInputStateVersion : BattleState.SourceObjectsStateVersion;

    public SourceObjectsState(string planFingerprint,int nextInstanceId,IReadOnlyList<SourceObjectInstance> instances,bool inputModel=false,bool combatModel=false,IReadOnlyList<IReadOnlyDictionary<string,int>>? rootVariables=null,bool pauseClockModel=false,bool spaceModel=false,bool machineModel=false,bool floatMotionModel=false)
        :this(planFingerprint,nextInstanceId,instances,inputModel,combatModel,rootVariables,pauseClockModel,spaceModel,machineModel,floatMotionModel,null){}
    [JsonConstructor]
    public SourceObjectsState(string planFingerprint,int nextInstanceId,IReadOnlyList<SourceObjectInstance> instances,bool inputModel,bool combatModel,IReadOnlyList<IReadOnlyDictionary<string,int>>? rootStorage,bool pauseClockModel,bool spaceModel,bool machineModel,bool floatMotionModel,IReadOnlyList<SourceRootPresence?>? rootPresence)
    {
        ArgumentNullException.ThrowIfNull(instances);
        if(planFingerprint is not { Length:64 } || !planFingerprint.All(c=>c is >='0' and <='9' or >='A' and <='F'))
            throw new ArgumentException("Invalid source object plan fingerprint.");
        if(nextInstanceId<1 || instances.Count>MaxSupportedInstances)
            throw new ArgumentException("Invalid source object allocator or instance count.");
        var copy=instances.ToArray();
        var seen=new Dictionary<int,SourceObjectInstance>();
        int last=0;
        for(int index=0;index<copy.Length;index++) {
            var item=copy[index];
            if(item is null || item.InstanceId<=last || item.InstanceId>=nextInstanceId || item.SourceId<0 ||
                !SourceObjectDefinition.ValidId(item.DefinitionId) || item.OwnerSeat is not (0 or 1) || item.RootFighterId<0 ||
                item.StateNumber<0 || item.CreatedFrame<0 || item.StateTicks<0 ||
                item.Facing is not (Facing.Left or Facing.Right))
                throw new ArgumentException("Invalid source object instance or allocation order.");
            if(item.TargetBinding is {} lease && (lease.Issuer is null || lease.Issuer.InstanceId!=0 ||
                lease.Issuer.Seat!=1-item.OwnerSeat || item.Combat is null || item.Flow is null ||
                lease.Remaining is <0 or >=60 || lease.X is <-256 or >256 || lease.Y is <-256 or >0))
                throw new ArgumentException("Invalid bounded TargetBind lease.");
            if(item.PendingTransfer is {} request && (item.Flow is null || item.Combat is null || request.Seat!=1-item.OwnerSeat || !SourceObjectDefinition.ValidId(request.Corpus) || request.State<0))throw new ArgumentException("Invalid pending transfer.");
            if(item.FloatMotion is {} numeric) {
                numeric.Validate();
                if(!floatMotionModel || item.Space!=numeric.Project())throw new ArgumentException("Source motion projection mismatch.");
            }
            if(item.Space.HasValue && (!spaceModel || item.Combat.HasValue) || item.SpawnSite.HasValue!=(pauseClockModel||spaceModel) || item.SpawnSite is <0 or >=128 ||
                item.PauseClock is not null && (!pauseClockModel || item.Combat is not null))
                throw new ArgumentException("Invalid source helper pause clock.");
            if(item.ParentInstanceId is int pid &&
                (!seen.TryGetValue(pid,out var parent) || parent.OwnerSeat!=item.OwnerSeat ||
                    parent.RootFighterId!=item.RootFighterId || parent.CreatedFrame>item.CreatedFrame || parent.CreatedFrame==item.CreatedFrame && parent.PauseClock is null))
                throw new ArgumentException("Invalid source object parent.");
            bool ownedAttacking=item.Combat is not null && item.Flow is {BorrowedCorpus:null} && item.Execution?.MoveType=="A";
            bool nativeLogicalAttack=item.Combat is null && item.Flow is null && item.Input?.NativeClock is not null &&
                item.PauseClock.HasValue && item.Space is null && item.Execution?.MoveType=="A";
            if(item.Execution is null || (item.Execution.ActiveHitDef<0 ? item.Execution.MoveId is not null || item.Execution.MoveType!="I" && !ownedAttacking && !nativeLogicalAttack && !(item.GetHit is not null && item.Flow is not null && item.Execution.MoveType=="H") || item.Execution.EvaluatedHitDef.HasValue : item.Combat is null || item.Execution.MoveId!=item.DefinitionId || item.Execution.MoveType!="A" || !item.Execution.EvaluatedHitDef.HasValue) || (item.Flow is null ? item.Execution.StartedFrame!=item.CreatedFrame : item.Execution.StartedFrame<item.CreatedFrame) ||
                item.Flow is {} flow && (!machineModel || (flow.BorrowedCorpus is null ? flow.StateOwnerSeat!=item.OwnerSeat : flow.StateOwnerSeat!=1-item.OwnerSeat || !SourceObjectDefinition.ValidId(flow.BorrowedCorpus)) || flow.CompletedTicks<item.StateTicks) ||
                item.Execution.ContactEpoch!=0 ||
                item.Execution.TerminalRequested || item.Execution.MotionFiredTicks.Count!=0 ||
                item.Execution.FiredTicks.Any(t=>t>=item.StateTicks) ||
                item.Input is { } input && (!inputModel ||
                    input.NativeClock is not null && (input.HeldButtons!=InputBits.None || input.HeldNativeStart || input.LastLatchFrame.HasValue || input.LatchFrames is not null) ||
                    (input.HeldButtons & ~DirectionResolver.AttackButtons)!=0 || input.LastLatchFrame<=item.CreatedFrame || input.LatchFrames is {} stamps &&
                    (input.LastLatchFrame.HasValue || stamps.Count>60 || stamps.Any(stamp=>
                        !SourceControllerProgram.IsSourceVariable(stamp.Key) || stamp.Value<=item.CreatedFrame))))
                throw new ArgumentException("Invalid source object execution state.");
            item.Execution.Validate(persistentObject:item.Flow.HasValue,unarmedActor:ownedAttacking||nativeLogicalAttack);
            if(item.Combat is { } body) {
                if(!combatModel)throw new ArgumentException("Combat body needs the authored combat snapshot model.");
                body.Validate(hitCapable:item.Flow is not null);
            }
            item.GetHit?.Validate(item);
            if(item.Input is {LatchFrames:{} frames} inputState){
                var ordered=new SortedDictionary<string,int>(StringComparer.Ordinal);
                foreach(var stamp in frames)ordered.Add(stamp.Key,stamp.Value);
                item=item with {Input=inputState with {LatchFrames=new System.Collections.ObjectModel.ReadOnlyDictionary<string,int>(ordered)}};
                copy[index]=item;
            }
            seen.Add(item.InstanceId,item);last=item.InstanceId;
        }
        if(rootPresence is not null && (rootStorage is null || rootPresence.Count!=2 || rootPresence.All(p=>p is null)))
            throw new ArgumentException("Invalid typed root presence declaration.");
        if(rootStorage is not null) {
            if(rootStorage.Count!=2 || rootStorage.Any(b=>b is null))throw new ArgumentException("Invalid per-seat root variables.");
            var logical=new IReadOnlyDictionary<string,int>[2];var physical=new IReadOnlyDictionary<string,int>[2];
            var masks=new SourceRootPresence?[2];
            for(int seat=0;seat<2;seat++){
                var bank=rootStorage[seat];var supplied=rootPresence?[seat];
                if(supplied is not null || bank is SourceSparseRootBank || bank.Keys.Any(SourceSparseRootBank.High)){
                    var sparse=bank as SourceSparseRootBank;
                    if(sparse is null || supplied is not null)sparse=new SourceSparseRootBank(bank,supplied);
                    logical[seat]=sparse;physical[seat]=sparse.Storage;masks[seat]=sparse.Presence;
                } else {
                    if(bank.Count>100 || bank.Any(k=>!SourceControllerProgram.IsSourceVariable(k.Key) || SourceControllerProgram.ExactVariable(k.Key,k.Value)!=k.Value))
                        throw new ArgumentException("Invalid per-seat root variables.");
                    logical[seat]=physical[seat]=new System.Collections.ObjectModel.ReadOnlyDictionary<string,int>(new SortedDictionary<string,int>(
                        bank.ToDictionary(x=>x.Key,x=>x.Value),StringComparer.Ordinal));
                }
            }
            RootVariables=Array.AsReadOnly(logical);RootStorage=Array.AsReadOnly(physical);
            if(masks.Any(p=>p is not null))RootPresence=Array.AsReadOnly(masks);
        }
        FloatMotionModel=floatMotionModel;MachineModel=machineModel;SpaceModel=spaceModel;PauseClockModel=pauseClockModel;PlanFingerprint=planFingerprint;NextInstanceId=nextInstanceId;InputModel=inputModel;CombatModel=combatModel;Instances=Array.AsReadOnly(copy);
    }

    internal void ValidateFrame(int frame,IReadOnlyList<FighterState> fighters)
    {
        Explods?.ValidateFrame(frame,fighters);
        int? expectedBarEmitter=null;
        foreach(var i in Instances) {
            if(i.LastBarEmissionFrame is int stamp) {
                if(stamp<i.CreatedFrame || stamp>=frame)throw new ArgumentException("Invalid HUD emitter world tick.");
                if(stamp==frame-1)expectedBarEmitter??=i.InstanceId;
            }
            if(i.Continuation is {} phases && (!PhaseModel || !SourceObjectPhaseDomain.Retained(phases) &&
                (!phases.HasFlag(SourceObjectPhases.Battle) || ((int)phases&~7)!=0) ||
                i.Combat is not null || i.Input is not null || i.ParentInstanceId.HasValue) ||
                i.RootBinding is {} b && (!PhaseModel || b.Remaining < -1 || b.Facing is < -1 or > 1 || Math.Abs((long)b.X)>1000000 || Math.Abs((long)b.Y)>1000000))
                throw new ArgumentException("Invalid source object phase or binding checkpoint.");
        }
        if(BarAssertion?.Emitter!=expectedBarEmitter || BarAssertion is {} bar && bar.Frame!=frame-1)
            throw new ArgumentException("Per-tick global bar assertion differs from the actual world-tick firing.");
        if(Assertions is {} flags && (!PhaseModel || flags.Frame!=frame-1))throw new ArgumentException("Invalid source per-tick assertions.");
        if(Signals is {} events && (!PhaseModel || events.Count>128 || events.Any(e=>e.Frame!=frame-1 || e.InstanceId<1 || e.InstanceId>=NextInstanceId ||
            e.Seat is not (0 or 1) || e.Group<0 || e.Number<0 || e.Channel is < -1 or > 31 || e.Controller is < 0 or >127)))
            throw new ArgumentException("Invalid committed object presentation signal.");
        foreach(var item in Instances)
            if(item.CreatedFrame==frame-1 && item.Input?.NativeClock is {Ages: not 0} ||
                item.GetHit?.AcceptedFrame>=frame || item.CreatedFrame>=frame || item.Execution.StartedFrame>=frame || (item.Flow?.CompletedTicks??item.StateTicks)>frame-item.CreatedFrame-(item.PauseClock is null?1:0) || item.Input?.LastLatchFrame>=frame || item.Input?.LatchFrames?.Values.Any(t=>t>=frame)==true ||
                item.Combat is { } body && (body.Tick>=frame-item.CreatedFrame-1 || body.IncomingAttackStart>=frame) ||
                fighters[item.OwnerSeat].Id!=item.RootFighterId)
                throw new ArgumentException("Source object snapshot is outside the root or battle frame.");
    }

    public SourceObjectRead ReadUnique(int ownerSeat,int sourceId,string variable)
    {
        if(ownerSeat is not (0 or 1) || sourceId<0 || !SourceControllerProgram.IsSourceVariable(variable))
            throw new ArgumentException("Invalid source object lookup.");
        return ReadOwnedVariable(ownerSeat,sourceId,variable,requireUnique:true);
    }

    /// <summary>Explicit native Helper(positive ID) selection from this committed
    /// population. Instance IDs are monotone creation order, and retired
    /// instances do not appear here. A zero or unset oldest slot is never a
    /// reason to skip to a newer actor. The existing unique-selector contract
    /// remains unchanged; this read cannot prove a caller's execution phase.</summary>
    public SourceObjectRead ReadFirstLiveOwned(int ownerSeat,int sourceId,string variable)
    {
        if(ownerSeat is not (0 or 1) || sourceId<=0 || !SourceControllerProgram.IsSourceVariable(variable))
            throw new ArgumentException("Invalid positive native helper lookup.");
        return ReadOwnedVariable(ownerSeat,sourceId,variable,requireUnique:false);
    }
    private SourceObjectRead ReadOwnedVariable(int ownerSeat,int sourceId,string variable,bool requireUnique)
    {
        var kind=FindOwned(ownerSeat,sourceId,requireUnique,out var own);
        if(own is null)return new(kind);
        return own.Execution.Variables.TryGetValue(variable,out int value)?new(SourceObjectReadKind.Found,value)
            :new(SourceObjectReadKind.Uninitialized);
    }
    internal SourceObjectReadKind FindUnique(int ownerSeat,int sourceId,out SourceObjectInstance? own)
        => FindOwned(ownerSeat,sourceId,requireUnique:true,out own);
    private SourceObjectReadKind FindOwned(int ownerSeat,int sourceId,bool requireUnique,out SourceObjectInstance? own)
    {
        own=null;bool foreign=false;
        foreach(var item in Instances) {
            if(item.SourceId!=sourceId)continue;
            if(item.OwnerSeat!=ownerSeat){foreign=true;continue;}
            if(!requireUnique){own=item;return SourceObjectReadKind.Found;}
            if(own is not null){own=null;return SourceObjectReadKind.Ambiguous;}
            own=item;
        }
        return own is not null?SourceObjectReadKind.Found:foreign?SourceObjectReadKind.Foreign:SourceObjectReadKind.Missing;
    }

    internal int CountOwned(int ownerSeat,int sourceId) =>
        Instances.Count(item=>item.OwnerSeat==ownerSeat && (sourceId<=0 || item.SourceId==sourceId));
}
