using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.State;

/// <summary>Round-local entity identity. A source selector alone never resolves an entity.</summary>
public sealed record SourceTargetIdentity(int Seat,int InstanceId,int CreatedFrame,int RootFighterId,
    int? ParentInstanceId=null,int SourceId=0,string? DefinitionId=null,int RoundSerial=1)
{
    internal static SourceTargetIdentity Root(BattleState s,int seat)=>new(seat,0,0,s.Fighter(seat).Id,RoundSerial:s.SourceTargetRoundSerial??1);
    internal static SourceTargetIdentity Object(SourceObjectInstance i,int roundSerial=1)=>new(i.OwnerSeat,i.InstanceId,i.CreatedFrame,
        i.RootFighterId,i.ParentInstanceId,i.SourceId,i.DefinitionId,roundSerial);
}

/// <summary>One retained directed relation, independent of attacks and historical acquisitions.</summary>
public sealed record SourceTargetRelation(SourceTargetIdentity Attacker,SourceTargetIdentity Target,int AcquiredFrame)
{
    // Receiver-owned hit ID is deliberately separate from SourceTargetIdentity.SourceId.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? HitId {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? SelectionOrder {get;init;}
    public int AttackerSeat=>Attacker.Seat;
    public int AttackerInstanceId=>Attacker.InstanceId;
    public int TargetSeat=>Target.Seat;
    public int TargetInstanceId=>Target.InstanceId;
}

public sealed record SourceTargetEntity(FighterState? Fighter,SourceObjectInstance? Object);

/// <summary>Retained relations and safely resolved targets are separate queries. No root substitute.</summary>
public static class SourceTargetRelations
{
    public static SourceTargetIdentity Identity(BattleState state,int seat,int instanceId=0)
    {
        if(seat is not (0 or 1) || instanceId<0)throw new ArgumentException("Invalid target identity request.");
        return instanceId==0?SourceTargetIdentity.Root(state,seat):SourceTargetIdentity.Object(
            state.SourceObjects?.Instances.SingleOrDefault(i=>i.OwnerSeat==seat && i.InstanceId==instanceId)
                ??throw new ArgumentException("Target instance is absent."),state.SourceTargetRoundSerial??1);
    }
    public static SourceTargetEntity? Resolve(BattleState state,SourceTargetIdentity identity)
    {
        if(identity.RoundSerial!=(state.SourceTargetRoundSerial??1) || identity.Seat is not (0 or 1) || identity.RootFighterId!=state.Fighter(identity.Seat).Id)return null;
        if(identity.InstanceId==0)return identity==SourceTargetIdentity.Root(state,identity.Seat)?new(state.Fighter(identity.Seat),null):null;
        var actual=state.SourceObjects?.Instances.SingleOrDefault(i=>i.InstanceId==identity.InstanceId);
        return actual is not null && identity==SourceTargetIdentity.Object(actual,state.SourceTargetRoundSerial??1)?new(null,actual):null;
    }
    public static IReadOnlyList<SourceTargetRelation> RetainedBy(BattleState state,SourceTargetIdentity attacker)
    {
        Validate(state);
        return Array.AsReadOnly((state.SourceTargets??throw new NotSupportedException("Legacy checkpoint has no complete target domain."))
            .Where(r=>r.Attacker==attacker).ToArray());
    }
    public static IReadOnlyList<SourceTargetEntity> ResolvedTargets(BattleState state,SourceTargetIdentity attacker)=>
        Resolve(state,attacker) is null?Array.Empty<SourceTargetEntity>():Array.AsReadOnly(RetainedBy(state,attacker)
            .Select(r=>Resolve(state,r.Target)).Where(e=>e is not null).Cast<SourceTargetEntity>().ToArray());
    public static IReadOnlyList<SourceTargetRelation> TargetedBy(BattleState state,SourceTargetIdentity receiver)
    {
        Validate(state);
        return Array.AsReadOnly((state.SourceTargetedBy??throw new NotSupportedException("Legacy checkpoint has no complete target domain."))
            .Where(r=>r.Target==receiver).ToArray());
    }
    public static IReadOnlyList<SourceTargetRelation> Ordered(BattleState state,SourceTargetIdentity attacker)
    {
        if(state.SourceTargetSelection!=true)throw new NotSupportedException("Checkpoint has no complete Target selection domain.");
        return Array.AsReadOnly(RetainedBy(state,attacker).OrderBy(r=>r.SelectionOrder).ToArray());
    }
    public static int Count(BattleState state,SourceTargetIdentity attacker,int id=-1)=>
        Ordered(state,attacker).Count(r=>id<0 || Resolve(state,r.Target) is not null && r.HitId==id);
    public static SourceTargetEntity? Select(BattleState state,SourceTargetIdentity attacker,int id=-1,int index=0)
    {
        if(index<0)throw new ArgumentOutOfRangeException(nameof(index));
        if(Resolve(state,attacker) is null)throw new InvalidOperationException("Target owner cannot be resolved.");
        return Ordered(state,attacker).Where(r=>Resolve(state,r.Target) is not null && (id<0 || r.HitId==id))
            .Skip(index).Select(r=>Resolve(state,r.Target)).FirstOrDefault();
    }
    /// <summary>Recipients actually dispatched by a Target controller. Unlike a Target
    /// expression, its omitted index means all recipients. Missing instances are never
    /// replaced with another incarnation or with their owning root. No state write is
    /// performed here; borrowing a library is a separate, explicitly linked operation.</summary>
    public static IReadOnlyList<SourceTargetIdentity> SelectForController(BattleState state,
        SourceTargetIdentity issuer,int id=-1,int index=-1)
    {
        if(Resolve(state,issuer) is null)throw new InvalidOperationException("Target controller issuer cannot be resolved.");
        var candidates=Ordered(state,issuer)
            .Where(row=>(id<0 || row.HitId==id) && Resolve(state,row.Target) is not null)
            .Select(row=>row.Target);
        return Array.AsReadOnly((index<0?candidates:candidates.Skip(index).Take(1)).ToArray());
    }

    internal static IReadOnlyList<SourceTargetRelation> Forward(IEnumerable<SourceTargetRelation> rows)=>Array.AsReadOnly(rows
        .OrderBy(r=>r.AttackerSeat).ThenBy(r=>r.AttackerInstanceId).ThenBy(r=>r.TargetSeat).ThenBy(r=>r.TargetInstanceId)
        .ThenBy(r=>r.AcquiredFrame).ToArray());
    internal static IReadOnlyList<SourceTargetRelation> Reverse(IEnumerable<SourceTargetRelation> rows)=>Array.AsReadOnly(rows
        .OrderBy(r=>r.TargetSeat).ThenBy(r=>r.TargetInstanceId).ThenBy(r=>r.AttackerSeat).ThenBy(r=>r.AttackerInstanceId)
        .ThenBy(r=>r.AcquiredFrame).ToArray());
    internal static void Validate(BattleState state)
    {
        if(state.SourceTargetSelection is false || state.SourceTargetSelection==true && state.SourceTargets is null)
            throw new ArgumentException("Missing Target selection relation domain.");
        if(state.SourceTargetRoundSerial is <1)throw new ArgumentException("Invalid target round generation.");
        if(state.SourceTargets is null && state.SourceTargetedBy is null)return;
        if(state.SourceTargetRoundSerial is null || state.SourceTargets is not {} rows || state.SourceTargetedBy is not {} back ||
            rows.Count>(SourceObjectsState.MaxSupportedInstances+2)*(SourceObjectsState.MaxSupportedInstances+2) ||
            rows.Any(r=>r is null || r.Attacker is null || r.Target is null || r.AttackerSeat==r.TargetSeat ||
                r.AcquiredFrame<0 || r.AcquiredFrame>=state.Frame || !Valid(r.Attacker,r.AcquiredFrame) || !Valid(r.Target,r.AcquiredFrame)) ||
            rows.Select(r=>(r.Attacker,r.Target)).Distinct().Count()!=rows.Count ||
            !rows.SequenceEqual(Forward(rows)) || !back.SequenceEqual(Reverse(rows)))
            throw new ArgumentException("Invalid or inconsistent bidirectional target relations.");
        if(state.SourceTargetSelection==true) {
            if(rows.Any(r=>r.HitId is null || r.SelectionOrder is null or <0) ||
                rows.GroupBy(r=>r.Attacker).Any(g=>!g.Select(r=>r.SelectionOrder!.Value).Order().SequenceEqual(Enumerable.Range(0,g.Count()))) ||
                rows.GroupBy(r=>r.Target).Any(g=>g.Select(r=>r.HitId).Distinct().Count()!=1))
                throw new ArgumentException("Invalid Target selection order or receiver hit ID.");
        } else if(rows.Any(r=>r.HitId is not null || r.SelectionOrder is not null))throw new ArgumentException("Selection metadata requires its complete domain.");
        bool Valid(SourceTargetIdentity i,int acquired) {
            if(i.RoundSerial!=state.SourceTargetRoundSerial || i.Seat is not (0 or 1) || i.RootFighterId!=state.Fighter(i.Seat).Id || i.CreatedFrame<0 || i.CreatedFrame>acquired)return false;
            if(i.InstanceId==0)return i==SourceTargetIdentity.Root(state,i.Seat);
            return i.InstanceId>0 && i.InstanceId<state.SourceObjects?.NextInstanceId && i.SourceId>=0 &&
                NewKOF.BattleCore.Combat.SourceObjectDefinition.ValidId(i.DefinitionId!) &&
                (i.ParentInstanceId is null || i.ParentInstanceId>=1 && i.ParentInstanceId<i.InstanceId);
        }
    }
}
