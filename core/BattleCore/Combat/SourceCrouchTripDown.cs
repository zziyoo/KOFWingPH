using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchDownCursor(int State,int Prev,int Time,int Anim,int Air,int Facing,int Life,float X,float Y,float Vx,float Vy,int Sys0,int Sys1,int Sys2,int Persistent,string Move,bool Control);
public sealed record SourceCrouchDownBody(SourceCrouchDownCursor Before,int[] Sites,SourceCrouchDownCursor? Transfer,bool SoundRequested,int? DustAnimation,bool FallShakeRequested,bool FallDamageRequested,bool FallSetRequested,bool PalFxRequested,string[] InvulnerabilityRequests);
public sealed record SourceCrouchDownStep(SourceCrouchDownCursor? Next,int? TargetState,SourceCrouchDownBody[] Bodies);

/// <summary>Original quiet 5110/5120 source chain after the verified second trip
/// landing. Native sysvar samples are observed directly, while source code owns
/// their subsequent writes. Same-tick state recursion preserves the source
/// entry-local persistence, clocks and mask requests. The 0 request stops
/// before the standing body; no global scheduler or production integration.</summary>
public sealed class SourceCrouchTripDown
{
    public const string Fingerprint="a5053b43bbe98b5c15004565500ad5ca02f5846064afc8450f983b8a3224f8d5";
    private readonly Dictionary<int,JsonElement> _states;
    private readonly Dictionary<int,int[]> _actions;
    private readonly HashSet<int> _available;
    private readonly int _damage;
    private readonly float _fallY;
    private SourceCrouchTripDown(Dictionary<int,JsonElement> states,Dictionary<int,int[]> actions,HashSet<int> available,int damage,float fallY)=>(_states,_actions,_available,_damage,_fallY)=(states,actions,available,damage,fallY);
    private static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    public static SourceCrouchTripDown Parse(byte[] bytes)
    {
        Need(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==Fingerprint,"Unreviewed down source");using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
        Need(N(d,"format")==1&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign down authority");
        var states=d.GetProperty("states").EnumerateArray().ToDictionary(s=>N(s,"state"),s=>s.Clone());Need(states.Keys.Order().SequenceEqual(new[]{5110,5120}),"Foreign down states");
        foreach(var (n,b) in states){var h=b.GetProperty("header");Need(S(h,"type")=="L"&&S(h,"movetype")== (n==5110?"H":"I")&&S(h,"physics")=="N","Foreign down header");var rows=b.GetProperty("rows").EnumerateArray().ToArray();
            string[] kinds=n==5110?["varset","changestate","varadd","posset","playsnd","explod","fallenvshake","changeanim","changeanim","changeanim","changeanim","hitfalldamage","varset","velset","changeanim","changeanim","changestate","varset"]:["changestate","changeanim","changeanim","velset","nothitby","hitfallset","palfx","nothitby","nothitby","changestate"];
            Need(rows.Select(r=>N(r,"site")).SequenceEqual(Enumerable.Range(0,kinds.Length))&&rows.Select(r=>S(r,"kind")).SequenceEqual(kinds),"Foreign down controller order");}
        var acts=d.GetProperty("actions").EnumerateObject().ToDictionary(e=>int.Parse(e.Name),e=>e.Value.EnumerateArray().Select(v=>v.GetInt32()).ToArray());
        Need(acts.Count==4&&acts[5160].SequenceEqual(new[]{3,6,-1})&&acts[5170].SequenceEqual(new[]{3})&&acts[5110].SequenceEqual(new[]{1})&&acts[5120].SequenceEqual(new[]{5,6,6,8}),"Foreign down AIR");
        var fall=d.GetProperty("fall");Need(fall.GetProperty("xVelocity").ValueKind==JsonValueKind.Null&&N(fall,"damage")==0&&N(fall,"shakeTime")==0,"Foreign fall defaults");
        return new(states,acts,d.GetProperty("availableActions").EnumerateArray().Select(v=>v.GetInt32()).ToHashSet(),N(fall,"damage"),fall.GetProperty("yVelocity").GetSingle());
    }
    public int AnimTime(SourceCrouchDownCursor c){Need(_actions.TryGetValue(c.Anim,out var frames)&&c.Air>=0,"Foreign down AIR");return frames![^1]<0?checked(c.Air+1):c.Air-frames.Sum();}
    public SourceCrouchDownCursor Begin(int previous,int anim,int air,int facing,int life,float x,float y,float vx,float vy,int sys0,int sys1,int sys2)
    {
        Need(previous==5101&&anim==5160&&air>=0&&y==0&&vy>0&&vx<0&&life>0&&sys0==0&&sys1==8&&sys2==0,"Unproved down admission");var c=new SourceCrouchDownCursor(5110,previous,0,anim,air,facing,life,x,y,vx,vy,sys0,sys1,sys2,0,"H",false);Validate(c);return c;
    }
    public void Validate(SourceCrouchDownCursor c)
    {
        Need(_states.ContainsKey(c.State)&&c.Time>=0&&c.Facing is -1 or 1&&c.Life>0&&float.IsFinite(c.X)&&float.IsFinite(c.Y)&&float.IsFinite(c.Vx)&&float.IsFinite(c.Vy)&&c.Sys0==0&&c.Sys2>=0&&c.Sys2<=13&&!c.Control&&c.Move==(c.State==5110?"H":"I"),"Unproved down cursor");_=AnimTime(c);
    }
    public SourceCrouchDownStep Step(SourceCrouchDownCursor c)
    {
        Validate(c);var receipts=new List<SourceCrouchDownBody>();
        for(int nested=0;nested<3;nested++)
        {
            var before=c;int anim=c.Anim,air=c.Air,life=c.Life,s0=c.Sys0,s1=c.Sys1,s2=c.Sys2,used=c.Persistent;int? target=null,dust=null;bool snd=false,shake=false,damage=false,fallSet=false,pal=false,ctrl=c.Control;float x=c.X,y=c.Y,vx=c.Vx,vy=c.Vy;var sites=new List<int>();var masks=new List<string>();
            int Sys(int index)=>index switch{0=>s0,1=>s1,2=>s2,_=>throw new ArgumentException("Foreign system variable")};
            void Put(int index,int value){switch(index){case 0:s0=value;break;case 1:s1=value;break;case 2:s2=value;break;default:throw new ArgumentException("Foreign system variable");}}
            double Eval(JsonElement e){string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");double A(int i)=>Eval(a[i]);
                if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
                if(k=="symbol")return v switch{"time"=>c.Time,"prevstateno"=>c.Prev,"alive"=>life>0?1:0,"anim"=>anim,"animtime"=>AnimTime(c with{Anim=anim,Air=air}),"vel y"=>vy,"pos y"=>y,_=>throw new ArgumentException("Foreign down symbol "+v)};
                if(k=="call")return v switch{"sysvar"=>Sys(checked((int)A(0))),"gethitvar" when S(a[0],"value")=="fall.yvel"=>_fallY,"selfanimexist"=>_available.Contains((int)A(0))?1:0,"floor"=>Math.Floor(A(0)),"ifelse"=>A(0)!=0?A(1):A(2),_=>throw new ArgumentException("Foreign down call "+v)};
                if(k=="unary"&&v=="!")return A(0)==0?1:0;
                if(k=="interval"){double a0=A(0);bool inside=a0>=A(1)&&a0<=A(2);return v switch{"=[]"=>inside?1:0,"!=[]"=>inside?0:1,_=>throw new ArgumentException("Foreign interval")};}
                Need(k=="binary","Foreign down expression");double l=A(0);if(v=="&&")return l!=0&&A(1)!=0?1:0;if(v=="||")return l!=0||A(1)!=0?1:0;double r=A(1);
                return v switch{"="=>l==r?1:0,"!="=>l!=r?1:0,">"=>l>r?1:0,">="=>l>=r?1:0,"+"=>l+r,"%"=>l%r,_=>throw new ArgumentException("Foreign down operator "+v)};
            }
            foreach(var row in _states[c.State].GetProperty("rows").EnumerateArray())
            {
                int site=N(row,"site");var p=row.GetProperty("params").EnumerateArray().ToDictionary(v=>v[0].GetString()!,v=>v[1].GetString()!);bool persistentOnce=p.TryGetValue("persistent",out string? v)&&v=="0";
                if(persistentOnce&&(used&(1<<site))!=0)continue;
                if(!row.GetProperty("all").EnumerateArray().All(e=>Eval(e)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e)!=0)))continue;
                sites.Add(site);if(persistentOnce)used|=1<<site;
                switch(S(row,"kind")){
                    case "changestate":target=checked((int)Eval(row.GetProperty("effect")));Need(c.State==5110&&target==5120||c.State==5120&&target is 5110 or 0,"Unproved down destination");if(p.TryGetValue("ctrl",out string? cv)){Need(cv=="1"&&target==0,"Foreign getup control");ctrl=true;}break;
                    case "posset":y=float.Parse(p["y"],CultureInfo.InvariantCulture);break;
                    case "playsnd":Need(p["value"]=="s6,0","Foreign second contact sound");snd=true;break;
                    case "explod":dust=checked((int)Eval(row.GetProperty("effect")));Need(p["postype"]=="P1","Foreign second landing effect");break;
                    case "fallenvshake":shake=true;break;
                    case "varset":Put(N(row,"sysIndex"),checked((int)Eval(row.GetProperty("effect"))));break;
                    case "varadd":Put(N(row,"sysIndex"),checked(Sys(N(row,"sysIndex"))+(int)Eval(row.GetProperty("effect"))));break;
                    case "changeanim":anim=checked((int)Eval(row.GetProperty("effect")));air=0;break;
                    case "velset":if(p.TryGetValue("x",out var a))vx=float.Parse(a,CultureInfo.InvariantCulture);if(p.TryGetValue("y",out var b))vy=float.Parse(b,CultureInfo.InvariantCulture);break;
                    case "hitfalldamage":life-=_damage;damage=true;break;
                    case "nothitby":masks.Add(string.Join(';',p.OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value)));break;
                    case "hitfallset":Need(p["value"]=="1","Foreign fall set");fallSet=true;break;
                    case "palfx":Need(p["time"]=="1","Foreign recovery palette request");pal=true;break;
                    default:throw new ArgumentException("Foreign down controller");
                }
                if(target.HasValue)break;
            }
            var body=c with{Anim=anim,Air=air,Life=life,X=x,Y=y,Vx=vx,Vy=vy,Sys0=s0,Sys1=s1,Sys2=s2,Persistent=used,Control=ctrl};var transfer=target.HasValue?body with{State=target.Value,Prev=c.State,Time=0,Persistent=0}:null;
            receipts.Add(new(before,sites.ToArray(),transfer,snd,dust,shake,damage,fallSet,pal,masks.ToArray()));
            if(target==0)return new(null,0,receipts.ToArray());
            if(target.HasValue){c=transfer! with{Move=target==5110?"H":"I"};Validate(c);continue;}
            x+=vx*c.Facing;y+=vy;int nextAir=_actions[anim][^1]<0?checked(air+1):Math.Min(checked(air+1),_actions[anim].Sum());
            var next=body with{Time=checked(c.Time+1),Air=nextAir,X=x,Y=y};Validate(next);return new(next,null,receipts.ToArray());
        }
        throw new ArgumentException("Unproved nested down depth");
    }
}
