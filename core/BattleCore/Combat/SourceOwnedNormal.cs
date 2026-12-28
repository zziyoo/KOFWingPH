using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// Explicit ground hit values. Times have not yet had the receiver's
// engine tick adjustment applied. Velocity is in the attacker's local axis.
internal sealed record SourceOwnedHitDef(int Id,int Priority,int Damage,int Pause,int Shake,int GroundHitTime,
    int Slide,float Velocity,int AttackPower,int ReceivePower,int SoundGroup,int SoundSample,int Spark,int SparkX,
    int SparkY,int GuardPause,int GuardShake,int GuardCtrlTime,int GuardAttackPower,int GuardReceivePower,
    int GuardSoundGroup,int GuardSoundSample,int GuardSpark,int AirHitTime,int AirX,int AirY,float YAccel);

/// <summary>Stationary owned normal, its AIR and the idle and hit reaction AIR.
/// The host supplies the already scheduled globals and owns settlement.
/// Clock arguments denote committed state ticks, including the entry tick.</summary>
internal sealed class SourceOwnedNormal
{
    private readonly record struct Box(int L,int T,int R,int B)
    {
        internal static Box Read(JsonElement e)
        {
            int[] a=e.EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            if(a.Length!=4 || a.Any(x=>x is <-300 or >300) || a[0]>=a[2] || a[1]>=a[3])
                throw new ArgumentException("Invalid normal collision box.");
            return new(a[0],a[1],a[2],a[3]);
        }
        internal (float Left,float Right) World(SourceActualNeutralFrame f)
        {
            float x=BitConverter.UInt32BitsToSingle(f.PositionX);
            return f.Facing==1?(x+L,x+R):(x-R,x-L);
        }
    }

    private sealed class Air
    {
        internal readonly int[] Starts;
        internal readonly int Duration;
        internal readonly Box[][] Attack,Hurt;
        internal Air(JsonElement row)
        {
            int[] times=row.GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            Box[][] Boxes(string name)=>row.GetProperty(name).EnumerateArray()
                .Select(x=>x.EnumerateArray().Select(Box.Read).ToArray()).ToArray();
            Attack=Boxes("attack");Hurt=Boxes("hurt");
            int action=row.GetProperty("action").GetInt32();
            bool validClock=action==5005 ? times is [-1] : times.All(t=>t is >=1 and <=600);
            if(times.Length is <1 or >128 || !validClock ||
               Attack.Length!=times.Length || Hurt.Length!=times.Length || Hurt.Any(h=>h.Length==0) ||
               Attack.Any(a=>a.Length>0)!=(action==200))
                throw new ArgumentException("Invalid normal AIR.");
            Starts=new int[times.Length];
            for(int i=0;i<times.Length;i++){Starts[i]=Duration;Duration+=times[i];}
        }
        internal int Element(int committed)
        {
            // The single held reaction frame keeps its Clsn2 at every
            // positive control tick. Its containing State 5001 bounds it.
            if(committed<=0 || Duration>=0 && committed>Duration)
                throw new ArgumentException("Invalid contact AIR clock.");
            if(Duration==-1)return 0;
            return Array.FindLastIndex(Starts,x=>x<committed);
        }
    }

    private readonly Air _attack,_idle,_reaction,_held;
    private readonly JsonElement _rows;
    private readonly int _site,_priority,_state,_juggle;
    private readonly int[] _dist;
    private readonly bool[] _ctrl;
    private readonly SourceOwnedHitDef _repeat;
    internal SourceOwnedHitDef Hit {get;}
    internal int Duration=>_attack.Duration;
    internal bool Control(int time)=>time>=0 && time<=Duration?_ctrl[time]:throw new ArgumentException("Invalid control clock.");
    internal int GuardDistance(int time)=>time>=0 && time<=Duration?_dist[time]:throw new ArgumentException("Invalid guard clock.");
    internal SourceOwnedHitDef HitFor(int previousState)=>previousState switch
    {
        0=>Hit,200 or 205=>_repeat,_=>throw new ArgumentException("Unsupported normal entry.")
    };
    internal SourceOwnedNormal(JsonElement doc)
    {
        var air=doc.GetProperty("animations").EnumerateArray().ToDictionary(a=>a.GetProperty("action").GetInt32());
        _attack=new(air[200]);_idle=new(air[0]);
        _reaction=new(air[5000]);_held=new(air[5005]);
        var h=doc.GetProperty("header");
        _state=doc.GetProperty("state").GetInt32();
        _juggle=h.TryGetProperty("juggle",out var juggle)?int.Parse(juggle.GetString()!,CultureInfo.InvariantCulture):0;
        if(_state is not(200 or 205) || _state==205&&(_juggle!=8||h.GetProperty("velset").GetString()!="0,0") || h.GetProperty("anim").GetString()!="200" ||
           h.GetProperty("ctrl").GetString()!="0" || h.GetProperty("poweradd").GetString()!="0" ||
           h.GetProperty("movetype").GetString()!="A" || h.GetProperty("physics").GetString()!="S" ||
           h.GetProperty("type").GetString()!="S")throw new ArgumentException("Invalid normal StateDef.");
        _priority=int.Parse(h.GetProperty("sprpriority").GetString()!,CultureInfo.InvariantCulture);
        _rows=doc.GetProperty("controllers").Clone();
        var def=_rows.EnumerateArray().Single(r=>Kind(r)=="hitdef");
        _site=def.GetProperty("line").GetInt32();
        Hit=Payload(def.GetProperty("effect"),0);
        _repeat=Payload(def.GetProperty("effect"),200);
        // These two persistent values are fully derivable from the AIR clock
        // in the admitted live, no-pause branch. No extra snapshot authority.
        _dist=new int[Duration+1];_ctrl=new bool[Duration+1];
        _dist[0]=doc.GetProperty("guardDistance").GetInt32();
        for(int i=0;i<Duration;i++)
        {
            _dist[i+1]=_dist[i];_ctrl[i+1]=_ctrl[i];
            foreach(var r in _rows.EnumerateArray())
            {
                if(Kind(r) is not ("ctrlset" or "attackdist") || !Enabled(r,i,0,1,null))continue;
                int value=checked((int)Eval(r.GetProperty("effect").GetProperty("value"),i,0,1,null));
                if(Kind(r)=="ctrlset")_ctrl[i+1]=value!=0;
                else _dist[i+1]=Math.Max(0,value);
            }
        }
    }

    private static string Kind(JsonElement r)=>r.GetProperty("kind").GetString()!;
    private bool Enabled(JsonElement r,int time,int previous,float distance,SourceRandomFrame? random,bool won=false)
    {
        bool Pass(JsonElement e)=>Eval(e,time,previous,distance,random,won)!=0;
        return r.GetProperty("all").EnumerateArray().All(Pass) && r.GetProperty("group").EnumerateArray().All(Pass);
    }
    // Variable reads are specialized after proving their values in CheckBank.
    private float Eval(JsonElement e,int time,int previous,float distance,SourceRandomFrame? random,bool won=false)
    {
        var a=e.GetProperty("args");
        float Arg(int n)=>Eval(a[n],time,previous,distance,random,won);
        string k=e.GetProperty("value").GetString()!;
        static float Flag(bool b)=>b?1:0;
        switch(e.GetProperty("kind").GetString())
        {
            case "number":return float.Parse(k,CultureInfo.InvariantCulture);
            case "symbol":return k switch
            {
                "time"=>time,"animtime"=>time-Duration,"prevstateno"=>previous,"p2dist x"=>distance,
                "win"=>Flag(won),"random" when random!=null=>random.Next(),
                _=>throw new ArgumentException("Unproved normal symbol "+k)
            };
            case "call" when k=="ceil":return MathF.Ceiling(Arg(0));
            case "call" when k=="var" && Arg(0) is 5 or 9 or 12 or 13:return 0;
            case "call" when k=="fvar" && Arg(0)==1:return 1;
            case "interval" when k=="=[)":
                float v=Arg(0);return Flag(v>=Arg(1) && v<Arg(2));
            case "unary" when k=="!":return Flag(Arg(0)==0);
            case "unary" when k=="-":return -Arg(0);
            case "legacy-animelem":
                int delta=time-_attack.Starts[checked((int)Arg(0))-1];
                if(k=="=")return Flag(delta==Arg(1));
                if(k==">=")return Flag(delta>=Arg(1));
                break;
            case "binary":return k switch
            {
                "="=>Flag(Arg(0)==Arg(1)),"<"=>Flag(Arg(0)<Arg(1)),"||"=>Flag(Arg(0)!=0 || Arg(1)!=0),
                "%"=>Arg(0)%Arg(1),"+"=>Arg(0)+Arg(1),"-"=>Arg(0)-Arg(1),
                "*"=>Arg(0)*Arg(1),"/"=>Arg(0)/Arg(1),
                _=>throw new ArgumentException("Unproved normal operator "+k)
            };
        }
        throw new ArgumentException("Unproved normal expression "+k);
    }

    private SourceOwnedHitDef Payload(JsonElement p,int previous)
    {
        JsonElement Field(string key)=>p.GetProperty(key);
        int Pair(string key,int i)=>Field(key)[i].GetInt32();
        float Read(string key)=>Eval(Field(key),0,previous,1,null);
        int Number(string key)=>checked((int)Read(key));
        if(Field("attr").GetString()!="s,na" || Field("animtype").GetString()!="light" ||
           Field("air.animtype").GetString()!="back" || Field("ground.type").GetString()!="high" ||
           Field("guardflag").GetString()!="m" || Field("hitflag").GetString()!="maf" ||
           Read("ground.cornerpush.veloff")!=0 || Read("air.cornerpush.veloff")!=0)
            throw new ArgumentException("Unproved normal contact category.");
        return new(Number("id"),Field("priority").GetInt32(),Number("damage"),Pair("pausetime",0),Pair("pausetime",1),
            Number("ground.hittime"),Number("ground.slidetime"),Read("ground.velocity"),Pair("getpower",0),
            Pair("givepower",0),Pair("hitsound",0),Pair("hitsound",1),Field("sparkno").GetInt32(),Pair("sparkxy",0),
            Pair("sparkxy",1),Pair("guard.pausetime",0),Pair("guard.pausetime",1),Number("guard.ctrltime"),
            Pair("getpower",1),Pair("givepower",1),Pair("guardsound",0),Pair("guardsound",1),Field("guard.sparkno").GetInt32(),
            Number("air.hittime"),Pair("air.velocity",0),Pair("air.velocity",1),Read("yaccel"));
    }

    private void CheckBank(SourceActualNeutralFrame f)
    {
        var b=f.Variables;
        if(f.State!=_state || f.PreviousState is not (0 or 200 or 205) || f.Facing is not (-1 or 1) ||
           f.VelocityX!=0 || !float.IsFinite(BitConverter.UInt32BitsToSingle(f.PositionX)) ||
           f.ContactFreeze!=0 || f.Hit!=null || b.Count!=60 || b[5]!=0 || b[9]!=0 || b[12]!=0 ||
           b[13]!=0 || f.Owned is not {Float1:0x3f800000})
            throw new ArgumentException("Unproved stationary normal bank.");
    }

    internal void Validate(SourceActualNeutralFrame f,int frame)
    {
        CheckBank(f);
        if(f.Time<1 || f.Time>Duration || f.Time>frame || f.Animation!=200 || f.AirTime!=f.Time ||
           f.Attack is not {} a || a.EntryFrame!=frame-f.Time || a.Juggle!=_juggle || a.SpritePriority!=_priority ||
           a.HitDefSite!=_site || a.ActivatedFrame!=a.EntryFrame ||
           !a.HitDefActive && !_attack.Attack.Take(_attack.Element(f.AirTime)+1).Any(boxes=>boxes.Length!=0))
            throw new ArgumentException("Unproved normal snapshot.");
    }

    internal SourceActualNeutralFrame Step(SourceActualNeutralFrame f,int frame,int seat,SourceRandomFrame random,
        List<SourceActualRequest> requests,SourceOwnedCommonMotionProgram motion,float distance,bool won=false)
    {
        CheckBank(f);
        if(seat is not (0 or 1) || frame<0 || !float.IsFinite(distance) || distance<=0)
            throw new ArgumentException("Unproved normal orientation.");
        if(f.Time==0)
            f=f with{Animation=200,AirTime=0,Attack=new(frame,_juggle,_priority,_site)};
        else Validate(f,frame);
        foreach(var r in _rows.EnumerateArray())
        {
            if(!Enabled(r,f.Time,f.PreviousState,distance,random,won))continue;
            int line=r.GetProperty("line").GetInt32();
            var p=r.GetProperty("effect");
            float Value(string key)=>Eval(p.GetProperty(key),f.Time,f.PreviousState,distance,random,won);
            switch(Kind(r))
            {
                case "velset":
                    if(Value(p.TryGetProperty("x",out _)?"x":"y")!=0)throw new ArgumentException("Moving normal.");
                    break;
                case "turn":throw new ArgumentException("Unexpected crossed normal.");
                case "attackdist":
                    if(f.Time<Duration && GuardDistance(f.Time+1)!=Value("value"))
                        throw new ArgumentException("Normal guard distance drift.");
                    break;
                case "ctrlset":
                    if(f.Time>=Duration || Control(f.Time+1)!=(Value("value")!=0))
                        throw new ArgumentException("Normal control drift.");
                    break;
                case "playsnd":
                    var s=p.GetProperty("sound");
                    requests.Add(new(seat,f.State,line,"sound",s[0].GetInt32(),s[1].GetInt32(),-1));
                    break;
                case "hitdef":
                    if(f.Time!=0 || f.Attack!.ActivatedFrame!=null)throw new ArgumentException("Repeated normal HitDef.");
                    f=f with{Attack=f.Attack with{ActivatedFrame=frame,HitDefActive=true}};
                    requests.Add(new(seat,f.State,line,"hitdef"));
                    break;
                case "changestate":
                    if(f.Time!=Duration || Value("value")!=0 || Value("ctrl")!=1 || motion.Duration(0)!=_idle.Duration)
                        throw new ArgumentException("Unproved normal return.");
                    // The pinned owner's State 0 entry changes the foreign
                    // animation to idle immediately and resets both velocities.
                    var step=motion.EnterStanding(new(motion.Owner,0,0,f.Animation,f.AirTime,
                        f.Facing,f.PositionX,f.VelocityX,0,0));
                    var m=step.After;
                    if(m.Animation!=0 || step.AfterImageTicks!=0 || step.ImmunityTicks!=0)
                        throw new ArgumentException("Unlinked return request.");
                    return f with{State=0,PreviousState=f.State,Animation=m.Animation,AirTime=m.AirTime,
                        Time=m.Time,PositionX=m.PositionX,VelocityX=m.VelocityX,Attack=null};
                default:throw new ArgumentException("Unlinked normal operation.");
            }
        }
        f=f with{Time=f.Time+1,AirTime=f.AirTime+1};
        Validate(f,checked(frame+1));
        return f;
    }

    // Called after the two action runs. Collision uses the element just
    // executed, before the animation cursor advances. Touching edges count.
    internal bool Contact(SourceActualNeutralFrame attacker,SourceActualNeutralFrame receiver)
    {
        // The host consumes this activation on contact. A new HitDef resets
        // the native per-definition targets even when its ID is unchanged
        // (bytecode.go:8610, char.go:865-868, 14159-14164).
        if(attacker.Attack is not {HitDefActive:true} active)return false;
        if(attacker.State!=200 || attacker.Animation!=200 || active.ActivatedFrame!=active.EntryFrame ||
           active.HitDefSite!=_site || attacker.Facing!=-receiver.Facing ||
           attacker.Facing is not (-1 or 1) || receiver.Attack!=null ||
           attacker.Owner!=receiver.Owner || !float.IsFinite(BitConverter.UInt32BitsToSingle(receiver.PositionX)))
            throw new ArgumentException("Unproved normal receiver.");
        Air target;
        if(receiver.State==0 && receiver.Animation==0)target=_idle;
        else if(receiver.State==5001 && receiver.PreviousState==5000 && attacker.PreviousState==200 &&
                receiver.Time>0 && receiver.Time<=Hit.GroundHitTime+1)
        {
            // The shake body's last ChangeAnim restarts the high/light AIR
            // on transfer. State 5001 switches to the held reaction when
            // that AIR expires. Use the current post-movement position.
            bool held=receiver.Time>_reaction.Duration;
            if(receiver.Animation!=(held?5005:5000) ||
               receiver.AirTime!=receiver.Time-(held?_reaction.Duration:0))
                throw new ArgumentException("Unproved re-hit reaction clock.");
            target=held?_held:_reaction;
        }
        else throw new ArgumentException("Unproved normal contact scope.");
        int e=_attack.Element(attacker.AirTime),h=target.Element(receiver.AirTime);
        foreach(var a in _attack.Attack[e])
        foreach(var b in target.Hurt[h])
        {
            var x=a.World(attacker);var y=b.World(receiver);
            if(x.Right>=y.Left && y.Right>=x.Left && a.B>=b.T && b.B>=a.T)return true;
        }
        return false;
    }
}
