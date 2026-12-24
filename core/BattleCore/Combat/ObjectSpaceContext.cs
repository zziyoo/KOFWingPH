using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// One admitted instance tick only; never shared across seats, frames or object instances.
// All writes are made in controller order and copied back only if the instance survives.
internal sealed class ObjectSpaceContext(SourceObjectSpace pose, Facing facing, FixedPoint rootX, FixedPoint opponentX, FixedPoint floorY,SourceObjectFloatMotion? floatMotion=null)
{
    internal SourceRootBinding? Binding {get;set;}
    internal FixedPoint RootY {get;init;}
    internal Facing RootFacing {get;init;}
    internal void BindRoot(int time,int x,int y,int facing) {Binding=time==0?null:new(time,x,y,facing);}
    internal SourceObjectSpace Pose {get;private set;}=pose;
    internal SourceObjectFloatMotion? FloatMotion {get;private set;}=floatMotion;
    private void Commit(SourceObjectFloatMotion value) {value.Validate();FloatMotion=value;Pose=value.Project();}
    internal Facing Facing {get;private set;}=facing;
    internal bool Turned {get;private set;}
    internal int Sign => Facing==Facing.Right ? 1 : -1;
    // Native distX snaps abs(distance)<0.0001 to zero. Pre-1.0 additionally truncates toward zero before testing.
    internal bool OpponentBehind(bool legacy) {
        // In the already admitted unbound equal-scale binary32 domain, the
        // actor X is authoritative. Its Q16.16 projection is for display and
        // may lie across the source epsilon even before the actual actor does.
        if(FloatMotion is {} motion && Binding is null) {
            uint relative=SourceFloat32.Add(SourceFloat32.FromFixed(opponentX),SourceFloat32.Negate(motion.X));
            if(Sign<0)relative=SourceFloat32.Negate(relative);
            // Exact binary32 encodings of native -0.0001f and -1.0f.
            return SourceFloat32.Compare(relative,legacy?0xbf800000u:0xb8d1b717u)<=0;
        }
        Int128 delta=((Int128)opponentX.RawValue-Pose.X.RawValue)*Sign;
        return legacy ? delta<=-FixedPoint.Scale : delta*10000<=-FixedPoint.Scale;
    }
    internal int SourceY() {
        var n=floorY-Pose.Y;
        if(n.RawValue%FixedPoint.Scale!=0 || FloatMotion is {} m && SourceFloat32.Compare(m.Y,SourceFloat32.FromFixed(Pose.Y))!=0)
            throw new InvalidOperationException("Fractional helper coordinate requires a proved numeric conversion.");
        return n.ToIntTruncated();
    }
    internal int SourceYSign() => FloatMotion is {} m?SourceFloat32.Compare(SourceFloat32.FromFixed(floorY),m.Y):floorY.CompareTo(Pose.Y);
    internal int SourceVelocityYSign() => FloatMotion is {} m?-SourceFloat32.Sign(m.VelocityY):FixedPoint.Zero.CompareTo(Pose.VelocityY);
    internal void Turn() {
        Facing=Facing==Facing.Left?Facing.Right:Facing.Left;
        // Velocity is world-space, so there is no world displacement/flip.
        Turned=true;
    }
    internal void Set(bool copyRootX,int? y) {
        if(FloatMotion is {} m){Commit(m with {X=copyRootX?SourceFloat32.FromFixed(rootX):m.X,
            Y=y.HasValue?SourceFloat32.FromFixed(floorY-FixedPoint.FromInt(y.Value)):m.Y});return;}
        // Get(root.pos x) and Set(pos x) use the same camera origin in the same tick for equal-scale actors.
        Pose=Pose with {X=copyRootX?rootX:Pose.X,Y=y.HasValue?floorY-FixedPoint.FromInt(y.Value):Pose.Y};
    }
    internal void WriteVelocity(FixedPoint? sourceX,FixedPoint? sourceY,bool add) {
        if(FloatMotion.HasValue){WriteSourceVelocity(sourceX.HasValue?SourceFloat32.FromFixed(sourceX.Value):null,
            sourceY.HasValue?SourceFloat32.FromFixed(sourceY.Value):null,add?"veladd":"velset");return;}
        var x=sourceX*Sign;
        var y=-sourceY;
        Pose=Pose with {
            VelocityX=x.HasValue ? (add ? Pose.VelocityX+x.Value : x.Value) : Pose.VelocityX,
            VelocityY=y.HasValue ? (add ? Pose.VelocityY+y.Value : y.Value) : Pose.VelocityY };
    }
    // No bind, ground, contact or stage physics is inferred. This admitted neutral N program integrates once.
    internal void WriteSourceVelocity(uint? x,uint? y,string kind)
    {
        var m=FloatMotion??throw new InvalidOperationException("Missing authoritative binary32 object state.");
        uint Apply(uint old,uint value,bool horizontal){
            if(kind=="velmul")return SourceFloat32.Multiply(old,value);
            uint world=horizontal?(Sign<0?SourceFloat32.Negate(value):value):SourceFloat32.Negate(value);
            return kind=="veladd"?SourceFloat32.Add(old,world):world;
        }
        Commit(m with {VelocityX=x.HasValue?Apply(m.VelocityX,x.Value,true):m.VelocityX,
            VelocityY=y.HasValue?Apply(m.VelocityY,y.Value,false):m.VelocityY});
    }
    internal void AdvanceMotion(){
        if(Binding is {} b && b.Remaining!=0) {
            int sign=RootFacing==Facing.Right?1:-1;
            Pose=Pose with {X=rootX+FixedPoint.FromInt(b.X)*sign,Y=RootY-FixedPoint.FromInt(b.Y)};
            if(FloatMotion is {} boundMotion)Commit(boundMotion with {X=SourceFloat32.FromFixed(Pose.X),Y=SourceFloat32.FromFixed(Pose.Y)});
            if(b.Facing!=0)Facing=b.Facing==1?RootFacing:RootFacing==Facing.Right?Facing.Left:Facing.Right;
            Binding=b.Remaining==1?null:b with {Remaining=b.Remaining>1?b.Remaining-1:b.Remaining};
            return;
        }
        if(FloatMotion is {} m)Commit(m with {X=SourceFloat32.Add(m.X,m.VelocityX),Y=SourceFloat32.Add(m.Y,m.VelocityY)});
        else Pose=Pose with { X=Pose.X+Pose.VelocityX,Y=Pose.Y+Pose.VelocityY };
    }
    internal void Add(int? x,int? y) {
        if(FloatMotion is {} m)Commit(m with {X=SourceFloat32.Add(m.X,SourceFloat32.FromFixed(FixedPoint.FromInt(x??0)*Sign)),
            Y=SourceFloat32.Add(m.Y,SourceFloat32.FromFixed(-FixedPoint.FromInt(y??0)))});
        else Pose=Pose with { X=Pose.X+FixedPoint.FromInt(x??0)*Sign,Y=Pose.Y-FixedPoint.FromInt(y??0) };
    }
}
