using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

internal readonly record struct SourceRootThrowAction(bool Control,bool Activate,bool Returned,int Damage,
    bool Release,int Immunity,int Width,bool Bound,bool Explod);

/// <summary>Grounded throw versus a standing root. The match owns the physical
/// input, ordered -1 pass, relationship, payment, pause and airborne release.
/// Receiver ChangeAnim2 reads the thrower's AIR with the receiver's sprites.</summary>
internal sealed class SourceRootThrow
{
    internal const string Digest="303FFC5BF8EBFAA89FEADAE82267219CF5BEE500FAB39704B26D8FDBFBE41E4A";
    private sealed record Clock(int[] Start,int Duration);
    private readonly Dictionary<int,Clock> _air=new();
    private readonly SourceGroundNormals.Track _attack,_hurt;
    private readonly Dictionary<int,Body> _states=new();
    private readonly JsonElement _entry;
    private readonly string _own,_peer;
    private readonly int _maxPower,_front,_width,_bindTick,_changeTick,_firstAir,_nextAir;
    private readonly JsonElement _damage;
    private readonly record struct View(int Time,int Previous,int Animation,int Tick,int Enemy,
        float Distance=0,SourceActualNeutralFrame? Actor=null);
    private sealed record Body(int Animation,int Power,int Priority,JsonElement Sites);
    private static string Text(JsonElement e,string key)=>e.GetProperty(key).GetString()!;
    private static int Int(JsonElement e,string key)=>e.GetProperty(key).GetInt32();
    private static uint Bits(float n)=>BitConverter.SingleToUInt32Bits(n);
    private static float Float(uint bits)=>BitConverter.UInt32BitsToSingle(bits);
    private static int Value(JsonElement h,string key)=>h.TryGetProperty(key,out var e)
        ?int.Parse(e.GetString()!,CultureInfo.InvariantCulture):0;

    internal string Archive(bool zero)=>zero?_own:_peer;
    internal string Command {get;}
    internal string CommandOwner {get;}
    internal int Window {get;}
    internal int Buffer {get;}
    internal int EntryLine=>Int(_entry,"line");
    internal int EntryState=>Int(_entry,"target");
    internal int EntryPower=>_states[EntryState].Power;
    internal int Site {get;}
    internal int HitId {get;}
    internal int HitPriority {get;}
    internal int TargetState {get;}
    internal int OwnerState {get;}
    internal int ReleaseState {get;}
    internal int ActivationTick {get;}
    internal int DamageSite {get;}
    internal int DamageTick {get;}
    internal int ReleaseTick {get;}
    internal int BindX {get;}
    internal int BindY {get;}
    internal int ExplodTick {get;}
    internal int ExplodAction {get;}
    internal int ExplodDuration=>Duration(ExplodAction);
    internal int Distance {get;}
    internal int CaptureDistance {get;}
    internal int MinimumGap=>_front+1;
    internal int SpritePriority(int state)=>_states[state].Priority;

    internal SourceRootThrow(byte[] wire)
    {
        ArgumentNullException.ThrowIfNull(wire);
        if(Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unproved root throw library.");
        using var doc=JsonDocument.Parse(wire);
        var d=doc.RootElement;
        _own=Text(d.GetProperty("owned"),"archiveSha256");
        _peer=Text(d.GetProperty("peer"),"archiveSha256");
        var cmd=d.GetProperty("command");
        _entry=cmd.GetProperty("entry").Clone();
        Command=Text(cmd,"name");
        CommandOwner=Text(cmd,"owner");
        var variants=cmd.GetProperty("variants").EnumerateArray().ToArray();
        Window=variants.Select(c=>Int(c,"time")).Distinct().Single();
        Buffer=variants.Select(c=>Int(c,"buffer")).Distinct().Single();
        if(!variants.Select(c=>c.GetProperty("steps")[3].GetString()).SequenceEqual(new[]{"a","b"}))
            throw new ArgumentException("Unproved throw buttons.");
        var constants=d.GetProperty("attacker");
        _maxPower=Int(constants,"power");
        _front=Int(constants,"front")+Int(d.GetProperty("receiver"),"front");
        CaptureDistance=Int(constants,"distance");
        var animations=d.GetProperty("animations").EnumerateArray().ToDictionary(row=>Int(row,"action"));
        _attack=new(animations[EntryState]);
        _hurt=new(animations[0]);
        foreach(var (n,row) in animations)
        {
            if(Text(row,"airOwner")!=(n==0?"peer":"owned")||
               Text(row,"spriteOwner")!=(n is 0 or 1503 or 1504?"peer":"owned"))
                throw new ArgumentException("Wrong throw AIR ownership.");
            var times=row.GetProperty("durations").Deserialize<int[]>()!;
            int[] start=new int[times.Length];
            for(int i=1;i<start.Length;i++)start[i]=start[i-1]+times[i-1];
            _air.Add(n,new(start,times[^1]<0?-1:times.Sum()));
        }
        foreach(var row in d.GetProperty("bodies").EnumerateArray())
        {
            var h=row.GetProperty("header");
            _states.Add(Int(row,"state"),new(Value(h,"anim"),Value(h,"poweradd"),Value(h,"sprpriority"),
                row.GetProperty("controllers").Clone()));
        }

        JsonElement SiteOf(int state,string kind)=>_states[state].Sites.EnumerateArray().Single(c=>Text(c,"kind")==kind);
        JsonElement Effect(int state,string kind)=>SiteOf(state,kind).GetProperty("effect");
        var site=SiteOf(EntryState,"hitdef");
        var hit=site.GetProperty("effect");
        Site=Int(site,"line");
        HitId=Int(hit,"id");
        HitPriority=Int(hit,"priority");
        OwnerState=Int(hit,"p1stateno");
        TargetState=Int(hit,"p2stateno");
        Distance=Int(Effect(EntryState,"attackdist"),"value");
        _width=Effect(OwnerState,"width").GetProperty("edge")[0].GetInt32();
        var bind=Effect(OwnerState,"targetbind");
        BindX=bind.GetProperty("pos")[0].GetInt32();
        BindY=bind.GetProperty("pos")[1].GetInt32();
        DamageSite=Int(SiteOf(OwnerState,"targetlifeadd"),"line");
        _damage=Effect(OwnerState,"targetlifeadd").GetProperty("value");
        ReleaseState=Int(Effect(OwnerState,"targetstate"),"value");
        ExplodAction=Int(Effect(OwnerState,"explod"),"anim");
        var changes=_states[TargetState].Sites.EnumerateArray().Where(c=>Text(c,"kind")=="changeanim2").ToArray();
        _firstAir=Int(changes[0].GetProperty("effect"),"value");
        _nextAir=Int(changes[1].GetProperty("effect"),"value");

        // Resolve the local event clocks by evaluating their source triggers.
        // They are validation bounds. The runner evaluates every site again.
        int Event(int state,JsonElement c,int enemy)
        {
            var anim=_states[state].Animation;
            return 1+Enumerable.Range(0,Duration(anim)).Single(t=>Enabled(c,new(t,0,anim,t,enemy)));
        }
        ActivationTick=Event(EntryState,site,0);
        _bindTick=Event(OwnerState,SiteOf(OwnerState,"targetbind"),TargetState);
        DamageTick=Event(OwnerState,SiteOf(OwnerState,"targetlifeadd"),TargetState);
        ExplodTick=Event(OwnerState,SiteOf(OwnerState,"explod"),TargetState);
        ReleaseTick=Event(OwnerState,SiteOf(OwnerState,"targetstate"),TargetState);
        _changeTick=1+Enumerable.Range(0,ReleaseTick).Single(t=>Enabled(changes[1],new(t,5000,_firstAir,t,OwnerState)));
        if(_bindTick!=1||Int(bind,"time")!=1||BindY!=0||BindX>_width||Duration(_firstAir)!=-1||
           DamageTick>=ReleaseTick||ReleaseTick-_changeTick>Duration(_nextAir)||
           ReleaseState!=Int(d.GetProperty("release"),"state")||
           ReleaseState!=Int(Effect(TargetState,"changestate"),"value"))
            throw new ArgumentException("Unlinked throw timing or release.");
    }

    internal void ValidateEntry(JsonElement negative)
    {
        var m=negative.EnumerateArray().Where(c=>Int(c,"line")==EntryLine).ToArray();
        if(m.Length!=1||Text(m[0],"kind")!="changestate"||
           new[]{"all","groups"}.Any(k=>m[0].GetProperty(k).GetRawText()!=_entry.GetProperty(k).GetRawText())||
           m[0].GetProperty("effect") is {ValueKind:JsonValueKind.Object} e&&Int(e,"target")!=EntryState)
            throw new ArgumentException("Throw CMD controller mismatch.");
    }

    private Clock Air(int id)=>_air.TryGetValue(id,out var a)?a:
        throw new ArgumentException("Unknown throw animation.");
    internal int Duration(int animation)=>Air(animation).Duration;
    internal int Elements(int animation)=>Air(animation).Start.Length;
    internal int AnimTime(int animation,int tick)
    {
        int end=Duration(animation);
        if(tick<0||end>=0&&tick>end||tick==int.MaxValue)throw new ArgumentException("Invalid throw AIR clock.");
        return tick-end; // A terminal hold gives AnimTime = CurTime + 1.
    }
    internal int ElementTime(int animation,int tick,int element)
    {
        _=AnimTime(animation,tick);
        if(element<1||element>Elements(animation))throw new ArgumentException("Unknown throw element.");
        return tick-Air(animation).Start[element-1];
    }
    internal (int Current,int Drawn) ElementsAt(int animation,int tick)
    {
        if(tick<=0)throw new ArgumentException("No committed throw element.");
        int Element(int time)=>AnimTime(animation,time)==0?1:Array.FindLastIndex(Air(animation).Start,v=>v<=time)+1;
        return (Element(tick),Element(tick-1));
    }
    internal (bool Control,int Immune) Flags(int state,int tick)
    {
        var body=_states[state];
        var view=new View(tick-1,0,body.Animation,tick-1,0);
        bool control=false;
        int immune=0;
        foreach(var site in body.Sites.EnumerateArray())
        {
            string kind=Text(site,"kind");
            if(kind is not("ctrlset" or "nothitby")||!Enabled(site,view))continue;
            var e=site.GetProperty("effect");
            if(kind=="ctrlset")control=Int(e,"value")!=0;
            else immune=Int(e,"time");
        }
        return (control,immune);
    }

    internal SourceActualNeutralFrame Launch(SourceActualNeutralFrame victim,uint originX)=>
        victim with{State=ReleaseState,PreviousState=TargetState,Time=0,
            Animation=_nextAir,AirTime=ReleaseTick-_changeTick,
            PositionX=SourceFloat32.Add(originX,Bits(-BindX*victim.Facing)),VelocityX=0};

    internal bool Bound(int committed)=>committed==_bindTick;
    internal int Width(int committed)=>committed>0&&committed<=Duration(_states[OwnerState].Animation)?_width:0;

    private bool Enabled(JsonElement site,View v)=>
        site.GetProperty("all").EnumerateArray().All(x=>Eval(x,v)!=0)&&
        site.GetProperty("group").EnumerateArray().All(x=>Eval(x,v)!=0);

    private float Eval(JsonElement node,View v)
    {
        string op=Text(node,"value");
        var args=node.GetProperty("args");
        float Arg(int i)=>Eval(args[i],v);
        static float Flag(bool b)=>b?1:0;
        switch(Text(node,"kind"))
        {
            case "number":return float.Parse(op,CultureInfo.InvariantCulture);
            case "symbol":return op switch
            {
                "time"=>v.Time,"prevstateno"=>v.Previous,"animtime"=>AnimTime(v.Animation,v.Tick),
                "p2stateno"=>v.Enemy,"p2dist x"=>MathF.Truncate(v.Distance),
                "win"=>0, // host admits only live nonlethal settlement
                _=>throw new ArgumentException("Unsupported throw symbol.")
            };
            case "legacy-animelem":
                int age=ElementTime(v.Animation,v.Tick,(int)Arg(0));
                return op switch
                {
                    "="=>Flag(age==Arg(1)),"<"=>Flag(age<Arg(1)),
                    _=>throw new ArgumentException("Unsupported throw AIR trigger.")
                };
            case "interval" when op is "=[]" or "=[)":
                float n=Arg(0);return Flag(n>=Arg(1)&&(op=="=[]"?n<=Arg(2):n<Arg(2)));
            case "unary" when op=="!":return Flag(Arg(0)==0);
            case "unary" when op=="-":return -Arg(0);
            case "call" when op=="ceil":return MathF.Ceiling(Arg(0));
            case "call" when op=="var"&&Arg(0)==5&&v.Actor is {} f:return f.Variables[5];
            case "call" when op=="fvar"&&Arg(0)==1&&v.Actor?.Owned is {} bank:return Float(bank.Float1);
            case "binary":
                float a=Arg(0),b=Arg(1);
                return op switch
                {
                    "="=>Flag(a==b),"!="=>Flag(a!=b),"<"=>Flag(a<b),"+"=>a+b,"*"=>a*b,"/" when b!=0=>a/b,
                    _=>throw new ArgumentException("Unsupported throw operation.")
                };
            default:throw new ArgumentException("Unlinked throw expression.");
        }
    }

    internal int Damage(SourceActualNeutralFrame owner)
    {
        if(owner.Owned==null||owner.Variables.Count!=60||!SourceFloat32.Finite(owner.Owned.Float1))
            throw new ArgumentException("Unproved throw damage bank.");
        float value=-Eval(_damage,new(owner.Time,owner.PreviousState,owner.Animation,owner.AirTime,TargetState,0,owner));
        if(!float.IsFinite(value)||value<=0||value>=int.MaxValue||value!=MathF.Truncate(value))
            throw new ArgumentException("Throw payment outside the live domain.");
        return (int)value;
    }

    private static void Root(SourceActualNeutralFrame f,bool zero)
    {
        if(f.Owner!=(zero?SourceActualNeutralProgram.BattleDigest:SourceActualNeutralProgram.ForeignReceiverOwner)||
           (f.Owned!=null)!=zero||f.Facing is not (-1 or 1)||f.ContactFreeze!=0||
           f.Attack!=null||f.Hit!=null||f.Session!=null||f.Time<0)
            throw new ArgumentException("Unproved throw root.");
        SourceFloat32.Bound(f.PositionX,Bits(160));
    }

    internal void ValidateOwner(SourceActualNeutralFrame owner)
    {
        Root(owner,true);
        if(owner.State!=EntryState&&owner.State!=OwnerState||owner.VelocityX!=0||
           owner.Power<0||owner.Power>_maxPower||owner.Variables.Count!=60)
            throw new ArgumentException("Unknown throw state or velocity.");
        if(owner.State==OwnerState)
        {
            if(owner.PreviousState!=EntryState||owner.Time>0&&160-Float(owner.PositionX)*owner.Facing<_width)
                throw new ArgumentException("Unsupported throw width or origin.");
            if(owner.Time==0)
            {
                if(owner.Animation!=_states[EntryState].Animation||owner.AirTime<ActivationTick||
                   _attack.At(owner.AirTime,true).Length==0)
                    throw new ArgumentException("Invalid acquisition clock.");
                return;
            }
        }
        else if(owner.Time==0)return;
        if(owner.Animation!=_states[owner.State].Animation||owner.AirTime!=owner.Time||owner.Time>Duration(owner.Animation))
            throw new ArgumentException("Throw owner AIR drift.");
    }

    private bool Intersects(SourceActualNeutralFrame owner,SourceActualNeutralFrame target)
    {
        var attack=_attack.At(owner.AirTime,true);
        var hurt=_hurt.At(target.AirTime,false);
        foreach(var a in attack)
        foreach(var b in hurt)
        {
            if(a.Bottom<b.Top||b.Bottom<a.Top)continue;
            var x=a.World(owner);var y=b.World(target);
            if(x.Right>=y.Left&&y.Right>=x.Left)return true;
        }
        return false;
    }

    internal bool Contact(SourceActualNeutralFrame src,SourceActualNeutralFrame target)
    {
        ValidateOwner(src);
        if(src.State!=EntryState||src.Time<ActivationTick)return false;
        Root(target,false);
        if(target.State is >=130 and <=155)return false;
        if(target.State!=0||target.Animation!=0||target.Facing!=-src.Facing||target.VelocityX!=0||
           (Float(target.PositionX)-Float(src.PositionX))*src.Facing<MinimumGap)
            throw new ArgumentException("Unlinked standing throw victim.");
        return Intersects(src,target);
    }

    private uint Place(SourceActualNeutralFrame owner)=>
        SourceFloat32.Add(owner.PositionX,Bits(BindX*owner.Facing));

    private void Held(SourceActualNeutralFrame victim,SourceActualNeutralFrame actor,int time)
    {
        Root(victim,false);
        if(victim.State!=TargetState||victim.PreviousState!=5000||victim.Time!=time||
           time<0||time>=ReleaseTick||victim.VelocityX!=0||victim.Facing!=-actor.Facing)
            throw new ArgumentException("Unproved borrowed throw target.");
        if(time==0)
        {
            if(victim.Animation!=0||(Float(victim.PositionX)-Float(actor.PositionX))*actor.Facing<MinimumGap||
               actor.Time==0&&!Intersects(actor,victim))
                throw new ArgumentException("Unproved captured root position.");
            return;
        }
        bool changed=time>=_changeTick;
        if(victim.PositionX!=Place(actor)||victim.Animation!=(changed?_nextAir:_firstAir)||
           victim.AirTime!=(changed?time-_changeTick+1:time))
            throw new ArgumentException("Borrowed AIR or bind drift.");
    }

    internal void ValidateTarget(SourceActualNeutralFrame victim,SourceActualNeutralFrame actor)
    {
        ValidateOwner(actor);
        if(actor.State!=OwnerState)throw new ArgumentException("Missing throw owner.");
        Held(victim,actor,actor.Time);
    }

    // Called only for a live action tick. The host may pause both roots
    // during the later flight without advancing either AIR or this body.
    internal SourceRootThrowAction StepOwner(ref SourceActualNeutralFrame owner,SourceActualNeutralFrame target,
        int seat,List<SourceActualRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        if(seat is not (0 or 1))throw new ArgumentException("Invalid throw seat.");
        ValidateOwner(owner);
        int state=owner.State,t=owner.Time;
        var body=_states[state];
        if(state==OwnerState&&t<ReleaseTick)Held(target,owner,t);
        if(t==0)
            owner=owner with{Animation=body.Animation,AirTime=0,VelocityX=state==OwnerState?0:owner.VelocityX,
                Power=Math.Min(_maxPower,checked(owner.Power+body.Power))};
        var view=new View(t,owner.PreviousState,owner.Animation,owner.AirTime,target.State,0,owner);
        bool control=false,activate=false,release=false,bound=false,explod=false;
        int immunity=0,width=0,damage=0;
        foreach(var site in body.Sites.EnumerateArray())
        {
            if(!Enabled(site,view))continue;
            var e=site.GetProperty("effect");
            int line=Int(site,"line");
            void Aux(string kind,int a,int b,int c,int d=0)=>
                requests.Add(new(seat,state,line,"aux"){Aux=new(kind,line,a,b,c,d)});
            switch(Text(site,"kind"))
            {
                case "velset":
                    if(e.TryGetProperty("x",out var x))owner=owner with{VelocityX=Bits(x.GetSingle())};
                    else if(Int(e,"y")!=0)throw new ArgumentException("Moving throw entry.");
                    break;
                case "posset":
                    if(Int(e,"y")!=0)throw new ArgumentException("Non-grounded throw owner.");
                    break;
                case "attackdist":
                    if(Int(e,"value")!=Distance)throw new ArgumentException("Unexpected attack distance.");
                    break;
                case "nothitby":
                    if(Text(e,"value")!="SCA")throw new ArgumentException("Unknown throw immunity.");
                    immunity=Int(e,"time");
                    break;
                case "hitdef":
                    if(line!=Site||t+1!=ActivationTick)throw new ArgumentException("Unproved throw activation.");
                    activate=true;
                    requests.Add(new(seat,state,line,"hitdef"));
                    break;
                case "width":
                    width=e.GetProperty("edge")[0].GetInt32();
                    break;
                case "targetbind":
                    if(target.State!=TargetState||!Bound(t+1))throw new ArgumentException("Missing root to bind.");
                    bound=true;
                    break;
                case "playsnd":
                    var sound=e.GetProperty("sound");
                    requests.Add(new(seat,state,line,"sound",sound[0].GetInt32(),sound[1].GetInt32(),Int(e,"channel")));
                    int gain=Int(e,"volume");
                    if(gain!=0)Aux("sound-volume",gain,100+gain*25/128,0);
                    break;
                case "targetlifeadd":
                    if(target.State!=TargetState||t+1!=DamageTick)throw new ArgumentException("Missing payment target.");
                    damage=Damage(owner);
                    break;
                case "envcolor":
                    var rgb=e.GetProperty("value");
                    if(!e.GetProperty("under").GetBoolean())throw new ArgumentException("Unproved color priority.");
                    Aux("envcolor",rgb[0].GetInt32(),rgb[1].GetInt32(),rgb[2].GetInt32(),Int(e,"time"));
                    break;
                case "envshake":
                    Aux("envshake",Int(e,"time"),Int(e,"freq"),Int(e,"ampl"));
                    break;
                case "explod":
                    var pos=e.GetProperty("pos");
                    Aux("explod",Int(e,"anim"),Int(e,"sprpriority"),pos[0].GetInt32(),pos[1].GetInt32());
                    explod=true;
                    break;
                case "targetstate":
                    if(target.State!=TargetState||t+1!=ReleaseTick||Int(e,"value")!=ReleaseState)
                        throw new ArgumentException("Unlinked airborne release.");
                    release=true;
                    view=view with{Enemy=ReleaseState};
                    break;
                case "ctrlset":
                    control=Int(e,"value")!=0;
                    break;
                case "changestate":
                    if(t!=Duration(owner.Animation)||Int(e,"value")!=0||Int(e,"ctrl")!=1)
                        throw new ArgumentException("Unlinked throw return.");
                    owner=owner with{State=0,PreviousState=state,Time=0};
                    return new(true,activate,true,damage,release,immunity,width,bound,explod);
                default:throw new ArgumentException("Unsupported throw controller.");
            }
        }
        owner=owner with{Time=t+1,AirTime=t+1};
        ValidateOwner(owner);
        return new(control,activate,false,damage,release,immunity,width,bound,explod);
    }

    // Owner first. On its explicit TargetState tick the host dispatches
    // the release directly. Otherwise this executes the borrowed state.
    internal bool StepTarget(ref SourceActualNeutralFrame victim,SourceActualNeutralFrame actor)
    {
        Root(victim,false);
        int t=victim.Time;
        if(victim.State!=TargetState||t>=ReleaseTick)throw new ArgumentException("No active throw receiver.");
        if(actor.State==OwnerState)
        {
            ValidateOwner(actor);
            if(actor.Time!=t+1||actor.Time>=ReleaseTick)
                throw new ArgumentException("Invalid throw owner dispatch order.");
            Held(victim,actor,t);
        }
        else Root(actor,true);
        if(t==0)victim=victim with{VelocityX=0};
        foreach(var site in _states[TargetState].Sites.EnumerateArray())
        {
            var distance=(Float(actor.PositionX)-Float(victim.PositionX))*victim.Facing;
            var view=new View(t,victim.PreviousState,victim.Animation,victim.AirTime,actor.State,distance,victim);
            if(!Enabled(site,view))continue;
            var e=site.GetProperty("effect");
            switch(Text(site,"kind"))
            {
                case "turn":
                    victim=victim with{Facing=-victim.Facing,VelocityX=SourceFloat32.Negate(victim.VelocityX)};
                    break;
                case "posset":
                    if(Int(e,"y")!=0)throw new ArgumentException("Non-grounded throw target.");
                    break;
                case "changeanim2":
                    victim=victim with{Animation=Int(e,"value"),AirTime=0};
                    break;
                case "changestate":
                    if(Int(e,"value")!=ReleaseState)throw new ArgumentException("Unknown borrowed release.");
                    victim=victim with{State=ReleaseState,PreviousState=victim.State,Time=0};
                    return true;
                default:throw new ArgumentException("Unsupported borrowed controller.");
            }
        }
        // The one-tick bind snaps X only on its activation. Subsequent
        // frames stay at rest under the target's Physics=N and VelSet=0,0.
        if(Bound(actor.Time))victim=victim with{PositionX=Place(actor)};
        victim=victim with{Time=t+1,AirTime=victim.AirTime+1};
        ValidateTarget(victim,actor);
        return false;
    }
}
