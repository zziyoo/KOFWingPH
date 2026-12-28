using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Explicit root-only, human-operated standing/walk body cursor.
/// No global negative states, collision, automatic turning or rendering.</summary>
public readonly record struct SourceOwnedMotionFrame(string Owner,int State,int Time,int Animation,int AirTime,int Facing,uint PositionX,uint VelocityX,int Var10,int Var30);
public readonly record struct SourceOwnedMotionStep(SourceOwnedMotionFrame After,int AfterImageTicks,int ImmunityTicks);
public sealed class SourceOwnedCommonMotionProgram
{
    // Only exact, independently regenerated private products are admitted.
    // The evaluator below does not select motions or controller order by owner.
    private static readonly IReadOnlyDictionary<string,string> Products=new Dictionary<string,string>
    {
        ["8163d9a00cff010c3a34383b9a7f575b9e61783b5022f15fd67d84fbe0510509"]="Terry98",
        // v1 canonical XY ordering. Keep the original YX bytes admissible.
        ["0164eaf6b954228a020de766001514c5e0c3a2c1838079bd57325328bd814d83"]="Terry98",
        ["923b50bad8ee0109aa17b8f3c6d9e54019a94a8f96319bbedd9713a2fb426ca4"]="CloneZero2000",
        ["931eb626e759487fea3afb00f3d747e090c682181af054dbf91627379aad3e34"]="Rugal2002",
    };
    private readonly string _owner;
    internal string Owner => _owner;
    internal string ArchiveSha256 { get; }
    internal string DefinitionSha256 { get; }
    internal int Duration(int animation) => _air.TryGetValue(animation, out var a) ? a.Duration :
        throw new ArgumentException("Foreign owned animation.");
    internal int Elements(int animation) => _elements[animation];
    private readonly Dictionary<int,int> _elements = new();
    private readonly Dictionary<int,JsonElement> _states=new();
    private readonly Dictionary<int,(int Duration,int LoopTick)> _air=new();
    private readonly Dictionary<string,uint> _constants=new(StringComparer.Ordinal);
    private static uint Bits(float value)=>BitConverter.SingleToUInt32Bits(value);
    private static float Float(uint bits)=>BitConverter.UInt32BitsToSingle(bits);
    private SourceOwnedCommonMotionProgram(string owner,JsonElement document)
    {
        _owner=owner;
        ArchiveSha256=document.GetProperty("archiveSha256").GetString()!;
        DefinitionSha256=document.GetProperty("definitionSha256").GetString()!;
        if(document.GetProperty("format").GetInt32()!=1||document.GetProperty("dependencyClosed").GetBoolean()||document.GetProperty("finalLinked").GetBoolean())
            throw new ArgumentException("Unproved owner document.");
        foreach(var row in document.GetProperty("states").EnumerateArray())
            _states.Add(row.GetProperty("state").GetInt32(),row.Clone());
        foreach(var row in document.GetProperty("animations").EnumerateArray())
        {
            var durations=row.GetProperty("durations").EnumerateArray().Select(d=>d.GetInt32()).ToArray();
            var start=row.GetProperty("loopStart");
            int loop=start.ValueKind==JsonValueKind.Null?0:start.GetInt32();
            if(durations.Length==0||durations.Any(d=>d<=0)||loop<0||loop>=durations.Length)throw new ArgumentException("Unproved owned AIR.");
            _elements.Add(row.GetProperty("action").GetInt32(),durations.Length);
            _air.Add(row.GetProperty("action").GetInt32(),(durations.Sum(),durations.Take(loop).Sum()));
        }
        foreach(var constant in document.GetProperty("constants").EnumerateObject())
            _constants.Add(constant.Name,constant.Value.GetUInt32());
    }
    public static SourceOwnedCommonMotionProgram Parse(byte[] document)
    {
        var hash=Convert.ToHexString(SHA256.HashData(document)).ToLowerInvariant();
        if(!Products.TryGetValue(hash,out var owner))throw new ArgumentException("Unproved owned common product digest.");
        using var d=JsonDocument.Parse(document);
        return new(owner,d.RootElement);
    }
    public SourceOwnedMotionFrame Start(int facing,int var10,int var30)
    {
        // Caller-selected initial idle is explicit; ChangeAnim need not
        // switch between two already valid idle animations until returning.
        var f=new SourceOwnedMotionFrame(_owner,0,0,_air.ContainsKey(1)&&var10==2?1:0,0,facing,0,0,var10,var30);
        Validate(f);return f;
    }
    private void Validate(SourceOwnedMotionFrame f)
    {
        if(f.Owner!=_owner||f.State is not(0 or 20)||f.Time<0||f.Time>=1000000||
           f.Facing is not(-1 or 1)||f.Var10 is not(0 or 2)||(_owner=="Rugal2002"?f.Var30 is <0 or >=1000000:f.Var30 is not(0 or 1))||
           !_air.TryGetValue(f.Animation,out var a)||f.AirTime<0||f.AirTime>a.Duration)
            throw new ArgumentException("Unproved owned common frame.");
        SourceFloat32.Bound(f.PositionX,Bits(1000000));SourceFloat32.Bound(f.VelocityX,Bits(4));
    }
    internal void ValidateCommitted(SourceActualNeutralFrame f,int age)
    {
        int duration=Duration(f.Animation);
        int loop=_air[f.Animation].LoopTick;
        int tick=age<=duration?age:loop+1+(age-duration-1)%(duration-loop);
        uint expected=f.Animation switch
        {
            0=>0,
            20=>SourceFloat32.Multiply(_constants["walk.fwd"],_constants["stand.friction"]),
            21=>SourceFloat32.Multiply(_constants["walk.back"],_constants["stand.friction"]),
            _=>throw new ArgumentException("Foreign committed AIR.")
        };
        if(f.AirTime!=tick||f.VelocityX!=expected)throw new ArgumentException("Owned velocity or AIR drift.");
    }

    public SourceOwnedMotionStep Step(SourceOwnedMotionFrame f,int direction) => Execute(f,direction,false);

    // actionPrepare changed the number and Time before the global pass.
    // The StateDef header executes here, after the negative states.
    internal SourceOwnedMotionStep StepPrepared(SourceOwnedMotionFrame f,int direction) => Execute(f,direction,true);

    internal SourceOwnedMotionStep ReturnFromRugalIntro(SourceOwnedMotionFrame f)
    {
        if(_owner!="Rugal2002"||f.State!=0||f.Time!=0||f.Animation!=191)
            throw new ArgumentException("Foreign intro return animation.");
        return Execute(f,0,true,true,true);
    }
    internal SourceOwnedMotionStep ReturnFromRugalSpecialIntro(SourceOwnedMotionFrame f)
    {
        if(_owner!="Rugal2002"||f.State!=0||f.Time!=0||f.Animation!=192)
            throw new ArgumentException("Foreign special intro return animation.");
        return Execute(f,0,true,true,true);
    }
    internal SourceOwnedMotionStep ReturnFromRugalCrouch(SourceOwnedMotionFrame f)
    {
        if(_owner!="Rugal2002"||f.State!=0||f.Time!=0||f.Animation!=12)
            throw new ArgumentException("Foreign crouch recovery animation.");
        return Execute(f,0,true,true,true);
    }
    internal SourceOwnedMotionStep ReturnFromRugalNormal(SourceOwnedMotionFrame f)
    {
        if(_owner!="Rugal2002"||f.State!=0||f.Time!=0||f.Animation!=200)
            throw new ArgumentException("Foreign return animation.");
        return Execute(f,0,true,true,true);
    }
    internal SourceOwnedMotionStep ReturnFromRugalNormalSet(SourceOwnedMotionFrame f,bool wide=false)
    {
        if(_owner!="Rugal2002"||f.State!=0||f.Time!=0||f.Animation is not(200 or 210 or 220 or 230)&&!(wide&&f.Animation is 205 or 215 or 225 or 235))
            throw new ArgumentException("Foreign far normal return animation.");
        return Execute(f,0,true,true,true);
    }
    // A positive transfer retains the previous animation until the real
    // state 0 ChangeAnim fires. The prior frame belongs to the same library.
    internal SourceOwnedMotionStep EnterStanding(SourceOwnedMotionFrame f)
    {
        if(f.Owner!=_owner||f.State!=0||f.Time!=0||f.Animation is not(47 or 190 or 193 or 200 or 5000 or 5005 or 140 or 141))
            throw new ArgumentException("Unproved standing transfer.");
        return Execute(f,0,true,true);
    }

    // The previous AIR belongs to the bound ground product. Keep its
    // actual number and time available to the first common state body.
    internal SourceOwnedMotionStep EnterGround(SourceOwnedMotionFrame f,int direction,int priorDuration)
    {
        if(f.Owner!=_owner||f.Time!=0||f.State is not(0 or 20)||f.AirTime<1||
           (priorDuration==-1?f.AirTime>128:f.AirTime>priorDuration))
            throw new ArgumentException("Unproved motion handoff.");
        return Execute(f,direction,true,true,priorDuration:priorDuration);
    }

    private SourceOwnedMotionStep Execute(SourceOwnedMotionFrame f,int direction,bool prepared,bool transfer=false,bool rugalTransfer=false,
        int priorDuration=0)
    {
        int priorAnimation=f.Animation;
        if(rugalTransfer)Validate(f with{Animation=0,AirTime=0});
        else if(!transfer)Validate(f);
        if(direction is not(-1 or 0 or 1))throw new ArgumentException("Unproved direction.");
        int state=direction==0?0:20;
        if(prepared && state!=f.State)throw new ArgumentException("Unproved prepared movement state.");
        if(prepared ? f.Time==0 : state!=f.State)
        {
            f=f with{State=state,Time=0};
            if(_states[state].GetProperty("header").TryGetProperty("velset",out var v))
            {
                if(v.GetString()!.Replace(" ","")!="0,0")throw new ArgumentException("Unproved owner header velocity.");
                f=f with{VelocityX=0};
            }
        }
        float Num(object v)=>v is float n?n:throw new ArgumentException("Expected numeric owned expression.");
        bool Truth(object v)=>Num(v)!=0;
        float Flag(bool v)=>v?1f:0f;
        object Eval(JsonElement e)
        {
            string kind=e.GetProperty("kind").GetString()!,key=e.GetProperty("value").GetString()!;
            var a=e.GetProperty("args");
            object E(int n)=>Eval(a[n]);
            if(kind=="number")return float.Parse(key,CultureInfo.InvariantCulture);
            if(kind=="string")return key;
            if(kind=="symbol")return key switch
            {
                "anim"=>(float)f.Animation,"animtime"=>(float)(f.AirTime-(f.Animation==priorAnimation&&priorDuration!=0?priorDuration:_air[f.Animation].Duration)),
                "vel x"=>Float(f.VelocityX),"time"=>(float)f.Time,
                "roundstate"=>2f,"alive" or "ctrl"=>1f,"ishelper"=>0f,
                "teammode"=>"single","single"=>"single","turns"=>"turns",
                _=>throw new ArgumentException("Unproved reached owner symbol: "+key)
            };
            if(kind=="call")
            {
                if(key=="var")return Num(E(0)) switch{10=>(float)f.Var10,30=>(float)f.Var30,57 or 59=>0f,_=>throw new ArgumentException("Unproved owner var.")};
                if(key=="const")return a[0].GetProperty("value").GetString() switch
                {
                    "velocity.walk.fwd.x"=>Float(_constants["walk.fwd"]),
                    "velocity.walk.back.x"=>Float(_constants["walk.back"]),
                    _=>throw new ArgumentException("Unproved owner constant.")
                };
                if(key=="abs")return MathF.Abs(Num(E(0)));
                if(key=="ifelse"){var c=E(0);var yes=E(1);var no=E(2);return Truth(c)?yes:no;}
            }
            if(kind=="unary"&&key=="!")return Flag(!Truth(E(0)));
            if(kind=="interval"&&key=="!=[]")
            {
                float v=Num(E(0)),lo=Num(E(1)),hi=Num(E(2));
                return Flag(v<lo||v>hi);
            }
            if(kind is "binary" or "group")
            {
                if(a[0].GetProperty("value").GetString()=="command"&&key=="=")
                    return Flag((direction==1&&a[1].GetProperty("value").GetString()=="holdfwd")||
                                (direction==-1&&a[1].GetProperty("value").GetString()=="holdback"));
                var x=E(0);var y=E(1);
                return key switch
                {
                    "="=>Flag(Equals(x,y)),"!="=>Flag(!Equals(x,y)),
                    "&&"=>Flag(Truth(x)&Truth(y)),"||"=>Flag(Truth(x)|Truth(y)),
                    "<"=>Flag(Num(x)<Num(y)),">"=>Flag(Num(x)>Num(y)),">="=>Flag(Num(x)>=Num(y)),
                    _=>throw new ArgumentException("Unproved owner binary: "+key)
                };
            }
            throw new ArgumentException("Unproved owner expression: "+kind+"/"+key);
        }
        bool All(JsonElement es){foreach(var e in es.EnumerateArray())if(!Truth(Eval(e)))return false;return true;}
        int afterImage=0,immunity=0;
        foreach(var c in _states[state].GetProperty("controllers").EnumerateArray())
        {
            if(!All(c.GetProperty("all"))||!c.GetProperty("groups").EnumerateArray().Any(All))continue;
            var p=c.GetProperty("effect");
            switch(c.GetProperty("kind").GetString())
            {
                case "changeanim":
                    int n=checked((int)Num(Eval(p.GetProperty("value"))));
                    if(!_air.ContainsKey(n))throw new ArgumentException("Unknown owned animation.");
                    f=f with{Animation=n,AirTime=0};break;
                case "velset":
                    if(p.TryGetProperty("x",out var vx))f=f with{VelocityX=Bits(Num(Eval(vx)))};
                    if(p.TryGetProperty("y",out var vy)&&Num(Eval(vy))!=0)throw new ArgumentException("Unproved vertical owner motion.");
                    break;
                case "afterimage":
                    afterImage=checked((int)Num(Eval(p.GetProperty("time"))));break;
                case "nothitby":
                    if(p.GetProperty("value").GetString()!="SCA")throw new ArgumentException("Unproved immunity.");
                    immunity=checked((int)Num(Eval(p.GetProperty("time"))));break;
                default:throw new ArgumentException("Unproved reached owner effect.");
            }
        }
        uint movement=f.Facing==1?f.VelocityX:SourceFloat32.Negate(f.VelocityX);
        uint velocity=SourceFloat32.Multiply(f.VelocityX,_constants["stand.friction"]);
        if(SourceFloat32.Compare(velocity&0x7fffffffu,Bits(1))<0)velocity=0;
        var air=_air[f.Animation];
        int clock=f.AirTime>=air.Duration?air.LoopTick:f.AirTime;
        f=f with{Time=checked(f.Time+1),AirTime=clock+1,VelocityX=velocity,PositionX=SourceFloat32.Add(f.PositionX,movement)};
        Validate(f);return new(f,afterImage,immunity);
    }
}
