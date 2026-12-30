using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using System.Security.Cryptography;
using System.Text.Json;

internal sealed class Q258CrouchSuite
{
    readonly SourceTerryPairCrouchProgram _program;
    readonly Dictionary<string,JsonElement> _cases,_next;
    int _checks,_refusals,_ticks,_restores,_bridges,_sites,_entries,_nested;
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    static float F(uint b)=>BitConverter.UInt32BitsToSingle(b);
    static uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
    static string J<T>(T t)=>JsonSerializer.Serialize(t);
    static T Restore<T>(T t)=>JsonSerializer.Deserialize<T>(J(t))!;
    static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    void Eq<T>(T got,T want,string tag){if(!EqualityComparer<T>.Default.Equals(got,want))throw new Exception(tag+": "+got+" != "+want);_checks++;}
    void Refuse(Action a,string tag){try{a();}catch(ArgumentException){_refusals++;return;}throw new Exception(tag+" unexpectedly admitted");}
    static SourceTerryJumpPose Pose(JsonElement e){var a=e.GetProperty("xyvvBits").EnumerateArray().Select(v=>F(v.GetUInt32())).ToArray();return new(N(e,"state"),N(e,"prev"),N(e,"time"),N(e,"anim"),N(e,"animTime"),N(e,"face"),B(e,"ctrl"),S(e,"typeText"),S(e,"physicsText"),S(e,"moveText"),a[0],a[1],a[2],a[3],N(e,"life"),N(e,"power"));}
    void Observe(SourceTerryJumpPose p,JsonElement e,string tag){
        var n=Pose(e);Eq(p,n,tag+" pose");Eq(string.Join(',',new[]{Bits(p.X),Bits(p.Y),Bits(p.Vx),Bits(p.Vy)}),string.Join(',',new[]{Bits(n.X),Bits(n.Y),Bits(n.Vx),Bits(n.Vy)}),tag+" binary32");
        Eq(B(e,"frozen"),false,tag+" no freeze");Eq(N(e,"hitPause"),0,tag+" no hitpause");
    }
    void Body(SourceTerryJumpPrepBody[] bodies,JsonElement e,string tag){
        var actual=e.GetProperty("bodies").EnumerateArray().ToArray();Eq(bodies.Length,actual.Length,tag+" body count");
        for(int i=0;i<bodies.Length;i++)Observe(bodies[i].Before,actual[i],tag+" body "+i);
        var sites=bodies.SelectMany(b=>b.Sites.Select(s=>$"{b.Before.State}:{s}"));
        Eq(string.Join(',',sites),string.Join(',',e.GetProperty("sites").EnumerateArray().Select(x=>$"{x[0].GetInt32()}:{x[1].GetInt32()}")),tag+" ordered reached sites");
        _sites+=bodies.Sum(b=>b.Sites.Length);
    }
    public Q258CrouchSuite(byte[][] b){
        Eq(Hash(b[16]),"8814af2f1c41f30e00358094c380ec90bef9600c3ee56a3ec6264efe6ec12181","native crouch/standing pair projection");
        using var p=JsonDocument.Parse(b[16]);using var f=JsonDocument.Parse(b[15]);
        Eq(N(p.RootElement,"rounds"),2,"two prior independent native runs");
        Eq(S(p.RootElement,"nativeManifest"),S(f.RootElement,"nativeManifest"),"same native preparation manifest");
        _cases=p.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        _next=f.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        Eq(_cases.Count,4,"four mirrored original routes");
        _program=SourceTerryPairCrouchProgram.Parse(b[0],b[1],b[10],b[11],b[13]);
        var wrong=b[11].ToArray();wrong[0]^=1;
        Refuse(()=>SourceTerryPairCrouchProgram.Parse(b[0],b[1],b[10],wrong,b[13]),"unreviewed standing source");
    }
    public (SourceTerryJumpPose Jump,SourceTerryJumpPose Peer) Run(string route,int jumper,InputBits[] physical,(SourceTerryJumpPose Jump,SourceTerryJumpPose Peer)? computed=null){
        var c=_cases[route];Eq(N(c,"subject"),1-jumper,"actual counterpart");
        var frontier=c.GetProperty("frontier");var j=computed?.Jump??Pose(frontier.GetProperty("jump"));var p=computed?.Peer??Pose(frontier.GetProperty("peer"));
        var cursor=_program.Begin(j,p);
        Refuse(()=>_program.Begin(j with{Time=j.Time+1},p),"unproved quiet first time");
        Refuse(()=>_program.Begin(j,p with{X=p.X+1}),"foreign pair spacing");
        Refuse(()=>_program.Begin(j,p with{Facing=j.Facing}),"foreign facing");
        Refuse(()=>_program.Begin(j,p with{Vx=1}),"foreign motion");
        SourceTerryPairCrouchStep? result=null;int local=0;
        foreach(var t in c.GetProperty("ticks").EnumerateArray()){
            int tick=N(t,"tick");var k=t.GetProperty("physical");var jump=t.GetProperty("jump");var peer=t.GetProperty("peer");
            Eq(tick,342+local,"actual native tick");Eq((int)physical[tick],k[1].GetInt32(),"shared physical history");
            var input=new SourceTerryPairCrouchInput((int)physical[tick],k[0].GetInt32(),-1);
            var s=_program.Step(cursor,input);Eq(J(_program.Step(Restore(cursor),Restore(input))),J(s),"serialized paired restore");
            _ticks++;_restores++;local++;
            Refuse(()=>_program.Step(cursor,input with{PeerPhysical=0}),"unsupported peer release");
            Refuse(()=>_program.Step(cursor,input with{JumperPhysical=1}),"unproved jumper command");
            Refuse(()=>_program.Step(cursor,input with{Human=1}),"unproved AI selector");
            Refuse(()=>_program.Step(cursor with{Tick=cursor.Tick+1},input),"forged elapsed tick");
            Refuse(()=>_program.Step(cursor with{Jump=cursor.Jump with{AnimTime=cursor.Jump.AnimTime+1}},input),"forged standing AIR");
            Refuse(()=>_program.Step(cursor with{Peer=cursor.Peer with{X=cursor.Peer.X-1}},input),"forged peer motion");
            Refuse(()=>_program.Step(cursor with{Peer=cursor.Peer with{Time=cursor.Peer.Time+1}},input),"forged peer clock");
            Observe(s.JumpCommand,jump.GetProperty("command"),"jump command");
            Observe(s.JumpCommand,jump.GetProperty("prepared"),"quiet jumper prepare");
            Observe(s.JumpCommand,jump.GetProperty("pre-1"),"external negative unchanged");
            Body(s.JumpBodies,jump,"jumper source");
            Observe(s.JumpAction,jump.GetProperty("action"),"jumper positive action");
            Observe(s.JumpAction,jump.GetProperty("preCollision"),"jumper pre collision");
            Observe(s.JumpAction,jump.GetProperty("postCollision"),"jumper post collision");
            Observe(s.JumpEnd,jump.GetProperty("end"),"jumper committed end");
            Observe(s.PeerCommand,peer.GetProperty("command"),"peer command");
            Observe(s.PeerPrepared,peer.GetProperty("prepared"),"peer native prepare");
            Observe(s.PeerPrepared,peer.GetProperty("pre-1"),"peer external negative unchanged");
            Body(s.PeerBodies,peer,"peer source");
            Observe(s.PeerAction,peer.GetProperty("action"),"peer action");
            Observe(s.PeerAction,peer.GetProperty("preCollision"),"peer pre collision");
            Observe(s.PeerAction,peer.GetProperty("postCollision"),"peer post collision");
            Observe(s.PeerEnd,peer.GetProperty("end"),"peer committed end");
            Eq(s.PushOverlap,0f,"source no overlap");
            Eq(jump.GetProperty("scale").GetUInt32(),1065353216u,"jumper unit scale");
            Eq(peer.GetProperty("scale").GetUInt32(),1065353216u,"peer unit scale");
            Eq(s.Next==null,tick==365,"finite pair bridge");
            if(tick==342){Eq(s.PeerPrepared.State,10,"crouch entry");_entries++;}
            if(tick==346){Eq(s.PeerBodies.Length,2,"same-tick nested state11");_nested++;}
            result=s;if(s.Next!=null)cursor=s.Next;
        }
        Eq(local,24,"actual bridge ticks");
        var next=_next[route].GetProperty("frontier");
        Observe(result!.JumpEnd,next.GetProperty("jump"),"computed F365 jumper");
        Observe(result.PeerEnd,next.GetProperty("peer"),"computed F365 peer");
        _bridges++;return(result.JumpEnd,result.PeerEnd);
    }
    public void Finish(){
        Eq(_ticks,96,"pair updates");Eq(_restores,96,"pair restores");Eq(_entries,4,"crouch entries");Eq(_nested,4,"same-tick state11 transfers");Eq(_sites,12,"native positive sites");Eq(_bridges,4,"Q256 computed bridges");
        Console.WriteLine($"Q258 PAIR CROUCH PASS: {_ticks} pair ticks/{_restores} restores, {_entries} entries, {_nested} nested transfers, {_sites} ordered sites, {_bridges} F365 bridges; {_checks} checks, {_refusals} refusals. Initial F341 frontiers and negative-state banks remain external.");
    }
}
