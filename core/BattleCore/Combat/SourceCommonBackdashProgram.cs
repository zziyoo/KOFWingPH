using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Local source binary32 cursor. Position Y is native (negative up),
/// not the host's world coordinate. No collision or command route is implied.</summary>
public readonly record struct SourceCommonBackdashFrame(int State,int Time,int Animation,int AnimationTick,
    uint VelocityX,uint VelocityY,uint PositionY,bool Control,int SystemVariable1);
public readonly record struct SourceCommonDustRequest(int State,int Time,int X,int Y,int Spacing);
public readonly record struct SourceCommonBackdashStep(SourceCommonBackdashFrame After,uint LocalDisplacementX,
    uint LocalDisplacementY,uint PositionYBeforePhysics,bool Entered106,bool Entered0,SourceCommonDustRequest? Dust);

/// <summary>Selected public 105/106 ordered controller evaluation and bounded
/// unit-scale, unbound, non-hit local physics. Public 0 follows the actual
/// same-action-tick positive-state ChangeState. Dust is only a request.</summary>
public sealed class SourceCommonBackdashProgram
{
    private const string Source="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0";
    private static readonly string[] Digests=[
        "6149e974dfe3f36dc306d4266e9702fd130e2911888839aeb5afb305e9c8702d",
        "6986e48d6bb2757c811950d9957bc554ee249ad534ea9c7da3089494f398c606"];
    private static readonly JsonSerializerOptions Wire=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    private readonly Dictionary<int,JsonElement> _code=new();
    private readonly Dictionary<int,(int Total,int Loop)> _air=new();
    private readonly SourceCommonStateProgram _standing;
    private readonly uint _x,_y,_gravity,_friction,_threshold;
    private readonly List<(uint Y,uint Vy)> _flight=new();
    private static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    static void Fields(JsonElement item,params string[] names)
    {
        var expected=names.ToHashSet(StringComparer.Ordinal);
        foreach(var field in item.EnumerateObject())
            if(!expected.Remove(field.Name))throw new ArgumentException("Unexpected or duplicated backdash field.");
        if(expected.Count!=0)throw new ArgumentException("Missing backdash field.");
    }
    public static SourceCommonBackdashProgram Parse(JsonElement doc)
    {
        try{return new(doc);}
        catch(Exception e) when(e is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or JsonException)
        {throw new ArgumentException("Malformed public backdash product.",e);}
    }
    private SourceCommonBackdashProgram(JsonElement doc)
    {
        Fields(doc,"program","standingProgram","dependencies","dependencyClosed","finalLinked");
        if(doc.GetProperty("dependencyClosed").GetBoolean()||doc.GetProperty("finalLinked").GetBoolean())
            throw new ArgumentException("Backdash source has no host proof.");
        var deps=doc.GetProperty("dependencies");
        if(deps.GetArrayLength()!=2)throw new ArgumentException("Unproved backdash dependency inventory.");
        for(int i=0;i<2;i++)
        {
            var d=deps[i];Fields(d,"source","target","kind","line","file","provider","dependencyClosed","finalLinked");
            if(d.GetProperty("source").GetInt32()!=105+i||d.GetProperty("target").GetInt32()!=(i==0?106:0)||
                d.GetProperty("line").GetInt32()!=(i==0?198:214)||d.GetProperty("kind").GetString()!="changestate"||
                d.GetProperty("file").GetString()!="data/common1.cns.zss"||d.GetProperty("provider").GetString()!="ikemen-common-zss"||
                d.GetProperty("dependencyClosed").GetBoolean()||d.GetProperty("finalLinked").GetBoolean())
                throw new ArgumentException("Unproved backdash edge.");
        }
        var p=doc.GetProperty("program");Fields(p,"format","sourceSha256","states","constants","movement","animations");
        if(p.GetProperty("format").GetInt32()!=1||p.GetProperty("sourceSha256").GetString()!=Source)
            throw new ArgumentException("Unproved public backdash source.");
        var states=p.GetProperty("states");if(states.GetArrayLength()!=2)throw new ArgumentException("Unproved backdash state inventory.");
        for(int i=0;i<2;i++)
        {
            var s=states[i];Fields(s,"state","line","stateType","physics","animation","spritePriority","control","instructions");
            string axis=i==0?"A":"S";
            if(s.GetProperty("state").GetInt32()!=105+i||s.GetProperty("line").GetInt32()!=(i==0?190:203)||
                s.GetProperty("stateType").GetString()!=axis||s.GetProperty("physics").GetString()!=axis||
                s.GetProperty("animation").GetInt32()!=(i==0?105:47)||s.GetProperty("control").GetBoolean()||
                (i==0?s.GetProperty("spritePriority").GetInt32()!=1:s.GetProperty("spritePriority").ValueKind!=JsonValueKind.Null))
                throw new ArgumentException("Unproved backdash state header.");
            var code=s.GetProperty("instructions");
            if(code.GetRawText().Length>64*1024||
                !SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(code,Wire)).AsSpan().SequenceEqual(Convert.FromHexString(Digests[i])))
                throw new ArgumentException("Unproved backdash controller tree.");
            _code.Add(105+i,code.Clone());
        }
        var constants=p.GetProperty("constants");Fields(constants,"velocity.run.back.x","velocity.run.back.y");
        _x=constants.GetProperty("velocity.run.back.x").GetUInt32();_y=constants.GetProperty("velocity.run.back.y").GetUInt32();
        if(!SourceFloat32.Finite(_x)||!SourceFloat32.Finite(_y)||SourceFloat32.Sign(_x)>=0||SourceFloat32.Sign(_y)>=0||
            SourceFloat32.Compare(_x,Bits(-32))<0||SourceFloat32.Compare(_y,Bits(-16))<0)
            throw new ArgumentException("Unproved backdash vector.");
        var stand=doc.GetProperty("standingProgram");_standing=SourceCommonStateProgram.Parse(stand);
        if(_standing.State!=0||JsonSerializer.Serialize(p.GetProperty("movement"))!=JsonSerializer.Serialize(stand.GetProperty("movement")))
            throw new ArgumentException("Backdash/standing owner movement mismatch.");
        _gravity=_standing.GravityBits;_friction=_standing.StandFrictionBits;
        _threshold=stand.GetProperty("movement").GetProperty("stand.friction.threshold").GetUInt32();
        if(SourceFloat32.Compare(_gravity,Bits(.125f))<0||SourceFloat32.Compare(_gravity,Bits(4))>0)
            throw new ArgumentException("Backdash gravity outside bounded local domain.");
        var anims=p.GetProperty("animations");if(anims.GetArrayLength()!=2)throw new ArgumentException("Missing backdash AIR.");
        for(int i=0;i<2;i++)
        {
            var a=anims[i];Fields(a,"action","durations","loopStart");
            int id=a.GetProperty("action").GetInt32();var times=a.GetProperty("durations");
            int? loop=a.GetProperty("loopStart").ValueKind==JsonValueKind.Null?null:a.GetProperty("loopStart").GetInt32();
            if(id!=(i==0?105:47)||times.GetArrayLength() is <1 or >128||
                loop.HasValue&&(loop<0||loop>=times.GetArrayLength()))throw new ArgumentException("Invalid backdash AIR.");
            int total=0,loopTick=0;
            for(int k=0;k<times.GetArrayLength();k++)
            {
                int n=times[k].GetInt32();if(n is <1 or >3600)throw new ArgumentException("Invalid backdash AIR duration.");
                if(loop==k)loopTick=total;total=checked(total+n);
            }
            if(total>3600)throw new ArgumentException("Oversized backdash AIR.");
            _air.Add(id,(total,loopTick));
        }
        int standTotal=stand.GetProperty("animations").EnumerateArray().Single(a=>a.GetProperty("action").GetInt32()==0)
            .GetProperty("durations").EnumerateArray().Sum(d=>d.GetInt32());
        _air.Add(0,(standTotal,0));
        // Reachable positive physics cursor inventory. The public 105 body
        // runs before position/gravity; the engine excludes state105 from
        // the after-posUpdate generic aerial landing test.
        uint y=0,vy=_y;
        for(int t=0;t<300;t++)
        {
            y=SourceFloat32.Add(y,vy);vy=SourceFloat32.Add(vy,_gravity);
            _flight.Add((y,vy));
            if(SourceFloat32.Sign(vy)>0&&SourceFloat32.Sign(y)>=0)break;
        }
        if(_flight.Count==300)throw new ArgumentException("Backdash flight exceeds bounded domain.");
    }
    public int FlightTicks=>_flight.Count;
    public int AnimationDuration(int id)=>_air[id].Total;
    public int AnimationLoopTick(int id)=>_air[id].Loop;
    internal int Tick(int id,int time)
    {
        var a=_air[id];return time<a.Total?time:a.Loop+(time-a.Total)%(a.Total-a.Loop);
    }
    internal bool ExactHostVelocities
    {
        get
        {
            bool Exact(uint v)=>SourceFloat32.FromFixed(SourceFloat32.Project(v))==v;
            if(!Exact(_x)||!Exact(_y)||!Exact(_gravity))return false;
            if(_flight.Any(f=>!Exact(f.Y)||!Exact(f.Vy)))return false;
            uint vx=_x;
            for(int t=0;t<12;t++)
            {
                if(!Exact(vx))return false;
                vx=StandTick(vx,t<7?t:t-7,t>=7);
            }
            return true;
        }
    }
    public SourceCommonBackdashFrame Enter(int systemVariable1=0)=>new(105,0,105,0,0,0,0,false,systemVariable1);
    uint Friction(uint vx)
    {
        uint next=SourceFloat32.Multiply(vx,_friction);
        return SourceFloat32.Compare(next&0x7fffffffu,Bits(1))<0?0:next;
    }
    uint StandTick(uint vx,int time,bool root)
    {
        if(root&&time==4||SourceFloat32.Compare(vx&0x7fffffffu,_threshold)<0)vx=0;
        return Friction(vx);
    }
    internal void Validate(SourceCommonBackdashFrame f)
    {
        if(f.Time<0||!SourceFloat32.Finite(f.VelocityX)||!SourceFloat32.Finite(f.VelocityY)||!SourceFloat32.Finite(f.PositionY)||
            !_air.ContainsKey(f.Animation)||f.AnimationTick!=Tick(f.Animation,f.Time))
            throw new ArgumentException("Invalid backdash cursor.");
        if(f.State==105)
        {
            if(f.Animation!=105||f.Time>_flight.Count)throw new ArgumentException("Unproved backdash flight clock.");
            if(f.Time==0)
            {
                if(f.VelocityX!=0||f.VelocityY!=0||f.PositionY!=0||f.Control)throw new ArgumentException("Unproved backdash entry cursor.");
            }
            else
            {
                var a=_flight[f.Time-1];
                if(f.VelocityX!=_x||f.VelocityY!=a.Vy||f.PositionY!=a.Y||f.Control!=(f.Time>=3))
                    throw new ArgumentException("Unproved backdash flight trajectory.");
            }
            return;
        }
        if(f.State is not(106 or 0)||f.Time<1||f.VelocityY!=0||f.PositionY!=0||f.Control!=(f.State==0)||
            f.Animation!=(f.State==106?47:0)||f.State==106&&f.Time>7)
            throw new ArgumentException("Unproved backdash ground cursor.");
        uint expected=_x;
        for(int t=0;t<(f.State==106?f.Time:7);t++)expected=StandTick(expected,t,false);
        if(f.State==0)for(int t=0;t<Math.Min(f.Time,5);t++)expected=StandTick(expected,t,true);
        if(f.VelocityX!=expected)throw new ArgumentException("Unproved backdash residual momentum.");
    }
    public SourceCommonBackdashStep Step(SourceCommonBackdashFrame input,uint originScale)
    {
        Validate(input);
        if(originScale!=Bits(1))throw new ArgumentException("Unproved backdash physics scale.");
        var f=input;bool entered106=false,entered0=false;SourceCommonDustRequest? dust=null;int? transfer=null;
        int Int(JsonElement e)=>e[0].GetString()=="number"?int.Parse(e[1].GetString()!,CultureInfo.InvariantCulture):
            e[1].GetString()=="time"?f.Time:throw new ArgumentException("Unproved backdash integer.");
        uint Float(JsonElement e)=>(e[0].GetString(),e[1].GetString())switch
        {
            ("number",var n)=>Bits(float.Parse(n!,CultureInfo.InvariantCulture)),
            ("symbol","vel x")=>f.VelocityX,("symbol","vel y")=>f.VelocityY,("symbol","pos y")=>f.PositionY,
            ("call","abs")=>Float(e[2])&0x7fffffffu,
            ("call","const")=>e[2][1].GetString()switch
            {
                "velocity.run.back.x"=>_x,"velocity.run.back.y"=>_y,
                "movement.stand.friction.threshold"=>_threshold,_=>throw new ArgumentException("Unproved backdash constant.")
            },
            _=>throw new ArgumentException("Unproved backdash float.")
        };
        bool Guard(JsonElement e)=>e[1].GetString()switch
        {
            "="=>Int(e[2])==Int(e[3]),"&&"=>Guard(e[2])&&Guard(e[3]),
            ">"=>SourceFloat32.Compare(Float(e[2]),Float(e[3]))>0,
            ">="=>SourceFloat32.Compare(Float(e[2]),Float(e[3]))>=0,
            "<"=>SourceFloat32.Compare(Float(e[2]),Float(e[3]))<0,
            _=>throw new ArgumentException("Unproved backdash comparison.")
        };
        void Run(JsonElement code)
        {
            foreach(var op in code.EnumerateArray())
            {
                var fields=op[2];
                switch(op[1].GetString())
                {
                    case "if":Run(Guard(fields)?op[3]:op[4]);break;
                    case "velset":
                        foreach(var v in fields.EnumerateArray())
                            f=v[0].GetString()=="x"?f with{VelocityX=Float(v[1])}:f with{VelocityY=Float(v[1])};
                        break;
                    case "posset":f=f with{PositionY=Float(fields[0][1])};break;
                    case "ctrlset":f=f with{Control=Int(fields[0][1])!=0};break;
                    case "makedust":dust=new(f.State,f.Time,Int(fields[0][1][0]),Int(fields[0][1][1]),Int(fields[1][1]));break;
                    case "changestate":
                        transfer=Int(fields[0][1]);
                        if(fields.GetArrayLength()==2)f=f with{Control=Int(fields[1][1])!=0};
                        break;
                    default:throw new ArgumentException("Unproved backdash instruction.");
                }
                if(transfer.HasValue)return;
            }
        }
        if(f.State==105)
        {
            Run(_code[105]);
            if(transfer==106)
            {
                f=f with{State=106,Time=0,Animation=47,AnimationTick=0,Control=false};
                transfer=null;entered106=true;
            }
        }
        if(f.State==106)
        {
            Run(_code[106]);
            if(transfer==0)
            {
                f=f with{State=0,Time=0};transfer=null;entered0=true;
            }
        }
        if(f.State==0)
        {
            var r=_standing.Execute(new SourceCommonFrame(f.Time,f.Animation,0,f.VelocityX,f.VelocityY,f.Control,true,f.SystemVariable1));
            if(r.RequestedState.HasValue||r.After.Animation!=0||!r.After.Control)
                throw new ArgumentException("Unproved public standing continuation.");
            f=f with{Animation=0,VelocityX=r.After.VelocityX,VelocityY=r.After.VelocityY};
        }
        if(transfer.HasValue)throw new ArgumentException("Unproved backdash destination.");
        uint dx=f.VelocityX,dy=f.VelocityY,py=f.PositionY;
        int time=checked(f.Time+1);
        f=f with{Time=time,AnimationTick=Tick(f.Animation,time),
            PositionY=SourceFloat32.Add(py,dy),
            VelocityX=f.State==105?dx:Friction(dx),VelocityY=f.State==105?SourceFloat32.Add(dy,_gravity):dy};
        Validate(f);
        return new(f,dx,dy,py,entered106,entered0,dust);
    }
}
