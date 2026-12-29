using NewKOF.BattleCore.Combat;
using System.Text.Json;
using System.Security.Cryptography;
var bytes=File.ReadAllBytes(args[0]);var model=SourceCrouchGroundRecovery.Parse(bytes);
using var doc=JsonDocument.Parse(File.ReadAllBytes(args[1]));var d=doc.RootElement;
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
float F(JsonElement e,string k)=>e.GetProperty(k).GetSingle();
int[] I(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetInt32()).ToArray();
uint[] U(JsonElement e)=>e.GetProperty("xyvvBits").EnumerateArray().Select(v=>v.GetUInt32()).ToArray();
uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
float Fl(uint u)=>BitConverter.UInt32BitsToSingle(u);
int checks=0,episodes=0,ticks=0,draws=0,replays=0,returns=0;
void Eq<T>(T actual,T expected,string why){if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"{why}: expected {expected}, actual {actual}");checks++;}
void Reject(Action a){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("Accepted unsupported input");}
Eq(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(args[1]))).ToLowerInvariant(),"568feeda829b1705e2eca96c78115c82b268c4d44747dd86d474547c4b4285de","native projection");
Eq(d.GetProperty("parent").GetString(),"c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f","Q200 proof");
var bad=(byte[])bytes.Clone();bad[^2]^=1;Reject(()=>SourceCrouchGroundRecovery.Parse(bad));
foreach(var c in d.GetProperty("cases").EnumerateArray()){
    var frames=c.GetProperty("frames").EnumerateArray().ToArray();var first=frames[0];var b0=first.GetProperty("body");var pos=U(b0);
    var cursor=model.Begin(N(b0,"anim"),N(b0,"prev"),N(b0,"face"),N(first,"priorHit"),N(first,"slide"),F(first,"hitX"),Fl(pos[0]),Fl(pos[2]));
    Reject(()=>model.Begin(N(b0,"anim"),0,N(b0,"face"),N(first,"priorHit"),N(first,"slide"),F(first,"hitX"),Fl(pos[0]),Fl(pos[2])));
    foreach(var r in frames){var b=r.GetProperty("body");var e=r.GetProperty("end");var p=r.GetProperty("pre");string label=$"{c.GetProperty("route").GetString()}:{N(r,"tick")}";
        Eq(cursor.Time,N(b,"time"),label+" clock");Eq(cursor.Anim,N(b,"anim"),label+" anim");Eq(cursor.Air,N(b,"air"),label+" AIR");Eq(model.AnimTime(cursor.Anim,cursor.Air),N(b,"animTime"),label+" animTime");Eq(cursor.HitTime,N(r,"priorHit"),label+" hit time");Eq(cursor.Slide,N(r,"slide"),label+" slide");Eq(cursor.HitX,F(r,"hitX"),label+" hit x");Eq(cursor.Facing,N(b,"face"),label+" facing");Eq(Bits(cursor.X),U(b)[0],label+" X");Eq(Bits(cursor.Vx),U(b)[2],label+" Vx");
        int seed=N(b,"rng");var step=model.Step(cursor,seed);var restore=JsonSerializer.Deserialize<SourceCrouchRecoveryCursor>(JsonSerializer.Serialize(cursor))!;Eq(JsonSerializer.Serialize(model.Step(restore,seed)),JsonSerializer.Serialize(step),label+" replay");replays++;
        Eq(string.Join(',',step.Sites),string.Join(',',I(r,"sites")),label+" authored sites");var ds=r.GetProperty("draws").EnumerateArray().ToArray();Eq(step.Draws.Length,ds.Length,label+" draws");for(int j=0;j<ds.Length;j++){Eq(step.Draws[j].Prior,ds[j][0].GetInt32(),label+" rng before");Eq(step.Draws[j].Next,ds[j][1].GetInt32(),label+" rng after");draws++;}
        Eq(step.Seed,N(p,"rng"),label+" final seed");Eq(Bits(step.X),U(p)[0],label+" pos update");Eq(Bits(step.Vx),U(p)[2],label+" friction");Eq(step.HitTime,N(r,"hitTime"),label+" hit clock");bool returned=r.GetProperty("target").ValueKind!=JsonValueKind.Null;Eq(step.TargetState,returned?(int?)0:null,label+" return");Eq(step.DefenseReset,returned,label+" defense reset");Eq(step.Invulnerable,returned,label+" return mask");ticks++;
        if(returned){Eq(step.Next,null,label+" return is handoff");Eq(N(e,"state"),0,label+" real state0");returns++;break;}
        cursor=step.Next!;Eq(cursor.Time,N(e,"time"),label+" advanced time");Eq(cursor.Anim,N(e,"anim"),label+" advanced anim");Eq(cursor.Air,N(e,"air"),label+" advanced AIR");
    }episodes++;
}
Eq(episodes,8,"episodes");Eq(ticks,104,"ticks");Eq(returns,8,"returns");Eq(draws,8,"RNG draws");Console.WriteLine($"Q202-T PASS: {episodes} actual recovery episodes, {ticks} ticks/{replays} restores, {returns} returns, {draws} draws, {checks} checks");
