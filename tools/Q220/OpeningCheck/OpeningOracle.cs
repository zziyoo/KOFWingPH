using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

public sealed class OpeningOracle
{
    private readonly Dictionary<string,JsonElement> _cases;
    private int _checks,_ticks,_restores,_bodies,_pushes,_handoffs;
    static int N(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
    static string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
    static bool B(JsonElement x,string k)=>x.GetProperty(k).GetBoolean();
    static uint[] U(JsonElement x,string k)=>x.GetProperty(k).EnumerateArray().Select(y=>y.GetUInt32()).ToArray();
    static float F(uint n)=>BitConverter.UInt32BitsToSingle(n);
    static string L<T>(IEnumerable<T>x)=>string.Join(',',x);
    void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");_checks++;}
    public OpeningOracle(string path)
    {
        var data=File.ReadAllBytes(path);Eq(Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(),"390fef006c6d8bab8884b15d2e465b90ebdf944697920c1cf04f6cb7ad73377e","exact repeated native opening projection");
        using var doc=JsonDocument.Parse(data);Eq(N(doc.RootElement,"rounds"),2,"independent native runs");_cases=doc.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
    }
    static SourceCrouchPeerCursor Initial(JsonElement n)
    {
        var p=U(n,"xyvvBits");return new(N(n,"state"),N(n,"time"),N(n,"anim"),N(n,"air"),N(n,"draw"),N(n,"face"),S(n,"typeText"),S(n,"physicsText"),B(n,"ctrl"),B(n,"guard"),false,F(p[0]),F(p[1]),F(p[2]),F(p[3]));
    }
    SourceCrouchOpeningInput Facts(JsonElement f,int facing)
    {
        var raw=f.GetProperty("raw").EnumerateArray().Select(x=>x.GetInt32()).ToArray();var b=f.GetProperty("bodies")[0];int bit=N(f,"physical");
        Eq((bit&2)!=0,raw[0]>0,"physical down vs native buffer");Eq((bit&(facing==1?4:8))!=0,raw[1]>0,"physical back vs native buffer");Eq((bit&(facing==1?8:4))!=0,raw[2]>0,"physical forward vs native buffer");
        return new(bit,N(b,"var59"),N(b,"var55"),N(b,"var10"),N(b,"var57"),N(b,"roundState"));
    }
    void Snap(SourceCrouchPeerCursor c,JsonElement e,string why)
    {
        Eq(S(e,"moveText"),"I",why+" native idle move");Eq(c.State,N(e,"state"),why+" state");Eq(c.Time,N(e,"time"),why+" time");Eq(c.Anim,N(e,"anim"),why+" anim");Eq(c.Air,N(e,"air"),why+" air");Eq(c.Draw,N(e,"draw"),why+" draw");Eq(c.Facing,N(e,"face"),why+" face");Eq(c.Type,S(e,"typeText"),why+" type");Eq(c.Physics,S(e,"physicsText"),why+" physics");Eq(c.Control,B(e,"ctrl"),why+" ctrl");Eq(c.Guard,B(e,"guard"),why+" guard");Eq(L(new[]{c.X,c.Y,c.Vx,c.Vy}.Select(BitConverter.SingleToUInt32Bits)),L(U(e,"xyvvBits")),why+" exact motion");
    }
    static string Rects(SourceCrouchGeometryRect[]v)=>string.Join(';',v.Select(x=>L(new[]{x.Left,x.Top,x.Right,x.Bottom})));
    static string Rects(JsonElement v)=>string.Join(';',v.EnumerateArray().Select(x=>L(x.EnumerateArray().Select(y=>y.GetSingle()))));
    public SourceCrouchOpeningCursor Run(string route,SourceCrouchOpeningMotionHost host,int seat,Action<SourceCrouchOpeningCursor>? beforeStep=null)
    {
        var ep=_cases[route];Eq(N(ep,"attackerSeat"),seat,route+" actual seat");var initial=ep.GetProperty("initial");
        var c=host.Begin(N(ep,"start"),Initial(initial[0]),Initial(initial[1]));
        foreach(var f in ep.GetProperty("frames").EnumerateArray()){
            int tick=N(f,"tick");string id=$"{route}:{tick}";var a=f.GetProperty("actors");Eq(c.Tick,tick,id+" chronological tick");
            Snap(c.Seat0,a[0].GetProperty("command"),id+" seat0 command");Snap(c.Seat1,a[1].GetProperty("command"),id+" seat1 command");
            var input=new SourceCrouchOpeningFacts(Facts(a[0],c.Seat0.Facing),Facts(a[1],c.Seat1.Facing));
            beforeStep?.Invoke(c);var step=host.Step(c,input);var restored=JsonSerializer.Deserialize<SourceCrouchOpeningCursor>(JsonSerializer.Serialize(c))!;Eq(JsonSerializer.Serialize(host.Step(restored,input)),JsonSerializer.Serialize(step),id+" whole opening restore");_restores++;
            var steps=new[]{step.Seat0,step.Seat1};var end=new[]{step.Next.Seat0,step.Next.Seat1};
            for(int seatIndex=0;seatIndex<2;seatIndex++){
                var z=steps[seatIndex];var b=a[seatIndex].GetProperty("bodies");string why=id+$" seat{seatIndex}";
                Eq(z.Bodies.Length,b.GetArrayLength(),why+" ordered body count");
                for(int i=0;i<z.Bodies.Length;i++){Snap(z.Bodies[i].Before,b[i].GetProperty("before"),why+" source body");Eq(L(z.Bodies[i].Sites),L(b[i].GetProperty("sites").EnumerateArray().Select(y=>y.GetInt32())),why+" source sites");_bodies++;}
                Snap(z.Collision,a[seatIndex].GetProperty("pre"),why+" pre-push");Eq(Rects(host.Hurt(z.Collision)),Rects(a[seatIndex].GetProperty("hurt")),why+" original AIR hurtboxes");
                Snap(end[seatIndex],a[seatIndex].GetProperty("end"),why+" post-push end");
            }
            bool pushed=Enumerable.Range(0,2).Any(i=>U(a[i].GetProperty("pre"),"xyvvBits")[0]!=U(a[i].GetProperty("end"),"xyvvBits")[0]);
            Eq(step.PushOverlap>0,pushed,id+" native size push");if(pushed)_pushes++;
            c=step.Next;_ticks++;
        }
        Eq(c.Tick,N(ep,"stop"),route+" handoff tick");var h=ep.GetProperty("handoff");Snap(c.Seat0,h[0],route+" computed striker/peer seat0 handoff");Snap(c.Seat1,h[1],route+" computed striker/peer seat1 handoff");_handoffs++;
        return c;
    }
    public void Finish()
    {
        Eq(_cases.Count,32,"32 native mirrored openings");Eq(_ticks,1856,"opening ticks");Eq(_restores,_ticks,"full opening restores");Eq(_bodies,3744,"native positive bodies");Eq(_pushes,96,"actual size pushes");Eq(_handoffs,32,"continuous attack handoffs");
        Console.WriteLine($"Q220 OPENING PASS: {_cases.Count} openings, {_ticks} shared ticks/{_restores} restores, {_bodies} bodies, {_pushes} pushes and {_handoffs} handoffs; {_checks} checks.");
    }
}
