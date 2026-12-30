using System.Globalization;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

// Source-scoped tail of the computed crossed pair: quiet standing AIR loop,
// held authored crouch, release to 12 and same-tick authored 0 return.
public sealed record SourceTerryPairReleaseInput(int JumperPhysical,int PeerPhysical,int JumperHuman,int PeerHuman,int? PeerIdleMode);
public sealed record SourceTerryPairReleaseCursor(SourceTerryJumpPose InitialJump,SourceTerryJumpPose InitialPeer,SourceTerryJumpPose Jump,SourceTerryJumpPose Peer,int StartTick,int Elapsed);
public sealed record SourceTerryPairReleaseStep(SourceTerryJumpPose JumpCommand,SourceTerryJumpPrepBody[] JumpBodies,SourceTerryJumpPose JumpAction,SourceTerryJumpPose JumpEnd,
    SourceTerryJumpPose PeerCommand,SourceTerryJumpPose PeerPrepared,SourceTerryJumpPrepBody[] PeerBodies,SourceTerryJumpPose PeerAction,SourceTerryJumpPose PeerEnd,float PushOverlap,SourceTerryPairReleaseCursor? Next);

public sealed class SourceTerryPairReleaseProgram
{
    readonly SourceAuthoredPostureBodyProgram _body;
    readonly SourceAuthoredPostureHost _host;
    readonly JsonElement[] _idle;
    readonly int _duration,_riseDuration;
    readonly float _front;
    SourceTerryPairReleaseProgram(SourceAuthoredPostureBodyProgram body,JsonElement[] idle,int duration,float front)
    { _body=body;_host=new(body);_idle=idle;_duration=duration;_front=front;_riseDuration=body.AnimationDurations(12).Sum();Need(_duration>0&&_riseDuration>0,"Unproved original finite AIR"); }
    static void Need(bool b,string why){if(!b)throw new ArgumentException(why);}
    static uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
    static bool Finite(SourceTerryJumpPose p)=>new[]{p.X,p.Y,p.Vx,p.Vy}.All(float.IsFinite);
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static double Bit(bool b)=>b?1:0;
    static SourceAuthoredPostureFrame Frame(SourceTerryJumpPose p)=>new(p.State,p.Time,p.Type,p.Physics,p.Animation,p.AnimTime,p.Control,0,Bits(p.Vx));
    static SourceTerryJumpPose Apply(SourceTerryJumpPose p,SourceAuthoredPostureFrame f)
        =>p with{State=f.State,Time=f.Time,Animation=f.Animation,AnimTime=f.AnimTime,Type=f.StateType,Physics=f.Physics,Control=f.Control,Vx=BitConverter.UInt32BitsToSingle(f.VelocityX)};
    public static SourceTerryPairReleaseProgram Parse(byte[] flight,byte[] push,byte[] opening,byte[] idle,byte[] posture)
    {
        _=SourceTerryForwardFlightProgram.Parse(flight,push,opening);
        _=SourceTerryLandingProgram.Parse(flight,idle);
        using var i=JsonDocument.Parse(idle);using var p=JsonDocument.Parse(push);
        var rows=i.RootElement.GetProperty("rows").EnumerateArray().Select(r=>r.Clone()).ToArray();
        int duration=i.RootElement.GetProperty("actions").GetProperty("0").GetProperty("times").EnumerateArray().Sum(t=>t.GetInt32());
        float front=p.RootElement.GetProperty("constants").GetProperty("ground.front")[0].GetSingle();
        Need(float.IsFinite(front)&&front>0,"Unproved tail ground geometry");
        return new(SourceAuthoredPostureBodyProgram.Parse(posture),rows,duration,front);
    }
    static bool Stationary(SourceTerryJumpPose p)=>Finite(p)&&Bits(p.Y)==0&&Bits(p.Vy)==0&&p.Facing is -1 or 1&&p.Control&&p.Move=="I"&&p.Life>0&&p.Power>=0&&MathF.Abs(p.X)<150;
    int Initial(SourceTerryJumpPose j,SourceTerryJumpPose p)
    {
        Need(Stationary(j)&&j.State==0&&j.Previous==53&&j.Time==1&&j.Animation==0&&j.AnimTime==1-_duration&&j.Type=="S"&&j.Physics=="S"&&Bits(j.Vx)==0,
            "Unproved computed jumper landing return");
        Need(Stationary(p)&&p.State==11&&p.Previous==10&&p.Time is 66 or 73&&p.Animation==11&&p.AnimTime==0&&p.Type=="C"&&p.Physics=="C"&&Bits(p.Vx)==0x80000000u&&
            p.Facing==-j.Facing&&(p.X-j.X)*j.Facing>2*_front,"Unproved computed crossed crouch frontier");
        _host.Validate(new(Frame(p),p.Facing,false));
        return p.Time+345;
    }
    public SourceTerryPairReleaseCursor Begin(SourceTerryJumpPose jump,SourceTerryJumpPose peer)=>new(jump,peer,jump,peer,Initial(jump,peer),0);
    SourceTerryJumpPose ExpectedPeer(SourceTerryPairReleaseCursor c)
    {
        int down=485-c.StartTick;
        if(c.Elapsed<=down)return c.InitialPeer with{Time=c.InitialPeer.Time+c.Elapsed};
        int time=c.Elapsed-down;
        var f=_body.Enter(12,c.InitialPeer.Control,0,0);
        return Apply(c.InitialPeer with{Previous=11},f with{Time=time,AnimTime=f.AnimTime+time});
    }
    int IdleTime(int time)=>((time-1)%_duration)+1-_duration;
    void Validate(SourceTerryPairReleaseCursor c,SourceTerryPairReleaseInput input)
    {
        Need(c.StartTick==Initial(c.InitialJump,c.InitialPeer)&&c.Elapsed>=0&&c.Elapsed<490-c.StartTick,"Unproved release phase");
        int tick=c.StartTick+c.Elapsed+1;
        Need(input.JumperPhysical==0&&input.PeerPhysical==(tick<486?2:0)&&input.JumperHuman==-1&&input.PeerHuman==-1&&
             (tick==490?input.PeerIdleMode==0:input.PeerIdleMode==null),"Unproved tail physical/bank timing");
        var j=c.InitialJump with{Time=c.InitialJump.Time+c.Elapsed,AnimTime=IdleTime(c.InitialJump.Time+c.Elapsed)};var p=ExpectedPeer(c);
        Need(c.Jump==j&&c.Peer==p&&Bits(c.Jump.Vx)==Bits(j.Vx)&&Bits(c.Peer.Vx)==Bits(p.Vx)&&Bits(c.Jump.Y)==0&&Bits(c.Peer.Y)==0&&Bits(c.Jump.Vy)==0&&Bits(c.Peer.Vy)==0,
            "Corrupt source tail cursor");
    }
    // Only the witnessed state 0 idle domain and release destination are
    // admitted: actually execute the authenticated ordered guards, animation
    // switch and zero velocity. Afterimage is retained as a source site;
    // presentation is outside this positive-pose bridge.
    (SourceTerryJumpPrepBody Body,SourceTerryJumpPose Action,SourceTerryJumpPose End) Neutral(SourceTerryJumpPose before,SourceTerryJumpPose peer,int human,int? mode)
    {
        Need(Stationary(before)&&before.State==0&&before.Type=="S"&&before.Physics=="S"&&human==-1&&
            (before.Time>0&&before.Animation==0&&before.AnimTime==IdleTime(before.Time)&&mode==null||
             before.Time==0&&before.Previous==12&&before.Animation==12&&before.AnimTime==0&&mode==0),"Unproved neutral body boundary");
        var p=before;var sites=new List<int>();
        double Eval(JsonElement e)
        {
            string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");double E(int n)=>Eval(a[n]);
            if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
            if(k=="symbol")return v switch{"anim"=>p.Animation,"animtime"=>p.AnimTime,"time"=>p.Time,"alive"=>Bit(p.Life>0),"ishelper"=>0,"ctrl"=>Bit(p.Control),"p2dist x"=>(peer.X-p.X)*p.Facing,_=>throw new ArgumentException("Unproved neutral symbol "+v)};
            if(k=="unary"){Need(v=="!","Unproved neutral unary");return Bit(E(0)==0);}
            if(k=="interval"){Need(v=="!=[]","Unproved neutral interval");double n=E(0);return Bit(!(E(1)<=n&&n<=E(2)));}
            if(k=="call"){
                if(v=="ifelse")return E(0)!=0?E(1):E(2);
                Need(v=="var","Unproved neutral call");return E(0) switch{59=>human,10=>mode??throw new ArgumentException("Missing source mode bank"),_=>throw new ArgumentException("Unproved neutral variable")};
            }
            Need(k=="binary","Unproved neutral expression");double l=E(0);
            if(v=="&&")return Bit(l!=0&&E(1)!=0);if(v=="||")return Bit(l!=0||E(1)!=0);
            double r=E(1);return v switch{"="=>Bit(l==r),"!="=>Bit(l!=r),"<"=>Bit(l<r),_=>throw new ArgumentException("Unproved neutral operator "+v)};
        }
        foreach(var row in _idle){
            if(!row.GetProperty("all").EnumerateArray().All(e=>Eval(e)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e)!=0)))continue;
            Need(before.Time==0,"Unproved continuing neutral effect");sites.Add(N(row,"site"));var op=row.GetProperty("operands");
            switch(S(row,"kind")){
                case "changeanim":int anim=checked((int)Eval(op.GetProperty("value")));Need(anim==0,"Unproved neutral return animation");p=p with{Animation=anim,AnimTime=-_duration};break;
                case "velset":float vx=(float)Eval(op.GetProperty("x")),vy=(float)Eval(op.GetProperty("y"));Need(Bits(vx)==0&&Bits(vy)==0,"Unproved neutral motion effect");p=p with{Vx=vx,Vy=vy};break;
                case "afterimage":Need(row.GetProperty("params").EnumerateArray().Any(e=>e[0].GetString()=="time"&&e[1].GetString()=="1"),"Unproved neutral afterimage");break;
                default:throw new ArgumentException("Unproved neutral source effect");
            }
        }
        Need(sites.SequenceEqual(before.Time==0?new[]{0,1,4}:Array.Empty<int>())&&p.Animation==0&&p.AnimTime>=-_duration&&p.AnimTime<=0,"Unproved neutral ordered sites/clock");
        var action=p with{Time=p.Time+1,Vx=0f,Vy=0f};
        var end=action with{AnimTime=action.AnimTime==0?1-_duration:action.AnimTime+1};
        return(new(before,sites.ToArray()),action,end);
    }
    public SourceTerryPairReleaseStep Step(SourceTerryPairReleaseCursor c,SourceTerryPairReleaseInput input)
    {
        Validate(c,input);var j=c.Jump;var p=c.Peer;bool down=input.PeerPhysical==2;
        var standing=Neutral(j,p,input.JumperHuman,null);
        var prepared=!down&&p.State==11?p with{State=12,Previous=11,Time=0}:p;
        var f=prepared.State!=p.State?_body.Enter(12,p.Control,0,Bits(p.Vx)):Frame(p);
        var pose=Apply(prepared,f);var b=_body.Evaluate(f);
        var bodies=new List<SourceTerryJumpPrepBody>{new(pose,b.FiredSites.ToArray())};
        var sourceEnd=_host.Step(new(Frame(p),p.Facing,false),down,Bits(p.X),Bits(j.X));
        Need(sourceEnd.Facing==p.Facing,"Unproved tail turn");
        SourceTerryJumpPose action,end;
        if(b.TargetState.HasValue){
            Need(b.TargetState==0&&pose.State==12&&sourceEnd.ReturnedToNeutral&&sourceEnd.Frame==null,"Unproved authored rise return");
            var neutral=Neutral(Apply(pose,b.Frame) with{State=0,Previous=12,Time=0},j,input.PeerHuman,input.PeerIdleMode);
            bodies.Add(neutral.Body);action=neutral.Action;end=neutral.End;
        }else{
            Need(!b.ChangeAnimation.HasValue&&!sourceEnd.ReturnedToNeutral&&sourceEnd.Frame!=null,"Unproved held/release body");
            var af=b.Frame with{Time=b.Frame.Time+1,VelocityX=b.Frame.Physics=="S"?0u:b.Frame.VelocityX};
            Need(sourceEnd.Frame==af with{AnimTime=Math.Min(0,af.AnimTime+1)},"Posture host disagrees with source tail body");
            action=Apply(pose,af);end=Apply(action,sourceEnd.Frame!);
        }
        float overlap=Math.Max(0,2*_front-(action.X-standing.Action.X)*j.Facing);
        Need(overlap==0,"Unproved crossed tail overlap");
        bool done=end.State==0;
        Need(done==(c.StartTick+c.Elapsed+1==490),"Unproved paired return boundary");
        var next=done?null:new SourceTerryPairReleaseCursor(c.InitialJump,c.InitialPeer,standing.End,end,c.StartTick,c.Elapsed+1);
        return new(j,[standing.Body],standing.Action,standing.End,p,prepared,bodies.ToArray(),action,end,overlap,next);
    }
}
