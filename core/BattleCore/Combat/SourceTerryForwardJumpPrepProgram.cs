using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

// Scoped source body interpreter: actual original forward jump preparation,
// hold versus tap selection, and first airborne update. The admitted initial
// idle frontier and stationary peer are external; this owns neither a general
// movement scheduler nor later flight, contact, turning, or landing.
public sealed record SourceTerryJumpPose(int State,int Previous,int Time,int Animation,int AnimTime,int Facing,bool Control,
    string Type,string Physics,string Move,float X,float Y,float Vx,float Vy,int Life,int Power);
public sealed record SourceTerryJumpPrepInput(bool Forward,bool Back,bool Up,bool Down,bool JumpCommand,bool Helper9Zero,
    int Human,float PeerX,int PeerFacing);
public sealed record SourceTerryJumpPrepCursor(SourceTerryJumpPose Pose,int? DirectionVar,int? SystemDirection,int Profile,float OriginX,float PeerX,int PeerFacing);
public sealed record SourceTerryJumpPrepBody(SourceTerryJumpPose Before,int[] Sites);
public sealed record SourceTerryJumpPrepStep(SourceTerryJumpPrepBody[] Bodies,SourceTerryJumpPose Action,SourceTerryJumpPose End,SourceTerryJumpPrepCursor? Next,int DirectionVar,int SystemDirection);

public sealed class SourceTerryForwardJumpPrepProgram
{
    public const string Fingerprint="d49f8953fe6fed3f7772c156aed7c6fa3247516461fe9795255f379eb68f01f4";
    readonly Dictionary<int,JsonElement> _states;
    readonly Dictionary<int,int[]> _air;
    readonly Dictionary<string,float> _constants;
    private SourceTerryForwardJumpPrepProgram(Dictionary<int,JsonElement> states,Dictionary<int,int[]> air,Dictionary<string,float> constants)
        =>(_states,_air,_constants)=(states,air,constants);
    static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static JsonElement[] A(JsonElement e)=>e.GetProperty("args").EnumerateArray().ToArray();
    static bool Is(JsonElement e,string k,string v)=>S(e,"kind")==k&&S(e,"value")==v;
    static float Float(uint x)=>BitConverter.UInt32BitsToSingle(x);
    static double Bit(bool x)=>x?1:0;
    public static SourceTerryForwardJumpPrepProgram Parse(byte[] b)
    {
        Need(Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant()==Fingerprint,"Unreviewed source jump preparation");
        using var doc=JsonDocument.Parse(b);var root=doc.RootElement;
        Need(N(root,"format")==1&&root.GetProperty("sourceOnly").GetBoolean()&&!root.GetProperty("dependencyClosed").GetBoolean()&&!root.GetProperty("finalLinked").GetBoolean(),"Unproved source product");
        var states=root.GetProperty("states").EnumerateArray().ToDictionary(x=>N(x,"state"),x=>x.Clone());
        Need(states.Keys.Order().SequenceEqual(new[]{40,50,55}),"Unexpected source states");
        string[][] kinds=[["changestate","varset","turn","nothitby","afterimage","varset","varset","varset","velset","changestate","changestate"],
            ["playsnd","playsnd","afterimage","varset","changeanim","changeanim"],["playsnd","playsnd","afterimage","velset","varset","changeanim"]];
        for(int i=0;i<3;i++){
            var r=states[new[]{40,50,55}[i]].GetProperty("rows").EnumerateArray().ToArray();
            Need(r.Select(x=>S(x,"kind")).SequenceEqual(kinds[i])&&r.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,r.Length)),"Unproved authored controller order");
        }
        var air=root.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name,CultureInfo.InvariantCulture),x=>x.Value.GetProperty("times").EnumerateArray().Select(y=>y.GetInt32()).ToArray());
        Need(air.Count==3&&air[40].SequenceEqual(new[]{2,3})&&air[42].SequenceEqual(new[]{5,3,3,5,7,5,5,-1})&&air[49].SequenceEqual(new[]{3,3,3,7,3,3,-1}),"Unproved source AIR clock");
        var c=root.GetProperty("constants");
        float C(string k,int i)=>Float(c.GetProperty(k)[i].GetUInt32());
        var constants=new Dictionary<string,float>{{"velocity.jump.neu.x",C("jump.neu",0)},{"velocity.jump.y",C("jump.neu",1)},{"velocity.jump.fwd.x",C("jump.fwd",0)},{"velocity.jump.back.x",C("jump.back",0)},{"movement.yaccel",C("yaccel",0)}};
        Need(constants.Values.All(float.IsFinite)&&constants["velocity.jump.neu.x"]==0&&constants["velocity.jump.y"]<0&&constants["velocity.jump.fwd.x"]>0&&constants["movement.yaccel"]>0,"Unproved motion constants");
        return new(states,air,constants);
    }
    static bool Finite(SourceTerryJumpPose p)=>new[]{p.X,p.Y,p.Vx,p.Vy}.All(float.IsFinite);
    static void Input(SourceTerryJumpPrepInput f,int facing,float origin,float peer,int peerFacing)
    {
        Need(f.Human==-1&&f.Helper9Zero&&!f.JumpCommand&&!f.Back&&!f.Down&&f.PeerFacing==peerFacing&&peerFacing==-facing&&float.IsFinite(f.PeerX)&&f.PeerX==peer&&
            float.IsFinite(origin)&&MathF.Abs(origin)<=150&&MathF.Abs(peer)<=150&&(peer-origin)*facing==30,"Unproved forward jump input/peer boundary");
    }
    public SourceTerryJumpPrepCursor Begin(SourceTerryJumpPose idle,SourceTerryJumpPrepInput f)
    {
        Input(f,idle.Facing,idle.X,f.PeerX,f.PeerFacing);
        Need(Finite(idle)&&idle.State==0&&idle.Time>0&&idle.Animation==0&&idle.AnimTime<0&&idle.Facing is -1 or 1&&idle.Control&&idle.Type=="S"&&idle.Physics=="S"&&idle.Move=="I"&&idle.Y==0&&idle.Vx==0&&idle.Vy==0&&idle.Life>0&&idle.Power>=0&&f.Forward&&f.Up,"Unproved actual idle-to-40 prepare");
        // Native actionPrepare requests state40 but its source header has not
        // executed yet, so the previous animation and ctrl are still present.
        return new(idle with{State=40,Previous=0,Time=0},null,null,0,idle.X,f.PeerX,f.PeerFacing);
    }
    int InitialAnimTime(int anim)
    {
        Need(_air.TryGetValue(anim,out var frames),"Unproved changeanim destination");
        return frames![^1]<0?1:-frames.Sum();
    }
    SourceTerryJumpPose Header(SourceTerryJumpPose p)
    {
        if(p.Time!=0)return p;
        var h=_states[p.State].GetProperty("header");
        p=p with{Type=S(h,"type"),Physics=S(h,"physics"),Move="I"};
        if(h.TryGetProperty("ctrl",out var ctrl))p=p with{Control=ctrl.GetString()=="1"};
        if(h.TryGetProperty("anim",out var anim)){int n=int.Parse(anim.GetString()!,CultureInfo.InvariantCulture);p=p with{Animation=n,AnimTime=InitialAnimTime(n)};}
        if(h.TryGetProperty("velset",out var v)){Need(v.GetString()=="0,0","Unproved header velset");p=p with{Vx=0,Vy=0};}
        return p;
    }
    public SourceTerryJumpPrepStep Step(SourceTerryJumpPrepCursor c,SourceTerryJumpPrepInput f)
    {
        var p=c.Pose;Input(f,p.Facing,c.OriginX,c.PeerX,c.PeerFacing);
        Need(Finite(p)&&p.State==40&&p.Previous==0&&p.Time is >=0 and <=5&&p.Facing is -1 or 1&&p.X==c.OriginX&&p.Y==0&&p.Vx==0&&p.Vy==0&&p.Type=="S"&&p.Physics=="S"&&p.Move=="I"&&p.Life>0&&p.Power>=0,"Unproved scoped preparation cursor");
        if(p.Time==0)Need(p.Control&&p.Animation==0&&p.AnimTime<0&&c.Profile==0&&!c.DirectionVar.HasValue&&!c.SystemDirection.HasValue&&f.Forward&&f.Up,"Invalid first prepare");
        else Need(!p.Control&&p.Animation==40&&p.AnimTime==p.Time-5&&c.DirectionVar==0&&c.SystemDirection==1&&(p.Time==1?c.Profile==0:c.Profile is 1 or 2),"Invalid carried preparation");
        int profile=c.Profile;
        if(p.Time==1){Need(f.Forward==f.Up,"Unobserved mixed held profile");profile=f.Up?1:2;}
        if(p.Time>=2)Need(f.Forward==(profile==1)&&f.Up==(profile==1),"Unobserved hold profile change");
        int? direction=c.DirectionVar,system=c.SystemDirection;
        var bodies=new List<SourceTerryJumpPrepBody>();
        for(int depth=0;depth<2;depth++)
        {
            p=Header(p);var before=p;var sites=new List<int>();int? target=null;bool? targetCtrl=null;
            double Eval(JsonElement e)
            {
                string k=S(e,"kind"),v=S(e,"value");var a=A(e);double E(int i)=>Eval(a[i]);
                if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
                if(k=="symbol")return v switch{
                    "time"=>p.Time,"anim"=>p.Animation,"animtime"=>p.AnimTime,"prevstateno"=>p.Previous,
                    "p2dist x"=>(f.PeerX-p.X)*p.Facing,"vel x"=>p.Vx,"vel y"=>p.Vy,_=>throw new ArgumentException("Unproved jump symbol "+v)};
                if(k=="unary")return v switch{"-"=>-E(0),"!"=>Bit(E(0)==0),_=>throw new ArgumentException("Unproved jump unary")};
                if(k=="interval"){Need(v=="=[]","Unproved interval");double x=E(0);return Bit(E(1)<=x&&x<=E(2));}
                if(k=="redirect"){
                    Need(f.Helper9Zero&&Is(a[0],"call","helper")&&Is(A(a[0])[0],"number","99999")&&Is(a[1],"call","var")&&Is(A(a[1])[0],"number","9"),"Unproved jump helper query");return 0;
                }
                if(k=="call"){
                    if(v=="var")return E(0) switch{59=>f.Human,16=>direction??throw new ArgumentException("Unproved direction variable"),_=>throw new ArgumentException("Unproved root bank operand")};
                    if(v=="sysvar"){Need(E(0)==1&&system.HasValue,"Unproved direction system variable");return system!.Value;}
                    if(v=="const"){Need(_constants.TryGetValue(S(a[0],"value"),out var x),"Unproved launch constant");return x;}
                    if(v=="ifelse")return E(0)!=0?E(1):E(2);
                    throw new ArgumentException("Unproved reached jump function "+v);
                }
                Need(k=="binary","Unproved reached jump expression "+k);
                if(Is(a[0],"symbol","command")){
                    Need(v is "=" or "!="&&S(a[1],"kind")=="string","Unproved command comparison");
                    bool held=S(a[1],"value") switch{"holdfwd"=>f.Forward,"holdback"=>f.Back,"holdup"=>f.Up,"holddown"=>f.Down,"jump"=>f.JumpCommand,_=>throw new ArgumentException("Unproved command name")};
                    return Bit(v=="="?held:!held);
                }
                double l=E(0);if(v=="&&")return Bit(l!=0&&E(1)!=0);if(v=="||")return Bit(l!=0||E(1)!=0);
                double r=E(1);return v switch{"="=>Bit(l==r),"!="=>Bit(l!=r),">"=>Bit(l>r),"<"=>Bit(l<r),">="=>Bit(l>=r),"<="=>Bit(l<=r),"+"=>l+r,"-"=>l-r,"*"=>l*r,_=>throw new ArgumentException("Unproved jump operator "+v)};
            }
            foreach(var row in _states[p.State].GetProperty("rows").EnumerateArray())
            {
                if(!row.GetProperty("all").EnumerateArray().All(e=>Eval(e)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e)!=0)))continue;
                var operands=row.GetProperty("operands");var ps=row.GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);
                sites.Add(N(row,"site"));
                switch(S(row,"kind")){
                    case "varset":
                        if(operands.TryGetProperty("var(16)",out var v))direction=checked((int)Eval(v));
                        else {Need(operands.TryGetProperty("sysvar(1)",out v),"Unproved bank write");system=checked((int)Eval(v));}
                        break;
                    case "velset":p=p with{Vx=operands.TryGetProperty("x",out var vx)?(float)Eval(vx):p.Vx,Vy=operands.TryGetProperty("y",out var vy)?(float)Eval(vy):p.Vy};break;
                    case "changestate":
                        target=checked((int)Eval(operands.GetProperty("value")));Need(p.State==40&&target is 50 or 55,"Unproved reached state transfer");
                        targetCtrl=ps["ctrl"]=="1";break;
                    case "changeanim":int n=checked((int)Eval(operands.GetProperty("value")));p=p with{Animation=n,AnimTime=InitialAnimTime(n)};break;
                    // Preserve requests as actual ordered sites, not render/audio execution.
                    case "nothitby":case "afterimage":case "playsnd":break;
                    default:throw new ArgumentException("Unproved reached positive jump controller");
                }
                if(target.HasValue)break;
            }
            bodies.Add(new(before,sites.ToArray()));
            if(target.HasValue){Need(depth==0&&direction==0&&system==1,"Unproved forward launch bank");p=p with{State=target.Value,Previous=40,Time=0,Control=targetCtrl!.Value};continue;}
            Need(direction==0&&system.HasValue&&p.Facing==c.Pose.Facing,"Unproved jump bank result");
            p=p with{Time=checked(p.Time+1)};
            if(p.State==40){
                Need(system==1&&p.Time<=5&&p.AnimTime<0&&p.Vx==0&&p.Vy==0,"Unproved prep body result");
                var end=p with{AnimTime=checked(p.AnimTime+1)};
                return new(bodies.ToArray(),p,end,new(end,direction,system,profile,c.OriginX,c.PeerX,c.PeerFacing),direction!.Value,system!.Value);
            }
            Need(depth==1&&p.State is 50 or 55&&p.Type=="A"&&p.Physics=="A"&&p.Time==1&&system==0&&p.Vx==_constants["velocity.jump.fwd.x"]&&p.Vy<0&&p.AnimTime==1,"Unproved first flight motion");
            // Source char update: position integrates the current velocities,
            // then air physics adds binary32 gravity. Animation ticks later.
            float x=p.X+p.Vx*p.Facing,y=p.Y+p.Vy,vyAfter=p.Vy+_constants["movement.yaccel"];
            var action=p with{X=x,Y=y,Vy=vyAfter};var firstEnd=action with{AnimTime=checked(action.AnimTime+1)};
            return new(bodies.ToArray(),action,firstEnd,null,direction!.Value,system!.Value);
        }
        throw new ArgumentException("Unproved nested jump body depth");
    }
}
