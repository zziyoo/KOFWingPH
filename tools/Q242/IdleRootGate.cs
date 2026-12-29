using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

// Test gate: a paid H->I transition retires the source target relation.
// We retain the real return cursor and run the physical root order, not
// the attack-first H scheduler. Native banks and poses are comparisons only.
public sealed class IdleRootGate
{
    record View(int State,int Prev,int Time,int Anim,int AnimTime,int Facing,string Type,bool Control,float X,float Vx);
    record Carry(FrozenRootGate.Frontier Root,SourceCrouchPeerCursor? Motion,int Prev,float HitX);
    private readonly Dictionary<string,Dictionary<int,JsonElement>> rows;
    private readonly Dictionary<string,Carry> current=new();
    private readonly RecoveryRootGate recovery;
    private readonly SourceCrouchRootBankChain program;
    private readonly SourceGroundNormalBodyProgram body;
    private readonly SourceCrouchAttackClock clock;
    private readonly SourceAuthoredPostureBodyProgram postureProgram;
    private readonly SourceCrouchPeerApproach motion;
    private readonly SourceCrouchReceiverSequence chain;
    private readonly SourceCrouchGuardRelease release;
    private int ticks,roots,restores,refuses,mutants,draws,checks,releases,endings;
    public sealed record Handoff(string Route,int Tick,SourceCrouchExchangeAttackFacts Attack,bool[] Known,bool[] FloatKnown,SourceCrouchAttackStep Preview,SourceCrouchChainFacts? ReceiverInput,SourceCrouchChainStep? ReceiverPreview,SourceCrouchPeerCursor? Motion,int Previous,SourceCrouchRootBankChain.QuietCarry AttackerEnd,SourceCrouchRootBankChain.QuietCarry ReceiverEnd,int Seed,int AttackerPower,int ReceiverPower);
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    static int[] A(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    static uint[] U(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
    static string L<T>(IEnumerable<T> x)=>string.Join(',',x);
    static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
    void Refuse(Action a,string why){try{a();}catch(ArgumentException){refuses++;return;}throw new Exception(why+" unexpectedly admitted");}
    void Bank(SourceCrouchRootBankChain.QuietCarry b,JsonElement obs,string id){var v=A(obs,"var");var f=U(obs,"fvarBits");for(int i=0;i<60;i++)if(b.Vars[i] is int n)Eq(n,v[i],id+" i"+i);for(int i=0;i<40;i++)if(b.Floats[i] is float x)Eq(Bits(x),f[i],id+" f"+i);}
    static string[] Names(JsonElement obs)=>obs.GetProperty("stages").GetProperty("pre-1").GetProperty("names").EnumerateArray().Select(v=>v.GetString()!).ToArray();
    static bool Held(string[] n,string k)=>n.Contains(k,StringComparer.Ordinal);
    SourceCrouchPeerFacts MotionFacts(string[] commands,SourceCrouchRootBankChain.QuietCarry b)
    {
        int V(int i)=>b.Vars[i]??throw new Exception("Unowned returned body var "+i);
        return new(Held(commands,"holddown")?1:0,Held(commands,"holdback")?1:0,Held(commands,"holdfwd")?1:0,0,V(59),V(55),V(10),V(57),2);
    }
    SourceCrouchChainFacts ReleaseFacts(SourceCrouchChainFacts raw,SourceCrouchRootBankChain.QuietCarry b)
    {
        int V(int i)=>b.Vars[i]??throw new Exception("Unowned release operand "+i);
        var r=raw.Release??throw new Exception("No actual release facts");Eq(r.Var59,V(59),"guard release selector");Eq(r.Var55,V(55),"guard release option");
        return raw with{Seed=b.Seed,Var59=V(59),Var55=V(55),Release=r with{Var59=V(59),Var55=V(55)}};
    }
    public IdleRootGate(string path,RecoveryRootGate recovery,SourceCrouchRootBankChain program,SourceGroundNormalBodyProgram body,SourceCrouchNormalSelector selector,SourceAuthoredPostureBodyProgram posture,byte[] opening,SourceCrouchReceiverSequence chain,SourceCrouchGuardRelease release)
    {
        this.recovery=recovery;this.program=program;this.body=body;postureProgram=posture;clock=new(selector,body,new SourceAuthoredPostureHost(posture));motion=SourceCrouchPeerApproach.ParsePaidReturn(opening);this.chain=chain;this.release=release;
        var raw=File.ReadAllBytes(path);Eq(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(),"3e508579d0c7ed78f6b21d5a1656a5b84a7ef45fe0e38a54ca1bced29534adc1","exact dual-root capture");
        using var d=JsonDocument.Parse(raw);Eq(N(d.RootElement,"rounds"),2,"independent native capture");
        rows=d.RootElement.GetProperty("cases").EnumerateArray().Select(x=>(Route:S(x,"route"),Ticks:x.GetProperty("ticks").EnumerateArray().Where(t=>t.GetProperty("roots").EnumerateArray().All(z=>S(z.GetProperty("pre"),"moveText")=="I")).ToDictionary(t=>N(t,"tick"),t=>t.Clone()))).Where(x=>x.Ticks.Count>0).ToDictionary(x=>x.Route,x=>x.Ticks);
        Eq(rows.Count,10,"actual idle-return routes");
    }
    public bool Applies(string route,int tick)=>rows.TryGetValue(route.Replace(".log.gz",""),out var r)&&r.ContainsKey(tick);
    View MotionView(SourceCrouchPeerCursor c,int prev)=>new(c.State,prev,c.Time,c.Anim,motion.ReturnAnimTime(c),c.Facing,c.Type,c.Control,c.X,c.Vx);
    View ReleaseView(SourceCrouchReleaseCursor c)=>new(c.State,c.Prev,c.Time,c.Anim,release.AnimTime(c),c.Facing,c.Type,c.Control,c.X,c.Vx);
    View AttackView(SourceCrouchAttackCursor c,float x)=>new(c.State,11,c.Time,c.Anim,body.AnimTime(c.Anim,c.Air),c.Facing,"C",false,x,0);
    View AttackEnd(SourceCrouchAttackStep s,float x)=>s.Attack is {} a?AttackView(a,x):new(s.Posture!.Frame!.State,s.Body.State==11?0:s.Body.State,s.Posture.Frame.Time,s.Posture.Frame.Animation,s.Posture.Frame.AnimTime,s.Posture.Facing,s.Posture.Frame.StateType,s.Posture.Frame.Control,x,0);
    SourceCrouchPeerCursor Prepared(int state,int anim,int air,int facing,string type,float x,float vx,bool back)=>new(state,0,anim,air,0,facing,type,type,true,back,false,x,0,vx,0);
    void Observe(View v,JsonElement n,string id,bool own=true)
    {
        Eq(v.State,N(n,"state"),id+" state");Eq(v.Time,N(n,"time"),id+" time");Eq(v.Anim,N(n,"anim"),id+" anim");Eq(v.AnimTime,N(n,"animTime"),id+" animtime");Eq(v.Facing,N(n,"face"),id+" facing");Eq(v.Type,S(n,"typeText"),id+" type");Eq(v.Control,B(n,"ctrl"),id+" ctrl");Eq(S(n,"moveText"),"I",id+" idle");
        if(own)Eq(v.Prev,N(n,"prev"),id+" previous");
        var xy=U(n,"xyvvBits");Eq(Bits(v.X),xy[0],id+" x");Eq(0u,xy[1],id+" y");Eq(Bits(v.Vx),xy[2],id+" vx");Eq(0u,xy[3],id+" vy");
    }
    public void Begin(RecoveryRootGate.Handoff h,SourceCrouchExchangeStep step)
    {
        if(!Applies(h.Route,h.Tick+1))return;
        var route=h.Route;var r=step.Receiver??throw new Exception("Missing receiver actual exit");var nx=step.Next??throw new Exception("Missing actual exchange successor");Eq(nx.Ledger.Paid,true,"paid reaction");Eq(nx.Ledger.Pending,null,"no new debt");
        var root=recovery.Export(route,h.Tick+1);var hitX=step.ReceiverBefore!.HitX;
        // Match the inferred H->I relation release with the next root's empty list.
        var obs=rows[route][h.Tick+1].GetProperty("roots").EnumerateArray().Single(z=>N(z,"seat")==route[0]-'0');
        Eq(A(obs.GetProperty("prior"),"targetIds").Length,0,"return releases prior root target");
        SourceCrouchPeerCursor? c=null;int previous=0;
        if(r.Ground?.TargetState==0&&r.FinalState==0)
        {
            var g=r.GroundBefore!;Eq(r.Ground.Vx,0f,"standing return stopped");Eq(r.Ground.Sites.Contains(2),false,"no same-tick prior animation replacement");
            var f=MotionFacts([],root.Receiver);
            c=motion.StepPaidReturn(Prepared(0,g.Anim,g.Air,g.Facing,"S",r.Ground.X,0,false),5001,f).Next;
            previous=5001;
        }
        else {var q=nx.Receiver?.Release??throw new Exception("No actual guard exit");Eq(q.State,140,"authored guard return");Eq(q.Move,"I","guard H to I");Eq(q.Control,true,"guard return control");}
        current.Add(route,new(root,c,previous,hitX));releases++;
    }
    public Handoff Step(string route,SourceCrouchApproachExchangeCursor cur,SourceCrouchChainFacts? rf)
    {
        route=route.Replace(".log.gz","");var ex=cur.Exchange;var old=current[route];var frontier=old.Root;string id=route+":"+ex.Tick;
        Eq(frontier.Tick+1,ex.Tick,id+" continuous root frontier");Eq(ex.Pause,0,id+" no pause");Eq(ex.Ledger.Paid,true,id+" paid");Eq(ex.Ledger.Pending,null,id+" no debt");
        var attack=ex.Attack??throw new Exception("No ongoing normal");Eq(attack.Move,"I",id+" recovered attacker move");
        var rx=ex.Receiver;var q=rx?.Release;var peer=old.Motion;int peerPrev=old.Prev;SourceCrouchReleaseCursor? prepared=null;
        var obs=rows[route][ex.Tick].GetProperty("roots").EnumerateArray().ToArray();int seat=route[0]-'0';var ownObs=obs.Single(z=>N(z,"seat")!=seat);var commands=Names(ownObs);
        if(q!=null)
        {
            Eq(q.Move,"I",id+" actual release move");Eq(q.State,140,id+" actual release state");
            if(q.Type=="S")
            {
                var p=release.Step(q,ReleaseFacts(rf!,frontier.Receiver).Release!);Eq(p.Phase,"prepare",id+" authored walking prepare");prepared=p.Handoff??throw new Exception("No prepared walk");
                Eq(prepared.State,20,id+" prepare state");
            }
        }
        else Eq(peer!=null,true,id+" actual retained neutral cursor");
        View av=AttackView(attack,cur.AttackX),pv=prepared!=null?ReleaseView(q!) with{State=20,Prev=140,Time=0}:q!=null?ReleaseView(q):MotionView(peer!,peerPrev);
        // Equal idle root priority; creation id/physical seat breaks the tie.
        var ar=new SourceOrderedActor(ex.Ledger.AttackerId,seat,0,0,-1,SourceOrderedActorQueue.Idle,true);
        var br=new SourceOrderedActor(ex.Ledger.ReceiverId,1-seat,0,0,-1,SourceOrderedActorQueue.Idle,true);
        var avSeen=av;var pvSeen=pv;
        var order=new[]{ar,br}.OrderByDescending(SourceOrderedActorQueue.Priority).ThenBy(a=>a.Id).Select(a=>a.Seat).ToArray();
        Eq(L(order),L(obs.Select(z=>N(z,"seat"))),id+" physical root order");
        int seed=frontier.Seed;SourceCrouchRootBankChain.QuietCarry? attackEnd=null,receiverEnd=null,attackInput=null;SourceCrouchAttackStep? preview=null;SourceCrouchChainStep? receivePreview=null;SourceCrouchChainFacts? receiveInput=null;
        int ap=-1,rp=-1;
        foreach(var z in obs)
        {
            bool a=N(z,"seat")==seat;var n=z.GetProperty("pre");var pr=z.GetProperty("prior");var pre1=z.GetProperty("stages").GetProperty("pre-1");var entry=z.GetProperty("stages").GetProperty("body");
            var self=a?av:pv;var other=a?pvSeen:avSeen;string tag=id+":"+N(z,"seat");
            Observe(self,n,tag);Observe(other,z.GetProperty("peer"),tag+" peer",false);
            var prior=a?frontier.Attacker:frontier.Receiver;Bank(prior,pr,tag+" prior");Eq(seed,N(n,"rng"),tag+" carried shared RNG");
            int life=a?frontier.Paid.AttackerLife:frontier.Paid.ReceiverLife,power=a?frontier.AttackerPower:frontier.ReceiverPower,pl=a?frontier.Paid.ReceiverLife:frontier.Paid.AttackerLife;
            Eq(N(n,"life"),life,tag+" life");Eq(N(n,"power"),power,tag+" power");Eq(N(z.GetProperty("peer"),"life"),pl,tag+" peer life");
            Eq(B(n,"frozen"),false,tag+" not frozen");Eq(N(n,"hitPause"),0,tag+" no hitpause");Eq(N(n,"contact"),a?ex.ContactAge:0,tag+" contact age");Eq(N(n,"hit"),a&&ex.Outcome==1?ex.ContactAge:0,tag+" hit");Eq(N(n,"blocked"),a&&ex.Outcome==2?ex.ContactAge:0,tag+" guard");
            if(a)Eq(A(pr,"targetIds").Length,0,tag+" actual released root target");
            Eq(N(pr,"pendingDamage"),0,tag+" no due damage");Eq(N(pr,"shake"),0,tag+" no shake");Eq(N(pr,"hitTime"),-1,tag+" no hit timer");Eq(Bits(pr.GetProperty("hitX").GetSingle()),Bits(a?0:old.HitX),tag+" retained hit velocity");
            var f=new SourceCrouchRootBankFacts(self.State,self.Prev,self.Time,self.Anim,self.AnimTime,self.Type,"I",self.Control,self.Facing,self.X,0,self.Vx,0,life,power,seed,prior.Vars.Select(v=>v??0).ToArray(),prior.Floats.Select(v=>v??0).ToArray(),other.State,other.Time,other.Type,"I",other.Control,pl,other.X,0,0,Names(z),prior.Vars.Select(v=>v.HasValue).ToArray(),prior.Floats.Select(v=>v.HasValue).ToArray());
            var ctx=new SourceCrouchDueContactContext(false,0,a?ex.ContactAge:0,a&&ex.Outcome==1?ex.ContactAge:0,a&&ex.Outcome==2?ex.ContactAge:0,0,0,0,a?0:old.HitX,a?old.HitX:0,0,a?frontier.MeterUpperBound:null,0,true,-1);
            Eq(A(z,"sites1").Contains(95),false,tag+" explicit detector no-copy");
            var (r,b,maybe)=program.ExecutePaidIdle(f,ctx,a,true);
            Refuse(()=>program.ExecutePaidIdle(f,ctx,a,false),tag+" no detector proof");Refuse(()=>program.ExecutePaidIdle(f,ctx with{TargetCount=1},a,true),tag+" released target cannot resurrect");Refuse(()=>program.ExecutePaidIdle(f,ctx with{Pause=1},a,true),tag+" no freeze");Refuse(()=>program.ExecutePaidIdle(f,ctx with{OwnDamage=1},a,true),tag+" no extra debt");Refuse(()=>program.ExecutePaidIdle(f,ctx,!a,true),tag+" wrong role");
            var bad=program.ExecutePaidIdle(f with{Seed=f.Seed==int.MaxValue-1?f.Seed-1:f.Seed+1},ctx,a,true);Eq(bad.Carry.Seed!=b.Seed,true,tag+" seed mutation");mutants++;
            var restored=program.ExecutePaidIdle(JsonSerializer.Deserialize<SourceCrouchRootBankFacts>(JsonSerializer.Serialize(f))!,JsonSerializer.Deserialize<SourceCrouchDueContactContext>(JsonSerializer.Serialize(ctx))!,a,true);Eq(JsonSerializer.Serialize((r,b,maybe),new JsonSerializerOptions{IncludeFields=true}),JsonSerializer.Serialize(restored,new JsonSerializerOptions{IncludeFields=true}),tag+" root restore");restores++;
            Eq(r.Seed,N(pre1,"rng"),tag+" negative seed");Bank(new(r.Vars,r.Floats,[],r.Seed),pre1,tag+" negative");Eq(r.Power,N(pre1,"power"),tag+" negative power");Eq(N(pre1,"life"),life,tag+" no life change");if(r.Life.HasValue)Eq(r.Life.Value,life,tag+" known life");
            var dd=z.GetProperty("draws").EnumerateArray().ToArray();Eq(r.Draws.Length,dd.Length,tag+" draws");for(int i=0;i<dd.Length;i++){Eq(r.Draws[i].Before,dd[i][1].GetInt32(),tag+" draw before");Eq(r.Draws[i].After,dd[i][2].GetInt32(),tag+" draw after");}draws+=dd.Length;
            foreach(var (minus,yes,may,actual) in new[]{(-3,r.Fired3,r.Maybe3,A(z,"sites3")),(-2,r.Fired2,r.Maybe2,A(z,"sites2"))}){Eq(yes.All(k=>!program.DueTraceSite(minus,k)||actual.Contains(k)),true,tag+" definite sites "+L(yes.Where(k=>program.DueTraceSite(minus,k)).Except(actual)));Eq(actual.All(k=>yes.Contains(k)||may.Contains(k)),true,tag+" absent sites "+L(actual.Except(yes).Except(may)));}
            var late=A(z,"sites1");Eq(b.Writes.All(late.Contains),true,tag+" late sites");Eq(late.All(k=>b.Writes.Contains(k)||maybe.Contains(k)),true,tag+" late compare");Eq(b.Seed,N(entry,"rng"),tag+" actual body input");Bank(b,entry,tag+" positive input");Eq(r.Power,N(entry,"power"),tag+" positive power");
            Eq(Enumerable.Range(0,60).Where(i=>!b.Vars[i].HasValue).All(i=>a?i is 1 or 36 or 37:i is 3 or 4 or 36 or 37),true,tag+" bounded unknown ints "+L(Enumerable.Range(0,60).Where(i=>!b.Vars[i].HasValue)));
            Eq(Enumerable.Range(0,40).Where(i=>!b.Floats[i].HasValue).All(i=>a&&(i==(ex.Outcome==1?13:10))),true,tag+" bounded unknown floats "+L(Enumerable.Range(0,40).Where(i=>!b.Floats[i].HasValue)));
            if(a)
            {
                ap=r.Power!.Value;attackInput=b;Eq(attack.Once.Contains(ex.Outcome==1?5:4),true,tag+" no repeat persistent writer");
                var ext=new SourceCrouchAttackExternal(b.Seed,new SourceOpeningBank(b.Vars.Select(v=>v??0).ToArray(),b.Floats.Select(v=>v??0).ToArray()),0,2,"I",false,ex.ContactAge,ex.Outcome==1?ex.ContactAge:0,ex.Outcome==2?ex.ContactAge:0,0);
                preview=clock.Step(attack,ext);Eq(preview.Body.PositionDelta,0f,tag+" fixed attack anchor");Eq(preview.Body.Fired.All(k=>k is not(4 or 5)),true,tag+" no masked body consumer");Eq(preview.Body.RngDraws.Length,0,tag+" actual attack positive draws");seed=preview.Body.Seed;attackEnd=new(preview.Body.Bank.Vars.Select((v,i)=>b.Vars[i].HasValue?(int?)v:null).ToArray(),preview.Body.Bank.Floats.Select((v,i)=>b.Floats[i].HasValue?(float?)v:null).ToArray(),[],seed);
                av=AttackEnd(preview,cur.AttackX);if(preview.Attack==null)av=av with{Prev=attack.State};
                avSeen=av with{AnimTime=preview.Attack!=null?body.AnimTime(attack.Anim,attack.Air):-postureProgram.AnimationDurations(av.Anim).Sum()};
                Bank(attackEnd,z.GetProperty("stages").GetProperty("end"),tag+" attack body end");
            }
            else
            {
                rp=r.Power!.Value;seed=b.Seed;SourceCrouchPeerStep ps;
                if(q!=null)
                {
                    receiveInput=ReleaseFacts(rf!,b);receivePreview=chain.Step(rx!,receiveInput);
                    var h=receivePreview.Release?.Handoff??throw new Exception("No exact return body handoff");Eq(h.State,prepared!=null?20:11,tag+" returned state");
                    var mf=MotionFacts(commands,b);ps=motion.StepPaidReturn(Prepared(h.State,h.Anim,h.Air,h.Facing,h.Type,h.X,h.Vx,mf.Back>0),140,mf);peer=ps.Next;peerPrev=140;
                }
                else {var mf=MotionFacts(commands,b);ps=motion.Step(peer!,mf);peer=ps.Next;}
                pv=MotionView(peer!,peerPrev);pvSeen=MotionView(ps.Collision,peerPrev);receiverEnd=b;
                Bank(b,z.GetProperty("stages").GetProperty("end"),tag+" actual positive bank");
            }
            Eq(z.GetProperty("bodyDraws").GetArrayLength(),0,tag+" idle positive no RNG");
            Observe(a?avSeen:pvSeen,z.GetProperty("stages").GetProperty("action"),tag+" action phase");Observe(a?av:pv,z.GetProperty("stages").GetProperty("end"),tag+" end");
            roots++;
        }
        var ai=attackInput!;return new(route,ex.Tick,new(ai.Seed,new SourceOpeningBank(ai.Vars.Select(v=>v??0).ToArray(),ai.Floats.Select(v=>v??0).ToArray()),0,2),ai.Vars.Select(v=>v.HasValue).ToArray(),ai.Floats.Select(v=>v.HasValue).ToArray(),preview!,receiveInput,receivePreview,peer,peerPrev,attackEnd!,receiverEnd!,seed,ap,rp);
    }
    public void Verify(Handoff h,SourceCrouchExchangeStep step)
    {
        var prev=current[h.Route];Eq(step.Contact?.Paid,null,"no second payment");Eq(JsonSerializer.Serialize(h.Preview),JsonSerializer.Serialize(step.Attack),"actual attack equals ordered preview");Eq(JsonSerializer.Serialize(h.ReceiverPreview),JsonSerializer.Serialize(step.Receiver),"actual release chain equals ordered preview");
        var obs=rows[h.Route][h.Tick].GetProperty("roots").EnumerateArray().ToArray();Eq(N(obs[^1].GetProperty("stages").GetProperty("end"),"rng"),h.Seed,"physical execution global end seed");
        var a=obs.Single(z=>N(z,"seat")==h.Route[0]-'0');var b=obs.Single(z=>N(z,"seat")!=h.Route[0]-'0');
        Eq(N(a.GetProperty("stages").GetProperty("end"),"power"),h.AttackerPower,"attack end power");Eq(N(b.GetProperty("stages").GetProperty("end"),"power"),h.ReceiverPower,"receiver end power");
        if(h.Preview.Attack==null)endings++;
        current[h.Route]=new(new(h.Tick,h.Seed,h.AttackerEnd,h.ReceiverEnd,prev.Root.Paid,h.AttackerPower,h.ReceiverPower,prev.Root.MeterUpperBound,0),h.Motion,h.Previous,prev.HitX);ticks++;
    }
    public void Finish(){Eq(ticks,44,"all actual returned idle updates");Eq(roots,88,"all ordered roots");Eq(draws,264,"negative draws");Eq(restores,88,"restored roots");Eq(refuses,440,"malformed contexts refused");Eq(mutants,88,"seed mutations");Eq(releases,10,"actual return destinations");Eq(endings,10,"all actual attacker returns");Console.WriteLine($"Q242 IDLE PASS: {ticks} updates, {roots} roots/{restores} restores, {draws} draws, {releases} H-to-I handoffs, {endings} attacker returns, {checks} checks; {refuses} refusals, {mutants} mutations.");}
}
