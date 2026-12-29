using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningStandingFacts(SourceOpeningBank Bank,int Id,int Seat,int Owner,int State,int Time,int Anim,int Air,int AnimTime,
    bool Ctrl,bool Alive,string Type,string Move,string Physics,int SpritePriority,int Seed,int Phase,float X,float Y,float Vx,float Vy,int Facing,int AfterImageTime,int SystemVar1);
public sealed record SourceOpeningStandingRequest(int Site,string Kind,float Value,float Extra);
public sealed record SourceOpeningStandingReceipt(SourceOpeningBank Bank,int State,int Time,int Anim,int Air,int AnimTime,bool Ctrl,int Seed,
    float X,float Y,float Vx,float Vy,int Facing,int AfterImageTime,int SystemVar1,int[] Fired,SourceOpeningStandingRequest[] Requests);

/// <summary>The actual authored state 0 wins over the public ZSS candidate.
/// Its ordinary living root body is executed at the source transfer or direct
/// state boundary; lethal, helper and AI turn routes remain outside this proof.</summary>
public sealed class SourceOpeningAuthoredStandingProgram
{
    public const string Fingerprint="021bd7a58b2a89d06f4c3be6d0a7ab07e6300739af6b88518760da97ab902db6";
    private readonly JsonElement[] _rows;
    private readonly Dictionary<int,int[]> _air;
    private SourceOpeningAuthoredStandingProgram(JsonElement[] rows,Dictionary<int,int[]> air){_rows=rows;_air=air;}
    private static void Need(bool ok,string msg)=>SourceOrderedActorQueue.Require(ok,msg);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static int B(bool b)=>b?1:0;
    public static SourceOpeningAuthoredStandingProgram Parse(byte[] data,string pin){
        Need(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()==pin,"Unreviewed authored standing product.");
        using var doc=JsonDocument.Parse(data);var d=doc.RootElement;
        Need(N(d,"format")==1&&N(d,"line")==30&&S(d,"ownerSha256")=="ef7c9e4dc32b4e44e1d11dd40ae6881449380305daa28de07251f45f892fe933"&&S(d,"publicShadow")=="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0"&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Unproved authored standing authority.");
        var header=d.GetProperty("header");Need(S(header,"type")=="S"&&S(header,"physics")=="S"&&S(header,"sprpriority")=="0","Unproved standing header.");
        var rows=d.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();Need(rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,6)),"Unproved standing controller order.");
        var air=d.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name),x=>x.Value.EnumerateArray().Select(y=>y.GetInt32()).ToArray());
        Need(air.Keys.Order().SequenceEqual(new[]{0,1,5}),"Unproved authored standing AIR.");return new(rows,air);
    }
    public int ElemTime(int anim,int air,int element){
        Need(_air.TryGetValue(anim,out var frames)&&element>0&&element<=frames.Length&&air>=0,"Unproved standing AIR cursor.");
        return air-frames!.Take(element-1).Sum();
    }
    public int ElementCount(int anim)=>_air.TryGetValue(anim,out var frames)?frames.Length:throw new ArgumentException("Unproved standing AIR.");
    public int AdvanceAir(int anim,int air){Need(_air.ContainsKey(anim)&&air>=0&&air<=_air[anim].Sum(),"Unproved finite standing AIR loop.");return air>=_air[anim].Sum()?1:checked(air+1);}
    public int AnimTime(int anim,int air){Need(_air.ContainsKey(anim)&&air>=0,"Unproved standing AIR action.");return air-_air[anim].Sum();}
    public SourceOpeningStandingReceipt Run(SourceOpeningStandingFacts f,SourceOpeningWalkProgram? walk=null,SourceOpeningNormalProgram? normal=null,SourceOpeningRecoveryProgram? recovery=null)
    {
        Need(f.Id>0&&f.Seat is 0 or 1&&f.Owner==f.Seat&&f.State==0&&f.Time>=0&&f.Air>=0&&f.Alive&&f.Type=="S"&&f.Move=="I"&&f.Physics=="S"&&f.SpritePriority==0&&
            f.Phase is >=0 and <=2&&f.Seed>0&&f.Seed<int.MaxValue&&f.Bank.Vars.Length==60&&f.Bank.Floats.Length==40&&f.Bank.Floats.All(float.IsFinite)&&f.Bank.Vars[59] is 0 or -1&&
            f.Facing is -1 or 1&&float.IsFinite(f.X)&&f.Y==0&&float.IsFinite(f.Vx)&&float.IsFinite(f.Vy)&&f.AfterImageTime>=0,
            "Unproved authored standing input.");
        Need(f.Anim is 0 or 1 or 5 or 191 or 192 or 193||walk?.OwnsAir(f.Anim)==true||normal?.OwnsAir(f.Anim)==true||recovery?.OwnsHeldAir(f.Anim)==true,"Unlinked standing entry animation.");
        if(_air.ContainsKey(f.Anim))Need(f.AnimTime==AnimTime(f.Anim,f.Air),"Unproved native standing AIR clock.");
        else if(normal?.OwnsAir(f.Anim)==true)Need(f.AnimTime==normal.AnimTimeFor(f.Anim,f.Air),"Unproved incoming normal AIR.");
        else if(walk?.OwnsAir(f.Anim)==true)Need(f.AnimTime==walk.AnimTime(f.Anim,f.Air),"Unproved incoming walk AIR.");
        else Need(f.AnimTime==f.Air+1,"Unproved held opening AIR clock.");
        var bank=new SourceOpeningBank((int[])f.Bank.Vars.Clone(),(float[])f.Bank.Floats.Clone());
        int anim=f.Anim,air=f.Air,at=f.AnimTime,after=f.AfterImageTime;float vx=f.Vx,vy=f.Vy;
        var fired=new List<int>();var req=new List<SourceOpeningStandingRequest>();
        object Eval(JsonElement e){
            string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");int I(int i)=>(int)Eval(a[i]);
            if(k=="number")return int.Parse(v,CultureInfo.InvariantCulture);
            if(k=="symbol")return v switch{"anim"=>anim,"animtime"=>at,"time"=>f.Time,"alive"=>B(f.Alive),"ishelper"=>0,"ctrl"=>B(f.Ctrl),_=>throw new ArgumentException("Unproved standing symbol "+v)};
            if(k=="call"){
                if(v=="ifelse")return I(0)!=0?I(1):I(2);
                Need(v=="var"&&I(0) is >=0 and <60,"Unproved standing variable.");
                return bank.Vars[I(0)];
            }
            if(k=="unary"){Need(v=="!","Unproved standing unary.");return B(I(0)==0);}
            if(k=="interval"){Need(v=="!=[]","Unproved standing interval.");int n=I(0);return B(!(n>=I(1)&&n<=I(2)));}
            Need(k=="binary","Unproved standing expression.");
            if(v=="&&")return B(I(0)!=0&&I(1)!=0);
            if(v=="||")return B(I(0)!=0||I(1)!=0);
            return B(v switch{"="=>I(0)==I(1),"!="=>I(0)!=I(1),_=>throw new ArgumentException("Unproved standing comparison.")});
        }
        foreach(var row in _rows){
            if(!row.GetProperty("all").EnumerateArray().All(x=>(int)Eval(x)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(x=>(int)Eval(x)!=0)))continue;
            int site=N(row,"site");var e=row.GetProperty("effect");string k=S(row,"kind");fired.Add(site);
            switch(k){
                case "changeanim":anim=(int)Eval(e.GetProperty("value"));Need(_air.ContainsKey(anim),"Unproved standing destination AIR.");air=0;at=AnimTime(anim,air);req.Add(new(site,"anim",anim,0));break;
                case "velset":vx=(int)Eval(e.GetProperty("x"));vy=(int)Eval(e.GetProperty("y"));req.Add(new(site,"vel",vx,vy));break;
                case "afterimage":after=(int)Eval(e.GetProperty("time"));Need(after==1,"Unproved afterimage source request.");req.Add(new(site,"after",after,0));break;
                default:throw new ArgumentException("Unlinked standing controller "+k);
            }
        }
        return new(bank,0,f.Time,anim,air,at,f.Ctrl,f.Seed,f.X,f.Y,vx,vy,f.Facing,after,f.SystemVar1,fired.ToArray(),req.ToArray());
    }
}

public sealed record SourceOpeningStandingTransferReceipt(SourceOpeningPositiveReceipt Positive,SourceOpeningStandingReceipt Standing);

/// <summary>Source host intro subsection from pinned native system.go:
/// the screen round animation result is a supplied boundary, never re-run.
/// First control grant and position reset are separate from authored state 0.
/// Unobserved non-standing transition at grant fails closed.</summary>
public sealed record SourceOpeningRoundActor(int Id,int Seat,int State,int Time,int Anim,bool Ctrl,bool Alive,bool Active,bool NoReset,
    float X,float Y,float Vx,float Vy,int Facing,float StartX,float StartY,int StartFace);
public sealed record SourceOpeningRoundFacts(int Intro,int CtrlTime,bool IntroAsserted,bool Advance,int Round,SourceOpeningRoundActor[] Roots);
public sealed record SourceOpeningRoundEvent(string Kind,int Seat,int Id);
public sealed record SourceOpeningRoundReceipt(int Intro,SourceOpeningRoundActor[] Roots,SourceOpeningRoundEvent[] Events);
public static class SourceOpeningRoundClock
{
    public const string EngineSystemFingerprint="cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1";
    public static SourceOpeningRoundReceipt Run(SourceOpeningRoundFacts f){
        SourceOrderedActorQueue.Require(f.Round==1&&f.Intro>=0&&f.CtrlTime>0&&f.Roots.Length==2&&f.Roots.Select(r=>r.Seat).SequenceEqual(new[]{0,1})&&f.Roots.All(r=>r.Id>0&&r.Facing is -1 or 1&&r.StartFace is -1 or 1&&float.IsFinite(r.StartX)&&float.IsFinite(r.StartY)),"Unproved quiet round clock.");
        int intro=f.Intro;var roots=f.Roots.ToArray();var events=new List<SourceOpeningRoundEvent>();
        if(f.Advance){
            if(intro>f.CtrlTime){intro--;if(f.IntroAsserted&&intro<=f.CtrlTime)intro=f.CtrlTime+1;}
            else if(intro>0){
                if(intro==f.CtrlTime)
                    for(int i=0;i<roots.Length;i++){var r=roots[i];if(r.Active&&!r.NoReset){roots[i]=r with {X=r.StartX,Y=r.StartY,Vx=0,Vy=0,Facing=r.StartFace};events.Add(new("reset",r.Seat,r.Id));}}
                intro--;
                if(intro==0)
                    for(int i=0;i<roots.Length;i++){var r=roots[i];if(r.Alive&&r.Active){
                        SourceOrderedActorQueue.Require(r.State==0||r.NoReset,"Unproved non-standing control grant transfer.");
                        roots[i]=r with {Ctrl=true};events.Add(new("ctrl",r.Seat,r.Id));}}
            }
        }
        return new(intro,roots,events.ToArray());
    }
}
