using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public readonly record struct SourcePushRect(int Left, int Top, int Right, int Bottom);
public sealed record SourcePushActor(uint X, uint Y, int Facing, SourcePushRect Size, IReadOnlyList<SourcePushRect> Hurt, bool Enabled = true);
public readonly record struct SourcePushResult(uint FirstX, uint SecondX, uint Overlap);

public static class SourcePushGeometry
{
    private readonly record struct WorldRect(float Left, float Top, float Right, float Bottom);
    private static float F(uint b) => BitConverter.UInt32BitsToSingle(b);
    private static uint B(float f) => BitConverter.SingleToUInt32Bits(f);
    private static bool Valid(SourcePushRect r) => r.Left <= r.Right && r.Top <= r.Bottom &&
        r.Left >= -4096 && r.Right <= 4096 && r.Top >= -4096 && r.Bottom <= 4096;

    private static WorldRect World(SourcePushActor a, SourcePushRect r)
    {
        float x=F(a.X), y=F(a.Y);
        return a.Facing==1 ? new(x+r.Left,y+r.Top,x+r.Right,y+r.Bottom) :
            new(x-r.Right,y+r.Top,x-r.Left,y+r.Bottom);
    }

    private static float Axis(float a, float b, float c, float d)
    {
        float overlap=MathF.Min(b,d)-MathF.Max(a,c);
        if(overlap==0&&(a==b||c==d))
            overlap=((b-a)*0.5f+(d-c)*0.5f)-MathF.Abs((a+b)*0.5f-(c+d)*0.5f);
        return overlap;
    }

    private static bool Touches(WorldRect a,WorldRect b) =>
        Axis(a.Left,a.Right,b.Left,b.Right)>=0 && Axis(a.Top,a.Bottom,b.Top,b.Bottom)>=0;

    public static SourcePushResult Resolve(SourcePushActor first, SourcePushActor second,uint minX,uint maxX)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        float lo=F(minX),hi=F(maxX);
        bool ValidActor(SourcePushActor a) => SourceFloat32.Finite(a.X)&&SourceFloat32.Finite(a.Y)&&
            a.Facing is -1 or 1 && F(a.X)>=lo && F(a.X)<=hi && Valid(a.Size)&&a.Hurt is {Count:<=64} && a.Hurt.All(Valid);
        if(!float.IsFinite(lo)||!float.IsFinite(hi)||lo>=hi||!ValidActor(first)||!ValidActor(second))
            throw new ArgumentException("Invalid source push geometry.");
        var none=new SourcePushResult(first.X,second.X,0);
        if(!first.Enabled||!second.Enabled)return none;
        var a=World(first,first.Size);var b=World(second,second.Size);
        float overlap=Axis(a.Left,a.Right,b.Left,b.Right);
        if(overlap<=0||Axis(a.Top,a.Bottom,b.Top,b.Bottom)<0||
            !first.Hurt.Any(u=>second.Hurt.Any(v=>Touches(World(first,u),World(second,v)))))return none;
        float x=F(first.X),z=F(second.X);
        if(x==z)throw new ArgumentException("Unproved tied source push direction.");
        float direction=x>z?1:-1,move=overlap*0.5f;
        float x1=Math.Clamp(x+direction*move,lo,hi),z1=Math.Clamp(z-direction*move,lo,hi);
        float actualX=MathF.Abs(x1-x),actualZ=MathF.Abs(z1-z);
        bool firstCorner=actualX+0.0001f<move,secondCorner=actualZ+0.0001f<move;
        if(firstCorner&&!secondCorner&&actualZ>0)z1=Math.Clamp(z1-direction*MathF.Max(0,overlap-actualZ),lo,hi);
        else if(secondCorner&&!firstCorner&&actualX>0)x1=Math.Clamp(x1+direction*MathF.Max(0,overlap-actualX),lo,hi);
        return new(B(x1),B(z1),B(overlap));
    }
}
