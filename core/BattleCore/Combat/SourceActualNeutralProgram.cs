using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

// Actual source actor, after native command observation. The slice is
// stationary/control-owned or native walking, no collision or global pause.
public sealed record SourceActualNeutralFrame(string Owner,int State,int PreviousState,int Time,int Animation,int AirTime,
    int Facing,uint PositionX,uint VelocityX,int Power,IReadOnlyList<int> Variables)
{
    public IReadOnlyList<int> Variables {get;init;}=Array.AsReadOnly(Variables.ToArray());
}
public sealed record SourceActualNeutralPair(SourceActualNeutralFrame P1,SourceActualNeutralFrame P2,SourceRandomState Random,int Frame);
public sealed record SourceActualNeutralStep(SourceActualNeutralPair After,int EvaluatedSites,int TriggerReads,int VariableWrites,int RandomReads,int StateChanges,int AnimationWrites);
public sealed class SourceActualNeutralProgram
{
    private readonly string _owner;
    private readonly SourceCommonWalkProgram _walk;
    private readonly Dictionary<int,JsonElement> _states=new();
    private readonly HashSet<string> _commands;
    internal int SourceLife {get;}
    internal int SourceFront {get;}
    internal int SourceBack {get;}
    internal int ForwardTapWindow {get;}
    internal int BackTapWindow {get;}
    internal bool HasHorizontalInputProof {get;}
    internal string Owner=>_owner;
    static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    static float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
    static bool Hash(string? x)=>x is {Length:64}&&x.All(Uri.IsHexDigit);
    public static SourceActualNeutralProgram Parse(JsonElement doc)=>new(doc);
    private SourceActualNeutralProgram(JsonElement d)
    {
        if(d.GetProperty("format").GetInt32()!=1||d.GetProperty("dependencyClosed").GetBoolean()||d.GetProperty("finalLinked").GetBoolean()||
            d.GetProperty("charSha256").GetString()!="57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed"||
            d.GetProperty("compilerSha256").GetString()!="34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb"||
            d.GetProperty("bytecodeSha256").GetString()!="919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8"||
            !new[]{"archiveSha256","definitionSha256","airSha256"}.All(k=>Hash(d.GetProperty(k).GetString()))||
            !System.Text.RegularExpressions.Regex.IsMatch(d.GetProperty("version").GetString()??"",@"^\d{2},\d{2},\d{4}[a-z]?$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)||
            !d.GetProperty("localcoord").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{320,240}))
            throw new ArgumentException("Unproved actual neutral source scope.");
        _owner=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(d)));
        _walk=SourceCommonWalkProgram.Parse(d.GetProperty("walk"));
        _commands=d.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()!).ToHashSet(StringComparer.Ordinal);
        if(_commands.Count is <1 or >512||_commands.Any(string.IsNullOrWhiteSpace))throw new ArgumentException("Unproved source command inventory.");
        if(d.TryGetProperty("horizontalInput",out var horizontal))
        {
            if(horizontal.GetProperty("inputSha256").GetString()!="8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37")throw new ArgumentException("Unproved native horizontal input source.");
            var carrier=horizontal.GetProperty("carrier");
            SourceLife=carrier.GetProperty("life").GetInt32();SourceFront=carrier.GetProperty("front").GetInt32();SourceBack=carrier.GetProperty("back").GetInt32();
            if(!Hash(carrier.GetProperty("sha256").GetString())||string.IsNullOrWhiteSpace(carrier.GetProperty("file").GetString())||
                SourceLife is <1 or >10000||SourceFront is <1 or >40||SourceBack is <1 or >40||carrier.GetProperty("power").GetInt32()!=3000)
                throw new ArgumentException("Unproved actual carrier source.");
            var recognized=new HashSet<string>(StringComparer.Ordinal);var coords=new HashSet<(string,int)>();
            int holdF=0,holdB=0,f=0,b=0;
            foreach(var c in horizontal.GetProperty("commands").EnumerateArray())
            {
                string name=c.GetProperty("name").GetString()!;
                int line=c.GetProperty("line").GetInt32();string file=c.GetProperty("file").GetString()!;
                if(!_commands.Contains(name)||line<1||string.IsNullOrWhiteSpace(file)||!coords.Add((file,line))||!Hash(c.GetProperty("sha256").GetString()))
                    throw new ArgumentException("Unproved actual CMD site.");
                recognized.Add(name);var kind=c.GetProperty("kind").GetString();
                int? time=c.GetProperty("time").ValueKind==JsonValueKind.Null?null:c.GetProperty("time").GetInt32();
                switch(kind)
                {
                    case "button":case "vertical":break;
                    case "hold-forward" when name=="holdfwd"&&time==1:holdF++;break;
                    case "hold-back" when name=="holdback"&&time==1:holdB++;break;
                    case "double-forward" when time is >=1 and <=120:f=Math.Max(f,time.Value);break;
                    case "double-back" when time is >=1 and <=120:b=Math.Max(b,time.Value);break;
                    default:throw new ArgumentException("Unproved actual horizontal recognition.");
                }
            }
            if(!recognized.SetEquals(_commands)||holdF!=1||holdB!=1||f==0||b==0)
                throw new ArgumentException("Incomplete actual CMD proof.");
            ForwardTapWindow=f;BackTapWindow=b;HasHorizontalInputProof=true;
        }
        foreach(var row in d.GetProperty("states").EnumerateArray())
        {
            int id=row.GetProperty("state").GetInt32();
            if(id is not(-3 or -2 or -1 or 0)||!Hash(row.GetProperty("sha256").GetString())||row.GetProperty("line").GetInt32()<1||
                !_states.TryAdd(id,row.GetProperty("controllers").Clone()))throw new ArgumentException("Unproved source state inventory.");
            var sites=_states[id];
            if(sites.GetArrayLength() is <1 or >512)throw new ArgumentException("Unproved source controller inventory.");
            int last=row.GetProperty("line").GetInt32();
            foreach(var c in sites.EnumerateArray())
            {
                if(c.GetProperty("file").GetString()!=row.GetProperty("file").GetString()||c.GetProperty("sha256").GetString()!=row.GetProperty("sha256").GetString()||
                    c.GetProperty("line").GetInt32()<=last||c.GetProperty("persistent").GetInt32() is <0 or >1||
                    c.GetProperty("groups").GetArrayLength() is <1 or >128)throw new ArgumentException("Unproved ordered source controller.");
                last=c.GetProperty("line").GetInt32();
            }
        }
        if(_states.Count!=4)throw new ArgumentException("Missing earlier root phase.");
    }
    public SourceActualNeutralFrame Enter(int facing,float position,int[] bank,int power=0,int previous=0)
    {
        var f=new SourceActualNeutralFrame(_owner,0,previous,0,0,0,facing,Bits(position),0,power,Array.AsReadOnly(bank.ToArray()));Validate(f);return f;
    }
    internal void Validate(SourceActualNeutralFrame f)
    {
        if(f.Owner!=_owner||f.State is not(0 or 20)||f.PreviousState<0||f.Time<0||f.Time>1000000||f.Facing is not(-1 or 1)||
            f.Variables is not {Count:60}||f.Variables[20]!=0||f.Variables.Any(x=>x is < -1000000 or >1000000)||f.Power is <0 or >3000||!SourceFloat32.Finite(f.PositionX)||
            !SourceFloat32.Finite(f.VelocityX)||Math.Abs(F(f.PositionX))>600||Math.Abs(F(f.VelocityX))>32||
            f.AirTime<0||f.AirTime>_walk.Duration(f.Animation))throw new ArgumentException("Unproved controlled actual neutral cursor.");
    }
    private SourceActualNeutralFrame Prepare(SourceActualNeutralFrame f,HashSet<string> input)
    {
        Validate(f);if(input.Any(x=>!_commands.Contains(x)))throw new ArgumentException("Unowned command observation.");
        bool back=input.Contains("holdback"),forward=input.Contains("holdfwd");
        if(back!=forward&&f.State!=20)return f with{State=20,PreviousState=f.State,Time=0};
        if(back==forward&&f.State==20)return f with{State=0,PreviousState=20,Time=0};
        return f;
    }
    public SourceActualNeutralStep Step(SourceActualNeutralPair pair,IEnumerable<string> p1Commands,IEnumerable<string> p2Commands)
    {
        if(pair.Frame<0||pair.Frame>=1000000)throw new ArgumentException("Unproved source frame.");
        var input1=p1Commands.ToHashSet(StringComparer.Ordinal);var input2=p2Commands.ToHashSet(StringComparer.Ordinal);
        var f1=Prepare(pair.P1,input1);var f2=Prepare(pair.P2,input2);
        if(F(f2.PositionX)-F(f1.PositionX)<80||f1.Facing!=1||f2.Facing!=-1)throw new ArgumentException("Source geometry outside no-contact domain.");
        // Native actionPrepare runs before global -3/-2/-1. Control
        // and movement state are already selected when these triggers read them.
        var random=new SourceRandomFrame(pair.Random);
        int sites=0,reads=0,writes=0,draws=0,animWrites=0,lastSite=0;
        SourceActualNeutralFrame Act(SourceActualNeutralFrame f,SourceActualNeutralFrame enemy,HashSet<string> input)
        {
            var bank=f.Variables.ToArray();f=f with{Variables=Array.AsReadOnly(bank)};
            object Eval(JsonElement e)
            {
                reads++;
                var kind=e.GetProperty("kind").GetString();var key=e.GetProperty("value").GetString();var a=e.GetProperty("args");
                object E(int i)=>Eval(a[i]);
                if(kind=="number")return float.Parse(key!,CultureInfo.InvariantCulture);
                if(kind=="string")return key!;
                if(kind=="opaque")throw new ArgumentException("Reached an unproved native trigger.");
                if(kind=="symbol")return key switch
                {
                    "stateno"=>(float)f.State,"prevstateno"=>(float)f.PreviousState,"time"=>(float)f.Time,
                    "anim"=>(float)f.Animation,"animtime"=>(float)(f.AirTime-_walk.Duration(f.Animation)),
                    "vel x"=>F(f.VelocityX),"pos y"=>0f,"alive" or "ctrl"=>1f,
                    "statetype" or "p2statetype"=>"S","movetype" or "p2movetype"=>"I",
                    "p2stateno"=>(float)enemy.State,"movehit" or "movecontact" or "projcontact7350" or "projhit"=>0f,
                    "roundstate"=>2f,"power"=>(float)f.Power,"facing"=>(float)f.Facing,
                    "random"=>Draw(),_=>throw new ArgumentException("Reached unsupported source symbol.")
                };
                float Draw(){draws++;return random.Next();}
                float Num(object v)=>v is float x?x:throw new ArgumentException("Expected numeric source value.");
                bool Bool(object v)=>Num(v)!=0;
                float Flag(bool v)=>v?1f:0f;
                if(kind=="redirect"&&a.GetArrayLength()==2&&a[0].GetProperty("kind").GetString()=="symbol"&&
                    a[0].GetProperty("value").GetString()=="enemynear"&&a[1].GetProperty("kind").GetString()=="symbol"&&
                    a[1].GetProperty("value").GetString()=="facing")
                    return (float)enemy.Facing;
                if(kind=="call")
                {
                    if(key=="var"){float s=Num(E(0));if(s!=MathF.Truncate(s)||s<0||s>=60)throw new ArgumentException("Unowned variable.");return (float)f.Variables[(int)s];}
                    if(key=="numexplod"){_=Num(E(0));return 0f;}
                    if(key=="abs")return MathF.Abs(Num(E(0)));
                    throw new ArgumentException("Reached unsupported source call.");
                }
                if(kind=="unary")return key switch{"!"=>Flag(!Bool(E(0))),"-"=>-Num(E(0)),"+"=>Num(E(0)),_=>throw new ArgumentException("Unproved source unary.")};
                if(kind is "binary" or "group")
                {
                    if(a[0].GetProperty("kind").GetString()=="symbol"&&a[0].GetProperty("value").GetString()=="command"&&
                        key is "=" or "!="&&a[1].GetProperty("kind").GetString()=="string")
                        return Flag(input.Contains(a[1].GetProperty("value").GetString()!)==(key=="="));
                    // Native CNS c.block uses eager boolean operators. Only
                    // separate trigger fields and groups short-circuit.
                    var x=E(0);var y=E(1);
                    if(key=="&&")return Flag(Bool(x)&Bool(y));if(key=="||")return Flag(Bool(x)|Bool(y));
                    if(key=="="||key=="!=")return Flag(Equals(x,y)==(key=="="));
                    float l=Num(x),r=Num(y);
                    return key switch{"<"=>Flag(l<r),">"=>Flag(l>r),"<="=>Flag(l<=r),">="=>Flag(l>=r),
                        "%"=>r!=0&&l==MathF.Truncate(l)&&r==MathF.Truncate(r)?l%r:throw new ArgumentException("Unproved modulo."),
                        "+"=>l+r,"-"=>l-r,"*"=>l*r,_=>throw new ArgumentException("Reached unsupported source arithmetic.")};
                }
                if(kind=="interval")
                {
                    float v=Num(E(0)),lo=Num(E(1)),hi=Num(E(2));
                    if(key is not("=[]" or "=[)" or "=(]" or "=()" or "!=[]" or "!=[)" or "!=(]" or "!=()"))throw new ArgumentException("Unproved interval.");
                    bool within=(key!.Contains('[')?v>=lo:v>lo)&&(key.Contains(']')?v<=hi:v<hi);
                    return Flag(key.StartsWith('!')?!within:within);
                }
                throw new ArgumentException($"Reached unsupported source expression {kind}/{key} site {lastSite}.");
            }
            bool All(JsonElement es){foreach(var e in es.EnumerateArray()){if(Eval(e) is not float v)throw new ArgumentException("Nonboolean source trigger.");if(v==0)return false;}return true;}
            void Run(int state)
            {
                foreach(var c in _states[state].EnumerateArray())
                {
                    sites++;lastSite=c.GetProperty("line").GetInt32();
                    if(!All(c.GetProperty("all"))||!c.GetProperty("groups").EnumerateArray().Any(All))continue;
                    if(c.GetProperty("persistent").GetInt32()!=1||c.GetProperty("ignoreHitPause").GetBoolean())throw new ArgumentException("Reached excluded controller modifier.");
                    var kind=c.GetProperty("kind").GetString();var effect=c.GetProperty("effect");
                    if(effect.ValueKind!=JsonValueKind.Object)throw new ArgumentException("Reached unlinked source controller.");
                    switch(kind)
                    {
                        case "varset":
                            int slot=effect.GetProperty("slot").GetInt32();if(slot is <0 or >=60)throw new ArgumentException("Invalid source var slot.");
                            bank[slot]=effect.GetProperty("value").GetInt32();writes++;
                            if(f.Variables[20]!=0)throw new ArgumentException("AI entry outside actual human neutral scope.");break;
                        case "changeanim":
                            int a=effect.GetProperty("value").GetInt32();_= _walk.Duration(a);
                            f=f with{Animation=a,AirTime=0};animWrites++;break;
                        case "velset":
                            foreach(var v in effect.EnumerateObject())
                            {if(v.Value.GetInt32()!=0||v.Name is not("x" or "y"))throw new ArgumentException("Unproved authored velocity.");
                             if(v.Name=="x")f=f with{VelocityX=0};}
                            break;
                        case "changestate":
                            throw new ArgumentException("Reached unlinked source state transfer.");
                        default:throw new ArgumentException("Reached unlinked source controller.");
                    }
                }
            }
            Run(-3);Run(-2);Run(-1);
            if(f.State==0)Run(0);
            else
            {
                var w=_walk.Execute(new(f.Time,f.Animation,f.AirTime-_walk.Duration(f.Animation),f.VelocityX,true),
                    input.Contains("holdback"),input.Contains("holdfwd"));
                if(w.Animation!=f.Animation)animWrites++;
                f=f with{Animation=w.Animation,AirTime=w.AnimTime+_walk.Duration(w.Animation),VelocityX=w.VelocityX};
            }
            var motion=_walk.AdvanceStandPhysics(new(f.Time,f.Animation,f.AirTime-_walk.Duration(f.Animation),f.VelocityX,true),Bits(1));
            int clock=f.AirTime>=_walk.Duration(f.Animation)?_walk.LoopStartTick(f.Animation)??0:f.AirTime;
            var world=f.Facing==1?motion.LocalDisplacementX:SourceFloat32.Negate(motion.LocalDisplacementX);
            f=f with{Time=checked(f.Time+1),AirTime=clock+1,PositionX=SourceFloat32.Add(f.PositionX,world),VelocityX=motion.VelocityAfterX};
            Validate(f);return f;
        }
        var a=Act(f1,f2,input1);var b=Act(f2,a,input2);
        if(F(b.PositionX)-F(a.PositionX)<80)throw new ArgumentException("Source movement reaches unlinked contact domain.");
        return new(new(a,b,random.State,pair.Frame+1),sites,reads,writes,draws,
            (f1.State!=pair.P1.State?1:0)+(f2.State!=pair.P2.State?1:0),animWrites);
    }
}
