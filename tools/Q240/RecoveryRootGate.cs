using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

// Real thaw and the final 1/3 receiver shake ticks. Attack's positive body
// must be evaluated between the two negative roots, not afterward, because
// receiver -2 sees the attack's updated time/movetype and RNG.
public sealed class RecoveryRootGate
{
    private readonly Dictionary<string,Dictionary<int,JsonElement>> rows;
    private readonly Dictionary<string,FrozenRootGate.Frontier> current=new();
    private readonly ThawedRootGate thaw;
    private readonly SourceCrouchRootBankChain program;
    private readonly RecoveryAbsenceProof? absence;
    private readonly SourceGroundNormalBodyProgram body;
    private readonly SourceCrouchAttackClock attackClock;
    private readonly SourceCrouchTripFlight tripProgram;
    private int ticks,roots,draws,bodyDraws,checks,restores,refuses,mutants,transfers;
    public sealed record Handoff(string Route,int Tick,int ReceiverState,SourceCrouchExchangeAttackFacts Attack,bool[] Known,bool[] FloatKnown,SourceCrouchAttackStep Preview,SourceCrouchRootBankChain.QuietCarry AttackerEnd,SourceCrouchRootBankChain.QuietCarry Receiver,int AttackerPower,int ReceiverPower);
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
    public RecoveryRootGate(string path,ThawedRootGate f,SourceCrouchRootBankChain p,SourceGroundNormalBodyProgram b,SourceCrouchNormalSelector selector,SourceAuthoredPostureBodyProgram posture,SourceCrouchTripFlight trip,RecoveryAbsenceProof? absence=null)
    {
        this.absence=absence;thaw=f;program=p;tripProgram=trip;body=b;attackClock=new(selector,b,new SourceAuthoredPostureHost(posture));var raw=File.ReadAllBytes(path);Eq(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(),"3e508579d0c7ed78f6b21d5a1656a5b84a7ef45fe0e38a54ca1bced29534adc1","exact thawed projection");
        using var d=JsonDocument.Parse(raw);Eq(N(d.RootElement,"rounds"),2,"independent captures");rows=d.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.GetProperty("ticks").EnumerateArray().Where(t=>S(t.GetProperty("roots").EnumerateArray().Single(z=>N(z,"seat")!=S(x,"route")[0]-'0').GetProperty("pre"),"moveText")=="H").ToDictionary(t=>N(t,"tick"),t=>t.Clone()));Eq(rows.Count,24,"actual thaw routes");
    }
    public FrozenRootGate.Frontier Export(string route,int tick){var c=current[route.Replace(".log.gz","")];if(c.Tick+1!=tick)throw new ArgumentException("Non-contiguous H recovery frontier");return c;}
    public bool Applies(string route,int tick)=>rows.TryGetValue(route.Replace(".log.gz",""),out var r)&&r.ContainsKey(tick);
    public Handoff Step(string route,SourceCrouchApproachExchangeCursor cursor)
    {
        route=route.Replace(".log.gz","");var ex=cursor.Exchange;var prev=current.TryGetValue(route,out var priorCarry)?priorCarry:thaw.Export(route,ex.Tick);var row=rows[route][ex.Tick];var attack=ex.Attack??throw new Exception("No thawed attack");var rx=ex.Receiver??throw new Exception("No paid receiver");var sh=rx.Shake;Eq(sh,null,"receiver already left shake");
        var (rs,rt,ra,rf,ry,rvx,rvy,rht,rtype,rxpos)=rx.Ground is {} g?(5001,g.Time,g.Anim,g.Facing,0f,g.Vx,0f,g.HitTime,"S",g.X):rx.Guard is {} u?(u.State,u.Time,u.Anim,u.Facing,0f,u.Vx,0f,u.HitTime,u.Type,u.X):rx.Flight is {} fl?(5071,fl.Time,5070,fl.Facing,fl.Y,fl.Vx,fl.Vy,fl.HitTime,"A",fl.X):throw new Exception("Outside H recovery domain");
        string at=route+":"+ex.Tick;Eq(prev.Tick+1,ex.Tick,at+" continuous computed frontier");Eq(ex.Pause,0,at+" actual thaw");Eq(ex.Ledger.Paid,true,at+" payment already committed");Eq(ex.Ledger.Pending,null,at+" no replacement hit");Eq(rx.Life,prev.Paid.ReceiverLife,at+" paid receiver life");// The active HitDef contact ledger can clear, but the native root
        // target relationship from its paid contact persists across that clear.
        // No targetdrop is admitted during this bounded source interval.
        if(ex.Ledger.Active!=null){Eq(ex.Ledger.ActiveTarget,ex.Ledger.ReceiverId,at+" actual active target identity");Eq(ex.Ledger.Active.Id,prev.PersistentTargetHitId,at+" target ID matches source receipt");}
        else Eq(ex.Ledger.ActiveTarget,null,at+" authored active ledger cleared");
        var rootsObs=row.GetProperty("roots").EnumerateArray().ToArray();int seed=prev.Seed;SourceCrouchRootBankChain.QuietCarry? ab=null,rb=null,attackerEnd=null;SourceCrouchAttackStep? preview=null;int ap=-1,rp=-1;
        foreach(var z in rootsObs){
            int seat=N(z,"seat");bool a=seat==route[0]-'0';var n=z.GetProperty("pre");var peer=z.GetProperty("peer");var prior=z.GetProperty("prior");var pre1=z.GetProperty("stages").GetProperty("pre-1");var entry=z.GetProperty("stages").GetProperty("body");var old=a?prev.Attacker:prev.Receiver;string id=at+":"+seat;
            Eq(seed,N(n,"rng"),id+" carried global seed");Bank(old,prior,id+" previous actual body");
            int state=a?attack.State:rs,time=a?attack.Time:rt,anim=a?attack.Anim:ra,face=a?attack.Facing:rf;string type=a?"C":rtype,move=a?attack.Move:"H";
            var after=preview?.Attack;var posture=preview?.Posture?.Frame;
            int ps=a?rs:after?.State??posture?.State??throw new Exception("No authored peer"),pt=a?rt:after?.Time??posture!.Time;string ptype=a?rtype:after!=null?"C":posture!.StateType,pm=a?"H":after?.Move??"I";bool pc=!a&&after==null&&posture!.Control;
            Eq(state,N(n,"state"),id+" state");Eq(time,N(n,"time"),id+" time");Eq(anim,N(n,"anim"),id+" anim");Eq(face,N(n,"face"),id+" face");Eq(type,S(n,"typeText"),id+" type");Eq(move,S(n,"moveText"),id+" movetype");Eq(B(n,"ctrl"),false,id+" control");
            Eq(ps,N(peer,"state"),id+" peer state");Eq(pt,N(peer,"time"),id+" peer time");Eq(ptype,S(peer,"typeText"),id+" peer type");Eq(pm,S(peer,"moveText"),id+" peer move");Eq(B(peer,"ctrl"),pc,id+" peer control");
            int life=a?prev.Paid.AttackerLife:rx.Life,power=a?prev.AttackerPower:prev.ReceiverPower,pl=a?rx.Life:prev.Paid.AttackerLife;Eq(life,N(n,"life"),id+" paid life carry");Eq(power,N(n,"power"),id+" derived previous power");Eq(pl,N(peer,"life"),id+" peer paid life");
            Eq(B(n,"frozen"),false,id+" thawed scheduler");Eq(N(n,"hitPause"),0,id+" pause");Eq(a?ex.ContactAge:0,N(n,"contact"),id+" contact latch");Eq(a&&ex.Outcome==1?ex.ContactAge:0,N(n,"hit"),id+" hit latch");Eq(a&&ex.Outcome==2?ex.ContactAge:0,N(n,"blocked"),id+" guard latch");
            float x=a?cursor.AttackX:rxpos,px=a?rxpos:cursor.AttackX;var v=U(n,"xyvvBits");var pv=U(peer,"xyvvBits");Eq(Bits(x),v[0],id+" position");Eq(Bits(px),pv[0],id+" peer position");Eq(v[1],Bits(a?0:ry),id+" y");Eq(pv[1],Bits(a?ry:0),id+" peer y");Eq(v[2],Bits(a?0:rvx),id+" vx");Eq(v[3],Bits(a?0:rvy),id+" vy");Eq(pv[2],Bits(a?rvx:0),id+" peer vx");Eq(pv[3],Bits(a?rvy:0),id+" peer vy");
            var f=new SourceCrouchRootBankFacts(state,N(n,"prev"),time,anim,a?body.AnimTime(attack.Anim,attack.Air):N(n,"animTime"),type,move,false,face,x,a?0:ry,a?0:rvx,a?0:rvy,life,power,seed,old.Vars.Select(v=>v??0).ToArray(),old.Floats.Select(v=>v??0).ToArray(),ps,pt,ptype,pm,pc,pl,px,a?ry:0,a?rvy:0,pre1.GetProperty("names").EnumerateArray().Select(x=>x.GetString()!).ToArray(),old.Vars.Select(v=>v.HasValue).ToArray(),old.Floats.Select(v=>v.HasValue).ToArray());
            var ctx=new SourceCrouchDueContactContext(false,0,a?ex.ContactAge:0,a&&ex.Outcome==1?ex.ContactAge:0,a&&ex.Outcome==2?ex.ContactAge:0,a?1:0,prev.PersistentTargetHitId,0,a?0:rx.HitX,a?rx.HitX:0,0,a?prev.MeterUpperBound:null,0,true,a?rht:-1,a&&rx.Ground!=null?rx.Ground.Slide:null,a&&rx.Flight!=null?tripProgram.HitYAcceleration:null);bool recZero=!a&&absence?.Covers(route,ex.Tick,seat)==true;
            if(recZero){Eq(old.Vars[4],0,id+" proven receiver prior recovery latch");ctx=ctx with{RecoveryHelperZero=true};}

            if(a)Eq(f.AnimTime,N(n,"animTime"),id+" authored attack clock");if(a)Eq(L(A(prior,"targetIds")),ex.Ledger.ReceiverId.ToString(System.Globalization.CultureInfo.InvariantCulture),id+" persistent root target relation, distinct from HitDef ledger");Eq(N(prior,"pendingDamage"),0,id+" contact debt consumed");Eq(Bits(ctx.OwnHitX),Bits(prior.GetProperty("hitX").GetSingle()),id+" carried hit velocity");Eq(N(prior,"shake"),ctx.OwnHitShake,id+" actual pre-shake clock");Eq(N(prior,"hitTime"),a?-1:rht,id+" actual pre-hit clock");Eq(A(z,"sites1").Contains(95),false,id+" explicit detector no-copy");
            var (r,carry,maybe)=program.ExecutePaidRecovery(f,ctx,a,true);
            Refuse(()=>program.ExecutePaidRecovery(f,ctx,a,false),id+" no detector boundary");
            Refuse(()=>program.ExecutePaidRecovery(f,ctx with{Pause=1},a,true),id+" no freeze admitted");
            Refuse(()=>program.ExecutePaidRecovery(f,ctx with{OwnDamage=1},a,true),id+" no additional debt");
            Refuse(()=>program.ExecutePaidRecovery(f,ctx,!a,true),id+" distinct actor order admission");
            Refuse(()=>program.ExecutePaidRecovery(f,ctx with{PeerClearEdges=false},a,true),id+" unadmitted edge geometry");
            var bad=program.ExecutePaidRecovery(f with{Seed=f.Seed==int.MaxValue-1?f.Seed-1:f.Seed+1},ctx,a,true);Eq(bad.Carry.Seed!=carry.Seed,true,id+" mutated global seed detected");mutants++;

            var restored=program.ExecutePaidRecovery(JsonSerializer.Deserialize<SourceCrouchRootBankFacts>(JsonSerializer.Serialize(f))!,JsonSerializer.Deserialize<SourceCrouchDueContactContext>(JsonSerializer.Serialize(ctx))!,a,true);Eq(JsonSerializer.Serialize((r,carry,maybe),new JsonSerializerOptions{IncludeFields=true}),JsonSerializer.Serialize(restored,new JsonSerializerOptions{IncludeFields=true}),id+" root restore");restores++;
            Eq(r.Seed,N(pre1,"rng"),id+" negative seed");Bank(new(r.Vars,r.Floats,[],r.Seed),pre1,id+" derived negative bank");Eq(r.Power,N(pre1,"power"),id+" computed power reset");Eq(life,N(pre1,"life"),id+" no additional damage during negative roots");if(r.Life.HasValue)Eq(r.Life.Value,life,id+" known life");
            var dd=z.GetProperty("draws").EnumerateArray().ToArray();Eq(r.Draws.Length,dd.Length,id+" draws");for(int i=0;i<dd.Length;i++){Eq(r.Draws[i].Before,dd[i][1].GetInt32(),id+" seed before");Eq(r.Draws[i].After,dd[i][2].GetInt32(),id+" seed after");}draws+=dd.Length;
            var late=A(z,"sites1");Eq(carry.Writes.All(late.Contains),true,id+" definite late sites");Eq(late.All(k=>carry.Writes.Contains(k)||maybe.Contains(k)),true,id+" observed late sites");Eq(carry.Seed,N(entry,"rng"),id+" actual body seed");Bank(carry,entry,id+" derived body input");Eq(r.Power,N(entry,"power"),id+" actual positive power");
            string im=L(Enumerable.Range(0,60).Where(i=>!carry.Vars[i].HasValue));
            Eq(a?im is "1,36,37" or "36,37":(state is 151 or 153?recZero?im is "3,36,37" or "36,37":im is "3,4,36,37" or "4,36,37":im==(recZero?"36,37":"4,36,37")),true,id+" explicitly bounded integer masks="+im);if(recZero)Eq(carry.Vars[4],0,id+" derived receiver recovery latch");
            string fm=L(Enumerable.Range(0,40).Where(i=>!carry.Floats[i].HasValue));
            Eq(a?fm==(ex.Outcome==1?"13":"10"):fm=="",true,id+" only helper-dependent float masks="+fm);
            foreach(var (minus,yes,maybeSites,actual) in new[]{(-3,r.Fired3,r.Maybe3,A(z,"sites3")),(-2,r.Fired2,r.Maybe2,A(z,"sites2"))}){Eq(yes.All(k=>!program.DueTraceSite(minus,k)||actual.Contains(k)),true,id+" definite sites additional="+L(yes.Where(k=>program.DueTraceSite(minus,k)).Except(actual)));Eq(actual.All(k=>yes.Contains(k)||maybeSites.Contains(k)),true,id+" missing sites="+L(actual.Except(yes).Except(maybeSites)));}
            if(a){
                ab=carry;ap=r.Power!.Value;
                // The two mask-dependent float additions have disjoint outcome
                // guards and their applicable persistent site was consumed on due.
                Eq(attack.Once.Contains(ex.Outcome==1?5:4),true,id+" persistent dependent writer already consumed");Eq(carry.Floats[15].HasValue,true,id+" alternate guard operand known");
                var ext=new SourceCrouchAttackExternal(carry.Seed,new SourceOpeningBank(carry.Vars.Select(v=>v??0).ToArray(),carry.Floats.Select(v=>v??0).ToArray()),0,2,"H",false,ex.ContactAge,ex.Outcome==1?ex.ContactAge:0,ex.Outcome==2?ex.ContactAge:0,0);
                preview=attackClock.Step(attack,ext);Eq(preview.Attack!=null||preview.Posture!=null,true,id+" attacker body or real return");Eq(preview.Body.PositionDelta,0f,id+" unchanged anchor");Eq(preview.Body.Fired.All(k=>k is not (4 or 5)),true,id+" no masked bank consumer");Eq(preview.Body.RngDraws.Length,0,id+" no attacker positive RNG");
                seed=preview.Body.Seed;attackerEnd=new(preview.Body.Bank.Vars.Select((v,i)=>carry.Vars[i].HasValue?(int?)v:null).ToArray(),preview.Body.Bank.Floats.Select((v,i)=>carry.Floats[i].HasValue?(float?)v:null).ToArray(),[],seed);
                Bank(attackerEnd,z.GetProperty("stages").GetProperty("end"),id+" positive output");
            }else {rb=carry;rp=r.Power!.Value;seed=carry.Seed;}roots++;
        }
        var aa=ab??throw new Exception("No attacker bank");var rr=rb??throw new Exception("No receiver bank");return new(route,ex.Tick,rs,new(aa.Seed,new SourceOpeningBank(aa.Vars.Select(v=>v??0).ToArray(),aa.Floats.Select(v=>v??0).ToArray()),0,2),aa.Vars.Select(v=>v.HasValue).ToArray(),aa.Floats.Select(v=>v.HasValue).ToArray(),preview!,attackerEnd!,rr,ap,rp);
    }
    public SourceCrouchChainFacts LinkReceiver(Handoff h,SourceCrouchChainFacts old)
    {var r=h.Receiver;Eq(r.Vars[1].HasValue,true,"known receiver selector");Eq(r.Vars[1]!.Value,old.Var1,"actual receiver selector");Eq(r.Vars[59].HasValue&&r.Vars[55].HasValue,true,"known guard and release operands");if(h.ReceiverState is 151 or 153){Eq(r.Vars[59]!.Value,old.Var59,"guard bank selector from carried source");Eq(r.Vars[55]!.Value,old.Var55,"guard bank operand from carried source");}var release=old.Release;if(release!=null){Eq(release.Var59,r.Vars[59]!.Value,"actual release bank selector");Eq(release.Var55,r.Vars[55]!.Value,"actual release bank operand");release=release with{Var59=r.Vars[59]!.Value,Var55=r.Vars[55]!.Value};}return old with{Seed=r.Seed,Var1=r.Vars[1]!.Value,Var59=r.Vars[59]!.Value,Var55=r.Vars[55]!.Value,Var4=r.Vars[4]??old.Var4,Release=release};}
    public void Verify(Handoff h,SourceCrouchExchangeStep step)
    {
        var prev=current.TryGetValue(h.Route,out var prior)?prior:thaw.Export(h.Route,h.Tick);var next=step.Next;var a=step.Attack??throw new Exception("Missing actual thaw body");var rr=step.Receiver??throw new Exception("Missing receiver body");
        Eq(step.Contact?.Paid,null,"no second payment");Eq(JsonSerializer.Serialize(h.Preview),JsonSerializer.Serialize(a),"authored preview is exact actual host attacker step");Eq(rr.Ground!=null||rr.Guard!=null||rr.Flight!=null,true,"actual receiver recovery body");var obs=rows[h.Route][h.Tick].GetProperty("roots").EnumerateArray().ToArray();
        Bank(h.AttackerEnd,obs[0].GetProperty("stages").GetProperty("end"),"actual attacker output");Bank(h.Receiver,obs[1].GetProperty("stages").GetProperty("end"),"receiver positive body has no bank mutation");
        int seed=rr.Ground?.Seed??rr.Guard?.Seed??h.Receiver.Seed;var dr=rr.Ground?.Draws??rr.Guard?.Draws??[];var expected=obs[1].GetProperty("bodyDraws").EnumerateArray().ToArray();Eq(dr.Length,expected.Length,"actual nested receiver positive draw count");for(int i=0;i<dr.Length;i++){Eq(dr[i].Prior,expected[i][1].GetInt32(),"receiver positive RNG before");Eq(dr[i].Next,expected[i][2].GetInt32(),"receiver positive RNG after");}bodyDraws+=dr.Length;
        Eq(seed,N(obs[1].GetProperty("stages").GetProperty("end"),"rng"),"global end seed includes receiver positive RNG");Eq(h.AttackerPower,N(obs[0].GetProperty("stages").GetProperty("end"),"power"),"computed attacker end power");Eq(h.ReceiverPower,N(obs[1].GetProperty("stages").GetProperty("end"),"power"),"computed receiver end power");
        if(rr.FinalState!=null||rr.Release!=null||rr.Ground?.TargetState!=null||rr.Guard?.TargetState!=null||rr.Flight?.TargetState!=null)transfers++;
        if(next!=null)Eq(next.Tick,h.Tick+1,"actual successor time");current[h.Route]=new(h.Tick,seed,h.AttackerEnd,h.Receiver with{Seed=seed},prev.Paid,h.AttackerPower,h.ReceiverPower,prev.MeterUpperBound,prev.PersistentTargetHitId);ticks++;
    }
    public void Finish(){Eq(ticks,346,"recovery exchanges");Eq(roots,692,"recovery roots");Eq(draws,2076,"negative draws");Eq(bodyDraws,0,"positive draws");Eq(restores,692,"restores");Eq(current.Count,24,"complete recovery prefixes");Eq(refuses,3460,"malformed root admissions");Eq(mutants,692,"seed mutations");Console.WriteLine($"Q240 RECOVERY PASS: {ticks} joint updates, {roots} roots/{restores} restores, {draws} negative and {bodyDraws} positive draws, {transfers} transfers, {checks} checks; {refuses} rejections, {mutants} mutations.");}
}
