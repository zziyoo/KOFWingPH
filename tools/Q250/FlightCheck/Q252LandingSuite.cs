using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using System.Security.Cryptography;
using System.Text.Json;

// Invoked only by the explicit Q252 mode; the old 11-argument Q250 gate
// remains a byte-equivalent scoped receipt, with its own counters.
internal sealed class Q252LandingSuite
{
    readonly SourceTerryLandingProgram _program;
    readonly Dictionary<string,JsonElement> _banks;
    int _checks,_rejections,_restores,_ticks,_bodies,_sites,_transitions,_returns,_turns;
    static string H(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    static float F(uint n)=>BitConverter.UInt32BitsToSingle(n);static uint U(float f)=>BitConverter.SingleToUInt32Bits(f);
    static string J<T>(T x)=>JsonSerializer.Serialize(x);
    static T Restore<T>(T x)=>JsonSerializer.Deserialize<T>(J(x))!;
    static string L<T>(IEnumerable<T> a)=>string.Join(',',a);
    void Eq<T>(T a,T b,string tag){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{tag}: expected {b}, got {a}");_checks++;}
    void Refuse(Action a,string tag){try{a();}catch(ArgumentException){_rejections++;return;}throw new Exception(tag+" unexpectedly admitted");}
    static SourceTerryJumpPose Pose(JsonElement e)
    {
        var v=e.GetProperty("xyvvBits").EnumerateArray().Select(x=>F(x.GetUInt32())).ToArray();
        return new(N(e,"state"),N(e,"prev"),N(e,"time"),N(e,"anim"),N(e,"animTime"),N(e,"face"),B(e,"ctrl"),S(e,"typeText"),S(e,"physicsText"),S(e,"moveText"),v[0],v[1],v[2],v[3],N(e,"life"),N(e,"power"));
    }
    void Observe(SourceTerryJumpPose a,JsonElement e,string tag)
    {
        var b=Pose(e);
        Eq((a.State,a.Previous,a.Time,a.Animation,a.AnimTime,a.Facing,a.Control,a.Type,a.Physics,a.Move,a.Life,a.Power),(b.State,b.Previous,b.Time,b.Animation,b.AnimTime,b.Facing,b.Control,b.Type,b.Physics,b.Move,b.Life,b.Power),tag+" state");
        Eq(L(new[]{U(a.X),U(a.Y),U(a.Vx),U(a.Vy)}),L(new[]{U(b.X),U(b.Y),U(b.Vx),U(b.Vy)}),tag+" exact motion including signed zero");
        Eq(B(e,"frozen"),false,tag+" no freeze");Eq(N(e,"hitPause"),0,tag+" no hitpause");
    }
    public Q252LandingSuite(byte[] flight,byte[] nativeFlight,byte[] idle,byte[] nativeIdle)
    {
        Eq(H(nativeIdle),"f2ed01408efcb3894f6587a0b4f8e6869c08a9e819a866658b8a62f944a0d4e7","paired native return bank fingerprint");
        using var f=JsonDocument.Parse(nativeFlight);using var n=JsonDocument.Parse(nativeIdle);
        Eq(N(n.RootElement,"rounds"),2,"two independent return observations");
        Eq(S(n.RootElement,"nativeManifest"),S(f.RootElement,"nativeManifest"),"same native manifest");
        _banks=n.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.GetProperty("bank").Clone());
        Eq(_banks.Count,4,"four actual scoped return banks");
        _program=SourceTerryLandingProgram.Parse(flight,idle);
        var changed=(byte[])flight.Clone();changed[0]^=1;
        Refuse(()=>SourceTerryLandingProgram.Parse(changed,idle),"unreviewed landing source");
        changed=(byte[])idle.Clone();changed[0]^=1;
        Refuse(()=>SourceTerryLandingProgram.Parse(flight,changed),"unreviewed neutral source");
    }
    public void Run(JsonElement route,SourceTerryFlightStep floor,InputBits[] physical)
    {
        string name=S(route,"route");int begin=N(route,"landing"),last=N(route,"endTick");var bank=_banks[name];
        Eq(N(bank,"tick"),last,name+" bank belongs to actual return tick");Eq(last-begin,11,name+" finite landing return interval");
        var c=_program.Begin(floor);
        Refuse(()=>_program.Begin(floor with{FloorEntry=null}),name+" no actual floor");
        Refuse(()=>_program.Begin(floor with{FloorEntry=floor.FloorEntry! with{Y=-0.25f}}),name+" no ground crossing");
        Refuse(()=>_program.Begin(floor with{FloorEntry=floor.FloorEntry! with{Previous=105}}),name+" unsupported prior");
        Refuse(()=>_program.Begin(floor with{FloorEntry=floor.FloorEntry! with{Vy=floor.FloorEntry.Vy+1}}),name+" corrupt pre-header gravity");
        Refuse(()=>_program.Begin(floor with{FloorEntry=floor.FloorEntry! with{Power=floor.FloorEntry.Power+1}}),name+" corrupt pre-header power");
        bool ended=false;
        foreach(var t in route.GetProperty("ticks").EnumerateArray()){
            int tick=N(t,"tick");if(tick<begin)continue;
            string tag=name+":"+tick;
            var nativeBodies=t.GetProperty("bodies").EnumerateArray().Skip(tick==begin?1:0).ToArray();
            var nativeTransfers=t.GetProperty("transitions").EnumerateArray().Skip(tick==begin?1:0).ToArray();
            Observe(c.Pose,tick==begin?t.GetProperty("transitions")[0]:t.GetProperty("pre"),tag+" carried frontier");
            if(tick==last){
                var b=nativeBodies[^1];Eq(N(b,"state"),0,tag+" actual neutral body");
                Eq((N(bank,"anim"),N(bank,"animTime"),N(bank,"previous"),B(bank,"ctrl"),N(bank,"life")),(N(b,"anim"),N(b,"animTime"),N(b,"prev"),B(b,"ctrl"),N(b,"life")),tag+" actual bank observation belongs to body");
            }
            var peer=Pose(t.GetProperty("peer"));
            var input=new SourceTerryLandingInput((int)physical[tick],N(t,"human"),tick==last?N(bank,"mode"):null,peer);
            var s=_program.Step(c,input);
            Eq(J(_program.Step(Restore(c),Restore(input))),J(s),tag+" persisted replay");
            _restores++;_ticks++;
            Refuse(()=>_program.Step(c,input with{Physical=1}),tag+" unproved input");
            Refuse(()=>_program.Step(c,input with{Human=1}),tag+" unproved AI");
            Refuse(()=>_program.Step(c,input with{Peer=peer with{X=c.Pose.X}}),tag+" no quiet separated peer");
            Refuse(()=>_program.Step(c with{Pose=c.Pose with{AnimTime=c.Pose.AnimTime+1}},input),tag+" corrupt anim clock");
            Refuse(()=>_program.Step(c with{Pose=c.Pose with{X=c.Pose.X+1}},input),tag+" corrupt position");
            Refuse(()=>_program.Step(c,input with{IdleMode=tick==last?2:0}),tag+" unproved bank timing/value");
            Eq(s.Bodies.Length,nativeBodies.Length,tag+" immediate nested bodies");_bodies+=s.Bodies.Length;
            for(int i=0;i<s.Bodies.Length;i++)Observe(s.Bodies[i].Before,nativeBodies[i],tag+" ordered body "+i);
            var sites=s.Bodies.SelectMany(x=>x.Sites.Select(v=>$"{x.Before.State}:{v}")).ToArray();
            Eq(L(sites),L(t.GetProperty("sites").EnumerateArray().Select(x=>$"{x[0].GetInt32()}:{x[1].GetInt32()}")),tag+" source controller order");
            _sites+=sites.Length;
            Eq(s.Transitions.Length,nativeTransfers.Length,tag+" immediate transition count");_transitions+=s.Transitions.Length;
            for(int i=0;i<s.Transitions.Length;i++)Observe(s.Transitions[i],nativeTransfers[i],tag+" pre-header transition "+i);
            Observe(s.Action,t.GetProperty("action"),tag+" action");Observe(s.End,t.GetProperty("end"),tag+" end");
            foreach(var b in nativeBodies)Eq(N(b,"rng"),N(t.GetProperty("pre"),"rng"),tag+" no positive local draw");
            Eq(N(t.GetProperty("action"),"rng"),N(t.GetProperty("pre"),"rng"),tag+" no local action draw");
            Eq(s.SysLanding,0,tag+" computed sysvar3");
            if(tick==begin){Eq(s.End.Facing,-c.Pose.Facing,tag+" actual cross-behind turn");Eq(U(s.End.Vx),0x80000000u,tag+" turned signed zero");_turns++;}
            if(tick==last){
                Eq(s.Next==null&&s.End.State==0,true,tag+" terminal standing body computed");
                Refuse(()=>_program.Step(c with{Pose=s.End},input),tag+" no general neutral-state scope");_returns++;ended=true;
            }else{Eq(s.Next!=null,true,tag+" carry landing");c=s.Next!;}
        }
        Eq(ended,true,name+" reached full landing return");
    }
    public void Finish()
    {
        Eq(_ticks,48,"four complete twelve-tick landing sequences");
        Eq(_restores,48,"all landing restores");
        Eq(_bodies,56,"nested landing/neutral bodies");
        Eq(_sites,48,"actual reached positive sites");
        Eq(_transitions,8,"four 53 and four 0 transitions");
        Eq(_turns,4,"actual crossed-facing turns");
        Eq(_returns,4,"actual neutral returns");
        Console.WriteLine($"Q252 LANDING PASS: {_ticks} actual ticks/{_restores} restores, {_bodies} ordered bodies, {_sites} sites, {_transitions} nested transitions, {_turns} turns, {_returns} neutral returns; {_checks} checks, {_rejections} refusals. External quiet peer and neutral mode bank; no general negative-state or whole-role closure.");
    }
}
