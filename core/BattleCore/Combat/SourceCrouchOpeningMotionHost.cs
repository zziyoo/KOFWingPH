using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchOpeningCursor(int Tick,SourceCrouchPeerCursor Seat0,SourceCrouchPeerCursor Seat1);
public sealed record SourceCrouchOpeningInput(int Physical,int Var59,int Var55,int Var10,int Var57,int RoundState);
public sealed record SourceCrouchOpeningFacts(SourceCrouchOpeningInput Seat0,SourceCrouchOpeningInput Seat1);
public sealed record SourceCrouchOpeningStep(SourceCrouchOpeningCursor Next,SourceCrouchPeerStep Seat0,SourceCrouchPeerStep Seat1,float PushOverlap);

/// <summary>Two authored quiet leading actors. Their physical command buffers,
/// current negative-state banks and first controllable native neutral snapshot
/// are the only inputs before the attack selector. Ordered source bodies
/// advance each actor; the pinned native grounded same-weight size and Clsn2
/// intersection resolves the actual unconstrained X push after preCollision.
/// The computed cursors directly enter Q218 (no observed later anchor).
/// Neither corner binding nor live BattleSession ownership is claimed.</summary>
public sealed class SourceCrouchOpeningMotionHost
{
    private readonly SourceCrouchPeerApproach _motion;
    private readonly Dictionary<int,SourceCrouchGeometryRect[][]> _hurt;
    private readonly SourceCrouchGeometryRect _size;
    private readonly float _factor,_weight;
    private SourceCrouchOpeningMotionHost(SourceCrouchPeerApproach motion,Dictionary<int,SourceCrouchGeometryRect[][]> hurt,SourceCrouchGeometryRect size,float factor,float weight)=>(_motion,_hurt,_size,_factor,_weight)=(motion,hurt,size,factor,weight);
    private static void Need(bool yes,string why){if(!yes)throw new ArgumentException(why);}
    public static SourceCrouchOpeningMotionHost Parse(byte[] data)
    {
        var motion=SourceCrouchPeerApproach.ParseOpening(data);using var doc=JsonDocument.Parse(data);var d=doc.RootElement;
        var c=d.GetProperty("constants");var bits=d.GetProperty("physicalBits");
        Need(bits.GetProperty("up").GetInt32()==1&&bits.GetProperty("down").GetInt32()==2&&bits.GetProperty("left").GetInt32()==4&&bits.GetProperty("right").GetInt32()==8,"Foreign native physical direction bits");
        var size=new SourceCrouchGeometryRect(-c.GetProperty("ground.back").GetSingle(),-c.GetProperty("height").GetSingle(),c.GetProperty("ground.front").GetSingle(),0);
        float factor=c.GetProperty("pushfactor").GetSingle(),weight=c.GetProperty("weight").GetSingle();
        Need(c.GetProperty("xscale").GetSingle()==1&&c.GetProperty("yscale").GetSingle()==1&&weight>0&&factor>0&&size.Left<0&&size.Right>0&&size.Top<0,"Foreign original push authority");
        var hurt=d.GetProperty("hurt").EnumerateObject().ToDictionary(v=>int.Parse(v.Name),v=>v.Value.EnumerateArray().Select(frame=>frame.EnumerateArray().Select(box=>{
            var a=box.EnumerateArray().Select(x=>x.GetSingle()).ToArray();
            Need(a.Length==4&&a.All(float.IsFinite)&&a[0]<a[2]&&a[1]<a[3],"Foreign source hurtbox");
            return new SourceCrouchGeometryRect(a[0],a[1],a[2],a[3]);
        }).ToArray()).ToArray());
        Need(hurt.Keys.Order().SequenceEqual(new[]{0,10,11,20,21})&&hurt.Values.All(x=>x.Length>0&&x.All(y=>y.Length>0)),"Foreign opening AIR geometry");
        return new(motion,hurt,size,factor,weight);
    }
    public SourceCrouchGeometryRect[] Hurt(SourceCrouchPeerCursor c)
    {
        Need(_hurt.TryGetValue(c.Anim,out var a)&&c.Draw>=0&&c.Draw<a!.Length,"Foreign opening displayed frame");
        return a![c.Draw].ToArray();
    }
    private static void NeedPair(SourceCrouchPeerCursor a,SourceCrouchPeerCursor b)
    {
        Need(a.Facing==1&&b.Facing==-1&&float.IsFinite(a.X)&&float.IsFinite(b.X)&&a.X<b.X&&a.Y==0&&b.Y==0&&
            !a.InGuardDist&&!b.InGuardDist,"Unproved quiet two-seat facing, positions or proximity");
    }
    public SourceCrouchOpeningCursor Begin(int tick,SourceCrouchPeerCursor a,SourceCrouchPeerCursor b)
    {
        Need(tick>=0,"Negative opening clock");NeedPair(a,b);_motion.ValidateOpeningInitial(a);_motion.ValidateOpeningInitial(b);
        return new(tick,a,b);
    }
    private static SourceCrouchPeerFacts Decode(SourceCrouchOpeningInput f,int facing)
    {
        Need(f.Physical>=0&&(f.Physical&~15)==0&&facing is -1 or 1,"Foreign opening physical sample");
        // Pinned native physical U/D/L/R bits; compute facing-relative back
        // and forward. Only held state is needed by these authored bodies.
        int Held(int mask)=>(f.Physical&mask)!=0?1:0;
        return new(Held(2),Held(facing==1?4:8),Held(facing==1?8:4),Held(1),f.Var59,f.Var55,f.Var10,f.Var57,f.RoundState);
    }
    public SourceCrouchOpeningStep Step(SourceCrouchOpeningCursor c,SourceCrouchOpeningFacts f)
    {
        Need(c.Tick>=0,"Unproved opening clock");NeedPair(c.Seat0,c.Seat1);
        var a=_motion.Step(c.Seat0,Decode(f.Seat0,c.Seat0.Facing));var b=_motion.Step(c.Seat1,Decode(f.Seat1,c.Seat1.Facing));
        var aa=a.Collision;var bb=b.Collision;NeedPair(aa,bb);
        var box0=_size.Place(aa.Facing,aa.X,aa.Y);var box1=_size.Place(bb.Facing,bb.X,bb.Y);
        static float X(SourceCrouchGeometryRect x,SourceCrouchGeometryRect y)=>MathF.Min(x.Right,y.Right)-MathF.Max(x.Left,y.Left);
        static float Y(SourceCrouchGeometryRect x,SourceCrouchGeometryRect y)=>MathF.Min(x.Bottom,y.Bottom)-MathF.Max(x.Top,y.Top);
        float overlap=X(box0,box1);
        if(overlap<=0||Y(box0,box1)<0)overlap=0;
        else{
            // Native pushDetection requires actual Clsn2 intersection in
            // addition to the authored size overlap in this MUGEN mode.
            bool hurt=Hurt(aa).Any(x=>Hurt(bb).Any(y=>{
                var l=x.Place(aa.Facing,aa.X,aa.Y);var r=y.Place(bb.Facing,bb.X,bb.Y);
                return X(l,r)>=0&&Y(l,r)>=0;
            }));
            if(!hurt)overlap=0;
        }
        // Equal priority, same original weight and pushfactor; native
        // averageFactor * peerWeight / totalWeight then overlap each side.
        float share=(_factor+_factor)/2*_weight/(_weight+_weight),dx=overlap*share;
        // This isolated route is inside the stage screen bounds and does
        // not own the camera/clamp/corner redistribution logic.
        var left=a.Next with{X=aa.X-dx};var right=b.Next with{X=bb.X+dx};
        Need(MathF.Abs(left.X)<140&&MathF.Abs(right.X)<140,"Unproved opening screen edge");
        NeedPair(left,right);
        return new(new(checked(c.Tick+1),left,right),a,b,overlap);
    }
    public SourceCrouchApproachExchangeCursor EnterExchange(SourceCrouchOpeningCursor c,int attackerSeat,int attackerId,int receiverId,SourceCrouchSelectorFacts external,SourceCrouchApproachExchangeHost host)
    {
        NeedPair(c.Seat0,c.Seat1);Need(attackerSeat is 0 or 1,"Foreign attack seat");
        var a=attackerSeat==0?c.Seat0:c.Seat1;var b=attackerSeat==0?c.Seat1:c.Seat0;
        Need(a.State==11&&a.Type=="C"&&a.Control&&a.Vx==0&&a.Vy==0,"Unproved crouch selection handoff");
        // Retain independently evidenced negative bank/commands/prefix only;
        // selection posture, facing and anchor are computed from opening.
        var f=external with{State=a.State,Type=a.Type,Control=a.Control,Hitpause=false};
        return host.Begin(c.Tick,attackerId,receiverId,f,a.Facing,b,a.X,a.Y);
    }
}
