using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Explicit local contact inputs. GroundHitVelocityX is raw
/// native ghv.xvel (world sign); HitVelSet multiplies by Facing.
/// Effective friction is supplied, not guessed from a HitDef.</summary>
public readonly record struct SourceCommonGuardHitContact(uint GroundHitVelocityX,int Facing,int SlideTime,int CtrlTime,
    uint StandFriction,uint CrouchFriction);
public readonly record struct SourceCommonGuardHitObservation(bool Paused,bool HitShakeOver,bool HitOver,bool HoldDown);
public readonly record struct SourceCommonGuardHitFrame(int State,int Time,string Posture,string Physics,int Animation,
    int ControlTick,bool Control,uint VelocityX,SourceCommonGuardHitContact Contact,bool TerminalRequested=false);
public readonly record struct SourceCommonFeedbackRequest(int State,int Time,string Waveform,int Duration);
public readonly record struct SourceCommonGuardHitStep(SourceCommonGuardHitFrame After,int? KnockbackState,
    int? ReturnState,uint LocalDisplacementX,SourceCommonFeedbackRequest? Feedback,int AnimationWrites);

/// <summary>Selected positive ground guard hit bodies and their parameterized
/// functions. External observations own contact and native clocks; the
/// projection owns ordered controllers and one unit-scale local physics
/// pass only. No damage, host guard, collision or haptic delivery.</summary>
public sealed class SourceCommonGuardHitProgram
{
    private const string Source="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0";
    private const string Bytecode="919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8";
    private static readonly string[] Names=["IkSys_HiToLoAndLoToHi","IkSys_GuardShaking","IkSys_GuardKnockedBack"];
    private static readonly string[] FunctionDigests=[
        "7d11ab6605bb08bb0d2338640b89da1d889e16aca7ae07fdeb2d90adfa4facf9",
        "25339ceaf5b1492d1ad857ef3fd1f3fc82f0ffedc571e436a03adb3a462b3575",
        "5f7dfc146e0a0dd158b2adf1c8a96282f0aedd71578afb18cf7599544e40225b"];
    private static readonly int[] Lines=[374,383,389,398];
    private static readonly string[] StateDigests=[
        "82c34c7786e918626a0c57e857532e5a3dcdc7ea152e43a9196b4702dd6c3ec8",
        "1add411f3dc608b06e6340a3d1b67e0a4300d9018ec74ee81762c046433e46be",
        "6eebdbb92fc35317cf7f52a1962f41e288816b9f1387c46ad6aa905525617551",
        "3cbab36a3a454df54ddfec2a2f5dda72a4c038b05897e4e457835cb8c6589b4d"];
    private static readonly JsonSerializerOptions Wire=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    private readonly Dictionary<string,(string? Param,JsonElement Code)> _functions=new(StringComparer.Ordinal);
    private readonly Dictionary<int,JsonElement> _states=new();
    private readonly Dictionary<int,int> _air=new();
    static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    static void Fields(JsonElement row,params string[] names)
    {
        var expected=names.ToHashSet(StringComparer.Ordinal);
        foreach(var field in row.EnumerateObject())if(!expected.Remove(field.Name))throw new ArgumentException("Unexpected guard hit field.");
        if(expected.Count!=0)throw new ArgumentException("Missing guard hit field.");
    }
    static JsonElement Code(JsonElement row,string digest)
    {
        var code=row.GetProperty("instructions");
        if(code.GetRawText().Length>64*1024||
            !SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(code,Wire)).AsSpan().SequenceEqual(Convert.FromHexString(digest)))
            throw new ArgumentException("Unproved guard hit controller tree.");
        return code.Clone();
    }
    public static SourceCommonGuardHitProgram Parse(JsonElement doc)
    {
        try{return new(doc);}
        catch(Exception e) when(e is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or JsonException)
        {throw new ArgumentException("Malformed public guard hit product.",e);}
    }
    private SourceCommonGuardHitProgram(JsonElement doc)
    {
        Fields(doc,"program","dependencyClosed","finalLinked");
        if(doc.GetProperty("dependencyClosed").GetBoolean()||doc.GetProperty("finalLinked").GetBoolean())
            throw new ArgumentException("Guard hit source has no live host proof.");
        var p=doc.GetProperty("program");Fields(p,"format","sourceSha256","bytecodeSha256","functions","states","animations");
        if(p.GetProperty("format").GetInt32()!=1||p.GetProperty("sourceSha256").GetString()!=Source||
            p.GetProperty("bytecodeSha256").GetString()!=Bytecode)throw new ArgumentException("Unproved guard hit source.");
        var fs=p.GetProperty("functions");if(fs.GetArrayLength()!=3)throw new ArgumentException("Unproved guard hit functions.");
        for(int i=0;i<3;i++)
        {
            var f=fs[i];Fields(f,"name","parameter","line","instructions");
            string? param=i==0?null:i==1?"anim":"nextstate";
            if(f.GetProperty("name").GetString()!=Names[i]||f.GetProperty("parameter").GetString()!=param||
                f.GetProperty("line").GetInt32()!=(i==0?254:i==1?349:357))throw new ArgumentException("Unproved parameter function identity.");
            _functions.Add(Names[i],(param,Code(f,FunctionDigests[i])));
        }
        var ss=p.GetProperty("states");if(ss.GetArrayLength()!=4)throw new ArgumentException("Unproved guard hit states.");
        for(int i=0;i<4;i++)
        {
            var row=ss[i];Fields(row,"state","line","stateType","physics","moveType","animation","entryVelocity","control","instructions");
            bool shaking=i%2==0;string posture=i<2?"S":"C";string physics=shaking?"N":posture;
            var vv=row.GetProperty("entryVelocity");var anim=row.GetProperty("animation");
            if(row.GetProperty("state").GetInt32()!=150+i||row.GetProperty("line").GetInt32()!=Lines[i]||
                row.GetProperty("stateType").GetString()!=posture||row.GetProperty("physics").GetString()!=physics||
                row.GetProperty("moveType").GetString()!="H"||row.GetProperty("control").ValueKind!=JsonValueKind.Null||
                (shaking?anim.ValueKind!=JsonValueKind.Null||vv.GetArrayLength()!=2||vv[0].GetInt32()!=0||vv[1].GetInt32()!=0:
                    anim.GetInt32()!=150+i/2||vv.ValueKind!=JsonValueKind.Null))
                throw new ArgumentException("Unproved guard hit header.");
            _states.Add(150+i,Code(row,StateDigests[i]));
        }
        var aa=p.GetProperty("animations");if(aa.GetArrayLength()!=2)throw new ArgumentException("Missing guard hit AIR.");
        for(int i=0;i<2;i++)
        {
            var row=aa[i];Fields(row,"action","durations");
            int id=row.GetProperty("action").GetInt32();var times=row.GetProperty("durations");
            if(id!=150+i||times.GetArrayLength() is <1 or >128)throw new ArgumentException("Unproved guard hit AIR.");
            int total=0;
            for(int k=0;k<times.GetArrayLength();k++)
            {
                int d=times[k].GetInt32();bool held=k==times.GetArrayLength()-1;
                if(held?d!=-1:d is <1 or >3600)throw new ArgumentException("Unproved guard hit duration.");
                total=checked(total+(held?1:d));
            }
            if(total>3600)throw new ArgumentException("Oversized guard hit AIR.");
            _air.Add(id,total);
        }
    }
    static void ValidateContact(SourceCommonGuardHitContact c)
    {
        bool Friction(uint f)=>SourceFloat32.Finite(f)&&SourceFloat32.Sign(f)>0&&SourceFloat32.Compare(f,Bits(1))<=0;
        if(c.Facing is not(-1 or 1)||c.SlideTime is <0 or >600||c.CtrlTime is <0 or >600||
            !SourceFloat32.Finite(c.GroundHitVelocityX)||SourceFloat32.Compare(c.GroundHitVelocityX&0x7fffffffu,Bits(32))>0||
            !Friction(c.StandFriction)||!Friction(c.CrouchFriction))
            throw new ArgumentException("Unproved explicit native guard contact.");
    }
    public SourceCommonGuardHitFrame Enter(bool crouching,SourceCommonGuardHitContact contact)
    {
        ValidateContact(contact);return new(crouching?152:150,0,crouching?"C":"S","N",crouching?131:130,0,false,0,contact);
    }
    internal void Validate(SourceCommonGuardHitFrame f,int origin=130)
    {
        ValidateContact(f.Contact);
        if(f.State is <150 or >153||f.Time is <0 or >600||f.Posture is not("S" or "C")||
            f.Physics!="N"&&f.Physics!=f.Posture||f.TerminalRequested||!SourceFloat32.Finite(f.VelocityX))
            throw new ArgumentException("Invalid guard hit cursor.");
        bool shake=f.State%2==0;
        int anim=f.State<152?150:151;
        if(shake&&f.Time==0)
        {
            if(f.Physics!="N"||f.Posture!=(f.State==150?"S":"C")||f.Control||f.VelocityX!=0||f.ControlTick!=0||
                origin is not (120 or 130 or 140) || f.State==152 && origin!=130 ||
                f.Animation!=(f.State==150?origin:131))throw new ArgumentException("Unproved guard hit entry.");
            return;
        }
        if(f.Time<1||f.Animation!=anim||f.ControlTick!=(shake?1:Math.Min(f.Time,_air[anim]))||
            (shake?f.Control||f.VelocityX!=0:f.Physics=="N"||f.Control!=(f.Time>f.Contact.CtrlTime)||
                f.Time>f.Contact.SlideTime&&f.VelocityX!=0)||
            SourceFloat32.Compare(f.VelocityX&0x7fffffffu,f.Contact.GroundHitVelocityX&0x7fffffffu)>0)
            throw new ArgumentException("Unproved guard hit trajectory.");
    }
    public SourceCommonGuardHitStep Step(SourceCommonGuardHitFrame input,SourceCommonGuardHitObservation observation,uint originScale)
        =>Step(input,observation,originScale,130);

    internal SourceCommonGuardHitStep Step(SourceCommonGuardHitFrame input,SourceCommonGuardHitObservation observation,
        uint originScale,int origin)
    {
        Validate(input,origin);
        if(originScale!=Bits(1)||observation.HitOver&&!observation.HitShakeOver||
            input.State%2==1&&!observation.HitShakeOver)throw new ArgumentException("Unproved guard hit clock/scale.");
        // No admitted controller has ignoreHitPause. External pause does
        // not itself predict the separate GetHitVar hitshake/hittime clocks.
        if(observation.Paused)return new(input,null,null,0,null,0);
        var f=input;int? transfer=null,knockback=null;SourceCommonFeedbackRequest? feedback=null;int animWrites=0;
        int Bool(bool v)=>v?1:0;
        int Eval(JsonElement e,int? arg,string? param)
        {
            string? kind=e[0].GetString(),token=e[1].GetString();
            if(kind=="number")return int.Parse(token!,CultureInfo.InvariantCulture);
            if(kind=="local")return token==param&&arg.HasValue?arg.Value:throw new ArgumentException("Unbound guard hit argument.");
            if(kind=="symbol")return token switch{"time"=>f.Time,"hitshakeover"=>Bool(observation.HitShakeOver),
                "hitover"=>Bool(observation.HitOver),_=>throw new ArgumentException("Unproved guard hit symbol.")};
            if(kind=="call"&&token=="gethitvar")return e[2][1].GetString()switch
            {"slidetime"=>f.Contact.SlideTime,"ctrltime"=>f.Contact.CtrlTime,_=>throw new ArgumentException("Unproved gethitvar.")};
            if(kind!="binary")throw new ArgumentException("Unproved guard hit expression.");
            int E(int i)=>Eval(e[i],arg,param);
            if(token is "=" or "!=")
            {
                bool eq=e[2][1].GetString() switch{"command"=>e[3][1].GetString()=="holddown"&&observation.HoldDown,
                    "statetype"=>f.Posture==e[3][1].GetString(),_=>E(2)==E(3)};
                return Bool(token=="="?eq:!eq);
            }
            return token switch{"||"=>Bool(E(2)!=0||E(3)!=0),"+"=>checked(E(2)+E(3)),"*"=>checked(E(2)*E(3)),
                _=>throw new ArgumentException("Unproved guard hit operator.")};
        }
        void Run(JsonElement code,int? arg=null,string? param=null)
        {
            int E(JsonElement e)=>Eval(e,arg,param);
            foreach(var op in code.EnumerateArray())
            {
                switch(op[1].GetString())
                {
                    case "call":
                        var fn=_functions[op[2].GetString()!];
                        Run(fn.Code,op.GetArrayLength()==4?E(op[3]):null,fn.Param);break;
                    case "if":Run(E(op[2])!=0?op[3]:op[4],arg,param);break;
                    case "changeanim":
                        int anim=E(op[2][0][1]);if(!_air.ContainsKey(anim))throw new ArgumentException("Unowned guard hit AIR.");
                        f=f with{Animation=anim,ControlTick=0};animWrites++;break;
                    case "changestate":
                        transfer=E(op[2][0][1]);
                        if(op[2].GetArrayLength()==2)f=f with{Control=E(op[2][1][1])!=0};break;
                    case "statetypeset":
                        foreach(var item in op[2].EnumerateArray())
                        {
                            string axis=item[1].GetString()!;if(axis is not("S" or "C"))throw new ArgumentException("Air guard hit is unproved.");
                            f=item[0].GetString()=="statetype"?f with{Posture=axis}:f with{Physics=axis};
                        }
                        break;
                    case "hitvelset":
                        if(E(op[2][0][1])!=0)f=f with{VelocityX=f.Contact.Facing==1?f.Contact.GroundHitVelocityX:SourceFloat32.Negate(f.Contact.GroundHitVelocityX)};
                        break;
                    case "velset":
                        f=f with{VelocityX=Bits(E(op[2][0][1]))};break;
                    case "ctrlset":f=f with{Control=E(op[2][0][1])!=0};break;
                    case "forcefeedback":feedback=new(f.State,f.Time,op[2][0][1].GetString()!,E(op[2][1][1]));break;
                    default:throw new ArgumentException("Unproved guard hit controller.");
                }
                if(transfer.HasValue)return;
            }
        }
        Run(_states[f.State]);
        if(transfer is 151 or 153)
        {
            int target=transfer.Value;knockback=target;transfer=null;
            string posture=target==151?"S":"C";int anim=target==151?150:151;
            f=f with{State=target,Time=0,Posture=posture,Physics=posture,Animation=anim,ControlTick=0};animWrites++;
            Run(_states[target]);
        }
        if(transfer is 130 or 131)
        {
            if(!f.Control||f.VelocityX!=0)throw new ArgumentException("Unproved guard hit return.");
            return new(f with{TerminalRequested=true},knockback,transfer,0,feedback,animWrites);
        }
        if(transfer.HasValue)throw new ArgumentException("Unproved guard hit destination.");
        uint dx=f.VelocityX;
        uint vx=f.Physics=="N"?dx:SourceFloat32.Multiply(dx,f.Physics=="S"?f.Contact.StandFriction:f.Contact.CrouchFriction);
        if(f.Physics=="S"&&SourceFloat32.Compare(vx&0x7fffffffu,Bits(1))<0)vx=0;
        var after=f with{Time=checked(f.Time+1),ControlTick=Math.Min(f.ControlTick+1,_air[f.Animation]),VelocityX=vx};
        Validate(after);return new(after,knockback,null,dx,feedback,animWrites);
    }
}
