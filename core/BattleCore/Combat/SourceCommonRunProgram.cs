using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Local, living, grounded non-hit State 100 cursor. Entry is
/// explicitly supplied; no host double-tap, auto-turn or collision is implied.</summary>
public readonly record struct SourceCommonRunFrame(int Time,int AnimationTick,uint VelocityX,
    bool Control,int SystemVariable1,bool NoWalk,bool NoAutoTurn);
public readonly record struct SourceCommonRunTick(SourceCommonRunFrame After,int? RequestedState);
public readonly record struct SourceCommonRunExit(SourceCommonFrame Standing,bool NoWalk,bool NoAutoTurn);
public readonly record struct SourceCommonRunStep(SourceCommonRunFrame? Run,SourceCommonRunExit? Exit,
    uint LocalDisplacementX);

/// <summary>Ordered selected public 100 and same-tick selected public 0
/// transfer, followed by unit-scale unbound S physics. Never registers a
/// command route or a playable character.</summary>
public sealed class SourceCommonRunProgram
{
    private const string Source="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0";
    private const string Instructions="418b14104104aa94b8bc8777460ce2083e82757f28b330c5301796e95f02b8cf";
    private static readonly JsonSerializerOptions Wire=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    private readonly JsonElement _code;
    private readonly SourceCommonStateProgram _standing;
    private readonly uint _speed,_threshold;
    private readonly int _total,_loop,_standTotal;
    private static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static void Fields(JsonElement item,params string[] names)
    {
        var expected=names.ToHashSet(StringComparer.Ordinal);
        foreach(var field in item.EnumerateObject())
            if(!expected.Remove(field.Name))throw new ArgumentException("Unexpected or repeated run field.");
        if(expected.Count!=0)throw new ArgumentException("Missing run field.");
    }
    public static SourceCommonRunProgram Parse(JsonElement document)
    {
        try{return new(document);}
        catch(Exception e) when(e is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or JsonException)
        {throw new ArgumentException("Malformed public run product.",e);}
    }
    private SourceCommonRunProgram(JsonElement doc)
    {
        Fields(doc,"program","standingProgram","dependency","dependencyClosed","finalLinked");
        if(doc.GetProperty("dependencyClosed").GetBoolean()||doc.GetProperty("finalLinked").GetBoolean())
            throw new ArgumentException("Run source has no host proof.");
        var dep=doc.GetProperty("dependency");
        Fields(dep,"source","target","kind","line","file","provider","dependencyClosed","finalLinked");
        if(dep.GetProperty("source").GetInt32()!=100||dep.GetProperty("target").GetInt32()!=0||
            dep.GetProperty("kind").GetString()!="changestate"||dep.GetProperty("line").GetInt32()!=185||
            dep.GetProperty("file").GetString()!="data/common1.cns.zss"||dep.GetProperty("provider").GetString()!="ikemen-common-zss"||
            dep.GetProperty("dependencyClosed").GetBoolean()||dep.GetProperty("finalLinked").GetBoolean())
            throw new ArgumentException("Unproved public run exit edge.");
        var p=doc.GetProperty("program");
        Fields(p,"format","sourceSha256","state","line","stateType","physics","spritePriority","control","constants","animation","instructions");
        if(p.GetProperty("format").GetInt32()!=1||p.GetProperty("sourceSha256").GetString()!=Source||
            p.GetProperty("state").GetInt32()!=100||p.GetProperty("line").GetInt32()!=180||
            p.GetProperty("stateType").GetString()!="S"||p.GetProperty("physics").GetString()!="S"||
            p.GetProperty("spritePriority").GetInt32()!=1||p.GetProperty("control").ValueKind!=JsonValueKind.Null)
            throw new ArgumentException("Unproved run source header.");
        var code=p.GetProperty("instructions");
        if(code.GetRawText().Length>64*1024||
            !SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(code,Wire)).AsSpan().SequenceEqual(Convert.FromHexString(Instructions)))
            throw new ArgumentException("Unproved run controller tree.");
        _code=code.Clone();
        var constants=p.GetProperty("constants");Fields(constants,"velocity.run.fwd.x");
        _speed=constants.GetProperty("velocity.run.fwd.x").GetUInt32();
        if(!SourceFloat32.Finite(_speed)||SourceFloat32.Sign(_speed)<=0||SourceFloat32.Compare(_speed,Bits(32))>0)
            throw new ArgumentException("Unproved run velocity.");
        var air=p.GetProperty("animation");Fields(air,"action","durations","loopStart");
        var times=air.GetProperty("durations");int loop=air.GetProperty("loopStart").GetInt32();
        if(air.GetProperty("action").GetInt32()!=100||times.GetArrayLength() is <1 or >128||loop<0||loop>=times.GetArrayLength())
            throw new ArgumentException("Unproved run AIR inventory.");
        int total=0,loopTick=-1;
        for(int i=0;i<times.GetArrayLength();i++)
        {
            int d=times[i].GetInt32();if(d is <1 or >3600)throw new ArgumentException("Unproved run AIR clock.");
            if(i==loop)loopTick=total;
            total=checked(total+d);
        }
        if(total>3600)throw new ArgumentException("Oversized run AIR.");
        _total=total;_loop=loopTick;
        var stand=doc.GetProperty("standingProgram");_standing=SourceCommonStateProgram.Parse(stand);
        if(_standing.State!=0)throw new ArgumentException("Run requires selected public 0.");
        _threshold=stand.GetProperty("movement").GetProperty("stand.friction.threshold").GetUInt32();
        _standTotal=stand.GetProperty("animations").EnumerateArray().Single(a=>a.GetProperty("action").GetInt32()==0)
            .GetProperty("durations").EnumerateArray().Sum(d=>d.GetInt32());
    }
    public int Duration=>_total;
    public int LoopStartTick=>_loop;
    public SourceCommonRunFrame Enter(uint priorVelocityX,bool control,int systemVariable1)
    {
        if(!SourceFloat32.Finite(priorVelocityX))throw new ArgumentException("Invalid run entry velocity.");
        return new(0,0,priorVelocityX,control,systemVariable1,false,false);
    }
    internal int StandDuration=>_standTotal;
    internal bool ExactHostVelocities
    {
        get
        {
            uint v=_speed;
            for(int t=0;t<6;t++)
            {
                if(SourceFloat32.FromFixed(SourceFloat32.Project(v))!=v)return false;
                v=AfterFriction(v);
            }
            return true;
        }
    }
    internal int RunTick(int time)=>time<_total?time:_loop+(time-_total)%(_total-_loop);
    internal void Validate(SourceCommonRunFrame f)
    {
        if(f.Time<0||f.AnimationTick!=RunTick(f.Time)||!SourceFloat32.Finite(f.VelocityX)||
            (f.Time==0?(f.NoWalk||f.NoAutoTurn):(!f.NoWalk||!f.NoAutoTurn||f.VelocityX!=AfterFriction(_speed))))
            throw new ArgumentException("Invalid committed run cursor.");
    }
    uint AfterFriction(uint velocity)
    {
        uint next=SourceFloat32.Multiply(velocity,_standing.StandFrictionBits);
        return SourceFloat32.Compare(next&0x7fffffffu,Bits(1))<0?0:next;
    }
    public SourceCommonRunTick Execute(SourceCommonRunFrame input,bool holdForward)
    {
        Validate(input);
        // actionPrepare has cleared prior transient special flags before
        // current positive-state instructions. No other state/flag publisher
        // is admitted by this local projection.
        var f=input with{NoWalk=false,NoAutoTurn=false};int? transfer=null;
        void Run(JsonElement code)
        {
            foreach(var op in code.EnumerateArray())
            {
                switch(op[1].GetString())
                {
                    case "velset":f=f with{VelocityX=_speed};break;
                    case "assertspecial":
                        foreach(var flag in op[2].EnumerateArray())
                            f=flag[1].GetString() switch
                            {
                                "noWalk"=>f with{NoWalk=true},
                                "noAutoTurn"=>f with{NoAutoTurn=true},
                                _=>throw new ArgumentException("Unproved run flag.")
                            };
                        break;
                    case "if":
                        // Digest-pinned command != "holdfwd"; no extra command
                        // history or native input clock is simulated here.
                        Run(!holdForward?op[3]:op[4]);break;
                    case "changestate":
                        transfer=int.Parse(op[2][0][1][1].GetString()!,CultureInfo.InvariantCulture);
                        return;
                    default:throw new ArgumentException("Unproved run instruction.");
                }
            }
        }
        Run(_code);return new(f,transfer);
    }
    void CheckScale(uint originScale)
    {
        if(originScale!=Bits(1))throw new ArgumentException("Unproved run physics scale.");
    }
    SourceCommonFrame AdvanceStand(SourceCommonFrame after)
    {
        return after with{Time=checked(after.Time+1),
            AnimTime=-(int)(_standTotal-((long)after.AnimTime+_standTotal+1)%_standTotal),
            VelocityX=AfterFriction(after.VelocityX)};
    }
    public SourceCommonRunStep Step(SourceCommonRunFrame before,bool holdForward,uint originScale)
    {
        CheckScale(originScale);var tick=Execute(before,holdForward);var f=tick.After;
        if(tick.RequestedState is null)
        {
            int time=checked(f.Time+1);
            return new(f with{Time=time,AnimationTick=RunTick(time),VelocityX=AfterFriction(f.VelocityX)},null,f.VelocityX);
        }
        if(tick.RequestedState!=0)throw new ArgumentException("Unproved run destination.");
        // Native positive-state ChangeState initializes and runs state 0 on
        // the same action tick, before the single later position update.
        var standing=_standing.Execute(new SourceCommonFrame(0,100,f.AnimationTick-_total,f.VelocityX,0,
            f.Control,true,f.SystemVariable1));
        if(standing.RequestedState.HasValue||standing.After.Animation!=0)
            throw new ArgumentException("Unproved run release destination.");
        return new(null,new SourceCommonRunExit(AdvanceStand(standing.After),f.NoWalk,f.NoAutoTurn),standing.After.VelocityX);
    }
    internal void ValidateExit(SourceCommonRunExit exit)
    {
        var f=exit.Standing;
        if(f.Time<1||f.Animation!=0||f.VelocityY!=0||!f.Alive||f.Fired!=0||
            f.AnimTime!=-(int)(_standTotal-(long)f.Time%_standTotal)||
            exit.NoWalk!=(f.Time==1)||exit.NoAutoTurn!=exit.NoWalk)
            throw new ArgumentException("Invalid run-release neutral cursor.");
        // Verify committed suffix momentum, including the public 0 threshold
        // and explicit time=4 cutoff, before allowing another local tick.
        uint expected=_speed;
        for(int t=0;t<Math.Min(f.Time,5);t++)
        {
            if(t==4||SourceFloat32.Compare(expected&0x7fffffffu,_threshold)<0)expected=0;
            expected=AfterFriction(expected);
        }
        if(expected!=f.VelocityX)throw new ArgumentException("Unproved residual run velocity.");
    }
    public SourceCommonRunStep StepNeutral(SourceCommonRunExit exit,uint originScale)
    {
        CheckScale(originScale);ValidateExit(exit);var f=exit.Standing;
        var tick=_standing.Execute(f);
        if(tick.RequestedState.HasValue||tick.After.Animation!=0)
            throw new ArgumentException("Unproved neutral continuation.");
        return new(null,new SourceCommonRunExit(AdvanceStand(tick.After),false,false),tick.After.VelocityX);
    }
}
