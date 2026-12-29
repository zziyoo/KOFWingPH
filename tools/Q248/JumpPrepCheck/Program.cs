using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using System.Security.Cryptography;
using System.Text.Json;

if(args.Length!=6)throw new ArgumentException("source, paired native, detector, command, body, physical paths required");
var sb=File.ReadAllBytes(args[0]);var nb=File.ReadAllBytes(args[1]);var db=File.ReadAllBytes(args[2]);var cb=File.ReadAllBytes(args[3]);var ob=File.ReadAllBytes(args[4]);var pb=File.ReadAllBytes(args[5]);
int checks=0,rejections=0,restores=0,physicalRestores=0,samples=0,ticks=0,bodies=0,sites=0,normal=0,shorts=0,controls=0;
string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
int N(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
bool B(JsonElement x,string k)=>x.GetProperty(k).GetBoolean();
float Float(uint b)=>BitConverter.UInt32BitsToSingle(b);
uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
uint[] U(JsonElement x,string k)=>x.GetProperty(k).EnumerateArray().Select(y=>y.GetUInt32()).ToArray();
void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
void Refuse(Action r,string why){try{r();}catch(ArgumentException){rejections++;return;}throw new Exception(why+" unexpectedly admitted");}
string J<T>(T x)=>JsonSerializer.Serialize(x);
T Restore<T>(T x)=>JsonSerializer.Deserialize<T>(J(x))!;
Dictionary<string,string> Fields(JsonElement x,string k)=>x.GetProperty(k).EnumerateArray().ToDictionary(y=>y[0].GetString()!,y=>y[1].GetString()!);
bool Assignment(JsonElement e)=>e.ValueKind==JsonValueKind.Object&&(e.TryGetProperty("kind",out var k)&&k.GetString()=="assign"||e.EnumerateObject().Any(p=>Assignment(p.Value)))||e.ValueKind==JsonValueKind.Array&&e.EnumerateArray().Any(Assignment);
string L<T>(IEnumerable<T> list)=>string.Join(',',list);
SourceTerryJumpPose Pose(JsonElement e){var v=U(e,"xyvvBits");return new(N(e,"state"),N(e,"prev"),N(e,"time"),N(e,"anim"),N(e,"animTime"),N(e,"face"),B(e,"ctrl"),S(e,"typeText"),S(e,"physicsText"),S(e,"moveText"),Float(v[0]),Float(v[1]),Float(v[2]),Float(v[3]),N(e,"life"),N(e,"power"));}
void Observe(SourceTerryJumpPose a,JsonElement e,string tag)
{
    var b=Pose(e);Eq((a.State,a.Previous,a.Time,a.Animation,a.AnimTime,a.Facing,a.Control,a.Type,a.Physics,a.Move,a.Life,a.Power),(b.State,b.Previous,b.Time,b.Animation,b.AnimTime,b.Facing,b.Control,b.Type,b.Physics,b.Move,b.Life,b.Power),tag+" source pose");
    Eq(L(new[]{Bits(a.X),Bits(a.Y),Bits(a.Vx),Bits(a.Vy)}),L(U(e,"xyvvBits")),tag+" exact binary32 motion");
    Eq(B(e,"frozen"),false,tag+" no freeze");Eq(N(e,"hitPause"),0,tag+" no hitpause");
}
Eq(Hash(nb),"12e2a5f6833630603947d9e327cd3676c26af0b0cf7a15c6899d0b5815f4e4ed","exact paired native prep");
Eq(Hash(cb),"16bd6ada2851c79eb8434b4196d2926f6e91c604de602cab3f96b567cf8385c5","exact helper CMD product");
var program=SourceTerryForwardJumpPrepProgram.Parse(sb);var mutated=(byte[])sb.Clone();mutated[0]^=1;Refuse(()=>SourceTerryForwardJumpPrepProgram.Parse(mutated),"changed original source identity");
var detector=SourceOrderedDetectorProgram.Parse(db,Hash(db),cb);
var opening=SourceOrderedOpeningBodyProgram.Parse(ob,Hash(ob),detector);
var clock=SourceOpeningPhysicalCommandClock.Parse(pb,Hash(pb),detector,opening);
using var cd=JsonDocument.Parse(cb);
var cmd=cd.RootElement;var jump=cmd.GetProperty("definitions").EnumerateArray().Single(x=>S(x,"name")=="jump");
var jfields=Fields(jump,"entries");Eq(jfields["command"],"D, $U","actual superjump chord");Eq(jfields["time"],"12","actual chord time");
Eq(cmd.GetProperty("remap").EnumerateArray().All(r=>r[0].GetString()==r[1].GetString()),true,"identity button remap");
var hrows=cmd.GetProperty("commandBody").GetProperty("rows").EnumerateArray().ToArray();Eq(hrows.Length,88,"complete helper body");Eq(hrows.Any(Assignment),false,"no hidden trigger assignment");
Eq(hrows.Count(r=>S(r,"kind")=="varset"),41,"complete literal set inventory");Eq(hrows.Count(r=>S(r,"kind")=="varadd"),41,"complete literal add inventory");
Eq(hrows.All(r=>S(r,"kind") is "varset" or "varadd" or "selfstate" or "assertspecial" or "nothitby" or "posset" or "turn" or "ctrlset"),true,"no other helper bank-writing controller");
var writers=hrows.Where(r=>Fields(r,"params").ContainsKey("var(9)")||Fields(r,"params").GetValueOrDefault("v")=="9").ToArray();
Eq(L(writers.Select(r=>N(r,"site"))),"56,57","exact only var9 writes");Eq(S(writers[0],"kind"),"varset","buffer set");Eq(S(writers[1],"kind"),"varadd","buffer decrement");Eq(Fields(writers[0],"params")["var(9)"],"3","buffer set value");Eq(Fields(writers[1],"params")["var(9)"],"-1","buffer decrement value");
Eq(writers[0].GetProperty("groups")[0][0].GetProperty("args")[1].GetProperty("value").GetString(),"jump","exact write command");Eq(S(writers[1].GetProperty("groups")[0][0],"value"),">","decrement positive only");
var creator=cmd.GetProperty("creators").EnumerateArray().Single(r=>Fields(r,"params").GetValueOrDefault("id")=="99999");var cp=Fields(creator,"params");Eq(cp["stateno"],"99999","helper state");Eq(cp["keyctrl"],"1","helper real key control");

foreach(int face in new[]{1,-1}){
    var positive=clock.Empty(face==1?0:1);
    positive=clock.Sample(positive,new(InputBits.Down,face));
    positive=clock.Sample(positive,new(InputBits.Up,face));
    // If the live command needs its buffered second step, exercise exactly its normal time window.
    bool seen=clock.Active(positive).Contains("jump");
    for(int i=0;i<3&&!seen;i++){positive=clock.Sample(positive,new(InputBits.Up,face));seen=clock.Active(positive).Contains("jump");}
    Eq(seen,true,"superjump control recognized with preceding Down");controls++;
}
using var doc=JsonDocument.Parse(nb);Eq(N(doc.RootElement,"rounds"),2,"independent old native captures");
foreach(var c in doc.RootElement.GetProperty("cases").EnumerateArray())
{
    string route=S(c,"route");var seat=N(c,"jumper");Eq(seat,1-(route[0]-'0'),route+" actual peer seat");
    var f=Pose(c.GetProperty("frontier"));var actualFace=f.Facing;Eq(actualFace,seat==0?1:-1,route+" actual unchanged initial facing");
    var p=c.GetProperty("physical").EnumerateArray().Select(v=>(InputBits)v.GetInt32()).ToArray();Eq(p.Length,372,route+" complete physical prefix from tick zero");
    var a=clock.Empty(seat);var b=clock.Empty(seat);var inputs=new Dictionary<int,string[]>();int h9=0,opposite9=0;
    for(int i=0;i<p.Length;i++){
        Eq((p[i]&~(InputBits.Up|InputBits.Left|InputBits.Right))==0,true,route+" actual no preceding Down/buttons");
        var old=a; a=clock.Sample(a,new(p[i],actualFace));b=clock.Sample(b,new(p[i],-actualFace));
        var an=clock.Active(a).ToArray();var bn=clock.Active(b).ToArray();
        bool aj=an.Contains("jump"),bj=bn.Contains("jump");Eq(aj,false,route+" real facing no jump");Eq(bj,false,route+" opposite facing no jump");
        if(aj)h9=3;if(h9>0)h9--;if(bj)opposite9=3;if(opposite9>0)opposite9--;
        Eq((h9,opposite9),(0,0),route+" proven helper9 invariant from zero birth");
        if(i>=366){inputs.Add(i,an);Eq(J(clock.Sample(Restore(old),new(p[i],actualFace))),J(a),route+" restored physical sample");physicalRestores++;}
        samples++;
    }
    SourceTerryJumpPrepCursor? cursor=null;
    foreach(var e in c.GetProperty("ticks").EnumerateArray()){
        var tick=N(e,"tick");var tag=route+":"+tick;var names=inputs[tick];var nativeNames=e.GetProperty("names").EnumerateArray().Select(v=>v.GetString()!).ToArray();
        foreach(string name in new[]{"holdfwd","holdback","holdup","holddown","jump"})Eq(names.Contains(name),nativeNames.Contains(name),tag+" actual source command "+name);
        var peer=Pose(e.GetProperty("peer"));Eq(peer.Move,"I",tag+" external peer idle");Eq(peer.Control,true,tag+" external peer controllable");Eq(peer.State,11,tag+" external peer crouch");
        Eq(peer.Y,0f,tag+" external grounded peer");Eq(peer.Vx,0f,tag+" external stationary peer");
        Eq(N(e,"human"),-1,tag+" external human selector");Eq(N(e,"directionVar"),0,tag+" native direction variable oracle");
        var input=new SourceTerryJumpPrepInput(names.Contains("holdfwd"),names.Contains("holdback"),names.Contains("holdup"),names.Contains("holddown"),names.Contains("jump"),true,N(e,"human"),peer.X,peer.Facing);
        if(cursor==null){
            Eq(tick,366,tag+" actual first prepare");
            cursor=program.Begin(f,input);
            Refuse(()=>program.Begin(f,input with{Up=false}),tag+" no up");
            Refuse(()=>program.Begin(f,input with{Forward=false}),tag+" no forward");
            Refuse(()=>program.Begin(f,input with{Helper9Zero=false}),tag+" no helper proof");
            Refuse(()=>program.Begin(f,input with{Human=1}),tag+" no human");
            Refuse(()=>program.Begin(f,input with{PeerX=f.X-f.Facing}),tag+" crossed peer");
            Refuse(()=>program.Begin(f with{Control=false},input),tag+" no controllable frontier");
            Refuse(()=>program.Begin(f with{Y=-1},input),tag+" no grounded frontier");
        }
        var cur=cursor!;Observe(cur.Pose,e.GetProperty("pre"),tag+" prepared");
        if(cur.DirectionVar.HasValue)Eq(cur.DirectionVar,N(e,"directionVar"),tag+" carried actual var16");
        var s=program.Step(cur,input);
        Refuse(()=>program.Step(cur,input with{Helper9Zero=false}),tag+" unproved helper9");
        Refuse(()=>program.Step(cur,input with{JumpCommand=true}),tag+" other jump chord");
        Refuse(()=>program.Step(cur,input with{Down=true}),tag+" unknown Down");
        Refuse(()=>program.Step(cur,input with{Back=true}),tag+" unknown back");
        Refuse(()=>program.Step(cur,input with{Human=1}),tag+" AI");
        Refuse(()=>program.Step(cur,input with{PeerX=peer.X+1}),tag+" peer moved");
        Refuse(()=>program.Step(cur with{Pose=cur.Pose with{Time=cur.Pose.Time+1}},input),tag+" corrupt prep clock");
        if(tick>367)Refuse(()=>program.Step(cur,input with{Forward=!input.Forward,Up=!input.Up}),tag+" unobserved hold profile change");
        var nativeBodies=e.GetProperty("bodies").EnumerateArray().ToArray();Eq(s.Bodies.Length,nativeBodies.Length,tag+" immediate source bodies");
        for(int j=0;j<s.Bodies.Length;j++)Observe(s.Bodies[j].Before,nativeBodies[j],tag+" body "+j);
        Eq(L(s.Bodies.SelectMany(g=>g.Sites.Select(v=>$"{g.Before.State}:{v}"))),L(e.GetProperty("positive").EnumerateArray().Select(q=>$"{q[0].GetInt32()}:{q[1].GetInt32()}")),tag+" actual positive sites");
        Observe(s.Action,e.GetProperty("action"),tag+" action");Observe(s.End,e.GetProperty("end"),tag+" end");
        // The other physical seat runs after this one in the mirrored route,
        // so global end RNG may legitimately differ. Only own body/action is owned.
        var positiveSeed=N(e.GetProperty("pre"),"rng");foreach(var body in nativeBodies)Eq(N(body,"rng"),positiveSeed,tag+" no local positive body draw");
        Eq(N(e.GetProperty("action"),"rng"),positiveSeed,tag+" no local action-stage draw");
        Eq(J(program.Step(Restore(cur),input)),J(s),tag+" restored source cursor");restores++;
        ticks++;bodies+=s.Bodies.Length;sites+=s.Bodies.Sum(y=>y.Sites.Length);
        if(tick<371){Eq(s.Next!=null,true,tag+" source prep continues");Eq(s.Next!.SystemDirection,1,tag+" forward direction carried");cursor=s.Next;}
        else{
            Eq(s.Next,null,tag+" stop after actual first flight body");
            if(route.EndsWith("shortjump")){Eq(s.End.State,55,tag+" short route");shorts++;}else{Eq(s.End.State,50,tag+" held route");normal++;}
            Eq(s.SystemDirection,0,tag+" source nested body resets system direction");
            Refuse(()=>program.Step(cur with{Pose=s.End},input),tag+" no unsupported later flight");
        }
    }
}
Eq(samples,1488,"exact actual directional samples");Eq(physicalRestores,24,"restored input ticks");Eq(ticks,24,"actual outer jump body ticks");Eq(bodies,28,"actual positive body entries");Eq(sites,62,"actual source sites");Eq(restores,24,"source prep restores");Eq(normal,2,"both held routes");Eq(shorts,2,"both tap routes");Eq(controls,2,"both superjump positive controls");Eq(rejections,217,"all intended fail-closed checks");
Console.WriteLine($"Q248 JUMP PREP PASS: 4 mirrored actual routes; {samples} physical samples under both facings, {physicalRestores} input restores; {ticks} ticks/{restores} source restores, {bodies} bodies, {sites} source sites, {normal} held and {shorts} tap launches, {checks} checks; {rejections} rejections, {controls} superjump controls. Later flight/turn/landing remain outside scope.");
