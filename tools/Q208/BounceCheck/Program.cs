using NewKOF.BattleCore.Combat;
using System.Text.Json;
using System.Security.Cryptography;
var bytes=File.ReadAllBytes(args[0]);var model=SourceCrouchTripBounce.Parse(bytes);
using var doc=JsonDocument.Parse(File.ReadAllBytes(args[1]));var d=doc.RootElement;
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();int[] I(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetInt32()).ToArray();
uint[] U(JsonElement e)=>e.GetProperty("xyvvBits").EnumerateArray().Select(v=>v.GetUInt32()).ToArray();uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);float Fl(uint u)=>BitConverter.UInt32BitsToSingle(u);
int checks=0,episodes=0,ticks=0,bodies=0,replays=0,returns=0;
void Eq<T>(T actual,T expected,string why){if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"{why}: expected {expected}, actual {actual}");checks++;}
void Reject(Action a){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("Accepted unsupported input");}
void Motion(SourceCrouchBounceCursor c,JsonElement b,string label){Eq(Bits(c.X),U(b)[0],label+" X");Eq(Bits(c.Y),U(b)[1],label+" Y");Eq(Bits(c.Vx),U(b)[2],label+" Vx");Eq(Bits(c.Vy),U(b)[3],label+" Vy");Eq(c.Life,N(b,"life"),label+" life");}
void Snapshot(SourceCrouchBounceCursor c,JsonElement b,string label){Eq(c.State,N(b,"state"),label+" state");Eq(c.Time,N(b,"time"),label+" time");Eq(c.Anim,N(b,"anim"),label+" anim");Eq(c.Air,N(b,"air"),label+" air");Eq(model.AnimTime(c),N(b,"animTime"),label+" animtime");Eq(c.Facing,N(b,"face"),label+" face");Eq(B(b,"ctrl"),false,label+" ctrl");Motion(c,b,label);}
Eq(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(args[1]))).ToLowerInvariant(),"7ddbf4a309dd0154f13fa6749fa64da4c099917a3b0053c5e0d1f0df99dcd2a4","native projection");
Eq(S(d,"parent"),"20ca847638b40a7043390e97a6c1c21ae7f6c3d878e41b349f03cd7c10b83f17","Q206 exact handoff");
var bad=(byte[])bytes.Clone();bad[^2]^=1;Reject(()=>SourceCrouchTripBounce.Parse(bad));
foreach(var c in d.GetProperty("cases").EnumerateArray()){
    var fs=c.GetProperty("frames").EnumerateArray().ToArray();var first=fs[0].GetProperty("bodies")[0].GetProperty("body");var pos=U(first);
    var cursor=model.Begin(N(first,"prev"),N(first,"anim"),N(first,"air"),N(first,"face"),N(first,"life"),Fl(pos[0]),Fl(pos[1]),Fl(pos[2]),Fl(pos[3]));
    Reject(()=>model.Begin(5000,N(first,"anim"),N(first,"air"),N(first,"face"),N(first,"life"),Fl(pos[0]),Fl(pos[1]),Fl(pos[2]),Fl(pos[3])));
    foreach(var r in fs){var native=r.GetProperty("bodies").EnumerateArray().ToArray();var e=r.GetProperty("end");var p=r.GetProperty("pre");string label=$"{S(c,"route")}:{N(r,"tick")}";
        Snapshot(cursor,native[0].GetProperty("body"),label+" entry");int var4=N(native[0],"var4");foreach(var v in native)Eq(N(v,"var4"),var4,label+" same tick var4");
        var step=model.Step(cursor,var4);var restore=JsonSerializer.Deserialize<SourceCrouchBounceCursor>(JsonSerializer.Serialize(cursor))!;Eq(JsonSerializer.Serialize(model.Step(restore,var4)),JsonSerializer.Serialize(step),label+" replay");replays++;
        Eq(step.Bodies.Length,native.Length,label+" nested count");for(int j=0;j<native.Length;j++){var a=step.Bodies[j];var b=native[j];Snapshot(a.Before,b.GetProperty("body"),label+" nested body");Eq(string.Join(',',a.Sites),string.Join(',',I(b,"sites")),label+" controller order");var target=b.GetProperty("target");if(target.ValueKind==JsonValueKind.Null)Eq(a.Transfer,null,label+" no transfer");else Snapshot(a.Transfer!,target,label+" native request before nested body");bodies++;}
        var last=native[^1].GetProperty("target");bool returned=last.ValueKind!=JsonValueKind.Null&&N(last,"state")==5110;Eq(step.TargetState,returned?(int?)5110:null,label+" second landing");ticks++;
        if(returned){Eq(step.Next,null,label+" source handoff");Eq(N(e,"state"),5110,label+" actual subsequent body");Eq(B(e,"ctrl"),false,label+" native down control");returns++;break;}
        cursor=step.Next!;Snapshot(cursor,e,label+" next");Motion(cursor,p,label+" motion update");
    }episodes++;
}
Eq(episodes,4,"episodes");Eq(ticks,60,"ticks");Eq(bodies,64,"source bodies");Eq(returns,4,"returns");Console.WriteLine($"Q208-T PASS: {episodes} actual landing/bounce episodes, {ticks} ticks/{replays} restores, {bodies} bodies, {returns} real second landing requests, {checks} checks");
