using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningPositiveFacts(SourceOpeningBank Bank,int State,int Time,int Anim,int Air,int Seed,int Life,int LifeMax,int Power,
    int Phase,int RoundNo,int RoundsExisted,bool Ctrl,float Vx,float Vy,int Helper7600,int Explod78000,string PeerName,string PeerAuthor,int Peer24,string P4Name,bool Single,bool NoDamage);
public sealed record SourceOpeningPositiveTransfer(int State,int Time,int Anim,int Air,bool Ctrl,float Vx,float Vy,SourceOpeningBank Bank,int Seed,int Life);
public sealed record SourceOpeningPositiveRequest(int State,int Site,string Kind,int Value=0,int Extra=0);
public sealed record SourceOpeningPositiveReceipt(SourceOpeningPositiveTransfer After,SourceOpeningPositiveTransfer[] Transfers,SourceOpeningPositiveRequest[] Requests,
    SourceOpeningRootDraw[] Draws,int Visited,int Power,bool PublicStateBoundary);

/// <summary>Opt-in, reviewed opening source rows; the post--1 bank and current
/// AIR cursor are external input. The public standing body is not interpreted
/// here, and reaching state 0 is not equivalent to granting control.</summary>
public sealed class SourceOpeningRootPositiveProgram
{
    public const string Fingerprint="1102cdeafaa905b679f0d5cbd1b0cd7fe703e4a80c40c847a326b037b2d0fc14";
    public const string OpeningFingerprint="c2ed5d7b4189afeda31dcac0eb80f1cc4c431af180c45706ae66a66b3e23e3ab";
    private sealed record Body(JsonElement Header,JsonElement[] Rows);
    private readonly Dictionary<int,Body> _states;
    private readonly Dictionary<int,int[]> _air;
    private SourceOpeningRootPositiveProgram(Dictionary<int,Body> states,Dictionary<int,int[]> air){_states=states;_air=air;}
    private static void Need(bool ok,string msg)=>SourceOrderedActorQueue.Require(ok,msg);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static int I(JsonElement e)=>int.Parse(e.GetString()!,CultureInfo.InvariantCulture);
    private static int B(bool v)=>v?1:0;
    private static SourceOpeningBank Copy(SourceOpeningBank b)=>new((int[])b.Vars.Clone(),(float[])b.Floats.Clone());
    public static SourceOpeningRootPositiveProgram Parse(byte[] data,string pin)
    {
        Need(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()==pin,"Unreviewed positive source.");
        using var doc=JsonDocument.Parse(data);var d=doc.RootElement;
        Need(N(d,"format")==1&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign source closure.");
        var bodies=d.GetProperty("positive").EnumerateArray().ToDictionary(x=>N(x,"state"),x=>new Body(x.GetProperty("header").Clone(),x.GetProperty("rows").EnumerateArray().Select(r=>r.Clone()).ToArray()));
        Need(bodies.OrderBy(x=>x.Key).Select(x=>(x.Key,x.Value.Rows.Length)).SequenceEqual(new[]{(190,6),(191,5),(192,5),(193,5),(5900,8)}),"Unproved source rows.");
        foreach(var body in bodies.Values)Need(body.Rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,body.Rows.Length)),"Unordered positive rows.");
        var air=d.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name),x=>x.Value.EnumerateArray().Select(y=>y.GetInt32()).ToArray());
        Need(air.Keys.Order().SequenceEqual(new[]{0,1,191,192,193}),"Unproved AIR domain.");return new(bodies,air);
    }
    public int ElementCount(int anim)=>_air.TryGetValue(anim,out var frames)?frames.Length:throw new ArgumentException("Unproved opening AIR.");
    public int AdvanceAir(int anim,int air)
    {
        Need(_air.TryGetValue(anim,out var frames)&&air>=0,"Unproved opening AIR cursor.");
        if(frames!.Any(x=>x==-1))return checked(air+1);
        int total=frames!.Sum();Need(air<=total,"Unproved finite opening AIR loop.");
        return air>=total?1:checked(air+1);
    }
    public int AnimTime(int anim,int air)
    {
        Need(_air.TryGetValue(anim,out var frames)&&air>=0,"Unproved opening AIR cursor.");
        return air-(frames!.Any(x=>x==-1)?-1:frames!.Sum());
    }
    public int ElemTime(int anim,int air,int element)
    {
        Need(_air.TryGetValue(anim,out var frames)&&element>=1&&element<=frames.Length&&air>=0,"Unproved positive AIR cursor.");
        return air-frames!.Take(element-1).Sum(x=>Math.Max(x,0));
    }
    public SourceOpeningPositiveReceipt Run(SourceOpeningPositiveFacts f)
    {
        Need(f.Bank.Vars.Length==60&&f.Bank.Floats.Length==40&&f.Bank.Floats.All(float.IsFinite)&&f.Time>=0&&f.Air>=0&&
            f.Seed>0&&f.Seed<int.MaxValue&&f.Life==f.LifeMax&&f.LifeMax==1000&&f.RoundNo==1&&f.RoundsExisted==0&&f.Phase is 0 or 1&&
            f.Helper7600 is 0 or 1&&f.Explod78000==0&&float.IsFinite(f.Vx)&&float.IsFinite(f.Vy)&&f.Single&&!f.NoDamage&&
            (StringComparer.OrdinalIgnoreCase.Equals(f.PeerName,"Zero")&&StringComparer.OrdinalIgnoreCase.Equals(f.PeerAuthor,"TightRiam")||f.PeerName=="Terry Bogard"&&f.PeerAuthor=="ikaruga")&&f.Peer24==0&&f.P4Name=="","Unproved quiet first-round positive facts.");
        Need(_states.ContainsKey(f.State)&&!f.Ctrl&&f.Vx==0&&f.Vy==0&&(f.State is 190 or 5900?f.Anim==0:f.Anim==f.State),"Unlinked positive state or header.");
        Need(f.Time<=420&&f.Air<=420,"Unproved positive clock range.");
        var bank=Copy(f.Bank);int state=f.State,time=f.Time,anim=f.Anim,air=f.Air,seed=f.Seed,life=f.Life;bool ctrl=f.Ctrl;float vx=f.Vx,vy=f.Vy;
        var transfers=new List<SourceOpeningPositiveTransfer>();var requests=new List<SourceOpeningPositiveRequest>();var draws=new List<SourceOpeningRootDraw>();int visited=0;
        SourceOpeningPositiveTransfer Capture()=>new(state,time,anim,air,ctrl,vx,vy,Copy(bank),seed,life);
        object Eval(JsonElement n)
        {
            string kind=S(n,"kind"),v=S(n,"value");var a=n.GetProperty("args");
            int Num(JsonElement x)=>(int)Eval(x);
            if(kind=="number")return int.Parse(v,CultureInfo.InvariantCulture);
            if(kind=="string")return v;
            if(kind=="symbol")return v switch{"roundno"=>f.RoundNo,"roundsexisted"=>f.RoundsExisted,"time"=>time,"anim"=>anim,"life"=>life,"lifemax"=>f.LifeMax,"p2name"=>f.PeerName,"p4name"=>f.P4Name,"teammode"=>"single","turns"=>"turns",_=>throw new ArgumentException("Unlinked positive symbol.")};
            if(kind=="redirect"){
                Need(S(a[0],"value")=="enemy","Foreign positive redirect.");
                if(S(a[1],"value")=="authorname")return f.PeerAuthor;
                Need(S(a[1],"value")=="var"&&Num(a[1].GetProperty("args")[0])==24,"Foreign positive peer slot.");return f.Peer24;}
            if(kind=="call"){int slot=Num(a[0]);return v switch{"var" when slot is >=0 and <60=>bank.Vars[slot],"numexplod" when slot==78000=>f.Explod78000,"numhelper" when slot==7600=>f.Helper7600,"animelemtime"=>ElemTime(anim,air,slot),_=>throw new ArgumentException("Unlinked positive call.")};}
            if(kind=="legacy-animelem"){Need(v=="=","Unproved animation comparator.");return B(ElemTime(anim,air,Num(a[0]))==Num(a[1]));}
            if(kind=="unary"){Need(v=="!","Unproved positive unary.");return B(Num(a[0])==0);}
            Need(kind=="binary","Unproved positive expression.");
            if(v=="&&")return B(Num(a[0])!=0&&Num(a[1])!=0);
            if(v=="||")return B(Num(a[0])!=0||Num(a[1])!=0);
            var l=Eval(a[0]);var r=Eval(a[1]);int c=l is string ls&&r is string rs?StringComparer.OrdinalIgnoreCase.Compare(ls,rs):((int)l).CompareTo((int)r);
            return B(v switch{"="=>c==0,"!="=>c!=0,">"=>c>0,">="=>c>=0,"<"=>c<0,"<="=>c<=0,_=>throw new ArgumentException("Unlinked positive comparator.")});
        }
        bool terminal=false;
        for(int depth=0;!terminal&&depth<4;depth++){
            var body=_states[state];int? target=null;
            foreach(var row in body.Rows){
                visited++;int site=N(row,"site");
                if(!row.GetProperty("all").EnumerateArray().All(x=>(int)Eval(x)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(x=>(int)Eval(x)!=0)))continue;
                string k=S(row,"kind");var e=row.GetProperty("effect");int value=0,extra=0;
                switch(k){
                    case "varrangeset":if(S(e,"bank")=="int")Array.Clear(bank.Vars);else if(S(e,"bank")=="float")Array.Clear(bank.Floats);else throw new ArgumentException("Unknown bank.");break;
                    case "lifeset":value=(int)Eval(e.GetProperty("value"));Need(value==0||value==f.LifeMax,"Unproved life write.");life=value;break;
                    case "varset":value=(int)Eval(e.GetProperty("value"));bank.Vars[N(e,"slot")]=value;break;
                    case "varrandom":
                        int lo=N(e,"lo"),hi=N(e,"hi"),before=seed,w=seed/127773;
                        seed=checked((seed-w*127773)*16807-w*2836);if(seed<=0)seed+=int.MaxValue-(seed==0?1:0);
                        value=lo+seed/(int.MaxValue/(hi-lo+1)+1);bank.Vars[N(e,"slot")]=value;draws.Add(new(site,before,seed,lo,hi,value));break;
                    case "changeanim":value=N(e,"animation");Need(N(e,"element")==1&&_air.ContainsKey(value),"Unproved AIR reset.");anim=value;air=0;break;
                    case "changestate":value=(int)Eval(e.GetProperty("value"));Need(_states.ContainsKey(value)||value==0,"Unlinked opponent-specific destination.");target=value;break;
                    case "assertspecial":value=S(e,"flag") switch{"intro"=>1,"nobardisplay"=>2,_=>throw new ArgumentException("Unlinked assertion.")};break;
                    case "playsnd":value=N(e,"group");extra=N(e,"sample");break;
                    default:throw new ArgumentException("Unlinked positive controller.");
                }
                requests.Add(new(state,site,k,value,extra));if(target!=null)break;
            }
            if(target is null)break;
            state=target.Value;time=0;
            if(state==0){terminal=true;transfers.Add(Capture());break;} // before public header/body
            var next=_states[state].Header;
            if(next.TryGetProperty("anim",out var an)){anim=I(an);air=0;}
            if(next.TryGetProperty("ctrl",out var ct))ctrl=I(ct)!=0;
            if(next.TryGetProperty("velset",out var vel)){Need(vel.GetString()=="0,0","Unproved header velocity.");vx=vy=0;}
            transfers.Add(Capture());
            Need(depth<3,"Positive state chain limit.");
        }
        return new(Capture(),transfers.ToArray(),requests.ToArray(),draws.ToArray(),visited,f.Power,terminal);
    }
}
