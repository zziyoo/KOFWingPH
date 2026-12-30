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
    readonly SourceTerryNeutralBodyProgram _neutral;
    readonly int _duration,_riseDuration;
    readonly float _front;
    SourceTerryPairReleaseProgram(SourceAuthoredPostureBodyProgram body,JsonElement[] idle,int duration,float front)
    { _body=body;_host=new(body);_neutral=new(idle,duration);_duration=duration;_front=front;_riseDuration=body.AnimationDurations(12).Sum();Need(_duration>0&&_riseDuration>0,"Unproved original finite AIR"); }
    static void Need(bool b,string why){if(!b)throw new ArgumentException(why);}
    static uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
    static bool Finite(SourceTerryJumpPose p)=>new[]{p.X,p.Y,p.Vx,p.Vy}.All(float.IsFinite);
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
    (SourceTerryJumpPrepBody Body,SourceTerryJumpPose Action,SourceTerryJumpPose End) Neutral(SourceTerryJumpPose before,SourceTerryJumpPose peer,int human,int? mode)
        =>_neutral.Step(before,peer,human,mode);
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
