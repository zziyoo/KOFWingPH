using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningNegativeThreeFacts(SourceOpeningBank Bank,int Id,int Seat,int Owner,int State,int PreviousState,int Time,int Anim,
    int Phase,bool Alive,bool Hitpause,bool Ctrl,string Type,string Move,float Y,int Seed,int NumEnemy,int NumTarget,int Target10,
    bool InGuardDist,int PeerBack,int PeerFront,string PeerAuthor,int PeerState,int P2State,float[] Width,float[] PlayerWidth,int? PeerMarker78441=null);
public sealed record SourceOpeningNegativeThreeRequest(int Site,string Kind,float Value,float Extra);
public sealed record SourceOpeningNegativeThreeReceipt(SourceOpeningBank Bank,int State,int Time,int Anim,bool Ctrl,int Seed,float[] Width,
    float[] PlayerWidth,int[] Fired,SourceOpeningNegativeThreeRequest[] Requests,int Visited);

/// <summary>Reviewed original root -3 rows, limited to the living human root
/// and quiet two-player opening. Unsupported target, AI and foreign-state
/// routes fail closed. Width is an observed logical root modifier, not a
/// replacement of the authoritative battle collision system.</summary>
public sealed class SourceOpeningRootNegativeThreeProgram
{
    public const string Fingerprint=SourceOpeningRootPositiveProgram.Fingerprint;
    public const string OpeningFingerprint=SourceOpeningRootPositiveProgram.OpeningFingerprint;
    private readonly JsonElement[] _rows;
    private SourceOpeningRootNegativeThreeProgram(JsonElement[] rows)=>_rows=rows;
    private static void Need(bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static int B(bool b)=>b?1:0;
    public static SourceOpeningRootNegativeThreeProgram Parse(byte[] data,string pin)
    {
        Need(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()==pin,"Unreviewed negative three source.");
        using var doc=JsonDocument.Parse(data);var d=doc.RootElement;
        Need(N(d,"format")==1&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Unproved source authority.");
        var rows=d.GetProperty("negative").EnumerateArray().Single(x=>N(x,"state")==-3).GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Need(rows.Length==15&&rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,15)),"Unproved root -3 row order.");
        return new(rows);
    }
    public SourceOpeningNegativeThreeReceipt Run(SourceOpeningNegativeThreeFacts f)=>Run(f,false);
    public SourceOpeningNegativeThreeReceipt Run(SourceOpeningNegativeThreeFacts f,bool walk,bool normal=false,bool payment=false,bool thaw=false,bool recovery=false,bool nearNormal=false,bool kickNormal=false,bool farKick=false,bool heavy=false,bool nearHeavyKick=false,bool farHeavyKick=false,bool nearHeavyPunchFirst=false)
    {
        ArgumentNullException.ThrowIfNull(f);
        Need(f.Id>0&&f.Seat is 0 or 1&&f.Owner==f.Seat&&(f.State is 5900 or 190 or 191 or 192 or 193 or 0||walk&&f.State==20||normal&&SourceOpeningNormalProgram.IsLightState(f.State,nearNormal,kickNormal,farKick,heavy,nearHeavyKick,farHeavyKick,nearHeavyPunchFirst)||payment&&f.State==5000||recovery&&f.State==5001)
            &&f.Time>=0&&f.Phase is >=0 and <=2&&f.Alive&&(!f.Hitpause||payment)&&f.Type=="S"&&(f.Move=="I"||normal&&f.Move=="A"||payment&&f.Move=="H")&&f.Y==0
            &&f.NumEnemy==1&&(payment?f.NumTarget==f.Target10&&f.Target10 is 0 or 1:f.NumTarget==0&&f.Target10==0)&&(StringComparer.OrdinalIgnoreCase.Equals(f.PeerAuthor,"TightRiam")||f.PeerAuthor=="ikaruga")
            &&f.Seed>0&&f.Seed<int.MaxValue&&f.Bank.Vars.Length==60&&f.Bank.Floats.Length==40&&f.Bank.Floats.All(float.IsFinite)
            &&f.Bank.Vars[59] is -1 or 0&&f.Width is {Length:2}&&f.Width.All(float.IsFinite)&&f.PlayerWidth is {Length:2}&&f.PlayerWidth.All(float.IsFinite),
            "Unproved quiet root -3 boundary.");
        var bank=new SourceOpeningBank((int[])f.Bank.Vars.Clone(),(float[])f.Bank.Floats.Clone());
        var width=(float[])f.Width.Clone();var player=(float[])f.PlayerWidth.Clone();var fired=new List<int>();var requests=new List<SourceOpeningNegativeThreeRequest>();
        object Eval(JsonElement n)
        {
            string kind=S(n,"kind"),value=S(n,"value");var a=n.GetProperty("args");
            int Int(JsonElement x)=>(int)Eval(x);
            if(kind=="number")return int.Parse(value,CultureInfo.InvariantCulture);
            if(kind=="string")return value;
            if(kind=="symbol")return value switch{"numtarget"=>f.NumTarget,"alive"=>B(f.Alive),"ishelper"=>0,"numenemy"=>f.NumEnemy,"inguarddist"=>B(f.InGuardDist),
                "stateno"=>f.State,"prevstateno"=>f.PreviousState,"statetype"=>f.Type,"movetype"=>f.Move,"p2stateno"=>f.P2State,"id"=>f.Id,
                _=>throw new ArgumentException("Unlinked negative three symbol "+value)};
            if(kind=="call"){int slot=Int(a[0]);return value switch{"fvar" when thaw&&slot>=0&&slot<40=>(object)bank.Floats[slot],"var" when slot>=0&&slot<60=>bank.Vars[slot],"numtarget" when slot==10=>f.Target10,_=>throw new ArgumentException("Unlinked negative three call "+value)};}
            if(kind=="redirect"){
                if(S(a[0],"value")=="target"){
                    Need(thaw&&payment&&f.NumTarget==1&&f.Target10==1&&(f.PeerState==5000||recovery&&f.PeerState==5001)&&
                        (S(a[0],"kind")=="symbol"||S(a[0],"kind")=="call"&&Int(a[0].GetProperty("args")[0])==10),"Unproved owned target redirect.");
                    return S(a[1],"value") switch{"alive"=>1,"stateno"=>f.PeerState,"statetype"=>"S","movetype"=>"H",_=>throw new ArgumentException("Unlinked owned target fact.")};
                }
                Need(S(a[0],"kind")=="symbol"&&S(a[0],"value")=="enemy","Unproved target or helper redirect.");
                if(S(a[1],"kind")=="call"&&S(a[1],"value")=="numexplod"&&S(a[1].GetProperty("args")[0],"value")=="78441"){Need(f.PeerMarker78441 is >=0,"Missing peer marker observation");return f.PeerMarker78441!.Value;}
                return S(a[1],"value") switch{"backedgedist"=>f.PeerBack,"frontedgedist"=>f.PeerFront,"authorname"=>f.PeerAuthor,"stateno"=>f.PeerState,_=>throw new ArgumentException("Unlinked negative three peer fact.")};
            }
            if(kind=="unary"){Need(value=="!","Unlinked negative three unary.");return B(Int(a[0])==0);}
            if(kind=="interval"){Need(value=="=[]","Unproved interval.");int v=Int(a[0]);return B(v>=Int(a[1])&&v<=Int(a[2]));}
            Need(kind=="binary","Unlinked negative three expression.");
            if(value=="&&")return B(Int(a[0])!=0&&Int(a[1])!=0);
            if(value=="||")return B(Int(a[0])!=0||Int(a[1])!=0);
            object l=Eval(a[0]),r=Eval(a[1]);
            int c=l is string ls&&r is string rs?StringComparer.OrdinalIgnoreCase.Compare(ls,rs):l is float||r is float?Convert.ToSingle(l,CultureInfo.InvariantCulture).CompareTo(Convert.ToSingle(r,CultureInfo.InvariantCulture)):((int)l).CompareTo((int)r);
            return B(value switch{"="=>c==0,"!="=>c!=0,">="=>c>=0,"<="=>c<=0,">"=>c>0,"<"=>c<0,_=>throw new ArgumentException("Unproved negative three comparison.")});
        }
        foreach(var row in _rows)
        {
            if(f.Hitpause&&!row.GetProperty("params").EnumerateArray().Any(x=>x[0].GetString()=="ignorehitpause"&&x[1].GetString()=="1"))continue;
            if(!row.GetProperty("all").EnumerateArray().All(x=>(int)Eval(x)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(x=>(int)Eval(x)!=0)))continue;
            int site=N(row,"site");string type=S(row,"kind");fired.Add(site);var parameters=row.GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);
            switch(type){
                case "width":
                    Need(site==0&&parameters.Count==1&&parameters.TryGetValue("edge",out var edge),"Unlinked width controller.");
                    width[0]=float.Parse(parameters["edge"],CultureInfo.InvariantCulture);width[1]=0;requests.Add(new(site,type,width[0],width[1]));break;
                case "varset":
                    Need(site==5&&parameters.TryGetValue("var(55)",out var v)&&parameters.GetValueOrDefault("ignorehitpause")=="1","Unproved AI variable write.");
                    bank.Vars[55]=int.Parse(parameters["var(55)"],CultureInfo.InvariantCulture);requests.Add(new(site,type,55,bank.Vars[55]));break;
                default:throw new ArgumentException("Unproved active root -3 controller "+type);
            }
        }
        return new(bank,f.State,f.Time,f.Anim,f.Ctrl,f.Seed,width,player,fired.ToArray(),requests.ToArray(),_rows.Length);
    }
}
