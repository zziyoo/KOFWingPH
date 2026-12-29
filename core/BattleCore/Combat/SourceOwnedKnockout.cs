using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Owner-authored lethal reaction to the peer's standing normal.
/// The scheduler supplies globals, life and power, KO voice and round clock.
/// Controller persistence and the landing effect can both be reconstructed
/// from the original contact and the active tick.</summary>
internal sealed partial class SourceOwnedKnockout
{
    internal const string Digest="3609E86545ABDE70CD58527E5B13BDE499A4868E371D9E3765AF238145C7E0E8";
    internal string ArchiveSha256 {get;}
    internal string AttackerArchiveSha256 {get;}
    internal (int Group,int Sample) KoSound {get;}
    // char.go sets fallflag on lethal contact, selecting the peer normal's
    // RA_Back before either root's next negative-state pass.
    internal const int FallAnimType=3;
    internal uint FallDefense {get;}
    internal uint LaunchX {get;}
    internal uint LaunchY {get;}
    internal uint FallY {get;}
    internal uint YAccel {get;}

    private readonly int _pause,_shake,_hitTime,_adjust,_damage,_volume;
    private readonly uint _rawX;
    private readonly Dictionary<int,int[]> _tracks=new();
    private readonly Dictionary<int,Body> _bodies=new();
    private delegate float Expression(Runner m);
    private sealed record Body(string Type,bool Reset,Site[] Sites);
    private sealed record Site(int Line,string Kind,bool Once,Expression[] All,Expression[][] Groups,JsonElement Effect)
    {
        internal readonly Dictionary<string,Expression> Inputs=Effect.EnumerateObject()
            .Where(q=>q.Value.ValueKind==JsonValueKind.Object&&q.Value.TryGetProperty("kind",out _))
            .ToDictionary(q=>q.Name,q=>Bind(q.Value));
        internal bool Fires(Runner m)
        {
            foreach(var term in All)if(term(m)==0)return false;
            foreach(var group in Groups)
            {
                bool matches=true;
                foreach(var term in group)if(term(m)==0){matches=false;break;}
                if(matches)return true;
            }
            return false;
        }
    }
    private static int Int(JsonElement o,string k)=>o.GetProperty(k).GetInt32();
    private static uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
    private static float Float(uint v)=>BitConverter.UInt32BitsToSingle(v);
    private static uint Add(uint x,uint y)=>SourceFloat32.Add(x,y);
    private static uint Mul(uint x,uint y)=>SourceFloat32.Multiply(x,y);
    private static float Flag(bool b)=>b?1:0;

    internal SourceOwnedKnockout(byte[] wire)
    {
        ArgumentNullException.ThrowIfNull(wire);
        if(Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unknown owned lethal receiver product.");
        using var doc=JsonDocument.Parse(wire);
        var d=doc.RootElement;
        ArchiveSha256=d.GetProperty("resources").GetProperty("archiveSha256").GetString()!;
        var attack=d.GetProperty("attack");
        AttackerArchiveSha256=attack.GetProperty("archive").GetString()!;
        _pause=Int(attack,"pause");_shake=Int(attack,"shake");_damage=Int(attack,"damage");
        _hitTime=Int(attack,"hitTime");
        _rawX=Bits(attack.GetProperty("velocity").GetSingle());
        var c=d.GetProperty("constants");
        uint Read(string key)=>c.GetProperty(key).GetUInt32();
        var voice=c.GetProperty("koVoice");
        KoSound=(voice[0].GetInt32(),voice[1].GetInt32());
        _volume=Int(c,"volume");
        _adjust=Int(c,"hitTimeAdjustment");
        FallDefense=Bits(1f+Int(c,"fallDefenceUp")/100f);
        // char.go:11950-11986, ground high hit with no initial Y velocity.
        LaunchX=Add(Mul(_rawX,Read("xmul")),c.GetProperty("add")[0].GetUInt32());
        LaunchY=Bits(MathF.Min(Float(c.GetProperty("add")[1].GetUInt32()),Float(Read("ymin"))));
        YAccel=Read("yAccel");
        FallY=Read("fallY");
        if(!c.GetProperty("inheritFallX").GetBoolean()||Bits(attack.GetProperty("yAccel").GetSingle())!=YAccel)
            throw new ArgumentException("Unproved aerial hit acceleration or bounce.");
        LoadProgram(d);
    }

    private void LoadProgram(JsonElement d)
    {
        foreach(var row in d.GetProperty("animations").EnumerateArray())
            _tracks.Add(Int(row,"action"),row.GetProperty("durations").Deserialize<int[]>()!);
        foreach(var row in d.GetProperty("program").GetProperty("bodies").EnumerateArray())
        {
            var header=row.GetProperty("header");
            var sites=row.GetProperty("controllers").EnumerateArray().Select(s=>new Site(
                Int(s,"line"),s.GetProperty("kind").GetString()!,Int(s,"persistent")==0,
                s.GetProperty("all").EnumerateArray().Select(Bind).ToArray(),
                s.GetProperty("groups").EnumerateArray().Select(g=>g.EnumerateArray().Select(Bind).ToArray()).ToArray(),
                s.GetProperty("effect").Clone())).ToArray();
            _bodies.Add(Int(row,"state"),new(header.GetProperty("type").GetString()!,
                header.TryGetProperty("velset",out _),sites));
        }
    }

    private int[] Times(int id)=>_tracks.TryGetValue(id,out var times)?times:
        throw new ArgumentException("Unknown owned KO AIR.");
    internal int Duration(int animation)
    {
        var a=Times(animation);
        return a[^1]==-1?-1:a.Sum();
    }
    internal int Elements(int animation)=>Times(animation).Length;
    internal int AnimTime(int animation,int tick)
    {
        int length=Duration(animation);
        if(tick<0||tick==int.MaxValue||length>0&&tick>length)
            throw new ArgumentException("Invalid owned KO AIR age.");
        return tick-length;
    }
    internal int ElementTime(int animation,int tick,int element)
    {
        _=AnimTime(animation,tick);
        if(element<1||element>Elements(animation))throw new ArgumentException("Invalid KO AIR element.");
        return tick-Times(animation).Take(element-1).Sum();
    }

    internal SourceKnockoutFrame Enter(SourceActualNeutralFrame f,SourceOwnedHitDef hit)
    {
        if(hit.Id!=0||hit.Damage!=_damage||hit.Pause!=_pause||hit.Shake!=_shake||
           hit.GroundHitTime!=_hitTime||hit.Slide!=11||Bits(hit.Velocity)!=_rawX||Bits(hit.YAccel)!=YAccel)
            throw new ArgumentException("Owned lethal reaction requires the peer's standing HitDef.");
        return Entry(f);
    }

    private SourceKnockoutFrame Entry(SourceActualNeutralFrame f)
    {
        if(f.Owner!=SourceActualNeutralProgram.BattleDigest||f.State!=5000||f.PreviousState!=0||
           f.Time!=0||f.Animation!=0||f.AirTime<1||f.AirTime>Duration(0)||f.Facing is not (-1 or 1)||
           f.VelocityX!=0||f.ContactFreeze!=0||f.Attack!=null||f.Hit!=null||f.Owned==null||f.Session!=null||
           f.Variables.Count!=60||f.Variables[59]!=0||f.Variables[30]!=0)
            throw new ArgumentException("Unproved owned lethal standing receiver.");
        SourceFloat32.Bound(f.PositionX,Bits(160));
        return new(0,f.Facing,f.PositionX,f.AirTime,"S",0,0,_shake,_hitTime+_adjust,0,false);
    }

    internal SourceKnockoutFrame Step(ref SourceActualNeutralFrame f,SourceKnockoutFrame cursor,
        int seat,List<SourceActualRequest> requests,bool matchOver)
    {
        if(seat is not (0 or 1))throw new ArgumentException("Invalid owned lethal receiver seat.");
        ArgumentNullException.ThrowIfNull(requests);
        var m=Replay(f,cursor,matchOver);
        m.Advance(seat,requests);
        f=m.Apply(f);
        return m.Cursor;
    }

    internal int ExplodId(SourceActualNeutralFrame f,SourceKnockoutFrame cursor,bool matchOver)=>
        Replay(f,cursor,matchOver).Explod;

    private Runner Replay(SourceActualNeutralFrame f,SourceKnockoutFrame cursor,bool matchOver)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        if(cursor.ActiveTicks is <0 or int.MaxValue||cursor.Facing!=f.Facing)
            throw new ArgumentException("Invalid owned lethal reaction clock.");
        var initial=f with{State=5000,PreviousState=0,Time=0,Animation=0,AirTime=cursor.OriginAirTime,
            PositionX=cursor.OriginX,VelocityX=0};
        // Only 5150 reads MatchOver, after the win has been awarded.
        var m=new Runner(this,Entry(initial),matchOver);
        while(m.Age<cursor.ActiveTicks)
        {
            if(m.State==5150&&m.Vx==0&&m.Explod==0)
            {
                // Stationary at AIR 5110 (one-frame loop) with SCA renewed.
                m.Time=checked(m.Time+(cursor.ActiveTicks-m.Age));
                m.Age=cursor.ActiveTicks;
                break;
            }
            m.Advance(0,null);
        }
        if(m.Cursor!=cursor||m.Apply(f)!=f)
            throw new ArgumentException("Unreachable owned lethal receiver frame.");
        return m;
    }

    // Trigger rows short-circuit. Ordinary binary operands and IfElse arguments
    // are eager. Both Random sites sit behind the failed Alive recovery gate.
    private static Expression Bind(JsonElement node)
    {
        string kind=node.GetProperty("kind").GetString()!,op=node.GetProperty("value").GetString()!;
        if(kind=="number")
        {
            float value=float.Parse(op,CultureInfo.InvariantCulture);
            return _=>value;
        }
        if(kind=="symbol")return op switch
        {
            "ishelper" or "canrecover" or "command"=>_=>0,
            "alive"=>m=>Flag(m.Living||m.Age==0),
            "matchover"=>m=>Flag(m.MatchOver),
            "hitfall"=>_=>1,
            "anim"=>m=>m.Animation,
            "animtime"=>m=>m.Program.AnimTime(m.Animation,m.Tick),
            "hitshakeover"=>m=>Flag(m.Shake<=0),
            "hitover"=>m=>Flag(m.Hit<0),
            "pos y"=>m=>Float(m.Y),
            "time"=>m=>m.Time,
            "vel x"=>m=>Float(m.Vx),
            "vel y"=>m=>Float(m.Vy),
            "random"=>_=>throw new ArgumentException("Unproved KO recovery RNG."),
            _=>throw new ArgumentException("Unknown KO trigger.")
        };
        if(kind=="string"&&op=="a+b")return _=>1;
        var args=node.GetProperty("args");
        if(kind=="call"&&op=="gethitvar")return args[0].GetProperty("value").GetString() switch
        {
            "groundtype"=>m=>m.Program._reverseFall?2:1,
            "fall"=>_=>1,
            "animtype"=>_=>FallAnimType,
            "fall.yvel"=>m=>Float(m.Program.FallY),
            "yvel"=>m=>Float(m.Program.LaunchY),
            "yaccel"=>m=>Float(m.Program.YAccel),
            _=>throw new ArgumentException("Unknown KO GetHitVar.")
        };
        var e=args.EnumerateArray().Select(Bind).ToArray();
        if(kind=="unary"&&op=="!")return m=>Flag(e[0](m)==0);
        if(kind=="unary"&&op=="-")return m=>-e[0](m);
        if(kind=="binary")return m=>
        {
            float a=e[0](m),b=e[1](m);
            return op switch
            {
                "="=>Flag(a==b),"!="=>Flag(a!=b),"<"=>Flag(a<b),">"=>Flag(a>b),
                "<="=>Flag(a<=b),">="=>Flag(a>=b),"+"=>a+b,"%"=>a%b,
                "&&"=>Flag(a!=0&&b!=0),"||"=>Flag(a!=0||b!=0),
                _=>throw new ArgumentException("Unknown KO operator.")
            };
        };
        if(kind=="interval"&&op is "=[]" or "!=[]")return m=>
        {
            float value=e[0](m),low=e[1](m),high=e[2](m);
            return Flag((value>=low&&value<=high)==(op=="=[]"));
        };
        if(kind=="call")return op switch
        {
            "floor"=>m=>MathF.Floor(e[0](m)),
            "abs"=>m=>MathF.Abs(e[0](m)),
            "ifelse"=>m=>{float a=e[0](m),b=e[1](m),c=e[2](m);return a!=0?b:c;},
            "numexplod"=>m=>Flag(m.Explod==(int)e[0](m)),
            "selfanimexist"=>m=>Flag(m.Program._tracks.ContainsKey((int)e[0](m))),
            "sysvar"=>m=>(int)e[0](m) switch
            {
                0=>0,1=>m.Speed,_=>throw new ArgumentException("Unknown KO SysVar.")
            },
            "var"=>m=>(int)e[0](m) is 30 or 59?0:throw new ArgumentException("Unknown KO Var."),
            _=>throw new ArgumentException("Unknown KO call.")
        };
        throw new ArgumentException("Unknown KO expression.");
    }

    private sealed partial class Runner
    {
        internal readonly SourceOwnedKnockout Program;
        internal readonly bool MatchOver;
        private readonly SourceKnockoutFrame _entry;
        private readonly HashSet<int> _spent=new();
        internal int Age,State=5000,Time,Animation,Tick,Shake,Hit,Speed;
        private int _previous,_effect,_expires;
        internal uint Y,Vx,Vy;
        private uint _x;
        private string _posture="S";
        internal int Explod=>Age<_expires?_effect:0;

        internal Runner(SourceOwnedKnockout program,SourceKnockoutFrame entry,bool matchOver)
        {
            MatchOver=matchOver;Program=program;_entry=entry;Tick=entry.OriginAirTime;_x=entry.OriginX;
            Shake=entry.Shake;Hit=entry.Hit;
        }

        internal SourceKnockoutFrame Cursor=>_entry with{ActiveTicks=Age,Posture=_posture,PositionY=Y,
            VelocityY=Vy,Shake=Shake,Hit=Hit,GroundSpeed=Speed,OverKo=State==5150};
        internal SourceActualNeutralFrame Apply(SourceActualNeutralFrame f)=>f with{
            State=State,PreviousState=_previous,Time=Time,Animation=Animation,AirTime=Tick,
            PositionX=_x,VelocityX=Vx};

        internal void Advance(int seat,List<SourceActualRequest>? requests)
        {
            // Only the final body receives a time/motion tick. PosFreeze and
            // earlier velocity writes survive same-action state transfers.
            if(Living)BeginRecoveryTick();
            bool freeze=false,immune=false;
            for(int depth=0;;depth++)
            {
                if(depth>=Program._bodies.Count||!Program._bodies.TryGetValue(State,out var body))
                    throw new ArgumentException("Unlinked owned KO transfer.");
                if(Time==0)
                {
                    _posture=body.Type;
                    if(body.Reset)Vx=Vy=0;
                    _spent.Clear();
                }
                bool transfer=false;
                foreach(var site in body.Sites)
                {
                    int line=site.Line;
                    if(_spent.Contains(line)||!site.Fires(this))continue;
                    if(site.Once)_spent.Add(line);
                    var p=site.Effect;
                    float Read(string key)=>site.Inputs[key](this);
                    int Number(string key)=>(int)Read(key);
                    int Offset(int axis)=>(int)Bind(p.GetProperty("pos")[axis])(this);
                    void Aux(string kind,int a,int b=0,int c=0,int d=0)=>
                        requests?.Add(new(seat,State,line,"aux"){Aux=new(kind,line,a,b,c,d)});
                    switch(site.Kind)
                    {
                        case "changeanim":
                            Animation=Number("value");Tick=0;
                            break;
                        case "changestate":
                            int next=Number("value");
                            _previous=State;State=next;Time=0;transfer=true;
                            if(Living&&next==0)
                            {
                                ReturnControl(Number("ctrl"));
                                return;
                            }
                            break;
                        case "statetypeset":
                            _posture=p.GetProperty("statetype").GetString()!.ToUpperInvariant();
                            break;
                        case "veladd":
                            Vy=Add(Vy,Bits(Read("y")));
                            break;
                        case "hitvelset":
                            if(Number("x")!=0)Vx=Program.LaunchX;
                            if(Number("y")!=0)Vy=Program.LaunchY;
                            break;
                        case "velset":
                            if(site.Inputs.ContainsKey("x"))Vx=Bits(Read("x"));
                            if(site.Inputs.ContainsKey("y"))Vy=Bits(Read("y"));
                            break;
                        case "posset":Y=Bits(Read("y"));break;
                        case "velmul":Vx=Mul(Vx,Bits(Read("x")));break;
                        case "hitfallvel":Vy=Program.FallY;break; // fall.xvelocity is NaN
                        case "posfreeze":freeze=true;break;
                        case "varset":
                            if(p.GetProperty("bank").GetString()!="sysvar")
                                throw new ArgumentException("Unexpected receiver variable bank.");
                            int slotValue=Number("expression");
                            if(Int(p,"slot")==1)Speed=slotValue;
                            else if(Int(p,"slot")!=0||slotValue!=0||Program._release?.Peer!=true)
                                throw new ArgumentException("Unexpected receiver variable write.");
                            // Public 5110 explicitly restores the proven zero sysVar(0).
                            break;
                        case "forcefeedback":
                            Aux("forcefeedback",Number("time"));
                            break;
                        case "commonsound" when Program._release?.Peer==true:
                            Aux("commonsound",Int(p,"group"),Number("sample"),Int(p,"channel"));
                            break;
                        case "playsnd":
                            // Legacy relative volume is in 1/256ths of 50%.
                            int gain=Int(p,"volume");
                            int volume=Program._volume*(100+(int)(gain*25f/128f))/100;
                            requests?.Add(new(seat,State,line,"sound",Int(p,"group"),Int(p,"sample"),Int(p,"channel"))
                                {Aux=new("volume",line,gain,volume,0,0)});
                            break;
                        case "explod":
                            if(Explod!=0||Number("removetime")!=-2||Number("sprpriority")!=-1)
                                throw new ArgumentException("Unproved landing Explod.");
                            _effect=Number("id");
                            int anim=Number("anim");
                            _expires=Age+1+Program.Duration(anim);
                            Aux("explod",_effect,anim,Offset(0),Offset(1));
                            break;
                        case "gamemakeanim":
                            Aux("gamemakeanim",Number("value"),Number("under"),Offset(0),Offset(1));
                            break;
                        case "nothitby":
                            if(Living)
                            {
                                int duration=Number("time"),mask=Int(p,"mask"),slot=Int(p,"slot");
                                Exclude(slot,mask,duration);
                                Aux("nothitby",duration,mask,slot);
                            }
                            else immune=p.GetProperty("value").GetString()=="SCA"&&Number("time")==1;
                            break;
                        case "hitfallset" when Living:
                            int fall=Number("value");
                            SetFall(fall);
                            Aux("hitfallset",fall);
                            break;
                        case "hitfalldamage":case "fallenvshake":case "null":
                            // Both linked receipts have zero fall damage and shake duration.
                            break;
                        default:throw new ArgumentException("Unexpected owned KO controller.");
                    }
                    if(transfer)break;
                }
                if(transfer)continue;
                if(Living&&TryGetUp())continue;
                break;
            }
            if(State==5150&&!immune)throw new ArgumentException("Missing terminal SCA exclusion.");
            if(!freeze)
            {
                uint dx=_entry.Facing==1?Vx:SourceFloat32.Negate(Vx);
                uint next=Add(_x,dx);
                if(Program._publicFall)
                {
                    // This host rejects wall interaction and has a wider stage.
                    SourceFloat32.Bound(next,Bits(600));
                    _x=next;
                }
                else _x=Bits(Math.Clamp(Float(next),-160f,160f));
                Y=Add(Y,Vy);
            }
            Shake=Math.Max(0,Shake-1);
            if(Shake==0)Hit=Math.Max(-1,Hit-1);
            if(Program.AnimTime(Animation,Tick)==0)Tick=0;
            Tick++;Time++;Age++;
            if(Living)FinishRecoveryTick();
        }
    }
}
