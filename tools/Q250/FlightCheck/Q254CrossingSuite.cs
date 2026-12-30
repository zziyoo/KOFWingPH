using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using System.Security.Cryptography;
using System.Text.Json;

// Once admitted, both current poses are calculated; only the initial crouch
// frontier, physical keys and explicit external human/mode banks enter the host.
internal sealed class Q254CrossingSuite
{
    readonly SourceTerryCrossingPairProgram _program;
    readonly Dictionary<string,JsonElement> _peers,_banks,_collision;
    int _checks,_rejections,_ticks,_restores,_turns,_sites,_pushes,_floors,_returns;
    static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static int N(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
    static string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
    static bool B(JsonElement x,string k)=>x.GetProperty(k).GetBoolean();
    static float F(uint b)=>BitConverter.UInt32BitsToSingle(b);
    static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    static T Rest<T>(T t)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(t))!;
    static string J<T>(T x)=>JsonSerializer.Serialize(x);
    static string L<T>(IEnumerable<T> x)=>string.Join(',',x);
    void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");_checks++;}
    void Refuse(Action r,string why){try{r();}catch(ArgumentException){_rejections++;return;}throw new Exception(why+" unexpectedly admitted");}
    static SourceTerryJumpPose Pose(JsonElement e){var v=e.GetProperty("xyvvBits").EnumerateArray().Select(x=>F(x.GetUInt32())).ToArray();return new(N(e,"state"),N(e,"prev"),N(e,"time"),N(e,"anim"),N(e,"animTime"),N(e,"face"),B(e,"ctrl"),S(e,"typeText"),S(e,"physicsText"),S(e,"moveText"),v[0],v[1],v[2],v[3],N(e,"life"),N(e,"power"));}
    void Observe(SourceTerryJumpPose a,JsonElement e,string tag){
        var b=Pose(e);Eq((a.State,a.Previous,a.Time,a.Animation,a.AnimTime,a.Facing,a.Control,a.Type,a.Physics,a.Move,a.Life,a.Power),(b.State,b.Previous,b.Time,b.Animation,b.AnimTime,b.Facing,b.Control,b.Type,b.Physics,b.Move,b.Life,b.Power),tag+" pose");
        Eq(L(new[]{Bits(a.X),Bits(a.Y),Bits(a.Vx),Bits(a.Vy)}),L(new[]{Bits(b.X),Bits(b.Y),Bits(b.Vx),Bits(b.Vy)}),tag+" binary32");
        Eq(B(e,"frozen"),false,tag+" no freeze");Eq(N(e,"hitPause"),0,tag+" no hit pause");
    }
    public Q254CrossingSuite(byte[][] b)
    {
        Eq(Hash(b[14]),"19473e07ce42e068911e396c9c8df7e2eef35695eba14aa6965ab22eb8c98a3e","paired native peer fingerprint");
        using var p=JsonDocument.Parse(b[14]);using var f=JsonDocument.Parse(b[2]);using var m=JsonDocument.Parse(b[12]);using var c=JsonDocument.Parse(b[3]);
        Eq(N(p.RootElement,"rounds"),2,"two paired native peer captures");
        Eq(S(p.RootElement,"nativeManifest"),S(f.RootElement,"nativeManifest"),"paired original same flight manifest");
        Eq(S(p.RootElement,"nativeManifest"),S(m.RootElement,"nativeManifest"),"paired original same bank manifest");
        Eq(S(p.RootElement,"nativeManifest"),S(c.RootElement,"nativeManifest"),"paired original same collision manifest");
        _peers=p.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        _banks=m.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.GetProperty("bank").Clone());
        _collision=c.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        Eq(_peers.Count,4,"four real paired routes");
        _program=SourceTerryCrossingPairProgram.Parse(b[0],b[1],b[10],b[11],b[13]);
        var mut=(byte[])b[13].Clone();mut[0]^=1;
        Refuse(()=>SourceTerryCrossingPairProgram.Parse(b[0],b[1],b[10],b[11],mut),"unreviewed peer source");
    }
    public (SourceTerryJumpPose Jump,SourceTerryJumpPose Peer) Run(JsonElement route,SourceTerryJumpPrepStep launch,InputBits[] jumperPhysical,SourceTerryJumpPose? computedPeer=null)
    {
        string name=S(route,"route");int start=N(route,"landing"),last=N(route,"endTick");
        var pr=_peers[name];var bank=_banks[name];var nt=pr.GetProperty("ticks").EnumerateArray().ToDictionary(x=>N(x,"tick"));
        var push=_collision[name].GetProperty("ticks").EnumerateArray().ToDictionary(x=>N(x,"tick"));
        Eq(N(pr,"subject"),1-N(route,"jumper"),name+" exact mirrored other root");
        Eq(N(bank,"tick"),last,name+" external bank only at neutral return");
        var key=pr.GetProperty("physical").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        var peer=computedPeer??Pose(pr.GetProperty("frontier"));var c=_program.Begin(launch,peer);
        Observe(c.Peer,pr.GetProperty("frontier"),name+" one initial peer observation");
        Observe(c.JumpPose,route.GetProperty("frontier"),name+" computed initial jumper");
        Refuse(()=>_program.Begin(launch,peer with{X=peer.X-1}),name+" unproved initial spacing");
        Refuse(()=>_program.Begin(launch,peer with{Facing=-peer.Facing}),name+" unproved initial facing");
        Refuse(()=>_program.Begin(launch,peer with{Control=false}),name+" unproved initial control");
        bool ended=false; (SourceTerryJumpPose Jump,SourceTerryJumpPose Peer)? result=null;
        foreach(var t in route.GetProperty("ticks").EnumerateArray()){
            int tick=N(t,"tick");string tag=name+":"+tick;var q=nt[tick];
            Eq(key[tick],N(q,"physical"),tag+" independently retained physical input");
            var input=new SourceTerryCrossingInput((int)jumperPhysical[tick],key[tick],N(t,"human"),tick==last?N(bank,"mode"):null);
            Observe(c.JumpPose,t.GetProperty("pre"),tag+" computed jumper previous-end");
            var s=_program.Step(c,input);
            Eq(J(_program.Step(Rest(c),Rest(input))),J(s),tag+" pair serialized restore");_ticks++;_restores++;
            Refuse(()=>_program.Step(c,input with{PeerPhysical=0}),tag+" unknown peer direction");
            Refuse(()=>_program.Step(c,input with{JumperPhysical=2}),tag+" unknown jumper direction");
            Refuse(()=>_program.Step(c,input with{Human=1}),tag+" unproved AI selector");
            Refuse(()=>_program.Step(c with{Peer=c.Peer with{X=c.Peer.X+1}},input),tag+" corrupt peer push carry");
            Refuse(()=>_program.Step(c with{Peer=c.Peer with{Time=c.Peer.Time+1}},input),tag+" corrupt peer clock");
            Refuse(()=>_program.Step(c with{Peer=c.Peer with{Vx=1}},input),tag+" unsupported peer motion");
            Refuse(()=>_program.Step(c with{Flight=null,Landing=null},input),tag+" no active bounded phase");
            if(c.Flight!=null)Refuse(()=>_program.Step(c with{InitialPeer=c.InitialPeer with{X=c.InitialPeer.X+1},Peer=c.Peer with{X=c.Peer.X+1}},input),tag+" forged initial peer relation");
            if(c.Landing!=null)Refuse(()=>_program.Step(c with{Tick=c.Tick+1,Peer=c.Peer with{Time=c.Peer.Time+1}},input),tag+" forged pair phase clock");
            Observe(s.PeerCommand,q.GetProperty("command"),tag+" command-phase auto turn");
            Observe(s.PeerCommand,q.GetProperty("prepared"),tag+" prepared crouch");
            Observe(s.PeerCommand,q.GetProperty("pre-1"),tag+" external negative prefix unchanged in scoped peer");
            Observe(s.PeerBody.Before,q.GetProperty("body"),tag+" source state11 body");
            Eq(L(s.PeerBody.Sites),L(q.GetProperty("sites").EnumerateArray().Select(x=>x.GetInt32())),tag+" actual positive peer sites");_sites+=s.PeerBody.Sites.Length;
            Observe(s.PeerAction,q.GetProperty("action"),tag+" pre-collision action");
            Observe(s.PeerAction,q.GetProperty("preCollision"),tag+" pre-collision geometry from host");
            Eq(q.GetProperty("scale").GetUInt32(),1065353216u,tag+" unit local scale");
            Eq(s.PeerDraw,N(q,"draw"),tag+" computed displayed AIR");
            Observe(s.PeerPostCollision,q.GetProperty("postCollision"),tag+" actual equal-priority push");
            Observe(s.PeerEnd,q.GetProperty("end"),tag+" committed other root without future input");
            Eq(N(q.GetProperty("action"),"rng"),N(q.GetProperty("body"),"rng"),tag+" no peer positive RNG draw");
            if(s.Turned){_turns++;Eq(Bits(s.PeerCommand.Vx),0x80000000u,tag+" negative zero from original turn");}
            if(s.PushOverlap>0)_pushes++;
            if(tick<start){
                Eq(s.Flight!=null&&s.Landing==null,true,tag+" uninterrupted aerial body");
                Observe(s.Flight!.Body,t.GetProperty("bodies")[0],tag+" computed flight body");
                Observe(s.Flight.Action!,t.GetProperty("action"),tag+" computed flight action");
                var v=push[tick];Observe(s.Flight.PostCollision!,v.GetProperty("jumppostCollision").GetProperty("pose"),tag+" computed jumper push");
                Eq(J(s.Flight.PeerClsn),q.GetProperty("clsn2").GetRawText(),tag+" original peer collision geometry");
            }else{
                var actualBodies=t.GetProperty("bodies").EnumerateArray().Skip(tick==start?1:0).ToArray();
                var actualTransfers=t.GetProperty("transitions").EnumerateArray().Skip(tick==start?1:0).ToArray();
                Eq(s.Landing!=null, true,tag+" computed landing body");
                var l=s.Landing!;
                if(tick==start){Eq(s.Flight?.FloorEntry!=null,true,tag+" actual floor event");Observe(s.Flight!.FloorEntry!,t.GetProperty("transitions")[0],tag+" pre-header floor");_floors++;}
                else Eq(s.Flight==null,true,tag+" no restarted flight");
                Eq(l.Bodies.Length,actualBodies.Length,tag+" nested landing body count");for(int i=0;i<l.Bodies.Length;i++)Observe(l.Bodies[i].Before,actualBodies[i],tag+" nested body "+i);
                Eq(L(l.Bodies.SelectMany(x=>x.Sites.Select(v=>$"{x.Before.State}:{v}"))),L(t.GetProperty("sites").EnumerateArray().Select(x=>$"{x[0].GetInt32()}:{x[1].GetInt32()}")),tag+" landing controller order");
                Eq(l.Transitions.Length,actualTransfers.Length,tag+" nested transfers");
                for(int i=0;i<l.Transitions.Length;i++)Observe(l.Transitions[i],actualTransfers[i],tag+" nested transition "+i);
                Observe(l.Action,t.GetProperty("action"),tag+" computed landing action");
            }
            Observe(s.JumpEnd,t.GetProperty("end"),tag+" committed jumper");
            if(tick==last){Eq(s.Next==null&&s.JumpEnd.State==0,true,tag+" standing return end");_returns++;ended=true;result=(s.JumpEnd,s.PeerEnd);}
            else {Eq(s.Next!=null,true,tag+" next pair frontier");c=s.Next!;}
        }
        Eq(ended,true,name+" finite pair closure");return result??throw new Exception(name+" missing computed closure");
    }
    public void Finish(){
        Eq(_ticks,174,"complete paired actual updates");Eq(_restores,174,"paired restores");
        Eq(_turns,4,"real peer command-phase turns");Eq(_sites,4,"real source11 expiry sites");
        Eq(_pushes,14,"original air-ground push updates");Eq(_floors,4,"original floor events");Eq(_returns,4,"neutral returns");
        Console.WriteLine($"Q254 CROSSING PASS: {_ticks} pair ticks/{_restores} paired restores, {_turns} peer turns, {_sites} peer source sites, {_pushes} air-ground pushes, {_floors} floors, {_returns} neutral returns; {_checks} checks, {_rejections} refusals. Peer future poses are comparison-only; initial frontier and negative banks remain external.");
    }
}
