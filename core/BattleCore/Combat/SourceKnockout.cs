using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>The root retains State, PreviousState, Time, AIR, X and local VX.
/// This companion retains the lethal entry and the remaining physical and
/// reaction clocks. Position and velocity components use binary32 bits.</summary>
public sealed record SourceKnockoutFrame(int ActiveTicks,int Facing,uint OriginX,int OriginAirTime,
    string Posture,uint PositionY,uint VelocityY,int Shake,int Hit,int GroundSpeed,bool OverKo);

/// <summary>Selected common1 fatal path in a fixed 320-wide headless stage.
/// The host owns the active HitDef, payment, KO voice, globals and round clock.
/// No recovery, post-KO attacks, bindings or custom states enter this path.</summary>
internal sealed class SourceKnockout
{
    internal const string Digest="D7D713381625001CB6A0A473F69DBB43746CF038E7B9C0EBDA802A05BB0CF632";
    private readonly Dictionary<int,int[]> _tracks=new();
    private readonly Dictionary<int,string> _postures=new();
    private readonly int _id,_pause,_shake,_hitTime,_low,_high,_effect,_sound,_effectLine,_soundLine;
    private readonly uint _rawX,_launchX,_launchY,_accel,_ground,_bounceX,_bounceY,_bounceAccel,
        _bounceGround,_fallY,_landScale,_friction,_threshold;
    private readonly (int Line,int Time)[] _feedback;
    private static uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
    private static float Float(uint v)=>BitConverter.UInt32BitsToSingle(v);
    private static uint Add(uint x,uint y)=>SourceFloat32.Add(x,y);
    private static uint Mul(uint x,uint y)=>SourceFloat32.Multiply(x,y);

    internal SourceKnockout(byte[] wire)
    {
        ArgumentNullException.ThrowIfNull(wire);
        if(Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unknown lethal receiver program.");
        using var doc=JsonDocument.Parse(wire);
        var d=doc.RootElement;
        foreach(var track in d.GetProperty("animations").EnumerateArray())
            _tracks.Add(track.GetProperty("action").GetInt32(),track.GetProperty("durations").Deserialize<int[]>()!);
        var attack=d.GetProperty("attack");
        _id=attack.GetProperty("state").GetInt32();
        _pause=attack.GetProperty("pause").GetInt32();
        _shake=attack.GetProperty("shake").GetInt32();
        _hitTime=attack.GetProperty("hitTime").GetInt32();
        _rawX=Bits(attack.GetProperty("velocity").GetSingle());
        _accel=Bits(attack.GetProperty("yAccel").GetSingle());

        // char.go:11950-11986. A standing, unbound high hit has zero initial
        // vertical velocity. Express the launch directly in receiver space.
        var c=d.GetProperty("constants");
        uint Read(string key)=>c.GetProperty(key).GetUInt32();
        _launchX=Add(Mul(_rawX,Read("xmul")),c.GetProperty("add")[0].GetUInt32());
        _launchY=Bits(MathF.Min(Float(c.GetProperty("add")[1].GetUInt32()),Float(Read("ymin"))));
        _ground=Read("ground");
        _bounceX=c.GetProperty("bounceOffset")[0].GetUInt32();
        _bounceY=c.GetProperty("bounceOffset")[1].GetUInt32();
        _bounceAccel=Read("bounceAccel");
        _bounceGround=Read("bounceGround");
        _fallY=Read("fallY");
        _threshold=Read("threshold");

        var source=d.GetProperty("program");
        foreach(var body in source.GetProperty("bodies").EnumerateArray())
            _postures.Add(body.GetProperty("state").GetInt32(),body.GetProperty("posture").GetString()!);
        _landScale=source.GetProperty("landing").GetUInt32();
        _friction=source.GetProperty("friction").GetUInt32();
        _feedback=source.GetProperty("feedback").EnumerateArray().Select(q=>
            (q.GetProperty("line").GetInt32(),q.GetProperty("time").GetInt32())).ToArray();
        var impact=source.GetProperty("impact");
        _effect=impact.GetProperty("animation").GetInt32();
        _sound=impact.GetProperty("sound").GetInt32();
        _low=impact.GetProperty("low").GetInt32();
        _high=impact.GetProperty("high").GetInt32();
        _effectLine=impact.GetProperty("animationLine").GetInt32();
        _soundLine=impact.GetProperty("soundLine").GetInt32();
    }

    private int[] Times(int id)=>_tracks.TryGetValue(id,out var t)?t:
        throw new ArgumentException("Unknown lethal receiver AIR.");
    internal int Duration(int animation)
    {
        var t=Times(animation);
        return t[^1]==-1?-1:t.Sum();
    }
    internal int Elements(int animation)=>Times(animation).Length;
    internal int AnimTime(int animation,int tick)
    {
        int length=Duration(animation);
        if(tick<0||tick==int.MaxValue||length>0&&tick>length)
            throw new ArgumentException("Invalid lethal receiver AIR tick.");
        return tick-length;
    }
    internal int ElementTime(int animation,int tick,int element)
    {
        _=AnimTime(animation,tick);
        if(element<1||element>Elements(animation))throw new ArgumentException("Invalid lethal receiver AIR element.");
        return tick-Times(animation).Take(element-1).Sum();
    }

    internal SourceKnockoutFrame Enter(SourceActualNeutralFrame f,SourceOwnedHitDef hit)
    {
        if(hit.Id!=_id||hit.Pause!=_pause||hit.Shake!=_shake||hit.GroundHitTime!=_hitTime||
           hit.Slide!=_hitTime||Bits(hit.Velocity)!=_rawX||Bits(hit.YAccel)!=_accel)
            throw new ArgumentException("Lethal reaction requires the unmodified standing HitDef.");
        return Entry(f);
    }

    private SourceKnockoutFrame Entry(SourceActualNeutralFrame f)
    {
        if(f.Owner!=SourceActualNeutralProgram.ForeignReceiverOwner||f.State!=5000||f.PreviousState!=0||
           f.Time!=0||f.Animation!=0||f.AirTime<1||f.AirTime>Duration(0)||f.Facing is not (-1 or 1)||
           f.VelocityX!=0||f.ContactFreeze!=0||f.Attack!=null||f.Hit!=null||f.Owned!=null||f.Session!=null)
            throw new ArgumentException("Unproved lethal standing receiver.");
        SourceFloat32.Bound(f.PositionX,Bits(160));
        return new(0,f.Facing,f.PositionX,f.AirTime,"S",0,0,_shake,_hitTime+1,0,false);
    }

    internal SourceKnockoutFrame Step(ref SourceActualNeutralFrame f,SourceKnockoutFrame cursor,
        int seat,List<SourceActualRequest> requests)
    {
        if(seat is not (0 or 1))throw new ArgumentException("Invalid lethal receiver seat.");
        ArgumentNullException.ThrowIfNull(requests);
        Validate(f,cursor);
        return Advance(ref f,cursor,seat,requests);
    }

    // Reconstruct the transient from the receipt, including the terminal
    // friction tail. Once stopped, only StateTime advances (AIR 5110 loops).
    internal void Validate(SourceActualNeutralFrame f,SourceKnockoutFrame cursor)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        if(cursor.ActiveTicks is <0 or int.MaxValue||cursor.Facing!=f.Facing)
            throw new ArgumentException("Invalid lethal reaction clock.");
        var expected=f with{State=5000,PreviousState=0,Time=0,Animation=0,AirTime=cursor.OriginAirTime,
            PositionX=cursor.OriginX,VelocityX=0};
        var k=Entry(expected);
        while(k.ActiveTicks<cursor.ActiveTicks)
        {
            if(k.OverKo&&expected.VelocityX==0)
            {
                expected=expected with{Time=checked(expected.Time+(cursor.ActiveTicks-k.ActiveTicks))};
                k=k with{ActiveTicks=cursor.ActiveTicks};
                break;
            }
            k=Advance(ref expected,k,0,null);
        }
        if(k!=cursor||f!=expected)throw new ArgumentException("Unreachable lethal receiver frame.");
    }

    private SourceKnockoutFrame Advance(ref SourceActualNeutralFrame f,SourceKnockoutFrame k,
        int seat,List<SourceActualRequest>? requests)
    {
        int state=f.State,previous=f.PreviousState,time=f.Time,anim=f.Animation,tick=f.AirTime;
        int speed=k.GroundSpeed, facing=f.Facing;
        string posture=k.Posture;
        uint x=f.PositionX,y=k.PositionY,vx=f.VelocityX,vy=k.VelocityY;
        bool freeze=false;
        void Change(int next)
        {
            previous=state;state=next;time=0;posture=_postures[next];
        }
        void Play(int action){anim=action;tick=0;}
        void Aux(string kind,int line,int a,int b=0,int c=0)=>
            requests?.Add(new(seat,state,line,"aux"){Aux=new(kind,line,a,b,c,0)});
        void Feedback(int index)
        {
            var spec=_feedback[index];
            Aux("forcefeedback",spec.Line,spec.Time);
        }
        void Impact()
        {
            // Legacy GameMakeAnim at the root with zero draw offset, then
            // common-bank F7. Never redirect the latter to the peer's SND.
            int index=(speed>_low?1:0)+(speed>_high?1:0);
            Aux("gamemakeanim",_effectLine,_effect+index,speed<=_high?1:0);
            Aux("commonsound",_soundLine,_sound,index,-1);
        }
        uint World(uint dx)=>facing==1?dx:SourceFloat32.Negate(dx);
        void Dampen()
        {
            vx=Mul(vx,_friction);
            if(MathF.Abs(Float(vx))<Float(_threshold))vx=0;
        }

        // These transfers run their destination at Time=0 in the same
        // action. Only the final body receives an animation and motion tick.
        if(state==5000)
        {
            // RA_Back is forced by the lethal Fall flag. The shaking
            // function also restarts this same animation on subsequent ticks.
            vx=vy=0;posture="A";Play(5030);Feedback(0);
            if(k.Shake<=0)Change(5030);
        }
        if(state==5030)
        {
            if(time==0){vx=_launchX;vy=_launchY;}
            else vy=Add(vy,_accel);
            if(k.Hit<0||Float(vy)>0&&Float(y)>=Float(_ground))Change(5050);
            else if(AnimTime(anim,tick)==0)
                throw new ArgumentException("Unproved early transition out of airborne hit.");
        }
        if(state==5050)
        {
            if(time==0)Play(5050);
            else vy=Add(vy,_accel);
            if(Float(vy)>0&&Float(y)>=Float(_ground))Change(5100);
        }
        if(state==5100)
        {
            if(time==0)
            {
                speed=(int)MathF.Floor(Float(vy));Play(5100);
                y=vy=0;vx=Mul(vx,_landScale);Feedback(1);
            }
            else if(time==1)Impact();
            // FallEnvShake and HitFallDamage have zero time/damage here.
            // PosFreeze survives the same-tick transfer into the bounce.
            freeze=true;
            if(AnimTime(anim,tick)==0)Change(5101);
        }
        if(state==5101)
        {
            if(time==0)
            {
                Play(5160);vy=_fallY;y=_bounceY;x=Add(x,World(_bounceX));
                // HitFallVel preserves VX when fall.xvelocity is NaN.
            }
            else vy=Add(vy,_bounceAccel);
            if(Float(vy)>0&&Float(y)>=Float(_bounceGround))Change(5110);
        }
        if(state==5110)
        {
            if(time==0)
            {
                Play(5170);y=0;speed=(int)MathF.Floor(Float(vy));Impact();vy=0;
            }
            if(AnimTime(anim,tick)==0){Play(5110);Change(5150);}
            else {Dampen();if(time==0)Feedback(2);}
        }
        if(state==5150)
        {
            // No AIR 5140 variant exists. This terminal state renews the
            // SCA exclusion each tick. The enclosing host forbids re-hits.
            Dampen();
        }
        if(!freeze)
        {
            x=Bits(Math.Clamp(Float(Add(x,World(vx))),-160f,160f));
            y=Add(y,vy);
        }
        int shake=Math.Max(0,k.Shake-1);
        int hit=shake==0?Math.Max(-1,k.Hit-1):k.Hit;
        if(AnimTime(anim,tick)==0)tick=0;
        f=f with{State=state,PreviousState=previous,Time=time+1,Animation=anim,AirTime=tick+1,
            PositionX=x,VelocityX=vx};
        return k with{ActiveTicks=k.ActiveTicks+1,Posture=posture,PositionY=y,VelocityY=vy,
            Shake=shake,Hit=hit,GroundSpeed=speed,OverKo=state==5150};
    }
}
