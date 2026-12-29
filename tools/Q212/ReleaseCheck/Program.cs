using NewKOF.BattleCore.Combat;
using System.Text.Json;
using System.Security.Cryptography;
var bytes=File.ReadAllBytes(args[0]);var model=SourceCrouchGuardRelease.Parse(bytes);
using var doc=JsonDocument.Parse(File.ReadAllBytes(args[1]));var d=doc.RootElement;
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();int[] I(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetInt32()).ToArray();
uint[] U(JsonElement e)=>e.GetProperty("xyvvBits").EnumerateArray().Select(v=>v.GetUInt32()).ToArray();uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);float Fl(uint u)=>BitConverter.UInt32BitsToSingle(u);
int checks=0,episodes=0,ticks=0,bodies=0,replays=0,prep=0,post=0;
void Eq<T>(T actual,T expected,string why){if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"{why}: expected {expected}, actual {actual}");checks++;}
void Reject(Action a){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("Accepted unsupported input");}
void Snapshot(SourceCrouchReleaseCursor c,JsonElement b,string label){Eq(c.State,N(b,"state"),label+" state");Eq(c.Prev,N(b,"prev"),label+" previous state");Eq(c.Time,N(b,"time"),label+" time");Eq(c.Anim,N(b,"anim"),label+" anim");Eq(c.Air,N(b,"air"),label+" AIR");Eq(model.AnimTime(c),N(b,"animTime"),label+" animtime");Eq(c.Facing,N(b,"face"),label+" facing");Eq(c.Control,B(b,"ctrl"),label+" control");Eq(c.Type,S(b,"typeText"),label+" type");Eq(c.Physics,S(b,"physicsText"),label+" physics");Eq(c.Move,S(b,"moveText"),label+" move");Eq(c.Guard,B(b,"guard"),label+" guard flag");Eq(c.Life,N(b,"life"),label+" life");Eq(Bits(c.X),U(b)[0],label+" X");Eq(Bits(c.Y),U(b)[1],label+" Y");Eq(Bits(c.Vx),U(b)[2],label+" Vx");Eq(Bits(c.Vy),U(b)[3],label+" Vy");}
Eq(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(args[1]))).ToLowerInvariant(),"864e66d7377fd546a14dbd90495bbfe601cb64ec4e01c2ddcce02ee95aae00e2","native projection");Eq(S(d,"parent"),"d137b0afe4dfc93869d93fb94a492edd836f86efdd2e4a83a7d37d2e68dd2a27","Q204 exact handoff");
var bad=(byte[])bytes.Clone();bad[^2]^=1;Reject(()=>SourceCrouchGuardRelease.Parse(bad));
foreach(var c in d.GetProperty("cases").EnumerateArray()){
    var e=c.GetProperty("entry");var pos=U(e);var cursor=model.Begin(N(e,"state"),N(e,"prev"),N(e,"anim"),N(e,"air"),N(e,"face"),N(c.GetProperty("frames")[0].GetProperty("bodies")[0].GetProperty("body"),"life"),Fl(pos[0]),Fl(pos[1]),Fl(pos[2]),Fl(pos[3]));
    Reject(()=>model.Begin(N(e,"state"),5000,N(e,"anim"),N(e,"air"),N(e,"face"),1,Fl(pos[0]),Fl(pos[1]),Fl(pos[2]),Fl(pos[3])));
    foreach(var r in c.GetProperty("frames").EnumerateArray()){
        var native=r.GetProperty("bodies").EnumerateArray().ToArray();var cmd=r.GetProperty("command");var fact=cmd.GetProperty("q212GuardFacts");var raw=I(r,"raw");string label=$"{S(c,"route")}:{N(r,"tick")}";
        int v59=native.Length>0?N(native[0],"var59"):-1,v55=native.Length>0?N(native[0],"var55"):0;
        foreach(var body in native){Eq(N(body,"var59"),v59,label+" external var59 unchanged");Eq(N(body,"var55"),v55,label+" external var55 unchanged");Eq(body.GetProperty("body").GetProperty("q212GuardFacts").GetRawText(),fact.GetRawText(),label+" same-tick native guard facts");}
        var f=new SourceCrouchReleaseFacts(raw[0],raw[1],raw[2],fact[8].GetInt32(),B(r,"holdDown"),B(r,"holdBack"),fact[0].GetBoolean(),fact[1].GetBoolean(),fact[2].GetBoolean(),fact[3].GetBoolean(),fact[4].GetBoolean(),fact[5].GetBoolean(),fact[6].GetBoolean(),fact[7].GetBoolean(),v59,v55);
        var step=model.Step(cursor,f);var restore=JsonSerializer.Deserialize<SourceCrouchReleaseCursor>(JsonSerializer.Serialize(cursor))!;Eq(JsonSerializer.Serialize(model.Step(restore,f)),JsonSerializer.Serialize(step),label+" replay");replays++;
        Eq(step.Bodies.Length,native.Length,label+" native body count");for(int j=0;j<native.Length;j++){var a=step.Bodies[j];var b=native[j];Snapshot(a.Before,b.GetProperty("body"),label+" nested body");Eq(string.Join(',',a.Sites),string.Join(',',I(b,"sites")),label+" source sites");var tr=b.GetProperty("transfer");if(tr.ValueKind==JsonValueKind.Null)Eq(a.Transfer,null,label+" no authored transfer");else Snapshot(a.Transfer!,tr,label+" source transfer");bodies++;}
        var target=r.GetProperty("target");if(target.ValueKind==JsonValueKind.Null){Eq(step.Handoff,null,label+" no engine transfer");Eq(step.Phase,null,label+" no phase");cursor=step.Next!;Snapshot(cursor,r.GetProperty("end"),label+" next release");}
        else {Eq(step.Next,null,label+" stop at native handoff");Snapshot(step.Handoff!,target,label+" real native handoff");Eq(step.Phase,S(r,"phase"),label+" engine phase");if(step.Phase=="prepare")prep++;else post++;}
        ticks++;
    }episodes++;
}
Eq(episodes,12,"episodes");Eq(ticks,24,"ticks");Eq(bodies,32,"source bodies");Eq(prep,4,"prepare handoffs");Eq(post,8,"postbody handoffs");Console.WriteLine($"Q212-T PASS: {episodes} actual guard release episodes, {ticks} host ticks/{replays} restores, {bodies} source bodies, {prep} backwalk and {post} crouch returns, {checks} checks");
