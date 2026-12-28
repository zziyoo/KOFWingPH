using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceRugalNormalSetFrame(InputBits Raw,float BodyGap,int OriginalState,int State,int Time,int AirTime,
    int Facing,int Var50,SourceRandomState Random,bool GeometryProven,bool Returned,int Position);
public sealed record SourceRugalNormalSetHit(int Site,int Damage,int SoundGroup,int SoundSample,int HitPower,int GuardPower,
    int GivePower,int GiveGuardPower,string Attribute,string GroundType,string AnimationType,string HitFlag,string GuardFlag);
public sealed record SourceRugalNormalSetStep(SourceRugalNormalSetFrame After,IReadOnlyList<SourceRugalNormalSetHit> HitDefs,
    IReadOnlyList<SourceRugalSoundReceipt> Sounds,int PositionDelta,int Visits);

/// <summary>Exact source normal entry and positive-body controller requests.
/// A return is a ChangeState request, not execution of the successor.
/// No opponent, collision, payment, cancellation, full negative scheduler or host admission.</summary>
public sealed class SourceRugalNormalSetProgram
{
    internal const string Digest="6c4713409ba94e293a6bc39b2b87cf51d7d3c283d1b843f6a411a8529d71a37d";
    private sealed record Body(int State,int[] Durations,JsonElement Controllers,bool GeometryProven)
    {
        internal int Duration=>Durations.Sum();
    }
    private readonly Dictionary<int,Body> _bodies;
    private readonly JsonElement[] _routes;
    private readonly Dictionary<int,long[]> _drawPrefix=new();
    private readonly Dictionary<int,int[]> _positionPrefix=new();
    private SourceRugalNormalSetProgram(JsonElement d)
    {
        _routes=d.GetProperty("routes").EnumerateArray().Select(q=>q.Clone()).ToArray();
        _bodies=d.GetProperty("states").EnumerateArray().Select(q=>new Body(q.GetProperty("state").GetInt32(),
            q.GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray(),
            q.GetProperty("controllers").Clone(),q.GetProperty("geometryGap").ValueKind==JsonValueKind.Null)).ToDictionary(x=>x.State);
        // The explicit fixture has no state-changing inputs after entry.
        // Count every evaluated source random operand, including failed
        // voice conditions; evaluate the controller AST, not a guessed total.
        foreach(var b in _bodies.Values)
        {
            var raw=RawFor(b.State);
            var c=new SourceRugalNormalSetFrame(raw,23,b.State,b.State,0,0,1,100,
                SourceRandomState.Begin(1),b.GeometryProven,false,0);
            var prefix=new long[b.Duration+2];var position=new int[b.Duration+2];
            for(int n=0;n<=b.Duration;n++)
            {
                c=Execute(c,b).After;
                prefix[n+1]=c.Random.Draws;position[n+1]=c.Position;
            }
            if(!c.Returned)throw new ArgumentException("Source body did not issue terminal ChangeState.");
            _drawPrefix.Add(b.State,prefix);_positionPrefix.Add(b.State,position);
        }
    }
    public static SourceRugalNormalSetProgram Parse(byte[] product)
    {
        if(Convert.ToHexString(SHA256.HashData(product)).ToLowerInvariant()!=Digest)
            throw new ArgumentException("Unproved Rugal normal-set source product.");
        using var d=JsonDocument.Parse(product);
        return new(d.RootElement);
    }
    private static InputBits RawFor(int state)
    {
        var button=state switch{200 or 205 or 400=>InputBits.LightPunch,210 or 215 or 410=>InputBits.HeavyPunch,
            220 or 225 or 420=>InputBits.LightKick,230 or 235 or 430=>InputBits.HeavyKick,_=>throw new ArgumentException("Unknown normal source.")};
        return state>=400?button|InputBits.Down:button;
    }
    private static HashSet<string> Commands(InputBits raw)
    {
        var button=(raw&~InputBits.Down) switch
        {
            InputBits.LightPunch=>"x",InputBits.HeavyPunch=>"y",InputBits.LightKick=>"a",InputBits.HeavyKick=>"b",
            _=>throw new ArgumentException("Unproved simultaneous or non-normal source input.")
        };
        HashSet<string> commands=new(StringComparer.OrdinalIgnoreCase){button,"hold"+button};
        if((raw&InputBits.Down)!=0){commands.Add("down");commands.Add("holddown");}
        return commands;
    }
    private Body Select(InputBits raw,float gap)
    {
        if(!float.IsFinite(gap)||gap is <-120 or >400)throw new ArgumentException("Unproved body distance.");
        var commands=Commands(raw);
        bool crouch=commands.Contains("holddown");
        var c=new EvalContext(commands,crouch?"C":"S",crouch?11:0,gap,0,0,Array.Empty<int>(),true,100,null);
        foreach(var r in _routes)
            if(c.Fires(r.GetProperty("controller")))
                return _bodies[r.GetProperty("state").GetInt32()];
        throw new ArgumentException("No admitted original normal entry.");
    }
    public SourceRugalNormalSetFrame Start(InputBits raw,float bodyGap,int facing,int seed,int scale)
    {
        if(facing is not(-1 or 1)||seed is <=0 or >=int.MaxValue||scale is <95 or >105)
            throw new ArgumentException("Unproved normal-set entry facts.");
        var b=Select(raw,bodyGap);
        return new(raw,bodyGap,b.State,b.State,0,0,facing,scale,SourceRandomState.Begin(seed),b.GeometryProven,false,0);
    }
    /// <summary>Prepare an original body for the scheduler's shared stream.
    /// The given cursor is before this tick's three quiet prefix draws.</summary>
    public SourceRugalNormalSetFrame StartScheduled(InputBits raw,float bodyGap,int facing,SourceRandomState prior)
    {
        prior.Validate();
        var f=Start(raw,bodyGap,facing,prior.InitialSeed,100);
        return f with{Random=prior};
    }
    public SourceRugalNormalSetStep Step(SourceRugalNormalSetFrame f)
    {
        var b=ValidateBody(f);
        if(f.Random.Draws!=_drawPrefix[b.State][f.Time])
            throw new ArgumentException("Unproved isolated normal RNG.");
        return Execute(f,b);
    }
    /// <summary>Shared positive phase after exactly three quiet negative draws.
    /// Caller must obtain the bank scale and prefix stream from actual scheduler;
    /// this function does not execute or claim the prefix.</summary>
    public SourceRugalNormalSetStep StepScheduled(SourceRugalNormalSetFrame f,SourceRandomState prefix,int scale)
        =>StepScheduled(f,prefix,scale,1f);
    internal SourceRugalNormalSetStep StepScheduled(SourceRugalNormalSetFrame f,SourceRandomState prefix,int scale,float damageFactor)
    {
        var b=ValidateBody(f);
        if(damageFactor!=1f&&damageFactor!=.5f&&damageFactor!=1f/3f||scale is <95 or >105||prefix.InitialSeed!=f.Random.InitialSeed||
           prefix.Draws!=checked(f.Random.Draws+3)||f.Random.Draws<_drawPrefix[b.State][f.Time])
            throw new ArgumentException("Unproved normal shared-stream advance.");
        prefix.Validate();
        return Execute(f with{Random=prefix,Var50=scale},b,damageFactor);
    }
    internal int DurationFor(int state)=>_bodies.TryGetValue(state,out var b)?b.Duration:throw new ArgumentException("Unproved normal duration.");
    internal long PositiveDraws(int state,int time)
    {
        if(!_drawPrefix.TryGetValue(state,out var prefix)||time<0||time>=prefix.Length)throw new ArgumentException("Unproved positive draw cursor.");
        return prefix[time];
    }
    private Body ValidateBody(SourceRugalNormalSetFrame f)
    {
        var b=Select(f.Raw,f.BodyGap);
        if(f.Returned||f.State!=b.State||f.OriginalState!=b.State||f.GeometryProven!=b.GeometryProven||f.Facing is not(-1 or 1)||
           f.Var50 is <95 or >105||f.Time<0||f.Time>b.Duration||f.AirTime!=f.Time||f.Random.InitialSeed is <=0 or >=int.MaxValue||
           f.Position!=_positionPrefix[b.State][f.Time]*f.Facing)
            throw new ArgumentException("Unproved normal-set source body cursor.");
        f.Random.Validate();
        return b;
    }
    private static int Number(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
    private static SourceRugalNormalSetStep Execute(SourceRugalNormalSetFrame f,Body b,float damageFactor=1f)
    {
        var random=new SourceRandomFrame(f.Random);
        var c=new EvalContext(Commands(f.Raw),b.State>=400?"C":"S",b.State,f.BodyGap,f.Time,f.AirTime,b.Durations,false,f.Var50,random,damageFactor);
        List<SourceRugalNormalSetHit> hits=[];List<SourceRugalSoundReceipt> sounds=[];
        int visited=0,delta=0,returnState=-1;
        foreach(var row in b.Controllers.EnumerateArray())
        {
            int site=visited++;
            if(!c.Fires(row))continue;
            var p=row.GetProperty("params");string P(string n)=>p.GetProperty(n).GetString()!;
            switch(row.GetProperty("kind").GetString())
            {
                case "playsnd":
                    string[] value=P("value").Split(',');
                    sounds.Add(new(Number(value[0][1..]),Number(value[1])));break;
                case "hitdef":
                    var g=row.GetProperty("getPowerExpr");var v=row.GetProperty("givePowerExpr");
                    hits.Add(new(site,EvalContext.Int(c.Eval(row.GetProperty("damageExpr"))),
                        row.GetProperty("hitSoundGroup").GetInt32(),EvalContext.Int(c.Eval(row.GetProperty("hitSoundSample"))),
                        EvalContext.Int(c.Eval(g[0])),EvalContext.Int(c.Eval(g[1])),EvalContext.Int(c.Eval(v[0])),EvalContext.Int(c.Eval(v[1])),
                        P("attr"),P("ground.type"),P("animtype"),P("hitflag"),P("guardflag")));break;
                case "posadd":
                    if(b.State!=210)throw new ArgumentException("Unexpected authored movement.");
                    delta=checked(delta+Number(P("x"))*f.Facing);break;
                case "changestate":
                    returnState=Number(P("value"));
                    if(returnState!=(b.State>=400?11:0)||P("ctrl")!="1")
                        throw new ArgumentException("Unproved normal return request.");
                    break;
                default:throw new ArgumentException("Unproved normal-set positive controller.");
            }
            if(returnState>=0)break;
        }
        if((returnState>=0)!=(f.Time==b.Duration))throw new ArgumentException("Unproved terminal body clock.");
        var after=f with{State=returnState<0?f.State:returnState,Time=returnState<0?f.Time+1:0,
            AirTime=returnState<0?f.AirTime+1:0,Random=random.State,Returned=returnState>=0,Position=checked(f.Position+delta)};
        return new(after,hits.AsReadOnly(),sounds.AsReadOnly(),delta,visited);
    }
    private sealed class EvalContext(HashSet<string> commands,string posture,int state,float gap,int time,int air,int[] durations,
        bool control,int scale,SourceRandomFrame? random,float damageFactor=1f)
    {
        internal static float Num(object x)=>x switch{int n=>n,float v=>v,_=>throw new ArgumentException("Expected source number.")};
        internal static int Int(object x)=>x is int n?n:checked((int)Num(x));
        static int Flag(bool b)=>b?1:0;
        static bool Truth(object x)=>Num(x)!=0;
        internal bool Fires(JsonElement row)=>All(row.GetProperty("all"))&&row.GetProperty("groups").EnumerateArray().Any(All);
        private bool All(JsonElement arr)=>arr.EnumerateArray().All(e=>Truth(Eval(e)));
        internal object Eval(JsonElement e)
        {
            string kind=e.GetProperty("kind").GetString()!,key=e.GetProperty("value").GetString()!;
            var a=e.GetProperty("args");object E(int n)=>Eval(a[n]);
            if(kind=="number")return key.Contains('.')?(object)float.Parse(key,CultureInfo.InvariantCulture):Number(key);
            if(kind=="string")return key;
            if(kind=="symbol")return key switch
            {
                "command"=>commands,"statetype"=>posture,"stateno"=>state,"p2bodydist x"=>gap,"ctrl"=>Flag(control),
                "time"=>time,"animtime"=>air-durations.Sum(),"movecontact"=>0,
                "random" when random!=null=>random.Next(),_=>throw new ArgumentException("Unproved normal-set symbol "+key)
            };
            if(kind=="call")
            {
                if(key=="var")return Int(E(0)) switch{9 or 52 or 59=>0,50=>scale,_=>throw new ArgumentException("Unproved normal-set variable.")};
                if(key=="fvar")return Int(E(0)) switch{10=>1f,20=>damageFactor,35=>100f,_=>throw new ArgumentException("Unproved normal-set float variable.")};
                if(key=="ceil")return checked((int)MathF.Ceiling(Num(E(0))));
                if(key=="ifelse"){var condition=E(0);var yes=E(1);var no=E(2);return Truth(condition)?yes:no;}
            }
            if(kind=="unary"&&key=="!")return Flag(!Truth(E(0)));
            if(kind=="interval")
            {
                float n=Num(E(0)),lo=Num(E(1)),hi=Num(E(2));
                bool inside=(key.Contains('[')?n>=lo:n>lo)&&(key.Contains(']')?n<=hi:n<hi);
                return Flag(key.StartsWith('!')?!inside:inside);
            }
            if(kind=="legacy-animelem")
            {
                int element=Int(E(0)),offset=Int(E(1));
                if(element<1||element>durations.Length)throw new ArgumentException("Unproved normal-set AIR operand.");
                int t=air-durations.Take(element-1).Sum();
                return Flag(key switch{"="=>t==offset,">"=>t>offset,"<"=>t<offset,_=>throw new ArgumentException("Foreign element comparator.")});
            }
            if(kind=="binary")
            {
                var x=E(0);var y=E(1);
                bool Equal()=>x is HashSet<string> set&&y is string cmd?set.Contains(cmd):
                    x is string xs&&y is string ys?StringComparer.OrdinalIgnoreCase.Equals(xs,ys):
                    x is string||y is string?false:Num(x)==Num(y);
                if(key=="="||key=="!=")return Flag(Equal()==(key=="="));
                if(key=="&&")return Flag(Truth(x)&Truth(y));
                if(key=="||")return Flag(Truth(x)|Truth(y));
                float l=Num(x),r=Num(y);
                if(key=="<")return Flag(l<r);if(key==">")return Flag(l>r);if(key=="<=")return Flag(l<=r);if(key==">=")return Flag(l>=r);
                if(x is int n&&y is int m)return key switch{"+"=>checked(n+m),"-"=>checked(n-m),"*"=>checked(n*m),
                    "/" when m!=0=>n/m,"%" when m!=0=>n%m,_=>throw new ArgumentException("Foreign integer operator.")};
                float z=key switch{"+"=>l+r,"-"=>l-r,"*"=>l*r,"/" when r!=0=>l/r,_=>throw new ArgumentException("Foreign float operator.")};
                if(!float.IsFinite(z))throw new ArgumentException("Nonfinite normal-set expression.");return z;
            }
            throw new ArgumentException("Unproved normal-set expression "+kind+"/"+key);
        }
    }
}
