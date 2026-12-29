using NewKOF.BattleCore.Combat;
using System.Text.Json;
using System.Security.Cryptography;
var bytes=File.ReadAllBytes(args[0]);var model=SourceCrouchGuardRecovery.Parse(bytes);
using var doc=JsonDocument.Parse(File.ReadAllBytes(args[1]));var d=doc.RootElement;
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
float F(JsonElement e,string k)=>e.GetProperty(k).GetSingle();
string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
int[] I(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetInt32()).ToArray();
uint[] U(JsonElement e)=>e.GetProperty("xyvvBits").EnumerateArray().Select(v=>v.GetUInt32()).ToArray();
uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
float Fl(uint u)=>BitConverter.UInt32BitsToSingle(u);
int checks=0,episodes=0,ticks=0,draws=0,replays=0,returns=0;
void Eq<T>(T actual,T expected,string why){if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"{why}: expected {expected}, actual {actual}");checks++;}
void Reject(Action a){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("Accepted unsupported input");}
Eq(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(args[1]))).ToLowerInvariant(),"d137b0afe4dfc93869d93fb94a492edd836f86efdd2e4a83a7d37d2e68dd2a27","native projection");
Eq(S(d,"parent"),"c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f","Q200 exact handoff proof");
var bad=(byte[])bytes.Clone();bad[^2]^=1;Reject(()=>SourceCrouchGuardRecovery.Parse(bad));
foreach(var c in d.GetProperty("cases").EnumerateArray()){
    var frames=c.GetProperty("frames").EnumerateArray().ToArray();var first=frames[0];var b0=first.GetProperty("body");var pos=U(b0);
    var cursor=model.Begin(N(c,"attack"),N(b0,"state"),N(b0,"prev"),N(b0,"face"),F(first,"hitX"),Fl(pos[0]),Fl(pos[2]));
    Reject(()=>model.Begin(N(c,"attack"),N(b0,"state"),0,N(b0,"face"),F(first,"hitX"),Fl(pos[0]),Fl(pos[2])));
    foreach(var r in frames){var b=r.GetProperty("body");var e=r.GetProperty("end");var p=r.GetProperty("pre");string label=$"{S(c,"route")}:{N(r,"tick")}";
        Eq(cursor.State,N(b,"state"),label+" state");Eq(cursor.Time,N(b,"time"),label+" clock");Eq(cursor.Anim,N(b,"anim"),label+" anim");Eq(cursor.Air,N(b,"air"),label+" AIR");Eq(model.AnimTime(cursor),N(b,"animTime"),label+" animTime");Eq(cursor.Type,S(b,"typeText"),label+" stance");Eq(cursor.Control,B(b,"ctrl"),label+" control");Eq(cursor.HitTime,N(r,"priorHit"),label+" hit time");Eq(cursor.Slide,N(r,"slide"),label+" source slide");Eq(cursor.HitX,F(r,"hitX"),label+" hit x");Eq(cursor.Facing,N(b,"face"),label+" facing");Eq(Bits(cursor.X),U(b)[0],label+" X");Eq(Bits(cursor.Vx),U(b)[2],label+" Vx");
        int seed=N(b,"rng");bool down=B(r,"heldDown");int v59=N(r,"var59"),v55=N(r,"var55");var step=model.Step(cursor,seed,down,v59,v55);var restore=JsonSerializer.Deserialize<SourceCrouchGuardCursor>(JsonSerializer.Serialize(cursor))!;Eq(JsonSerializer.Serialize(model.Step(restore,seed,down,v59,v55)),JsonSerializer.Serialize(step),label+" replay");replays++;
        Eq(string.Join(',',step.Sites),string.Join(',',I(r,"sites")),label+" authored sites");var ds=r.GetProperty("draws").EnumerateArray().ToArray();Eq(step.Draws.Length,ds.Length,label+" draws");for(int j=0;j<ds.Length;j++){Eq(step.Draws[j].Prior,ds[j][0].GetInt32(),label+" rng before");Eq(step.Draws[j].Next,ds[j][1].GetInt32(),label+" rng after");draws++;}
        Eq(step.Seed,N(p,"rng"),label+" final seed");Eq(Bits(step.X),U(p)[0],label+" pos update");Eq(Bits(step.Vx),U(p)[2],label+" friction");Eq(step.HitTime,N(r,"hitTime"),label+" hit clock");var target=r.GetProperty("target");bool returned=target.ValueKind!=JsonValueKind.Null;Eq(step.TargetState,returned?(int?)N(target,"state"):null,label+" return");Eq(step.Invulnerable,returned,label+" persistent return mask");Eq(step.Control,returned?B(target,"ctrl"):B(e,"ctrl"),label+" control output");ticks++;
        if(returned){Eq(step.Next,null,label+" return is handoff");Eq(N(e,"state"),140,label+" actual nested guard end, not simulated");returns++;break;}
        cursor=step.Next!;Eq(cursor.Time,N(e,"time"),label+" advanced time");Eq(cursor.Anim,N(e,"anim"),label+" advanced anim");Eq(cursor.Air,N(e,"air"),label+" advanced AIR");Eq(cursor.Type,S(e,"typeText"),label+" post-stance");
    }episodes++;
}
Eq(episodes,12,"episodes");Eq(ticks,168,"ticks");Eq(returns,12,"returns");Eq(draws,12,"RNG draws");Console.WriteLine($"Q204-T PASS: {episodes} actual guard recovery episodes, {ticks} ticks/{replays} restores, {returns} returns, {draws} draws, {checks} checks");
