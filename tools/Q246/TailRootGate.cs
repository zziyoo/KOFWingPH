using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

// Receiver-only timeline after the authored normal actually returns.
// The former attacker stays in its real source-authored crouch, advances
// beside the receiver, and does not acquire a new attack admission.
public sealed class TailRootGate
{
    record View(int State,int Prev,int Time,int Anim,int AnimTime,int Facing,string Type,string Move,bool Ctrl,float X,float Y,float Vx,float Vy,int HitTime);
    record Carry(FrozenRootGate.Frontier Root,SourceAuthoredPostureCursor Attack,int AttackPrev,float AttackX,float HitX,float HitY,bool HasTarget,int ReceiverId);
    private readonly Dictionary<string,Dictionary<int,JsonElement>> rows;
    private readonly Dictionary<string,Carry> current=new();
    private readonly RecoveryRootGate recovery;
    private readonly RecoveryAbsenceProof absence;
    private readonly StaticEdgeBoundProof edges;
    private readonly SourceCrouchRootBankChain program;
    private readonly SourceCrouchReceiverSequence chain;
    private readonly SourceAuthoredPostureHost posture;
    private readonly SourceCrouchPeerApproach neutral;
    private readonly SourceCrouchGroundRecovery ground;
    private readonly SourceCrouchGuardRelease release;
    private readonly SourceCrouchTripFlight flight;
    private readonly SourceCrouchTripBounce bounce;
    private readonly SourceCrouchTripDown down;
    private int ticks,roots,draws,bodyDraws,restores,checks,refuses,mutants,begin,ends;
    public sealed record Handoff(string Route,int Tick,SourceCrouchChainFacts ReceiverInput,SourceCrouchChainStep Preview,SourceAuthoredPostureCursor Attack,SourceCrouchRootBankChain.QuietCarry AttackerBank,SourceCrouchRootBankChain.QuietCarry ReceiverBank,int Seed,int AttackerPower,int ReceiverPower,bool HasTarget);
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();static int[] A(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetInt32()).ToArray();static uint[] U(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetUInt32()).ToArray();
    static string L<T>(IEnumerable<T> x)=>string.Join(',',x);static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
    void Refuse(Action a,string why){try{a();}catch(ArgumentException){refuses++;return;}throw new Exception(why+" unexpectedly admitted");}
    void Bank(SourceCrouchRootBankChain.QuietCarry b,JsonElement obs,string id){var v=A(obs,"var");var f=U(obs,"fvarBits");for(int i=0;i<60;i++)if(b.Vars[i] is int n)Eq(n,v[i],id+" i"+i);for(int i=0;i<40;i++)if(b.Floats[i] is float x)Eq(Bits(x),f[i],id+" f"+i);}
    static string[] Names(JsonElement o)=>o.GetProperty("stages").GetProperty("pre-1").GetProperty("names").EnumerateArray().Select(x=>x.GetString()!).ToArray();
    static int V(SourceCrouchRootBankChain.QuietCarry b,int i)=>b.Vars[i]??throw new Exception("Unowned positive operand var"+i);
    public TailRootGate(string path,RecoveryRootGate recovery,RecoveryAbsenceProof absence,StaticEdgeBoundProof edges,SourceCrouchRootBankChain program,SourceCrouchReceiverSequence chain,SourceAuthoredPostureBodyProgram posture,byte[] opening,SourceCrouchGroundRecovery ground,SourceCrouchGuardRelease release,SourceCrouchTripFlight flight,SourceCrouchTripBounce bounce,SourceCrouchTripDown down)
    {
        this.recovery=recovery;this.absence=absence;this.edges=edges;this.program=program;this.chain=chain;this.posture=new(posture);neutral=SourceCrouchPeerApproach.ParsePaidReturn(opening);this.ground=ground;this.release=release;this.flight=flight;this.bounce=bounce;this.down=down;
        byte[] raw=File.ReadAllBytes(path);Eq(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(),"a2c316f2f352ba60851c95c9d4a55f14799c22eedd9ddeb8af574fac2167a938","exact native receiver tail");
        using var d=JsonDocument.Parse(raw);Eq(N(d.RootElement,"rounds"),2,"independent captures");rows=d.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(c=>S(c,"route"),c=>c.GetProperty("ticks").EnumerateArray().ToDictionary(t=>N(t,"tick"),t=>t.Clone()));Eq(rows.Count,14,"actual tail routes");
    }
    public bool Applies(string route,int tick)=>rows.TryGetValue(route.Replace(".log.gz",""),out var r)&&r.ContainsKey(tick);
    public void Begin(RecoveryRootGate.Handoff h,SourceCrouchExchangeStep step,int previousAttack,float x)
    {
        if(!Applies(h.Route,h.Tick+1))return;
        var p=step.Attack?.Posture??throw new Exception("No real returned attacker posture");Eq(step.Attack!.Attack,null,"actual normal returned");var next=step.Next??throw new Exception("Missing live receiver");var rx=next.Receiver??throw new Exception("No receiver tail");var f=recovery.Export(h.Route,h.Tick+1);Eq(f.Receiver.Vars[4],0,"computed no-recovery latch from first due");
        var hold=RView(rx).Move=="H";current.Add(h.Route,new(f,p,previousAttack,x,rx.HitX,rx.HitY,hold,next.Ledger.ReceiverId));begin++;
    }
    View AView(SourceAuthoredPostureCursor a,int prev,float x){var f=a.Frame??throw new Exception("No source crouch frame");return new(f.State,prev,f.Time,f.Animation,f.AnimTime,a.Facing,f.StateType,"I",f.Control,x,0,BitConverter.UInt32BitsToSingle(f.VelocityX),0,-1);}
    View RView(SourceCrouchChainCursor r)
    {
        if(r.Ground is {} g)return new(5001,5000,g.Time,g.Anim,ground.AnimTime(g.Anim,g.Air),g.Facing,"S","H",false,g.X,0,g.Vx,0,g.HitTime);
        if(r.Release is {} q)return new(q.State,q.Prev,q.Time,q.Anim,release.AnimTime(q),q.Facing,q.Type,q.Move,q.Control,q.X,q.Y,q.Vx,q.Vy,-1);
        if(r.Flight is {} f)return new(5071,5070,f.Time,5070,f.Air+1,f.Facing,"A","H",false,f.X,f.Y,f.Vx,f.Vy,f.HitTime);
        if(r.Bounce is {} b)return new(b.State,b.State==5100?5071:5100,b.Time,b.Anim,bounce.AnimTime(b),b.Facing,"L","H",false,b.X,b.Y,b.Vx,b.Vy,-1);
        if(r.Down is {} d)return new(d.State,d.Prev,d.Time,d.Anim,down.AnimTime(d),d.Facing,"L",d.Move,d.Control,d.X,d.Y,d.Vx,d.Vy,-1);
        throw new Exception("Outside actual receiver-only source phases");
    }
    View NeutralView(SourceCrouchPeerCursor p,int prev)=>new(p.State,prev,p.Time,p.Anim,neutral.ReturnAnimTime(p),p.Facing,p.Type,"I",p.Control,p.X,p.Y,p.Vx,p.Vy,-1);
    void Observe(View v,JsonElement n,string id,bool own=true,bool air=true)
    {
        Eq(v.State,N(n,"state"),id+" state");Eq(v.Time,N(n,"time"),id+" time");Eq(v.Anim,N(n,"anim"),id+" anim");if(air)Eq(v.AnimTime,N(n,"animTime"),id+" animtime");Eq(v.Facing,N(n,"face"),id+" facing");Eq(v.Type,S(n,"typeText"),id+" type");Eq(v.Move,S(n,"moveText"),id+" move");Eq(v.Ctrl,B(n,"ctrl"),id+" ctrl");
        if(own)Eq(v.Prev,N(n,"prev"),id+" previous");var xy=U(n,"xyvvBits");Eq(Bits(v.X),xy[0],id+" x");Eq(Bits(v.Y),xy[1],id+" y");Eq(Bits(v.Vx),xy[2],id+" vx");Eq(Bits(v.Vy),xy[3],id+" vy");
    }
    SourceCrouchChainFacts ReceiverFacts(SourceCrouchChainFacts old,SourceCrouchRootBankChain.QuietCarry b)
    {
        Eq(V(b,4),0,"actual source recovery latch absent");
        var rel=old.Release;if(rel!=null){Eq(rel.Var59,V(b,59),"actual release selector");Eq(rel.Var55,V(b,55),"actual release option");rel=rel with{Var59=V(b,59),Var55=V(b,55)};}
        return old with{Seed=b.Seed,Var59=V(b,59),Var55=V(b,55),Var4=V(b,4),Release=rel};
    }
    SourceCrouchPeerFacts MotionFacts(string[] n,SourceCrouchRootBankChain.QuietCarry b)=>new(n.Contains("holddown")?1:0,n.Contains("holdback")?1:0,n.Contains("holdfwd")?1:0,0,V(b,59),V(b,55),V(b,10),V(b,57),2);
    SourceCrouchPeerCursor Prepared(int state,int anim,int air,int facing,string type,float x,float vx,bool back)=>new(state,0,anim,air,0,facing,type,type,true,back,false,x,0,vx,0);
    public Handoff Step(string route,SourceCrouchApproachExchangeCursor cur,SourceCrouchChainFacts raw)
    {
        route=route.Replace(".log.gz","");var ex=cur.Exchange;var old=current[route];var p=old.Root;int at=ex.Tick,seat=route[0]-'0';string tag=route+":"+at;var rx=ex.Receiver??throw new Exception("No actual receiver tail");
        Eq(ex.Attack,null,tag+" attack ended");Eq(ex.Pause,0,tag+" no pause");Eq(p.Tick+1,at,tag+" contiguous prior source roots");Eq(ex.Ledger.Paid,true,tag+" previous paid");Eq(ex.Ledger.Pending,null,tag+" no new debt");Eq(absence.Covers(route,at,1-seat),true,tag+" passive human recovery proof");
        int seed=p.Seed,ap=-1,rp=-1;SourceCrouchRootBankChain.QuietCarry? ab=null,rb=null;SourceCrouchChainFacts? rf=null;SourceCrouchChainStep? rstep=null;SourceAuthoredPostureCursor ac=old.Attack;
        var av=AView(ac,old.AttackPrev,old.AttackX);var rv=RView(rx);var avSeen=av;var rvSeen=rv;bool recAdvanced=false,attackAdvanced=false;
        if(rx.Release is {} q&&q.Type=="S")
        {
            var prepare=release.Step(q,ReceiverFacts(raw,p.Receiver).Release!);Eq(prepare.Phase,"prepare",tag+" actual stand-back prepare");Eq(prepare.Handoff!.State,20,tag+" walk prepare");rv=rv with{State=20,Prev=140,Time=0};rvSeen=rv;
        }
        Eq(old.HasTarget,rv.Move=="H",tag+" H-based root target relation");
        var ar=new SourceOrderedActor(ex.Ledger.AttackerId,seat,0,0,-1,SourceOrderedActorQueue.Idle,true);var br=new SourceOrderedActor(ex.Ledger.ReceiverId,1-seat,0,0,-1,rv.Move=="H"?SourceOrderedActorQueue.Hurt:SourceOrderedActorQueue.Idle,true);
        var obs=rows[route][at].GetProperty("roots").EnumerateArray().ToArray();
        Eq(L(new[]{ar,br}.OrderByDescending(SourceOrderedActorQueue.Priority).ThenBy(a=>a.Id).Select(a=>a.Seat)),L(obs.Select(z=>N(z,"seat"))),tag+" actual priority/seat order");
        foreach(var z in obs)
        {
            bool a=N(z,"seat")==seat;var n=z.GetProperty("pre");var pr=z.GetProperty("prior");var pre1=z.GetProperty("stages").GetProperty("pre-1");var entry=z.GetProperty("stages").GetProperty("body");var last=z.GetProperty("stages").GetProperty("end");
            var self=a?av:rv;var peer=a?rvSeen:avSeen;string id=tag+":"+N(z,"seat");Observe(self,n,id);Observe(peer,z.GetProperty("peer"),id+" peer",false,a?!recAdvanced:!attackAdvanced);
            var prior=a?p.Attacker:p.Receiver;Bank(prior,pr,id+" prior");Eq(seed,N(n,"rng"),id+" carried seed");
            int life=a?p.Paid.AttackerLife:p.Paid.ReceiverLife,power=a?p.AttackerPower:p.ReceiverPower,pl=a?p.Paid.ReceiverLife:p.Paid.AttackerLife;
            Eq(N(n,"life"),life,id+" life");Eq(N(n,"power"),power,id+" power");Eq(N(z.GetProperty("peer"),"life"),pl,id+" peer life");
            Eq(N(n,"contact"),0,id+" retired attack contact age");Eq(N(n,"hit"),0,id+" no move hit");Eq(N(n,"blocked"),0,id+" no move guard");Eq(B(n,"frozen"),false,id+" no freeze");Eq(N(n,"hitPause"),0,id+" no pause");
            bool target=a&&old.HasTarget;if(a)Eq(L(A(pr,"targetIds")),target?ex.Ledger.ReceiverId.ToString(System.Globalization.CultureInfo.InvariantCulture):"",id+" carried actual target relation");
            Eq(N(pr,"pendingDamage"),0,id+" no pending damage");Eq(N(pr,"shake"),0,id+" no shake");Eq(N(pr,"hitTime"),self.HitTime,id+" carried hit timer");Eq(Bits(pr.GetProperty("hitX").GetSingle()),Bits(a?0:old.HitX),id+" stored hit velocity");
            var f=new SourceCrouchRootBankFacts(self.State,self.Prev,self.Time,self.Anim,self.AnimTime,self.Type,self.Move,self.Ctrl,self.Facing,self.X,self.Y,self.Vx,self.Vy,life,power,seed,prior.Vars.Select(v=>v??0).ToArray(),prior.Floats.Select(v=>v??0).ToArray(),peer.State,peer.Time,peer.Type,peer.Move,peer.Ctrl,pl,peer.X,peer.Y,peer.Vy,Names(z),prior.Vars.Select(v=>v.HasValue).ToArray(),prior.Floats.Select(v=>v.HasValue).ToArray());
            var ctx=new SourceCrouchDueContactContext(false,0,0,0,0,target?1:0,target?p.PersistentTargetHitId:0,0,a?0:old.HitX,a?old.HitX:0,0,a?p.MeterUpperBound:null,0,edges.Clear(peer.X),peer.HitTime,a&&rx.Ground!=null?rx.Ground.Slide:null,a&&peer.State is >=5071 and <=5120?flight.HitYAcceleration:null,!a);
            Eq(A(z,"sites1").Contains(95),false,id+" actual detector no-copy");
            (SourceCrouchRootBankReceipt r,SourceCrouchRootBankChain.QuietCarry b,int[] maybe) value;try{value=program.ExecutePaidTail(f,ctx,a,true);}catch(Exception e){throw new Exception(id+" actual paid-tail root: "+e.Message,e);}var (r,b,maybe)=value;
            Refuse(()=>program.ExecutePaidTail(f,ctx,a,false),id+" no detector boundary");Refuse(()=>program.ExecutePaidTail(f,ctx with{PeerClearEdges=false},a,true),id+" no static edge proof");Refuse(()=>program.ExecutePaidTail(f,ctx with{Pause=1},a,true),id+" no freeze");Refuse(()=>program.ExecutePaidTail(f,ctx with{OwnDamage=1},a,true),id+" no new debt");Refuse(()=>program.ExecutePaidTail(f,ctx,!a,true),id+" wrong role");Refuse(()=>program.ExecutePaidTail(f,ctx with{TargetCount=target?0:1},a,true),id+" wrong target relation");
            var bad=program.ExecutePaidTail(f with{Seed=f.Seed==int.MaxValue-1?f.Seed-1:f.Seed+1},ctx,a,true);Eq(bad.Carry.Seed!=b.Seed,true,id+" seed mutation");mutants++;
            var rs=program.ExecutePaidTail(JsonSerializer.Deserialize<SourceCrouchRootBankFacts>(JsonSerializer.Serialize(f))!,JsonSerializer.Deserialize<SourceCrouchDueContactContext>(JsonSerializer.Serialize(ctx))!,a,true);Eq(JsonSerializer.Serialize((r,b,maybe),new JsonSerializerOptions{IncludeFields=true}),JsonSerializer.Serialize(rs,new JsonSerializerOptions{IncludeFields=true}),id+" root restore");restores++;
            Eq(r.Seed,N(pre1,"rng"),id+" negative seed");Bank(new(r.Vars,r.Floats,[],r.Seed),pre1,id+" negative");Eq(r.Power,N(pre1,"power"),id+" negative power");Eq(N(pre1,"life"),life,id+" negative life");if(r.Life.HasValue)Eq(r.Life.Value,life,id+" computed life");
            var dd=z.GetProperty("draws").EnumerateArray().ToArray();Eq(dd.Length,r.Draws.Length,id+" draw count");for(int i=0;i<dd.Length;i++){Eq(r.Draws[i].Before,dd[i][1].GetInt32(),id+" draw before");Eq(r.Draws[i].After,dd[i][2].GetInt32(),id+" draw after");}draws+=dd.Length;
            var late=A(z,"sites1");Eq(b.Writes.All(late.Contains),true,id+" late sites");Eq(late.All(k=>b.Writes.Contains(k)||maybe.Contains(k)),true,id+" actual late sites");Eq(b.Seed,N(entry,"rng"),id+" positive input seed");Bank(b,entry,id+" positive input");Eq(r.Power,N(entry,"power"),id+" positive power");
            foreach(var (minus,yes,may,actual) in new[]{(-3,r.Fired3,r.Maybe3,A(z,"sites3")),(-2,r.Fired2,r.Maybe2,A(z,"sites2"))}){Eq(yes.All(k=>!program.DueTraceSite(minus,k)||actual.Contains(k)),true,id+" definite sites "+L(yes.Where(k=>program.DueTraceSite(minus,k)).Except(actual)));Eq(actual.All(k=>yes.Contains(k)||may.Contains(k)),true,id+" missing sites "+L(actual.Except(yes).Except(may)));}
            Eq(Enumerable.Range(0,60).Where(i=>!b.Vars[i].HasValue).All(i=>a?i is 1 or 36 or 37:i is 3 or 36 or 37),true,id+" explicit unknown integer mask "+L(Enumerable.Range(0,60).Where(i=>!b.Vars[i].HasValue)));
            Eq(Enumerable.Range(0,40).Where(i=>!b.Floats[i].HasValue).All(i=>a&&(i is 10 or 13)),true,id+" explicit unknown float mask "+L(Enumerable.Range(0,40).Where(i=>!b.Floats[i].HasValue)));
            seed=b.Seed;
            if(a)
            {
                ap=r.Power!.Value;ab=b;Eq(Names(z).Contains("holddown"),true,id+" actual held-down");
                ac=posture.Step(ac,true,Bits(old.AttackX),Bits(peer.X));av=AView(ac,old.AttackPrev,old.AttackX);avSeen=av;attackAdvanced=true;
            }
            else
            {
                rp=r.Power!.Value;rf=ReceiverFacts(raw,b);rstep=chain.Step(rx,rf);var recvDraws=rstep.Ground?.Draws??rstep.Guard?.Draws??[];
                var actualDraws=z.GetProperty("bodyDraws").EnumerateArray().ToArray();Eq(recvDraws.Length,actualDraws.Length,id+" receiver body draw count");for(int i=0;i<recvDraws.Length;i++){Eq(recvDraws[i].Prior,actualDraws[i][1].GetInt32(),id+" body draw before");Eq(recvDraws[i].Next,actualDraws[i][2].GetInt32(),id+" body draw after");}
                seed=rstep.Ground?.Seed??rstep.Guard?.Seed??seed;bodyDraws+=recvDraws.Length;rb=b with{Seed=seed};
                if(rstep.Next is {} next){if(next.Bounce!=null||next.Down!=null)Eq(rv.HitTime,-1,id+" hit timer expired before down chain");rv=RView(next);rvSeen=rv;}
                else
                {
                    SourceCrouchPeerCursor c;int prev;
                    var mf=MotionFacts(Names(z),b);
                    if(rstep.Ground?.TargetState==0)
                    {
                        var g=rstep.GroundBefore!;Eq(rstep.Ground.Vx,0f,id+" ground return stopped");Eq(rstep.Ground.Sites.Contains(2),false,id+" no prior animation replacement");
                        c=Prepared(0,g.Anim,g.Air,g.Facing,"S",rstep.Ground.X,0,false);prev=5001;
                    }
                    else if(rstep.Release?.Handoff is {} rel){c=Prepared(rel.State,rel.Anim,rel.Air,rel.Facing,rel.Type,rel.X,rel.Vx,mf.Back>0);prev=140;}
                    else {var d=rstep.Down?.Bodies[^1].Transfer??throw new Exception("No actual down handoff");Eq(d.State,0,id+" getup state0");Eq(d.Vx,0f,id+" standing return stopped");Eq(d.Y,0f,id+" standing floor");c=Prepared(0,d.Anim,d.Air,d.Facing,"S",d.X,0,mf.Back>0);prev=5120;}
                    SourceCrouchPeerStep step;try{step=neutral.StepPaidTailReturn(c,prev,mf);}catch(ArgumentException e){throw new ArgumentException($"{id} final prepared {c.State}/{prev}/{c.Anim}; down/back {mf.Down}/{mf.Back}, {e.Message}",e);}rv=NeutralView(step.Next,prev);rvSeen=NeutralView(step.Collision,prev);
                }
                recAdvanced=true;
            }
            if(a)Eq(z.GetProperty("bodyDraws").GetArrayLength(),0,id+" attacker posture no RNG");
            Bank(a?ab!:rb!,last,id+" actual body end");Eq(N(last,"power"),a?ap:rp,id+" body power");
            Observe(a?avSeen:rvSeen,z.GetProperty("stages").GetProperty("action"),id+" action",true,false);Observe(a?av:rv,last,id+" end");
            roots++;
        }
        return new(route,at,rf!,rstep!,ac,ab!,rb!,seed,ap,rp,rv.Move=="H");
    }
    public void Verify(Handoff h,SourceCrouchExchangeStep step)
    {
        var old=current[h.Route];Eq(step.Attack,null,"no fake attack after return");Eq(step.Contact,null,"no new attack contact");Eq(JsonSerializer.Serialize(h.Preview),JsonSerializer.Serialize(step.Receiver),"actual receiver chain equals ordered preview");
        var obs=rows[h.Route][h.Tick].GetProperty("roots").EnumerateArray().ToArray();Eq(N(obs[^1].GetProperty("stages").GetProperty("end"),"rng"),h.Seed,"physical global end seed");
        var a=obs.Single(z=>N(z,"seat")==h.Route[0]-'0');Eq(L(A(a.GetProperty("stages").GetProperty("end"),"targetIds")),h.HasTarget?old.ReceiverId.ToString(System.Globalization.CultureInfo.InvariantCulture):"","actual target relation released only at receiver I");
        if(step.Next==null)ends++;
        current[h.Route]=new(new(h.Tick,h.Seed,h.AttackerBank,h.ReceiverBank,old.Root.Paid,h.AttackerPower,h.ReceiverPower,old.Root.MeterUpperBound,old.Root.PersistentTargetHitId),h.Attack,old.AttackPrev,old.AttackX,old.HitX,old.HitY,h.HasTarget,old.ReceiverId);ticks++;
    }
    public void Finish(){Eq(ticks,242,"all actual receiver-only updates");Eq(roots,484,"all actual roots");Eq(draws,1452,"negative draws");Eq(bodyDraws,0,"positive draws");Eq(restores,484,"restored roots");Eq(refuses,2904,"admission rejects");Eq(mutants,484,"seed mutations");Eq(begin,14,"real attack handoffs");Eq(ends,14,"receiver tails returned");Eq(edges.Checks,484,"all computed peer positions checked against source bounds");Console.WriteLine($"Q246 STATIC EDGE PASS: {edges.Checks} computed peer positions, minimum conservative body-edge bound {edges.Minimum}; no new native field capture.");Console.WriteLine($"Q246 TAIL PASS: {ticks} updates, {roots} roots/{restores} restores, {draws} negative + {bodyDraws} positive draws, {begin} attack handoffs, {ends} receiver returns, {checks} checks; {refuses} rejections, {mutants} mutations.");}
}
