using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchBounceCursor(int State,int Time,int Anim,int Air,int Facing,int Life,float X,float Y,float Vx,float Vy,int? ImpactY);
public sealed record SourceCrouchBounceBody(SourceCrouchBounceCursor Before,int[] Sites,SourceCrouchBounceCursor? Transfer,bool LandingSoundRequested,int? DustAnimation,bool FallShakeRequested,bool FallDamageRequested);
public sealed record SourceCrouchBounceStep(SourceCrouchBounceCursor? Next,int? TargetState,SourceCrouchBounceBody[] Bodies,bool PositionFrozen);

/// <summary>Authored 5100/5101 landing and bounce bodies for the proven 440
/// trip paths. Original PosFreeze persists across same-action nested 5101.
/// Sound/effect requests are receipts only. The second landing request stops
/// at 5110 before its authored body; no production or global scheduler link.</summary>
public sealed class SourceCrouchTripBounce
{
    public const string Fingerprint="6356d19d45aee68b138f4e0148ceda6e456c252f87634f975b4f95473a1fce88";
    private readonly Dictionary<int,JsonElement> _states;
    private readonly Dictionary<int,int[]> _actions;
    private readonly HashSet<int> _available;
    private readonly int _fallRecover,_fallDamage;
    private readonly float _fallY;
    private SourceCrouchTripBounce(Dictionary<int,JsonElement> states,Dictionary<int,int[]> actions,HashSet<int> available,int recover,int damage,float fallY)=>(_states,_actions,_available,_fallRecover,_fallDamage,_fallY)=(states,actions,available,recover,damage,fallY);
    private static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    public static SourceCrouchTripBounce Parse(byte[] bytes)
    {
        Need(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==Fingerprint,"Unreviewed bounce source");using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
        Need(N(d,"format")==1&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign bounce authority");
        var states=d.GetProperty("states").EnumerateArray().ToDictionary(s=>N(s,"state"),s=>s.Clone());Need(states.Keys.Order().SequenceEqual(new[]{5100,5101}),"Foreign bounce states");
        foreach(var (n,b) in states){var h=b.GetProperty("header");Need(S(h,"type")=="L"&&S(h,"movetype")=="H"&&S(h,"physics")=="N","Foreign landing header");var rows=b.GetProperty("rows").EnumerateArray().ToArray();
            string[] kinds=n==5100?["changestate","posset","playsnd","explod","fallenvshake","varset","changeanim","changeanim","velset","changestate","hitfalldamage","posfreeze","changestate"]:["changeanim","changeanim","hitfallvel","posset","velmul","veladd","changestate"];
            Need(rows.Select(r=>N(r,"site")).SequenceEqual(Enumerable.Range(0,kinds.Length))&&rows.Select(r=>S(r,"kind")).SequenceEqual(kinds),"Foreign bounce controller order");}
        var acts=d.GetProperty("actions").EnumerateObject().ToDictionary(e=>int.Parse(e.Name),e=>e.Value.EnumerateArray().Select(v=>v.GetInt32()).ToArray());
        Need(acts.Count==3&&acts[5070].SequenceEqual(new[]{10,4,4,4,-1})&&acts[5100].SequenceEqual(new[]{4})&&acts[5160].SequenceEqual(new[]{3,6,-1}),"Foreign bounce AIR");
        var fall=d.GetProperty("fall");Need(fall.GetProperty("xVelocity").ValueKind==JsonValueKind.Null&&N(fall,"damage")==0&&N(fall,"shakeTime")==0,"Foreign fall defaults");
        return new(states,acts,d.GetProperty("availableActions").EnumerateArray().Select(v=>v.GetInt32()).ToHashSet(),N(fall,"recover"),N(fall,"damage"),fall.GetProperty("yVelocity").GetSingle());
    }
    public int AnimTime(SourceCrouchBounceCursor c){Need(_actions.TryGetValue(c.Anim,out var frames)&&c.Air>=0,"Foreign bounce AIR");return frames![^1]<0?checked(c.Air+1):c.Air-frames.Sum();}
    public SourceCrouchBounceCursor Begin(int previous,int anim,int air,int facing,int life,float x,float y,float vx,float vy)
    {
        Need(previous==5071&&anim==5070&&air>=0&&y==0&&vy>0&&vx<0&&life>0,"Unproved source landing admission");var c=new SourceCrouchBounceCursor(5100,0,anim,air,facing,life,x,y,vx,vy,null);Validate(c);return c;
    }
    public void Validate(SourceCrouchBounceCursor c)
    {
        Need(_states.ContainsKey(c.State)&&c.Time>=0&&c.Facing is -1 or 1&&c.Life>0&&float.IsFinite(c.X)&&float.IsFinite(c.Y)&&float.IsFinite(c.Vx)&&float.IsFinite(c.Vy),"Unproved bounce cursor");_=AnimTime(c);
        Need(c.State==5100?(c.Time==0?c.Anim==5070&&c.ImpactY==null:c.Anim==5100&&c.Air==c.Time&&c.ImpactY.HasValue):(c.Time==0?c.Anim==5100&&c.Air==4&&c.ImpactY.HasValue:c.Anim==5160&&c.Air==c.Time&&c.ImpactY.HasValue),"Foreign chronological bounce AIR");
    }
    public SourceCrouchBounceStep Step(SourceCrouchBounceCursor c,int var4)
    {
        Validate(c);Need(var4==0,"Unproved quick-recovery request");bool freeze=false;var receipts=new List<SourceCrouchBounceBody>();
        for(int nested=0;nested<2;nested++)
        {
            var before=c;int anim=c.Anim,air=c.Air,life=c.Life;int? impact=c.ImpactY,target=null,dust=null;bool snd=false,shake=false,damage=false;float x=c.X,y=c.Y,vx=c.Vx,vy=c.Vy;var sites=new List<int>();
            double Eval(JsonElement e){string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");double A(int i)=>Eval(a[i]);
                if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
                if(k=="symbol")return v switch{"time"=>c.Time,"alive"=>life>0?1:0,"anim"=>anim,"animtime"=>AnimTime(c with{Anim=anim,Air=air}),"vel y"=>vy,"pos y"=>y,_=>throw new ArgumentException("Foreign bounce symbol "+v)};
                if(k=="call")return v switch{"var" when A(0)==4=>var4,"gethitvar"=>S(a[0],"value") switch{"fall.recover"=>_fallRecover,"fall.yvel"=>_fallY,_=>throw new ArgumentException("Foreign fall query")},"selfanimexist"=>_available.Contains((int)A(0))?1:0,"floor"=>Math.Floor(A(0)),"ifelse"=>A(0)!=0?A(1):A(2),_=>throw new ArgumentException("Foreign bounce call "+v)};
                if(k=="unary"&&v=="!")return A(0)==0?1:0;
                if(k=="interval"){double a0=A(0);bool inside=a0>=A(1)&&a0<=A(2);return v switch{"=[]"=>inside?1:0,"!=[]"=>inside?0:1,_=>throw new ArgumentException("Foreign interval")};}
                Need(k=="binary","Foreign bounce expression");double l=A(0);if(v=="&&")return l!=0&&A(1)!=0?1:0;if(v=="||")return l!=0||A(1)!=0?1:0;double r=A(1);
                return v switch{"="=>l==r?1:0,">"=>l>r?1:0,">="=>l>=r?1:0,"+"=>l+r,"%"=>l%r,_=>throw new ArgumentException("Foreign bounce operator "+v)};
            }
            foreach(var row in _states[c.State].GetProperty("rows").EnumerateArray())
            {
                if(!row.GetProperty("all").EnumerateArray().All(e=>Eval(e)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e)!=0)))continue;
                var p=row.GetProperty("params").EnumerateArray().ToDictionary(v=>v[0].GetString()!,v=>v[1].GetString()!);sites.Add(N(row,"site"));
                switch(S(row,"kind")){
                    case "changestate":target=checked((int)Eval(row.GetProperty("effect")));Need(c.State==5100&&target==5101||c.State==5101&&target==5110,"Unproved bounce destination");break;
                    case "posset":y=float.Parse(p["y"],CultureInfo.InvariantCulture);break;
                    case "playsnd":Need(p["value"]=="s6,0","Foreign landing sound");snd=true;break;
                    case "explod":dust=checked((int)Eval(row.GetProperty("effect")));Need(p["postype"]=="P1","Foreign landing effect");break;
                    case "fallenvshake":shake=true;break;
                    case "varset":impact=checked((int)Eval(row.GetProperty("effect")));break;
                    case "changeanim":anim=checked((int)Eval(row.GetProperty("effect")));air=0;break;
                    case "velset":vy=float.Parse(p["y"],CultureInfo.InvariantCulture);break;
                    case "hitfalldamage":life-=_fallDamage;damage=true;break;
                    case "posfreeze":freeze=true;break;
                    case "hitfallvel":vy=_fallY;break; // original 440 omits fall.xvelocity; native NaN leaves X unchanged.
                    case "velmul":vx*=float.Parse(p["x"],CultureInfo.InvariantCulture);break;
                    case "veladd":vy+=float.Parse(p["y"],CultureInfo.InvariantCulture);break;
                    default:throw new ArgumentException("Foreign bounce controller");
                }
                if(target.HasValue)break;
            }
            var body=c with{Anim=anim,Air=air,Life=life,X=x,Y=y,Vx=vx,Vy=vy,ImpactY=impact};var transfer=target.HasValue?body with{State=target.Value,Time=0}:null;
            receipts.Add(new(before,sites.ToArray(),transfer,snd,dust,shake,damage));
            if(target==5110)return new(null,target,receipts.ToArray(),freeze);
            if(target==5101){c=transfer!;Validate(c);continue;}
            // One position and AIR/time advance after all same-tick bodies.
            // Source PosFreeze is frame-local, and does not clear on the nested 5101 entry.
            if(!freeze){x+=vx*c.Facing;y+=vy;}
            int nextAir=_actions[anim][^1]<0?checked(air+1):Math.Min(checked(air+1),_actions[anim].Sum());
            var next=body with{Time=checked(c.Time+1),Air=nextAir,X=x,Y=y};Validate(next);return new(next,null,receipts.ToArray(),freeze);
        }
        throw new ArgumentException("Unproved nested landing depth");
    }
}
