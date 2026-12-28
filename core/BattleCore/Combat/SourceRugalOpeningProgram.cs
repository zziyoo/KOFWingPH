using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
namespace NewKOF.BattleCore.Combat;

public sealed record SourceRugalAiSwitch(int InstanceId,int Time,int Var59);
public sealed record SourceRugalOpeningCursor(int State,int Time,int Animation,int AirTime,int PreviousState,bool Control,bool Intro,int RootVisits);
public sealed record SourceRugalIntroRequest(int State,int Site,string Kind,string Value);
public sealed record SourceRugalIntroPause(int RequestedAt,int Time,int MoveTime,int Remaining);
public sealed record SourceRugalOpeningFrame(SourceRugalPrefixFrame Global,SourceRugalOpeningCursor Cursor,int Palette,int Origin)
{
    // Explicit opt-in ledger for the single owner's authored Pause only;
    // no peer, screenpack, or actual presentation clock is claimed.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceRugalIntroPause? SpecialPause{get;init;}
}
public sealed record SourceRugalOpeningStep(SourceRugalOpeningFrame After,IReadOnlyList<SourceRugalIntroRequest> Requests,int SwitchVisits);
/// <summary>Actual first-round ordinary intro, with externally observed
/// round phase. An explicit special scheduler observes the sole owner of 192 Pause.</summary>
public sealed class SourceRugalOpeningProgram
{
    internal const string Digest="c787c965fc56fcf0d1d45e1bcbfbe64330ce20339eebbaf626707da16adac1bc";
    private readonly Dictionary<int,JsonElement> _states;
    private readonly Dictionary<int,int> _duration;
    private readonly Dictionary<int,int[]> _airDurations;
    private readonly SourceRugalGlobalPrefix _global;
    private readonly SourceDynamicHelperIds _ids;
    private readonly SourceOwnedCommonMotionProgram _motion;
    private SourceRugalOpeningProgram(JsonElement d,SourceRugalGlobalPrefix g,SourceDynamicHelperIds ids,SourceOwnedCommonMotionProgram motion)
    {
        _states=d.GetProperty("states").EnumerateArray().ToDictionary(x=>x.GetProperty("state").GetInt32(),x=>x.Clone());
        _duration=d.GetProperty("animations").EnumerateArray().Where(x=>x.GetProperty("action").GetInt32()!=9999)
            .ToDictionary(x=>x.GetProperty("action").GetInt32(),x=>x.GetProperty("durations").EnumerateArray().Sum(v=>v.GetInt32()));
        _airDurations=d.GetProperty("animations").EnumerateArray().Where(x=>x.GetProperty("action").GetInt32()!=9999)
            .ToDictionary(x=>x.GetProperty("action").GetInt32(),x=>x.GetProperty("durations").EnumerateArray().Select(v=>v.GetInt32()).ToArray());
        _global=g;_ids=ids;_motion=motion;
    }
    public static SourceRugalOpeningProgram Parse(byte[] opening,byte[] global,byte[] slice,byte[] identities,byte[] motion)
    {
        if(Convert.ToHexString(SHA256.HashData(opening)).ToLowerInvariant()!=Digest||
           Convert.ToHexString(SHA256.HashData(global)).ToLowerInvariant()!="1c4c9fb6ca80da3390e0fb3dbdf7a238f358ce26489a04c398a51cb33f857780")
            throw new ArgumentException("Unproved opening product.");
        var m=SourceOwnedCommonMotionProgram.Parse(motion);
        if(m.Owner!="Rugal2002")throw new ArgumentException("Foreign opening return body.");
        using var d=JsonDocument.Parse(opening);
        return new(d.RootElement,SourceRugalGlobalPrefix.Parse(global,slice,identities),SourceDynamicHelperIds.Parse(identities),m);
    }
    public SourceRugalOpeningFrame Start(int seat,bool mirror,int palette,int seed,int origin=0)
    {
        if(seat is not(0 or 1)||palette is <1 or >11||origin is <0 or >990000)throw new ArgumentException("Unproved opening entry.");
        return new(_global.Start(seat,100+seat,101-seat,mirror?"RUGAL":"Krizalid",mirror?"fxm508":"Nyankoro",seed),
            new(5900,0,0,0,0,false,false,0),palette,origin);
    }
    public SourceRugalOpeningFrame StartSpecial(int seat,bool mirror,int palette,int seed,int origin=0)
    {
        if(palette is not(1 or 2 or 7 or 8))throw new ArgumentException("Unproved special intro palette.");
        return Start(seat,mirror,palette,seed,origin) with{SpecialPause=new(-1,0,0,0)};
    }
    public SourceRugalOpeningStep Step(SourceRugalOpeningFrame f,int phase,string? rootCommand=null,string? childCommand=null)
    {
        int n=f.Global.Command.Frame;
        bool special=f.SpecialPause!=null;int intro=special?192:191;
        if(special&&(f.Palette is not(1 or 2 or 7 or 8)||
             f.SpecialPause!=(n==0?new SourceRugalIntroPause(-1,0,0,0):new SourceRugalIntroPause(0,120,120,Math.Max(0,121-n)))))
            throw new ArgumentException("Unproved special opening pause ledger.");
        bool valid(string? command)=>command is null or "fwd" or "back" or "up" or "down" or "x" or "y" or "a" or "b" or "c" or "z" or "start";
        if(phase is <0 or >2||phase<f.Global.Phase||n>=500||!valid(rootCommand)||!valid(childCommand)||
           n==0&&phase!=0||phase==2&&f.Cursor.State!=0||
           phase!=2&&(rootCommand!=null||childCommand!=null)||f.Cursor.State!=5900&&f.Cursor.State!=intro&&f.Cursor.State!=0||
           f.Cursor.Time<0||f.Cursor.Time>n||f.Cursor.AirTime<0||
           f.Cursor.State==5900&&(n!=0||f.Cursor.Time!=0)||f.Cursor.State==intro&&(f.Cursor.Animation!=intro||f.Cursor.Time!=f.Cursor.AirTime||f.Cursor.Time!=n||f.Cursor.Time>_duration[intro])||
           f.Cursor.State==0&&(f.Cursor.Animation!=0||f.Cursor.PreviousState!=intro||f.Cursor.Time!=n-_duration[intro]||
               f.Cursor.AirTime!=((f.Cursor.Time-1)%_motion.Duration(0))+1))
            throw new ArgumentException("Unproved opening cursor or screenpack observation.");
        var pass=new Pass(this,f,phase,rootCommand,childCommand);
        var input=new SourceCommandSliceInput(phase,false,phase==2,"S",f.Palette,0,0,rootCommand is null?[]:[rootCommand]);
        var geometry=new SourceRugalQuietGeometry(200,0,f.Origin+n,f.Cursor.Time,f.Cursor.PreviousState);
        var g=_global.StepOpening(f.Global,input,f.Cursor.State,geometry,pass);
        return new(f with{Global=g,Cursor=pass.Cursor,SpecialPause=pass.Pause},Array.AsReadOnly(pass.Requests.ToArray()),pass.SwitchVisits);
    }
    internal sealed class Pass(SourceRugalOpeningProgram owner,SourceRugalOpeningFrame start,int phase,string? rootCommand,string? childCommand)
    {
        internal SourceRugalOpeningCursor Cursor=start.Cursor;
        internal bool Special=>start.SpecialPause!=null;
        internal SourceRugalIntroPause? Pause=start.SpecialPause is {} p
            ?p with{Remaining=Math.Max(0,p.Remaining-1)}:null;
        internal List<SourceRugalIntroRequest> Requests=[];
        internal int SwitchVisits;
        private int[]? _bank;
        private uint[]? _fl;
        private SourceCommandSliceFrame? _frame;
        private int _switchBank;
        private bool _switchScope;
        internal SourceCommandSliceFrame RunRoot(SourceCommandSliceFrame f,int[] bank,uint[] fl)
        {
            _bank=bank;_fl=fl;_frame=f;
            Cursor=Cursor with{Control=phase==2,Intro=false,RootVisits=0};
            for(int transfers=0;transfers<5;transfers++)
            {
                if(Cursor.State==0)
                {
                    var m=new SourceOwnedMotionFrame("Rugal2002",0,Cursor.Time,Cursor.Animation,Cursor.AirTime,1,0,0,bank[10],bank[30]);
                    var step=Cursor.Animation==191?owner._motion.ReturnFromRugalIntro(m):Cursor.Animation==192&&Special?owner._motion.ReturnFromRugalSpecialIntro(m):owner._motion.StepPrepared(m,0);
                    if(step.ImmunityTicks!=0)Requests.Add(new(0,0,"nothitby","SCA"));
                    Cursor=Cursor with{Time=step.After.Time,Animation=step.After.Animation,AirTime=step.After.AirTime};
                    return _frame! with{Var27=bank[27]==0?null:bank[27],Parent12=null};
                }
                var state=owner._states[Cursor.State];
                bool changed=false;int site=0;
                foreach(var c in state.GetProperty("controllers").EnumerateArray())
                {
                    int index=site++;Cursor=Cursor with{RootVisits=Cursor.RootVisits+1};
                    if(!Fires(c))continue;
                    var p=c.GetProperty("params");
                    string P(string k)=>p.GetProperty(k).GetString()!;
                    int N(string k)=>int.Parse(P(k),CultureInfo.InvariantCulture);
                    int prior=Cursor.State;
                    switch(c.GetProperty("kind").GetString())
                    {
                        case "nothitby":Requests.Add(new(prior,index,"nothitby",P("value")));break;
                        case "varrangeset":
                            if(p.TryGetProperty("value",out var v)&&v.GetString()=="0")Array.Clear(bank);
                            else if(p.TryGetProperty("fvalue",out var fv)&&fv.GetString()=="0")Array.Clear(fl);
                            else throw new ArgumentException("Foreign opening reset.");break;
                        case "changestate":
                            int target=N("value");
                            if(target==192&&!Special)throw new ArgumentException("Unlinked special intro Pause.");
                            if(target is not(190 or 191 or 0 or 192)||target==191&&Special)throw new ArgumentException("Foreign opening target.");
                            Cursor=Cursor with{State=target,PreviousState=prior,Time=0,Control=false};
                            if(owner._states.TryGetValue(target,out var row)&&row.GetProperty("header").TryGetProperty("anim",out var anim))
                                Cursor=Cursor with{Animation=int.Parse(anim.GetString()!,CultureInfo.InvariantCulture),AirTime=0};
                            changed=true;break;
                        case "assertspecial":
                            if(P("flag").ToLowerInvariant()!="intro")throw new ArgumentException("Foreign intro flag.");
                            Cursor=Cursor with{Intro=true};break;
                        case "helper":
                            if(prior!=(Special?192:191)||N("stateno")!=20000||P("id")!="var(27)"||_frame!.AiSwitch!=null)
                                throw new ArgumentException("Foreign AI helper creation.");
                            var born=owner._ids.Birth(_frame.Pool,f.Seat,f.RootId,Special?13:12,prior,bank[27],f.Frame);
                            _frame=_frame with{Pool=born.After,AiSwitch=new(born.Instance.InstanceId,0,0)};
                            Requests.Add(new(prior,index,"helper",born.Instance.SourceId.ToString(CultureInfo.InvariantCulture)));break;
                        case "pause":
                            if(!Special||prior!=192||Cursor.Time!=0||f.Frame!=0||Pause is not {RequestedAt:-1}||N("time")!=120||N("movetime")!=120)
                                throw new ArgumentException("Unproved special pause request.");
                            Pause=new(f.Frame,N("time"),N("movetime"),N("time"));
                            Requests.Add(new(prior,index,"pause",P("time")+","+P("movetime")));break;
                        case "explod":Requests.Add(new(prior,index,"explod",P("anim")));break;
                        case "playsnd":Requests.Add(new(prior,index,"playsnd",P("value")));break;
                        default:throw new ArgumentException("Unproved intro effect.");
                    }
                    if(changed)break;
                }
                if(changed)continue;
                int air=Cursor.AirTime+1;
                if(Cursor.Animation is 191 or 192&&air>owner._duration[Cursor.Animation])throw new ArgumentException("Unproved intro animation end.");
                Cursor=Cursor with{Time=Cursor.Time+1,AirTime=air};
                return _frame! with{Var27=bank[27]==0?null:bank[27],Parent12=null};
            }
            throw new ArgumentException("Unproved nested opening transfer.");
        }
        internal SourceCommandSliceFrame RunSwitch(SourceCommandSliceFrame f)
        {
            if(f.AiSwitch is not {} helper)return f;
            _frame=f;_switchScope=true;_switchBank=helper.Var59;
            
            foreach(var c in owner._states[20000].GetProperty("controllers").EnumerateArray())
            {
                SwitchVisits++;
                if(!Fires(c))continue;
                var p=c.GetProperty("params");
                switch(c.GetProperty("kind").GetString())
                {
                    case "varset":
                        _switchBank=int.Parse(p.GetProperty("var(59)").GetString()!,CultureInfo.InvariantCulture);break;
                    case "destroyself":
                        return f with{Pool=owner._ids.Retire(f.Pool,f.Seat,helper.InstanceId,f.Frame),AiSwitch=null};
                    default:throw new ArgumentException("Unproved AI helper effect.");
                }
            }
            return f with{AiSwitch=helper with{Time=helper.Time+1,Var59=_switchBank}};
        }
        private bool Fires(JsonElement row)=>All(row.GetProperty("all"))&&row.GetProperty("groups").EnumerateArray().Any(All);
        private bool All(JsonElement es)=>es.EnumerateArray().All(e=>Num(Eval(e,false))!=0);
        private static int Num(object v)=>v is int n?n:throw new ArgumentException("Unproved intro integer.");
        private static int Flag(bool b)=>b?1:0;
        private object Eval(JsonElement e,bool root)
        {
            var k=e.GetProperty("kind").GetString();var v=e.GetProperty("value").GetString();var a=e.GetProperty("args");
            object E(int n)=>Eval(a[n],root);
            if(k=="number")return int.Parse(v!,CultureInfo.InvariantCulture);
            if(k=="string")return v!;
            if(k=="symbol")return v switch
            {
                "time"=>Cursor.Time,"animtime"=>Cursor.AirTime-owner._duration[Cursor.Animation],"roundno"=>1,"roundsexisted"=>0,
                "palno"=>start.Palette,"numenemy"=>1,"numpartner"=>0,"ishelper"=>Flag(_switchScope&&!root),
                "command"=>(root||!_switchScope?rootCommand:childCommand)??"",
                _=>throw new ArgumentException("Unproved intro symbol: "+v)
            };
            if(k=="redirect"&&a[0].GetProperty("value").GetString()=="root")return Eval(a[1],true);
            if(k=="call")
            {
                if(v=="var")return _switchScope&&!root?Num(E(0))==59?_switchBank:throw new ArgumentException("Unknown helper bank."):_bank![Num(E(0))];
                if(v=="numhelper")return owner._ids.Count(_frame!.Pool,_frame.Seat,Num(E(0)));
            }
            if(k=="unary"&&v=="!")return Flag(Num(E(0))==0);
            if(k=="unary"&&v=="-")return -Num(E(0));
            if(k=="interval")
            {
                int x=Num(E(0)),lo=Num(E(1)),hi=Num(E(2));bool yes=(v!.Contains('[')?x>=lo:x>lo)&&(v.Contains(']')?x<=hi:x<hi);
                return Flag(v.StartsWith('!')?!yes:yes);
            }
            if(k=="legacy-animelem"&&Special&&!_switchScope&&Cursor.Animation==192&&v=="=")
            {
                int element=Num(E(0)),offset=Num(E(1));var durations=owner._airDurations[Cursor.Animation];
                if(element<1||element>durations.Length)throw new ArgumentException("Unproved intro element.");
                int startTick=durations.Take(element-1).Sum();
                return Flag(Cursor.AirTime-startTick==offset);
            }
            if(k=="binary")
            {
                var l=E(0);var r=E(1);
                return v switch{"="=>Flag(Equals(l,r)),"!="=>Flag(!Equals(l,r)),"&&"=>Flag(Num(l)!=0&Num(r)!=0),"||"=>Flag(Num(l)!=0|Num(r)!=0),
                    _=>throw new ArgumentException("Unproved intro operator.")};
            }
            throw new ArgumentException("Unproved intro expression.");
        }
    }
}
