using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

internal readonly record struct SourceGrappleAction(int PowerAdd,int HitAdd,int Damage,
    bool Release,bool Returned);

/// <summary>One captured root. Both positive state programs and the borrowed
/// AIR belong to the thrower. ChangeAnim2 uses the receiver's own sprites.
/// The host owns acquisition, life, power, globals and the two home states.</summary>
internal sealed class SourceGrapple
{
    internal const string Digest="BA1E945C0AF2BD0EADE32855FCE98C81473D2F29CBB3D39E5DD44B073E82BCF0";
    private readonly Dictionary<int,Track> _tracks=new();
    private readonly Dictionary<int,Body> _bodies=new();
    private readonly string _owned,_peer;
    private readonly int _action;
    private readonly Binding[] _bind;
    private readonly int[] _edge;
    private readonly bool[] _turned;
    private readonly uint[] _boundSpeed;
    private readonly record struct Binding(int X,int Y,bool Updated);
    private sealed record Track(int[] Start,int Duration,bool Complete);
    private sealed record Body(JsonElement Header,Site[] Controllers);
    private sealed record Site(int Line,string Kind,JsonElement Effect,Expression Trigger);
    private readonly record struct Input(int Time,int Animation,int Tick,int P2);
    private delegate int Expression(Input input);

    internal int OwnerDuration=>Duration(_action);
    internal int OwnerPower {get;}
    internal int ThrowDamage {get;}
    internal int ReleaseTick {get;}
    internal int ExplodTick {get;}
    internal int TargetState {get;}
    internal int LandingState {get;}
    internal int DamageSite {get;}
    internal int AcquisitionSite {get;}
    internal int SpritePriority {get;}
    internal string Archive(bool zero)=>zero?_owned:_peer;

    private static uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
    private static float Float(uint v)=>BitConverter.UInt32BitsToSingle(v);
    private static int Int(JsonElement o,string key)=>o.GetProperty(key).GetInt32();
    private static string Text(JsonElement o,string key)=>o.GetProperty(key).GetString()!;
    private static int Header(JsonElement o,string key)=>int.Parse(Text(o,key),CultureInfo.InvariantCulture);

    internal SourceGrapple(byte[] wire)
    {
        ArgumentNullException.ThrowIfNull(wire);
        if(Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unproved grapple library.");
        using var doc=JsonDocument.Parse(wire);
        var d=doc.RootElement;
        _owned=Text(d.GetProperty("owned"),"archiveSha256");
        _peer=Text(d.GetProperty("peer"),"archiveSha256");
        AcquisitionSite=Int(d.GetProperty("acquisition"),"line");
        LandingState=Int(d.GetProperty("landing"),"state");
        foreach(var row in d.GetProperty("animations").EnumerateArray())
        {
            int[] times=row.GetProperty("durations").Deserialize<int[]>()!;
            int[] start=new int[times.Length];
            for(int i=1;i<times.Length;i++)start[i]=start[i-1]+times[i-1];
            int action=Int(row,"action");
            if(action is 1013 or 1014&&(Text(row,"airOwner")!="peer"||Text(row,"spriteOwner")!="owned"))
                throw new ArgumentException("Wrong ChangeAnim2 ownership.");
            _tracks.Add(action,new(start,times.Sum(),row.GetProperty("missing").GetArrayLength()==0));
        }
        foreach(var row in d.GetProperty("bodies").EnumerateArray())
        {
            var sites=row.GetProperty("controllers").EnumerateArray().Select(c=>new Site(
                Int(c,"line"),Text(c,"kind"),c.GetProperty("effect").Clone(),Bind(c.GetProperty("trigger")))).ToArray();
            _bodies.Add(Int(row,"state"),new(row.GetProperty("header").Clone(),sites));
        }
        var body=_bodies[1012];
        _action=Header(body.Header,"anim");
        OwnerPower=Header(body.Header,"poweradd");
        SpritePriority=Header(body.Header,"sprpriority");
        var damage=body.Controllers.Single(c=>c.Kind=="targetlifeadd");
        DamageSite=damage.Line;
        ThrowDamage=-Int(damage.Effect,"value");
        var release=body.Controllers.Single(c=>c.Kind=="targetstate");
        TargetState=Int(release.Effect,"value");
        int First(Site site,int p2)=>1+Enumerable.Range(0,OwnerDuration)
            .Single(t=>site.Trigger(new(t,_action,t,p2))!=0);
        ReleaseTick=First(release,1013);
        ExplodTick=body.Controllers.Where(c=>c.Kind=="explod").Select(c=>First(c,LandingState)).Distinct().Single();
        if(First(damage,1013)!=ReleaseTick||ReleaseTick>Duration(1013)||ExplodTick!=ReleaseTick+1)
            throw new ArgumentException("Unproved target release order.");

        // Partial evaluation of deterministic, local AIR conditions only.
        // No sampled frame, position or engine trace is part of the library.
        _bind=new Binding[OwnerDuration+1];
        _edge=new int[OwnerDuration+1];
        _turned=new bool[ReleaseTick];
        _boundSpeed=new uint[ReleaseTick];
        var turn=_bodies[1013].Controllers.Single(c=>c.Kind=="turn");
        for(int t=0;t<OwnerDuration;t++)
        {
            int committed=t+1;
            _bind[committed]=_bind[t] with{Updated=false};
            foreach(var site in body.Controllers)
            {
                if(site.Kind is not ("targetbind" or "width")||site.Trigger(new(t,_action,t,1013))==0)continue;
                var effect=site.Effect;
                if(site.Kind=="width")
                    _edge[committed]=effect.GetProperty("edge")[1].GetInt32();
                else
                {
                    if(committed>=ReleaseTick||Int(effect,"time")!=1||_bind[committed].Updated)
                        throw new ArgumentException("Unproved simultaneous grapple bind.");
                    var pos=effect.GetProperty("pos");
                    _bind[committed]=new(pos[0].GetInt32(),pos[1].GetInt32(),true);
                }
            }
            if(committed>=ReleaseTick)continue;
            bool flip=t!=0&&turn.Trigger(new(t,1013,t,1012))!=0;
            _turned[committed]=_turned[t]^flip;
            // A one-tick TargetBind copies local velocities, including the
            // sign of zero. The receiver's entry VelSet supersedes that copy.
            uint vx=flip?SourceFloat32.Negate(_boundSpeed[t]):_boundSpeed[t];
            _boundSpeed[committed]=t!=0&&Bound(committed)?(_turned[committed]?0:SourceFloat32.Negate(0)):vx;
        }
    }

    private Track Air(int id)=>_tracks.TryGetValue(id,out var value)?value:
        throw new ArgumentException("Unlinked grapple AIR.");
    internal int Duration(int animation)=>Air(animation).Duration;
    internal int Elements(int animation)=>Air(animation).Start.Length;
    internal int AnimTime(int animation,int tick)
    {
        int length=Duration(animation);
        if(tick<0||tick>length)throw new ArgumentException("Invalid grapple AIR clock.");
        return tick-length;
    }
    internal int ElementTime(int animation,int tick,int element)
    {
        _=AnimTime(animation,tick);
        if(element<1||element>Elements(animation))throw new ArgumentException("Invalid grapple AIR element.");
        return tick-Air(animation).Start[element-1];
    }
    internal int ExplodDuration(int animation)=>animation is 7040 or 7045?Duration(animation):
        throw new ArgumentException("Unlinked grapple Explod.");
    internal bool ExplodComplete(int animation)=>animation is 7040 or 7045&&Air(animation).Complete;
    private int Clock(int committed)=>committed>=0&&committed<=OwnerDuration?committed:
        throw new ArgumentException("Invalid grapple action clock.");
    internal int Width(int committed)=>_edge[Clock(committed)];
    internal int BindX(int committed)=>_bind[Clock(committed)].X;
    internal int BindY(int committed)=>_bind[Clock(committed)].Y;
    internal bool Bound(int committed)=>_bind[Clock(committed)].Updated;
    internal uint PositionY(int committed)=>Clock(committed)<ReleaseTick?Bits(BindY(committed)):0;
    internal (int Current,int Drawn) ElementsAt(int animation,int tick)
    {
        if(tick<=0)throw new ArgumentException("No committed grapple element.");
        int Element(int t)=>AnimTime(animation,t)==0?1:Array.FindLastIndex(Air(animation).Start,n=>n<=t)+1;
        return (Element(tick),Element(tick-1));
    }

    private Expression Bind(JsonElement node)
    {
        string kind=Text(node,"kind"),op=Text(node,"value");
        var terms=node.GetProperty("args").EnumerateArray().Select(Bind).ToArray();
        switch(kind)
        {
            case "number":
                int n=int.Parse(op,CultureInfo.InvariantCulture);
                return _=>n;
            case "symbol":return op switch
            {
                "time"=>f=>f.Time,
                "animtime"=>f=>AnimTime(f.Animation,f.Tick),
                "p2stateno"=>f=>f.P2,
                _=>throw new ArgumentException("Unknown grapple trigger.")
            };
            case "legacy-animelem" when op=="=":
                return f=>
                {
                    int i=terms[0](f);
                    // An absent element (the late sound) is not an AIR event.
                    return i>0&&i<=Elements(f.Animation)&&
                        ElementTime(f.Animation,f.Tick,i)==terms[1](f)?1:0;
                };
            case "call" when op=="animelemtime":
                return f=>ElementTime(f.Animation,f.Tick,terms[0](f));
            case "binary":
                return f=>
                {
                    int a=terms[0](f),b=terms[1](f);
                    bool pass=op switch
                    {
                        "="=>a==b,">="=>a>=b,"<"=>a<b,"&&"=>a!=0&&b!=0,
                        _=>throw new ArgumentException("Unknown grapple operator.")
                    };
                    return pass?1:0;
                };
            default:throw new ArgumentException("Unlinked grapple expression.");
        }
    }

    private static void CheckActor(SourceActualNeutralFrame f,bool zero)
    {
        if(f.Owner!=(zero?SourceActualNeutralProgram.BattleDigest:SourceActualNeutralProgram.ForeignReceiverOwner)||
           (f.Owned!=null)!=zero||f.Attack!=null||f.ContactFreeze!=0||f.Hit!=null||f.Session!=null||
           f.Facing is not (-1 or 1)||f.Time<0)
            throw new ArgumentException("Invalid grapple root or owner.");
        SourceFloat32.Bound(f.PositionX,Bits(160));
    }

    internal void ValidateOwner(SourceActualNeutralFrame owner)
    {
        CheckActor(owner,false);
        int time=Clock(owner.Time);
        if(owner.State!=1012||owner.PreviousState!=1010||owner.VelocityX!=0||
           (time==0?owner.Animation!=1010||owner.AirTime is <2 or >6:
            owner.Animation!=_action||owner.AirTime!=time)||
           160+Float(owner.PositionX)*owner.Facing<Width(time))
            throw new ArgumentException("Invalid grapple owner cursor.");
    }

    private static uint Place(SourceActualNeutralFrame owner,int x)=>
        Bits(Math.Clamp(Float(SourceFloat32.Add(owner.PositionX,Bits(owner.Facing*x))),-160,160));

    private void CheckHeld(SourceActualNeutralFrame target,SourceActualNeutralFrame owner,int time)
    {
        CheckActor(target,true);
        if(time<0||time>=ReleaseTick||target.State!=1013||target.Time!=time||
           target.PreviousState is not (0 or 5000 or 5001)||
           target.Facing!=(_turned[time]?owner.Facing:-owner.Facing))
            throw new ArgumentException("Invalid captured root cursor.");
        if(time==0)
        {
            // The acquisition tick retains the home AIR and velocity.
            // The match checks the acquisition position and struck clock.
            if(target.Animation is not (0 or 5011)||target.PreviousState==0&&target.Animation!=0||
               target.AirTime<1||
               target.AirTime>Duration(target.Animation)||!SourceFloat32.Finite(target.VelocityX)||
               (Float(owner.PositionX)-Float(target.PositionX))*target.Facing<=0)
                throw new ArgumentException("Unproved grapple acquisition frame.");
            return;
        }
        if(target.Animation!=1013||target.AirTime!=time||target.PositionX!=Place(owner,BindX(time))||
           target.VelocityX!=_boundSpeed[time])
            throw new ArgumentException("Captured position, velocity or borrowed AIR drift.");
    }

    internal void ValidateTarget(SourceActualNeutralFrame target,SourceActualNeutralFrame owner)
    {
        ValidateOwner(owner);
        CheckHeld(target,owner,owner.Time);
    }

    internal SourceGrappleAction StepOwner(ref SourceActualNeutralFrame owner,SourceActualNeutralFrame target,
        int seat,List<SourceActualRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        if(seat is not (0 or 1))throw new ArgumentException("Invalid grapple seat.");
        ValidateOwner(owner);
        int t=owner.Time;
        if(t<ReleaseTick)CheckHeld(target,owner,t);
        else
        {
            CheckActor(target,true);
            if(target.State is not (5100 or 5101)||t==ReleaseTick&&target.State!=LandingState)
                throw new ArgumentException("Unproved recovery during grapple tail.");
        }
        int power=t==0?OwnerPower:0,damage=0,hits=0;
        bool release=false;
        if(t==0)owner=owner with{Animation=_action,AirTime=0};
        var view=new Input(t,owner.Animation,owner.AirTime,target.State);
        foreach(var site in _bodies[1012].Controllers)
        {
            if(site.Trigger(view)==0)continue;
            var p=site.Effect;
            int line=site.Line;
            void Aux(string kind,int a,int b,int c,int d=0)=>
                requests.Add(new(seat,1012,line,"aux"){Aux=new(kind,line,a,b,c,d)});
            switch(site.Kind)
            {
                case "playsnd":
                    var sound=p.GetProperty("sound");
                    requests.Add(new(seat,1012,line,"sound",sound[0].GetInt32(),sound[1].GetInt32(),Int(p,"channel")));
                    break;
                case "width":
                    if(Width(t+1)!=p.GetProperty("edge")[1].GetInt32())
                        throw new ArgumentException("Unproved grapple width.");
                    break;
                case "hitadd":hits=checked(hits+Int(p,"value"));break;
                case "targetlifeadd":
                    // The match applies target defence and life immediately.
                    damage=checked(damage-Int(p,"value"));
                    break;
                case "targetbind":
                    if(view.P2!=1013||!Bound(t+1))
                        throw new ArgumentException("Unavailable root for TargetBind.");
                    break;
                case "targetstate":
                    if(view.P2!=1013||Int(p,"value")!=TargetState)
                        throw new ArgumentException("Unlinked TargetState.");
                    view=view with{P2=TargetState};
                    release=true;
                    break;
                case "explod":
                    // Postype P2, stage coordinates local to the target.
                    var pos=p.GetProperty("pos");
                    Aux("explod",Int(p,"anim"),Int(p,"sprpriority"),pos[0].GetInt32(),pos[1].GetInt32());
                    break;
                case "envshake":
                    Aux("envshake",Int(p,"time"),Int(p,"freq"),Int(p,"ampl"));
                    break;
                case "turn":
                    owner=owner with{Facing=-owner.Facing,VelocityX=SourceFloat32.Negate(owner.VelocityX)};
                    break;
                case "changestate":
                    if(t!=OwnerDuration||Int(p,"value")!=0||Int(p,"ctrl")!=1)
                        throw new ArgumentException("Unproved owner return.");
                    owner=owner with{PreviousState=owner.State,State=Int(p,"value"),Time=0};
                    return new(power,hits,damage,release,true);
                default:throw new ArgumentException("Unexpected grapple controller.");
            }
        }
        if(release!=(t+1==ReleaseTick)||damage!=(release?ThrowDamage:0))
            throw new ArgumentException("Unproved throw sequence.");
        owner=owner with{Time=t+1,AirTime=t+1};
        ValidateOwner(owner);
        return new(power,hits,damage,release,false);
    }

    // Invoked after the owner action and the target's permitted globals.
    // On TargetState the host has already set 1014/0, retaining AIR 1013.
    // SelfState returns to the receiver's 5100 at Time=0, still this tick.
    internal bool StepTarget(ref SourceActualNeutralFrame target,SourceActualNeutralFrame owner)
    {
        ValidateOwner(owner);
        int time=owner.Time;
        bool releasing=time==ReleaseTick;
        if(time<1||time>ReleaseTick)throw new ArgumentException("No captured target at this age.");
        if(releasing)
        {
            CheckActor(target,true);
            if(target.State!=TargetState||target.Time!=0||target.PreviousState!=1013||
               target.Animation!=1013||target.AirTime!=time-1||
               target.Facing!=(_turned[time-1]?owner.Facing:-owner.Facing)||
               target.PositionX!=Place(owner,BindX(time-1))||target.VelocityX!=_boundSpeed[time-1])
                throw new ArgumentException("Unproved TargetState handoff.");
        }
        else CheckHeld(target,owner,time-1);

        var body=_bodies[target.State];
        if(target.Time==0)
        {
            var velocity=body.Header.GetProperty("velset");
            target=target with{VelocityX=Bits(velocity[0].GetSingle())};
        }
        bool screenBound=true;
        foreach(var site in body.Controllers)
        {
            if(site.Trigger(new(target.Time,target.Animation,target.AirTime,owner.State))==0)continue;
            var p=site.Effect;
            switch(site.Kind)
            {
                case "turn":
                    target=target with{Facing=-target.Facing,VelocityX=SourceFloat32.Negate(target.VelocityX)};
                    break;
                case "screenbound":
                    screenBound=Int(p,"value")!=0;
                    break;
                case "changeanim2":
                    target=target with{Animation=Int(p,"value"),AirTime=0};
                    break;
                case "selfstate":
                    if(!releasing||target.Animation!=TargetState||Int(p,"value")!=LandingState)
                        throw new ArgumentException("Unlinked grapple SelfState.");
                    target=target with{State=LandingState,PreviousState=target.State,Time=0};
                    return true;
                default:throw new ArgumentException("Unexpected borrowed root controller.");
            }
        }
        if(releasing||screenBound)throw new ArgumentException("Unproved held receiver policy.");
        // Only a fresh one-tick bind writes position. Between elements the
        // receiver has physics N and zero velocity. Stage bounds still apply.
        if(Bound(time))
        {
            uint vx=target.Time==0?target.VelocityX:Bits(target.Facing*owner.Facing*Float(owner.VelocityX));
            target=target with{PositionX=Place(owner,BindX(time)),VelocityX=vx};
        }
        target=target with{Time=target.Time+1,AirTime=target.AirTime+1};
        CheckHeld(target,owner,time);
        return false;
    }
}
