using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Local source State 40 cursor. Direction is sysVar(1), not current input.
/// PreviousState is supplied by the source host, not reconstructed from velocity.</summary>
public readonly record struct SourceCommonJumpStartFrame(int Time,int Direction,int PreviousState);
public readonly record struct SourceCommonJumpStartTick(int Time,int Direction,uint VelocityX,uint VelocityY,bool Control,int? RequestedState);

/// <summary>Digest-bound nested public ZSS jump-start program. This local
/// evaluator does not install the state, mutate facing, or schedule a battle.</summary>
public sealed class SourceCommonJumpStartProgram
{
    private const string Source="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0";
    private const string Instructions="50832e63155c262774234c78df72279ba0e2e8d2639961a09e2980a77e90784e";
    private static readonly JsonSerializerOptions Wire=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    private readonly JsonElement _instructions;
    private readonly Dictionary<string,uint> _constants=new(StringComparer.Ordinal);
    public int Duration {get;}
    internal bool ExactHostVelocities => _constants.Values.All(v=>SourceFloat32.FromFixed(SourceFloat32.Project(v))==v);

    private static void Fields(JsonElement item,params string[] names)
    {
        var expected=names.ToHashSet(StringComparer.Ordinal);
        foreach(var field in item.EnumerateObject())
            if(!expected.Remove(field.Name))throw new ArgumentException("Unexpected or duplicated jump field.");
        if(expected.Count!=0)throw new ArgumentException("Missing jump field.");
    }
    public static SourceCommonJumpStartProgram Parse(JsonElement input)
    {
        try{return new(input);}
        catch(Exception e) when(e is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or JsonException)
        {throw new ArgumentException("Malformed source jump start program.",e);}
    }
    private SourceCommonJumpStartProgram(JsonElement p)
    {
        Fields(p,"format","sourceSha256","line","state","stateType","physics","animation","control","spritePriority","faceP2","durations","constants","instructions");
        if(p.GetProperty("format").GetInt32()!=1||p.GetProperty("sourceSha256").GetString()!=Source||
            p.GetProperty("line").GetInt32()!=92||p.GetProperty("state").GetInt32()!=40||
            p.GetProperty("stateType").GetString()!="S"||p.GetProperty("physics").GetString()!="S"||
            p.GetProperty("animation").GetInt32()!=40||p.GetProperty("control").GetBoolean()||
            p.GetProperty("spritePriority").GetInt32()!=1||!p.GetProperty("faceP2").GetBoolean())
            throw new ArgumentException("Unproved common jump-start header.");
        var code=p.GetProperty("instructions");
        if(code.GetRawText().Length>64*1024||
           !SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(code,Wire)).AsSpan().SequenceEqual(Convert.FromHexString(Instructions)))
            throw new ArgumentException("Unproved nested source jump instructions.");
        _instructions=code.Clone();
        var times=p.GetProperty("durations");
        if(times.GetArrayLength() is <1 or >30)throw new ArgumentException("Invalid jump AIR inventory.");
        foreach(var time in times.EnumerateArray())
        {
            int ticks=time.GetInt32();
            if(ticks is <1 or >30)throw new ArgumentException("Invalid jump AIR duration.");
            Duration=checked(Duration+ticks);
        }
        if(Duration>30)throw new ArgumentException("Jump AIR outside bounded interval.");
        var constants=p.GetProperty("constants");
        Fields(constants,"velocity.jump.neu.x","velocity.jump.fwd.x","velocity.jump.back.x","velocity.jump.y","velocity.runjump.fwd.x");
        foreach(var field in constants.EnumerateObject())
        {
            uint value=field.Value.GetUInt32();
            if(!SourceFloat32.Finite(value)||SourceFloat32.Compare(value,SourceFloat32.FromFixed(FixedPoint.FromInt(-64)))<0||
                SourceFloat32.Compare(value,SourceFloat32.FromFixed(FixedPoint.FromInt(64)))>0||
                (field.Name=="velocity.jump.y"&&SourceFloat32.Sign(value)>=0)||
                (field.Name=="velocity.jump.back.x"&&SourceFloat32.Sign(value)>0)||
                (field.Name is "velocity.jump.fwd.x" or "velocity.runjump.fwd.x"&&SourceFloat32.Sign(value)<0))
                throw new ArgumentException("Unproved literal jump velocity.");
            _constants.Add(field.Name,value);
        }
    }

    /// <summary>One source controller pass. At the exact AIR end the
    /// returned velocity is in local binary32 coordinates, with a pending
    /// transfer. Advancing the destination is the eventual host's job.</summary>
    public SourceCommonJumpStartTick Execute(SourceCommonJumpStartFrame frame,bool holdBack,bool holdForward)
    {
        if(frame.Time<0||frame.Time>Duration||frame.PreviousState<0||
            (frame.Time>0&&frame.Direction is <-1 or >1))
            throw new ArgumentException("Invalid source jump-start cursor.");
        int direction=frame.Direction;uint? x=null;uint vx=0,vy=0;bool control=false;int? target=null;
        int Int(JsonElement e)
        {
            string kind=e[0].GetString()!,name=e[1].GetString()!;
            return (kind,name) switch
            {
                ("number",_)=>int.Parse(name,CultureInfo.InvariantCulture),
                ("unary","-")=>-Int(e[2]),
                ("symbol","time")=>frame.Time,
                ("symbol","animtime")=>frame.Time-Duration,
                ("symbol","prevstateno")=>frame.PreviousState,
                ("call","sysvar") when Int(e[2])==1=>direction,
                _=>throw new ArgumentException("Unproved integer jump operand.")
            };
        }
        uint Float(JsonElement e)=>e[0].GetString() switch
        {
            "call" when e[1].GetString()=="const"=>_constants[e[2][1].GetString()!],
            "local" when e[1].GetString()=="x"&&x.HasValue=>x.Value,
            _=>throw new ArgumentException("Unproved float jump operand.")
        };
        bool Guard(JsonElement e)
        {
            if(e[0].GetString()!="binary"||e[1].GetString()!="=")throw new ArgumentException("Unproved jump condition.");
            if(e[2][0].GetString()=="symbol"&&e[2][1].GetString()=="command")
                return e[3][1].GetString() switch {"holdback"=>holdBack,"holdfwd"=>holdForward,
                    _=>throw new ArgumentException("Unproved jump command.")};
            return Int(e[2])==Int(e[3]);
        }
        void Run(JsonElement code)
        {
            foreach(var op in code.EnumerateArray())
            {
                switch(op[1].GetString())
                {
                    case "if": Run(Guard(op[2])?op[3]:op[4]);break;
                    case "sysvar" when Int(op[2])==1:direction=Int(op[3]);break;
                    case "let" when op[2].GetString()=="x":x=Float(op[3]);break;
                    case "velset":
                        vx=Float(op[2][0][1]);vy=Float(op[2][1][1]);break;
                    case "changestate":
                        target=Int(op[2][0][1]);control=Int(op[2][1][1])==1;break;
                    default:throw new ArgumentException("Unproved jump instruction.");
                }
            }
        }
        Run(_instructions);
        if(direction is <-1 or >1||target.HasValue!=(frame.Time==Duration)||
            (target.HasValue&&(target!=50||!control)))
            throw new InvalidOperationException("Source jump transfer lost its ordered boundary.");
        return new(target.HasValue?frame.Time:frame.Time+1,direction,vx,vy,control,target);
    }
}
