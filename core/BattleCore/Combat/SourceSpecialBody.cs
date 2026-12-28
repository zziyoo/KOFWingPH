using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Grounded special from the peer CMD. The host schedules negative
/// states, freezes, settlement, receipt consumption and the destination body.
/// Each successful HitDef refresh is a new authorization, even at the same site.</summary>
internal sealed class SourceSpecialBody
{
    internal const string Digest="8E5E8F1B9FB9D63CCCC16EA264FEF6BCAE7A3B091E4C903F0C78FA8B2D5F6345";
    private readonly SourceGroundNormals.Track _air;
    private readonly Dictionary<int,SourceGroundNormals.Track> _targets=new();
    private readonly Dictionary<int,int> _lifetimes=new();
    private readonly Dictionary<int,SourceGroundHit> _guards=new();
    private readonly HashSet<int> _grabs=new();
    private readonly JsonElement _controllers;
    private readonly int[] _sites,_activations;
    private readonly int _animation,_state;
    internal int EntryLine {get;}
    internal int EntryPower {get;}
    internal int Distance {get;}
    internal int Window {get;}
    internal string Command {get;}
    internal int Duration=>_air.Duration;

    private static string Text(JsonElement o,string key)=>o.GetProperty(key).GetString()!;
    private static int Int(JsonElement o,string key)=>o.GetProperty(key).GetInt32();
    private static int Number(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
    private static float Float(uint bits)=>BitConverter.UInt32BitsToSingle(bits);

    internal SourceSpecialBody(byte[] wire,string peer,string own,JsonElement negative)
    {
        ArgumentNullException.ThrowIfNull(wire);
        if(Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unproved special library.");
        using var doc=JsonDocument.Parse(wire);
        var d=doc.RootElement;
        var cmd=d.GetProperty("command");
        var entry=cmd.GetProperty("entry");
        EntryLine=Int(entry,"line");
        _state=Int(entry,"target");
        Command=Text(cmd,"name");
        Window=Int(cmd,"time");
        var originals=negative.EnumerateArray().Where(c=>Int(c,"line")==EntryLine).ToArray();
        if(!cmd.GetProperty("steps").Deserialize<string[]>()!.SequenceEqual(new[]{"~D","DF","F","a"})||
           Text(d.GetProperty("resources"),"archiveSha256")!=peer||Text(d,"target")!=own||
           originals.Length!=1||Text(originals[0],"kind")!="changestate"||
           Text(originals[0],"sha256")!=Text(cmd,"owner")||Int(originals[0],"persistent")!=1||
           originals[0].GetProperty("ignoreHitPause").GetBoolean()||
           originals[0].GetProperty("effect").EnumerateObject().Count()!=1||
           Int(originals[0].GetProperty("effect"),"value")!=_state||
           new[]{"all","groups"}.Any(k=>originals[0].GetProperty(k).GetRawText()!=entry.GetProperty(k).GetRawText()))
            throw new ArgumentException("Special command, archive or target mismatch.");

        var header=d.GetProperty("header");
        EntryPower=Number(Text(header,"poweradd"));
        Distance=Int(d,"attackDistance");
        _animation=Number(Text(header,"anim"));
        _air=new(d.GetProperty("air"));
        if(_animation!=Int(d.GetProperty("air"),"action")||Text(header,"velset")!="0,0"||Duration<=0)
            throw new ArgumentException("Unlinked special header.");
        foreach(var row in d.GetProperty("targets").EnumerateArray())
            _targets.Add(Int(row,"action"),new(row));
        foreach(var row in d.GetProperty("effects").EnumerateArray())
        {
            if(row.GetProperty("missing").GetArrayLength()!=0)
                throw new ArgumentException("Missing special effect sprite.");
            _lifetimes.Add(Int(row,"action"),row.GetProperty("durations").Deserialize<int[]>()!.Sum());
        }

        _controllers=d.GetProperty("controllers").Clone();
        _sites=new int[Duration+1];
        _activations=new int[Duration+1];
        float attack=d.GetProperty("attack").GetSingle(),receive=d.GetProperty("receive").GetSingle();
        foreach(var c in _controllers.EnumerateArray())
        {
            if(Text(c,"kind")!="hitdef")continue;
            var p=c.GetProperty("effect");
            if(p.TryGetProperty("hitflag",out var flag)&&flag.GetString()=="A")continue;
            int line=Int(c,"line");
            _guards.Add(line,Payload(p,attack,receive));
            if(p.TryGetProperty("p1stateno",out var one)&&one.GetInt32()==1012&&Int(p,"p2stateno")==1013)
                _grabs.Add(line);
        }
        // In this product, S and C share activation clocks. The one
        // contact-dependent HitDef is air-only and cannot grant permission.
        for(int t=0;t<Duration;t++)
        {
            _sites[t+1]=_sites[t];
            _activations[t+1]=_activations[t];
            foreach(var c in _controllers.EnumerateArray())
            {
                if(Text(c,"kind")!="hitdef")continue;
                bool enabled=Enabled(c,t,0,"S");
                if(enabled!=Enabled(c,t,1,"C")||enabled!=Enabled(c,t,2,"S"))
                    throw new ArgumentException("Ambiguous special activation clock.");
                if(enabled)
                {
                    int line=Int(c,"line");
                    _=Guard(line);
                    _sites[t+1]=line;
                    _activations[t+1]=t+1;
                }
            }
        }
    }

    internal int Lifetime(int spark)=>_lifetimes.TryGetValue(spark,out int ticks)?ticks:
        throw new ArgumentException("Unlinked special spark.");
    internal int Site(int committedTick)=>committedTick>=0&&committedTick<=Duration?_sites[committedTick]:
        throw new ArgumentException("Invalid special clock.");
    internal int Activation(int tick)=>Site(tick)>0?_activations[tick]:0;
    internal SourceGroundHit Guard(int site)=>_guards.TryGetValue(site,out var h)?h:
        throw new ArgumentException("Unlinked grounded special HitDef.");
    internal bool Grab(int site)=>_grabs.Contains(site);

    private static SourceGroundHit Payload(JsonElement p,float attack,float receive)
    {
        int Pair(string key,int i)=>p.GetProperty(key)[i].GetInt32();
        int hit=Pair("damage",0),chip=Pair("damage",1);
        // Power defaults derive from the regular damage before halving,
        // not from the amount paid to a blocking receiver (char.go:1030).
        int get=(int)(hit*attack),give=(int)(hit*receive);
        int slide=Int(p,"ground.slidetime"),vx=Int(p,"guard.velocity");
        string pauses=p.TryGetProperty("guard.pausetime",out _)?"guard.pausetime":"pausetime";
        int priority=Number(Text(p,"priority").Split(',')[0]);
        string[] air=Text(p,"air.velocity").Split(',');
        int ax=Number(air[0]),ay=Number(air[1]);
        // CNS interprets the first letter of animtype (compiler.go:6557).
        string anim=p.TryGetProperty("animtype",out var a)?char.ToLowerInvariant(a.GetString()![0]) switch
        {
            'h'=>"hard",'m'=>"medium",'l'=>"light",
            _=>throw new ArgumentException("Unknown special reaction.")
        }:"light";
        var payment=new SourceOwnedHitDef(0,priority,chip,Pair("pausetime",0),Pair("pausetime",1),
            Int(p,"ground.hittime"),slide,vx,get,give,Pair("hitsound",0),Pair("hitsound",1),
            Int(p,"sparkno"),Pair("sparkxy",0),Pair("sparkxy",1),Pair(pauses,0),Pair(pauses,1),
            slide,get/2,give/2,Pair("guardsound",0),Pair("guardsound",1),Int(p,"guard.sparkno"),
            20,ax,ay,p.TryGetProperty("yaccel",out var accel)?float.Parse(accel.GetString()!,CultureInfo.InvariantCulture):.35f);
        return new(payment,ax,ay,Text(p,"ground.type").ToLowerInvariant(),anim,
            Text(p,"guardflag").ToLowerInvariant(),p.TryGetProperty("fall",out var fall)&&fall.GetString()=="1",
            p.TryGetProperty("p2stateno",out var dest)?dest.GetInt32():0,0,60,-4)
            {CornerPush=p.TryGetProperty("ground.cornerpush.veloff",out var offset)
                ?float.Parse(offset.GetString()!,CultureInfo.InvariantCulture):vx*1.3f};
    }

    private bool Enabled(JsonElement c,int tick,int contact,string posture)
    {
        int Eval(JsonElement e)
        {
            string op=Text(e,"value");
            var args=e.GetProperty("args");
            int Arg(int i)=>Eval(args[i]);
            static int Flag(bool v)=>v?1:0;
            return Text(e,"kind") switch
            {
                "number"=>Number(op),
                "string" when op is "A" or "L"=>op[0],
                "symbol"=>op switch
                {
                    "time"=>tick,"animtime"=>tick-Duration,"stateno"=>_state,
                    "p2statetype"=>posture[0],"movecontact"=>contact,
                    _=>throw new ArgumentException("Unknown special trigger.")
                },
                "legacy-animelem" when op=="="=>Flag(tick-_air.Start[Arg(0)-1]==Arg(1)),
                "binary"=>op switch
                {
                    "="=>Flag(Arg(0)==Arg(1)),"!="=>Flag(Arg(0)!=Arg(1)),
                    "||"=>Flag(Arg(0)!=0||Arg(1)!=0),"&&"=>Flag(Arg(0)!=0&&Arg(1)!=0),
                    _=>throw new ArgumentException("Unknown special operator.")
                },
                _=>throw new ArgumentException("Unlinked special expression.")
            };
        }
        return c.GetProperty("all").EnumerateArray().All(e=>Eval(e)!=0)&&
               c.GetProperty("group").EnumerateArray().All(e=>Eval(e)!=0);
    }

    internal bool Step(ref SourceActualNeutralFrame f,ref SourceSpecialBank bank,int frame,int seat,int contact,
        string posture,List<SourceActualRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        int tick=f.Time;
        if(posture is not ("S" or "C")||seat is not (0 or 1)||bank.Seat!=seat||bank.StateOwner!=seat||
           f.Owner!=SourceActualNeutralProgram.ForeignReceiverOwner||f.Owned!=null||f.State!=_state||
           f.ContactFreeze!=0||f.Attack!=null||f.Hit!=null||f.Facing is not (-1 or 1)||
           contact<0||bank.Attack is not {} active||active.Origin!=f.PreviousState||active.Entry>frame||
           active.Site!=Site(tick)||tick>0&&(f.Animation!=_animation||f.AirTime!=tick||f.VelocityX!=0))
            throw new ArgumentException("Invalid grounded special cursor.");
        if(tick==0)
        {
            if(active.Entry!=frame||active.Available||active.Activated!=-1||active.Contacts.Count!=0)
                throw new ArgumentException("Stale special entry.");
            f=f with{Animation=_animation,AirTime=0,VelocityX=0,Power=Math.Min(3000,checked(f.Power+EntryPower))};
        }
        foreach(var row in _controllers.EnumerateArray())
        {
            if(!Enabled(row,tick,contact,posture))continue;
            int line=Int(row,"line");
            var p=row.GetProperty("effect");
            switch(Text(row,"kind"))
            {
                case "nothitby":
                    if(Text(p,"value")!="SCA")throw new ArgumentException("Unsupported immunity mask.");
                    bank=bank with{AllImmune=Number(Text(p,"time"))};
                    break;
                case "playsnd":
                    var sound=p.GetProperty("value");
                    requests.Add(new(seat,_state,line,"sound",sound[0].GetInt32(),sound[1].GetInt32(),-1));
                    if(p.TryGetProperty("volume",out var volume))
                    {
                        int raw=Number(volume.GetString()!);
                        requests.Add(new(seat,_state,line,"aux")
                            {Aux=new("sound-volume",line,raw,100+raw*25/128,0,0)});
                    }
                    break;
                case "hitdef":
                    _=Guard(line);
                    bank=bank with{Attack=bank.Attack! with{Site=line,Activated=frame,Available=true}};
                    requests.Add(new(seat,_state,line,"hitdef"));
                    break;
                case "changestate":
                    if(tick!=Duration||Text(p,"value")!="0"||Text(p,"ctrl")!="1")
                        throw new ArgumentException("Unlinked special destination.");
                    bank=bank with{Attack=bank.Attack! with{Available=false}};
                    f=f with{State=0,PreviousState=_state,Time=0};
                    return true;
                default:throw new ArgumentException("Special effect outside the grounded target domain.");
            }
        }
        if(bank.Attack!.Site!=Site(tick+1))throw new ArgumentException("Unproved special activation.");
        f=f with{Time=tick+1,AirTime=tick+1};
        return false;
    }

    // Collision uses the displayed AIR element. Walking at startup and
    // leaving guard during recovery need no hurt library on empty Clsn1.
    internal bool Contact(SourceActualNeutralFrame src,SourceActualNeutralFrame target)
    {
        if(src.State!=_state||src.Animation!=_animation||src.AirTime!=src.Time||src.Time<=0||
           src.Owner!=SourceActualNeutralProgram.ForeignReceiverOwner||src.Owned!=null||
           target.Owner!=SourceActualNeutralProgram.BattleDigest||target.Owned==null||
           src.Facing is not (-1 or 1)||target.Facing!=-src.Facing||
           !float.IsFinite(Float(src.PositionX))||!float.IsFinite(Float(target.PositionX))||
           (Float(target.PositionX)-Float(src.PositionX))*src.Facing<=0)
            throw new ArgumentException("Invalid special collision roots.");
        var boxes=_air.At(src.AirTime,true);
        if(boxes.Length==0||Site(src.Time)==0)return false;
        bool pose=target.State switch
        {
            0=>target.Animation==0,
            120=>target.Animation is 120 or 121,
            130 or 131=>target.Animation is 130 or 131 or 150 or 151,
            150 or 151 or 152 or 153=>target.Animation is 120 or 121 or 130 or 131 or 150 or 151,
            5000 or 5001 or 5010 or 5011=>target.Animation is 5011 or 5016,
            _=>false
        };
        if(!pose||target.Attack!=null||!_targets.TryGetValue(target.Animation,out var other))
            throw new ArgumentException("Unlinked special receiver pose.");
        var hurt=other.At(target.AirTime,false);
        foreach(var a in boxes)
        foreach(var b in hurt)
        {
            if(a.Bottom<b.Top||b.Bottom<a.Top)continue;
            var x=a.World(src);
            var y=b.World(target);
            if(x.Right>=y.Left&&y.Right>=x.Left)return true;
        }
        return false;
    }
}
