using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// Payment carries the existing ground settlement fields. Its legacy integer air
// slots cannot encode every authored normal. Use AirX/AirY for those values.
internal sealed record SourceGroundHit(SourceOwnedHitDef Payment,float AirX,float AirY,
    string GroundType,string AnimType,string GuardFlag,bool Fall,int P2State,
    int EnvShakeTime,int EnvShakeFreq,int EnvShakeAmpl)
{
    internal float CornerPush {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ControllerLine {get;init;}
}

/// <summary>Stationary ground actions from the two pinned libraries.
/// The host selects the command, runs globals, consumes authorized contact,
/// skips paused actions and executes the return destination in the same tick.</summary>
internal sealed partial class SourceGroundNormals
{
    internal const string Digest="0E96FC4AC9B730F6C6B04B4D9A5FDDD7D11A202C356C98781B5D874B489756E2";
    internal const string MultiDigest="07BB40F39756D9DF92EDC55C4C81B1B31B3A01D05C6FF2978B6398903950AFA7";
    internal string Identity {get;private set;}
    private readonly float _attackMul,_receiveMul;
    private readonly int _peerDistance,_ownedDistance;
    private static int Int(JsonElement o,string key)=>o.GetProperty(key).GetInt32();
    private static string Text(JsonElement o,string key)=>o.GetProperty(key).GetString()!;
    private static float Float(uint bits)=>BitConverter.UInt32BitsToSingle(bits);
    private readonly Dictionary<(bool,int),Move> _moves=new();
    private readonly Dictionary<(bool,int),Track> _tracks=new();
    private readonly Dictionary<(bool,int),(int Duration,bool Complete)> _sparks=new();
    private readonly Dictionary<bool,string> _archives=new();
    internal int MinimumGap {get;}
    internal int MultiGap(bool zero,int state)=>Supports(zero,state)?Body(zero,state).MultiGap:0;

    internal readonly record struct Box(int Left,int Top,int Right,int Bottom)
    {
        internal static Box Read(JsonElement e)=>new(e[0].GetInt32(),e[1].GetInt32(),e[2].GetInt32(),e[3].GetInt32());
        internal (float Left,float Right) World(SourceActualNeutralFrame f)
        {
            float x=Float(f.PositionX);
            return f.Facing==1?(x+Left,x+Right):(x-Right,x-Left);
        }
    }

    internal sealed class Track
    {
        private readonly Box[][] _attack,_hurt;
        internal readonly int[] Start;
        internal readonly int Duration;
        internal Track(JsonElement row,bool reaction=false)
        {
            Box[][] Boxes(string key)=>row.GetProperty(key).EnumerateArray()
                .Select(frame=>frame.EnumerateArray().Select(Box.Read).ToArray()).ToArray();
            _hurt=Boxes(reaction?"boxes":"hurt");
            _attack=reaction?_hurt.Select(_=>Array.Empty<Box>()).ToArray():Boxes("attack");
            int[] ticks=row.GetProperty("durations").Deserialize<int[]>()!;
            Start=new int[ticks.Length];
            for(int i=1;i<Start.Length;i++)Start[i]=Start[i-1]+ticks[i-1];
            Duration=ticks[^1]<0?-1:ticks.Sum();
        }

        internal Box[] At(int time,bool attack)
        {
            if(time<=0||Duration>0&&time>Duration)throw new ArgumentException("Invalid ground collision clock.");
            int element=Array.FindLastIndex(Start,n=>n<time);
            return (attack?_attack:_hurt)[element];
        }
    }

    internal SourceGroundNormals(byte[] wire,byte[]? multiWhiff=null)
    {
        ArgumentNullException.ThrowIfNull(wire);
        if(Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unproved ground normals product.");
        using var doc=JsonDocument.Parse(wire);
        var d=doc.RootElement;
        float attack=d.GetProperty("attackPowerMul").GetSingle(),receive=d.GetProperty("receivePowerMul").GetSingle();
        _attackMul=attack;_receiveMul=receive;_peerDistance=Int(d.GetProperty("peer"),"attackDistance");_ownedDistance=Int(d.GetProperty("owned"),"attackDistance");
        int gap=1;
        foreach(bool zero in new[]{true,false})
        {
            var bank=d.GetProperty(zero?"owned":"peer");
            _archives.Add(zero,Text(bank.GetProperty("resources"),"archiveSha256"));
            gap+=Int(bank.GetProperty("constants"),"front");
            foreach(var row in bank.GetProperty("animations").EnumerateArray())
                _tracks.Add((zero,Int(row,"action")),new(row));
            foreach(var row in bank.GetProperty("sparks").EnumerateArray())
                _sparks.Add((zero,Int(row,"action")),(row.GetProperty("durations").Deserialize<int[]>()!.Sum(),
                    row.GetProperty("missing").GetArrayLength()==0));
            foreach(var row in bank.GetProperty("bodies").EnumerateArray())
            {
                int n=Int(row,"state");
                int action=int.Parse(Text(row.GetProperty("header"),"anim"),CultureInfo.InvariantCulture);
                _moves.Add((zero,n),new(zero,row,action,_tracks[(zero,action)],Int(bank,"attackDistance"),attack,receive));
            }
        }
        MinimumGap=gap;
        Identity=multiWhiff==null?Digest:MultiDigest;
        if(multiWhiff!=null)
        {
            if(Convert.ToHexString(SHA256.HashData(multiWhiff))!=MultiDigest)
                throw new ArgumentException("Unproved multi-HitDef whiff product.");
            using var extra=JsonDocument.Parse(multiWhiff);
            var e=extra.RootElement;
            if(Text(e,"archive")!=_archives[false]||Text(e,"baseDigest").ToUpperInvariant()!=Digest)
                throw new ArgumentException("Mismatched ground body owner.");
            var peer=d.GetProperty("peer");
            foreach(var row in e.GetProperty("moves").EnumerateArray())
            {
                int n=Int(row,"state"),action=int.Parse(Text(row.GetProperty("header"),"anim"),CultureInfo.InvariantCulture);
                var track=new Track(row.GetProperty("track"));
                _tracks.Add((false,action),track);
                _moves.Add((false,n),new(false,row,action,track,Int(peer,"attackDistance"),attack,receive,Int(row,"minGap")));
            }
        }
    }

    private Move Body(bool zero,int state)=>_moves.TryGetValue((zero,state),out var m)?m:
        throw new ArgumentException("Unlinked single-hit ground normal.");
    internal bool Supports(bool zero,int state)=>_moves.ContainsKey((zero,state));
    internal string Archive(bool zero)=>_archives[zero];
    internal int EntryLine(bool zero,int state)=>Body(zero,state).Entry;
    internal int Duration(bool zero,int state)=>Body(zero,state).Air.Duration;
    internal int Animation(bool zero,int state)=>Body(zero,state).Action;
    internal string Posture(bool zero,int state)=>Body(zero,state).Type;
    internal int ReturnState(bool zero,int state)=>Body(zero,state).Return;
    internal int Site(bool zero,int state)=>Body(zero,state).Site;
    internal int Activation(bool zero,int state)=>Body(zero,state).Activation;
    internal int Elements(bool zero,int state)=>Body(zero,state).Air.Start.Length;
    internal int AnimTime(bool zero,int state,int tick)
    {
        var m=Body(zero,state);
        return m.Clock(tick)-m.Air.Duration;
    }
    internal int ElementTime(bool zero,int state,int tick,int element)
    {
        var m=Body(zero,state);
        if(element<1||element>m.Air.Start.Length)throw new ArgumentException("Invalid ground element.");
        return m.Clock(tick)-m.Air.Start[element-1];
    }
    internal bool Control(bool zero,int state,int time)
    {
        var m=Body(zero,state);
        return m.Control[m.Clock(time)];
    }
    internal int GuardDistance(bool zero,int state,int time)
    {
        var m=Body(zero,state);
        return m.Distance[m.Clock(time)];
    }
    internal SourceGroundHit Hit(bool zero,int state,int site=0)
    {
        var m=Body(zero,state);
        if(m.Ordered)return m.Sites.TryGetValue(site,out var payload)?payload:
            throw new ArgumentException("Unlinked ordered HitDef site.");
        if(site!=0&&(site!=m.Site||m.MultiGap>0))throw new ArgumentException("Foreign or noncontact ground HitDef site.");
        return m.Hit;
    }

    internal SourceGroundHit Receipt(bool zero,SourceNormalContact item)
    {
        if(Ordered(zero,item.State)!=item.Site.HasValue)
            throw new ArgumentException("Ground receipt authority mismatch.");
        return Hit(zero,item.State,item.Site?.Line??0);
    }
    internal int SparkDuration(bool zero,int action)=>_sparks.TryGetValue((zero,action),out var fx)?fx.Duration:
        throw new ArgumentException("Unlinked ground spark.");
    internal bool SparkComplete(bool zero,int action)=>_sparks.TryGetValue((zero,action),out var fx)&&fx.Complete;

    private sealed class Move
    {
        internal readonly int State,Entry,Action,Site,Activation,Juggle,Priority,Return,MultiGap;
        internal readonly bool Ordered, Sweep, Borrowed;
        internal readonly Dictionary<int,SourceGroundHit> Sites=new();
        internal readonly (int Site,int Tick)[] Activations;
        internal readonly string Type;
        internal readonly Track Air;
        internal readonly SourceGroundHit Hit;
        internal readonly int[] Distance;
        internal readonly bool[] Control;
        internal readonly JsonElement Rows;

        internal Move(bool zero,JsonElement body,int action,Track air,int distance,float attack,float receive,
            int multiGap=0,bool ordered=false,bool sweep=false,bool borrowed=false)
        {
            State=Int(body,"state");
            Ordered=ordered;
            Sweep=sweep;Borrowed=borrowed;
            var header=body.GetProperty("header");
            int Header(string key)=>header.TryGetProperty(key,out var value)
                ?int.Parse(value.GetString()!,CultureInfo.InvariantCulture):0;
            Air=air;
            Action=action;
            Entry=Int(body,"entryLine");
            Type=Text(header,"type");
            Juggle=Header("juggle");
            Priority=Header("sprpriority");
            Rows=body.GetProperty("controllers").Clone();
            MultiGap=multiGap;
            var hitRows=Rows.EnumerateArray().Where(c=>Text(c,"kind")=="hitdef").ToArray();
            if(sweep?hitRows.Length!=1:!ordered&&MultiGap==0&&hitRows.Length!=1||(ordered||MultiGap>0)&&(zero||hitRows.Length<2))
                throw new ArgumentException("Unproved ground activations.");
            var hit=hitRows[0];
            Site=Int(hit,"line");
            Hit=sweep?SweepPayload(zero,hit.GetProperty("effect"),attack,receive):Payload(zero,hit.GetProperty("effect"),attack,receive);
            if(ordered)
                foreach(var row in hitRows)
                    Sites.Add(Int(row,"line"),(sweep?SweepPayload(zero,row.GetProperty("effect"),attack,receive):Payload(zero,row.GetProperty("effect"),attack,receive))
                        with{ControllerLine=Int(row,"line")});
            // Identify candidate animation sites with neutral observations.
            // Real activation still evaluates every predicate at execution.
            Activations=hitRows.Select(row=>(Site:Int(row,"line"),
                Tick:Enumerable.Range(0,air.Duration).Single(t=>Enabled(row,t,0,1,null)))).ToArray();
            Activation=Activations[0].Tick;
            if(Activations.Select(x=>x.Tick).Distinct().Count()!=Activations.Length||
               !Activations.Select(x=>x.Tick).SequenceEqual(Activations.Select(x=>x.Tick).Order()))
                throw new ArgumentException("Unproved multi-HitDef order.");
            var leave=Rows.EnumerateArray().Single(c=>Text(c,"kind")=="changestate");
            Return=(int)Eval(leave.GetProperty("effect").GetProperty("value"),air.Duration,0,1,null);
            if(Return is not (0 or 11)||!Enabled(leave,air.Duration,0,1,null))
                throw new ArgumentException("Unlinked ground normal destination.");
            Distance=new int[air.Duration+1];Control=new bool[air.Duration+1];
            Distance[0]=distance;
            for(int t=0;t<air.Duration;t++)
            {
                Distance[t+1]=Distance[t];Control[t+1]=Control[t];
                foreach(var row in Rows.EnumerateArray())
                {
                    string kind=Text(row,"kind");
                    if(kind is not ("ctrlset" or "attackdist")||!Enabled(row,t,0,1,null))continue;
                    int value=(int)Eval(row.GetProperty("effect").GetProperty("value"),t,0,1,null);
                    if(kind=="ctrlset")Control[t+1]=value!=0;
                    else Distance[t+1]=value;
                }
            }
        }

        internal int Clock(int tick)=>tick>=0&&tick<=Air.Duration?tick:
            throw new ArgumentException("Invalid ground animation clock.");

        internal bool Enabled(JsonElement row,int tick,int previous,float distance,SourceRandomFrame? random,
            int contact=0,bool guarded=false,string posture="S")
        {
            bool Pass(JsonElement e)=>Eval(e,tick,previous,distance,random,contact,guarded,posture)!=0;
            return row.GetProperty("all").EnumerateArray().All(Pass)&&row.GetProperty("group").EnumerateArray().All(Pass);
        }

        // Source variables are specialized only after CheckBank proves them.
        internal float Eval(JsonElement e,int tick,int previous,float distance,SourceRandomFrame? random,
            int contact=0,bool guarded=false,string posture="S")
        {
            var args=e.GetProperty("args");
            float Arg(int i)=>Eval(args[i],tick,previous,distance,random,contact,guarded,posture);
            string op=Text(e,"value");
            static float Flag(bool value)=>value?1:0;
            switch(Text(e,"kind"))
            {
                case "number":return float.Parse(op,CultureInfo.InvariantCulture);
                case "symbol":return op switch
                {
                    "time"=>tick,"animtime"=>tick-Air.Duration,"prevstateno"=>previous,"p2dist x"=>distance,
                    "win"=>0,"random" when random!=null=>random.Next(),
                    "stateno" when Ordered=>State,
                    "movehit" when Ordered=>guarded?0:contact,
                    "movecontact" when Ordered=>contact,
                    "p2statetype" when Ordered=>posture switch{"S"=>0,"C"=>2,"A"=>1,
                        _=>throw new ArgumentException("Unlinked target posture.")},
                    "movecontact" when MultiGap>0=>0,
                    "p2statetype" when MultiGap>0=>0, // stationary S only, validated by host
                    _=>throw new ArgumentException("Unknown ground trigger.")
                };
                case "string" when (Ordered||MultiGap>0)&&op=="A":return 1;
                case "call" when Ordered&&op=="animelemtime":return tick-Air.Start[checked((int)Arg(0))-1];
                case "call" when op=="ceil":return MathF.Ceiling(Arg(0));
                case "call" when op=="var"&&Arg(0) is 5 or 9 or 12 or 13:return 0;
                case "call" when op=="fvar"&&Arg(0)==1:return 1;
                case "interval" when op=="=[)":
                    float v=Arg(0);return Flag(v>=Arg(1)&&v<Arg(2));
                case "unary" when op=="!":return Flag(Arg(0)==0);
                case "unary" when op=="-":return -Arg(0);
                case "legacy-animelem":
                    int delta=tick-Air.Start[checked((int)Arg(0))-1];
                    if(op=="=")return Flag(delta==Arg(1));
                    if(op==">=")return Flag(delta>=Arg(1));
                    break;
                case "binary":
                    float a=Arg(0),b=Arg(1);
                    return op switch
                    {
                        "="=>Flag(a==b),"<"=>Flag(a<b),"||"=>Flag(a!=0||b!=0),
                        "!=" when Ordered||MultiGap>0=>Flag(a!=b),"&&" when Ordered||MultiGap>0=>Flag(a!=0&&b!=0),
                        ">=" when Ordered=>Flag(a>=b),
                        "%"=>a%b,"+"=>a+b,"-"=>a-b,"*"=>a*b,"/"=>a/b,
                        _=>throw new ArgumentException("Unknown ground operator.")
                    };
            }
            throw new ArgumentException("Unlinked ground expression.");
        }

        private SourceGroundHit SweepPayload(bool zero,JsonElement p,float attack,float receive)
        {
            float Value(string key,int fallback=0)=>p.TryGetProperty(key,out var e)?Eval(e,0,0,1,null):fallback;
            int N(string key,int fallback=0)=>checked((int)Value(key,fallback));
            int Pair(string key,int i)=>checked((int)Eval(p.GetProperty(key)[i],0,0,1,null));
            float PairFloat(string key,int i)=>Eval(p.GetProperty(key)[i],0,0,1,null);
            int[] Sound(string key)=>Text(p,key)[1..].Split(',').Select(x=>int.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            int Spark(string key)=>int.Parse(Text(p,key)[1..],CultureInfo.InvariantCulture);
            if(Text(p,"ground.type")!="Trip"||N("fall")!=1||Text(p,"guardflag")!="L")
                throw new ArgumentException("Unproved sweep HitDef.");
            int damage=N("damage"),slide=N("guard.slidetime",N("ground.slidetime"));
            int attackPower=zero?Pair("getpower",0):(int)(damage*attack);
            int receivePower=zero?Pair("givepower",0):(int)(damage*receive);
            var sound=Sound("hitsound");var guard=Sound("guardsound");
            float vx=Value("guard.velocity");
            // Actual launch is independent of guard push and belongs to the
            // authenticated sweep reaction profile, never the guard clock.
            var payment=new SourceOwnedHitDef(N("id"),zero?int.Parse(Text(p,"priority").Split(',')[0]):4,damage,
                Pair("pausetime",0),Pair("pausetime",1),N("ground.hittime"),slide,vx,
                attackPower,receivePower,sound[0],sound[1],Spark("sparkno"),Pair("sparkxy",0),Pair("sparkxy",1),
                Pair(zero?"guard.pausetime":"pausetime",0),Pair(zero?"guard.pausetime":"pausetime",1),
                N("guard.ctrltime",slide),zero?Pair("getpower",1):attackPower/2,zero?Pair("givepower",1):receivePower/2,
                guard[0],guard[1],Spark("guard.sparkno"),N("air.hittime",20),int.MinValue,int.MinValue,Value("yaccel"));
            return new(payment,PairFloat("ground.velocity",0),PairFloat("ground.velocity",1),"trip","light","l",true,0,0,60,-4)
                {CornerPush=zero?Value("guard.cornerpush.veloff"):vx*1.3f};
        }

        private SourceGroundHit Payload(bool zero,JsonElement p,float attack,float receive)
        {
            int Q(string key,int index)=>p.GetProperty(key)[index].GetInt32();
            int Number(string key,int fallback=0)=>p.TryGetProperty(key,out var value)
                ?checked((int)Eval(value,0,0,1,null)):fallback;
            float Value(string key)=>Eval(p.GetProperty(key),0,0,1,null);
            float airX=p.GetProperty("air.velocity")[0].GetSingle(),airY=p.GetProperty("air.velocity")[1].GetSingle();
            // The integer fields are only meaningful when representable.
            static int Legacy(float v)=>v==MathF.Truncate(v)?(int)v:int.MinValue;
            int damage=Number("damage"),slide=Number("ground.slidetime");
            int attackPower=zero?Q("getpower",0):(int)(damage*attack);
            int receivePower=zero?Q("givepower",0):(int)(damage*receive);
            float vx=Value("ground.velocity");
            // char.go:930-945,1030-1042. WinMUGEN defaults guard hit time
            // to ground slide time. Guard power halves the truncated award.
            var payment=new SourceOwnedHitDef(Number("id"),Int(p,"priority"),damage,Q("pausetime",0),
                Q("pausetime",1),Number("ground.hittime"),slide,vx,attackPower,receivePower,
                Q("hitsound",0),Q("hitsound",1),Int(p,"sparkno"),Q("sparkxy",0),Q("sparkxy",1),
                Q(zero?"guard.pausetime":"pausetime",0),Q(zero?"guard.pausetime":"pausetime",1),
                Number("guard.ctrltime",slide),zero?Q("getpower",1):attackPower/2,
                zero?Q("givepower",1):receivePower/2,Q("guardsound",0),Q("guardsound",1),
                Int(p,"guard.sparkno"),Number("air.hittime"),Legacy(airX),Legacy(airY),zero?Value("yaccel"):.35f);
            return new(payment,airX,airY,Text(p,"ground.type"),Text(p,"animtype"),Text(p,"guardflag"),
                Borrowed&&Int(p,"fall")==1,Borrowed?Int(p,"p2stateno"):0,Number("envshake.time"),Number("envshake.freq",60),Number("envshake.ampl",-4))
                {CornerPush=zero?Value("ground.cornerpush.veloff"):vx*1.3f};
        }
    }

    private static bool Owner(bool zero,SourceActualNeutralFrame f)=>zero?
        f.Owner==SourceActualNeutralProgram.BattleDigest&&f.Owned!=null:
        f.Owner==SourceActualNeutralProgram.ForeignReceiverOwner&&f.Owned==null;

    private static void CheckBank(bool zero,SourceActualNeutralFrame f,bool buffered,bool sweep=false)
    {
        var b=f.Variables;
        if(!Owner(zero,f)||f.PreviousState!=(buffered?200:f.State>=400?11:0)||
           f.Facing is not (-1 or 1)||f.VelocityX!=0||!float.IsFinite(Float(f.PositionX))||
           f.Hit!=null||b.Count!=60||f.ContactFreeze<0||
           (zero?(b[5]!=0||b[9]!=0&&!(sweep&&b[9]==1&&f.Attack is {ActivatedFrame:not null,HitDefActive:false})||b[12]!=0||b[13]!=0||b[59]!=0||f.Owned!.Float1!=0x3f800000):b[20]!=0))
            throw new ArgumentException("Unsupported stationary attack bank.");
    }

    private static void Cursor(Move m,SourceActualNeutralFrame f)
    {
        if(m.Ordered)
        {
            // Chronology and prior activations are verified against the
            // directed ledger before either actor's action slot starts.
            if(f.Attack is not {} cursor||f.Time<1||f.Time>m.Air.Duration||f.Animation!=m.Action||
               f.AirTime!=f.Time||cursor.EntryFrame<0||cursor.Juggle!=m.Juggle||
               cursor.SpritePriority!=m.Priority||!m.Sites.ContainsKey(cursor.HitDefSite))
                throw new ArgumentException("Invalid ordered attack cursor.");
            return;
        }
        if(m.MultiGap>0)
        {
            var latest=m.Activations.Where(x=>x.Tick<f.Time).ToArray();
            int site=latest.Length==0?m.Site:latest[^1].Site;
            if(f.Attack is not {} multi||f.Time<1||f.Time>m.Air.Duration||f.Animation!=m.Action||
               f.AirTime!=f.Time||multi.EntryFrame<0||multi.Juggle!=m.Juggle||multi.SpritePriority!=m.Priority||
               multi.HitDefSite!=site||multi.ActivatedFrame!=(latest.Length==0?null:checked(multi.EntryFrame+latest[^1].Tick))||
               multi.HitDefActive!=(latest.Length>0)||f.ContactFreeze!=0)
                throw new ArgumentException("Unproved multi-HitDef whiff cursor.");
            return;
        }
        if(f.Attack is not {} a||f.Time<1||f.Time>m.Air.Duration||f.Animation!=m.Action||
           f.AirTime!=f.Time||a.EntryFrame<0||a.Juggle!=m.Juggle||a.SpritePriority!=m.Priority||
           a.HitDefSite!=m.Site||a.ActivatedFrame!=(f.Time>m.Activation?checked(a.EntryFrame+m.Activation):null)||
           a.HitDefActive&&!a.ActivatedFrame.HasValue||f.ContactFreeze>0&&(!a.ActivatedFrame.HasValue||a.HitDefActive))
            throw new ArgumentException("Unproved single-hit attack cursor.");
        if(a.ActivatedFrame!=null&&!a.HitDefActive&&
           !Enumerable.Range(m.Activation+1,f.Time-m.Activation).Any(t=>m.Air.At(t,true).Length>0))
            throw new ArgumentException("Spent ground HitDef before the first attack box.");
    }

    internal void Validate(bool zero,SourceActualNeutralFrame f,int frame,int frozenTicks=0,bool? guarded=null,bool buffered=false)
    {
        var m=Body(zero,f.State);
        CheckBank(zero,f,buffered,m.Sweep||m.Borrowed);
        Cursor(m,f);
        var a=f.Attack!;
        if(m.Ordered)
        {
            if(frozenTicks<0||(long)a.EntryFrame+f.Time+frozenTicks!=frame)
                throw new ArgumentException("Ordered action clock drift.");
            return;
        }
        // The hit frame itself consumes the first WinMUGEN pause tick.
        // Until contact, and for a whiff, this action has no pause budget.
        var h=m.Hit.Payment;
        bool spent=a.ActivatedFrame.HasValue&&!a.HitDefActive;
        long total=(long)frozenTicks+f.ContactFreeze;
        bool payment=guarded!=true&&total==Math.Max(h.Pause-1,0);
        bool guard=guarded!=false&&total==Math.Max(h.GuardPause-1,0);
        if(frame<0||frozenTicks<0||(long)a.EntryFrame+f.Time+frozenTicks!=frame||
           (spent?!payment&&!guard:total!=0||guarded==true)||
           f.ContactFreeze>0&&m.Air.At(f.Time,true).Length==0)
            throw new ArgumentException("Invalid elapsed ground normal time.");
    }

    internal bool Step(bool zero,ref SourceActualNeutralFrame f,int frame,int seat,float distance,
        SourceRandomFrame random,List<SourceActualRequest> requests,int moveContact=0,bool guarded=false,bool buffered=false,
        string posture="S",Action<int,string,int,int>? effect=null)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(requests);
        var m=Body(zero,f.State);
        CheckBank(zero,f,buffered,m.Sweep||m.Borrowed);
        if(seat is not (0 or 1)||frame<0||!float.IsFinite(distance)||distance<=0||
           f.ContactFreeze!=0||moveContact<0||guarded&&moveContact==0||
           m.MultiGap>0&&(moveContact!=0||guarded||buffered||distance<m.MultiGap)||
           m.Ordered&&(buffered||posture is not("S" or "C")&&!(m.Sweep&&moveContact>0&&!guarded&&posture is "A" or "L")||effect==null))
            throw new ArgumentException("Unproved ground normal execution.");
        if(f.Time==0)
        {
            if(f.Attack!=null||moveContact!=0)throw new ArgumentException("Stale ground activation.");
            f=f with{Animation=m.Action,AirTime=0,Attack=new(frame,m.Juggle,m.Priority,m.Site)};
        }
        else if(f.Attack is {} attack)Validate(zero,f,frame,frame-attack.EntryFrame-f.Time,guarded,buffered);
        else throw new ArgumentException("Missing ground normal cursor.");
        int tick=f.Time,previous=f.PreviousState;
        // Evaluate all reachable triggers in authored order even on the
        // return tick. Random in TriggerAll precedes the AnimElem test.
        foreach(var row in m.Rows.EnumerateArray())
        {
            if(!m.Enabled(row,tick,previous,distance,random,moveContact,guarded,posture))continue;
            int line=Int(row,"line");
            var p=row.GetProperty("effect");
            float Read(string key)=>m.Eval(p.GetProperty(key),tick,previous,distance,random);
            switch(Text(row,"kind"))
            {
                case "width" when m.Ordered:
                    effect!(line,"width",p.GetProperty("value")[0].GetInt32(),p.GetProperty("value")[1].GetInt32());
                    break;
                case "hitby" when m.Ordered:
                    if(Text(p,"value")!="SCA"||Int(p,"time")!=1)
                        throw new ArgumentException("Unlinked HitBy filter.");
                    effect!(line,"hitby",7,Int(p,"time"));
                    break;
                case "velset":
                    if(Read(p.TryGetProperty("x",out _)?"x":"y")!=0)
                        throw new ArgumentException("Moving attack outside ground scope.");
                    break;
                case "turn":throw new ArgumentException("Unexpected crossed ground normal.");
                case "attackdist":
                    if(tick<m.Air.Duration&&m.Distance[tick+1]!=Read("value"))
                        throw new ArgumentException("Ground attack distance drift.");
                    break;
                case "ctrlset":
                    if(tick>=m.Air.Duration||m.Control[tick+1]!=(Read("value")!=0))
                        throw new ArgumentException("Ground attack control drift.");
                    break;
                case "playsnd":
                    var sample=p.GetProperty("sound");
                    requests.Add(new(seat,f.State,line,"sound",sample[0].GetInt32(),sample[1].GetInt32(),-1));
                    break;
                case "hitdef":
                    if(m.MultiGap>0||m.Ordered)
                    {
                        if(!m.Activations.Contains((line,tick)))
                            throw new ArgumentException("Unproved second ground activation.");
                        f=f with{Attack=f.Attack! with{HitDefSite=line,ActivatedFrame=frame,HitDefActive=true}};
                    }
                    else
                    {
                        if(tick!=m.Activation||f.Attack!.ActivatedFrame!=null)
                            throw new ArgumentException("Repeated ground activation.");
                        f=f with{Attack=f.Attack with{ActivatedFrame=frame,HitDefActive=true}};
                    }
                    requests.Add(new(seat,f.State,line,"hitdef"));
                    break;
                case "changestate":
                    if(tick!=m.Air.Duration||Read("value")!=m.Return||Read("ctrl")!=1)
                        throw new ArgumentException("Unlinked ground return.");
                    f=f with{State=m.Return,PreviousState=f.State,Time=0,Attack=null};
                    return true;
                default:throw new ArgumentException("Unlinked ground controller.");
            }
        }
        f=f with{Time=tick+1,AirTime=tick+1};
        Cursor(m,f);
        return false;
    }

    // Committed ticks are one past the displayed element. Use the current
    // guard AIR even when the guard posture has already switched.
    internal bool Contact(bool zero,SourceActualNeutralFrame attacker,SourceActualNeutralFrame target,bool buffered=false)
    {
        if(attacker.Attack is not {HitDefActive:true})return false;
        var m=Body(zero,attacker.State);
        CheckBank(zero,attacker,buffered,m.Sweep||m.Borrowed);
        Cursor(m,attacker);
        bool pose=target.State switch
        {
            0 or 10 or 11 or 12=>target.Animation==target.State,
            20=>target.Animation is 20 or 21,
            120=>target.Animation is 120 or 121,
            130 or 131=>target.Animation is 130 or 131 or 150 or 151,
            140=>target.Animation is 140 or 141,
            5001 when m.Ordered=>target.Animation is >=5000 and <=5017,
            151 or 153 when m.Ordered=>target.Animation is 150 or 151,
            _=>false
        };
        if(!pose||target.Attack!=null||!Owner(!zero,target)||target.Facing!=-attacker.Facing||
           !float.IsFinite(Float(target.PositionX))||
           (Float(target.PositionX)-Float(attacker.PositionX))*attacker.Facing<MinimumGap||
           !_tracks.TryGetValue((!zero,target.Animation),out var other))
            throw new ArgumentException("Unproved ground target, orientation or separation.");
        if(m.MultiGap>0&&(target.State!=0||target.VelocityX!=0||
           (Float(target.PositionX)-Float(attacker.PositionX))*attacker.Facing<m.MultiGap))
            throw new ArgumentException("Unproved multi-HitDef whiff geometry.");
        var attack=m.Air.At(attacker.AirTime,true);
        var hurt=other.At(target.AirTime,false);
        if(!Overlap(attacker,target,attack,hurt))return false;
        if(m.MultiGap>0)throw new ArgumentException("Unproved multi-HitDef contact.");
        return true;
    }
}
