using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

public sealed class CommandOracle
{
    private readonly Dictionary<string,JsonElement> _cases;
    private readonly SourceCrouchCommandOpening _host;
    private int _ticks,_restores,_observations,_comparisons,_handoffs;
    public IEnumerable<string> Routes=>_cases.Keys;
    private static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    private static string L<T>(IEnumerable<T> x)=>string.Join(',',x);
    private static int[] Ints(JsonElement x)=>x.EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    private void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");_comparisons++;}
    public CommandOracle(string path,SourceCrouchCommandOpening host)
    {
        _host=host;var bytes=File.ReadAllBytes(path);Eq(Hash(bytes),"ca95b6d51e8ce6ffcd2a4b99ac18c4eced20b5dce3f3a188667b259cc56c8116","authentic two-run projection");
        using var d=JsonDocument.Parse(bytes);Eq(d.RootElement.GetProperty("rounds").GetInt32(),2,"native rounds");
        _cases=d.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>x.GetProperty("route").GetString()!,x=>x.Clone());
    }
    public SourceCrouchCommandCursor Begin(string route)
    {
        var ep=_cases[route.Replace(".log.gz","")];var c=_host.Begin();
        var facing=Ints(ep.GetProperty("initialFacing"));
        for(int t=0;t<308;t++)c=Step(route,c,t,facing[0],facing[1]);
        return c;
    }
    public SourceCrouchCommandCursor Step(string route,SourceCrouchCommandCursor c,int t,int face0,int face1,SourceCrouchOpeningCursor? motion=null)
    {
        var ep=_cases[route.Replace(".log.gz","")];var keys=Ints(ep.GetProperty("levels")[t]);var why=$"{route}:{t}";
        Eq(c.Tick,t,why+" chronological sample");
        var before=JsonSerializer.Serialize(c);var next=motion is null?_host.Sample(c,keys[0],keys[1],face0,face1):_host.SampleOpening(c,keys[0],keys[1],motion);
        var restored=JsonSerializer.Deserialize<SourceCrouchCommandCursor>(before)!;
        Eq(JsonSerializer.Serialize(motion is null?_host.Sample(restored,keys[0],keys[1],face0,face1):_host.SampleOpening(restored,keys[0],keys[1],motion)),JsonSerializer.Serialize(next),why+" paired clock restore");
        Eq(JsonSerializer.Serialize(c),before,why+" no source mutation");_restores++;_ticks++;
        if(t>=308)
        {
            var observed=ep.GetProperty("observations")[t-308];int[] map=[1,2,3,10,11,7,8];
            foreach(int seat in new[]{0,1})
            {
                var e=observed[seat];var s=seat==0?next.Seat0:next.Seat1;var prior=seat==0?c.Seat0:c.Seat1;
                Eq(seat==0?face0:face1,e.GetProperty("face").GetInt32(),why+" facing");
                Eq(L(map.Select(i=>s.Ages[i])),L(Ints(e.GetProperty("current"))),why+$" seat{seat} current");
                Eq(L(map.Select(i=>prior.Ages[i])),L(Ints(e.GetProperty("previous"))),why+$" seat{seat} previous");
                Eq(L(_host.Active(next,seat).Order(StringComparer.Ordinal)),L(e.GetProperty("active").EnumerateArray().Select(x=>x.GetString()!)),why+$" seat{seat} active");
                _observations++;
            }
        }
        return next;
    }
    public void Complete(string route,SourceCrouchCommandCursor c)
    {
        Eq(c.Tick,367,route+" physical handoff");int seat=route[0]-'0';var active=_host.Active(c,seat);
        Eq(active.Contains("holddown"),true,route+" authored crouch hold");Eq(active.Contains(route.Split('-')[1]),true,route+" selected physical command");_handoffs++;
    }
    public void Finish()
    {
        Eq(_cases.Count,32,"all routes");Eq(_ticks,11744,"paired physical samples");Eq(_restores,_ticks,"whole pair restores");Eq(_observations,3776,"actual native root command snapshots");Eq(_handoffs,32,"handoffs");
        Console.WriteLine($"Q222 COMMAND PASS: {_ticks} paired samples/{_restores} restores, {_observations} direct root observations, {_handoffs} handoffs, {_comparisons} checks.");
    }
}
