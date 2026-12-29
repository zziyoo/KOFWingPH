using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// One original normal and its optional contact. The guard payment remains
// immutable. A miss has no pending hit, even after the attack has retired.
public sealed record SourcePursuit(int Walk,int Stop=-1,int Press=-1,SourceWalkRelease? Edge=null,
    SourceAirImpact? Hit=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourcePursuitChoice? Choice {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceRecoveryDrive? Drive {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceReplyRun? Run {get;init;}
    internal SourceAirPose? LivePose=>Drive is not {Walk:>=0} && Hit?.Pose is {State:>0} p?p:null;
}
public sealed record SourceAirImpact(SourceActualContactBoundary Boundary,int Damage,int Gain,int Give,
    SourceGuardDash Interrupted,SourceAirPose Pose,int Voice)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceAirReply? Reply {get;init;}
    public bool Paid=>Pose.State!=5020 || Pose.Time!=0;
    internal int Power(int seat)=>Paid?(seat==Boundary.Attacker?Gain:Give):0;
}
public sealed record SourceAirPose(int State,int Previous,int Time,int Animation,int AirTime,
    uint X,uint Y,uint Vx,uint Vy,int Shake,int Hit,bool Control=false)
{
    internal bool Hurt=>State is 5020 or 5030;
}

public sealed partial class SourceActualNeutralProgram
{
    private static bool Controlled(int state)=>state is 0 or 10 or 11 or 12 or 20 or 120 or 130 or 131 or 140;
    internal bool HasPursuit=>_launch?.AirNormal!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseRetreatContactSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air)
    {
        var (d,a)=ParseNeutralRetreatSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat);
        if(Convert.ToHexString(SHA256.HashData(air))!="4B1009512F65F72E6A539E28166D329EEA82C35D7D78507DA67375D012744D65")
            throw new ArgumentException("Unknown airborne contact source.");
        using var doc=JsonDocument.Parse(air);
        var p=doc.RootElement;
        if(p.GetProperty("receiver").GetProperty("archiveSha256").GetString()!=d._archiveSha256 ||
           p.GetProperty("actor").GetProperty("archiveSha256").GetString()!=a._archiveSha256 ||
           p.GetProperty("site").GetInt32()!=a._hitSite || p.GetProperty("pause")[0].GetInt32()!=a._pause)
            throw new ArgumentException("Air contact owner mismatch.");
        a._launch!.AirNormal=new(p);
        return (d,a);
    }

    // Typed subset of the pinned public 5020, 5030, 5040 and the receiver's
    // own landing. HitShakeOver, HitOver and landing read the pre-action clock.
    private sealed class AirNormalLibrary
    {
        private readonly Dictionary<int,ContactAir> _air=[];
        private readonly uint _vx,_vy,_gravity;
        private readonly int _shake,_stun,_feedback;
        private readonly JsonElement _land;
        private readonly string _hitFlag,_guardFlag;
        internal int LandingDuration=>_air[47].Durations.Sum();
        internal AirNormalLibrary(JsonElement p)
        {
            _hitFlag=p.GetProperty("hitflag").GetString()!;
            _guardFlag=p.GetProperty("guardflag").GetString()!;
            _vx=Bits(p.GetProperty("velocity")[0].GetSingle());
            _vy=Bits(p.GetProperty("velocity")[1].GetSingle());
            _gravity=Bits(p.GetProperty("gravity").GetSingle());
            _shake=p.GetProperty("pause")[1].GetInt32();
            _stun=p.GetProperty("hitTime").GetInt32()+1;
            _feedback=p.GetProperty("feedback").GetInt32();
            _land=p.GetProperty("landing").Clone();
            foreach(var row in p.GetProperty("animations").EnumerateArray())
            {
                var hurt=row.GetProperty("hurt").Deserialize<int[][][]>()!.Select(e=>e.Select(
                    b=>new LocalBox(b[0],b[1],b[2],b[3])).ToArray()).ToArray();
                _air.Add(row.GetProperty("action").GetInt32(),
                    new(row.GetProperty("durations").Deserialize<int[]>()!,[],hurt));
            }
        }

        internal SourceAirImpact? Contact(SourceActualNeutralProgram owner,SourceActualNeutralFrame a,
            SourceActualNeutralFrame d,SourceGuardDash dash,int tick,bool back)
        {
            if(a.Attack is not {HitDefActive:true})return null;
            if(d.State is not (105 or 106) || d.State!=d.Animation || a.Owner!=owner.Owner ||
               a.Attack.HitDefSite!=owner._hitSite)
                throw new ArgumentException("Unbound air contact.");
            bool airborne=d.State==105;
            if(!_hitFlag.Contains(airborne?'A':'M'))return null;
            // MA is a permitted posture, not a grant of control. Neither
            // source retreat StateDef can enter a guard while it is active.
            bool canGuard=back && _guardFlag.Contains(airborne?'A':'M') && Controlled(d.State);
            int ei=owner.ContactElement(a);
            var boxes=owner._contactAir[a.Animation].Attack[ei];
            var hurt=_air[d.Animation];
            int h=0,age=d.AirTime-1;
            while(h<hurt.Durations.Length && hurt.Durations[h]>0 && age>=hurt.Durations[h])
                age-=hurt.Durations[h++];
            if(age<0 || h==hurt.Durations.Length)throw new ArgumentException("Invalid retreat AIR cursor.");
            for(int i=0;i<boxes.Length;i++)
            for(int j=0;j<hurt.Hurt[h].Length;j++)
            {
                var x=World(boxes[i],a);
                var y=World(hurt.Hurt[h][j],d);
                float dx=Math.Min(x.Right,y.Right)-Math.Max(x.Left,y.Left);
                float dy=Math.Min(x.Bottom,y.Bottom+F(dash.Y))-Math.Max(x.Top,y.Top+F(dash.Y));
                if(dx<0 || dy<0)continue;
                if(!airborne || canGuard || F(dash.Y)>=0)
                    throw new ArgumentException("Unlinked ground, guarded or lethal impact.");
                var boundary=new SourceActualContactBoundary(tick,Seat(a),Seat(d),a.Attack.HitDefSite,
                    ei+1,h+1,i,j,dx,dy,owner.Owner,owner._contactPayloadSha){ReceiverOwner=d.Owner};
                return new(boundary,owner._damage,owner._attackPower,owner._receivePower,dash,
                    new(5020,d.State,0,d.Animation,d.AirTime,d.PositionX,dash.Y,d.VelocityX,dash.Vy,
                        _shake,_stun),d.Variables[4]);
            }
            return null;
        }

        internal SourceAirPose Step(SourceAirPose pre,int facing,ActualRunTrace? trace,bool stopOnControl=false)
        {
            var p=pre;
            int seat=facing==1?0:1;
            void Enter(int id,int anim)
            {
                p=p with{State=id,Previous=p.State,Time=0,Animation=anim,AirTime=0,Control=false};
                if(trace!=null){trace.transfers++;trace.animWrites++;}
            }
            if(p.State==5020)
            {
                // IkSys_GetHitShaking resets the animation on every shake action.
                p=p with{Animation=5000,AirTime=0,Vx=0,Vy=0};
                if(p.Shake>0)
                {
                    trace?.requests.Add(new(seat,p.State,0,"aux"){Aux=new("forcefeedback",0,_feedback,0,0,0)});
                    int shake=p.Shake-1;
                    return p with{Shake=shake,Time=p.Time+1,AirTime=1,Hit=p.Hit-(shake==0?1:0)};
                }
                Enter(5030,p.Animation);
            }
            if(p.State==5030)
            {
                p=p.Time==0?p with{Vx=_vx,Vy=_vy}:p with{Vy=SourceFloat32.Add(p.Vy,_gravity)};
                if(p.Hit<0 || F(p.Vy)>0 && F(p.Y)>=0)Enter(5040,5040);
                else if(p.AirTime>=_air[p.Animation].Durations.Sum())
                    throw new ArgumentException("Unlinked 5035 transition.");
            }
            if(p.State==5040)
            {
                if(p.Hit<0)p=p with{Control=true};
                if(stopOnControl && p.Time==0 && p.Control)return p;
                if(p.Time>0)p=p with{Vy=SourceFloat32.Add(p.Vy,_gravity)};
                if(F(p.Vy)>0 && F(p.Y)>=0)Enter(52,47);
            }
            if(p.State==52)
            {
                foreach(var c in _land.EnumerateArray())
                {
                    int site=c.GetProperty("site").GetInt32();
                    int clock=c.GetProperty("clock").GetString()=="time"?p.Time:p.AirTime-_air[p.Animation].Durations.Sum();
                    if(clock!=c.GetProperty("age").GetInt32())continue;
                    switch(c.GetProperty("kind").GetString())
                    {
                        case "playsnd":
                            var sound=c.GetProperty("fields").GetProperty("value").GetString()![1..].Split(',');
                            trace?.requests.Add(new(seat,52,site,"sound",int.Parse(sound[0]),int.Parse(sound[1]),-1));
                            break;
                        case "velset":p=p with{Vx=0,Vy=0};break;
                        case "posset":p=p with{Y=0};break;
                        case "ctrlset":p=p with{Control=true};break;
                        case "changestate":return p with{State=0,Previous=52,Time=1,Animation=0,AirTime=1,Control=true};
                        default:throw new ArgumentException("Unknown landing effect.");
                    }
                }
                // Pinned system.zss +1 (46–55), after State 52's PosSet.
                // No pause, z or camera shift in this session. On entry the
                // change from the previous pre-physics map is the last air
                // displacement. Later actions already have zero velocity.
                // With automatic ST_A landing, +1 has already run before
                // PosSet. Its first dust check occurs one action later.
                if(p.Previous==600?p.Time==1:p.Time==0 && p.Y==0 && Math.Abs(F(pre.Vx))>=1)
                    trace?.requests.Add(new(seat,p.State,50,"aux"){Aux=new("makedust",50,0,0,3,0)});
            }
            return p with{X=SourceFloat32.Add(p.X,facing==1?p.Vx:SourceFloat32.Negate(p.Vx)),
                Y=SourceFloat32.Add(p.Y,p.Vy),Time=p.Time+1,AirTime=p.AirTime+1,Hit=Math.Max(-1,p.Hit-1)};
        }
    }
}
