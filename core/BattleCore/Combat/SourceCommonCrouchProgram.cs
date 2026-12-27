using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Local cursor for a selected public crouch state, not a world position or host checkpoint.</summary>
public readonly record struct SourceCommonCrouchFrame(int State,int Time,int Animation,int AnimTime,uint VelocityX,bool Control);
public readonly record struct SourceCommonCrouchTick(SourceCommonCrouchFrame After,int? RequestedState);

/// <summary>Ordered source 10/11/12 controller tree. Crouch friction is
/// a separate local clock phase; host entries, position integration,
/// Ctrl scheduling and state transfers remain outside this evaluator.</summary>
public sealed class SourceCommonCrouchProgram
{
    private const string Source="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0";
    private static readonly string[] Digests=[
        "cc732538ce9933bcec14d32a40f493a3b492864d8a43b2a4fa575199ef0313cd",
        "239c864a543465e8b92e1c9113cd8093b7f1b91a5d11c6002af9db9cfb85613e",
        "9969d5cba4e89c4b627bd23bfa0e187c9bc49698d4ea9a93bd626c045cbbfd86"];
    private static readonly int[] Lines=[40,54,65];
    private static readonly JsonSerializerOptions Wire=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    private readonly Dictionary<int,JsonElement> _code=new();
    private readonly Dictionary<int,int> _duration=new();
    private readonly uint _friction,_threshold;
    private static uint Bits(float value)=>BitConverter.SingleToUInt32Bits(value);

    private static void Fields(JsonElement item,params string[] names)
    {
        var expected=names.ToHashSet(StringComparer.Ordinal);
        foreach(var field in item.EnumerateObject())
            if(!expected.Remove(field.Name))throw new ArgumentException("Repeated or unexpected public crouch field.");
        if(expected.Count!=0)throw new ArgumentException("Missing public crouch field.");
    }
    public static SourceCommonCrouchProgram Parse(JsonElement input)
    {
        try{return new(input);}
        catch(Exception e) when(e is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or JsonException)
        {throw new ArgumentException("Malformed public crouch program.",e);}
    }
    private SourceCommonCrouchProgram(JsonElement p)
    {
        Fields(p,"format","sourceSha256","states","movement","animations");
        if(p.GetProperty("format").GetInt32()!=1||p.GetProperty("sourceSha256").GetString()!=Source)
            throw new ArgumentException("Unproved public crouch source.");
        var states=p.GetProperty("states");
        if(states.GetArrayLength()!=3)throw new ArgumentException("Invalid public crouch state inventory.");
        for(int i=0;i<3;i++)
        {
            int state=10+i;string axis=i==2?"S":"C";var row=states[i];
            Fields(row,"state","line","stateType","physics","animation","spritePriority","control","instructions");
            if(row.GetProperty("state").GetInt32()!=state||row.GetProperty("line").GetInt32()!=Lines[i]||
                row.GetProperty("stateType").GetString()!=axis||row.GetProperty("physics").GetString()!=axis||
                row.GetProperty("animation").GetInt32()!=state||row.GetProperty("control").ValueKind!=JsonValueKind.Null||
                (state==11?row.GetProperty("spritePriority").GetInt32()!=0:row.GetProperty("spritePriority").ValueKind!=JsonValueKind.Null))
                throw new ArgumentException("Unproved crouch header or ctrl inheritance.");
            var body=row.GetProperty("instructions");
            if(body.GetRawText().Length>64*1024||
                !SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(body,Wire)).AsSpan().SequenceEqual(Convert.FromHexString(Digests[i])))
                throw new ArgumentException("Unproved public crouch controller tree.");
            _code.Add(state,body.Clone());
        }
        var movement=p.GetProperty("movement");Fields(movement,"crouch.friction","crouch.friction.threshold");
        _friction=movement.GetProperty("crouch.friction").GetUInt32();_threshold=movement.GetProperty("crouch.friction.threshold").GetUInt32();
        if(!SourceFloat32.Finite(_friction)||!SourceFloat32.Finite(_threshold)||SourceFloat32.Sign(_friction)<=0||
            SourceFloat32.Compare(_friction,Bits(1))>0||SourceFloat32.Sign(_threshold)<0||
            SourceFloat32.Compare(_threshold,Bits(16))>0)
            throw new ArgumentException("Unproved crouch constants.");
        var animations=p.GetProperty("animations");
        if(animations.GetArrayLength() is <3 or >4)throw new ArgumentException("Invalid crouch AIR inventory.");
        foreach(var row in animations.EnumerateArray())
        {
            Fields(row,"action","durations");
            int id=row.GetProperty("action").GetInt32();var times=row.GetProperty("durations");
            if(id is not(6 or 10 or 11 or 12)||times.GetArrayLength() is <1 or >128)
                throw new ArgumentException("Unproved crouch AIR.");
            int total=0;
            for(int i=0;i<times.GetArrayLength();i++)
            {
                int t=times[i].GetInt32();bool held=id==11&&i==times.GetArrayLength()-1;
                if(held?t!=-1:t is <1 or >3600)throw new ArgumentException("Unproved crouch AIR duration.");
                total=checked(total+(held?1:t));
            }
            if(total>3600||!_duration.TryAdd(id,total))throw new ArgumentException("Ambiguous or oversized crouch AIR.");
        }
        if(!new[]{10,11,12}.All(_duration.ContainsKey))throw new ArgumentException("Missing crouch AIR.");
    }

    public bool HasAnimation(int animation)=>_duration.ContainsKey(animation);
    public int Duration(int animation)=>_duration.TryGetValue(animation,out var ticks)?ticks:throw new ArgumentException("Missing crouch AIR.");
    private int InitialAnimTime(int animation)=>animation==11?1:-Duration(animation);
    public SourceCommonCrouchFrame Enter(int state,uint velocityX,bool ctrl)
    {
        if(!_code.ContainsKey(state)||!SourceFloat32.Finite(velocityX))throw new ArgumentException("Invalid crouch entry.");
        return new(state,0,state,InitialAnimTime(state),velocityX,ctrl);
    }
    private void Validate(SourceCommonCrouchFrame f)
    {
        if(!_code.ContainsKey(f.State)||!SourceFloat32.Finite(f.VelocityX)||f.Time<0||!_duration.ContainsKey(f.Animation))
            throw new ArgumentException("Invalid crouch cursor.");
        bool clock=f.State==11
            ? f.Animation==11?f.AnimTime>=1&&(long)f.AnimTime<=f.Time+1L:
                f.Animation==6&&f.AnimTime>=-Duration(6)&&f.AnimTime<=0&&f.Time>=f.AnimTime+Duration(6)
            : f.Animation==f.State&&f.Time<=Duration(f.State)&&f.AnimTime==f.Time-Duration(f.State);
        if(!clock)throw new ArgumentException("Invalid crouch animation clock.");
    }

    public SourceCommonCrouchTick Execute(SourceCommonCrouchFrame input)
    {
        Validate(input);var f=input;int? transfer=null;
        int Int(JsonElement e)=>(e[0].GetString(),e[1].GetString())switch
        {
            ("number",var n)=>int.Parse(n!,CultureInfo.InvariantCulture),
            ("symbol","time")=>f.Time,("symbol","anim")=>f.Animation,("symbol","animtime")=>f.AnimTime,
            _=>throw new ArgumentException("Unproved public crouch integer.")
        };
        uint Float(JsonElement e)=>(e[0].GetString(),e[1].GetString())switch
        {
            ("number",var n)=>Bits(float.Parse(n!,CultureInfo.InvariantCulture)),
            ("call","abs") when e[2][1].GetString()=="vel x"=>f.VelocityX&0x7fffffffu,
            ("call","const") when e[2][1].GetString()=="movement.crouch.friction.threshold"=>_threshold,
            _=>throw new ArgumentException("Unproved public crouch float.")
        };
        bool Guard(JsonElement e)=>e[1].GetString()switch
        {
            "="=>Int(e[2])==Int(e[3]),"&&"=>Guard(e[2])&&Guard(e[3]),
            "<"=>SourceFloat32.Compare(Float(e[2]),Float(e[3]))<0,
            _=>throw new ArgumentException("Unproved crouch guard.")
        };
        void Run(JsonElement list)
        {
            foreach(var op in list.EnumerateArray())
            {
                if(transfer.HasValue)return;
                switch(op[1].GetString())
                {
                    case "if":Run(Guard(op[2])?op[3]:op[4]);break;
                    case "velmul":f=f with{VelocityX=SourceFloat32.Multiply(f.VelocityX,Float(op[2][0][1]))};break;
                    case "velset":f=f with{VelocityX=Float(op[2][0][1])};break;
                    case "changeanim":
                        int next=Int(op[2][0][1]);f=f with{Animation=next,AnimTime=InitialAnimTime(next)};break;
                    case "changestate":
                        // A source ChangeState with no ctrl field does not overwrite ctrl.
                        transfer=Int(op[2][0][1]);break;
                    default:throw new ArgumentException("Unproved crouch controller.");
                }
            }
        }
        Run(_code[f.State]);
        return new(f,transfer);
    }

    /// <summary>Only the same-state local controller clock and post-position
    /// C-physics velocity decay. State 12 is bounded to zero X; nonzero S
    /// friction and its origin-scale cutoff require a separately proved host.</summary>
    public SourceCommonCrouchFrame AdvanceClock(SourceCommonCrouchTick tick)
    {
        var f=tick.After;Validate(f);
        if(tick.RequestedState.HasValue || f.AnimTime==0 && (f.State is 10 or 12 || f.Animation==6) ||
            (f.State==12&&SourceFloat32.Sign(f.VelocityX)!=0))
            throw new ArgumentException("Crouch clock requires a linked boundary or stationary stand return.");
        return f with{Time=checked(f.Time+1),AnimTime=checked(f.AnimTime+1),
            VelocityX=f.State==12?f.VelocityX:SourceFloat32.Multiply(f.VelocityX,_friction)};
    }
}
