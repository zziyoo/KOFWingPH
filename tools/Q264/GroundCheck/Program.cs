using NewKOF.BattleCore.Combat;
using System.Text.Json;
using System.Security.Cryptography;

if(args.Length!=6)throw new ArgumentException("flight, push, opening, idle, posture, native ground projection");
var b=args.Select(File.ReadAllBytes).ToArray();
string Hash(byte[] x)=>Convert.ToHexString(SHA256.HashData(x)).ToLowerInvariant();
string J<T>(T x)=>JsonSerializer.Serialize(x);
T Restore<T>(T x)=>JsonSerializer.Deserialize<T>(J(x))!;
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
float F(uint v)=>BitConverter.UInt32BitsToSingle(v);
uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
int checks=0,refusals=0,ticks=0,restores=0,sites=0,pushes=0,entries=0,walkEntries=0,earlyRelease=0,holdRelease=0,returns=0,loops=0;
void Eq<T>(T a,T b,string tag){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception(tag+": "+a+" != "+b);checks++;}
void Refuse(Action a,string tag){try{a();}catch(ArgumentException){refusals++;return;}throw new Exception(tag+" unexpectedly admitted");}
SourceTerryJumpPose Pose(JsonElement e){var v=e.GetProperty("xyvvBits").EnumerateArray().Select(x=>F(x.GetUInt32())).ToArray();return new(N(e,"state"),N(e,"prev"),N(e,"time"),N(e,"anim"),N(e,"animTime"),N(e,"face"),B(e,"ctrl"),S(e,"typeText"),S(e,"physicsText"),S(e,"moveText"),v[0],v[1],v[2],v[3],N(e,"life"),N(e,"power"));}
void Observe(SourceTerryJumpPose p,JsonElement e,string why){
    Eq(p,Pose(e),why+" pose");Eq(string.Join(',',new[]{Bits(p.X),Bits(p.Y),Bits(p.Vx),Bits(p.Vy)}),string.Join(',',e.GetProperty("xyvvBits").EnumerateArray().Select(x=>x.GetUInt32())),why+" binary32");
    Eq(B(e,"frozen"),false,why+" unfrozen");Eq(N(e,"hitPause"),0,why+" no pause");
}
SourceCrouchOpeningInput Input(JsonElement side,int physical){
    var bank=side.GetProperty("bodies")[0].GetProperty("banks").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
    return new(physical,bank[0],bank[1],bank[2],bank[3],bank[4]);
}
void Actor(SourceTerryGroundPostureActorStep a,JsonElement e,string tag){
    Observe(a.Command,e.GetProperty("command"),tag+" command");
    Observe(a.Prepared,e.GetProperty("prepared"),tag+" prepared");
    Observe(a.Prepared,e.GetProperty("pre-1"),tag+" negative prefix pose");
    var bs=e.GetProperty("bodies").EnumerateArray().ToArray();Eq(a.Bodies.Length,bs.Length,tag+" body count");
    for(int i=0;i<bs.Length;i++)Observe(a.Bodies[i].Before,bs[i].GetProperty("pose"),tag+" body "+i);
    Eq(string.Join(',',a.Bodies.SelectMany(x=>x.Sites.Select(s=>$"{x.Before.State}:{s}"))),string.Join(',',e.GetProperty("sites").EnumerateArray().Select(x=>$"{x[0].GetInt32()}:{x[1].GetInt32()}")),tag+" sites");
    sites+=a.Bodies.Sum(x=>x.Sites.Length);
    Observe(a.Action,e.GetProperty("action"),tag+" action");Observe(a.Action,e.GetProperty("preCollision"),tag+" pre collision");
    Observe(a.PostCollision,e.GetProperty("postCollision"),tag+" post collision");Observe(a.End,e.GetProperty("end"),tag+" end");
    if(a.Hurt!=null)Eq(J(a.Hurt.Select(x=>new[]{x.Left,x.Top,x.Right,x.Bottom}).ToArray()),e.GetProperty("clsn2").GetRawText(),tag+" source Clsn2");
    Eq(e.GetProperty("scale").GetUInt32(),1065353216u,tag+" original unit geometry");
}
Eq(Hash(b[5]),"fca8924cf699560600c419c061f2950df119d6f30d7a3054c1e3fda34680ab22","two native ground posture captures");
using var native=JsonDocument.Parse(b[5]);
Eq(N(native.RootElement,"rounds"),2,"two independent prior runs");
var program=SourceTerryGroundPostureProgram.Parse(b[0],b[1],b[2],b[3],b[4]);
var mut=b[3].ToArray();mut[0]^=1;Refuse(()=>SourceTerryGroundPostureProgram.Parse(b[0],b[1],b[2],mut,b[4]),"unreviewed neutral source");
foreach(var c in native.RootElement.GetProperty("cases").EnumerateArray()){
    string route=S(c,"route");var f=c.GetProperty("frontier");var initialActor=Pose(f.GetProperty("actor"));var initialPeer=Pose(f.GetProperty("peer"));
    var cursor=program.Begin(initialActor,initialPeer);int local=0;bool done=false;
    Refuse(()=>program.Begin(initialActor with{X=initialActor.X+1},initialPeer),"foreign initial frontier");
    Refuse(()=>program.Begin(initialActor,initialPeer with{Facing=initialActor.Facing}),"foreign initial facing");
    foreach(var t in c.GetProperty("ticks").EnumerateArray()){
        int tick=N(t,"tick");string tag=route+":"+tick;var actor=t.GetProperty("actor");var peer=t.GetProperty("peer");var key=t.GetProperty("physical");
        Eq(tick,309+local,tag+" actual tick");
        var input=new SourceTerryGroundPostureInput(Input(actor,key[0].GetInt32()),Input(peer,key[1].GetInt32()));
        var s=program.Step(cursor,input);
        Eq(J(program.Step(Restore(cursor),Restore(input))),J(s),tag+" serialized paired restore");ticks++;restores++;local++;
        Refuse(()=>program.Step(cursor,input with{Peer=input.Peer with{Physical=2}}),tag+" unknown moving peer");
        Refuse(()=>program.Step(cursor,input with{Actor=input.Actor with{Physical=1}}),tag+" unknown up");
        Refuse(()=>program.Step(cursor,input with{Actor=input.Actor with{Var10=2}}),tag+" foreign mode");
        Refuse(()=>program.Step(cursor with{Actor=cursor.Actor with{X=cursor.Actor.X+1}},input),tag+" forged carry");
        Refuse(()=>program.Step(cursor with{Peer=cursor.Peer with{Time=cursor.Peer.Time+1}},input),tag+" forged peer clock");
        Actor(s.Actor,actor,tag+" actor");Actor(s.Peer,peer,tag+" peer");
        if(s.PushOverlap>0){Eq(route.EndsWith("walk")&&tick is >=339 and <=341,true,tag+" actual push");pushes++;}
        if(s.Actor.Command.State!=10&&s.Actor.Prepared.State==10){entries++;if(s.Actor.Command.State==20)walkEntries++;}
        if(s.Actor.Prepared.State==12&&s.Actor.Command.State!=12){if(s.Actor.Command.State==10)earlyRelease++;else if(s.Actor.Command.State==11)holdRelease++;}
        if(s.Peer.Command.AnimTime==0&&s.Peer.End.AnimTime==-47)loops++;
        if(s.Next==null){Eq(s.Actor.End.State,0,tag+" finite neutral");Eq(s.Peer.End.State,0,tag+" both neutral");returns++;done=true;}
        else cursor=s.Next;
    }
    Eq(done,true,route+" finite source closure");
}
Eq(ticks,806,"actual paired ticks");Eq(restores,806,"paired restores");Eq(sites,76,"actual source sites");Eq(pushes,6,"actual approach pushes");Eq(entries,6,"crouch entries");Eq(walkEntries,2,"walk-to-crouch entries");Eq(earlyRelease,2,"short release in state10");Eq(holdRelease,4,"held release");Eq(returns,6,"both neutral");Eq(loops,12,"peer standing AIR cycles");
Console.WriteLine($"Q264 GROUND POSTURE PASS: {ticks} paired ticks/{restores} restores, {pushes} source pushes, {entries} entries/{walkEntries} direct walk-to-crouch, {earlyRelease} early and {holdRelease} held releases, {returns} neutral returns, {loops} standing loops, {sites} ordered sites; {checks} checks, {refusals} refusals. Initial F308 and negative-state banks remain external.");
