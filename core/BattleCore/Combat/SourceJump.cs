using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>The airborne HitDef remains live until landing even when the
/// currently displayed AIR element has no attack box. This host admits
/// only a proved horizontal miss against the opponent's entire idle AIR.</summary>
public sealed record SourceAirFrame(int EntryTick,int BodyTicks,int HitDefSite,int HitId,int RawDamage,
    int Priority,int GuardDistance,bool HitDefActive,bool HasClsn1)
{
    // Only the compiled A,NA HitDef without a reversal is admitted.
    // bytecode.go:21-24,51 and char.go:1054-1059.
    [JsonIgnore] public int Attribute=>HitDefActive?(1<<2)|(1<<6):0;
    [JsonIgnore] public int P2ClsnCheck=>HitDefActive?2:0;
}

public sealed record SourceJumpFrame(int ActiveTicks,int HeldTicks,int Facing,uint OriginX,uint Distance,
    int EntryAirTime,int EntryVar4,string Posture,bool Control,uint PositionY,uint VelocityY,int SysVar1)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceAirFrame? Air {get;init;}
    [JsonIgnore] public bool HitDefActive=>Air?.HitDefActive==true;
    [JsonIgnore] public int GuardDistance=>Air?.GuardDistance??0;
    [JsonIgnore] public bool Released=>HeldTicks<ActiveTicks;
}

/// <summary>The host queues 40 before the negative states and executes
/// the real 0 on the same tick as the return from the landing state.</summary>
internal sealed class SourceJump
{
    internal const string Digest="3F684BD140B83C07AD6038B28404274DAC1ADF12A7BCFD0499111A936ED66335";
    internal string ArchiveSha256 {get;}
    internal string MotionSha256 {get;}
    private readonly Dictionary<int,JsonElement> _states=new();
    private readonly Dictionary<int,int[]> _tracks=new();
    private readonly Dictionary<string,uint> _constants=new();
    private static uint Bits(float value)=>BitConverter.SingleToUInt32Bits(value);
    private static float Float(uint value)=>BitConverter.UInt32BitsToSingle(value);
    private static int Int(JsonElement obj,string key)=>obj.GetProperty(key).GetInt32();

    internal const string AirDigest="C3CB61C2B7F9F32492052D84ED0B6CBE597D0FE211B063477493193220CDFC22";
    internal bool HasAir=>_states.ContainsKey(600);
    internal int MinimumGap {get;}
    internal string? TargetArchive {get;}
    internal JsonElement AirEntry {get;}
    private readonly int _guardDistance;
    private readonly bool[] _boxes=[];

    internal SourceJump(byte[] wire,byte[]? airWire=null)
    {
        ArgumentNullException.ThrowIfNull(wire);
        if(Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unverified jump program.");
        using var doc=JsonDocument.Parse(wire);
        var d=doc.RootElement;
        ArchiveSha256=d.GetProperty("resources").GetProperty("archiveSha256").GetString()!;
        MotionSha256=d.GetProperty("returnBody").GetProperty("motionSha256").GetString()!;
        foreach(var item in d.GetProperty("constants").EnumerateObject())
            _constants.Add(item.Name,item.Value.GetUInt32());
        foreach(var state in d.GetProperty("states").EnumerateArray())
            _states.Add(Int(state,"state"),state.Clone());
        foreach(var air in d.GetProperty("animations").EnumerateArray())
            _tracks.Add(Int(air,"action"),air.GetProperty("durations").Deserialize<int[]>()!);
        if(airWire==null)return;
        if(Convert.ToHexString(SHA256.HashData(airWire))!=AirDigest)
            throw new ArgumentException("Unverified aerial normal.");
        using var document=JsonDocument.Parse(airWire);
        var source=document.RootElement;
        var body=source.GetProperty("body");
        var track=source.GetProperty("air");
        var target=source.GetProperty("target");
        AirEntry=source.GetProperty("entry").Clone();
        TargetArchive=target.GetProperty("archiveSha256").GetString()!;
        if(source.GetProperty("jumpSha256").GetString()!=Digest.ToLowerInvariant()||
           source.GetProperty("resources").GetProperty("archiveSha256").GetString()!=ArchiveSha256||
           Int(body,"state")!=600||Int(AirEntry,"target")!=600||Int(track,"action")!=600||
           Int(target,"state")!=0||Int(target.GetProperty("air"),"action")!=0)
            throw new ArgumentException("Incompatible aerial owners or actions.");
        _states.Add(600,body.Clone());
        _tracks.Add(600,track.GetProperty("durations").Deserialize<int[]>()!);
        _boxes=track.GetProperty("attack").EnumerateArray().Select(a=>a.GetArrayLength()!=0).ToArray();
        if(!_boxes.Any(active=>active)||_boxes.Length!=Elements(600)||Duration(600)!=-1)
            throw new ArgumentException("Unproved aerial attack clock.");
        _guardDistance=Int(source,"guardDistance");
        MinimumGap=Int(source,"minimumGap");
        // Opposite facing, local coordinates at unit scale. The greatest
        // right edge on each side bounds every possible pair of elements.
        static int Reach(JsonElement rows)=>rows.EnumerateArray().SelectMany(a=>a.EnumerateArray())
            .Max(b=>b[2].GetInt32());
        if(MinimumGap<=Reach(track.GetProperty("attack"))+Reach(target.GetProperty("air").GetProperty("hurt")))
            throw new ArgumentException("Aerial separation admits horizontal contact.");
    }

    private int[] Times(int anim)=>_tracks.TryGetValue(anim,out var t)?t:
        throw new ArgumentException("Unknown jump AIR.");
    internal int Elements(int anim)=>Times(anim).Length;
    internal int Duration(int anim)
    {
        var t=Times(anim);
        return t[^1]==-1?-1:t.Sum();
    }
    internal int AnimTime(int anim,int tick)
    {
        int length=Duration(anim);
        if(tick<0||tick==int.MaxValue||length>0&&tick>length)
            throw new ArgumentException("Invalid jump AIR clock.");
        return tick-length;
    }
    internal int ElementTime(int anim,int tick,int element)
    {
        _=AnimTime(anim,tick);
        if(element<1||element>Elements(anim))throw new ArgumentException("Invalid jump AIR element.");
        return tick-Times(anim).Take(element-1).Sum();
    }

    internal SourceJumpFrame Enter(SourceActualNeutralFrame f,float distance)
    {
        if(f.Owner!=SourceActualNeutralProgram.BattleDigest||f.Facing is not (-1 or 1)||
           f.State!=40||f.Time!=0||f.PreviousState!=0||f.Animation!=0||f.AirTime<1||
           f.ContactFreeze!=0||f.Attack!=null||f.Hit!=null||f.Owned==null||f.Session!=null||
           f.VelocityX!=0||!float.IsFinite(distance)||distance<=0||distance>1200||
           f.Variables.Count!=60||f.Variables[59]!=0||f.Variables[3]!=0||f.Variables[4] is not (0 or 1))
            throw new ArgumentException("Unproved standing jump entry.");
        SourceFloat32.Bound(f.PositionX,Bits(600));
        return new(0,0,f.Facing,f.PositionX,Bits(distance),f.AirTime,f.Variables[4],"S",true,0,0,0);
    }

    internal SourceJumpFrame? Step(ref SourceActualNeutralFrame f,SourceJumpFrame cursor,
        bool holdUp,int seat,List<SourceActualRequest> requests,SourceRandomFrame? random=null)
    {
        if(seat is not (0 or 1))throw new ArgumentException("Invalid jump seat.");
        ArgumentNullException.ThrowIfNull(requests);
        bool entering=f.State==600&&f.Time==0;
        ValidateFrame(f,cursor,entering);
        if(f.State==600&&random==null)throw new ArgumentException("Missing shared aerial RNG.");
        return Run(ref f,cursor,holdUp,seat,requests,random);
    }

    // Reconstruct the trajectory from one press and its optional release.
    internal void Validate(SourceActualNeutralFrame f,SourceJumpFrame cursor)=>ValidateFrame(f,cursor,false);

    private SourceActualNeutralFrame QueueAir(SourceActualNeutralFrame f,SourceJumpFrame j)
    {
        if(!HasAir||j.Air!=null||!j.Control||j.Posture!="A"||f.State!=50||f.Time<1||
           Float(j.Distance)<MinimumGap||f.Animation is not (41 or 44)||f.VelocityX!=0)
            throw new ArgumentException("Aerial normal requires a controlled vertical jump and a clear gap.");
        return f with{State=600,PreviousState=50,Time=0};
    }

    private void ValidateFrame(SourceActualNeutralFrame f,SourceJumpFrame cursor,bool entering)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        if(cursor.ActiveTicks is <0 or >120||cursor.HeldTicks<0||cursor.HeldTicks>cursor.ActiveTicks||
           cursor.ActiveTicks>0&&cursor.HeldTicks==0||f.Variables.Count!=60)
            throw new ArgumentException("Invalid jump input history.");
        var bank=f.Variables.ToArray();
        bank[4]=cursor.EntryVar4;
        var expected=f with{State=40,PreviousState=0,Time=0,Animation=0,AirTime=cursor.EntryAirTime,
            Variables=Array.AsReadOnly(bank)};
        var j=Enter(expected,Float(cursor.Distance));
        for(int i=0;i<cursor.ActiveTicks;i++)
        {
            if(cursor.Air?.EntryTick==i)expected=QueueAir(expected,j);
            j=Run(ref expected,j,i<cursor.HeldTicks,0,null,null)??
                throw new ArgumentException("Expired landing clock.");
        }
        if(entering)expected=QueueAir(expected,j);
        if(j!=cursor||expected.Variables[4]!=f.Variables[4]||(expected with{Variables=f.Variables})!=f)
            throw new ArgumentException("Unreachable jump frame.");
    }

    // Evaluate the full authored payload, including inactive guard and air
    // branches. The live receipt authorizes a whiff only, never settlement.
    private static SourceOwnedHitDef Payload(JsonElement p,Func<JsonElement,float> eval)
    {
        JsonElement Field(string key)=>p.GetProperty(key);
        int Pair(string key,int i)=>Field(key)[i].GetInt32();
        float Read(string key)=>eval(Field(key));
        int Number(string key)=>checked((int)Read(key));
        if(Field("attr").GetString()!="a,na" || Field("animtype").GetString()!="light" ||
           Field("air.animtype").GetString()!="back" || Field("ground.type").GetString()!="high" ||
           Field("guardflag").GetString()!="h" || Field("hitflag").GetString()!="maf" ||
           Read("ground.cornerpush.veloff")!=0 || Read("air.cornerpush.veloff")!=0 || Read("guard.cornerpush.veloff")!=0)
            throw new ArgumentException("Unproved aerial contact category.");
        return new(Number("id"),Field("priority").GetInt32(),Number("damage"),Pair("pausetime",0),Pair("pausetime",1),
            Number("ground.hittime"),Number("ground.slidetime"),Read("ground.velocity"),Pair("getpower",0),
            Pair("givepower",0),Pair("hitsound",0),Pair("hitsound",1),Field("sparkno").GetInt32(),Pair("sparkxy",0),
            Pair("sparkxy",1),Pair("guard.pausetime",0),Pair("guard.pausetime",1),Number("guard.ctrltime"),
            Pair("getpower",1),Pair("givepower",1),Pair("guardsound",0),Pair("guardsound",1),Field("guard.sparkno").GetInt32(),
            Number("air.hittime"),Pair("air.velocity",0),Pair("air.velocity",1),Read("yaccel"));
    }

    private SourceJumpFrame? Run(ref SourceActualNeutralFrame f,SourceJumpFrame j,bool holdUp,int seat,
        List<SourceActualRequest>? requests,SourceRandomFrame? random)
    {
        if(!holdUp&&j.ActiveTicks==0||holdUp&&(j.Released||f.State==52&&j.Control))
            throw new ArgumentException("Unproved jump press or automatic re-entry.");
        int state=f.State,prev=f.PreviousState,time=f.Time,anim=f.Animation,tick=f.AirTime,sys=j.SysVar1;
        var bank=f.Variables.ToArray();
        var attack=j.Air;
        uint float1=f.Owned!.Float1;
        if(state==600)
        {
            if(holdUp||bank[5]!=0||bank[9]!=0||bank[12]!=0||bank[13]!=0||float1!=Bits(1)||
               Float(j.Distance)<MinimumGap||!HasAir||prev!=50||(time==0)!=(attack==null))
                throw new ArgumentException("Invalid airborne whiff bank or transition.");
            attack??=new(j.ActiveTicks,0,0,0,0,0,_guardDistance,false,false);
        }
        string posture=j.Posture;
        bool control=j.Control;
        uint y=j.PositionY,vy=j.VelocityY;
        static float Flag(bool b)=>b?1:0;
        float Eval(JsonElement expr)
        {
            string op=expr.GetProperty("value").GetString()!;
            var args=expr.GetProperty("args");
            float Arg(int i)=>Eval(args[i]);
            string Name(int i)=>args[i].GetProperty("value").GetString()!;
            switch(expr.GetProperty("kind").GetString())
            {
                case "number":return float.Parse(op,CultureInfo.InvariantCulture);
                case "symbol":return op switch
                {
                    // This draw guards only the optional voice request. It occurs
                    // on every executing 600 tick, even on the landing tick.
                    // Dry replay skips requests and never consumes match draws.
                    "random" when state==600=>requests==null?0:random!.Next(),
                    "time"=>time,"prevstateno"=>prev,"p2dist x"=>Float(j.Distance),
                    "animtime"=>AnimTime(anim,tick),"pos y"=>Float(y),"vel y"=>Float(vy),
                    _=>throw new ArgumentException("Unlinked jump symbol.")
                };
                case "legacy-animelem" when state==600:
                    int offset=ElementTime(anim,tick,checked((int)Arg(0)));
                    return op switch
                    {
                        "="=>Flag(offset==Arg(1)),">="=>Flag(offset>=Arg(1)),
                        _=>throw new ArgumentException("Unknown aerial AIR comparison.")
                    };
                case "call" when op=="ceil":return MathF.Ceiling(Arg(0));
                case "call" when op=="fvar"&&Arg(0)==1:return Float(float1);
                case "call" when op=="const":return Float(_constants[Name(0)]);
                case "call" when op=="sysvar"&&Arg(0)==1:return sys;
                case "call" when op=="var":return bank[checked((int)Arg(0))];
                case "call" when op=="ifelse":
                    float test=Arg(0),yes=Arg(1),no=Arg(2);
                    return test!=0?yes:no;
                case "unary" when op=="-":return -Arg(0);
                case "unary" when op=="!":return Flag(Arg(0)==0);
                case "binary" when Name(0)=="command"&&op is "=" or "!=":
                    bool held=Name(1) switch
                    {
                        "holdup"=>holdUp,"holdfwd" or "holdback" or "longjump"=>false,
                        _=>throw new ArgumentException("Unlinked jump command.")
                    };
                    return Flag((op=="=")==held);
                case "binary":
                    float a=Arg(0),b=Arg(1);
                    return op switch
                    {
                        "="=>Flag(a==b),">="=>Flag(a>=b),">"=>Flag(a>b),"<"=>Flag(a<b),
                        "&&"=>Flag(a!=0&&b!=0),"||"=>Flag(a!=0||b!=0),
                        "%"=>a%b,"+"=>a+b,"/"=>a/b,
                        "-"=>a-b,"*"=>Float(SourceFloat32.Multiply(Bits(a),Bits(b))),
                        _=>throw new ArgumentException("Unlinked jump operator.")
                    };
                default:throw new ArgumentException("Unknown jump expression.");
            }
        }
        bool All(JsonElement group)=>group.EnumerateArray().All(e=>Eval(e)!=0);
        void Play(int id){anim=id;tick=0;}
        void Change(int next){prev=state;state=next;time=0;}
        bool Execute()
        {
            var body=_states[state];
            if(time==0)
            {
                var h=body.GetProperty("header");
                posture=h.GetProperty("type").GetString()!;
                if(h.TryGetProperty("ctrl",out var ctrl))control=ctrl.GetString()=="1";
                if(h.TryGetProperty("anim",out var air))Play(int.Parse(air.GetString()!,CultureInfo.InvariantCulture));
                if(h.TryGetProperty("velset",out var vel))
                {
                    if(vel.GetString()!="0,0")throw new ArgumentException("Unproved jump entry velocity.");
                    vy=0;
                }
            }
            foreach(var site in body.GetProperty("controllers").EnumerateArray())
            {
                if(!All(site.GetProperty("all"))||!site.GetProperty("groups").EnumerateArray().Any(All))continue;
                var p=site.GetProperty("effect");
                float Read(string key)=>Eval(p.GetProperty(key));
                switch(site.GetProperty("kind").GetString())
                {
                    case "attackdist" when state==600&&attack!=null:
                        attack=attack with{GuardDistance=checked((int)Read("value"))};
                        break;
                    case "hitdef" when state==600&&attack!=null:
                        if(time!=0||attack.HitDefActive)throw new ArgumentException("Repeated aerial HitDef.");
                        var hit=Payload(p,Eval);
                        if(hit.Id!=state)throw new ArgumentException("Foreign aerial HitDef.");
                        attack=attack with{HitDefSite=Int(site,"line"),HitId=hit.Id,RawDamage=hit.Damage,
                            Priority=hit.Priority,HitDefActive=true};
                        requests?.Add(new(seat,state,attack.HitDefSite,"hitdef"));
                        break;
                    case "varset":
                        int slot=Int(p,"slot");
                        int value=checked((int)Read("expression"));
                        if(p.GetProperty("bank").GetString()=="sysvar"&&slot==1)sys=value;
                        else if(slot is 3 or 4)bank[slot]=value;
                        else throw new ArgumentException("Unproved jump variable.");
                        if(sys!=0||bank[3]!=0)throw new ArgumentException("Directional jump excluded.");
                        break;
                    case "changeanim":Play(checked((int)Read("value")));break;
                    case "playsnd":
                        requests?.Add(new(seat,state,Int(site,"line"),"sound",Int(p,"group"),Int(p,"sample"),Int(p,"channel")));
                        break;
                    case "velset":
                        if(p.TryGetProperty("y",out var vertical))vy=Bits(Eval(vertical));
                        else if(Read("x")!=0)throw new ArgumentException("Jump must stay vertical.");
                        break;
                    case "posset":y=Bits(Read("y"));break;
                    case "ctrlset":control=Read("value")!=0;break;
                    case "changestate":
                        if(p.TryGetProperty("ctrl",out var set))control=Eval(set)!=0;
                        Change(checked((int)Read("value")));
                        if((prev,state) is not ((40,50) or (50,52) or (52,0)))
                            throw new ArgumentException("Unlinked jump destination.");
                        return true;
                    default:throw new ArgumentException("Unsupported turn or long-jump effect.");
                }
            }
            return false;
        }

        // Transfers run the next StateDef in this tick. On return, leave
        // the final AIR untouched until the host runs State 0's ChangeAnim.
        while(Execute())
        {
            if(state!=0)continue;
            if(!control||y!=0||vy!=0||holdUp)throw new ArgumentException("Invalid landing transfer.");
            f=f with{PreviousState=prev,State=0,Time=0,Animation=anim,AirTime=tick,Variables=Array.AsReadOnly(bank)};
            return null;
        }

        if(state==600)
        {
            if(attack is not {HitDefActive:true}||attack.BodyTicks!=time||control||anim!=state||tick!=time)
                throw new ArgumentException("Aerial attack clock or authority drift.");
            int element=0,elapsed=tick;
            int[] times=Times(anim);
            while(times[element]>0&&elapsed>=times[element])elapsed-=times[element++];
            attack=attack with{BodyTicks=time+1,HasClsn1=_boxes[element]};
        }

        // char.go:10116,10142,12521. Gravity follows movement. The native
        // landing transfer executes 52 immediately, without a second move.
        y=SourceFloat32.Add(y,vy);
        if(_states[state].GetProperty("header").GetProperty("physics").GetString()=="A")
        {
            vy=SourceFloat32.Add(vy,_constants["movement.yaccel"]);
            if(Float(vy)>0&&Float(y)>=0)
            {
                Change(52);
                if(attack!=null)attack=attack with{HitDefActive=false,HasClsn1=false,GuardDistance=0};
                if(Execute()||y!=0||vy!=0||control)throw new ArgumentException("Unproved landing entry.");
            }
        }
        if(AnimTime(anim,tick)==0)tick=0;
        f=f with{PreviousState=prev,State=state,Time=time+1,Animation=anim,AirTime=tick+1,
            Variables=Array.AsReadOnly(bank)};
        return j with{ActiveTicks=j.ActiveTicks+1,HeldTicks=j.HeldTicks+(holdUp?1:0),
            Posture=posture,Control=control,PositionY=y,VelocityY=vy,SysVar1=sys,Air=attack};
    }
}
