using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Source walk controller input with host-supplied local AIR time.
/// No native global entry/exit or position scheduling is implied.</summary>
public readonly record struct SourceCommonWalkFrame(int Time,int Animation,int AnimTime,uint VelocityX,bool Control);
public readonly record struct SourceCommonStandPhysics(uint LocalDisplacementX,uint VelocityAfterX);

public sealed class SourceCommonWalkProgram
{
    private const string Source="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0";
    private const string Instructions="72357108cf7cbbde78a688419096b5f1b3b1bad611d4a2cc13a352a12a558c19";
    private static readonly JsonSerializerOptions Wire=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    private readonly JsonElement _code;
    private readonly Dictionary<int,(int Total,int? LoopTick)> _air=new();
    private readonly Dictionary<string,uint> _constants=new(StringComparer.Ordinal);
    private static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static void Fields(JsonElement item,params string[] names)
    {
        var expected=names.ToHashSet(StringComparer.Ordinal);
        foreach(var field in item.EnumerateObject())
            if(!expected.Remove(field.Name))throw new ArgumentException("Unexpected or repeated walk field.");
        if(expected.Count!=0)throw new ArgumentException("Missing walk field.");
    }
    public static SourceCommonWalkProgram Parse(JsonElement input)
    {
        try{return new(input);}
        catch(Exception e) when(e is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or JsonException)
        {throw new ArgumentException("Malformed public walk program.",e);}
    }
    private SourceCommonWalkProgram(JsonElement p)
    {
        Fields(p,"format","sourceSha256","state","line","stateType","physics","spritePriority","control","constants","animations","instructions");
        if(p.GetProperty("format").GetInt32()!=1||p.GetProperty("sourceSha256").GetString()!=Source||
            p.GetProperty("state").GetInt32()!=20||p.GetProperty("line").GetInt32()!=73||
            p.GetProperty("stateType").GetString()!="S"||p.GetProperty("physics").GetString()!="S"||
            p.GetProperty("spritePriority").GetInt32()!=0||p.GetProperty("control").ValueKind!=JsonValueKind.Null)
            throw new ArgumentException("Unproved walk source header.");
        var code=p.GetProperty("instructions");
        if(code.GetRawText().Length>64*1024||
            !SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(code,Wire)).AsSpan().SequenceEqual(Convert.FromHexString(Instructions)))
            throw new ArgumentException("Unproved walk controller tree.");
        _code=code.Clone();
        var constants=p.GetProperty("constants");
        Fields(constants,"velocity.walk.back.x","velocity.walk.fwd.x","movement.stand.friction");
        foreach(var field in constants.EnumerateObject())
        {
            uint value=field.Value.GetUInt32();
            if(!SourceFloat32.Finite(value)||SourceFloat32.Sign(value)==0||
                (field.Name=="velocity.walk.back.x"?SourceFloat32.Sign(value)>0:SourceFloat32.Sign(value)<0)||
                SourceFloat32.Compare(value&0x7fffffffu,Bits(field.Name=="movement.stand.friction"?1:32))>0)
                throw new ArgumentException("Unproved literal walk constant.");
            _constants.Add(field.Name,value);
        }
        var animations=p.GetProperty("animations");
        if(animations.GetArrayLength()!=4)throw new ArgumentException("Incomplete walk AIR inventory.");
        foreach(var entry in animations.EnumerateArray())
        {
            Fields(entry,"action","durations","loopStart");
            int id=entry.GetProperty("action").GetInt32();var times=entry.GetProperty("durations");
            int? loop=entry.GetProperty("loopStart").ValueKind==JsonValueKind.Null?null:entry.GetProperty("loopStart").GetInt32();
            if(id is not(0 or 5 or 20 or 21)||times.GetArrayLength() is <1 or >128||
                loop.HasValue&&(id is 0 or 5||loop<0||loop>=times.GetArrayLength()))
                throw new ArgumentException("Unproved walk AIR inventory or loop origin.");
            int total=0;int? loopTick=null;
            for(int i=0;i<times.GetArrayLength();i++)
            {
                int d=times[i].GetInt32();if(d is <1 or >3600)throw new ArgumentException("Unproved walk duration.");
                if(loop==i)loopTick=total;
                total=checked(total+d);
            }
            if(total>3600||!_air.TryAdd(id,(total,loopTick)))throw new ArgumentException("Ambiguous or oversized walk AIR.");
        }
    }
    public int Duration(int animation)=>_air.TryGetValue(animation,out var a)?a.Total:throw new ArgumentException("Unknown walk AIR.");
    public int? LoopStartTick(int animation)=>_air.TryGetValue(animation,out var a)?a.LoopTick:throw new ArgumentException("Unknown walk AIR.");
    internal uint StandFrictionBits=>_constants["movement.stand.friction"];
    internal uint ForwardBits=>_constants["velocity.walk.fwd.x"];
    internal uint BackBits=>_constants["velocity.walk.back.x"];
    internal bool MatchesCommittedVelocity(uint bits,int state,int ticks)
    {
        if(state is not (0 or 20) || ticks<0)return false;
        if(ticks==0)return true; // the host is constructing an entry cursor.
        if(state==0&&(ticks>4||bits==0))return false;
        int phases=state==20?1:checked(ticks+1);
        foreach(uint start in new[]{ForwardBits,BackBits})
        {
            uint v=start;
            for(int i=0;i<phases;i++)
            {
                v=SourceFloat32.Multiply(v,StandFrictionBits);
                if(SourceFloat32.Compare(v&0x7fffffffu,Bits(1))<0)v=0;
            }
            if(v==bits)return true;
        }
        return false;
    }
    internal bool ExactHostVelocities
    {
        get
        {
            foreach(uint start in new[]{BackBits,ForwardBits})
            {
                uint v=start;
                for(int i=0;i<6;i++)
                {
                    if(SourceFloat32.FromFixed(SourceFloat32.Project(v))!=v)return false;
                    v=SourceFloat32.Multiply(v,StandFrictionBits);
                    if(SourceFloat32.Compare(v&0x7fffffffu,Bits(1))<0)v=0;
                }
            }
            return true;
        }
    }
    private void Validate(SourceCommonWalkFrame f)
    {
        if(f.Time<0||!_air.ContainsKey(f.Animation)||f.AnimTime>0||f.AnimTime<-Duration(f.Animation)||!SourceFloat32.Finite(f.VelocityX))
            throw new ArgumentException("Invalid walk source cursor.");
    }

    public SourceCommonWalkFrame Execute(SourceCommonWalkFrame input,bool holdBack,bool holdForward)
    {
        Validate(input);
        return RunBody(input,holdBack,holdForward);
    }

    internal SourceCommonWalkFrame EnterFromLanding(SourceCommonWalkFrame input)
    {
        if(input is not {Time:0,Animation:47,AnimTime:0,VelocityX:0,Control:true})
            throw new ArgumentException("Unverified walk after landing.");
        return RunBody(input,false,true);
    }

    internal SourceCommonWalkFrame EnterFromRise(SourceCommonWalkFrame input,bool back)
    {
        if(!back || input is not {Time:0,Animation:12,AnimTime:<0,VelocityX:0,Control:true})
            throw new ArgumentException("Unverified walk after rise.");
        return RunBody(input,true,false);
    }

    internal SourceCommonWalkFrame EnterFromGuard(SourceCommonWalkFrame input,int duration,bool forward=false)
    {
        if(input.Time!=0||input.Animation is not (140 or 150)||
           (duration==-1?input.AnimTime is <2 or >129:input.AnimTime>0||input.AnimTime<=-duration)||!SourceFloat32.Finite(input.VelocityX))
            throw new ArgumentException("Unproved immediate walk from guard.");
        return RunBody(input,!forward,forward);
    }

    private SourceCommonWalkFrame RunBody(SourceCommonWalkFrame input,bool holdBack,bool holdForward)
    {
        var f=input;
        int Int(JsonElement e)=>(e[0].GetString(),e[1].GetString()) switch
        {
            ("number",var n)=>int.Parse(n!,CultureInfo.InvariantCulture),
            ("symbol","anim")=>f.Animation,("symbol","animtime")=>f.AnimTime,
            _=>throw new ArgumentException("Unproved walk integer.")
        };
        bool Guard(JsonElement e)
        {
            if(e[0].GetString()=="call"&&e[1].GetString()=="cond")
                return Guard(e[2])?Guard(e[3]):Guard(e[4]);
            if(e[0].GetString()!="binary")throw new ArgumentException("Unproved walk guard.");
            string? op=e[1].GetString(),name=e[2][1].GetString();
            if(op=="="&&name=="command")return e[3][1].GetString()switch
            {
                "holdback"=>holdBack,"holdfwd"=>holdForward,_=>throw new ArgumentException("Unproved walk command.")
            };
            int cmp=name=="vel x"?SourceFloat32.Compare(f.VelocityX,Bits(Int(e[3]))):Int(e[2]).CompareTo(Int(e[3]));
            return op switch {"="=>cmp==0,"!="=>cmp!=0,"<"=>cmp<0,">"=>cmp>0,
                _=>throw new ArgumentException("Unproved walk comparison.")};
        }
        void Run(JsonElement code)
        {
            foreach(var op in code.EnumerateArray())
            {
                switch(op[1].GetString())
                {
                    case "if":Run(Guard(op[2])?op[3]:op[4]);break;
                    case "velset":f=f with{VelocityX=_constants[op[2][0][1][2][1].GetString()!]};break;
                    case "changeanim":
                        int action=Int(op[2][0][1]);f=f with{Animation=action,AnimTime=-Duration(action)};break;
                    default:throw new ArgumentException("Unproved walk instruction.");
                }
            }
        }
        Run(_code);return f;
    }

    /// <summary>Local unbound, non-hit S physics at explicit unit origin scale.
    /// The host applies the displacement using its facing and stage rules;
    /// the source multiplies velocity and then cuts off values below 1.
    /// Non-unit origin scale, corner push, hit friction and binds are not admitted.</summary>
    public SourceCommonStandPhysics AdvanceStandPhysics(SourceCommonWalkFrame after,uint originScale)
    {
        Validate(after);
        if(originScale!=Bits(1))throw new ArgumentException("Unproved stand physics origin scale.");
        return StandMotion(after.VelocityX);
    }

    internal SourceCommonStandPhysics StandMotion(uint velocity)
    {
        uint next=SourceFloat32.Multiply(velocity,StandFrictionBits);
        if(SourceFloat32.Compare(next&0x7fffffffu,Bits(1))<0)next=0;
        return new(velocity,next);
    }
}
