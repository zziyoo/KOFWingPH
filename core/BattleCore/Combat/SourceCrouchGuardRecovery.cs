using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchGuardCursor(int State,int Time,int Anim,int Air,string Type,bool Control,int Facing,int HitTime,int Slide,float HitX,float X,float Vx,bool MaskIssued);
public sealed record SourceCrouchGuardStep(SourceCrouchGuardCursor? Next,int? TargetState,float X,float Vx,int HitTime,int Seed,int[] Sites,SourceCrouchRecoveryDraw[] Draws,bool DustRequested,bool Control,bool Invulnerable);

/// <summary>Original standing/crouching guard recovery after the reviewed 150/152 handoff.
/// Only this body, its local motion and the same-tick request to 130/131 are modeled;
/// the actual subsequent guard release, external collision, negative clock and production
/// fighter integration are not substituted by this slice.</summary>
public sealed class SourceCrouchGuardRecovery
{
    public const string Fingerprint="73d43eb94ab499845932196c32de697b26509a3603bbfa85c705509841b49a4a";
    private readonly Dictionary<int,JsonElement> _states;
    private readonly Dictionary<int,int> _timing;
    private readonly float _stand,_crouch,_cutoff;
    private SourceCrouchGuardRecovery(Dictionary<int,JsonElement> states,Dictionary<int,int> timing,float stand,float crouch,float cutoff)=>(_states,_timing,_stand,_crouch,_cutoff)=(states,timing,stand,crouch,cutoff);
    private static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    public static SourceCrouchGuardRecovery Parse(byte[] bytes)
    {
        Need(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==Fingerprint,"Unreviewed source guard recovery product");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
        Need(N(d,"format")==1&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign recovery authority");
        var states=d.GetProperty("states").EnumerateArray().ToDictionary(s=>N(s,"state"),s=>s.Clone());
        Need(states.Keys.Order().SequenceEqual(new[]{151,153}),"Foreign guard recovery states");
        foreach(var (state,b) in states){var h=b.GetProperty("header");string type=state==151?"S":"C";Need(S(h,"type")==type&&S(h,"movetype")=="H"&&S(h,"physics")==type&&int.Parse(S(h,"anim"))==(state==151?150:151),"Foreign guard header");
            var r=b.GetProperty("rows").EnumerateArray().ToArray();Need(r.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,8))&&r.Select(x=>S(x,"kind")).SequenceEqual(new[]{"hitvelset","explod","velset","ctrlset","nothitby","statetypeset","statetypeset","changestate"}),"Foreign guard controller order");}
        var a=d.GetProperty("actions");Need(a.EnumerateObject().Count()==2&&a.GetProperty("150").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{1})&&a.GetProperty("151").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{1}),"Foreign guard AIR");
        var timing=d.GetProperty("timing").EnumerateObject().ToDictionary(v=>int.Parse(v.Name),v=>v.Value.GetInt32());var f=d.GetProperty("friction");
        return new(states,timing,f.GetProperty("stand").GetSingle(),f.GetProperty("crouch").GetSingle(),d.GetProperty("standingCutoff").GetSingle());
    }
    public SourceCrouchGuardCursor Begin(int attack,int state,int previous,int facing,float hitX,float x,float vx)
    {
        Need(_states.ContainsKey(state)&&previous==state-1&&_timing.TryGetValue(attack,out _)&&vx==0,"Unproved guard handoff");
        var h=_states[state].GetProperty("header");int slide=_timing[attack];
        // The pinned Mugen guard defaults map guard.hit/slide/ctrl time to
        // ground.slidetime. Q200's final hitshake tick has already advanced
        // the hit clock once before the nested authored guard body.
        var cursor=new SourceCrouchGuardCursor(state,0,int.Parse(S(h,"anim")),0,S(h,"type"),false,facing,slide-1,slide,hitX,x,vx,false);Validate(cursor);return cursor;
    }
    public int AnimTime(SourceCrouchGuardCursor c){Need(c.Air is 0 or 1,"Foreign finite guard AIR");return c.Air-1;}
    public void Validate(SourceCrouchGuardCursor c)
    {
        Need(_states.ContainsKey(c.State)&&c.Anim==(c.State==151?150:151)&&c.Air==(c.Time==0?0:1)&&c.Type is "S" or "C"&&c.Facing is -1 or 1&&c.Slide>0&&c.Time>=0&&c.Time<=c.Slide&&c.HitTime==Math.Max(-1,c.Slide-1-c.Time)&&float.IsFinite(c.HitX)&&float.IsFinite(c.X)&&float.IsFinite(c.Vx)&&c.HitX*c.Facing<0,"Foreign guard recovery cursor");
    }
    public SourceCrouchGuardStep Step(SourceCrouchGuardCursor c,int seed,bool heldDown,int var59,int var55)
    {
        Validate(c);Need(seed>0&&var59==-1&&var55==0,"Unproved guard command/RNG boundary");
        string type=c.Type;float vx=c.Vx;bool ctrl=c.Control,issued=c.MaskIssued,dust=false,mask=false;int? target=null;var sites=new List<int>();var draws=new List<SourceCrouchRecoveryDraw>();
        int Draw(){int prior=seed,q=seed/127773;seed=checked((seed-q*127773)*16807-q*2836);if(seed<=0)seed+=int.MaxValue-(seed==0?1:0);draws.Add(new(prior,seed));return seed/(int.MaxValue/1000+1);}
        static double F(object x)=>x is int i?i:x is double d?d:x is float f?f:throw new ArgumentException("Foreign guard operand");
        static bool T(object x)=>F(x)!=0;static int B(bool b)=>b?1:0;
        object Eval(JsonElement e)
        {
            string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");object A(int i)=>Eval(a[i]);
            if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
            if(k=="string")return v;
            if(k=="symbol")return v switch{"time"=>c.Time,"facing"=>c.Facing,"statetype"=>type,"hitover"=>B(c.HitTime<0),"random"=>Draw(),_=>throw new ArgumentException("Foreign guard symbol "+v)};
            if(k=="call"&&v=="gethitvar")return S(a[0],"value") switch{"xvel"=>c.HitX,"slidetime"=>c.Slide,"ctrltime"=>c.Slide,_=>throw new ArgumentException("Foreign guard hit query")};
            if(k=="call"&&v=="var")return F(A(0)) switch{59=>var59,55=>var55,_=>throw new ArgumentException("Foreign guard variable")};
            Need(k=="binary","Foreign guard expression");
            if(S(a[0],"kind")=="symbol"&&S(a[0],"value")=="command"){Need(S(a[1],"value")=="holddown"&&v is "=" or "!=","Foreign guard command");return B(v=="="?heldDown:!heldDown);}
            object l=A(0),r=A(1);
            if(l is string||r is string){Need(v is "=" or "!=","Foreign type equality");bool eq=l is string l0&&r is string r0&&StringComparer.OrdinalIgnoreCase.Equals(l0,r0);return B(v=="="?eq:!eq);}
            return v switch{"="=>B(F(l)==F(r)),"!="=>B(F(l)!=F(r)),"<"=>B(F(l)<F(r)),"<="=>B(F(l)<=F(r)),"*"=>(float)F(l)*(float)F(r),_=>throw new ArgumentException("Foreign guard operation "+v)};
        }
        foreach(var row in _states[c.State].GetProperty("rows").EnumerateArray())
        {
            string kind=S(row,"kind");if(kind=="nothitby"&&issued)continue;
            if(!row.GetProperty("all").EnumerateArray().All(e=>T(Eval(e)))||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>T(Eval(e)))))continue;
            var p=row.GetProperty("params").EnumerateArray().ToDictionary(v=>v[0].GetString()!,v=>v[1].GetString()!);sites.Add(N(row,"site"));
            switch(kind)
            {
                case "hitvelset":Need(p["x"]=="1","Foreign HitVelSet");vx=c.HitX*c.Facing;break;
                case "explod":Need(p["anim"]=="6051"&&p["postype"]=="P1","Foreign guard dust request");dust=true;break;
                case "velset":vx=float.Parse(p["x"],CultureInfo.InvariantCulture);break;
                case "ctrlset":Need(p["value"]=="1","Foreign control");ctrl=true;break;
                case "nothitby":Need(p["value"]=="SCA"&&p["time"]=="1"&&p["persistent"]=="0","Foreign guard return mask");issued=true;mask=true;break;
                case "statetypeset":type=p["statetype"];Need(type==p["physics"]&&type is "S" or "C","Foreign guard physics");break;
                case "changestate":target=int.Parse(p["value"]);Need(target==(c.State==151?130:131)&&p["ctrl"]=="1","Foreign guard recovery target");ctrl=true;break;
                default:throw new ArgumentException("Foreign guard controller");
            }
            if(target.HasValue)break;
        }
        float x=c.X+vx*c.Facing;vx*=type=="S"?_stand:_crouch;if(type=="S"&&Math.Abs(vx)<_cutoff)vx=0;int hit=Math.Max(-1,c.HitTime-1);
        SourceCrouchGuardCursor? next=target.HasValue?null:c with{Time=checked(c.Time+1),Air=1,Type=type,Control=ctrl,HitTime=hit,X=x,Vx=vx,MaskIssued=issued};if(next!=null)Validate(next);
        return new(next,target,x,vx,hit,seed,sites.ToArray(),draws.ToArray(),dust,ctrl,mask);
    }
}
