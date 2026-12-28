using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOwnedCrouchFrame(SourceOwnedMotionFrame Motion,int PreviousState,string Posture,bool Control,bool DownHeld,int Tick,uint AnchorX);
public sealed record SourceOwnedCrouchPreparation(int State,int Time,int PreviousState,string Posture,IReadOnlyList<string> Commands);
public sealed record SourceRugalCrouchReceipt(SourceOwnedCrouchPreparation Prepared,SourceOwnedCrouchStep Body);
public sealed record SourceOwnedCrouchStep(SourceOwnedCrouchFrame After,IReadOnlyList<string> Commands,IReadOnlyList<string> Fired,int ImmunityTicks);

/// <summary>Digest-bound owner-authored human-only stationary crouch cycle.
/// Hardcoded down/release entry follows the pinned actionPrepare source.
/// No global scheduler, AI, turning or opposing actor is admitted here.</summary>
public sealed class SourceOwnedCrouchProgram
{
    internal const string Digest="6fb654a53c0f0b3c5c86a3a27751213e6588204cb64c8a5416c2cee78d2ba744";
    private readonly Dictionary<int,JsonElement> _states;
    private readonly Dictionary<int,int> _duration;
    private readonly SourceOwnedCommonMotionProgram _motion;
    private readonly uint _standingFriction,_crouchingFriction;
    private static uint B(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float F(uint f)=>BitConverter.UInt32BitsToSingle(f);
    private SourceOwnedCrouchProgram(JsonElement d,SourceOwnedCommonMotionProgram motion)
    {
        _motion=motion;
        _states=d.GetProperty("states").EnumerateArray().ToDictionary(x=>x.GetProperty("state").GetInt32(),x=>x.Clone());
        _duration=d.GetProperty("animations").EnumerateArray().ToDictionary(x=>x.GetProperty("action").GetInt32(),x=>x.GetProperty("durations").EnumerateArray().Sum(v=>v.GetInt32()));
        _duration.Add(0,_motion.Duration(0));
        _standingFriction=B(float.Parse(d.GetProperty("constants").GetProperty("stand.friction").GetString()!,CultureInfo.InvariantCulture));
        _crouchingFriction=B(float.Parse(d.GetProperty("constants").GetProperty("crouch.friction").GetString()!,CultureInfo.InvariantCulture));
    }
    public static SourceOwnedCrouchProgram Parse(byte[] crouch,byte[] motion)
    {
        string hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
        if(hash(crouch)!=Digest)throw new ArgumentException("Unproved owner crouch source product.");
        using var d=JsonDocument.Parse(crouch);
        if(hash(motion)!=d.RootElement.GetProperty("motionSha256").GetString())throw new ArgumentException("Foreign standing return product.");
        var m=SourceOwnedCommonMotionProgram.Parse(motion);
        if(m.Owner!="Rugal2002")throw new ArgumentException("Foreign crouch owner.");
        return new(d.RootElement,m);
    }
    public SourceOwnedCrouchFrame Start(int facing,int controlStamp,float positionX=0)
    {
        var m=_motion.Start(facing,0,controlStamp) with{PositionX=B(positionX)};
        var f=new SourceOwnedCrouchFrame(m,0,"S",true,false,0,B(positionX));
        Validate(f);return f;
    }
    public SourceOwnedCrouchFrame BeginFromStanding(SourceOwnedMotionFrame motion)
    {
        var f=new SourceOwnedCrouchFrame(motion,0,"S",true,false,motion.Time,motion.PositionX);
        Validate(f);return f;
    }
    internal void Validate(SourceOwnedCrouchFrame f,bool normalReturn=false)
    {
        var m=f.Motion;int s=m.State;
        if(m.Owner!="Rugal2002"||m.Facing is not(-1 or 1)||m.Var10!=0||m.Var30 is <0 or >=1000000||
           !SourceFloat32.Finite(f.AnchorX)||MathF.Abs(F(f.AnchorX))>1000||m.PositionX!=f.AnchorX||
           m.VelocityX!=0||f.Tick is <0 or >600||m.Time<0||m.Time>f.Tick||
           s is not(0 or 10 or 11 or 12)||m.Animation!=s||!f.Control||
           f.Posture!=(s is 10 or 11?"C":"S")||f.DownHeld!=(s is 10 or 11)||
           (s==0?f.PreviousState is not(0 or 12):s==10?f.PreviousState is not(0 or 12):s==11?f.PreviousState!=10&&!(normalReturn&&f.PreviousState is 400 or 410 or 420 or 430):f.PreviousState is not(10 or 11))||
           (s is 10 or 12&&m.Time>_duration[s])||
           m.AirTime!=(s==0&&m.Time>0?(m.Time-1)%_duration[0]+1:m.Time))
            throw new ArgumentException("Unproved stationary owner crouch cursor.");
    }
    public SourceOwnedCrouchPreparation Prepare(SourceOwnedCrouchFrame f,InputBits raw)=>PrepareInternal(f,raw,false);
    private SourceOwnedCrouchPreparation PrepareInternal(SourceOwnedCrouchFrame f,InputBits raw,bool normalReturn)
    {
        Validate(f,normalReturn);
        if(f.Tick>=600||raw is not(InputBits.None or InputBits.Down))throw new ArgumentException("Unproved crouch input or duration.");
        bool down=raw==InputBits.Down;
        int state=down&&f.Posture=="S"?10:!down&&f.Posture=="C"?12:f.Motion.State;
        bool transfer=state!=f.Motion.State;
        string[] commands=down?(f.DownHeld?["holddown"]:["down","holddown"]):[];
        return new(state,transfer?0:f.Motion.Time,transfer?f.Motion.State:f.PreviousState,f.Posture,Array.AsReadOnly(commands));
    }
    public SourceOwnedCrouchStep Step(SourceOwnedCrouchFrame f,InputBits raw)=>StepInternal(f,raw,false);
    internal SourceOwnedMotionStep ReturnFromNormal(SourceOwnedMotionFrame prior,int state)
    {
        if(prior.Owner!="Rugal2002"||prior.State!=state||prior.Animation!=state||state is not(400 or 410 or 420 or 430)||prior.VelocityX!=0)
            throw new ArgumentException("Unproved crouching normal return.");
        var header=_states[11].GetProperty("header");
        if(header.GetProperty("type").GetString()!="C"||header.GetProperty("physics").GetString()!="C"||header.GetProperty("anim").GetString()!="11")
            throw new ArgumentException("Foreign return header.");
        var entry=prior with{State=11,Time=0,Animation=11,AirTime=0};
        var body=StepInternal(new(entry,state,"C",true,true,0,entry.PositionX),InputBits.Down,true);
        return new(body.After.Motion,0,body.ImmunityTicks);
    }
    internal SourceOwnedCrouchPreparation PrepareAfterNormal(SourceOwnedCrouchFrame f,InputBits raw)
    {
        if(f.Motion.State!=11||f.PreviousState is not(400 or 410 or 420 or 430)||raw!=InputBits.Down)
            throw new ArgumentException("Unproved early crouch continuation.");
        return PrepareInternal(f,raw,true);
    }
    internal SourceOwnedCrouchStep StepAfterNormal(SourceOwnedCrouchFrame f,InputBits raw)
    {
        _=PrepareAfterNormal(f,raw);
        return StepInternal(f,raw,true);
    }
    private SourceOwnedCrouchStep StepInternal(SourceOwnedCrouchFrame f,InputBits raw,bool normalReturn)
    {
        var preparation=PrepareInternal(f,raw,normalReturn);
        var m=f.Motion;int prev=f.PreviousState;bool down=raw==InputBits.Down;
        var commands=preparation.Commands;
        List<string> fired=[];int immunity=0;
        void Enter(int target)
        {
            prev=m.State;m=m with{State=target,Time=0};
            if(target==0)return; // state 0 ChangeAnim, below, owns the return
            var header=_states[target].GetProperty("header");
            if(header.GetProperty("type").GetString()!=(target==12?"S":"C")||header.GetProperty("physics").GetString()!=(target==12?"S":"C"))throw new ArgumentException("Foreign crouch header.");
            m=m with{Animation=int.Parse(header.GetProperty("anim").GetString()!,CultureInfo.InvariantCulture),AirTime=0};
        }
        // Pinned actionPrepare: down while standing clears X before state 10;
        // a croucher releasing down enters 12 before the positive body.
        if(preparation.State!=m.State){if(preparation.State==10)m=m with{VelocityX=0};Enter(preparation.State);}
        float Eval(JsonElement e)
        {
            var kind=e.GetProperty("kind").GetString();var key=e.GetProperty("value").GetString()!;
            var a=e.GetProperty("args");float E(int i)=>Eval(a[i]);float Flag(bool b)=>b?1:0;
            if(kind=="number")return float.Parse(key,CultureInfo.InvariantCulture);
            if(kind=="symbol")return key switch{"time"=>m.Time,"anim"=>m.Animation,"animtime"=>m.AirTime-_duration[m.Animation],_=>throw new ArgumentException("Foreign crouch symbol.")};
            if(kind=="call"&&key=="var"&&E(0)==59)return 0; // human-only admission
            if(kind=="binary"){float x=E(0),y=E(1);return key switch{"="=>Flag(x==y),"&&"=>Flag(x!=0&&y!=0),_=>throw new ArgumentException("Foreign crouch operator.")};}
            throw new ArgumentException("Foreign crouch expression.");
        }
        bool All(JsonElement es)=>es.EnumerateArray().All(e=>Eval(e)!=0);
        for(int transfer=0;transfer<3;transfer++)
        {
            if(m.State==0)
            {
                var result=m.Animation==12?_motion.ReturnFromRugalCrouch(m):_motion.StepPrepared(m,0);
                m=result.After;immunity=result.ImmunityTicks;
                var idle=new SourceOwnedCrouchFrame(m,prev,"S",true,down,f.Tick+1,f.AnchorX);
                Validate(idle);return new(idle,commands,fired.AsReadOnly(),immunity);
            }
            int site=0;bool changed=false;
            foreach(var c in _states[m.State].GetProperty("controllers").EnumerateArray())
            {
                int index=site++;
                if(!All(c.GetProperty("all"))||!c.GetProperty("groups").EnumerateArray().Any(All))continue;
                string kind=c.GetProperty("kind").GetString()!;
                fired.Add($"{m.State}:{index}:{kind}");var p=c.GetProperty("params");
                switch(kind)
                {
                    case "velmul":
                        m=m with{VelocityX=SourceFloat32.Multiply(m.VelocityX,B(float.Parse(p.GetProperty("x").GetString()!,CultureInfo.InvariantCulture)))};break;
                    case "changestate":
                        int target=int.Parse(p.GetProperty("value").GetString()!,CultureInfo.InvariantCulture);
                        if(m.State==10&&target==11||m.State==12&&target==0){Enter(target);changed=true;break;}
                        throw new ArgumentException("Foreign AI or state transfer.");
                    case "changeanim":
                        // The source 11 turn animation route requires an actual turn.
                        throw new ArgumentException("Unproved crouch turning.");
                    default:throw new ArgumentException("Foreign crouch controller.");
                }
                if(changed)break;
            }
            if(changed)continue;
            uint shift=m.Facing==1?m.VelocityX:SourceFloat32.Negate(m.VelocityX);
            uint velocity=SourceFloat32.Multiply(m.VelocityX,m.State==12?_standingFriction:_crouchingFriction);
            m=m with{Time=m.Time+1,AirTime=m.AirTime+1,VelocityX=velocity,PositionX=SourceFloat32.Add(m.PositionX,shift)};
            var next=new SourceOwnedCrouchFrame(m,prev,m.State==12?"S":"C",true,down,f.Tick+1,f.AnchorX);
            Validate(next,normalReturn);return new(next,commands,fired.AsReadOnly(),0);
        }
        throw new ArgumentException("Unproved nested crouch transfer.");
    }
}
