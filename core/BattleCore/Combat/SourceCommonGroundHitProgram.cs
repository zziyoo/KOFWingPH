using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Nonfalling grounded contact projection. The raw X is
/// native world GH velocity; all clocks and friction are observed
/// contact inputs, not the old host's generic damage or stun fields.</summary>
public readonly record struct SourceGroundHitContact(int GroundType,int AnimType,uint WorldVelocityX,
    int Facing,int SlideTime,uint StandFriction,uint CrouchFriction);
public readonly record struct SourceGroundHitObservation(bool Paused,bool HitShakeOver,bool HitOver);
public readonly record struct SourceGroundHitFrame(int State,int Time,string Posture,string Physics,int Animation,
    int ControlTick,bool Control,uint VelocityX,SourceGroundHitContact Contact,string Fingerprint,bool TerminalRequested=false);
public readonly record struct SourceGroundHitFeedback(int State,int Time,string Waveform,int Duration,uint? Amp0,uint? Amp1,uint? Amp2);
public readonly record struct SourceGroundHitStep(SourceGroundHitFrame After,int? KnockbackState,int? ReturnState,
    uint LocalDisplacementX,SourceGroundHitFeedback? Feedback,bool DefenceReset,int AnimationWrites);

/// <summary>Literal pinned positive states 5000/5001/5010/5011 and their
/// two parameterized functions. Executes ordered bodies using external
/// clock observations, finite owned AIR and one unit-scale physics pass.
/// Haptic, damage, actual native clocks and live return remain unlinked.</summary>
public sealed class SourceCommonGroundHitProgram
{
    private const string Source="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0",Bytecode="919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8";
    private static readonly string[] Names=["IkSys_GetHitShaking","IkSys_GetHitKnockedBack"];
    private static readonly string[] FnDigests=["febcd749db0ff3e7a9381808e9e5cf9606404d38baadf08b08de5d115ccc599e","442271c959142327ad2962650c8706b8b02707af31986796078f7edec43ca7cf"];
    private static readonly int[] States=[5000,5001,5010,5011],Lines=[497,516,522,541];
    private static readonly string[] StateDigests=["abb650007bd7646976ecc8d0e7c161bc468317e752d060823a7279719167e371","ba95574c01fd5bde9bf5dbefdad7977d2436a6dab07637872bf4ef0b6565b5dd","87d8cb565ae6eb2866f8fcfdb8baa00651e403660fb6bf50ab962cc3ce19a471","ee0dcc7b6419bb407525bb1ee2da59b2143b55e7485d6c4749f0b6394799068a"];
    private static readonly int[] Actions=[5000,5001,5002,5005,5006,5007,5010,5011,5012,5015,5016,5017,5020,5021,5022,5025,5026,5027];
    private static readonly JsonSerializerOptions Wire=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    private readonly Dictionary<string,(string[] Params,JsonElement Body)> _functions=new(StringComparer.Ordinal);
    private readonly Dictionary<int,JsonElement> _states=new();
    private readonly Dictionary<int,int> _air=new();
    private readonly HashSet<int> _held=new();
    private const string HeldAnimationSource="6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2";
    private readonly string _fingerprint;
    static uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
    static void Fields(JsonElement v,params string[] names)
    {
        var keys=names.ToHashSet(StringComparer.Ordinal);
        foreach(var p in v.EnumerateObject())if(!keys.Remove(p.Name))throw new ArgumentException("Unexpected ground hit field.");
        if(keys.Count!=0)throw new ArgumentException("Missing ground hit field.");
    }
    static JsonElement Code(JsonElement row,string digest)
    {
        var code=row.GetProperty("instructions");
        if(code.GetRawText().Length>65536||!SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(code,Wire)).AsSpan().SequenceEqual(Convert.FromHexString(digest)))
            throw new ArgumentException("Unproved ground hit source controller tree.");
        return code.Clone();
    }
    public static SourceCommonGroundHitProgram Parse(JsonElement doc)
    {
        try{return new(doc);}
        catch(Exception e) when(e is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or JsonException)
        {throw new ArgumentException("Malformed ground hit source product.",e);}
    }
    private SourceCommonGroundHitProgram(JsonElement doc)
    {
        Fields(doc,"program","dependencyClosed","finalLinked");
        if(doc.GetProperty("dependencyClosed").GetBoolean()||doc.GetProperty("finalLinked").GetBoolean())
            throw new ArgumentException("No ordinary hit host proof.");
        var p=doc.GetProperty("program");
        bool heldProof=p.TryGetProperty("animationSha256",out var clockProof);
        Fields(p,heldProof?["format","sourceSha256","bytecodeSha256","ownerFile","ownerSha256","airSha256","functions","states","animations","animationSha256"]:
            ["format","sourceSha256","bytecodeSha256","ownerFile","ownerSha256","airSha256","functions","states","animations"]);
        if(heldProof&&clockProof.GetString()!=HeldAnimationSource)throw new ArgumentException("Unproved held animation native source.");
        if(p.GetProperty("format").GetInt32()!=1||p.GetProperty("sourceSha256").GetString()!=Source||
            p.GetProperty("bytecodeSha256").GetString()!=Bytecode||string.IsNullOrWhiteSpace(p.GetProperty("ownerFile").GetString()))
            throw new ArgumentException("Unproved ground hit source.");
        foreach(string key in new[]{"ownerSha256","airSha256"})
            if(p.GetProperty(key).GetString() is not {Length:64} hash||!hash.All(Uri.IsHexDigit))
                throw new ArgumentException("Unproved ground hit source owner.");
        _fingerprint=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(doc,Wire)));
        var fs=p.GetProperty("functions");if(fs.GetArrayLength()!=2)throw new ArgumentException("Wrong normal hit functions.");
        for(int i=0;i<2;i++)
        {
            var row=fs[i];Fields(row,"name","parameters","line","instructions");
            var pars=row.GetProperty("parameters").EnumerateArray().Select(x=>x.GetString()!).ToArray();
            if(row.GetProperty("name").GetString()!=Names[i]||row.GetProperty("line").GetInt32()!=(i==0?464:479)||
                !pars.SequenceEqual(i==0?new[]{"lanim"}:new[]{"lanim","nextstate"}))
                throw new ArgumentException("Unproved ground hit function identity.");
            _functions.Add(Names[i],(pars,Code(row,FnDigests[i])));
        }
        var ss=p.GetProperty("states");if(ss.GetArrayLength()!=4)throw new ArgumentException("Wrong normal hit state inventory.");
        for(int i=0;i<4;i++)
        {
            var row=ss[i];Fields(row,"state","line","stateType","physics","moveType","animation","entryVelocity","control","instructions");
            string pose=i<2?"S":"C";bool shake=i%2==0;var v=row.GetProperty("entryVelocity");
            if(row.GetProperty("state").GetInt32()!=States[i]||row.GetProperty("line").GetInt32()!=Lines[i]||
                row.GetProperty("stateType").GetString()!=pose||row.GetProperty("physics").GetString()!=(shake?"N":pose)||
                row.GetProperty("moveType").GetString()!="H"||row.GetProperty("animation").ValueKind!=JsonValueKind.Null||
                row.GetProperty("control").ValueKind!=JsonValueKind.Null||
                (shake?v.GetArrayLength()!=2||v[0].GetInt32()!=0||v[1].GetInt32()!=0:v.ValueKind!=JsonValueKind.Null))
                throw new ArgumentException("Unproved normal hit header.");
            _states.Add(States[i],Code(row,StateDigests[i]));
        }
        var aa=p.GetProperty("animations");if(aa.GetArrayLength()!=Actions.Length)throw new ArgumentException("Missing normal hit AIR.");
        for(int i=0;i<Actions.Length;i++)
        {
            var row=aa[i];Fields(row,"action","durations");var times=row.GetProperty("durations");
            if(row.GetProperty("action").GetInt32()!=Actions[i]||times.GetArrayLength() is <1 or >128)
                throw new ArgumentException("Unproved finite normal hit AIR.");
            int total=0;
            for(int j=0;j<times.GetArrayLength();j++)
            {
                int n=times[j].GetInt32();
                if(n==-1&&heldProof&&Actions[i]%10>=5&&j==times.GetArrayLength()-1){_held.Add(Actions[i]);total++;continue;}
                if(n is <1 or >3600)throw new ArgumentException("Wrong finite or held AIR duration.");
                total=checked(total+n);
            }
            if(total>3600)throw new ArgumentException("Oversized normal hit AIR.");
            _air.Add(Actions[i],total);
        }
        if(heldProof!=(_held.Count>0))throw new ArgumentException("Unnecessary or missing held AIR source proof.");
    }
    static void ValidateContact(SourceGroundHitContact c)
    {
        bool Friction(uint v)=>SourceFloat32.Finite(v)&&SourceFloat32.Sign(v)>0&&SourceFloat32.Compare(v,Bits(1))<=0;
        if(c.GroundType is not(1 or 2)||c.AnimType is <0 or >2||c.Facing is not(-1 or 1)||c.SlideTime is <0 or >600||
            !SourceFloat32.Finite(c.WorldVelocityX)||SourceFloat32.Compare(c.WorldVelocityX&0x7fffffffu,Bits(32))>0||
            !Friction(c.StandFriction)||!Friction(c.CrouchFriction))
            throw new ArgumentException("Unproved nonfalling ground contact.");
    }
    int ShakeAnim(SourceGroundHitFrame f)=>(f.Posture=="C"?5020:f.Contact.GroundType==1?5000:5010)+f.Contact.AnimType;
    int RecoverAnim(SourceGroundHitFrame f)=>(f.Posture=="C"?5025:f.Contact.GroundType==1?5005:5015)+f.Contact.AnimType;
    string ContactFingerprint(SourceGroundHitContact c)=>Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(new {Owner=_fingerprint,Contact=c},Wire)));
    public SourceGroundHitFrame Enter(bool crouching,SourceGroundHitContact c)
    {
        ValidateContact(c);return new(crouching?5010:5000,0,crouching?"C":"S","N",crouching?11:0,0,false,0,c,ContactFingerprint(c));
    }
    private void Validate(SourceGroundHitFrame f)
    {
        ValidateContact(f.Contact);
        bool shake=f.State is 5000 or 5010;
        if(f.Fingerprint!=ContactFingerprint(f.Contact)||!_states.ContainsKey(f.State)||f.TerminalRequested||f.Control||f.Time is <0 or >600||
            f.Posture!=(f.State>=5010?"C":"S")||f.Physics!=(shake?"N":f.Posture)||!SourceFloat32.Finite(f.VelocityX))
            throw new ArgumentException("Unproved ground hit cursor.");
        if(f.Time==0&&shake)
        {
            if(f.Animation!=(f.Posture=="C"?11:0)||f.ControlTick!=0||f.VelocityX!=0)
                throw new ArgumentException("Unproved normal hit entry.");
            return;
        }
        if(f.Time<1||!_air.TryGetValue(f.Animation,out int duration)||f.ControlTick<1||(_held.Contains(f.Animation)?f.ControlTick>f.Time:f.ControlTick>duration)||
            (shake?f.Animation!=ShakeAnim(f)||f.ControlTick!=1||f.VelocityX!=0:
                (f.Animation!=ShakeAnim(f)&&f.Animation!=RecoverAnim(f)))||
            SourceFloat32.Compare(f.VelocityX&0x7fffffffu,f.Contact.WorldVelocityX&0x7fffffffu)>0)
            throw new ArgumentException("Unproved ground hit trajectory.");
    }
    static uint FloatConstant(JsonElement e)
    {
        if(e[0].GetString()=="number")return Bits(float.Parse(e[1].GetString()!,CultureInfo.InvariantCulture));
        if(e[0].GetString()=="unary"&&e[1].GetString()=="-")return SourceFloat32.Negate(FloatConstant(e[2]));
        throw new ArgumentException("Unproved literal normal hit float.");
    }
    internal int SourceAnimTime(int animation,int tick)=>_held.Contains(animation)?checked(tick+1):tick-_air[animation];
    public SourceGroundHitStep Step(SourceGroundHitFrame input,SourceGroundHitObservation observation)
    {
        Validate(input);
        if(observation.HitOver&&!observation.HitShakeOver||input.State%2==1&&!observation.HitShakeOver)
            throw new ArgumentException("Unproved normal hit observed timing.");
        if(observation.Paused)return new(input,null,null,0,null,false,0);
        var f=input;int? transfer=null,knockback=null;int writes=0;bool defence=false;SourceGroundHitFeedback? feedback=null;
        int Flag(bool v)=>v?1:0;
        int Eval(JsonElement e,IReadOnlyDictionary<string,int>? env)
        {
            string? kind=e[0].GetString(),key=e[1].GetString();
            int E(int i)=>Eval(e[i],env);
            if(kind=="number")return int.Parse(key!,CultureInfo.InvariantCulture);
            if(kind=="local")return env!=null&&env.TryGetValue(key!,out int value)?value:throw new ArgumentException("Unbound hit function parameter.");
            if(kind=="symbol")return key switch{"time"=>f.Time,"anim"=>f.Animation,"animtime"=>_held.Contains(f.Animation)?checked(f.ControlTick+1):f.ControlTick-_air[f.Animation],
                "hitshakeover"=>Flag(observation.HitShakeOver),"hitover"=>Flag(observation.HitOver),"pos y"=>0,
                _=>throw new ArgumentException("Unproved ground hit symbol.")};
            if(kind=="call")return key switch{
                "gethitvar"=>e[2][1].GetString() switch{"groundtype"=>f.Contact.GroundType,"animtype"=>f.Contact.AnimType,
                    "slidetime"=>f.Contact.SlideTime,"yvel" or "fall"=>0,_=>throw new ArgumentException("Unproved hit variable.")},
                "ifelse"=>E(2)!=0?E(3):E(4),"selfanimexist"=>Flag(_air.ContainsKey(E(2))),
                _=>throw new ArgumentException("Unproved normal hit function.")};
            if(kind=="interval"&&key=="=[]")return Flag(E(2)>=E(3)&&E(2)<=E(4));
            if(kind!="binary")throw new ArgumentException("Unproved ground hit expression.");
            return key switch{"="=>Flag(E(2)==E(3)),"!="=>Flag(E(2)!=E(3)),">="=>Flag(E(2)>=E(3)),
                "&&"=>Flag(E(2)!=0&&E(3)!=0),"||"=>Flag(E(2)!=0||E(3)!=0),
                "+"=>checked(E(2)+E(3)),"-"=>checked(E(2)-E(3)),"*"=>checked(E(2)*E(3)),
                _=>throw new ArgumentException("Unproved normal hit operator.")};
        }
        void Run(JsonElement body,IReadOnlyDictionary<string,int>? env=null)
        {
            int E(JsonElement x)=>Eval(x,env);
            foreach(var op in body.EnumerateArray())
            {
                switch(op[1].GetString())
                {
                    case "call":
                        var fn=_functions[op[2].GetString()!];
                        var vars=fn.Params.Zip(op[3].EnumerateArray().Select(E)).ToDictionary(x=>x.First,x=>x.Second,StringComparer.Ordinal);
                        Run(fn.Body,vars);break;
                    case "if":Run(E(op[2])!=0?op[3]:op[4],env);break;
                    case "changeanim":
                        int anim=E(op[2][0][1]);if(!_air.ContainsKey(anim))throw new ArgumentException("Unowned normal hit AIR.");
                        f=f with{Animation=anim,ControlTick=0};writes++;break;
                    case "changestate":
                        transfer=E(op[2][0][1]);if(op[2].GetArrayLength()==2)f=f with{Control=E(op[2][1][1])!=0};break;
                    case "statetypeset":throw new ArgumentException("Air transition outside ground scope.");
                    case "hitvelset":
                        if(E(op[2][0][1])!=1)throw new ArgumentException("Unproved HitVelSet.");
                        f=f with{VelocityX=f.Contact.Facing==1?f.Contact.WorldVelocityX:SourceFloat32.Negate(f.Contact.WorldVelocityX)};break;
                    case "velmul":f=f with{VelocityX=SourceFloat32.Multiply(f.VelocityX,FloatConstant(op[2][0][1]))};break;
                    case "velset":f=f with{VelocityX=Bits(E(op[2][0][1]))};break;
                    case "defencemulset":
                        if(E(op[2][0][1])!=1)throw new ArgumentException("Unproved defence reset.");
                        defence=true;break;
                    case "forcefeedback":
                        int time=E(op[2][0][1]);string wave=op[2][1][1].GetString()!;uint? a0=null,a1=null,a2=null;
                        if(op[2].GetArrayLength()==3)
                        {
                            var amp=op[2][2][1];a0=FloatConstant(amp[0]);if(amp.GetArrayLength()>1)a1=FloatConstant(amp[1]);if(amp.GetArrayLength()>2)a2=FloatConstant(amp[2]);
                        }
                        feedback=new(f.State,f.Time,wave,time,a0,a1,a2);break;
                    default:throw new ArgumentException("Unproved ground hit controller.");
                }
                if(transfer.HasValue)return;
            }
        }
        Run(_states[f.State]);
        if(transfer is 5001 or 5011)
        {
            int target=transfer.Value;knockback=target;transfer=null;
            f=f with{State=target,Time=0,Physics=f.Posture};
            Run(_states[target]);
        }
        if(transfer is 0 or 11)
        {
            if(!f.Control||!defence||f.VelocityX!=0)throw new ArgumentException("Unproved ground hit return.");
            return new(f with{TerminalRequested=true},knockback,transfer,0,feedback,defence,writes);
        }
        if(transfer.HasValue)throw new ArgumentException("Unproved ground hit destination.");
        uint dx=f.VelocityX,v=f.Physics=="N"?dx:SourceFloat32.Multiply(dx,f.Physics=="S"?f.Contact.StandFriction:f.Contact.CrouchFriction);
        if(f.Physics=="S"&&SourceFloat32.Compare(v&0x7fffffffu,Bits(1))<0)v=0;
        var after=f with{Time=checked(f.Time+1),ControlTick=_held.Contains(f.Animation)?checked(f.ControlTick+1):Math.Min(f.ControlTick+1,_air[f.Animation]),VelocityX=v};
        Validate(after);return new(after,knockback,null,dx,feedback,defence,writes);
    }
}
