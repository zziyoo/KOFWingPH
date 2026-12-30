using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

// The proved Q250 floor entry owns the incoming motion. This positive-body
// gate covers only the crossed, quiet normal/short landing and first neutral
// return. Partner placement and the neutral mode bank remain external facts.
public sealed record SourceTerryLandingInput(int Physical,int Human,int? IdleMode,SourceTerryJumpPose Peer);
public sealed record SourceTerryLandingCursor(SourceTerryJumpPose Floor,SourceTerryJumpPose Pose,int? SysLanding,float? PeerX);
public sealed record SourceTerryLandingStep(SourceTerryJumpPrepBody[] Bodies,SourceTerryJumpPose[] Transitions,
    SourceTerryJumpPose Action,SourceTerryJumpPose End,int SysLanding,SourceTerryLandingCursor? Next);
public sealed class SourceTerryLandingProgram
{
    public const string IdleFingerprint="6ff7af85fe2ac03727ff36be430da890da5f8cbbc375a8576642da5562b7e7eb";
    readonly Dictionary<int,JsonElement> _headers;
    readonly Dictionary<int,JsonElement[]> _rows;
    readonly Dictionary<int,int[]> _air;
    readonly float _gravity;
    SourceTerryLandingProgram(Dictionary<int,JsonElement> headers,Dictionary<int,JsonElement[]> rows,Dictionary<int,int[]> air,float gravity)
        =>(_headers,_rows,_air,_gravity)=(headers,rows,air,gravity);
    static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    static string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
    static int N(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
    static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static double Bit(bool v)=>v?1:0;
    static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    static bool Finite(SourceTerryJumpPose p)=>new[]{p.X,p.Y,p.Vx,p.Vy}.All(float.IsFinite);
    public static SourceTerryLandingProgram Parse(byte[] flight,byte[] idle)
    {
        Need(Hash(flight)==SourceTerryForwardFlightProgram.FlightFingerprint&&Hash(idle)==IdleFingerprint,"Unreviewed original landing/neutral product");
        using var f=JsonDocument.Parse(flight);using var d=JsonDocument.Parse(idle);
        var a=f.RootElement;var b=d.RootElement;
        Need(N(a,"format")==1&&N(b,"format")==1&&a.GetProperty("sourceOnly").GetBoolean()&&b.GetProperty("sourceOnly").GetBoolean()&&
            !a.GetProperty("dependencyClosed").GetBoolean()&&!b.GetProperty("dependencyClosed").GetBoolean()&&!a.GetProperty("finalLinked").GetBoolean()&&!b.GetProperty("finalLinked").GetBoolean()&&
            S(a,"archive")==S(b,"archive")&&S(a,"definition")==S(b,"definition"),"Unproved source package");
        var headers=new Dictionary<int,JsonElement>();var rows=new Dictionary<int,JsonElement[]>();
        foreach(var state in a.GetProperty("states").EnumerateArray().Where(s=>N(s,"state") is 52 or 53)){
            int n=N(state,"state");headers.Add(n,state.GetProperty("header").Clone());rows.Add(n,state.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray());
        }
        headers.Add(0,b.GetProperty("header").Clone());rows.Add(0,b.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray());
        Need(rows.Keys.Order().SequenceEqual(new[]{0,52,53}),"Foreign landing states");
        string[][] kinds=[["changeanim","velset","changestate","destroyself","afterimage","turn"],["varset","varset","changestate"],["changeanim","turn","nothitby","posset","playsnd","explod","ctrlset","changeanim","changestate"]];
        for(int i=0;i<3;i++){
            int state=new[]{0,52,53}[i];
            Need(rows[state].Select(r=>S(r,"kind")).SequenceEqual(kinds[i])&&rows[state].Select(r=>N(r,"site")).SequenceEqual(Enumerable.Range(0,kinds[i].Length)),"Unproved ordered landing controllers");
            Need(S(headers[state],"type")=="S"&&S(headers[state],"physics")=="S","Foreign grounded header");
        }
        var air=b.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name,CultureInfo.InvariantCulture),x=>x.Value.GetProperty("times").EnumerateArray().Select(t=>t.GetInt32()).ToArray());
        Need(air.Keys.Order().SequenceEqual(new[]{0,1,5,47,48})&&air[0].SequenceEqual(Enumerable.Repeat(6,8))&&air[5].SequenceEqual(new[]{2,4})&&air[47].SequenceEqual(new[]{2,3})&&air[48].SequenceEqual(new[]{2,3}),"Unproved finite landing AIR clocks");
        foreach(int state in new[]{5,47,48})
            Need(air[state].SequenceEqual(a.GetProperty("actions").GetProperty(state.ToString(CultureInfo.InvariantCulture)).GetProperty("times").EnumerateArray().Select(x=>x.GetInt32())),"Independent landing action inventory mismatch");
        float gravity=BitConverter.UInt32BitsToSingle(a.GetProperty("constants").GetProperty("yaccel")[0].GetUInt32());
        Need(float.IsFinite(gravity)&&gravity>0,"Unproved floor gravity");
        return new(headers,rows,air,gravity);
    }
    static void ValidateFloor(SourceTerryJumpPose p)
    {
        Need(Finite(p)&&p.State==52&&p.Previous is 50 or 55&&p.Time==0&&p.Y>=0&&p.Vy>0&&p.Vx>0&&p.Facing is -1 or 1&&p.Type=="A"&&p.Physics=="A"&&p.Move=="I"&&p.Animation==(p.Previous==50?42:49)&&p.Control==(p.Previous==50)&&p.AnimTime>1&&p.Life>0&&p.Power>=0&&MathF.Abs(p.X)<150,"Unproved floor event");
    }
    public SourceTerryLandingCursor Begin(SourceTerryFlightStep f)
    {
        Need(f.FloorEntry!=null&&f.Next==null&&f.Action==null&&f.PostCollision==null&&f.PeerPostCollision==null,"Landing needs a computed Q250 floor frontier");
        var p=f.FloorEntry!;ValidateFloor(p);
        Need(Finite(f.Body)&&f.Body.Time>0&&f.Body.Y<0&&f.Body.Type=="A"&&f.Body.Physics=="A"&&f.Body.Move=="I"&&
             p.Previous==f.Body.State&&p.Facing==f.Body.Facing&&p.Animation==f.Body.Animation&&p.AnimTime==f.Body.AnimTime&&p.Control==f.Body.Control&&
             p.Life==f.Body.Life&&p.Power==f.Body.Power&&
             Bits(p.X)==Bits(f.Body.X+f.Body.Vx*f.Body.Facing)&&Bits(p.Y)==Bits(f.Body.Y+f.Body.Vy)&&Bits(p.Vx)==Bits(f.Body.Vx)&&Bits(p.Vy)==Bits(f.Body.Vy+_gravity),"Inconsistent computed floor transition");
        return new(p,p,null,null);
    }
    void Validate(SourceTerryLandingCursor c,SourceTerryLandingInput f)
    {
        ValidateFloor(c.Floor);var p=c.Pose;var peer=f.Peer;
        Need(Finite(p)&&Finite(peer)&&f.Physical==0&&f.Human==-1&&peer.State==11&&peer.Type=="C"&&peer.Physics=="C"&&peer.Move=="I"&&peer.Control&&
            peer.Facing==c.Floor.Facing&&peer.Y==0&&peer.Vx==0&&peer.Vy==0&&peer.Animation is 6 or 11&&MathF.Abs(peer.X)<150&&peer.Life>0&&
            (peer.X-c.Floor.X)*c.Floor.Facing < -32&&(!c.PeerX.HasValue||c.PeerX==peer.X),"Unproved quiet crossed peer or input");
        if(p.State==52){
            Need(p==c.Floor&&c.SysLanding==null&&c.PeerX==null&&f.IdleMode==null,"Corrupt prepared floor entry");return;
        }
        Need(p.State==53&&p.Previous==52&&p.Time is >=1 and <=11&&p.X==c.Floor.X&&Bits(p.Y)==0&&Bits(p.Vy)==0&&
            Bits(p.Vx)==(p.Time==1?0x80000000u:0)&&p.Facing==-c.Floor.Facing&&p.Type=="S"&&p.Physics=="S"&&p.Move=="I"&&p.Control&&
            p.Life==c.Floor.Life&&p.Power==c.Floor.Power&&c.PeerX.HasValue&&c.SysLanding==0&&
            (p.Time<=5?p.Animation==48&&p.AnimTime==p.Time-5:p.Animation==5&&p.AnimTime==p.Time-11)&&
            (p.Time==11?f.IdleMode==0:f.IdleMode==null),"Corrupt carried landing clock or unproved neutral bank");
    }
    int InitialAnim(int n)
    {
        Need(_air.TryGetValue(n,out var frames)&&frames!.All(x=>x>0),"Unproved landing animation");
        return -frames!.Sum();
    }
    SourceTerryJumpPose Header(SourceTerryJumpPose p)
    {
        if(p.Time!=0)return p;
        var h=_headers[p.State];p=p with{Type=S(h,"type"),Physics=S(h,"physics"),Move="I"};
        if(h.TryGetProperty("ctrl",out var ctrl))p=p with{Control=ctrl.GetString()=="1"};
        if(h.TryGetProperty("velset",out var vel)){Need(vel.GetString()=="0,0","Unproved authored header velocity");p=p with{Vx=0f,Vy=0f};}
        if(h.TryGetProperty("anim",out var anim)){int n=int.Parse(anim.GetString()!,CultureInfo.InvariantCulture);p=p with{Animation=n,AnimTime=InitialAnim(n)};}
        return p;
    }
    public SourceTerryLandingStep Step(SourceTerryLandingCursor c,SourceTerryLandingInput f)
    {
        Validate(c,f);var p=c.Pose;int? sys=c.SysLanding;
        var bodies=new List<SourceTerryJumpPrepBody>();var transitions=new List<SourceTerryJumpPose>();
        for(int depth=0;depth<2;depth++){
            p=Header(p);var before=p;var sites=new List<int>();int? target=null;bool? targetCtrl=null;
            double Eval(JsonElement e)
            {
                string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");double E(int i)=>Eval(a[i]);
                if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
                if(k=="symbol")return v switch{
                    "time"=>p.Time,"prevstateno"=>p.Previous,"anim"=>p.Animation,"animtime"=>p.AnimTime,
                    "p2dist x"=>(f.Peer.X-p.X)*p.Facing,"alive"=>Bit(p.Life>0),"ishelper"=>0,"ctrl"=>Bit(p.Control),
                    _=>throw new ArgumentException("Unproved reached landing symbol "+v)};
                if(k=="unary")return v switch{"-"=>-E(0),"!"=>Bit(E(0)==0),_=>throw new ArgumentException("Unproved landing unary")};
                if(k=="interval"){
                    Need(v is "=[]" or "!=[]","Unproved landing interval");double x=E(0);bool inside=E(1)<=x&&x<=E(2);return Bit(v=="=[]"?inside:!inside);
                }
                if(k=="call"){
                    if(v=="sysvar"){Need(E(0)==3&&sys.HasValue,"Unproved landing system bank");return sys!.Value;}
                    if(v=="var")return E(0) switch{59=>f.Human,10=>f.IdleMode??throw new ArgumentException("Unproved neutral mode"),_=>throw new ArgumentException("Unproved root bank operand")};
                    if(v=="ifelse")return E(0)!=0?E(1):E(2);
                    throw new ArgumentException("Unproved reached landing function");
                }
                Need(k=="binary","Unproved reached landing expression");double l=E(0);
                if(v=="&&")return Bit(l!=0&&E(1)!=0);if(v=="||")return Bit(l!=0||E(1)!=0);
                double r=E(1);return v switch{"="=>Bit(l==r),"!="=>Bit(l!=r),"<"=>Bit(l<r),">"=>Bit(l>r),"+"=>l+r,_=>throw new ArgumentException("Unproved landing operator "+v)};
            }
            foreach(var row in _rows[p.State]){
                if(!row.GetProperty("all").EnumerateArray().All(x=>Eval(x)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(x=>Eval(x)!=0)))continue;
                var op=row.GetProperty("operands");var ps=row.GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);sites.Add(N(row,"site"));
                switch(S(row,"kind")){
                    case "varset":Need(op.TryGetProperty("sysvar(3)",out var sv),"Unproved landing bank write");sys=checked((int)Eval(sv));Need(sys==0,"Unproved hard-landing path");break;
                    case "changestate":
                        target=checked((int)Eval(op.GetProperty("value")));
                        Need((p.State,target)==(52,53)||(p.State,target)==(53,0),"Unproved landing transfer");
                        targetCtrl=ps.TryGetValue("ctrl",out var ctrl)?ctrl=="1":null;break;
                    case "changeanim":
                        int n=checked((int)Eval(op.GetProperty("value")));Need(n is 48 or 5 or 0,"Unproved original landing animation");
                        p=p with{Animation=n,AnimTime=InitialAnim(n)};break;
                    case "turn":Need(p.State==53&&p.Time==0&&(f.Peer.X-p.X)*p.Facing<0,"Unproved reached landing turn");p=p with{Facing=-p.Facing,Vx=-p.Vx};break;
                    case "posset":Need(op.TryGetProperty("y",out var y)&&!op.TryGetProperty("x",out _),"Unproved landing position");p=p with{Y=(float)Eval(y)};break;
                    case "velset":p=p with{Vx=op.TryGetProperty("x",out var vx)?(float)Eval(vx):p.Vx,Vy=op.TryGetProperty("y",out var vy)?(float)Eval(vy):p.Vy};break;
                    case "ctrlset":Need(ps.GetValueOrDefault("value")=="1","Unproved landing ctrl");p=p with{Control=true};break;
                    // Preserve authored requests as ordered sites, not effect execution.
                    case "playsnd":case "afterimage":break;
                    default:throw new ArgumentException("Unproved reached landing controller "+S(row,"kind"));
                }
                if(target.HasValue)break;
            }
            bodies.Add(new(before,sites.ToArray()));
            if(target.HasValue){
                Need(depth==0&&sys==0,"Unproved nested transfer");
                p=p with{State=target.Value,Previous=p.State,Time=0,Control=targetCtrl??p.Control};transitions.Add(p);continue;
            }
            Need(sys==0&&p.Type=="S"&&p.Physics=="S"&&p.Move=="I"&&p.Control&&p.Y==0&&p.Vx==0&&p.Vy==0&&p.X==c.Floor.X&&p.Facing==-c.Floor.Facing,"Unproved landed posture");
            // The 52 transition is dispatched after the airborne posUpdate in
            // native actionRun; do not run a second standing posUpdate on that
            // same tick. The later standing zero-speed ticks normalize Vx.
            if(c.Pose.State!=52)p=p with{Vx=0f,Vy=0f};
            var action=p with{Time=p.Time+1};var end=action with{AnimTime=action.AnimTime+1};
            int bank=sys??throw new ArgumentException("Missing computed landing bank");
            if(p.State==0){Need(depth==1&&end.Animation==0&&f.IdleMode==0,"Unproved neutral return");return new(bodies.ToArray(),transitions.ToArray(),action,end,bank,null);}
            Need(p.State==53,"Unproved landing continuation");
            return new(bodies.ToArray(),transitions.ToArray(),action,end,bank,new(c.Floor,end,sys,f.Peer.X));
        }
        throw new ArgumentException("Unproved nested landing depth");
    }
}
