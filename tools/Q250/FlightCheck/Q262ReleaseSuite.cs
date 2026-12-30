using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using System.Security.Cryptography;
using System.Text.Json;

internal sealed class Q262ReleaseSuite
{
    readonly SourceTerryPairReleaseProgram _program;
    readonly Dictionary<string,JsonElement> _cases;
    int _checks,_refusals,_ticks,_restores,_loops,_releases,_returns,_sites;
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
    void Bodies(SourceTerryJumpPrepBody[] bodies,JsonElement e,string tag){
        var actual=e.GetProperty("bodies").EnumerateArray().ToArray();Eq(bodies.Length,actual.Length,tag+" actual bodies");
        for(int i=0;i<bodies.Length;i++)Observe(bodies[i].Before,actual[i].GetProperty("pose"),tag+" source body");
        Eq(string.Join(',',bodies.SelectMany(b=>b.Sites.Select(site=>$"{b.Before.State}:{site}"))),string.Join(',',e.GetProperty("sites").EnumerateArray().Select(x=>$"{x[0].GetInt32()}:{x[1].GetInt32()}")),tag+" actual ordered sites");
        _sites+=bodies.Sum(b=>b.Sites.Length);
    }
    public Q262ReleaseSuite(byte[][] b){
        Eq(Hash(b[18]),"f1317193cdfce107309e7f2a71b3fbbf9ba8646a1711cc1cd09d50f899a848ce","paired actual release projection");
        using var p=JsonDocument.Parse(b[18]);using var f=JsonDocument.Parse(b[17]);
        Eq(N(p.RootElement,"rounds"),2,"two prior captures");
        Eq(S(p.RootElement,"nativeManifest"),S(f.RootElement,"nativeManifest"),"original same capture lineage");
        _cases=p.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());Eq(_cases.Count,4,"four mirrored routes");
        _program=SourceTerryPairReleaseProgram.Parse(b[0],b[1],b[10],b[11],b[13]);
        var mut=b[11].ToArray();mut[0]^=1;Refuse(()=>SourceTerryPairReleaseProgram.Parse(b[0],b[1],b[10],mut,b[13]),"unreviewed neutral source");
    }
    public void Run(string route,int jumper,InputBits[] physical,(SourceTerryJumpPose Jump,SourceTerryJumpPose Peer) initial){
        var c=_cases[route];Eq(N(c,"subject"),1-jumper,"actual mirror seat");
        var frontier=c.GetProperty("frontier");var j=initial.Jump;var p=initial.Peer;
        Observe(j,frontier.GetProperty("jump"),"computed landing jumper frontier");
        Observe(p,frontier.GetProperty("peer"),"computed landed peer frontier");
        var cursor=_program.Begin(j,p);
        Eq(cursor.StartTick,N(c,"start"),"actual computed return frame");
        Refuse(()=>_program.Begin(j with{Time=2},p),"unproved jumper entry");
        Refuse(()=>_program.Begin(j,p with{Vx=0}),"unproved peer signed zero");
        Refuse(()=>_program.Begin(j,p with{Facing=j.Facing}),"unproved faced pair");
        var keys=c.GetProperty("physical").EnumerateArray().ToArray();
        Eq(string.Join(',',physical.Select(k=>(int)k)),string.Join(',',keys.Take(physical.Length).Select(k=>k[1].GetInt32())),"shared original physical prefix");
        int local=0;bool ended=false;
        foreach(var t in c.GetProperty("ticks").EnumerateArray()){
            int tick=N(t,"tick");var key=t.GetProperty("physical");var jump=t.GetProperty("jump");var peer=t.GetProperty("peer");
            Eq(tick,N(c,"start")+local+1,"actual paired tick");
            Eq(keys[tick].GetRawText(),key.GetRawText(),"actual retained physical input");
            int humanJ=N(jump.GetProperty("bodies")[0],"human"),humanP=N(peer.GetProperty("bodies")[0],"human");
            var input=new SourceTerryPairReleaseInput(key[1].GetInt32(),key[0].GetInt32(),humanJ,humanP,tick==490?N(peer.GetProperty("bodies")[1],"mode"):null);
            var s=_program.Step(cursor,input);Eq(J(_program.Step(Restore(cursor),Restore(input))),J(s),"paired serialized restore");
            _ticks++;_restores++;local++;
            Refuse(()=>_program.Step(cursor,input with{JumperPhysical=2}),"unsupported jumper button");
            Refuse(()=>_program.Step(cursor,input with{PeerPhysical=tick<486?0:2}),"unproved release timing");
            Refuse(()=>_program.Step(cursor,input with{JumperHuman=1}),"unknown human path");
            Refuse(()=>_program.Step(cursor,input with{PeerIdleMode=tick==490?null:0}),"unproved mode timing");
            Refuse(()=>_program.Step(cursor with{Elapsed=cursor.Elapsed+1},input),"corrupt elapsed tick");
            Refuse(()=>_program.Step(cursor with{Jump=cursor.Jump with{AnimTime=cursor.Jump.AnimTime+1}},input),"corrupt idle AIR");
            Refuse(()=>_program.Step(cursor with{Peer=cursor.Peer with{X=cursor.Peer.X+1}},input),"corrupt prior peer position");
            Refuse(()=>_program.Step(cursor with{Peer=cursor.Peer with{Time=cursor.Peer.Time+1}},input),"corrupt prior peer clock");
            Observe(s.JumpCommand,jump.GetProperty("command"),"jumper command");
            Observe(s.JumpCommand,jump.GetProperty("prepared"),"jumper prepared");
            Observe(s.JumpCommand,jump.GetProperty("pre-1"),"jumper negative unchanged");
            Bodies(s.JumpBodies,jump,"jumper");
            Observe(s.JumpAction,jump.GetProperty("action"),"jumper action");
            Observe(s.JumpAction,jump.GetProperty("preCollision"),"jumper pre collision");
            Observe(s.JumpAction,jump.GetProperty("postCollision"),"jumper post collision");
            Observe(s.JumpEnd,jump.GetProperty("end"),"jumper committed end");
            Observe(s.PeerCommand,peer.GetProperty("command"),"peer command");
            Observe(s.PeerPrepared,peer.GetProperty("prepared"),"peer prepared");
            Observe(s.PeerPrepared,peer.GetProperty("pre-1"),"peer negative unchanged");
            Bodies(s.PeerBodies,peer,"peer");
            Observe(s.PeerAction,peer.GetProperty("action"),"peer action");
            Observe(s.PeerAction,peer.GetProperty("preCollision"),"peer pre collision");
            Observe(s.PeerAction,peer.GetProperty("postCollision"),"peer post collision");
            Observe(s.PeerEnd,peer.GetProperty("end"),"peer committed end");
            Eq(s.PushOverlap,0f,"no overlap after crossing");
            Eq(jump.GetProperty("scale").GetUInt32(),1065353216u,"jumper unit scale");
            Eq(peer.GetProperty("scale").GetUInt32(),1065353216u,"peer unit scale");
            if(s.JumpCommand.AnimTime==0){Eq(s.JumpEnd.AnimTime,-47,"finite AIR loop");_loops++;}
            if(tick==486){Eq(s.PeerPrepared.State,12,"actual crouch release");Eq(Bits(s.PeerBodies[0].Before.Vx),0x80000000u,"actual retained negative zero");Eq(Bits(s.PeerEnd.Vx),0u,"actual standing canonical zero");_releases++;}
            if(tick==490){Eq(s.PeerBodies.Length,2,"same-tick original neutral return");Eq(s.PeerEnd.State,0,"both returned");Eq(s.Next,null,"finite release bridge");_returns++;ended=true;}
            else{Eq(s.Next!=null,true,"continuing pair");cursor=s.Next!;}
        }
        Eq(ended,true,"actual both-root closure");
    }
    public void Finish(){
        Eq(_ticks,302,"actual tail pair ticks");Eq(_restores,302,"paired restores");Eq(_loops,4,"standing AIR loops");Eq(_releases,4,"peer crouch releases");Eq(_returns,4,"same-tick neutral returns");Eq(_sites,16,"actual ordered sites");
        Console.WriteLine($"Q262 PAIR RELEASE PASS: {_ticks} pair ticks/{_restores} restores, {_loops} AIR loops, {_releases} peer releases, {_returns} neutral returns, {_sites} ordered sites; {_checks} checks, {_refusals} refusals. Computed landing pair and explicit negative-state facts only.");
    }
}
