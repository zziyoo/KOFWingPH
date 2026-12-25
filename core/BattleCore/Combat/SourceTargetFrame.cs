using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public enum SourceTargetFault { DomainUnavailable, MissingEntity, UnsupportedProperty, UnprovedNumericValue }
public sealed class SourceTargetReadException(SourceTargetFault fault,string detail):InvalidOperationException("Target "+fault+": "+detail)
{ public SourceTargetFault Fault {get;}=fault; }

/// <summary>One isolated source action phase. Collision acquisitions are committed afterwards.</summary>
public sealed class SourceTargetFrame
{
    private BattleState _view;
    private readonly FixedPoint _ground;
    private readonly SourceObjectPlan? _plan;
    private readonly Dictionary<SourceTargetIdentity,SourceObjectTransfer> _requests=new();
    private readonly Dictionary<SourceTargetIdentity,SourceObjectTargetBinding> _bindings=new();
    private IReadOnlyList<FighterState> _roots;
    internal IReadOnlyList<SourceTargetRelation> Rows=>_view.SourceTargets!;
    internal SourceTargetFrame(BattleState before,IEnumerable<SourceTargetRelation> prepared,FixedPoint ground,SourceObjectPlan? plan=null)
    {
        _ground=ground;_roots=before.Fighters;_plan=plan;
        var rows=SourceTargetRelations.Forward(prepared);
        _view=before with {SourceTargets=rows,SourceTargetedBy=SourceTargetRelations.Reverse(rows),
            SourceTargetRoundSerial=before.SourceTargetRoundSerial??1,SourceTargetSelection=true};
        SourceTargetRelations.Validate(_view);
    }
    internal void Roots(IReadOnlyList<FighterState> roots)=>_roots=Array.AsReadOnly(roots.ToArray());
    internal SourceTargetIdentity Owner(int seat,int instance=0)=>SourceTargetRelations.Identity(_view,seat,instance);
    internal SourceTargetIdentity Owner(SourceObjectInstance instance)=>SourceTargetIdentity.Object(instance,_view.SourceTargetRoundSerial??1);
    internal int Count(SourceTargetIdentity owner,int id)=>SourceTargetRelations.Count(_view,owner,id);
    internal void Transfer(SourceTargetIdentity issuer,int id,int index,int state)
    {
        if(_plan is null || issuer.InstanceId!=0 || index<0 || id<0 || state<0)
            throw new SourceTargetReadException(SourceTargetFault.DomainUnavailable,"unlinked or broad target transfer");
        foreach(var key in SourceTargetRelations.SelectForController(_view,issuer,id,index)) {
            var obj=SourceTargetRelations.Resolve(_view,key)?.Object??throw new InvalidOperationException("Unproved root or stale target recipient.");
            _requests[key]=_plan.RequestTransfer(issuer,obj,state);
        }
    }
    internal void Bind(SourceTargetIdentity issuer,int id,int index,int duration,int x,int y)
    {
        if(_plan?.HasTargetBinding!=true || issuer.InstanceId!=0 || index<0 || id<0)
            throw new SourceTargetReadException(SourceTargetFault.DomainUnavailable,"unlinked or broad target bind");
        foreach(var key in SourceTargetRelations.SelectForController(_view,issuer,id,index)) {
            var obj=SourceTargetRelations.Resolve(_view,key)?.Object??throw new InvalidOperationException("Unproved root or stale TargetBind recipient.");
            _bindings[key]=_plan.RequestBinding(issuer,obj,duration,x,y);
        }
    }
    internal SourceObjectInstance ApplyBinding(SourceObjectInstance item)
    {
        if(_bindings.Count==0 && item.TargetBinding is null)return item;
        var identity=Owner(item);
        var binding=_bindings.GetValueOrDefault(identity)??item.TargetBinding;
        if(binding is not {Remaining:>0} || !Rows.Any(r=>r.Target==identity && r.Attacker==binding.Issuer) ||
            SourceTargetRelations.Resolve(_view,binding.Issuer)?.Fighter is null)
            return item with {TargetBinding=null};
        var owner=_roots[binding.Issuer.Seat];var b=item.Combat!.Value;
        bool right=owner.Facing==Facing.Right;
        int relative=right?binding.X:-binding.X;
        // Source controller velocity is stored in facing-relative X/source-down
        // Y, distinct from native root velocity during an authored action.
        var vx=owner.SourceVelocitySet?(right?owner.SourceVelocityX:-owner.SourceVelocityX):owner.VelocityX;
        var vy=owner.SourceVelocitySet?-owner.SourceVelocityY:owner.VelocityY;
        return item with {TargetBinding=binding,Combat=b with {X=owner.PositionX+FixedPoint.FromInt(relative),
            Y=owner.PositionY-FixedPoint.FromInt(binding.Y),VelocityX=vx,VelocityY=vy}};
    }
    internal SourceObjectInstance WithRequest(SourceObjectInstance item)=>
        _requests.TryGetValue(Owner(item),out var request)?item with {PendingTransfer=request}:item;
    internal void Drop(SourceTargetIdentity owner,int excludeId,bool keepOne)
    {
        if(excludeId>=0 && keepOne)throw new NotSupportedException("TargetDrop positive excludeid with keepone needs the native random stream.");
        var retained=Rows.Where(r=>r.Attacker!=owner || excludeId>=0 &&
            SourceTargetRelations.Resolve(_view,r.Target) is not null && r.HitId==excludeId);
        var rows=SourceTargetRelations.Forward(retained.GroupBy(r=>r.Attacker).SelectMany(g=>g.OrderBy(r=>r.SelectionOrder)
            .Select((r,i)=>r with {SelectionOrder=i})));
        _view=_view with {SourceTargets=rows,SourceTargetedBy=SourceTargetRelations.Reverse(rows)};
        SourceTargetRelations.Validate(_view);
    }
    internal (int Number,string? Text) Read(SourceTargetIdentity owner,int id,int index,string property)
    {
        var entity=SourceTargetRelations.Select(_view,owner,id,index)??throw new SourceTargetReadException(SourceTargetFault.MissingEntity,"no safely resolvable selected entity");
        if(entity.Object is {} obj)return property switch {
            "stateno"=>(WithRequest(obj).StateNumberForController(),null),"ishelper"=>(1,null),"movetype"=>(0,obj.Execution.MoveType),"statetype"=>(0,obj.Execution.StateType),
            "life" when obj.Combat is {} body=>(body.Health,null),
            "posy" when obj.Combat is {} body=>(Exact(_ground-body.Y),null),
            _=>throw new SourceTargetReadException(SourceTargetFault.UnsupportedProperty,"object "+property) };
        var f=_roots.Single(f=>f.Id==entity.Fighter!.Value.Id);
        var source=f.IsInMove && f.SourceAction is {} a && a.MoveId==f.MoveId && a.StartedFrame==f.MoveStartedFrame?a:null;
        return property switch {
            "ishelper"=>(0,null),"life"=>(f.Health,null),"posy"=>(Exact(_ground-f.PositionY),null),
            "movetype"=>(0,f.LogicState is FighterLogicState.Hitstun or FighterLogicState.Blockstun or FighterLogicState.AirHitstun or FighterLogicState.AirBlockstun or FighterLogicState.Knockdown?"H":source?.MoveType??(f.IsInMove?"A":"I")),
            "statetype" when source is not null=>(0,source.StateType),
            "statetype" when f.IsAirborne=>(0,"A"),
            "statetype" when f.LogicState==FighterLogicState.Crouching=>(0,"C"),
            "statetype" when f.LogicState==FighterLogicState.Standing=>(0,"S"),
            "statetype" when f.GroundGuardCrouching is bool crouched=>(0,crouched?"C":"S"),
            "statetype" when f.GroundReaction.Kind!=GroundHitReaction.Standard=>(0,f.GroundReaction.Crouching?"C":"S"),
            // Native root reaction states have no bound source state number.
            _=>throw new SourceTargetReadException(SourceTargetFault.UnsupportedProperty,"root "+property) };
    }
    private static int Exact(FixedPoint value)
    {
        if(value.RawValue%FixedPoint.One.RawValue!=0)throw new SourceTargetReadException(SourceTargetFault.UnprovedNumericValue,"fractional position needs source float lowering");
        return checked((int)(value.RawValue/FixedPoint.One.RawValue));
    }
}
