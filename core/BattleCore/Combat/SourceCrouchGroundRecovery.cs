using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchRecoveryCursor(int Time,int Anim,int Air,int Facing,int HitTime,int Slide,float HitX,float X,float Vx);
public sealed record SourceCrouchRecoveryDraw(int Prior,int Next);
public sealed record SourceCrouchRecoveryStep(SourceCrouchRecoveryCursor? Next,int? TargetState,float X,float Vx,int HitTime,int Seed,int[] Sites,SourceCrouchRecoveryDraw[] Draws,bool DustRequested,bool DefenseReset,bool Invulnerable);

/// <summary>Source 5001 body after the validated 5000 handoff, at unit origin
/// scale, on an unobstructed grounded trajectory. The global negative-state
/// RNG boundary is supplied by the host. Return 0 is a request to execute the
/// actual standing body, not a replacement for it. No production binding.</summary>
public sealed class SourceCrouchGroundRecovery
{
    public const string Fingerprint="81fd60df7f22dfd91e25784801d6b75678c2db0114843752324ea6a1b4cb46ee";
    private readonly JsonElement[] _rows;
    private readonly Dictionary<int,int[]> _actions;
    private readonly float _friction,_cutoff;
    private SourceCrouchGroundRecovery(JsonElement[] rows,Dictionary<int,int[]> actions,float friction,float cutoff)=>(_rows,_actions,_friction,_cutoff)=(rows,actions,friction,cutoff);
    private static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    public static SourceCrouchGroundRecovery Parse(byte[] bytes)
    {
        Need(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==Fingerprint,"Unreviewed authored receiver product");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;var h=d.GetProperty("header");
        Need(N(d,"format")==1&&N(d,"state")==5001&&S(h,"type")=="S"&&S(h,"movetype")=="H"&&S(h,"physics")=="S"&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign recovery owner");
        var rows=d.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Need(rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,8))&&rows.Select(x=>S(x,"kind")).SequenceEqual(new[]{"hitvelset","explod","changeanim","velmul","velset","defencemulset","nothitby","changestate"}),"Foreign controller order");
        var actions=d.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name),x=>x.Value.EnumerateArray().Select(y=>y.GetInt32()).ToArray());
        Need(actions.Count==4&&actions[5002].SequenceEqual(new[]{1,2})&&actions[5007].SequenceEqual(new[]{4,5,-1})&&actions[5010].SequenceEqual(new[]{1,4})&&actions[5015].SequenceEqual(new[]{-1}),"Foreign recovery AIR");
        return new(rows,actions,d.GetProperty("friction").GetSingle(),d.GetProperty("cutoff").GetSingle());
    }
    public int AnimTime(int anim,int air)
    {
        Need(_actions.ContainsKey(anim)&&air>=0,"Foreign recovery animation");var times=_actions[anim];
        if(times[^1]<0)return checked(air+1);
        int duration=times.Sum();Need(air<=duration,"Overrun finite recovery AIR");return air-duration;
    }
    public SourceCrouchRecoveryCursor Begin(int anim,int previousState,int facing,int hitTime,int slide,float hitX,float x,float vx)
    {
        Need(previousState==5000&&anim is 5010 or 5002&&hitTime>=0&&vx==0,"Unproved 5000 to 5001 handoff");
        var c=new SourceCrouchRecoveryCursor(0,anim,0,facing,hitTime,slide,hitX,x,vx);Validate(c);return c;
    }
    public void Validate(SourceCrouchRecoveryCursor c)
    {
        Need(c.Time>=0&&c.HitTime>=-1&&c.Slide>=0&&c.Facing is -1 or 1&&float.IsFinite(c.HitX)&&float.IsFinite(c.X)&&float.IsFinite(c.Vx)&&c.HitX*c.Facing<0,"Unproved grounded recovery cursor");
        _=AnimTime(c.Anim,c.Air);int initial=c.Anim is 5010 or 5015?5010:5002;int duration=_actions[initial].Sum();
        Need(c.Time<=duration?c.Anim==initial&&c.Air==c.Time:c.Anim==initial+5&&c.Air==c.Time-duration,"Foreign chronological receiver AIR");
    }
    public SourceCrouchRecoveryStep Step(SourceCrouchRecoveryCursor c,int seed)
    {
        Validate(c);Need(seed>0,"Foreign native random seed");int anim=c.Anim,air=c.Air;float vx=c.Vx;bool returned=false,dust=false,defense=false,mask=false;var sites=new List<int>();var draws=new List<SourceCrouchRecoveryDraw>();
        int Draw(){int prior=seed,q=seed/127773;seed=checked((seed-q*127773)*16807-q*2836);if(seed<=0)seed+=int.MaxValue-(seed==0?1:0);draws.Add(new(prior,seed));return seed/(int.MaxValue/1000+1);}
        double Eval(JsonElement e)
        {
            string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");double A(int i)=>Eval(a[i]);
            if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
            if(k=="symbol")return v switch{"time"=>c.Time,"anim"=>anim,"prevstateno"=>5000,"facing"=>c.Facing,"animtime"=>AnimTime(anim,air),"hitover"=>c.HitTime<0?1:0,"random"=>Draw(),_=>throw new ArgumentException("Unproved recovery symbol "+v)};
            if(k=="call"&&v=="gethitvar")return S(a[0],"value") switch{"xvel"=>c.HitX,"slidetime"=>c.Slide,_=>throw new ArgumentException("Unproved recovery hit query")};
            if(k=="call"&&v=="ifelse")return A(0)!=0?A(1):A(2);
            Need(k=="binary","Unproved recovery operand");double l=A(0),r=A(1);return v switch{"="=>l==r?1:0,"<"=>l<r?1:0,"<="=>l<=r?1:0,">="=>l>=r?1:0,"*"=>(float)l*(float)r,"+"=>l+r,_=>throw new ArgumentException("Unproved recovery operator "+v)};
        }
        foreach(var row in _rows)
        {
            if(!row.GetProperty("all").EnumerateArray().All(e=>Eval(e)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e)!=0)))continue;
            var p=row.GetProperty("params").EnumerateArray().ToDictionary(v=>v[0].GetString()!,v=>v[1].GetString()!);sites.Add(N(row,"site"));
            switch(S(row,"kind"))
            {
                case "hitvelset":Need(p["x"]=="1","Foreign HitVelSet");vx=c.HitX*c.Facing;break;
                case "explod":Need(p["anim"]=="6051"&&p["postype"]=="P1","Foreign dust request");dust=true;break;
                case "changeanim":anim=checked((int)Eval(row.GetProperty("effect")));air=0;break;
                case "velmul":vx*=float.Parse(p["x"],CultureInfo.InvariantCulture);break;
                case "velset":vx=float.Parse(p["x"],CultureInfo.InvariantCulture);break;
                case "defencemulset":Need(p["value"]=="1","Foreign defense reset");defense=true;break;
                case "nothitby":Need(p["value"]=="SCA"&&p["time"]=="1","Foreign return mask");mask=true;break;
                case "changestate":Need(p["value"]=="0"&&p["ctrl"]=="1","Foreign return state");returned=true;break;
                default:throw new ArgumentException("Unproved recovery controller");
            }
            if(returned)break;
        }
        float x=c.X+vx*c.Facing;vx*=_friction;if(Math.Abs(vx)<_cutoff)vx=0;int hit=Math.Max(-1,c.HitTime-1);
        var next=returned?null:c with{Time=checked(c.Time+1),Anim=anim,Air=checked(air+1),HitTime=hit,X=x,Vx=vx};if(next!=null)Validate(next);
        return new(next,returned?0:null,x,vx,hit,seed,sites.ToArray(),draws.ToArray(),dust,defense,mask);
    }
}
