using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

// For the ten remaining frozen attacker updates, carry both root banks and
// the globally ordered RNG from first due to actual positive actor bodies.
public sealed class FrozenRootGate
{
    public sealed record Frontier(int Tick,int Seed,SourceCrouchRootBankChain.QuietCarry Attacker,SourceCrouchRootBankChain.QuietCarry Receiver,SourceCrouchPaid Paid,int AttackerPower,int ReceiverPower,float MeterUpperBound,int PersistentTargetHitId);
    private readonly Dictionary<string,Dictionary<int,JsonElement>> rows;
    private readonly Dictionary<string,Frontier> current=new();
    private readonly SourceCrouchRootBankChain program;
    private readonly RecoveryAbsenceProof? absence;
    private readonly SourceGroundNormalBodyProgram body;
    private int ticks,roots,draws,checks,restores,refuses,mutants,targetMutants;
    public sealed record Handoff(string Route,int Tick,SourceCrouchExchangeAttackFacts Attack,bool[] Known,bool[] FloatKnown,SourceCrouchRootBankChain.QuietCarry Receiver,int FinalSeed,int AttackerPower,int ReceiverPower);
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    private static int[] A(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    private static uint[] U(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
    private static string L<T>(IEnumerable<T>x)=>string.Join(',',x);
    private static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    private void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
    private void Refuse(Action act,string why){try{act();}catch(ArgumentException){refuses++;return;}throw new Exception(why+" unexpectedly admitted");}
    private void Bank(SourceCrouchRootBankChain.QuietCarry b,JsonElement oracle,string id)
    {var vi=A(oracle,"var");var vf=U(oracle,"fvarBits");for(int i=0;i<60;i++)if(b.Vars[i] is int v)Eq(v,vi[i],id+" var"+i);for(int i=0;i<40;i++)if(b.Floats[i] is float v)Eq(Bits(v),vf[i],id+" float"+i);}
    private SourceCrouchRootBankChain.QuietCarry Body(SourceGroundNormalResult a,bool[] known,int seed,string id,bool[]? floats=null)
    {Eq(a.Seed,seed,id+" no frozen body RNG");Eq(a.RngDraws.Length,0,id+" no frozen positive draw");return new(a.Bank.Vars.Select((v,i)=>known[i]?(int?)v:null).ToArray(),a.Bank.Floats.Select((v,i)=>floats==null||floats[i]?(float?)v:null).ToArray(),[],a.Seed);}
    public FrozenRootGate(string path,SourceCrouchRootBankChain p,SourceGroundNormalBodyProgram b,RecoveryAbsenceProof? absence=null)
    {
        this.absence=absence;program=p;body=b;var raw=File.ReadAllBytes(path);Eq(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(),"f0c492bf6dc4d79f15457d9448a9b547479ed20f2dacc6db80d0ad4ec23b21e2","exact frozen projection");
        using var d=JsonDocument.Parse(raw);Eq(N(d.RootElement,"rounds"),2,"independent captures");rows=d.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.GetProperty("ticks").EnumerateArray().ToDictionary(t=>N(t,"tick"),t=>t.Clone()));Eq(rows.Count,24,"actual contact routes");
    }
    public void Begin(string route,DueRootHandoff due,SourceCrouchExchangeStep step)
    {
        route=route.Replace(".log.gz","");var next=step.Next??throw new Exception("No due continuation");var a=step.Attack??throw new Exception("No due body");
        Eq(next.Pause,10,route+" first due freeze consumed");Eq(next.Receiver?.Shake?.Time,1,route+" first actual receiver body executed");
        var ab=Body(a.Body,due.Known,due.Attack.Seed,route+" due");
        Eq(ab.Floats[10].HasValue&&ab.Floats[13].HasValue,true,route+" fully known first-due meter");var bound=Math.Max(0f,Math.Max(ab.Floats[10]!.Value,ab.Floats[13]!.Value));
        Eq(bound<10400,true,route+" first-due stun/guard meter below special threshold");
        int targetHitId=step.Contact?.ActiveBefore?.Id??next.Ledger.Active?.Id??throw new Exception("No actual paid source HitDef ID");
        Eq(targetHitId is 10 or 20,true,route+" persistent source target HitDef ID");
        current.Add(route,new(next.Tick-1,due.Receiver.Seed,ab,due.Receiver,due.Paid,due.Paid.AttackerPower,due.Paid.ReceiverPower,bound,targetHitId));
    }
    public Handoff Step(string route,SourceCrouchApproachExchangeCursor cursor)
    {
        route=route.Replace(".log.gz","");var ex=cursor.Exchange;var prev=current[route];var row=rows[route][ex.Tick];var attack=ex.Attack??throw new Exception("No frozen attack");var rx=ex.Receiver??throw new Exception("No paid receiver");var sh=rx.Shake??throw new Exception("Receiver left shake while attacker frozen");
        string at=route+":"+ex.Tick;Eq(prev.Tick+1,ex.Tick,at+" continuous computed frontier");Eq(ex.Pause,11-sh.Time,at+" actual shared pause clock");Eq(ex.Ledger.Paid,true,at+" payment already committed");Eq(ex.Ledger.Pending,null,at+" no replacement hit");Eq(rx.Life,prev.Paid.ReceiverLife,at+" actual paid receiver life");Eq(ex.Ledger.ActiveTarget,ex.Ledger.ReceiverId,at+" persistent actual target identity");
        var rootsObs=row.GetProperty("roots").EnumerateArray().ToArray();int seed=prev.Seed;SourceCrouchRootBankChain.QuietCarry? ab=null,rb=null;int ap=-1,rp=-1;
        foreach(var z in rootsObs){
            int seat=N(z,"seat");bool a=seat==route[0]-'0';var n=z.GetProperty("pre");var peer=z.GetProperty("peer");var prior=z.GetProperty("prior");var pre1=z.GetProperty("stages").GetProperty("pre-1");var entry=z.GetProperty("stages").GetProperty("body");var old=a?prev.Attacker:prev.Receiver;string id=at+":"+seat;
            Eq(seed,N(n,"rng"),id+" carried global seed");Bank(old,prior,id+" previous actual body");
            int state=a?attack.State:sh.State,time=a?attack.Time:sh.Time,anim=a?attack.Anim:sh.Anim,face=a?attack.Facing:sh.Facing;string type=a?"C":sh.Type,move=a?attack.Move:sh.Move;
            int ps=a?sh.State:attack.State,pt=a?sh.Time:attack.Time;string ptype=a?sh.Type:"C",pm=a?sh.Move:attack.Move;
            Eq(state,N(n,"state"),id+" state");Eq(time,N(n,"time"),id+" time");Eq(anim,N(n,"anim"),id+" anim");Eq(face,N(n,"face"),id+" face");Eq(type,S(n,"typeText"),id+" type");Eq(move,S(n,"moveText"),id+" movetype");Eq(B(n,"ctrl"),false,id+" control");
            Eq(ps,N(peer,"state"),id+" peer state");Eq(pt,N(peer,"time"),id+" peer time");Eq(ptype,S(peer,"typeText"),id+" peer type");Eq(pm,S(peer,"moveText"),id+" peer move");Eq(B(peer,"ctrl"),false,id+" peer control");
            int life=a?prev.Paid.AttackerLife:rx.Life,power=a?prev.AttackerPower:prev.ReceiverPower,pl=a?rx.Life:prev.Paid.AttackerLife;Eq(life,N(n,"life"),id+" paid life carry");Eq(power,N(n,"power"),id+" derived previous power");Eq(pl,N(peer,"life"),id+" peer paid life");
            Eq(a,B(n,"frozen"),id+" scheduler");Eq(a?ex.Pause:0,N(n,"hitPause"),id+" pause");Eq(a?ex.ContactAge:0,N(n,"contact"),id+" contact latch");Eq(a&&ex.Outcome==1?ex.ContactAge:0,N(n,"hit"),id+" hit latch");Eq(a&&ex.Outcome==2?ex.ContactAge:0,N(n,"blocked"),id+" guard latch");
            float x=a?cursor.AttackX:rx.X,px=a?rx.X:cursor.AttackX;var v=U(n,"xyvvBits");var pv=U(peer,"xyvvBits");Eq(Bits(x),v[0],id+" position");Eq(Bits(px),pv[0],id+" peer position");Eq(v[1],0u,id+" shake y");Eq(pv[1],0u,id+" peer shake y");
            var f=new SourceCrouchRootBankFacts(state,N(n,"prev"),time,anim,a?body.AnimTime(attack.Anim,attack.Air):N(n,"animTime"),type,move,false,face,x,0,BitConverter.UInt32BitsToSingle(v[2]),BitConverter.UInt32BitsToSingle(v[3]),life,power,seed,old.Vars.Select(v=>v??0).ToArray(),old.Floats.Select(v=>v??0).ToArray(),ps,pt,ptype,pm,false,pl,px,0,BitConverter.UInt32BitsToSingle(pv[3]),pre1.GetProperty("names").EnumerateArray().Select(x=>x.GetString()!).ToArray(),old.Vars.Select(v=>v.HasValue).ToArray(),old.Floats.Select(v=>v.HasValue).ToArray());
            var ctx=new SourceCrouchDueContactContext(a,a?ex.Pause:0,a?ex.ContactAge:0,a&&ex.Outcome==1?ex.ContactAge:0,a&&ex.Outcome==2?ex.ContactAge:0,a?1:0,ex.Ledger.Active?.Id??throw new Exception("No active source HitDef"),0,a?0:rx.HitX,a?rx.HitX:0,a?0:sh.Shake,a?prev.MeterUpperBound:null);bool recZero=!a&&absence?.Covers(route,ex.Tick,seat)==true;
            if(recZero){Eq(old.Vars[4],0,id+" proven receiver prior recovery latch");ctx=ctx with{RecoveryHelperZero=true};}

            if(a)Eq(f.AnimTime,N(n,"animTime"),id+" authored attack clock");Eq(N(prior,"pendingDamage"),0,id+" contact debt consumed");Eq(Bits(ctx.OwnHitX),Bits(prior.GetProperty("hitX").GetSingle()),id+" carried hit velocity");Eq(N(prior,"shake"),ctx.OwnHitShake,id+" actual pre-shake clock");
            Eq(A(z,"sites1").Contains(95),false,id+" explicit detector no-copy");
            var (r,carry,maybe)=program.ExecuteFrozenContinuation(f,ctx,ex.Pause,true);
            Refuse(()=>program.ExecuteFrozenContinuation(f,ctx,ex.Pause,false),id+" no detector admission");
            Refuse(()=>program.ExecuteFrozenContinuation(f,ctx,0,true),id+" outside freeze");
            Refuse(()=>program.ExecuteFrozenContinuation(f,ctx with{OwnDamage=1},ex.Pause,true),id+" new contact debt");
            Refuse(()=>program.ExecuteFrozenContinuation(f,ctx,ex.Pause==1?2:ex.Pause-1,true),id+" stale joint clock");
            var mutated=program.ExecuteFrozenContinuation(f with{Seed=f.Seed==int.MaxValue-1?f.Seed-1:f.Seed+1},ctx,ex.Pause,true);Eq(mutated.Carry.Seed!=carry.Seed,true,id+" changed global seed detected");mutants++;
            if(a&&sh.State==5070&&sh.Time==1){
                Eq(ctx.TargetHitId,20,id+" authored sweep target id");Eq(r.Vars[13],1,id+" trigger assignment produced source sweep latch");
                var wrongTarget=program.ExecuteFrozenContinuation(f,ctx with{TargetHitId=0},ex.Pause,true);
                Eq(wrongTarget.Carry.Vars[13]!=carry.Vars[13],true,id+" replacing actual target id detected");targetMutants++;
            }

            var restored=program.ExecuteFrozenContinuation(JsonSerializer.Deserialize<SourceCrouchRootBankFacts>(JsonSerializer.Serialize(f))!,JsonSerializer.Deserialize<SourceCrouchDueContactContext>(JsonSerializer.Serialize(ctx))!,ex.Pause,true);Eq(JsonSerializer.Serialize((r,carry,maybe),new JsonSerializerOptions{IncludeFields=true}),JsonSerializer.Serialize(restored,new JsonSerializerOptions{IncludeFields=true}),id+" root restore");restores++;
            Eq(r.Seed,N(pre1,"rng"),id+" negative seed");Bank(new(r.Vars,r.Floats,[],r.Seed),pre1,id+" derived negative bank");Eq(r.Power,N(pre1,"power"),id+" computed power reset");Eq(life,N(pre1,"life"),id+" no additional damage during negative roots");if(r.Life.HasValue)Eq(r.Life.Value,life,id+" computed known life");
            var dd=z.GetProperty("draws").EnumerateArray().ToArray();Eq(r.Draws.Length,dd.Length,id+" draws");for(int i=0;i<dd.Length;i++){Eq(r.Draws[i].Before,dd[i][1].GetInt32(),id+" seed before");Eq(r.Draws[i].After,dd[i][2].GetInt32(),id+" seed after");}draws+=dd.Length;
            var late=A(z,"sites1");Eq(carry.Writes.All(late.Contains),true,id+" definite late sites");Eq(late.All(k=>carry.Writes.Contains(k)||maybe.Contains(k)),true,id+" observed late sites");
            Eq(carry.Seed,N(entry,"rng"),id+" actual body seed");Bank(carry,entry,id+" derived body input");Eq(r.Power,N(entry,"power"),id+" actual positive power");string im=L(Enumerable.Range(0,60).Where(i=>!carry.Vars[i].HasValue));
            Eq(a?im is "1,36,37" or "36,37":im==(state is 150 or 152?recZero?"3,36,37":"3,4,36,37":recZero?"36,37":"4,36,37"),true,id+" bounded unresolved integer mask="+im);if(recZero)Eq(carry.Vars[4],0,id+" derived receiver recovery latch");
            string fm=L(Enumerable.Range(0,40).Where(i=>!carry.Floats[i].HasValue));
            Eq(a?fm==(ex.Outcome==1?"13":"10"):fm=="",true,id+" explicit helper40000-dependent float mask="+fm);
            if(a){Eq(attack.Once.Contains(ex.Outcome==1?5:4),true,id+" first-due persistent float writer already consumed");Eq(carry.Floats[15].HasValue,true,id+" opposite frozen guard operand known");}
            foreach(var (minus,yes,maybeSites,actual) in new[]{(-3,r.Fired3,r.Maybe3,A(z,"sites3")),(-2,r.Fired2,r.Maybe2,A(z,"sites2"))}){Eq(yes.All(k=>!program.DueTraceSite(minus,k)||actual.Contains(k)),true,id+" definite sites additional="+L(yes.Where(k=>program.DueTraceSite(minus,k)).Except(actual)));Eq(actual.All(k=>yes.Contains(k)||maybeSites.Contains(k)),true,id+" missing sites="+L(actual.Except(yes).Except(maybeSites)));}
            seed=carry.Seed;if(a){ab=carry;ap=r.Power!.Value;}else{rb=carry;rp=r.Power!.Value;}roots++;
        }
        var aa=ab??throw new Exception("No attacker bank");var rr=rb??throw new Exception("No receiver bank");return new(route,ex.Tick,new(aa.Seed,new SourceOpeningBank(aa.Vars.Select(v=>v??0).ToArray(),aa.Floats.Select(v=>v??0).ToArray()),0,2),aa.Vars.Select(v=>v.HasValue).ToArray(),aa.Floats.Select(v=>v.HasValue).ToArray(),rr,seed,ap,rp);
    }
    public SourceCrouchChainFacts LinkReceiver(Handoff h,SourceCrouchChainFacts old)
    {var r=h.Receiver;Eq(r.Vars[1].HasValue,true,"known receiver shake selector");Eq(r.Vars[1]!.Value,old.Var1,"receiver selector actual");return old with{Seed=r.Seed,Var1=r.Vars[1]!.Value,Var59=r.Vars[59]??old.Var59,Var55=r.Vars[55]??old.Var55,Var4=r.Vars[4]??old.Var4};}
    public void Verify(Handoff h,SourceCrouchExchangeStep step)
    {
        var prev=current[h.Route];var next=step.Next??throw new Exception("Missing frozen successor");var a=step.Attack??throw new Exception("Missing frozen body");var rr=step.Receiver??throw new Exception("Missing receiver body");
        Eq(step.Contact?.Paid,null,"no second frozen payment");Eq(rr.Shake!=null,true,"actual receiver shake body");var obs=rows[h.Route][h.Tick].GetProperty("roots").EnumerateArray().ToArray();
        Eq(a.Body.Fired.Length,0,"already-latched frozen positive body does not consume masked floats");var ab=Body(a.Body,h.Known,h.Attack.Seed,h.Route+":"+h.Tick,h.FloatKnown);Bank(ab,obs[0].GetProperty("stages").GetProperty("end"),"frozen positive attacker actual output");Bank(h.Receiver,obs[1].GetProperty("stages").GetProperty("end"),"receiver shake has no bank body mutation");
        Eq(h.FinalSeed,N(obs[1].GetProperty("stages").GetProperty("end"),"rng"),"global end seed");Eq(h.AttackerPower,N(obs[0].GetProperty("stages").GetProperty("end"),"power"),"computed attacker end power");Eq(h.ReceiverPower,N(obs[1].GetProperty("stages").GetProperty("end"),"power"),"computed receiver end power");
        Eq(next.Tick,h.Tick+1,"actual successor time");current[h.Route]=new(h.Tick,h.FinalSeed,ab,h.Receiver,prev.Paid,h.AttackerPower,h.ReceiverPower,prev.MeterUpperBound,prev.PersistentTargetHitId);ticks++;
    }
    public Frontier Export(string route,int nextTick){route=route.Replace(".log.gz","");var f=current[route];if(f.Tick+1!=nextTick)throw new ArgumentException("Frozen frontier is not at actual thaw");return f;}
    public void Finish(){Eq(ticks,240,"remaining frozen exchanges");Eq(roots,480,"remaining frozen roots");Eq(draws,720,"receiver draws");Eq(restores,480,"restores");Eq(current.Count,24,"complete frozen routes");Eq(refuses,1920,"malformed continuation admissions");Eq(mutants,480,"changed seed mutants");Eq(targetMutants,4,"actual sweep target ID mutants");Console.WriteLine($"Q236 FROZEN PASS: {ticks} actual joint updates, {roots} roots/{restores} restores, {draws} draws, {checks} checks; {refuses} rejections, {mutants} seed mutations, {targetMutants} target-ID mutations.");}
}
