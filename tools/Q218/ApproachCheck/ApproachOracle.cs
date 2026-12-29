using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

public sealed class ApproachOracle
{
    private readonly Dictionary<string,JsonElement> _routes;
    private readonly Dictionary<string,Dictionary<int,JsonElement>> _guard;
    private int _checks,_ticks,_bodies,_ends,_nested,_offers,_guardTicks;
    static int N(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
    static string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
    static bool B(JsonElement x,string k)=>x.GetProperty(k).GetBoolean();
    static uint[] U(JsonElement x,string k)=>x.GetProperty(k).EnumerateArray().Select(y=>y.GetUInt32()).ToArray();
    static float F(uint n)=>BitConverter.UInt32BitsToSingle(n);
    static string L<T>(IEnumerable<T> x)=>string.Join(',',x);
    private void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");_checks++;}
    public ApproachOracle(string path,string directGuard)
    {
        byte[] b=File.ReadAllBytes(path);Eq(Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant(),"e99e772acba232d27f5cbe556d79e80ecca49369f317f5d51f584f55dbc73c2f","exact independent native approach projection");
        using var d=JsonDocument.Parse(b);Eq(N(d.RootElement,"rounds"),2,"independent native repetitions");
        _routes=d.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        byte[] gb=File.ReadAllBytes(directGuard);Eq(Convert.ToHexString(SHA256.HashData(gb)).ToLowerInvariant(),"e11af30ae000c3279e5dec449129814763e46e9bc171b4fcdaf76fa92c26b46d","exact independently observed native proximity flags");
        using var gd=JsonDocument.Parse(gb);Eq(N(gd.RootElement,"rounds"),2,"two proximity observer builds");
        _guard=gd.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.GetProperty("frames").EnumerateArray().ToDictionary(y=>N(y,"tick"),y=>y.Clone()));
    }
    public (SourceCrouchPeerCursor Peer,float AttackX,float AttackY) Initial(string route)
    {
        var d=_routes[route];var n=d.GetProperty("initial");var p=U(n,"xyvvBits");var a=U(d,"initialAttack");
        return(new(N(n,"state"),N(n,"time"),N(n,"anim"),N(n,"air"),N(n,"draw"),N(n,"face"),S(n,"typeText"),S(n,"physicsText"),B(n,"ctrl"),B(n,"guard"),false,F(p[0]),F(p[1]),F(p[2]),F(p[3])),F(a[0]),F(a[1]));
    }
    public JsonElement? Frame(string route,int tick){foreach(var f in _routes[route].GetProperty("frames").EnumerateArray())if(N(f,"tick")==tick)return f;return null;}
    public SourceCrouchPeerFacts Facts(JsonElement f)
    {
        var raw=f.GetProperty("raw").EnumerateArray().Select(x=>x.GetInt32()).ToArray();var b=f.GetProperty("bodies")[0];
        return new(raw[0],raw[1],raw[2],raw[3],N(b,"var59"),N(b,"var55"),N(b,"var10"),N(b,"var57"),N(b,"roundState"));
    }
    public SourceCrouchApproachEconomy Economy(JsonElement f)
    {
        var e=f.GetProperty("economy");return new(N(e,"attackerId"),N(e,"receiverId"),N(e,"attackerLife"),N(e,"attackerPower"),N(e,"receiverLife"),N(e,"receiverPower"),N(e,"attackerMax"),N(e,"receiverMax"),F(e.GetProperty("mulBits").GetUInt32()),N(e,"attackBase"),e.GetProperty("defense").GetDouble(),B(e,"kill"),B(e,"guardKill"),B(e,"autoGuard"),B(e,"unguardable"));
    }
    void Snap(SourceCrouchPeerCursor c,JsonElement e,string why)
    {
        Eq(S(e,"moveText"),"I",why+" native quiet move");Eq(c.State,N(e,"state"),why+" state");Eq(c.Time,N(e,"time"),why+" time");Eq(c.Anim,N(e,"anim"),why+" anim");Eq(c.Air,N(e,"air"),why+" air");Eq(c.Draw,N(e,"draw"),why+" draw");Eq(c.Facing,N(e,"face"),why+" face");Eq(c.Type,S(e,"typeText"),why+" type");Eq(c.Physics,S(e,"physicsText"),why+" physics");Eq(c.Control,B(e,"ctrl"),why+" control");Eq(c.Guard,B(e,"guard"),why+" guard");Eq(L(new[]{c.X,c.Y,c.Vx,c.Vy}.Select(BitConverter.SingleToUInt32Bits)),L(U(e,"xyvvBits")),why+" exact pose");
    }
    public void Observe(string route,int tick,JsonElement f,SourceCrouchPeerCursor c,SourceCrouchApproachExchangeStep step)
    {
        string id=$"{route}:{tick}";Snap(c,f.GetProperty("command"),id+" command entry");var a=step.Approach??throw new Exception(id+" missing approach");var b=f.GetProperty("bodies");Eq(a.Bodies.Length,b.GetArrayLength(),id+" body count");
        if(a.Bodies.Length>1)_nested++;
        for(int i=0;i<a.Bodies.Length;i++){var body=a.Bodies[i];Snap(body.Before,b[i].GetProperty("before"),id+" authored body");Eq(L(body.Sites),L(b[i].GetProperty("sites").EnumerateArray().Select(x=>x.GetInt32())),id+" controller order");_bodies++;}
        Snap(a.Collision,f.GetProperty("peer"),id+" post-motion geometry");var end=f.GetProperty("end");if(end.ValueKind!=JsonValueKind.Null){Snap(a.Next,end,id+" AIR advance");_ends++;}
        var offer=step.Offer;
        if(offer!=null){
            _offers++;var ap=U(f.GetProperty("attack"),"xyvvBits");
            Eq(BitConverter.SingleToUInt32Bits(offer.AttackX),ap[0],id+" source anchor x");Eq(BitConverter.SingleToUInt32Bits(offer.AttackY),ap[1],id+" source anchor y");
            Eq(offer.PeerAnim,a.Collision.Anim,id+" derived collision animation");Eq(offer.PeerDraw,a.Collision.Draw,id+" derived collision draw");Eq(offer.Facts.TargetGuard,a.Collision.Guard,id+" derived guard flag");Eq(offer.PeerX,a.Collision.X,id+" derived peer x");Eq(offer.PeerY,a.Collision.Y,id+" derived peer y");
        }
        Eq(step.Exchange.Contact?.Pending!=null,B(f,"contact"),id+" actual contact");
        if(_guard.TryGetValue(route,out var gp)&&gp.TryGetValue(tick,out var g)){
            Eq(c.InGuardDist,B(g,"command"),id+" native command proximity");Eq(a.Collision.InGuardDist,B(g,"preCollision"),id+" native reset before collision");
            var bs=g.GetProperty("bodies");Eq(a.Bodies.Length,bs.GetArrayLength(),id+" proximity bodies");
            for(int i=0;i<a.Bodies.Length;i++)Eq(a.Bodies[i].Before.InGuardDist,bs[i].GetBoolean(),id+" direct body proximity");
            if(step.Next?.Peer!=null)Eq(step.Next.Peer.InGuardDist,B(g,"end"),id+" recomputed native proximity");
            _guardTicks++;
        }
        _ticks++;
    }
    public void Finish(){Eq(_routes.Count,32,"actual mirrored approaches");Eq(_ticks,346,"precontact chronological ticks");Eq(_bodies,354,"source bodies");Eq(_nested,8,"same-tick guard holds");Eq(_ends,322,"non-contact next peer clocks");Eq(_offers,338,"real geometry offers");Eq(_guardTicks,70,"direct guard-distance ticks");Console.WriteLine($"Q218 APPROACH PASS: {_routes.Count} approaches, {_ticks} ticks, {_bodies} bodies, {_nested} nested, {_offers} contact offers, {_guardTicks} directly observed guard-distance ticks; {_checks} checks.");}
}
