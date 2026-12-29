using NewKOF.BattleCore.Combat;
using System.Text.Json;
using System.Security.Cryptography;
var bytes=File.ReadAllBytes(args[0]);var model=SourceCrouchTripDown.Parse(bytes);
using var doc=JsonDocument.Parse(File.ReadAllBytes(args[1]));var d=doc.RootElement;
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();int[] I(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetInt32()).ToArray();
uint[] U(JsonElement e)=>e.GetProperty("xyvvBits").EnumerateArray().Select(v=>v.GetUInt32()).ToArray();uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);float Fl(uint u)=>BitConverter.UInt32BitsToSingle(u);
int checks=0,episodes=0,ticks=0,bodies=0,replays=0,returns=0,triple=0;
void Eq<T>(T actual,T expected,string why){if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"{why}: expected {expected}, actual {actual}");checks++;}
void Reject(Action a){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("Accepted unsupported input");}
void Snapshot(SourceCrouchDownCursor c,JsonElement b,string label){Eq(c.State,N(b,"state"),label+" state");Eq(c.Prev,N(b,"prev"),label+" previous state");Eq(c.Time,N(b,"time"),label+" time");Eq(c.Anim,N(b,"anim"),label+" anim");Eq(c.Air,N(b,"air"),label+" air");Eq(model.AnimTime(c),N(b,"animTime"),label+" animtime");Eq(c.Facing,N(b,"face"),label+" face");Eq(c.Control,B(b,"ctrl"),label+" ctrl");Eq(c.Move,S(b,"moveText"),label+" move type");Eq(c.Life,N(b,"life"),label+" life");Eq(Bits(c.X),U(b)[0],label+" X");Eq(Bits(c.Y),U(b)[1],label+" Y");Eq(Bits(c.Vx),U(b)[2],label+" Vx");Eq(Bits(c.Vy),U(b)[3],label+" Vy");Eq(string.Join(',',new[]{c.Sys0,c.Sys1,c.Sys2}),string.Join(',',I(b,"q210SysVars")),label+" actual sysvars");}
Eq(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(args[1]))).ToLowerInvariant(),"e421e1567868fa8c649ec5593bb2fa94596a0c7e3ed6d585d4768b86e24aed4d","native projection");Eq(S(d,"parent"),"7ddbf4a309dd0154f13fa6749fa64da4c099917a3b0053c5e0d1f0df99dcd2a4","Q208 exact handoff");
var bad=(byte[])bytes.Clone();bad[^2]^=1;Reject(()=>SourceCrouchTripDown.Parse(bad));
foreach(var c in d.GetProperty("cases").EnumerateArray()){
    var fs=c.GetProperty("frames").EnumerateArray().ToArray();var first=fs[0].GetProperty("bodies")[0].GetProperty("body");var pos=U(first);var sv=I(first,"q210SysVars");
    var cursor=model.Begin(N(first,"prev"),N(first,"anim"),N(first,"air"),N(first,"face"),N(first,"life"),Fl(pos[0]),Fl(pos[1]),Fl(pos[2]),Fl(pos[3]),sv[0],sv[1],sv[2]);
    Reject(()=>model.Begin(5000,N(first,"anim"),N(first,"air"),N(first,"face"),N(first,"life"),Fl(pos[0]),Fl(pos[1]),Fl(pos[2]),Fl(pos[3]),sv[0],sv[1],sv[2]));
    foreach(var r in fs){var native=r.GetProperty("bodies").EnumerateArray().ToArray();var e=r.GetProperty("end");string label=$"{S(c,"route")}:{N(r,"tick")}";
        Snapshot(cursor,native[0].GetProperty("body"),label+" entry");var step=model.Step(cursor);var restore=JsonSerializer.Deserialize<SourceCrouchDownCursor>(JsonSerializer.Serialize(cursor))!;Eq(JsonSerializer.Serialize(model.Step(restore)),JsonSerializer.Serialize(step),label+" replay");replays++;
        Eq(step.Bodies.Length,native.Length,label+" nested count");if(native.Length==3)triple++;for(int j=0;j<native.Length;j++){var a=step.Bodies[j];var b=native[j];Snapshot(a.Before,b.GetProperty("body"),label+" nested body");Eq(string.Join(',',a.Sites),string.Join(',',I(b,"sites")),label+" controller order");var target=b.GetProperty("target");if(target.ValueKind==JsonValueKind.Null)Eq(a.Transfer,null,label+" no transfer");else Snapshot(a.Transfer!,target,label+" authored request");bodies++;}
        var last=native[^1].GetProperty("target");bool returned=last.ValueKind!=JsonValueKind.Null&&N(last,"state")==0;Eq(step.TargetState,returned?(int?)0:null,label+" standing return");ticks++;
        if(returned){Eq(step.Next,null,label+" source handoff");Eq(N(e,"state"),0,label+" actual subsequent body");Eq(B(e,"ctrl"),true,label+" native standing control");returns++;break;}
        cursor=step.Next!;Snapshot(cursor,e,label+" next");
    }episodes++;
}
Eq(episodes,4,"episodes");Eq(ticks,156,"ticks");Eq(bodies,168,"source bodies");Eq(triple,4,"three-body ticks");Eq(returns,4,"returns");Console.WriteLine($"Q210-T PASS: {episodes} actual down/getup episodes, {ticks} ticks/{replays} restores, {bodies} bodies, {triple} triple-body ticks, {returns} real standing returns, {checks} checks");
