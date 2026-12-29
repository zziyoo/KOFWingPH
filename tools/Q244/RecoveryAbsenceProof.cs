using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

// Private actual physical trace. For these passive-human receiver routes,
// x+a can never be recognized by the key-controlled command helper.
public sealed class RecoveryAbsenceProof
{
    private readonly Dictionary<string,(int Seat,int Last)> routes=new();
    private int samples,checks;
    static int N(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
    static string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
    static string H(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    void Need(bool v,string why){if(!v)throw new ArgumentException(why);checks++;}
    static bool HasAssignment(JsonElement x)=>x.ValueKind==JsonValueKind.Object&&(x.TryGetProperty("kind",out var k)&&k.GetString()=="assign"||x.EnumerateObject().Any(p=>HasAssignment(p.Value)))||x.ValueKind==JsonValueKind.Array&&x.EnumerateArray().Any(HasAssignment);
    static Dictionary<string,string> Params(JsonElement x)=>x.GetProperty("params").EnumerateArray().ToDictionary(p=>p[0].GetString()!,p=>p[1].GetString()!);
    public RecoveryAbsenceProof(string path,byte[] command,SourceOpeningPhysicalCommandClock clock)
    {
        Need(H(command)=="16bd6ada2851c79eb8434b4196d2926f6e91c604de602cab3f96b567cf8385c5","exact helper command program");
        using var cd=JsonDocument.Parse(command);var c=cd.RootElement;var definitions=c.GetProperty("definitions").EnumerateArray().Where(r=>S(r,"name")=="recovery").ToArray();
        Need(definitions.Length==1&&definitions[0].GetProperty("entries").EnumerateArray().Any(p=>p[0].GetString()=="command"&&p[1].GetString()=="x+a"),"exact recovery command");
        Need(c.GetProperty("remap").EnumerateArray().All(p=>p[0].GetString()==p[1].GetString()),"no physical button remapping");
        var rows=c.GetProperty("commandBody").GetProperty("rows").EnumerateArray().ToArray();Need(rows.Length==88&&!rows.Any(HasAssignment),"complete command-helper body, no hidden trigger assignment");
        var writes=rows.Where(r=>Params(r).ContainsKey("var(6)")||Params(r).TryGetValue("v",out var i)&&i=="6").ToArray();
        Need(writes.Length==2&&N(writes[0],"site")==62&&N(writes[1],"site")==63&&S(writes[0],"kind")=="varset"&&Params(writes[0])["var(6)"]=="3"&&S(writes[1],"kind")=="varadd"&&Params(writes[1])["var(6)"]=="-1","two exact helper var6 writers");
        Need(writes[0].GetProperty("groups")[0][0].GetProperty("args")[1].GetProperty("value").GetString()=="recovery","writer uses that command");
        Need(writes[1].GetProperty("groups")[0][0].GetProperty("value").GetString()==">","decrement only positive");
        var creator=c.GetProperty("creators").EnumerateArray().Single(r=>Params(r).GetValueOrDefault("id")=="99999");var cp=Params(creator);
        Need(cp["stateno"]=="99999"&&cp["keyctrl"]=="1","real key-controlled helper creator");
        byte[] raw=File.ReadAllBytes(path);Need(H(raw)=="70c35a52e44cdda6b76a1de92203559342d3bfd1d4cc7d26e3ac63fbfb9c7912","exact independent receiver input trace");
        using var doc=JsonDocument.Parse(raw);var d=doc.RootElement;Need(N(d,"rounds")==2&&N(d,"format")==1,"two rounds");
        foreach(var r in d.GetProperty("cases").EnumerateArray())
        {
            string route=S(r,"route");int seat=N(r,"receiver");Need(seat==1-(route[0]-'0'),"actual passive receiver identity");
            var physical=r.GetProperty("physical").EnumerateArray().Select(p=>p.GetInt32()).ToArray();
            var a=clock.Empty(seat);var b=clock.Empty(seat);int h6=0;
            foreach(int p in physical)
            {
                Need(p>=0&&(p&~15)==0,"only actual directional input");
                a=clock.Sample(a,new((InputBits)p,1));b=clock.Sample(b,new((InputBits)p,-1));
                bool ra=clock.Active(a).Contains("recovery"),rb=clock.Active(b).Contains("recovery");Need(!ra&&!rb,"recovery cannot be recognized, either facing");
                // Actual command helper is born with a zeroed bank; the two
                // pinned writers are a hold-buffer assignment and decrement.
                if(ra)h6=3;if(h6>0)h6--;Need(h6==0,"no source var6 recovery request");samples++;
            }
            routes.Add(route,(seat,physical.Length-1));
        }
        Need(routes.Count==14&&samples==5828,"complete actual tail-prefix input coverage");
    }
    public bool Covers(string route,int tick,int seat)
    {
        route=route.Replace(".log.gz","");
        return routes.TryGetValue(route,out var r)&&r.Seat==seat&&tick>=0&&tick<=r.Last;
    }
    public void Finish()=>Console.WriteLine($"Q244 NO RECOVERY: {routes.Count} routes, {samples} direction-only samples checked under both facings, {checks} source/clock checks.");
}
