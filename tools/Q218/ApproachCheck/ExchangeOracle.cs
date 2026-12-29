using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

/// <summary>Private authentic projection comparisons. Only boundary facts
/// (command/negative scheduler seed, etc.) are admitted to the chain model.</summary>
public sealed class ExchangeOracle
{
    private readonly Dictionary<string,JsonElement>[] _cases;
    private int _checks,_episodes,_ticks,_shake,_ground,_guard,_flight,_bounce,_down,_release,_zero,_walk,_crouch;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    private static float F(JsonElement e,string k)=>e.GetProperty(k).GetSingle();
    private static uint[] U(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetUInt32()).ToArray();
    private static string Sites(int[] s)=>string.Join(',',s);
    private static string Sites(JsonElement e)=>string.Join(',',e.EnumerateArray().Select(v=>v.GetInt32()));
    private void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");_checks++;}
    public ExchangeOracle(string[] paths)
    {
        string[] pins=["568feeda829b1705e2eca96c78115c82b268c4d44747dd86d474547c4b4285de","d137b0afe4dfc93869d93fb94a492edd836f86efdd2e4a83a7d37d2e68dd2a27","20ca847638b40a7043390e97a6c1c21ae7f6c3d878e41b349f03cd7c10b83f17","7ddbf4a309dd0154f13fa6749fa64da4c099917a3b0053c5e0d1f0df99dcd2a4","e421e1567868fa8c649ec5593bb2fa94596a0c7e3ed6d585d4768b86e24aed4d","864e66d7377fd546a14dbd90495bbfe601cb64ec4e01c2ddcce02ee95aae00e2","e664968c68a841032c6c081665ecc1238fd2c4319eb5449844ee0c1a736512e5"];
        Eq(paths.Length,pins.Length,"private projection count");_cases=paths.Select((p,i)=>{byte[] b=File.ReadAllBytes(p);Eq(Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant(),pins[i],"exact projection");using var d=JsonDocument.Parse(b);return d.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(v=>S(v,"route"),v=>v.Clone());}).ToArray();
    }
    private JsonElement? Frame(int i,string route,int tick)
    {
        if(!_cases[i].TryGetValue(route,out var ep))return null;foreach(var v in ep.GetProperty("frames").EnumerateArray())if(N(v,"tick")==tick)return v;return null;
    }
    private void Motion(float x,float y,float vx,float vy,JsonElement expected,string label)
    {var u=U(expected,"xyvvBits");Eq(BitConverter.SingleToUInt32Bits(x),u[0],label+" x");Eq(BitConverter.SingleToUInt32Bits(y),u[1],label+" y");Eq(BitConverter.SingleToUInt32Bits(vx),u[2],label+" vx");Eq(BitConverter.SingleToUInt32Bits(vy),u[3],label+" vy");}
    private readonly Dictionary<string,Dictionary<int,JsonElement>> _shakes=new();
    public void Register(JsonElement epoch)
    {
        var fr=epoch.GetProperty("frames").EnumerateArray().FirstOrDefault(f=>f.TryGetProperty("receiver",out _));
        if(fr.ValueKind!=JsonValueKind.Undefined)_shakes.Add(S(fr.GetProperty("native"),"route"),fr.GetProperty("receiver").GetProperty("timeline").EnumerateArray().ToDictionary(v=>N(v,"tick")));
    }
    public bool HasReceiver(string route,int tick)=>_shakes.TryGetValue(route,out var sh)&&(
        sh.ContainsKey(tick)||Enumerable.Range(0,6).Any(i=>Frame(i,route,tick).HasValue));
    public SourceCrouchChainFacts? Facts(string route,int tick,int attackerFacing)
    {
        if(!HasReceiver(route,tick))return null;
        var sh=_shakes[route];
            string id=$"{route}:{tick}";sh.TryGetValue(tick,out var shake);bool hasShake=shake.ValueKind!=JsonValueKind.Undefined;
            var g=Frame(0,route,tick);var guard=Frame(1,route,tick);var trip=Frame(2,route,tick);var bounce=Frame(3,route,tick);var down=Frame(4,route,tick);var release=Frame(5,route,tick);
            int seed=g.HasValue?N(g.Value.GetProperty("body"),"rng"):guard.HasValue?N(guard.Value.GetProperty("body"),"rng"):1;
            bool heldDown=hasShake?B(shake,"heldDown"):guard.HasValue?B(guard.Value,"heldDown"):false;
            int peer=hasShake?N(shake,"peerFacing"):attackerFacing;int var1=hasShake?N(shake,"var1"):0;int v59=guard.HasValue?N(guard.Value,"var59"):-1,v55=guard.HasValue?N(guard.Value,"var55"):0;int v4=bounce.HasValue?N(bounce.Value.GetProperty("bodies")[0],"var4"):0;
            SourceCrouchReleaseFacts? rf=null;if(release.HasValue){var a=release.Value;var cmd=a.GetProperty("command");var facts=cmd.GetProperty("q212GuardFacts");var raw=a.GetProperty("raw");var bs=a.GetProperty("bodies");rf=new(raw[0].GetInt32(),raw[1].GetInt32(),raw[2].GetInt32(),facts[8].GetInt32(),B(a,"holdDown"),B(a,"holdBack"),facts[0].GetBoolean(),facts[1].GetBoolean(),facts[2].GetBoolean(),facts[3].GetBoolean(),facts[4].GetBoolean(),facts[5].GetBoolean(),facts[6].GetBoolean(),facts[7].GetBoolean(),bs.GetArrayLength()>0?N(bs[0],"var59"):-1,bs.GetArrayLength()>0?N(bs[0],"var55"):0);}
            return new SourceCrouchChainFacts(heldDown,peer,var1,seed,v59,v55,v4,rf);
    }
    public void Observe(string route,int tick,SourceCrouchChainCursor cur,SourceCrouchChainStep step)
    {
        var sh=_shakes[route];var link=_cases[6][route];string id=$"{route}:{tick}";
        Eq(cur.Tick,tick,id+" continuous clock");sh.TryGetValue(tick,out var shake);bool hasShake=shake.ValueKind!=JsonValueKind.Undefined;
        var g=Frame(0,route,tick);var guard=Frame(1,route,tick);var trip=Frame(2,route,tick);var bounce=Frame(3,route,tick);var down=Frame(4,route,tick);var release=Frame(5,route,tick);
            Eq(step.Shake!=null,hasShake,id+" shake phase");Eq(step.Ground!=null,g.HasValue,id+" grounded phase");Eq(step.Guard!=null,guard.HasValue,id+" guard phase");Eq(step.Flight!=null,trip.HasValue,id+" trip phase");Eq(step.Bounce!=null,bounce.HasValue,id+" bounce phase");Eq(step.Down!=null,down.HasValue,id+" down phase");Eq(step.Release!=null,release.HasValue,id+" release phase");
            int Target(JsonElement e,string key)=>e.GetProperty(key).ValueKind==JsonValueKind.Null?-1:e.GetProperty(key).ValueKind==JsonValueKind.Number?e.GetProperty(key).GetInt32():N(e.GetProperty(key),"state");
            if(hasShake){Motion(cur.X,cur.Y,0,0,link,id+" native stationary hitshake motion");Eq(link.GetProperty("shakeTicks").EnumerateArray().Any(v=>v.GetInt32()==tick),true,id+" actual native shake tick");var a=step.Shake!;var b=shake.GetProperty("before");Eq(a.BeforeBody.State,N(b,"state"),id+" shake state");Eq(a.BeforeBody.Time,N(b,"time"),id+" shake time");Eq(Sites(a.Sites),Sites(shake.GetProperty("sites")),id+" shake sites");Eq(a.TargetState??-1,Target(shake,"target"),id+" shake target");_shake++;}
            if(g.HasValue){var e=g.Value;var c0=step.GroundBefore!;var a=step.Ground!;var b=e.GetProperty("body");Eq(c0.Time,N(b,"time"),id+" ground time");Eq(c0.Anim,N(b,"anim"),id+" ground anim");Eq(c0.Air,N(b,"air"),id+" ground air");Eq(c0.HitTime,N(e,"priorHit"),id+" ground hit time");Eq(c0.HitX,F(e,"hitX"),id+" source ground velocity");Motion(c0.X,0,c0.Vx,0,b,id+" ground entry");Motion(a.X,0,a.Vx,0,e.GetProperty("pre"),id+" ground end");Eq(Sites(a.Sites),Sites(e.GetProperty("sites")),id+" ground sites");Eq(a.TargetState??-1,Target(e,"target"),id+" ground target");_ground++;}
            if(guard.HasValue){var e=guard.Value;var c0=step.GuardBefore!;var a=step.Guard!;var b=e.GetProperty("body");Eq(c0.State,N(b,"state"),id+" guard state");Eq(c0.Time,N(b,"time"),id+" guard time");Eq(c0.HitTime,N(e,"priorHit"),id+" guard hit time");Eq(c0.HitX,F(e,"hitX"),id+" guard source velocity");Motion(c0.X,0,c0.Vx,0,b,id+" guard entry");Motion(a.X,0,a.Vx,0,e.GetProperty("pre"),id+" guard end");Eq(Sites(a.Sites),Sites(e.GetProperty("sites")),id+" guard sites");Eq(a.TargetState??-1,Target(e,"target"),id+" guard target");_guard++;}
            if(trip.HasValue){var e=trip.Value;var c0=step.FlightBefore!;var a=step.Flight!;var b=e.GetProperty("body");Eq(c0.Time,N(b,"time"),id+" flight time");Eq(c0.HitTime,N(e,"priorHit"),id+" flight hit clock");Eq(c0.HitX,F(e,"hitX"),id+" flight source X");Eq(c0.HitY,F(e,"hitY"),id+" flight source Y");Motion(c0.X,c0.Y,c0.Vx,c0.Vy,b,id+" flight entry");Motion(a.X,a.Y,a.Vx,a.Vy,Target(e,"target")<0?e.GetProperty("pre"):e.GetProperty("target"),id+" flight output");Eq(Sites(a.Sites),Sites(e.GetProperty("sites")),id+" flight sites");Eq(a.TargetState??-1,Target(e,"target"),id+" flight target");_flight++;}
            if(bounce.HasValue){var e=bounce.Value;var a=step.Bounce!;var bs=e.GetProperty("bodies");Eq(a.Bodies.Length,bs.GetArrayLength(),id+" nested bounce count");for(int j=0;j<a.Bodies.Length;j++){var c0=a.Bodies[j].Before;var b=bs[j].GetProperty("body");Eq(c0.State,N(b,"state"),id+" bounce state");Eq(c0.Time,N(b,"time"),id+" bounce time");Eq(c0.Anim,N(b,"anim"),id+" bounce anim");Eq(c0.Air,N(b,"air"),id+" bounce air");Eq(c0.Life,N(b,"life"),id+" paid bounce life");Motion(c0.X,c0.Y,c0.Vx,c0.Vy,b,id+" bounce body");Eq(Sites(a.Bodies[j].Sites),Sites(bs[j].GetProperty("sites")),id+" bounce controllers");}var tr=bs[bs.GetArrayLength()-1];Eq(a.TargetState??-1,Target(tr,"target")==5110?5110:-1,id+" bounce target");_bounce++;}
            if(down.HasValue){var e=down.Value;var a=step.Down!;var bs=e.GetProperty("bodies");Eq(a.Bodies.Length,bs.GetArrayLength(),id+" nested down count");for(int j=0;j<a.Bodies.Length;j++){var c0=a.Bodies[j].Before;var b=bs[j].GetProperty("body");Eq(c0.State,N(b,"state"),id+" down state");Eq(c0.Time,N(b,"time"),id+" down time");Eq(c0.Anim,N(b,"anim"),id+" down anim");Eq(c0.Air,N(b,"air"),id+" down air");Eq(c0.Life,N(b,"life"),id+" down paid life");Eq(string.Join(',',new[]{c0.Sys0,c0.Sys1,c0.Sys2}),Sites(b.GetProperty("q210SysVars")),id+" actual down sysvars");Motion(c0.X,c0.Y,c0.Vx,c0.Vy,b,id+" down body");Eq(Sites(a.Bodies[j].Sites),Sites(bs[j].GetProperty("sites")),id+" down controllers");}Eq(a.TargetState??-1,Target(bs[bs.GetArrayLength()-1],"target")==0?0:-1,id+" down target");_down++;}
            if(release.HasValue){var e=release.Value;var a=step.Release!;var bs=e.GetProperty("bodies");Eq(a.Bodies.Length,bs.GetArrayLength(),id+" release body count");for(int j=0;j<a.Bodies.Length;j++){var c0=a.Bodies[j].Before;var b=bs[j].GetProperty("body");Eq(c0.State,N(b,"state"),id+" release state");Eq(c0.Time,N(b,"time"),id+" release time");Eq(c0.Anim,N(b,"anim"),id+" release anim");Eq(c0.Air,N(b,"air"),id+" release air");Eq(c0.Life,N(b,"life"),id+" release paid life");Motion(c0.X,c0.Y,c0.Vx,c0.Vy,b,id+" release body");Eq(Sites(a.Bodies[j].Sites),Sites(bs[j].GetProperty("sites")),id+" release controllers");}Eq(a.Handoff?.State??-1,Target(e,"target"),id+" release target");if(a.Handoff!=null){Eq(a.Phase,S(e,"phase"),id+" release phase");Motion(a.Handoff.X,a.Handoff.Y,a.Handoff.Vx,a.Handoff.Vy,e.GetProperty("target"),id+" release handoff motion");}_release++;}
            _ticks++;if(step.FinalState.HasValue){Eq(step.Next,null,id+" final chain handoff");int expected=g.HasValue?Target(g.Value,"target"):down.HasValue?Target(down.Value.GetProperty("bodies")[down.Value.GetProperty("bodies").GetArrayLength()-1],"target"):release.HasValue?Target(release.Value,"target"):-1;Eq(step.FinalState.Value,expected,id+" genuine return");if(expected==0)_zero++;else if(expected==20)_walk++;else if(expected==11)_crouch++;else throw new Exception("Foreign final state");_episodes++;}
    }
    public void Finish(){Eq(_episodes,24,"all actual receiver chains");Eq(_shake,312,"shake bodies");Eq(_ground,104,"ground bodies");Eq(_guard,168,"guard bodies");Eq(_flight,128,"trip flight");Eq(_bounce,60,"bounce host");Eq(_down,156,"down host");Eq(_release,24,"release host");Eq(_zero,12,"standing returns");Eq(_walk,4,"backwalk returns");Eq(_crouch,8,"crouch returns");Eq(_ticks,908,"no missing or duplicate shared transfer ticks");Console.WriteLine($"Q216 RECEIVER PASS: {_episodes} continuous receiver chains, {_ticks} chronological host ticks, {_checks} linked checks; returns {_zero}/{_walk}/{_crouch}");}
}
