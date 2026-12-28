using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceJumpFrame(int ActiveTicks,int HeldTicks,int Facing,uint OriginX,uint Distance,
    int EntryAirTime,int EntryVar4,string Posture,bool Control,uint PositionY,uint VelocityY,int SysVar1)
{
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

    internal SourceJump(byte[] wire)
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
        bool holdUp,int seat,List<SourceActualRequest> requests)
    {
        if(seat is not (0 or 1))throw new ArgumentException("Invalid jump seat.");
        ArgumentNullException.ThrowIfNull(requests);
        Validate(f,cursor);
        return Run(ref f,cursor,holdUp,seat,requests);
    }

    // Reconstruct the trajectory from one press and its optional release.
    internal void Validate(SourceActualNeutralFrame f,SourceJumpFrame cursor)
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
            j=Run(ref expected,j,i<cursor.HeldTicks,0,null)??
                throw new ArgumentException("Expired landing clock.");
        if(j!=cursor||expected.Variables[4]!=f.Variables[4]||(expected with{Variables=f.Variables})!=f)
            throw new ArgumentException("Unreachable jump frame.");
    }

    private SourceJumpFrame? Run(ref SourceActualNeutralFrame f,SourceJumpFrame j,bool holdUp,int seat,
        List<SourceActualRequest>? requests)
    {
        if(!holdUp&&j.ActiveTicks==0||holdUp&&(j.Released||f.State==52&&j.Control))
            throw new ArgumentException("Unproved jump press or automatic re-entry.");
        int state=f.State,prev=f.PreviousState,time=f.Time,anim=f.Animation,tick=f.AirTime,sys=j.SysVar1;
        var bank=f.Variables.ToArray();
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
                    "time"=>time,"prevstateno"=>prev,"p2dist x"=>Float(j.Distance),
                    "animtime"=>AnimTime(anim,tick),"pos y"=>Float(y),"vel y"=>Float(vy),
                    _=>throw new ArgumentException("Unlinked jump symbol.")
                };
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

        // char.go:10116,10142,12521. Gravity follows movement. The native
        // landing transfer executes 52 immediately, without a second move.
        y=SourceFloat32.Add(y,vy);
        if(_states[state].GetProperty("header").GetProperty("physics").GetString()=="A")
        {
            vy=SourceFloat32.Add(vy,_constants["movement.yaccel"]);
            if(Float(vy)>0&&Float(y)>=0)
            {
                Change(52);
                if(Execute()||y!=0||vy!=0||control)throw new ArgumentException("Unproved landing entry.");
            }
        }
        if(AnimTime(anim,tick)==0)tick=0;
        f=f with{PreviousState=prev,State=state,Time=time+1,Animation=anim,AirTime=tick+1,
            Variables=Array.AsReadOnly(bank)};
        return j with{ActiveTicks=j.ActiveTicks+1,HeldTicks=j.HeldTicks+(holdUp?1:0),
            Posture=posture,Control=control,PositionY=y,VelocityY=vy,SysVar1=sys};
    }
}
