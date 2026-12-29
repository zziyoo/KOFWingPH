using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

// Real thaw and the final 1/3 receiver shake ticks. Attack's positive body
// must be evaluated between the two negative roots, not afterward, because
// receiver -2 sees the attack's updated time/movetype and RNG.
public sealed class ThawedRootGate
{
    private readonly Dictionary<string,Dictionary<int,JsonElement>> rows;
    private readonly Dictionary<string,FrozenRootGate.Frontier> current=new();
    private readonly FrozenRootGate frozen;
    private readonly SourceCrouchRootBankChain program;
    private readonly RecoveryAbsenceProof? absence;
    private readonly SourceGroundNormalBodyProgram body;
    private readonly SourceCrouchAttackClock attackClock;
    private int ticks,roots,draws,bodyDraws,checks,restores,refuses,mutants,transfers;
    public sealed record Handoff(string Route,int Tick,SourceCrouchExchangeAttackFacts Attack,bool[] Known,bool[] FloatKnown,SourceCrouchAttackStep Preview,SourceCrouchRootBankChain.QuietCarry AttackerEnd,SourceCrouchRootBankChain.QuietCarry Receiver,int AttackerPower,int ReceiverPower);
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
    public ThawedRootGate(string path,FrozenRootGate f,SourceCrouchRootBankChain p,SourceGroundNormalBodyProgram b,SourceCrouchNormalSelector selector,SourceAuthoredPostureBodyProgram posture,RecoveryAbsenceProof? absence=null)
    {
        this.absence=absence;frozen=f;program=p;body=b;attackClock=new(selector,b,new SourceAuthoredPostureHost(posture));var raw=File.ReadAllBytes(path);Eq(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(),"d25a86f5d81c4a0587d076aa42bbefc4ce202f80d8b51e0cb5edd4a89e387464","exact thawed projection");
        using var d=JsonDocument.Parse(raw);Eq(N(d.RootElement,"rounds"),2,"independent captures");rows=d.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.GetProperty("ticks").EnumerateArray().ToDictionary(t=>N(t,"tick"),t=>t.Clone()));Eq(rows.Count,24,"actual thaw routes");
    }
    public FrozenRootGate.Frontier Export(string route,int tick){var c=current[route.Replace(".log.gz","")];if(c.Tick+1!=tick)throw new ArgumentException("Non-contiguous thaw frontier");return c;}
    public bool Applies(string route,int tick)=>rows.TryGetValue(route.Replace(".log.gz",""),out var r)&&r.ContainsKey(tick);
    public Handoff Step(string route,SourceCrouchApproachExchangeCursor cursor)
    {
        route=route.Replace(".log.gz","");var ex=cursor.Exchange;var prev=current.TryGetValue(route,out var priorCarry)?priorCarry:frozen.Export(route,ex.Tick);var row=rows[route][ex.Tick];var attack=ex.Attack??throw new Exception("No thawed attack");var rx=ex.Receiver??throw new Exception("No paid receiver");var sh=rx.Shake??throw new Exception("Receiver has already left shake");
        string at=route+":"+ex.Tick;Eq(prev.Tick+1,ex.Tick,at+" continuous computed frontier");Eq(ex.Pause,0,at+" actual thaw");Eq(ex.Ledger.Paid,true,at+" payment already committed");Eq(ex.Ledger.Pending,null,at+" no replacement hit");Eq(rx.Life,prev.Paid.ReceiverLife,at+" paid receiver life");// The active HitDef contact ledger can clear, but the native root
        // target relationship from its paid contact persists across that clear.
        // No targetdrop is admitted during this bounded source interval.
        if(ex.Ledger.Active!=null){Eq(ex.Ledger.ActiveTarget,ex.Ledger.ReceiverId,at+" actual active target identity");Eq(ex.Ledger.Active.Id,prev.PersistentTargetHitId,at+" target ID matches source receipt");}
        else Eq(ex.Ledger.ActiveTarget,null,at+" authored active ledger cleared");
        var rootsObs=row.GetProperty("roots").EnumerateArray().ToArray();int seed=prev.Seed;SourceCrouchRootBankChain.QuietCarry? ab=null,rb=null,attackerEnd=null;SourceCrouchAttackStep? preview=null;int ap=-1,rp=-1;
        foreach(var z in rootsObs){
            int seat=N(z,"seat");bool a=seat==route[0]-'0';var n=z.GetProperty("pre");var peer=z.GetProperty("peer");var prior=z.GetProperty("prior");var pre1=z.GetProperty("stages").GetProperty("pre-1");var entry=z.GetProperty("stages").GetProperty("body");var old=a?prev.Attacker:prev.Receiver;string id=at+":"+seat;
            Eq(seed,N(n,"rng"),id+" carried global seed");Bank(old,prior,id+" previous actual body");
            int state=a?attack.State:sh.State,time=a?attack.Time:sh.Time,anim=a?attack.Anim:sh.Anim,face=a?attack.Facing:sh.Facing;string type=a?"C":sh.Type,move=a?attack.Move:sh.Move;
            var after=a?null:preview?.Attack??throw new Exception("No authored updated peer cursor");
            int ps=a?sh.State:after!.State,pt=a?sh.Time:after!.Time;string ptype=a?sh.Type:"C",pm=a?sh.Move:after!.Move;
            Eq(state,N(n,"state"),id+" state");Eq(time,N(n,"time"),id+" time");Eq(anim,N(n,"anim"),id+" anim");Eq(face,N(n,"face"),id+" face");Eq(type,S(n,"typeText"),id+" type");Eq(move,S(n,"moveText"),id+" movetype");Eq(B(n,"ctrl"),false,id+" control");
            Eq(ps,N(peer,"state"),id+" peer state");Eq(pt,N(peer,"time"),id+" peer time");Eq(ptype,S(peer,"typeText"),id+" peer type");Eq(pm,S(peer,"moveText"),id+" peer move");Eq(B(peer,"ctrl"),false,id+" peer control");
            int life=a?prev.Paid.AttackerLife:rx.Life,power=a?prev.AttackerPower:prev.ReceiverPower,pl=a?rx.Life:prev.Paid.AttackerLife;Eq(life,N(n,"life"),id+" paid life carry");Eq(power,N(n,"power"),id+" derived previous power");Eq(pl,N(peer,"life"),id+" peer paid life");
            Eq(B(n,"frozen"),false,id+" thawed scheduler");Eq(N(n,"hitPause"),0,id+" pause");Eq(a?ex.ContactAge:0,N(n,"contact"),id+" contact latch");Eq(a&&ex.Outcome==1?ex.ContactAge:0,N(n,"hit"),id+" hit latch");Eq(a&&ex.Outcome==2?ex.ContactAge:0,N(n,"blocked"),id+" guard latch");
            float x=a?cursor.AttackX:rx.X,px=a?rx.X:cursor.AttackX;var v=U(n,"xyvvBits");var pv=U(peer,"xyvvBits");Eq(Bits(x),v[0],id+" position");Eq(Bits(px),pv[0],id+" peer position");Eq(v[1],0u,id+" shake y");Eq(pv[1],0u,id+" peer shake y");
            var f=new SourceCrouchRootBankFacts(state,N(n,"prev"),time,anim,a?body.AnimTime(attack.Anim,attack.Air):N(n,"animTime"),type,move,false,face,x,0,BitConverter.UInt32BitsToSingle(v[2]),BitConverter.UInt32BitsToSingle(v[3]),life,power,seed,old.Vars.Select(v=>v??0).ToArray(),old.Floats.Select(v=>v??0).ToArray(),ps,pt,ptype,pm,false,pl,px,0,BitConverter.UInt32BitsToSingle(pv[3]),pre1.GetProperty("names").EnumerateArray().Select(x=>x.GetString()!).ToArray(),old.Vars.Select(v=>v.HasValue).ToArray(),old.Floats.Select(v=>v.HasValue).ToArray());
            var ctx=new SourceCrouchDueContactContext(false,0,a?ex.ContactAge:0,a&&ex.Outcome==1?ex.ContactAge:0,a&&ex.Outcome==2?ex.ContactAge:0,a?1:0,prev.PersistentTargetHitId,0,a?0:rx.HitX,a?rx.HitX:0,a?0:sh.Shake,a?prev.MeterUpperBound:null,a?sh.Shake:0,true,a?sh.HitTime:-1);bool recZero=!a&&absence?.Covers(route,ex.Tick,seat)==true;
            if(recZero){Eq(old.Vars[4],0,id+" proven receiver prior recovery latch");ctx=ctx with{RecoveryHelperZero=true};}

            if(a)Eq(f.AnimTime,N(n,"animTime"),id+" authored attack clock");if(a)Eq(L(A(prior,"targetIds")),ex.Ledger.ReceiverId.ToString(System.Globalization.CultureInfo.InvariantCulture),id+" persistent root target relation, distinct from HitDef ledger");Eq(N(prior,"pendingDamage"),0,id+" contact debt consumed");Eq(Bits(ctx.OwnHitX),Bits(prior.GetProperty("hitX").GetSingle()),id+" carried hit velocity");Eq(N(prior,"shake"),ctx.OwnHitShake,id+" actual pre-shake clock");Eq(N(prior,"hitTime"),a?-1:sh.HitTime,id+" actual pre-hit clock");Eq(A(z,"sites1").Contains(95),false,id+" explicit detector no-copy");
            var (r,carry,maybe)=program.ExecuteThawedShake(f,ctx,a,true);
            Refuse(()=>program.ExecuteThawedShake(f,ctx,a,false),id+" no detector boundary");
            Refuse(()=>program.ExecuteThawedShake(f,ctx with{Pause=1},a,true),id+" no freeze admitted");
            Refuse(()=>program.ExecuteThawedShake(f,ctx with{OwnDamage=1},a,true),id+" no additional debt");
            Refuse(()=>program.ExecuteThawedShake(f,ctx,!a,true),id+" distinct actor order admission");
            Refuse(()=>program.ExecuteThawedShake(f,ctx with{PeerClearEdges=false},a,true),id+" unadmitted edge geometry");
            var bad=program.ExecuteThawedShake(f with{Seed=f.Seed==int.MaxValue-1?f.Seed-1:f.Seed+1},ctx,a,true);Eq(bad.Carry.Seed!=carry.Seed,true,id+" mutated global seed detected");mutants++;

            var restored=program.ExecuteThawedShake(JsonSerializer.Deserialize<SourceCrouchRootBankFacts>(JsonSerializer.Serialize(f))!,JsonSerializer.Deserialize<SourceCrouchDueContactContext>(JsonSerializer.Serialize(ctx))!,a,true);Eq(JsonSerializer.Serialize((r,carry,maybe),new JsonSerializerOptions{IncludeFields=true}),JsonSerializer.Serialize(restored,new JsonSerializerOptions{IncludeFields=true}),id+" root restore");restores++;
            Eq(r.Seed,N(pre1,"rng"),id+" negative seed");Bank(new(r.Vars,r.Floats,[],r.Seed),pre1,id+" derived negative bank");Eq(r.Power,N(pre1,"power"),id+" computed power reset");Eq(life,N(pre1,"life"),id+" no additional damage during negative roots");if(r.Life.HasValue)Eq(r.Life.Value,life,id+" known life");
            var dd=z.GetProperty("draws").EnumerateArray().ToArray();Eq(r.Draws.Length,dd.Length,id+" draws");for(int i=0;i<dd.Length;i++){Eq(r.Draws[i].Before,dd[i][1].GetInt32(),id+" seed before");Eq(r.Draws[i].After,dd[i][2].GetInt32(),id+" seed after");}draws+=dd.Length;
            var late=A(z,"sites1");Eq(carry.Writes.All(late.Contains),true,id+" definite late sites");Eq(late.All(k=>carry.Writes.Contains(k)||maybe.Contains(k)),true,id+" observed late sites");Eq(carry.Seed,N(entry,"rng"),id+" actual body seed");Bank(carry,entry,id+" derived body input");Eq(r.Power,N(entry,"power"),id+" actual positive power");
            string im=L(Enumerable.Range(0,60).Where(i=>!carry.Vars[i].HasValue));
            Eq(a?im is "1,36,37" or "36,37":im==(state is 150 or 152?recZero?"3,36,37":"3,4,36,37":recZero?"36,37":"4,36,37"),true,id+" explicitly bounded integer masks="+im);if(recZero)Eq(carry.Vars[4],0,id+" derived receiver recovery latch");
            string fm=L(Enumerable.Range(0,40).Where(i=>!carry.Floats[i].HasValue));
            Eq(a?fm==(ex.Outcome==1?"13":"10"):fm=="",true,id+" only helper-dependent float masks="+fm);
            foreach(var (minus,yes,maybeSites,actual) in new[]{(-3,r.Fired3,r.Maybe3,A(z,"sites3")),(-2,r.Fired2,r.Maybe2,A(z,"sites2"))}){Eq(yes.All(k=>!program.DueTraceSite(minus,k)||actual.Contains(k)),true,id+" definite sites additional="+L(yes.Where(k=>program.DueTraceSite(minus,k)).Except(actual)));Eq(actual.All(k=>yes.Contains(k)||maybeSites.Contains(k)),true,id+" missing sites="+L(actual.Except(yes).Except(maybeSites)));}
            if(a){
                ab=carry;ap=r.Power!.Value;
                // The two mask-dependent float additions have disjoint outcome
                // guards and their applicable persistent site was consumed on due.
                Eq(attack.Once.Contains(ex.Outcome==1?5:4),true,id+" persistent dependent writer already consumed");Eq(carry.Floats[15].HasValue,true,id+" alternate guard operand known");
                var ext=new SourceCrouchAttackExternal(carry.Seed,new SourceOpeningBank(carry.Vars.Select(v=>v??0).ToArray(),carry.Floats.Select(v=>v??0).ToArray()),0,2,sh.Move,false,ex.ContactAge,ex.Outcome==1?ex.ContactAge:0,ex.Outcome==2?ex.ContactAge:0,0);
                preview=attackClock.Step(attack,ext);Eq(preview.Attack!=null,true,id+" attacker still active/recovering");Eq(preview.Body.PositionDelta,0f,id+" unchanged anchor");Eq(preview.Body.Fired.All(k=>k is not (4 or 5)),true,id+" no masked bank consumer");Eq(preview.Body.RngDraws.Length,0,id+" no attacker positive RNG");
                seed=preview.Body.Seed;attackerEnd=new(preview.Body.Bank.Vars.Select((v,i)=>carry.Vars[i].HasValue?(int?)v:null).ToArray(),preview.Body.Bank.Floats.Select((v,i)=>carry.Floats[i].HasValue?(float?)v:null).ToArray(),[],seed);
                Bank(attackerEnd,z.GetProperty("stages").GetProperty("end"),id+" positive output");
            }else {rb=carry;rp=r.Power!.Value;seed=carry.Seed;}roots++;
        }
        var aa=ab??throw new Exception("No attacker bank");var rr=rb??throw new Exception("No receiver bank");return new(route,ex.Tick,new(aa.Seed,new SourceOpeningBank(aa.Vars.Select(v=>v??0).ToArray(),aa.Floats.Select(v=>v??0).ToArray()),0,2),aa.Vars.Select(v=>v.HasValue).ToArray(),aa.Floats.Select(v=>v.HasValue).ToArray(),preview!,attackerEnd!,rr,ap,rp);
    }
    public SourceCrouchChainFacts LinkReceiver(Handoff h,SourceCrouchChainFacts old)
    {var r=h.Receiver;Eq(r.Vars[1].HasValue,true,"known receiver selector");Eq(r.Vars[1]!.Value,old.Var1,"actual receiver selector");return old with{Seed=r.Seed,Var1=r.Vars[1]!.Value,Var59=r.Vars[59]??old.Var59,Var55=r.Vars[55]??old.Var55,Var4=r.Vars[4]??old.Var4};}
    public void Verify(Handoff h,SourceCrouchExchangeStep step)
    {
        var prev=current.TryGetValue(h.Route,out var prior)?prior:frozen.Export(h.Route,h.Tick);var next=step.Next??throw new Exception("Missing thaw successor");var a=step.Attack??throw new Exception("Missing actual thaw body");var rr=step.Receiver??throw new Exception("Missing receiver body");
        Eq(step.Contact?.Paid,null,"no second payment");Eq(JsonSerializer.Serialize(h.Preview),JsonSerializer.Serialize(a),"authored preview is exact actual host attacker step");Eq(rr.Shake!=null,true,"actual receiver shake body");var obs=rows[h.Route][h.Tick].GetProperty("roots").EnumerateArray().ToArray();
        Bank(h.AttackerEnd,obs[0].GetProperty("stages").GetProperty("end"),"actual attacker output");Bank(h.Receiver,obs[1].GetProperty("stages").GetProperty("end"),"receiver positive body has no bank mutation");
        int seed=rr.Ground?.Seed??rr.Guard?.Seed??h.Receiver.Seed;var dr=rr.Ground?.Draws??rr.Guard?.Draws??[];var expected=obs[1].GetProperty("bodyDraws").EnumerateArray().ToArray();Eq(dr.Length,expected.Length,"actual nested receiver positive draw count");for(int i=0;i<dr.Length;i++){Eq(dr[i].Prior,expected[i][1].GetInt32(),"receiver positive RNG before");Eq(dr[i].Next,expected[i][2].GetInt32(),"receiver positive RNG after");}bodyDraws+=dr.Length;
        Eq(seed,N(obs[1].GetProperty("stages").GetProperty("end"),"rng"),"global end seed includes receiver positive RNG");Eq(h.AttackerPower,N(obs[0].GetProperty("stages").GetProperty("end"),"power"),"computed attacker end power");Eq(h.ReceiverPower,N(obs[1].GetProperty("stages").GetProperty("end"),"power"),"computed receiver end power");
        if(rr.Shake!.Transfer!=null){Eq(obs[1].GetProperty("bodies").GetArrayLength(),2,"native same-tick nested receiver bodies");Eq(next.Receiver?.Shake,null,"actual receiver transfer committed");transfers++;}
        Eq(next.Tick,h.Tick+1,"actual successor time");current[h.Route]=new(h.Tick,seed,h.AttackerEnd,h.Receiver with{Seed=seed},prev.Paid,h.AttackerPower,h.ReceiverPower,prev.MeterUpperBound,prev.PersistentTargetHitId);ticks++;
    }
    public void Finish(){Eq(ticks,48,"thawed shake exchanges");Eq(roots,96,"thawed roots");Eq(draws,288,"negative draws");Eq(bodyDraws,20,"positive nested draws");Eq(restores,96,"restores");Eq(transfers,24,"actual shake handoffs");Eq(current.Count,24,"complete thaw routes");Eq(refuses,480,"malformed root admissions");Eq(mutants,96,"seed mutations");Console.WriteLine($"Q238 THAW PASS: {ticks} joint updates, {roots} roots/{restores} restores, {draws} negative and {bodyDraws} positive draws, {transfers} transfers, {checks} checks; {refuses} rejections, {mutants} mutations.");}
}
