using System.Globalization;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

// Owner-scoped F341->365 pair bridge. Both initial frontiers and the external
// negative-state schedule are boundaries; all later positive poses derive from
// the authenticated standing and posture bodies and the live physical levels.
public sealed record SourceTerryPairCrouchInput(int JumperPhysical,int PeerPhysical,int Human);
public sealed record SourceTerryPairCrouchCursor(SourceTerryJumpPose InitialJump,SourceTerryJumpPose InitialPeer,SourceTerryJumpPose Jump,SourceTerryJumpPose Peer,int Tick);
public sealed record SourceTerryPairCrouchStep(SourceTerryJumpPose JumpCommand,SourceTerryJumpPrepBody[] JumpBodies,
    SourceTerryJumpPose JumpAction,SourceTerryJumpPose JumpEnd,SourceTerryJumpPose PeerCommand,SourceTerryJumpPose PeerPrepared,
    SourceTerryJumpPrepBody[] PeerBodies,SourceTerryJumpPose PeerAction,SourceTerryJumpPose PeerEnd,float PushOverlap,SourceTerryPairCrouchCursor? Next);

public sealed class SourceTerryPairCrouchProgram
{
    readonly SourceAuthoredPostureBodyProgram _body;
    readonly SourceAuthoredPostureHost _host;
    readonly JsonElement[] _idleRows;
    readonly int _idleDuration,_crouchDuration,_holdDuration;
    readonly float _front;
    SourceTerryPairCrouchProgram(SourceAuthoredPostureBodyProgram body,JsonElement[] idleRows,int idleDuration,float front)
    {
        _body=body;_host=new(body);_idleRows=idleRows;_idleDuration=idleDuration;_front=front;
        _crouchDuration=body.AnimationDurations(10).Sum();_holdDuration=body.AnimationDurations(11).Sum();
        Need(_crouchDuration>0&&_holdDuration==1,"Unproved authored posture AIR");
    }
    static void Need(bool b,string why){if(!b)throw new ArgumentException(why);}
    static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    static bool Finite(SourceTerryJumpPose p)=>new[]{p.X,p.Y,p.Vx,p.Vy}.All(float.IsFinite);
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static double Bit(bool b)=>b?1:0;
    static SourceAuthoredPostureFrame Frame(SourceTerryJumpPose p)=>new(p.State,p.Time,p.Type,p.Physics,p.Animation,p.AnimTime,p.Control,0,Bits(p.Vx));
    static SourceTerryJumpPose Apply(SourceTerryJumpPose p,SourceAuthoredPostureFrame f)
        =>p with{State=f.State,Time=f.Time,Animation=f.Animation,AnimTime=f.AnimTime,Type=f.StateType,Physics=f.Physics,Control=f.Control,Vx=BitConverter.UInt32BitsToSingle(f.VelocityX)};
    public static SourceTerryPairCrouchProgram Parse(byte[] flight,byte[] push,byte[] opening,byte[] idle,byte[] posture)
    {
        // The previous two parsers authenticate the original source products,
        // geometry cross-check and finite neutral AIR, not runtime samples.
        _=SourceTerryForwardFlightProgram.Parse(flight,push,opening);
        _=SourceTerryLandingProgram.Parse(flight,idle);
        using var i=JsonDocument.Parse(idle);using var p=JsonDocument.Parse(push);
        var rows=i.RootElement.GetProperty("rows").EnumerateArray().Select(r=>r.Clone()).ToArray();
        int duration=i.RootElement.GetProperty("actions").GetProperty("0").GetProperty("times").EnumerateArray().Sum(t=>t.GetInt32());
        float front=p.RootElement.GetProperty("constants").GetProperty("ground.front")[0].GetSingle();
        Need(float.IsFinite(front)&&front>0,"Unproved ground front size");
        return new(SourceAuthoredPostureBodyProgram.Parse(posture),rows,duration,front);
    }
    void Stand(SourceTerryJumpPose p,int previous,int time)
    {
        Need(Finite(p)&&p.State==0&&p.Previous==previous&&p.Time==time&&p.Animation==0&&p.AnimTime==time-_idleDuration&&time>0&&time<_idleDuration&&
            p.Facing is -1 or 1&&p.Control&&p.Type=="S"&&p.Physics=="S"&&p.Move=="I"&&Bits(p.Y)==0&&Bits(p.Vx)==0&&Bits(p.Vy)==0&&
            p.Life>0&&p.Power>=0&&MathF.Abs(p.X)<150,"Unproved standing frontier");
    }
    void Initial(SourceTerryJumpPose j,SourceTerryJumpPose p)
    {
        Stand(j,20,14);Stand(p,192,39);
        Need(p.Facing==-j.Facing&&(p.X-j.X)*j.Facing==2*_front,"Unproved mirrored ground spacing");
    }
    public SourceTerryPairCrouchCursor Begin(SourceTerryJumpPose jump,SourceTerryJumpPose peer)
    {
        Initial(jump,peer);return new(jump,peer,jump,peer,0);
    }
    SourceTerryJumpPose ExpectedPeer(SourceTerryPairCrouchCursor c)
    {
        var p=c.InitialPeer;
        if(c.Tick==0)return p;
        var f=_body.Enter(c.Tick<=_crouchDuration?10:11,p.Control,0,Bits(p.Vx));
        int t=c.Tick<=_crouchDuration?c.Tick:c.Tick-_crouchDuration;
        int a=Math.Min(0,f.AnimTime+t);
        return Apply(p with{Previous=f.State==10?0:10},f with{Time=t,AnimTime=a});
    }
    // For this live, controllable, stationary anim0 subdomain, actually
    // evaluate every original state0 controller guard. Any reached effect or
    // unresolved operand refuses the bridge, rather than faking neutral life.
    SourceTerryJumpPrepBody QuietBody(SourceTerryJumpPose p,SourceTerryJumpPose peer,int human)
    {
        double Eval(JsonElement e)
        {
            string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");double E(int n)=>Eval(a[n]);
            if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
            if(k=="symbol")return v switch{"anim"=>p.Animation,"animtime"=>p.AnimTime,"time"=>p.Time,"alive"=>Bit(p.Life>0),"ishelper"=>0,"ctrl"=>Bit(p.Control),"p2dist x"=>(peer.X-p.X)*p.Facing,_=>throw new ArgumentException("Unproved neutral symbol "+v)};
            if(k=="unary"){Need(v=="!","Unproved neutral unary");return Bit(E(0)==0);}
            if(k=="interval"){Need(v=="!=[]","Unproved neutral interval");double n=E(0);return Bit(!(E(1)<=n&&n<=E(2)));}
            if(k=="call"){Need(v=="var"&&E(0)==59,"Unproved neutral bank operand");return human;}
            Need(k=="binary","Unproved neutral expression");double l=E(0);
            if(v=="&&")return Bit(l!=0&&E(1)!=0);if(v=="||")return Bit(l!=0||E(1)!=0);
            double r=E(1);return v switch{"="=>Bit(l==r),"!="=>Bit(l!=r),"<"=>Bit(l<r),_=>throw new ArgumentException("Unproved neutral operator "+v)};
        }
        foreach(var row in _idleRows){
            bool fired=row.GetProperty("all").EnumerateArray().All(e=>Eval(e)!=0)&&row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e)!=0));
            Need(!fired,"Unproved standing controller fired");
        }
        return new(p,[]);
    }
    public SourceTerryPairCrouchStep Step(SourceTerryPairCrouchCursor c,SourceTerryPairCrouchInput input)
    {
        Initial(c.InitialJump,c.InitialPeer);
        Need(c.Tick is >=0 and <24&&input.JumperPhysical==0&&input.PeerPhysical==2&&input.Human==-1,"Unproved pair crouch input or phase");
        var j=c.Jump;var p=c.Peer;
        Need(j==c.InitialJump with{Time=c.InitialJump.Time+c.Tick,AnimTime=c.InitialJump.AnimTime+c.Tick}&&p==ExpectedPeer(c)&&
             Bits(j.Vx)==0&&Bits(j.Vy)==0&&Bits(p.Vx)==0&&Bits(p.Vy)==0,"Corrupt paired carry");
        Stand(j,20,14+c.Tick);
        var jumpBody=QuietBody(j,p,input.Human);
        var jumpAction=j with{Time=j.Time+1};var jumpEnd=jumpAction with{AnimTime=jumpAction.AnimTime+1};

        // Command preparation precedes the source header. Q189's existing
        // scheduler validates the end, while the actual positive-body program
        // records each ordered body/site, including the nested 10->11 entry.
        var prepared=c.Tick==0?p with{State=10,Previous=0,Time=0}:p;
        var f=c.Tick==0?_body.Enter(10,p.Control,0,0):Frame(p);
        var bodyPose=Apply(prepared,f);var bodies=new List<SourceTerryJumpPrepBody>();
        var r=_body.Evaluate(f);bodies.Add(new(bodyPose,r.FiredSites.ToArray()));
        if(r.TargetState.HasValue){
            Need(f.State==10&&r.TargetState.Value==11,"Unproved posture nested transfer");
            f=_body.Enter(11,r.Frame.Control,r.Frame.SpritePriority,r.Frame.VelocityX);
            bodyPose=Apply(bodyPose with{Previous=10},f);
            r=_body.Evaluate(f);bodies.Add(new(bodyPose,r.FiredSites.ToArray()));
        }
        Need(!r.TargetState.HasValue&&!r.ChangeAnimation.HasValue,"Unproved posture destination controller");
        var actionFrame=r.Frame with{Time=r.Frame.Time+1};var peerAction=Apply(bodyPose,actionFrame);
        var host=c.Tick==0?_host.Begin(p.State,p.Control,0,Bits(p.Vx),p.Facing,true):_host.Step(new(Frame(p),p.Facing,false),true,Bits(p.X),Bits(j.X));
        Need(host.Frame!=null&&!host.ReturnedToNeutral&&host.Facing==p.Facing&&host.Frame==actionFrame with{AnimTime=Math.Min(0,actionFrame.AnimTime+1)},"Posture host disagrees with original body clock");
        var peerEnd=Apply(peerAction,host.Frame!);
        float overlap=Math.Max(0,2*_front-(peerAction.X-jumpAction.X)*j.Facing);
        Need(overlap==0&&Bits(peerEnd.Vx)==0&&Bits(jumpEnd.Vx)==0,"Unproved standing pair collision");
        var next=c.Tick==23?null:new SourceTerryPairCrouchCursor(c.InitialJump,c.InitialPeer,jumpEnd,peerEnd,c.Tick+1);
        return new(j,[jumpBody],jumpAction,jumpEnd,p,prepared,bodies.ToArray(),peerAction,peerEnd,overlap,next);
    }
}
