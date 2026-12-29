using NewKOF.BattleCore.Combat;
using System.Text.Json;
using System.Security.Cryptography;
var bytes=File.ReadAllBytes(args[0]);var model=SourceCrouchTripFlight.Parse(bytes);
using var doc=JsonDocument.Parse(File.ReadAllBytes(args[1]));var d=doc.RootElement;
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
float F(JsonElement e,string k)=>e.GetProperty(k).GetSingle();
string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
int[] I(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetInt32()).ToArray();
uint[] U(JsonElement e)=>e.GetProperty("xyvvBits").EnumerateArray().Select(v=>v.GetUInt32()).ToArray();
uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
float Fl(uint u)=>BitConverter.UInt32BitsToSingle(u);
int checks=0,episodes=0,ticks=0,replays=0,returns=0;
void Eq<T>(T actual,T expected,string why){if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"{why}: expected {expected}, actual {actual}");checks++;}
void Reject(Action a){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("Accepted unsupported input");}
Eq(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(args[1]))).ToLowerInvariant(),"20ca847638b40a7043390e97a6c1c21ae7f6c3d878e41b349f03cd7c10b83f17","native projection");
Eq(S(d,"parent"),"c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f","Q200 handoff");
var bad=(byte[])bytes.Clone();bad[^2]^=1;Reject(()=>SourceCrouchTripFlight.Parse(bad));
foreach(var c in d.GetProperty("cases").EnumerateArray()){
    var frames=c.GetProperty("frames").EnumerateArray().ToArray();var first=frames[0];var b0=first.GetProperty("body");var pos=U(b0);
    var cursor=model.Begin(N(c,"attack"),N(b0,"prev"),N(c,"attackFacing"),N(b0,"face"),N(c,"var40"),Fl(pos[0]),Fl(pos[1]),Fl(pos[2]),Fl(pos[3]));
    Reject(()=>model.Begin(N(c,"attack"),5000,N(c,"attackFacing"),N(b0,"face"),N(c,"var40"),Fl(pos[0]),Fl(pos[1]),Fl(pos[2]),Fl(pos[3])));
    foreach(var r in frames){var b=r.GetProperty("body");var e=r.GetProperty("end");var p=r.GetProperty("pre");string label=$"{S(c,"route")}:{N(r,"tick")}";
        Eq(N(b,"state"),5071,label+" state");Eq(cursor.Time,N(b,"time"),label+" clock");Eq(N(b,"anim"),5070,label+" anim");Eq(cursor.Air,N(b,"air"),label+" AIR");Eq(model.AnimTime(cursor),N(b,"animTime"),label+" animTime");Eq(S(b,"typeText"),"A",label+" stance");Eq(S(b,"physicsText"),"N",label+" physics");Eq(B(b,"ctrl"),false,label+" control");Eq(cursor.HitTime,N(r,"priorHit"),label+" hit time");Eq(cursor.HitX,F(r,"hitX"),label+" hit x");Eq(cursor.HitY,F(r,"hitY"),label+" hit y");Eq(cursor.Facing,N(b,"face"),label+" facing");Eq(Bits(cursor.X),U(b)[0],label+" X");Eq(Bits(cursor.Y),U(b)[1],label+" Y");Eq(Bits(cursor.Vx),U(b)[2],label+" Vx");Eq(Bits(cursor.Vy),U(b)[3],label+" Vy");
        var step=model.Step(cursor);var restore=JsonSerializer.Deserialize<SourceCrouchTripCursor>(JsonSerializer.Serialize(cursor))!;Eq(JsonSerializer.Serialize(model.Step(restore)),JsonSerializer.Serialize(step),label+" replay");replays++;
        Eq(string.Join(',',step.Sites),string.Join(',',I(r,"sites")),label+" authored sites");Eq(r.GetProperty("draws").GetArrayLength(),0,label+" no source RNG");var target=r.GetProperty("target");bool returned=target.ValueKind!=JsonValueKind.Null;Eq(step.TargetState,returned?(int?)N(target,"state"):null,label+" landing request");var motion=returned?target:p;
        Eq(Bits(step.X),U(motion)[0],label+" motion x");Eq(Bits(step.Y),U(motion)[1],label+" motion y");Eq(Bits(step.Vx),U(motion)[2],label+" velocity x");Eq(Bits(step.Vy),U(motion)[3],label+" velocity y");ticks++;
        if(returned){Eq(step.Next,null,label+" source handoff");Eq(N(e,"state"),5100,label+" native nested landing body, not synthesized");Eq(B(e,"ctrl"),false,label+" native landing control");returns++;break;}
        cursor=step.Next!;Eq(cursor.Time,N(e,"time"),label+" next time");Eq(cursor.Air,N(e,"air"),label+" next AIR");Eq(cursor.HitTime,N(r,"hitTime"),label+" next hit clock");
    }episodes++;
}
Eq(episodes,4,"episodes");Eq(ticks,128,"ticks");Eq(returns,4,"returns");Console.WriteLine($"Q206-T PASS: {episodes} actual trip flight episodes, {ticks} ticks/{replays} restores, {returns} real landing requests, {checks} checks");
