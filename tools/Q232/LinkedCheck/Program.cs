using NewKOF.BattleCore.Combat;
using System.Security.Cryptography;
using System.Text.Json;
var frontiers=new Dictionary<string,SourcePrecontactFrontier>();
var authority=PrecontactAuthority.Compute(args.Skip(35).ToArray(),frontiers);
int ownedInputs=0,ownedContact=0,ownedWhiff=0,ownedDue=0,ownedFrozen=0,ownedThaw=0,ownedRecovery=0,ownedIdle=0,exteriorAfter=0,sourceArms=0,sourceClears=0,sourceLedgerChecks=0,postcontactClears=0;
var used=new HashSet<(string Route,int Tick)>();
var selector=SourceCrouchNormalSelector.Parse(File.ReadAllBytes(args[0]),SourceCrouchNormalSelector.Fingerprint);
var body=SourceGroundNormalBodyProgram.ParseCrouch(File.ReadAllBytes(args[1]),SourceGroundNormalBodyProgram.CrouchFingerprint);
var posture=SourceAuthoredPostureBodyProgram.Parse(File.ReadAllBytes(args[2]));
var geometry=SourceCrouchGeometry.Parse(File.ReadAllBytes(args[3]),SourceCrouchGeometry.Fingerprint);
var receiver=SourceCrouchReceiverShake.Parse(File.ReadAllBytes(args[4]),SourceCrouchReceiverShake.Fingerprint);
var tripProgram=SourceCrouchTripFlight.Parse(File.ReadAllBytes(args[9]));
var releaseProgram=SourceCrouchGuardRelease.Parse(File.ReadAllBytes(args[12]));
var groundProgram=SourceCrouchGroundRecovery.Parse(File.ReadAllBytes(args[7]));
var bounceProgram=SourceCrouchTripBounce.Parse(File.ReadAllBytes(args[10]));
var downProgram=SourceCrouchTripDown.Parse(File.ReadAllBytes(args[11]));
var chain=SourceCrouchReceiverSequence.Parse(File.ReadAllBytes(args[6]),receiver,groundProgram,SourceCrouchGuardRecovery.Parse(File.ReadAllBytes(args[8])),tripProgram,bounceProgram,downProgram,releaseProgram);
var oracle=new ExchangeOracle(args.Skip(13).Take(7).ToArray());
var approachOracle=new ApproachOracle(args[21],args[22]);
var approach=SourceCrouchPeerApproach.Parse(File.ReadAllBytes(args[20]));
var exchange=new SourceCrouchExchangeHost(new SourceCrouchAttackClock(selector,body,new SourceAuthoredPostureHost(posture)),geometry,new SourceCrouchContactGate(),chain);
var host=new SourceCrouchApproachExchangeHost(exchange,approach);
var opening=SourceCrouchOpeningMotionHost.Parse(File.ReadAllBytes(args[23]));
var leadingOracle=new OpeningOracle(args[24]);
string Hash(byte[] a)=>Convert.ToHexString(SHA256.HashData(a)).ToLowerInvariant();
var db=File.ReadAllBytes(args[25]);var cb=File.ReadAllBytes(args[26]);var ob=File.ReadAllBytes(args[27]);var pb=File.ReadAllBytes(args[28]);
var detector=SourceOrderedDetectorProgram.Parse(db,Hash(db),cb);
var bodies=SourceOrderedOpeningBodyProgram.Parse(ob,Hash(ob),detector);
var physicalClock=SourceOpeningPhysicalCommandClock.Parse(pb,Hash(pb),detector,bodies);
var commandHost=new SourceCrouchCommandOpening(physicalClock);
var absence=args.Length>=58?new RecoveryAbsenceProof(args[57],cb,physicalClock):null;
var prefixHost=SourceCrouchHumanPrefix.Parse(File.ReadAllBytes(args[30]),ob,pb,commandHost);
var bankProgram=SourceCrouchRootBankChain.Parse(File.ReadAllBytes(args[30]),File.ReadAllBytes(args[32]),File.ReadAllBytes(args[33]));
var bankOracle=new BankOracle(args[34],bankProgram);
var dueGate=args.Length>=52?new DueRootGate(args[51],bankProgram,frontiers,receiver,chain,body,absence):null;
var frozenGate=args.Length>=53?new FrozenRootGate(args[52],bankProgram,body,absence):null;
var thawGate=args.Length>=54?new ThawedRootGate(args[53],frozenGate!,bankProgram,body,selector,posture,absence):null;
var recoveryGate=args.Length>=55?new RecoveryRootGate(args[54],thawGate!,bankProgram,body,selector,posture,tripProgram,absence):null;
var idleGate=args.Length>=56?new IdleRootGate(args[54],recoveryGate!,bankProgram,body,selector,posture,File.ReadAllBytes(args[23]),chain,releaseProgram):null;
var tailGate=args.Length>=58?new ReceiverTailLatchGate(args[56],recoveryGate!,absence!):null;
var fullTailGate=args.Length==59?new TailRootGate(args[56],recoveryGate!,absence!,new StaticEdgeBoundProof(args[58]),bankProgram,chain,posture,File.ReadAllBytes(args[23]),groundProgram,releaseProgram,tripProgram,bounceProgram,downProgram):null;
int fullTail=0;
var prefixOracle=new PrefixOracle(args[29],args[31],prefixHost,bankOracle);
int refusals=0;
int receiverOnly=0,ownedTail=0;
int checks=0,epochs=0,ticks=0,attacks=0,frozen=0,payments=0,contacts=0,returns=0,shared=0,restores=0;
void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
void Refuse(Action action,string id){try{action();}catch(ArgumentException){refusals++;return;}throw new Exception(id+" unexpectedly admitted");}
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
int[] Ints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
uint[] Uints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
string L<T>(IEnumerable<T>x)=>string.Join(',',x);
byte[] bytes=File.ReadAllBytes(args[5]);Eq(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),"c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f","exact native exchange projection");
using var doc=JsonDocument.Parse(bytes);
foreach(var epoch in doc.RootElement.GetProperty("epochs").EnumerateArray())
{
    oracle.Register(epoch);
    var e=epoch.GetProperty("entry");var frames=epoch.GetProperty("frames").EnumerateArray().ToDictionary(x=>N(x.GetProperty("native"),"tick"));
    var first=frames.Values.First().GetProperty("contact");int start=N(first,"tick"),face=N(e,"facing");string route=S(e,"route");
    var commands=prefixOracle.Begin(route);
    var lead=leadingOracle.Run(route,opening,N(e,"seat"),m=>commands=prefixOracle.Step(route,commands,m.Tick,m.Seat0.Facing,m.Seat1.Facing,m));
    Eq(lead.Tick,start,route+" opening handoff");var strike=N(e,"seat")==0?lead.Seat0:lead.Seat1;Eq(strike.Facing,face,route+" computed attacker facing");
    commands=prefixOracle.Step(route,commands,lead.Tick,lead.Seat0.Facing,lead.Seat1.Facing,lead);
    prefixOracle.Complete(route,commands);
    var f=prefixOracle.SelectedFacts(route,N(e,"seat"));
    var initialBank=bankOracle.Selected(route,N(e,"seat"));
    Eq(initialBank.Receipt.Vars.Count(x=>x.HasValue),58,route+" known root slots");
    Eq(initialBank.Receipt.Floats.Count(x=>x.HasValue),40,route+" known float slots");
    Eq(L(prefixHost.Active(commands,N(e,"seat")).Order(StringComparer.Ordinal)),L(e.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()!).Distinct().Order(StringComparer.Ordinal)),route+" native selector name oracle");
    Refuse(()=>prefixHost.EnterExchange(commands with{Commands=commands.Commands with{Tick=commands.Commands.Tick-1}},lead,N(e,"seat"),N(first,"attackerId"),N(first,"receiverId"),f,opening,host),route+" stale prefix handoff");
    Refuse(()=>prefixHost.EnterExchange(commands with{Commands=commands.Commands with{LastFace0=-commands.Commands.LastFace0}},lead,N(e,"seat"),N(first,"attackerId"),N(first,"receiverId"),f,opening,host),route+" wrong physical facing");
    Refuse(()=>prefixHost.EnterExchange(commands with{Commands=commands.Commands with{Seat0=commands.Commands.Seat1}},lead,N(e,"seat"),N(first,"attackerId"),N(first,"receiverId"),f,opening,host),route+" wrong owner clock");
    Refuse(()=>prefixHost.EnterExchange(commands with{SafeSamples=0},lead,N(e,"seat"),N(first,"attackerId"),N(first,"receiverId"),f,opening,host),route+" expired zero invariant");
    Refuse(()=>prefixHost.EnterExchange(commands,lead,N(e,"seat"),N(first,"attackerId"),N(first,"receiverId"),f with{HelperPresent=false},opening,host),route+" missing helper");
    Refuse(()=>prefixHost.EnterExchange(commands with{UnboundInputSeen=true},lead,N(e,"seat"),N(first,"attackerId"),N(first,"receiverId"),f,opening,host),route+" unbound nonneutral motion prefix");
    var cur=prefixHost.EnterExchange(commands,lead,N(e,"seat"),N(first,"attackerId"),N(first,"receiverId"),f,opening,host);
    var restoredLead=JsonSerializer.Deserialize<SourceCrouchOpeningCursor>(JsonSerializer.Serialize(lead))!;
    var restoredCommands=JsonSerializer.Deserialize<SourceCrouchPrefixCursor>(JsonSerializer.Serialize(commands))!;
    Eq(JsonSerializer.Serialize(prefixHost.EnterExchange(restoredCommands,restoredLead,N(e,"seat"),N(first,"attackerId"),N(first,"receiverId"),f,opening,host)),JsonSerializer.Serialize(cur),route+" restored prefix+opening-to-exchange custody");

    SourceOpeningNormalHitDef? sourceActive=null;
    SourceCrouchPeerFacts? priorPeer=null;SourceCrouchApproachEconomy? priorEconomy=null;JsonElement initial=default;
    for(int tick=start;cur!=null&&tick<start+200;tick++)
    {
        string id=$"{route}:{tick}";var ex=cur.Exchange;Eq(ex.Tick,tick,id+" host tick");bool hasAttack=frames.TryGetValue(tick,out var fr);bool hasReceive=oracle.HasReceiver(route,tick);
        Eq(ex.Attack!=null,hasAttack,id+" owned attack");if(ex.Attack==null&&ex.Receiver!=null)receiverOnly++;SourceCrouchExchangeAttackFacts? af=null;
        JsonElement n=default,c=default,geo=default;
        var due=ex.Ledger.Pending!=null&&dueGate!=null?dueGate.Step(route,cur):null;
        var frozenOwned=frozenGate!=null&&ex.Ledger.Paid&&ex.Pause>0?frozenGate.Step(route,cur):null;
        var thawOwned=thawGate!=null&&thawGate.Applies(route,tick)?thawGate.Step(route,cur):null;
        var recoveryOwned=recoveryGate!=null&&recoveryGate.Applies(route,tick)?recoveryGate.Step(route,cur):null;
        var rawRf=oracle.Facts(route,tick,face);
        var tailOwned=tailGate!=null&&tailGate.Applies(route,tick)?tailGate.Step(route,cur,rawRf!):null;if(tailOwned!=null)ownedTail++;var fullOwned=fullTailGate!=null&&fullTailGate.Applies(route,tick)?fullTailGate.Step(route,cur,rawRf!):null;if(fullOwned!=null)fullTail++;
        var idleOwned=idleGate!=null&&idleGate.Applies(route,tick)?idleGate.Step(route,cur,rawRf):null;
        if(hasAttack){
            n=fr.GetProperty("native");c=fr.GetProperty("contact");geo=fr.GetProperty("geometry");var a=ex.Attack!;
            Eq(a.State,N(n,"state"),id+" state");Eq(a.Time,N(n,"time"),id+" time");Eq(a.Anim,N(n,"anim"),id+" anim");Eq(a.Air,N(n,"air"),id+" air");Eq(a.Move,S(n,"move"),id+" move");Eq(a.Facing,N(n,"facing"),id+" facing");Eq(L(a.Once),L(Ints(n,"once")),id+" persistence");
            var nv=Ints(n,"vars");var nf=Uints(n,"fvarBits");int seed=N(n,"seed");
            if(!ex.Ledger.Consumed){
                var key=(route.Replace(".log.gz",""),tick);
                if(!authority.TryGetValue(key,out var derived))throw new Exception(id+" source-computed positive input absent before contact/return");
                Eq(used.Add(key),true,id+" one computed input per body");
                Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(derived.Before),id+" independently computed cursor custody");
                Eq(derived.Facts.Seed,seed,id+" continuous source RNG at actual geometry");
                Eq(derived.Facts.RoundState,N(n,"roundState"),id+" round state");
                for(int i=0;i<60;i++)if(derived.Known[i])Eq(derived.Facts.Bank.Vars[i],nv[i],id+" carried known slot "+i);
                Eq(L(derived.Facts.Bank.Floats.Select(BitConverter.SingleToUInt32Bits)),L(nf),id+" carried float bank");
                if(tick==start){
                    Eq(initialBank.Receipt.Seed,seed,id+" independently derived first seed");
                    Eq(L(initialBank.Vars),L(derived.Facts.Bank.Vars),id+" independently derived first bank");
                }
                af=derived.Facts;ownedInputs++;
            }else {
                // The first due tick now derives its banks; later postcontact roots remain exterior.
                // The existing host owns pending payment and receiver reaction.
                af=due?.Attack??frozenOwned?.Attack??thawOwned?.Attack??recoveryOwned?.Attack??idleOwned?.Attack??new(seed,new SourceOpeningBank(nv,nf.Select(BitConverter.UInt32BitsToSingle).ToArray()),0,N(n,"roundState"));
                if(due!=null)ownedDue++;else if(frozenOwned!=null)ownedFrozen++;else if(thawOwned!=null)ownedThaw++;else if(recoveryOwned!=null)ownedRecovery++;else if(idleOwned!=null)ownedIdle++;else exteriorAfter++;
            }
        }
        var frame=approachOracle.Frame(route,tick);
        Eq(cur.Peer!=null,frame.HasValue,id+" owned precontact peer");
        var pf=frame.HasValue?approachOracle.Facts(frame.Value):null;var eco=frame.HasValue?approachOracle.Economy(frame.Value):null;
        var rf=rawRf;if(due!=null){rf=dueGate!.LinkReceiver(due,rf!);}else if(frozenOwned!=null){rf=frozenGate!.LinkReceiver(frozenOwned,rf!);}else if(thawOwned!=null){rf=thawGate!.LinkReceiver(thawOwned,rf!);}else if(recoveryOwned!=null){rf=recoveryGate!.LinkReceiver(recoveryOwned,rf!);}else if(idleOwned!=null){rf=idleOwned.ReceiverInput;}else if(fullOwned!=null){rf=fullOwned.ReceiverInput;}else if(tailOwned!=null){rf=tailOwned.ReceiverInput;}
        var input=new SourceCrouchApproachExchangeFacts(af,pf,eco,rf);
        if(ex.Ledger.Pending!=null){
            Refuse(()=>host.Step(cur,input with{Peer=priorPeer,Economy=priorEconomy}),id+" reject post-contact approach facts");
            Refuse(()=>host.Step(cur,input with{Receiver=null}),id+" reject missing due receiver");
        }
        var linked=host.Step(cur,input);var step=linked.Exchange;if(due!=null){dueGate!.Verify(due,step);frozenGate?.Begin(route,due,step);}else if(frozenOwned!=null){frozenGate!.Verify(frozenOwned,step);}else if(thawOwned!=null){thawGate!.Verify(thawOwned,step);}else if(recoveryOwned!=null){recoveryGate!.Verify(recoveryOwned,step);idleGate?.Begin(recoveryOwned,step);if(tailGate!=null)tailGate.Begin(recoveryOwned,step);if(fullTailGate!=null)fullTailGate.Begin(recoveryOwned,step,ex.Attack!.State,cur.AttackX);}else if(idleOwned!=null){idleGate!.Verify(idleOwned,step);}else if(tailOwned!=null){tailGate!.Verify(tailOwned,step);if(fullOwned!=null)fullTailGate!.Verify(fullOwned,step);}
        if(frame.HasValue){approachOracle.Observe(route,tick,frame.Value,cur.Peer!,linked);priorPeer=pf;priorEconomy=eco;}
        if(linked.Offer!=null&&fr.TryGetProperty("receiver",out var rec)){initial=rec.GetProperty("initial");
            Eq(linked.Offer.PeerAnim,N(rec,"previousAnim"),id+" computed preceding animation");
            Eq(linked.Offer.PeerPhysics,S(rec,"previousPhysics"),id+" computed preceding physics");}
        var restored=JsonSerializer.Deserialize<SourceCrouchApproachExchangeCursor>(JsonSerializer.Serialize(cur))!;var linkedReplay=host.Step(restored,input);var replay=linkedReplay.Exchange;
        Eq(JsonSerializer.Serialize(linked),JsonSerializer.Serialize(linkedReplay),id+" whole approach/exchange restore");restores++;
        if(hasAttack){
            attacks++;var a=step.Attack??throw new Exception(id+" missing attack");
            var ext=step.AttackExternal!;Eq(ext.Hitpause,B(n,"hitpause"),id+" contact-owned freeze");Eq(ext.Contact,N(n,"contact"),id+" derived age");Eq(ext.Hit,N(n,"hit"),id+" derived hit");Eq(ext.Guarded,N(n,"guarded"),id+" derived guard");Eq(ext.Reversed,N(n,"reversed"),id+" derived reversed");Eq(ext.PeerMove,S(n,"peerMove"),id+" receiver-owned prior move");
            if(ext.Hitpause)frozen++;
            Eq(a.Body.State,N(n,"expectedState"),id+" ordered destination");Eq(a.Body.Seed,N(n,"expectedSeed"),id+" rng");Eq(L(a.Body.Fired),L(Ints(n,"direct")),id+" sites");Eq(L(a.Body.Once),L(Ints(n,"expectedOnce")),id+" once");Eq(a.Body.Move,S(n,"expectedMove"),id+" move result");if(!ex.Ledger.Consumed){
                var derived=authority[(route.Replace(".log.gz",""),tick)];
                var expected=Ints(n,"expectedVars");
                for(int i=0;i<60;i++)if(derived.Known[i])Eq(a.Body.Bank.Vars[i],expected[i],id+" computed bank output "+i);
                Eq(JsonSerializer.Serialize(a.Body),JsonSerializer.Serialize(derived.Body),id+" complete computed source result in actual exchange");
                Eq(JsonSerializer.Serialize(a.Attack),JsonSerializer.Serialize(derived.After),id+" next computed attack cursor");
                Eq(L(a.Body.RngDraws.Select(d=>$"{d.Before}:{d.After}")),L(derived.Body.RngDraws.Select(d=>$"{d.Before}:{d.After}")),id+" computed positive RNG request custody");
                Eq(L(a.Body.Hits.Select(h=>h.Fall)),L(derived.Body.Hits.Select(h=>h.Fall)),id+" non-wire fall flag custody");
                foreach(var h in derived.Body.Hits){
                    if(h.ClearsPriorHitDef){sourceActive=null;sourceClears++;}
                    else {sourceActive=h.Definition;sourceArms++;}
                }
                if(a.Attack!=null){
                    var contact=step.Contact??throw new Exception(id+" missing actual source ledger");
                    Eq(JsonSerializer.Serialize(contact.ActiveBefore),JsonSerializer.Serialize(sourceActive),id+" independently carried source HitDef lifecycle in actual geometry");
                    sourceLedgerChecks++;
                }
                if(step.Contact?.Pending!=null){ownedContact++;Eq(derived.After!=null,true,id+" contact before return");}
                if(a.Attack==null){ownedWhiff++;Eq(step.Contact,null,id+" no geometry after whiff return");}
            }else {
                if(due==null&&frozenOwned==null&&thawOwned==null&&recoveryOwned==null&&idleOwned==null)Eq(L(a.Body.Bank.Vars),L(Ints(n,"expectedVars")),id+" exterior postcontact vars");else {var evars=Ints(n,"expectedVars");var known=due?.Known??frozenOwned?.Known??thawOwned?.Known??recoveryOwned?.Known??idleOwned!.Known;for(int i=0;i<60;i++)if(known[i])Eq(a.Body.Bank.Vars[i],evars[i],id+" source frozen bank "+i);}
                foreach(var h in a.Body.Hits.Where(h=>h.ClearsPriorHitDef)){
                    Eq(h.Site,3,id+" actual empty-attribute clear controller");
                    if(step.Contact is {} ledgerStep){
                        Eq(ledgerStep.ActiveBefore,null,id+" consumed HitDef cleared");
                        Eq(ledgerStep.BeforeTargets.Length,0,id+" clear target ledger before");
                        Eq(ledgerStep.AfterTargets.Length,0,id+" clear target ledger after");
                    }
                    postcontactClears++;
                }
            }if(frozenOwned==null&&thawOwned==null&&recoveryOwned==null&&idleOwned==null)Eq(L(a.Body.Bank.Floats.Select(BitConverter.SingleToUInt32Bits)),L(Uints(n,"expectedFvarBits")),id+" floats");else {var floats=Uints(n,"expectedFvarBits");for(int i=0;i<40;i++)if((frozenOwned?.FloatKnown??thawOwned?.FloatKnown??recoveryOwned?.FloatKnown??idleOwned!.FloatKnown)[i])Eq(BitConverter.SingleToUInt32Bits(a.Body.Bank.Floats[i]),floats[i],id+" frozen known float"+i);}Eq(L(a.Body.RngDraws.Select(x=>$"{x.Before}:{x.After}")),L(n.GetProperty("draws").EnumerateArray().Select(x=>$"{x[0].GetInt32()}:{x[1].GetInt32()}")),id+" RNG draw");Eq(L(a.Body.RngDraws.Select(x=>$"{x.Before}:{x.After}")),L(replay.Attack!.Body.RngDraws.Select(x=>$"{x.Before}:{x.After}")),id+" restored RNG requests");
            var hs=n.GetProperty("hits").EnumerateArray().ToArray();Eq(a.Body.Hits.Length,hs.Length,id+" HitDef count");for(int j=0;j<hs.Length;j++){Eq(a.Body.Hits[j].Site,N(hs[j],"site"),id+" HitDef belongs");Eq(L(a.Body.Hits[j].AttrStages),L(Ints(hs[j],"attrs")),id+" attrs");}
            var end=fr.GetProperty("end");if(a.Attack!=null){Eq(a.Attack.State,N(end,"state"),id+" committed state");Eq(a.Attack.Time,N(end,"time"),id+" committed time");Eq(a.Attack.Anim,N(end,"anim"),id+" committed anim");Eq(a.Attack.Air,N(end,"air"),id+" committed AIR");Eq(a.Attack.Move,S(end,"moveText"),id+" committed move");}
            else {var p=a.Posture?.Frame??throw new Exception(id+" no real return");Eq(p.State,N(end,"state"),id+" standing posture handoff");Eq(p.Time,N(end,"time"),id+" return clock");Eq(p.Animation,N(end,"anim"),id+" return animation");Eq(p.Control,B(end,"ctrl"),id+" return control");returns++;}
            if(c.ValueKind!=JsonValueKind.Null){var r=step.Contact??throw new Exception(id+" missing contact ledger");Eq(r.ActiveBefore?.Attr??0,N(c,"attr"),id+" ledger attr");Eq(L(r.BeforeTargets),L(Ints(c,"beforeLedger")),id+" before target");Eq(L(r.AfterTargets),L(Ints(c,"afterLedger")),id+" after target");var pending=c.GetProperty("pending");Eq(r.Pending!=null,pending.ValueKind!=JsonValueKind.Null,id+" actual contact receipt");if(r.Pending!=null){contacts++;Eq(r.Pending.Outcome,N(c,"nativeResult"),id+" outcome");Eq(r.Pending.AttackerPause,N(pending,"attackerPause"),id+" pause receipt");Eq(r.Pending.Damage,N(pending,"damage"),id+" damage");Eq(r.Pending.GetPower,N(pending,"getPower"),id+" getpower");Eq(r.Pending.GivePower,N(pending,"givePower"),id+" givepower");}var paid=c.GetProperty("payment");Eq(r.Paid!=null,paid.ValueKind!=JsonValueKind.Null,id+" actual paid receipt");if(r.Paid!=null){payments++;Eq(L(new[]{r.Paid.AttackerLife,r.Paid.AttackerPower,r.Paid.ReceiverLife,r.Paid.ReceiverPower}),L(paid.EnumerateArray().Select(x=>x.GetInt32())),id+" paid once");
                var rb=step.ReceiverBefore??throw new Exception(id+" payment did not seed receiver");var sh=rb.Shake??throw new Exception(id+" missing admission");
                Eq(rb.Life,r.Paid.ReceiverLife,id+" receiver life linked");Eq(sh.State,N(initial,"state"),id+" receiver initial state");Eq(sh.Time,N(initial,"time"),id+" receiver initial time");Eq(sh.Anim,N(initial,"anim"),id+" receiver initial anim");Eq(sh.Facing,N(initial,"face"),id+" receiver facing");Eq(sh.Shake,N(initial,"shake"),id+" receiver initial freeze");Eq(sh.HitTime,N(initial,"hitTime"),id+" receiver initial hit clock");Eq(sh.GroundType,N(initial,"hitType"),id+" receiver hit type");Eq(sh.ReactionAnim,N(initial,"hitAnim"),id+" receiver hit anim");Eq(sh.Fall,B(initial,"fall"),id+" receiver fall");Eq(sh.Type,S(initial,"typeText"),id+" receiver initial posture");Eq(sh.Physics,S(initial,"physicsText"),id+" receiver initial physics");Eq(sh.Move,S(initial,"moveText"),id+" receiver initial move");Eq(sh.Control,B(initial,"ctrl"),id+" receiver initial control");}}
            else Eq(step.Contact,null,id+" no collision after real return");
        }else Eq(step.Attack,null,id+" no synthesized attack after return");
        Eq(step.Receiver!=null,hasReceive,id+" receiver custody");if(hasReceive){oracle.Observe(route,tick,step.ReceiverBefore!,step.Receiver!);if(hasAttack)shared++;}
        ticks++;cur=linked.Next;
    }
    Eq(cur,null,route+" both actors handed off");epochs++;
}
prefixOracle.Finish();bankOracle.Finish();leadingOracle.Finish();approachOracle.Finish();oracle.Finish();Eq(epochs,32,"epochs");Eq(attacks,1048,"source attack ticks including return");Eq(frozen,264,"frozen ticks");Eq(contacts,24,"real contacts");Eq(payments,24,"real payments");Eq(returns,32,"real attack returns");Eq(restores,ticks,"whole cursor every tick");Eq(ticks,1290,"unique joint chronological ticks");Eq(shared,666,"simultaneous owned actor ticks");Eq(refusals,240,"unsupported clock/approach facts and missing receiver refused");
Console.WriteLine($"Q232-T EXCHANGE PASS: {epochs} exchanges; {ticks} host ticks/{restores} restores; {attacks} attacker, 908 receiver, {shared} concurrent; {contacts} real contacts and {payments} payments; {checks} checks, {refusals} refuses.");

Eq(ownedInputs,346,"source-computed positive inputs in real exchange");
Eq(used.Count,authority.Count,"no unconsumed precontact input");
Eq(ownedContact,24,"computed HitDef geometry first contacts");
Eq(ownedWhiff,8,"computed whiff returns");
Eq(ownedDue,dueGate==null?0:24,"source-computed first due attack inputs");
Eq(ownedFrozen,frozenGate==null?0:240,"source-computed remaining frozen inputs");
Eq(ownedThaw,thawGate==null?0:48,"source-computed thawed shake inputs");
Eq(exteriorAfter,attacks-ownedInputs-ownedDue-ownedFrozen-ownedThaw-ownedRecovery-ownedIdle,"explicit exterior postcontact attack inputs");
Eq(ownedIdle,idleGate==null?0:44,"Q242 actual idle roots");if(args.Length>=58){absence!.Finish();Eq(receiverOnly-ownedTail,0,"Q244 scoped receiver latch coverage");tailGate!.Finish();}if(fullTailGate!=null){Eq(receiverOnly-fullTail,0,"Q246 full receiver root ownership");fullTailGate.Finish();}if(idleGate!=null)Eq(exteriorAfter,0,"Q242 requires source-owned postcontact idle roots");
Eq(ownedRecovery,recoveryGate==null?0:346,"source-computed H recovery inputs");dueGate?.Finish();frozenGate?.Finish();thawGate?.Finish();recoveryGate?.Finish();idleGate?.Finish();
Console.WriteLine($"Q232 LINK PASS: {ownedInputs} source-computed body inputs, {ownedContact} first contacts, {ownedWhiff} whiff returns; {payments} actual next-update settlements and full admitted receiver sequence; {ownedDue} source-computed first due attacker inputs; {ownedFrozen} source-computed remaining frozen inputs; {ownedThaw} source-computed thawed shake inputs; {ownedRecovery} source-computed recovery inputs; {ownedIdle} source-computed idle return inputs; {exteriorAfter} exterior postcontact attacker inputs; {ownedTail} source-computed receiver-only recovery latches; {receiverOnly-fullTail} exterior receiver-only full root inputs; {sourceArms} source arms, {sourceClears} explicit clears, {sourceLedgerChecks} actual HitDef ledger comparisons; {postcontactClears} authored postcontact empty-attribute clears with exterior banks.");
