using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

public sealed class PrefixOracle
{
    private readonly Dictionary<string,JsonElement> _physical;
    private readonly Dictionary<string,Dictionary<(int,int),JsonElement>> _prefix;
    private readonly SourceCrouchHumanPrefix _host;
    private readonly BankOracle _bank;
    private int _checks,_samples,_restores,_selected,_none,_visits,_handoffs;
    public IEnumerable<string> Routes=>_physical.Keys;
    private static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static string Key(string route)=>route.Replace(".log.gz","");
    static int N(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
    static string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
    static bool B(JsonElement x,string k)=>x.GetProperty(k).GetBoolean();
    static int[] I(JsonElement x)=>x.EnumerateArray().Select(y=>y.GetInt32()).ToArray();
    static string L<T>(IEnumerable<T>x)=>string.Join(',',x);
    void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");_checks++;}
    public PrefixOracle(string physical,string prefix,SourceCrouchHumanPrefix host,BankOracle bank)
    {
        _host=host;_bank=bank;byte[] a=File.ReadAllBytes(physical),b=File.ReadAllBytes(prefix);
        Eq(Hash(a),"ca95b6d51e8ce6ffcd2a4b99ac18c4eced20b5dce3f3a188667b259cc56c8116","Q222 native physical projection");
        Eq(Hash(b),"228846fad20ecbcf92fef639f838c32a0b2d685b8606b08360737a54d10eb36b","Q224 native prefix projection");
        using var p=JsonDocument.Parse(a);using var q=JsonDocument.Parse(b);
        Eq(N(q.RootElement,"rounds"),2,"native independent runs");
        _physical=p.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(v=>S(v,"route"),v=>v.Clone());
        _prefix=q.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(v=>S(v,"route"),v=>v.GetProperty("frames").EnumerateArray().ToDictionary(f=>(N(f,"tick"),N(f,"seat")),f=>f.Clone()));
        Eq(L(_physical.Keys),L(_prefix.Keys),"physical and prefix route ownership");
    }
    SourceCrouchPrefixRootFacts Facts(JsonElement n)
        =>new(N(n,"state"),S(n,"type"),B(n,"ctrl"),N(n,"round"),I(n.GetProperty("bank")),N(n,"power"),N(n,"life"),N(n,"rootId"),n.GetProperty("helperLow").GetArrayLength()==4);
    public SourceCrouchPrefixCursor Begin(string route)
    {
        var c=_host.Begin();for(int i=0;i<308;i++)c=Step(route,c,i,1,-1);return c;
    }
    public SourceCrouchPrefixCursor Step(string route,SourceCrouchPrefixCursor c,int t,int face0,int face1,SourceCrouchOpeningCursor? motion=null)
    {
        route=Key(route);var keys=I(_physical[route].GetProperty("levels")[t]);var why=$"{route}:{t}";
        Eq(c.Commands.Tick,t,why+" sample tick");
        var snap=JsonSerializer.Serialize(c);
        var a=_host.Sample(c,keys[0],keys[1],face0,face1,motion);
        var restored=JsonSerializer.Deserialize<SourceCrouchPrefixCursor>(snap)!;
        var b=_host.Sample(restored,keys[0],keys[1],face0,face1,motion);
        Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b),why+" paired restore");Eq(JsonSerializer.Serialize(c),snap,why+" prior unchanged");
        _samples++;_restores++;
        for(int seat=0;seat<2;seat++)
        {
            if(!_prefix[route].TryGetValue((t,seat),out var native))continue;
            var fact=Facts(native);string at=why+$":seat{seat}";
            if(motion!=null){var m=seat==0?motion.Seat0:motion.Seat1;
                Eq(m.State,fact.State,at+" computed state");Eq(m.Type,fact.Type,at+" computed type");Eq(m.Control,fact.Control,at+" computed control");Eq(m.Time,N(native,"time"),at+" computed time");
                Eq(BitConverter.SingleToUInt32Bits(m.X),native.GetProperty("x").GetUInt32(),at+" computed X");Eq(BitConverter.SingleToUInt32Bits(m.Y),native.GetProperty("y").GetUInt32(),at+" computed Y");
                fact=fact with{State=m.State,Type=m.Type,Control=m.Control};
            }
            Eq(L(_host.Active(a,seat).Order(StringComparer.Ordinal)),L(native.GetProperty("names").EnumerateArray().Select(v=>v.GetString()!)),at+" native root named truth");
            var derived=_bank.Observe(route,t,seat,_host.Active(a,seat),motion)??throw new Exception(at+" missing root bank oracle");
            fact=fact with{Bank=derived.Receipt.Vars.Select(v=>v??0).ToArray(),Known=derived.Receipt.Vars.Select(v=>v.HasValue).ToArray(),Power=derived.Receipt.Power??fact.Power,Life=derived.Receipt.Life??fact.Life};
            var got=_host.Evaluate(a,seat,fact);var again=_host.Evaluate(b,seat,fact);
            Eq(JsonSerializer.Serialize(got),JsonSerializer.Serialize(again),at+" restored prefix result");
            Eq(L(got.HelperLow),L(I(native.GetProperty("helperLow"))),at+" direct low helper bank oracle");
            var early=I(native.GetProperty("early"));Eq(got.Site,early.Length==0?-1:early[0],at+" exact original precedence");Eq(got.Destination,N(native,"postState")==11?0:N(native,"postState"),at+" exact native destination");
            Eq(got.Visited,early.Length==0?78:early[0]+1,at+" ordered guards visited");
            if(early.Length==0)_none++;else _selected++;
            _visits+=got.Visited;
        }
        return a;
    }
    public SourceCrouchPrefixRootFacts SelectedFacts(string route,int seat)
    {
        var native=_prefix[Key(route)][(366,seat)];var fact=Facts(native);var r=_bank.Selected(route,seat).Receipt;return fact with{Bank=r.Vars.Select(v=>v??0).ToArray(),Known=r.Vars.Select(v=>v.HasValue).ToArray(),Power=r.Power??fact.Power,Life=r.Life??fact.Life};
    }
    public void Complete(string route,SourceCrouchPrefixCursor c)
    {
        Eq(c.Commands.Tick,367,route+" handoff tick");int seat=route[0]-'0';
        var result=_host.Evaluate(c,seat,SelectedFacts(route,seat));
        Eq(result.Site is >=74 and <=77,true,route+" original crouch selection");_handoffs++;
    }
    public void Finish()
    {
        Eq(_selected,32,"actual selected");Eq(_none,608,"actual no selection");Eq(_samples,11744,"paired samples");Eq(_restores,_samples,"restores");Eq(_handoffs,32,"handoffs");Eq(_visits,49872,"authored prefix controller visits");
        Console.WriteLine($"Q226 PREFIX PASS: {_samples} samples/{_restores} restores, {_selected} selected/{_none} no-selection, {_visits} ordered controllers, {_checks} comparisons.");
    }
}
