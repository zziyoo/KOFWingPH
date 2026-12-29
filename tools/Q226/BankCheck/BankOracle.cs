using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

public sealed class BankOracle
{
    private readonly SourceCrouchRootBankChain _program;
    private readonly Dictionary<string,Dictionary<(int,int),JsonElement>> _cases;
    private readonly Dictionary<(string Route,int Tick,int Seat),SourceCrouchRootBankReceipt> _receipts=new();
    private readonly Dictionary<(string Route,int Tick,int Seat),(int[],float[])> _overlay=new();
    private readonly HashSet<int> _unknownI=[],_unknownF=[];
    private int _frames,_checks,_knownI,_knownF,_draws,_restores,_knownPower,_knownLife;
    public IEnumerable<string> Routes=>_cases.Keys;
    private static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static string Key(string r)=>r.Replace(".log.gz","");
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    static int[] I(JsonElement e)=>e.EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    static uint[] U(JsonElement e)=>e.EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
    static float F(JsonElement e,string k)=>BitConverter.UInt32BitsToSingle(e.GetProperty(k).GetUInt32());
    static string L<T>(IEnumerable<T> v)=>string.Join(',',v);
    void Eq<T>(T actual,T expected,string why){if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"{why}: expected {expected}, got {actual}");_checks++;}
    public BankOracle(string path,SourceCrouchRootBankChain program)
    {
        _program=program;byte[] raw=File.ReadAllBytes(path);Eq(Hash(raw),"c9b0781f2cd71a8ff0a09153f06d53ef17c18014a248d0dd4d0e9c19c5399ac5","private two-run bank projection");
        using var d=JsonDocument.Parse(raw);Eq(N(d.RootElement,"rounds"),2,"real independent observations");
        _cases=d.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(r=>S(r,"route"),r=>r.GetProperty("frames").EnumerateArray().ToDictionary(f=>(N(f,"tick"),N(f,"seat")),f=>f.Clone()));
    }
    public (SourceCrouchRootBankReceipt Receipt,int[] Vars,float[] Floats)? Observe(string route,int t,int seat,string[] names,SourceCrouchOpeningCursor? motion=null)
    {
        route=Key(route);if(!_cases[route].TryGetValue((t,seat),out var n))return null;
        string at=$"{route}:{t}:seat{seat}";Eq(L(names.Order(StringComparer.Ordinal)),L(n.GetProperty("names").EnumerateArray().Select(v=>v.GetString()!)),at+" computed named truth");
        var f=new SourceCrouchRootBankFacts(N(n,"state"),N(n,"previous"),N(n,"time"),N(n,"anim"),N(n,"animTime"),S(n,"type"),S(n,"move"),B(n,"ctrl"),N(n,"face"),F(n,"x"),F(n,"y"),F(n,"vx"),F(n,"vy"),N(n,"life"),N(n,"power"),N(n,"seed"),I(n.GetProperty("bank")),U(n.GetProperty("floats")).Select(BitConverter.UInt32BitsToSingle).ToArray(),
            N(n,"peerState"),N(n,"peerTime"),S(n,"peerType"),S(n,"peerMove"),B(n,"peerCtrl"),N(n,"peerLife"),F(n,"peerX"),F(n,"peerY"),F(n,"peerVy"),names);
        if(motion!=null){
            var a=seat==0?motion.Seat0:motion.Seat1;
            Eq(a.State,f.State,at+" root state");Eq(a.Type,f.Type,at+" root type");Eq(a.Time,f.Time,at+" root time");Eq(a.X,f.X,at+" root X");Eq(a.Y,f.Y,at+" root Y");Eq(a.Vx,f.Vx,at+" root VX");Eq(a.Vy,f.Vy,at+" root VY");
            // Peer chronological observation remains exterior; source motion owns the current root.
            f=f with{State=a.State,Type=a.Type,Ctrl=a.Control,Time=a.Time,Anim=a.Anim,Face=a.Facing,X=a.X,Y=a.Y,Vx=a.Vx,Vy=a.Vy};
        }
        var snap=JsonSerializer.Serialize(f);var r=_program.Execute(f);var restored=JsonSerializer.Deserialize<SourceCrouchRootBankFacts>(snap)!;
        Eq(JsonSerializer.Serialize(r),JsonSerializer.Serialize(_program.Execute(restored)),at+" root bank/RNG restoration");Eq(JsonSerializer.Serialize(f),snap,at+" prior bank unchanged");
        Eq(r.Seed,N(n,"expectedSeed"),at+" exact pre-1 RNG");
        var draws=n.GetProperty("draws").EnumerateArray().ToArray();Eq(draws.Length,r.Draws.Length,at+" RNG count");
        for(int i=0;i<draws.Length;i++){Eq(r.Draws[i].Before,draws[i][1].GetInt32(),at+" RNG before");Eq(r.Draws[i].After,draws[i][2].GetInt32(),at+" RNG after");}
        Eq(L(r.Draws.Select(d=>d.Site)),"56,141,142",at+" original RNG sites");_draws+=r.Draws.Length;
        foreach(var site in I(n.GetProperty("sites3")))if(!r.Fired3.Contains(site)&&!r.Maybe3.Contains(site))throw new Exception(at+" missing native -3 site "+site);
        foreach(var site in I(n.GetProperty("sites2")))if(!r.Fired2.Contains(site)&&!r.Maybe2.Contains(site))throw new Exception(at+" missing native -2 site "+site);
        int[] expected=I(n.GetProperty("expectedBank"));uint[] bits=U(n.GetProperty("expectedFloats"));
        int[] merged=expected.ToArray();float[] floats=bits.Select(BitConverter.UInt32BitsToSingle).ToArray();
        for(int i=0;i<60;i++){if(r.Vars[i] is int v){Eq(v,expected[i],at+" integer slot "+i);merged[i]=v;_knownI++;}else _unknownI.Add(i);}
        for(int i=0;i<40;i++){if(r.Floats[i] is float v){Eq(BitConverter.SingleToUInt32Bits(v),bits[i],at+" float slot "+i);floats[i]=v;_knownF++;}else _unknownF.Add(i);}
        Eq(r.Vars[21].HasValue,true,at+" derived random slot");
        if(r.Power.HasValue){Eq(r.Power.Value,N(n,"expectedPower"),at+" root power");_knownPower++;}
        if(r.Life.HasValue){Eq(r.Life.Value,N(n,"expectedLife"),at+" root life");_knownLife++;}
        _receipts.Add((route,t,seat),r);_overlay.Add((route,t,seat),(merged,floats));_frames++;_restores++;
        return(r,merged,floats);
    }
    public (SourceCrouchRootBankReceipt Receipt,int[] Vars,float[] Floats) Selected(string route,int seat)
    {var k=(Key(route),366,seat);var b=_overlay[k];return(_receipts[k],b.Item1,b.Item2);}
    public void Finish()
    {
        Eq(_frames,640,"real quiet root observations");Eq(_restores,_frames,"root bank restore");Eq(_draws,1920,"exact RNG draws");
        Eq(_knownI,37120,"derived integer count");Eq(_knownF,25600,"derived float count");Eq(L(_unknownI.Order()),"36,37","explicit unresolved slots");Eq(_unknownF.Count,0,"no unresolved float slot");
        Console.WriteLine($"Q226 BANK PASS: {_frames} root observations/{_restores} restores, {_draws} logical RNG draws, {_knownI} derived integer values, {_knownF} derived float values, {_checks} checks; known power {_knownPower}/{_frames}, life {_knownLife}/{_frames}; unresolved integer slots {L(_unknownI.Order())}; floats {L(_unknownF.Order())}.");
    }
}
