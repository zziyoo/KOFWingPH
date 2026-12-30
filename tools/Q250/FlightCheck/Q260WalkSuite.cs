using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using System.Security.Cryptography;
using System.Text.Json;

internal sealed class Q260WalkSuite
{
    readonly SourceTerryPairWalkProgram _program;
    readonly Dictionary<string,JsonElement> _cases,_next;
    int _checks,_refusals,_ticks,_restores,_bridges,_pushes,_sites,_entries,_returns;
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
    void Clock(SourceCrouchPeerCursor p,JsonElement e,string tag,bool display=true){
        Eq(p.Air,N(e,"air"),tag+" original AIR");
        if(display)Eq(p.Draw,N(e,"draw"),tag+" original display");
        Eq(p.Guard,B(e,"guard"),tag+" original guard flag");
    }
    static SourceCrouchOpeningInput Input(JsonElement actor,int physical){
        var a=actor.GetProperty("bodies")[0].GetProperty("banks").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        return new(physical,a[0],a[1],a[2],a[3],a[4]);
    }
    void Actor(SourceTerryPairWalkActorStep actor,JsonElement e,string tag){
        Observe(actor.Command,e.GetProperty("command"),tag+" command");
        Clock(actor.Prior,e.GetProperty("command"),tag+" command");
        Observe(actor.Prepared,e.GetProperty("prepared"),tag+" prepared");
        Observe(actor.Prepared,e.GetProperty("pre-1"),tag+" external negative pose unchanged");
        var bodies=e.GetProperty("bodies").EnumerateArray().ToArray();
        Eq(actor.Bodies.Length,bodies.Length,tag+" positive body count");
        for(int i=0;i<bodies.Length;i++){
            var b=bodies[i].GetProperty("pose");Observe(actor.Bodies[i].Before,b,tag+" source body");
            Clock(actor.Motion.Bodies[i].Before,b,tag+" body");
        }
        Eq(string.Join(',',actor.Bodies.SelectMany(b=>b.Sites.Select(site=>$"{b.Before.State}:{site}"))),string.Join(',',e.GetProperty("sites").EnumerateArray().Select(x=>$"{x[0].GetInt32()}:{x[1].GetInt32()}")),tag+" ordered source sites");
        _sites+=actor.Bodies.Sum(b=>b.Sites.Length);
        Observe(actor.Action,e.GetProperty("action"),tag+" action");
        Clock(actor.Motion.Collision,e.GetProperty("action"),tag+" action",false);
        Observe(actor.Action,e.GetProperty("preCollision"),tag+" pre collision");
        Clock(actor.Motion.Collision,e.GetProperty("preCollision"),tag+" calculated display");
        Eq(J(actor.Hurt.Select(x=>new[]{x.Left,x.Top,x.Right,x.Bottom}).ToArray()),e.GetProperty("clsn2").GetRawText(),tag+" authored Clsn2");
        Observe(actor.PostCollision,e.GetProperty("postCollision"),tag+" actual post push");
        Observe(actor.End,e.GetProperty("end"),tag+" committed end");
        Clock(actor.Committed,e.GetProperty("end"),tag+" end display");
        Eq(e.GetProperty("scale").GetUInt32(),1065353216u,tag+" unit local scale");
    }
    public Q260WalkSuite(byte[][] b){
        Eq(Hash(b[17]),"b7eff5f20c526ea47cbc4c774cce110780dd09c1e295866d89c9f7be1b48afb3","paired native approach projection");
        using var p=JsonDocument.Parse(b[17]);using var f=JsonDocument.Parse(b[16]);
        Eq(N(p.RootElement,"rounds"),2,"two actual prior native capture runs");
        Eq(S(p.RootElement,"nativeManifest"),S(f.RootElement,"nativeManifest"),"identical source manifest");
        _cases=p.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        _next=f.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        Eq(_cases.Count,4,"four native mirrored routes");
        _program=SourceTerryPairWalkProgram.Parse(b[10]);
        var mut=b[10].ToArray();mut[0]^=1;Refuse(()=>SourceTerryPairWalkProgram.Parse(mut),"unreviewed opening geometry");
    }
    public (SourceTerryJumpPose Jump,SourceTerryJumpPose Peer) Run(string route,int jumper,InputBits[] physical){
        var c=_cases[route];Eq(N(c,"subject"),1-jumper,"physical seat");
        var frontier=c.GetProperty("frontier");var j=Pose(frontier.GetProperty("jump"));var p=Pose(frontier.GetProperty("peer"));
        var cursor=_program.Begin(j,p);
        Refuse(()=>_program.Begin(j with{X=j.X+1},p),"foreign initial spacing");
        Refuse(()=>_program.Begin(j,p with{Time=7}),"foreign initial neutral clock");
        Refuse(()=>_program.Begin(j,p with{Facing=j.Facing}),"foreign facing");
        Refuse(()=>_program.Begin(j,p with{Vx=1}),"foreign motion");
        SourceTerryPairWalkStep? result=null;int local=0;
        foreach(var t in c.GetProperty("ticks").EnumerateArray()){
            int tick=N(t,"tick");var k=t.GetProperty("physical");var jump=t.GetProperty("jump");var peer=t.GetProperty("peer");
            Eq(tick,309+local,"actual tick");Eq(k[1].GetInt32(),(int)physical[tick],"actual shared physical level");
            var input=new SourceTerryPairWalkInput(Input(jump,(int)physical[tick]),Input(peer,k[0].GetInt32()));
            var s=_program.Step(cursor,input);Eq(J(_program.Step(Restore(cursor),Restore(input))),J(s),"paired serialized restore");
            _ticks++;_restores++;local++;
            Refuse(()=>_program.Step(cursor,input with{Peer=input.Peer with{Physical=2}}),"unsupported peer movement");
            Refuse(()=>_program.Step(cursor,input with{Jumper=input.Jumper with{Physical=2}}),"unsupported jumper direction");
            Refuse(()=>_program.Step(cursor,input with{Jumper=input.Jumper with{Var59=1}}),"unsupported AI bank");
            Refuse(()=>_program.Step(cursor,input with{Peer=input.Peer with{Var10=2}}),"unsupported mode bank");
            Refuse(()=>_program.Step(cursor with{Elapsed=cursor.Elapsed+1},input),"forged elapsed time");
            Refuse(()=>_program.Step(cursor with{Motion=cursor.Motion with{Seat0=cursor.Motion.Seat0 with{X=cursor.Motion.Seat0.X+1}}},input),"forged position carry");
            Refuse(()=>_program.Step(cursor with{JumpPrevious=999},input),"forged previous state");
            Actor(s.Jump,jump,"jumper");Actor(s.Peer,peer,"peer");
            if(s.PushOverlap>0){Eq(tick is >=324 and <=327,true,"actual grounded push tick");_pushes++;}
            else Eq(tick is <324 or >327,true,"no omitted original push");
            if(tick==309){Eq(s.Jump.Prepared.State,20,"original walk prepare");_entries++;}
            if(tick==328){Eq(s.Jump.Prepared.State,0,"original walk release");_returns++;}
            Eq(s.Next==null,tick==341,"finite bridge");
            result=s;if(s.Next!=null)cursor=s.Next;
        }
        Eq(local,33,"original paired phases");
        var next=_next[route].GetProperty("frontier");
        Observe(result!.Jump.End,next.GetProperty("jump"),"computed F341 jumper");
        Observe(result.Peer.End,next.GetProperty("peer"),"computed F341 peer");
        _bridges++;return(result.Jump.End,result.Peer.End);
    }
    public void Finish(){
        Eq(_ticks,132,"pair ticks");Eq(_restores,132,"pair restores");Eq(_pushes,16,"four source pushes per route");Eq(_entries,4,"walk entries");Eq(_returns,4,"walk releases");Eq(_sites,92,"original ordered sites");Eq(_bridges,4,"Q258 computed bridges");
        Console.WriteLine($"Q260 PAIR WALK PASS: {_ticks} pair ticks/{_restores} restores, {_pushes} real push updates, {_entries} walking entries, {_returns} releases, {_sites} ordered sites, {_bridges} computed F341 bridges; {_checks} checks, {_refusals} refusals. Initial F308 and negative-state banks remain external.");
    }
}
