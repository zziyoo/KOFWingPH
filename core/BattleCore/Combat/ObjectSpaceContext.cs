using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// One admitted instance tick only; never shared across seats, frames or object instances.
// All writes are made in controller order and copied back only if the instance survives.
internal sealed class ObjectSpaceContext(SourceObjectSpace pose, Facing facing, FixedPoint rootX, FixedPoint opponentX, FixedPoint floorY)
{
    internal SourceObjectSpace Pose {get;private set;}=pose;
    internal Facing Facing {get;private set;}=facing;
    internal bool Turned {get;private set;}
    internal int Sign => Facing==Facing.Right ? 1 : -1;
    // Native distX snaps abs(distance)<0.0001 to zero. Pre-1.0 additionally truncates toward zero before testing.
    internal bool OpponentBehind(bool legacy) {
        Int128 delta=((Int128)opponentX.RawValue-Pose.X.RawValue)*Sign;
        return legacy ? delta<=-FixedPoint.Scale : delta*10000<=-FixedPoint.Scale;
    }
    internal int SourceY() {
        var n=floorY-Pose.Y;
        if(n.RawValue%FixedPoint.Scale!=0)throw new InvalidOperationException("Fractional helper coordinate requires a proved numeric conversion.");
        return n.ToIntTruncated();
    }
    internal int SourceYSign() => floorY.CompareTo(Pose.Y);
    internal int SourceVelocityYSign() => FixedPoint.Zero.CompareTo(Pose.VelocityY);
    internal void Turn() {
        Facing=Facing==Facing.Left?Facing.Right:Facing.Left;
        // Velocity is world-space, so there is no world displacement/flip.
        Turned=true;
    }
    internal void Set(bool copyRootX,int? y) {
        // Get(root.pos x) and Set(pos x) use the same camera origin in the same tick for equal-scale actors.
        Pose=Pose with {X=copyRootX?rootX:Pose.X,Y=y.HasValue?floorY-FixedPoint.FromInt(y.Value):Pose.Y};
    }
    internal void WriteVelocity(FixedPoint? sourceX,FixedPoint? sourceY,bool add) {
        var x=sourceX*Sign;
        var y=-sourceY;
        Pose=Pose with {
            VelocityX=x.HasValue ? (add ? Pose.VelocityX+x.Value : x.Value) : Pose.VelocityX,
            VelocityY=y.HasValue ? (add ? Pose.VelocityY+y.Value : y.Value) : Pose.VelocityY };
    }
    // No bind, ground, contact or stage physics is inferred. This admitted neutral N program integrates once.
    internal void AdvanceMotion()=>Pose=Pose with { X=Pose.X+Pose.VelocityX,Y=Pose.Y+Pose.VelocityY };
    internal void Add(int? x,int? y) => Pose=Pose with { X=Pose.X+FixedPoint.FromInt(x??0)*Sign,Y=Pose.Y-FixedPoint.FromInt(y??0) };
}
