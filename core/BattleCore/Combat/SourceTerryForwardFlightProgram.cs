using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

// Positive state 50/55 flight followed by the native pre-header state-52
// event. The other crouching actor's pre-collision pose is an external
// boundary, never a post-collision observation. No negative-state scheduler,
// platform, stage clamp, arbitrary contact, landing body or turn is owned.
public sealed record SourceTerryFlightInput(int Physical,int Human,SourceTerryJumpPose? Peer);
public sealed record SourceTerryFlightCursor(SourceTerryJumpPose Launch,SourceTerryJumpPose Pose,float AccumulatedPush);
public sealed record SourceTerryFlightStep(SourceTerryJumpPose Body,SourceTerryJumpPose? Action,SourceTerryJumpPose? PostCollision,
    SourceTerryJumpPose? PeerPostCollision,SourceTerryJumpPose? FloorEntry,SourceTerryFlightCursor? Next,int Draw,
    int[][] JumpClsn,int[][] PeerClsn,float PushOverlap);
public sealed class SourceTerryForwardFlightProgram
{
    public const string FlightFingerprint="123f9434fb3bbe0eaed1aa2267369cd2bb09d1740a668c730e199fd9308765d4";
    public const string PushFingerprint="7f44b630c08b8f0a0d09899c91499ad2cd63da9374e35863b0f97dbb977dfa62";
    public const string PriorGeometryFingerprint="238dc57a6be4c74cc4ea43ceff32213c442a652af4646644762c40a64bca41da";
    readonly Dictionary<int,JsonElement> _states;
    readonly HashSet<int> _available;
    readonly Dictionary<int,int[]> _times,_boxes;
    readonly SourceCrouchGeometryRect _airSize,_groundSize;
    readonly float _vx,_normalVy,_gravity,_share;
    private SourceTerryForwardFlightProgram(Dictionary<int,JsonElement> states,HashSet<int> available,Dictionary<int,int[]> times,Dictionary<int,int[]> boxes,
        SourceCrouchGeometryRect airSize,SourceCrouchGeometryRect groundSize,float vx,float normalVy,float gravity,float share)
        =>(_states,_available,_times,_boxes,_airSize,_groundSize,_vx,_normalVy,_gravity,_share)=(states,available,times,boxes,airSize,groundSize,vx,normalVy,gravity,share);
    static void Need(bool b,string why){if(!b)throw new ArgumentException(why);}
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static float F(uint u)=>BitConverter.UInt32BitsToSingle(u);
    static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    static bool Finite(SourceTerryJumpPose p)=>new[]{p.X,p.Y,p.Vx,p.Vy}.All(float.IsFinite);
    public static SourceTerryForwardFlightProgram Parse(byte[] source,byte[] push,byte[] prior)
    {
        Need(Hash(source)==FlightFingerprint&&Hash(push)==PushFingerprint&&Hash(prior)==PriorGeometryFingerprint,"Unreviewed original flight/geometry product");
        using var d=JsonDocument.Parse(source);using var g=JsonDocument.Parse(push);using var p=JsonDocument.Parse(prior);
        var r=d.RootElement;var geo=g.RootElement;var old=p.RootElement.GetProperty("constants");
        Need(N(r,"format")==1&&N(geo,"format")==1&&r.GetProperty("sourceOnly").GetBoolean()&&geo.GetProperty("sourceOnly").GetBoolean()&&
            !r.GetProperty("dependencyClosed").GetBoolean()&&!geo.GetProperty("dependencyClosed").GetBoolean()&&!r.GetProperty("finalLinked").GetBoolean()&&S(r,"archive")==S(geo,"archive")&&S(r,"definition")==S(geo,"definition"),"Unproved source scope");
        var states=r.GetProperty("states").EnumerateArray().ToDictionary(x=>N(x,"state"),x=>x.Clone());
        Need(states.Keys.Order().SequenceEqual(new[]{50,52,53,55}),"Unexpected original jump states");
        foreach(int n in new[]{50,55}){
            var rows=states[n].GetProperty("rows").EnumerateArray().ToArray();
            Need(rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,6)),"Unproved flight source sites");
            Need(S(states[n].GetProperty("header"),"type")=="A"&&S(states[n].GetProperty("header"),"physics")=="A","Foreign air physics");
        }
        var availability=r.GetProperty("availableActions").EnumerateArray().Select(x=>x.GetInt32()).ToHashSet();
        Need(availability.Count==854&&!availability.Contains(45),"Unproved source animation availability");
        var times=geo.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name,CultureInfo.InvariantCulture),x=>x.Value.GetProperty("times").EnumerateArray().Select(a=>a.GetInt32()).ToArray());
        var boxes=geo.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name,CultureInfo.InvariantCulture),x=>x.Value.GetProperty("box").EnumerateArray().Select(a=>a.GetInt32()).ToArray());
        Need(times.Keys.Order().SequenceEqual(new[]{6,11,42,49})&&times[42][^1]==-1&&times[49][^1]==-1&&boxes.Values.All(a=>a.Length==4&&a[0]<a[2]&&a[1]<a[3]),"Unproved original AIR geometry");
        foreach(int n in new[]{42,49})Need(times[n].SequenceEqual(r.GetProperty("actions").GetProperty(n.ToString(CultureInfo.InvariantCulture)).GetProperty("times").EnumerateArray().Select(x=>x.GetInt32())),"Independent source AIR clock mismatch");
        var c=geo.GetProperty("constants");float G(string k)=>c.GetProperty(k)[0].GetSingle();
        Need(G("xscale")==1&&G("yscale")==1&&c.GetProperty("draw.offset").EnumerateArray().All(x=>x.GetSingle()==0)&&G("ground.back")==old.GetProperty("ground.back").GetSingle()&&G("ground.front")==old.GetProperty("ground.front").GetSingle()&&G("height")==old.GetProperty("height").GetSingle(),"Unproved unit-size geometry");
        var air=new SourceCrouchGeometryRect(-G("air.back"),-G("height"),G("air.front"),0);
        var ground=new SourceCrouchGeometryRect(-G("ground.back"),-G("height"),G("ground.front"),0);
        float factor=old.GetProperty("pushfactor").GetSingle(),weight=old.GetProperty("weight").GetSingle();
        Need(factor>0&&weight>0,"Foreign original equal-priority push defaults");
        float share=(factor+factor)/2*weight/(weight+weight);
        var m=r.GetProperty("constants");float vx=F(m.GetProperty("jump.fwd")[0].GetUInt32()),vy=F(m.GetProperty("jump.neu")[1].GetUInt32()),gravity=F(m.GetProperty("yaccel")[0].GetUInt32());
        Need(float.IsFinite(vx)&&float.IsFinite(vy)&&float.IsFinite(gravity)&&vx>0&&vy<0&&gravity>0,"Unproved motion");
        return new(states,availability,times,boxes,air,ground,vx,vy,gravity,share);
    }
    float InitialVy(int state)
    {
        if(state==50)return _normalVy;
        Need(state==55,"Unproved flight state");
        var row=_states[55].GetProperty("rows")[3];Need(S(row,"kind")=="velset","Unproved short jump velocity");
        var e=row.GetProperty("operands").GetProperty("y");
        Need(S(e,"kind")=="unary"&&S(e,"value")=="-"&&S(e.GetProperty("args")[0],"kind")=="number","Unproved short jump literal");
        return -float.Parse(S(e.GetProperty("args")[0],"value"),CultureInfo.InvariantCulture);
    }
    void ValidateLaunch(SourceTerryJumpPose p)
    {
        Need(Finite(p)&&p.State is 50 or 55&&p.Previous==40&&p.Time==1&&p.AnimTime==2&&p.Facing is -1 or 1&&p.Type=="A"&&p.Physics=="A"&&p.Move=="I"&&p.Control==(p.State==50)&&p.Animation==(p.State==50?42:49)&&p.Life>0&&p.Power>=0&&MathF.Abs(p.X)<=150&&p.Vx==_vx&&p.Y==InitialVy(p.State)&&Bits(p.Vy)==Bits(p.Y+_gravity),"Unproved first flight frontier");
    }
    public SourceTerryFlightCursor Begin(SourceTerryJumpPrepStep launch)
    {
        Need(launch.Next==null&&launch.DirectionVar==0&&launch.SystemDirection==0&&launch.Bodies.Length==2&&launch.Bodies[0].Before.State==40&&launch.Bodies[1].Before.State==launch.End.State&&launch.Action with{AnimTime=launch.Action.AnimTime+1}==launch.End,"Not an admitted positive preparation result");
        ValidateLaunch(launch.End);return new(launch.End,launch.End,0);
    }
    void ValidateCursor(SourceTerryFlightCursor c)
    {
        ValidateLaunch(c.Launch);var p=c.Pose;var l=c.Launch;
        Need(Finite(p)&&float.IsFinite(c.AccumulatedPush)&&p.Time is >=1 and <=40&&p.Y<0&&p.AnimTime==p.Time+1&&p with{Time=l.Time,AnimTime=l.AnimTime,X=l.X,Y=l.Y,Vy=l.Vy}==l&&MathF.Abs(p.X)<=150&&c.AccumulatedPush*l.Facing<=0&&MathF.Abs(c.AccumulatedPush)<=20,"Unproved airborne cursor");
        float y=l.Y,vy=l.Vy,x=l.X;
        for(int i=1;i<p.Time;i++){y+=vy;vy+=_gravity;x+=_vx*l.Facing;Need(y<0,"Flight already crossed ground");}
        Need(Bits(y)==Bits(p.Y)&&Bits(vy)==Bits(p.Vy)&&Bits(x+c.AccumulatedPush)==Bits(p.X),"Corrupt carried flight motion");
    }
    // Evaluate the exact source trigger AST only for this time-positive
    // flight. Unknown bank terms can never be reached; source mutations reject.
    double Trigger(JsonElement e,SourceTerryJumpPose p)
    {
        string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");
        double E(int i)=>Trigger(a[i],p);
        if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
        if(k=="symbol")return v switch{"time"=>p.Time,"anim"=>p.Animation,"vel y"=>p.Vy,_=>throw new ArgumentException("Unproved reached flight symbol")};
        if(k=="unary"&&v=="-")return -E(0);
        if(k=="call"&&v=="selfanimexist")return _available.Contains(checked((int)E(0)))?1:0;
        if(k=="binary"){
            double x=E(0),y=E(1);
            return v switch{"="=>x==y?1:0,">"=>x>y?1:0,"+"=>x+y,_=>throw new ArgumentException("Unproved flight comparison")};
        }
        throw new ArgumentException("Unproved reached flight trigger");
    }
    int Draw(SourceTerryJumpPose p)
    {
        int t=p.AnimTime;
        Need(t>0&&_times.TryGetValue(p.Animation,out _),"Unproved airborne AIR clock");
        var a=_times[p.Animation];
        for(int i=0;i<a.Length;i++){if(a[i]<0||t<=a[i])return i;t-=a[i];}
        throw new ArgumentException("Unproved late AIR element");
    }
    int[][] Clsn(int anim)=>new[]{_boxes[anim].ToArray()};
    static SourceCrouchGeometryRect Rect(int[] a)=>new(a[0],a[1],a[2],a[3]);
    static float Ox(SourceCrouchGeometryRect a,SourceCrouchGeometryRect b)=>MathF.Min(a.Right,b.Right)-MathF.Max(a.Left,b.Left);
    static float Oy(SourceCrouchGeometryRect a,SourceCrouchGeometryRect b)=>MathF.Min(a.Bottom,b.Bottom)-MathF.Max(a.Top,b.Top);
    public SourceTerryFlightStep Step(SourceTerryFlightCursor c,SourceTerryFlightInput f)
    {
        ValidateCursor(c);var p=c.Pose;
        int held=1|(p.Facing==1?8:4);
        Need(f.Human==-1&&(p.State==50&&p.Time<=2?f.Physical==held:f.Physical==0),"Unproved physical profile or AI in forward flight");
        foreach(var row in _states[p.State].GetProperty("rows").EnumerateArray()){
            bool active=row.GetProperty("all").EnumerateArray().All(e=>Trigger(e,p)!=0)&&row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Trigger(e,p)!=0));
            Need(!active,"Unproved reached later positive controller");
        }
        float x=p.X+p.Vx*p.Facing,y=p.Y+p.Vy,vy=p.Vy+_gravity;
        Need(MathF.Abs(x)<150,"Unproved screen or stage edge");
        // Native floor check occurs after posUpdate, before the new state
        // header and the time or animation tick. Retain overshoot and velocity.
        if(vy>0&&y>=0){
            Need(f.Peer==null,"Unproved collision after floor state");
            var floor=p with{State=52,Previous=p.State,Time=0,X=x,Y=y,Vy=vy};
            return new(p,null,null,null,floor,null,Draw(p),Clsn(p.Animation),[],0);
        }
        Need(y<0&&f.Peer!=null,"Missing peer pre-collision frontier");
        var peer=f.Peer!;
        Need(Finite(peer)&&peer.State==11&&peer.Type=="C"&&peer.Physics=="C"&&peer.Move=="I"&&peer.Control&&peer.Facing is -1 or 1&&peer.Y==0&&peer.Vx==0&&peer.Vy==0&&peer.Animation is 6 or 11&&MathF.Abs(peer.X)<150&&peer.Life>0&&peer.Power>=0,"Unproved quiet crouching peer collision");
        var action=p with{Time=p.Time+1,X=x,Y=y,Vy=vy};
        var jumpClsn=Clsn(action.Animation);var peerClsn=Clsn(peer.Animation);
        var a=_airSize.Place(action.Facing,x,y);var b=_groundSize.Place(peer.Facing,peer.X,peer.Y);
        float overlap=Ox(a,b);
        if(overlap<=0||Oy(a,b)<0)overlap=0;
        else{
            var ja=Rect(jumpClsn[0]).Place(action.Facing,x,y);var pb=Rect(peerClsn[0]).Place(peer.Facing,peer.X,peer.Y);
            if(Ox(ja,pb)<0||Oy(ja,pb)<0)overlap=0;
        }
        float dx=0;
        if(overlap>0){
            Need(x!=peer.X&&(peer.X-x)*p.Facing>0,"Unproved overlap after crossing or position tie");
            dx=-p.Facing*(overlap*_share);
        }
        var post=action with{X=x+dx};var peerPost=peer with{X=peer.X-dx};
        Need(MathF.Abs(post.X)<150&&MathF.Abs(peerPost.X)<150,"Unproved corner redistribution");
        var end=post with{AnimTime=p.AnimTime+1};
        return new(p,action,post,peerPost,null,new(c.Launch,end,c.AccumulatedPush+dx),Draw(p),jumpClsn,peerClsn,overlap);
    }
}
