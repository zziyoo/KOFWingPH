using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>Exclusive headless source-route authority. Ordinary FighterState
/// fields are display/compatibility carriers only, never inputs to this route.</summary>
public sealed record SourceAdmittedRouteHostState(int AttackerSeat,SourceAdmittedRouteSnapshot Receipt)
{
    internal const string Schema="Q284/AdmittedRoute";
    private sealed record Checkpoint(string RootSchema,SourceAdmittedRouteHostState Route);
    private static readonly JsonSerializerOptions WireOptions=new(){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    private static FixedPoint X(uint raw)=>SourceFloat32.Project(raw);
    private static FixedPoint Y(uint raw)=>SourceFloat32.Project(SourceFloat32.Negate(raw));
    private static Facing Direction(int facing)=>facing==1?Facing.Right:facing==-1?Facing.Left:throw new ArgumentException("Invalid source facing.");
    private static FixedPoint WorldVX(uint vx,int facing)=>X(facing==1?vx:SourceFloat32.Negate(vx));

    internal BattleState Project()
    {
        if(AttackerSeat is not(0 or 1)||Receipt==null||Receipt.Frame<0)
            throw new ArgumentException("Invalid admitted route host shape.");
        var r=Receipt;var a=r.Front.Attacker;var d=r.Front.Receiver;var t=r.Tail;
        int aFacing=a.Input.Facing,dFacing=d.Facing,at=a.Time,dt=d.Time,state=d.State,pause=a.Pause;
        uint ax=a.X,dx=d.X,dy=d.Y,dvx=d.VX,dvy=d.VY;
        int stun=Math.Max(1,d.Shake+Math.Max(0,d.HitTime));
        if(t!=null)
        {
            var peer=t.Peer;var body=t.Pair.Receiver;var own=t.Owned;
            ax=peer.X;at=peer.Time;aFacing=peer.Facing;pause=peer.Pause;
            if(own!=null)
            {dx=own.X;dy=own.Y;dvx=dvy=0;dt=own.Time;state=own.State;dFacing=own.Facing;stun=Math.Max(1,own.Time0+own.Time1);}
            else
            {dx=body.X;dy=body.Y;dvx=body.VX;dvy=body.VY;dt=body.Time;state=body.State;dFacing=body.Facing;stun=Math.Max(1,body.ShakeFrames);}
        }
        // Native negative-down binary32 coordinates remain in the receipt.
        // Generic carrier Y is a nonnegative height; below-floor native
        // bounce poses are not used by the ordinary physics/combat pipeline.
        var h=Y(dy);if(h<FixedPoint.Zero)h=FixedPoint.Zero;
        var logic=h>FixedPoint.Zero?FighterLogicState.AirHitstun:state switch
        {
            0=>FighterLogicState.Standing,
            5120=>FighterLogicState.Wakeup,
            >=5100 and <5620=>FighterLogicState.Knockdown,
            _=>FighterLogicState.Hitstun
        };
        var fighters=new FighterState[2];
        fighters[AttackerSeat]=FighterState.Create(AttackerSeat,1000,0,Direction(aFacing)) with
        {PositionX=X(ax),LogicStateTicks=at,HitstopRemainingFrames=pause};
        fighters[1-AttackerSeat]=FighterState.Create(1-AttackerSeat,1000,0,Direction(dFacing)) with
        {
            PositionX=X(dx),PositionY=h,LogicState=logic,LogicStateTicks=dt,
            VelocityX=h>FixedPoint.Zero?WorldVX(dvx,dFacing):FixedPoint.Zero,
            VelocityY=h>FixedPoint.Zero?Y(dvy):FixedPoint.Zero,
            StunRemainingFrames=logic is FighterLogicState.Standing or FighterLogicState.AirHitstun?0:stun
        };
        return new BattleState(r.Frame,fighters,BattleState.CurrentStateVersion){SourceAdmittedRoute=this};
    }

    internal static void ValidateProjection(BattleState state)
    {
        var host=state.SourceAdmittedRoute??throw new ArgumentException("Missing admitted route host.");
        // Compare the entire usual serialized carrier, not only coordinates.
        // No other ordinary authority may share a source route checkpoint.
        var expected=host.Project();
        if(!BattleCheckpoint.Write(state with{SourceAdmittedRoute=null}).AsSpan().SequenceEqual(
            BattleCheckpoint.Write(expected with{SourceAdmittedRoute=null})))
            throw new ArgumentException("Admitted route carrier or competing domain mismatch.");
    }
    internal static byte[] WriteCheckpoint(BattleState state)
    {
        ValidateProjection(state);
        return JsonSerializer.SerializeToUtf8Bytes(new Checkpoint(Schema,state.SourceAdmittedRoute!),WireOptions);
    }
    internal static SourceAdmittedRouteHostState ReadCheckpoint(ReadOnlySpan<byte> bytes)
    {
        if(bytes.Length is <=0 or >2*1024*1024)throw new ArgumentException("Invalid admitted route checkpoint size.");
        var c=JsonSerializer.Deserialize<Checkpoint>(bytes,WireOptions)??throw new JsonException("Missing route checkpoint.");
        if(c.RootSchema!=Schema||c.Route==null||!JsonSerializer.SerializeToUtf8Bytes(c,WireOptions).AsSpan().SequenceEqual(bytes))
            throw new JsonException("Noncanonical or unrelated admitted route checkpoint.");
        return c.Route;
    }
}
