using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using System.Security.Cryptography;
using System.Text.Json;

internal sealed class Q256PairPrepSuite
{
    readonly SourceTerryPairPreparationProgram _program;
    readonly Dictionary<string,JsonElement> _cases;
    int _checks,_refusals,_ticks,_restores,_bridges;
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
    public Q256PairPrepSuite(byte[][] b)
    {
        Eq(Hash(b[15]),"df0505df02b33629af3659f43c00a00408b0088c35bbf2f9ef49291e982bdc61","native pair preparation projection");
        using var p=JsonDocument.Parse(b[15]);using var f=JsonDocument.Parse(b[2]);
        Eq(N(p.RootElement,"rounds"),2,"independent two native runs");
        Eq(S(p.RootElement,"nativeManifest"),S(f.RootElement,"nativeManifest"),"same prior capture");
        _cases=p.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        Eq(_cases.Count,4,"four mirrored pair routes");
        _program=SourceTerryPairPreparationProgram.Parse(b[4],b[0],b[1],b[10],b[13]);
    }
    public (SourceTerryJumpPrepStep Launch,SourceTerryJumpPose Peer) Run(string route,int jumper,InputBits[] physical,Dictionary<int,string[]> active,SourceTerryJumpPrepStep oldLaunch,(SourceTerryJumpPose Jump,SourceTerryJumpPose Peer)? computed=null)
    {
        var c=_cases[route];Eq(N(c,"subject"),1-jumper,route+" physical seat");
        var frontier=c.GetProperty("frontier");var initialJump=computed?.Jump??Pose(frontier.GetProperty("jump"));var initialPeer=computed?.Peer??Pose(frontier.GetProperty("peer"));
        var cursor=_program.Begin(initialJump,initialPeer);
        Refuse(()=>_program.Begin(initialJump,initialPeer with{Time=21}),"unproved peer initial clock");
        Refuse(()=>_program.Begin(initialJump,initialPeer with{X=initialPeer.X+1}),"unproved initial gap");
        Refuse(()=>_program.Begin(initialJump,initialPeer with{Facing=initialJump.Facing}),"unproved initial facing");
        Refuse(()=>_program.Begin(initialJump,initialPeer with{Vy=1}),"unproved peer initial motion");
        SourceTerryPairPrepStep? result=null;int local=0;
        foreach(var t in c.GetProperty("ticks").EnumerateArray()){
            int tick=N(t,"tick");var peer=t.GetProperty("peer");var jump=t.GetProperty("jump");var keys=t.GetProperty("physical");var names=active[tick];
            var input=new SourceTerryPairPrepInput((int)physical[tick],keys[0].GetInt32(),names.Contains("holdfwd"),names.Contains("holdback"),names.Contains("holdup"),names.Contains("holddown"),names.Contains("jump"),true,-1);
            Eq(keys[1].GetInt32(),input.JumperPhysical,route+" actual physical jumper");
            Eq(tick,366+local,route+" exact tick");
            var s=_program.Step(cursor,input);Eq(J(_program.Step(Restore(cursor),Restore(input))),J(s),route+" paired serialized restore");
            _ticks++;_restores++;local++;
            Refuse(()=>_program.Step(cursor,input with{PeerPhysical=0}),"unsupported peer release");
            Refuse(()=>_program.Step(cursor,input with{Helper9Zero=false}),"unsupported helper query");
            Refuse(()=>_program.Step(cursor,input with{Human=1}),"unsupported AI");
            Refuse(()=>_program.Step(cursor,input with{JumperPhysical=2}),"unsupported jumper input");
            Refuse(()=>_program.Step(cursor,cursor.Tick==0?input with{Forward=false}:input with{Back=true}),"unsupported command clock");
            Refuse(()=>_program.Step(cursor with{Peer=cursor.Peer with{X=cursor.Peer.X+1}},input),"corrupt peer carry");
            Refuse(()=>_program.Step(cursor with{Peer=cursor.Peer with{Time=cursor.Peer.Time+1}},input),"corrupt peer clock");
            Refuse(()=>_program.Step(cursor with{Tick=cursor.Tick+1},input),"corrupt tick");
            Observe(s.PeerCommand,peer.GetProperty("command"),"peer command");
            Observe(s.PeerCommand,peer.GetProperty("prepared"),"peer preheader");
            Observe(s.PeerCommand,peer.GetProperty("pre-1"),"peer external negative unchanged");
            Observe(s.PeerBody.Before,peer.GetProperty("body"),"peer source body");
            Eq(string.Join(',',s.PeerBody.Sites),string.Join(',',t.GetProperty("peerSites").EnumerateArray().Select(x=>x.GetInt32())),"peer fired sites");
            Observe(s.PeerAction,peer.GetProperty("action"),"peer action");
            Observe(s.PeerAction,peer.GetProperty("preCollision"),"peer collision before");
            Observe(s.PeerAction,peer.GetProperty("postCollision"),"peer collision after");
            Observe(s.PeerEnd,peer.GetProperty("end"),"peer committed end");
            Observe(s.JumpCommand,jump.GetProperty("command"),"jumper command");
            Observe(s.JumpPrepared,jump.GetProperty("prepared"),"jumper prepare");
            Observe(s.JumpPrepared,jump.GetProperty("pre-1"),"jumper negative pose unchanged");
            Observe(s.Jump.Action,jump.GetProperty("action"),"jumper source action");
            Observe(s.Jump.Action,jump.GetProperty("preCollision"),"jumper collision before");
            Observe(s.Jump.Action,jump.GetProperty("postCollision"),"jumper collision after");
            Observe(s.Jump.End,jump.GetProperty("end"),"jumper committed end");
            Eq(s.PushOverlap,0f,"actual no push");
            Eq(peer.GetProperty("scale").GetUInt32(),1065353216u,"peer unit scale");
            Eq(jump.GetProperty("scale").GetUInt32(),1065353216u,"jump unit scale");
            Eq(s.Next==null,tick==371,"only last tick launches");
            result=s;if(s.Next!=null)cursor=s.Next;
        }
        Eq(local,6,"six prepared paired ticks");
        Eq(J(result!.Jump),J(oldLaunch),"same original computed launch as Q248");
        _bridges++;return(result.Jump,result.PeerEnd);
    }
    public void Finish(){
        Eq(_ticks,24,"new paired steps");Eq(_restores,24,"new paired restores");Eq(_bridges,4,"four computed launch bridges");
        Console.WriteLine($"Q256 PAIR PREP PASS: {_ticks} prep pair ticks/{_restores} paired restores, {_bridges} computed launch bridges into Q254; {_checks} checks, {_refusals} refusals. Initial F365 frontiers and negative-state banks remain external.");
    }
}
