using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
// Proof adapter: actual authored input and result, never an observed future body.
public sealed record SourcePrecontactInput(SourceCrouchExchangeAttackFacts Facts,SourceCrouchAttackCursor Before,SourceGroundNormalResult Body,SourceCrouchAttackCursor? After,bool[] Known);
public sealed record SourcePrecontactFrontier(int Tick,int Seed,SourceCrouchRootBankChain.QuietCarry[] Seats);
public static class PrecontactAuthority
{
    public static Dictionary<(string Route,int Tick),SourcePrecontactInput> Compute(string[] args,Dictionary<string,SourcePrecontactFrontier>? frontiers=null)
    {
var entriesOut = new Dictionary<(string Route,int Tick), SourcePrecontactInput>();
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
var program=SourceCrouchRootBankChain.Parse(File.ReadAllBytes(args[0]),File.ReadAllBytes(args[1]),File.ReadAllBytes(args[2]));
byte[] raw=File.ReadAllBytes(args[3]);if(Hash(raw)!="8931d562834c703f58b3a0f85a31fd6fa54acb55026bacb18a682a059fee313b")throw new Exception("Unreviewed dual native projection");
static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
static int[] I(JsonElement e)=>e.EnumerateArray().Select(x=>x.GetInt32()).ToArray();
static uint[] U(JsonElement e)=>e.EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
static float F(JsonElement e,string k)=>BitConverter.UInt32BitsToSingle(e.GetProperty(k).GetUInt32());
static string L<T>(IEnumerable<T>x)=>string.Join(',',x);
int frames=0,checks=0,knownI=0,knownF=0,draws=0,restores=0,handoffs=0;HashSet<int> unknownI=[],unknownF=[];
void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
var det=new DetectorGate(args[4],args[5],File.ReadAllBytes(args[6]),File.ReadAllBytes(args[7]),File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),File.ReadAllBytes(args[0]),args[3]);
byte[] sourceOpening=File.ReadAllBytes(args[10]);program.ProvePreContactContinuation(sourceOpening,File.ReadAllBytes(args[15]),File.ReadAllBytes(args[12]));int comparedCarry=0,carryFrames=0,firstBodies=0,activeBodies=0,contactEnds=0,whiffs=0;
var selector=SourceCrouchNormalSelector.Parse(File.ReadAllBytes(args[11]),SourceCrouchNormalSelector.Fingerprint);
var attackBody=SourceGroundNormalBodyProgram.ParseCrouch(File.ReadAllBytes(args[12]),SourceGroundNormalBodyProgram.CrouchFingerprint);
var entryBytes=File.ReadAllBytes(args[13]);Eq(Hash(entryBytes),"c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f","original first-body native projection");
using var nativeEntry=JsonDocument.Parse(entryBytes);
var clock=new SourceCrouchAttackClock(selector,attackBody,new SourceAuthoredPostureHost(SourceAuthoredPostureBodyProgram.Parse(File.ReadAllBytes(args[14]))));
var entries=nativeEntry.RootElement.GetProperty("epochs").EnumerateArray().ToDictionary(x=>S(x.GetProperty("entry"),"route").Replace(".log.gz",""),x=>x.Clone());
using var doc=JsonDocument.Parse(raw);Eq(N(doc.RootElement,"rounds"),2,"two independent source observations");
foreach(var scene in doc.RootElement.GetProperty("cases").EnumerateArray())
{
    string route=S(scene,"route");var rows=scene.GetProperty("frames").EnumerateArray().ToArray();int seed=N(rows[0],"seed");
    var prior=new SourceCrouchRootBankChain.QuietCarry?[2];SourceCrouchAttackCursor? cursor=null;
    var epoch=entries[route];var bodyByTick=epoch.GetProperty("frames").EnumerateArray().ToDictionary(x=>N(x.GetProperty("native"),"tick"),x=>x.Clone());
    int attacker=route[0]-'0';
    foreach(var n in rows)
    {
        int t=N(n,"tick"),seat=N(n,"seat");string at=$"{route}:{t}:seat{seat}";
        Eq(seed,N(n,"seed"),at+" continuous global RNG input");
        var named=det.At(route,t,seat).Names;Eq(L(named.Order(StringComparer.Ordinal)),L(n.GetProperty("names").EnumerateArray().Select(x=>x.GetString()!)),at+" derived physical names");
        var f=new SourceCrouchRootBankFacts(N(n,"state"),N(n,"previous"),N(n,"time"),N(n,"anim"),N(n,"animTime"),S(n,"type"),S(n,"move"),B(n,"ctrl"),N(n,"face"),F(n,"x"),F(n,"y"),F(n,"vx"),F(n,"vy"),N(n,"life"),N(n,"power"),seed,I(n.GetProperty("bank")),U(n.GetProperty("floats")).Select(BitConverter.UInt32BitsToSingle).ToArray(),N(n,"peerState"),N(n,"peerTime"),S(n,"peerType"),S(n,"peerMove"),B(n,"peerCtrl"),N(n,"peerLife"),F(n,"peerX"),F(n,"peerY"),F(n,"peerVy"),named);
        if(cursor is {} attackCursor){
            if(seat==attacker){
                Eq(f.State,attackCursor.State,at+" derived active root state");Eq(f.Time,attackCursor.Time,at+" derived active root time");Eq(f.Anim,attackCursor.Anim,at+" derived active root animation");
                Eq(f.Move,attackCursor.Move,at+" derived active root movetype");Eq(f.Face,attackCursor.Facing,at+" derived active root facing");
                Eq(f.AnimTime,attackBody.AnimTime(attackCursor.Anim,attackCursor.Air),at+" derived active root animtime");
                f=f with{State=attackCursor.State,Time=attackCursor.Time,Anim=attackCursor.Anim,Move=attackCursor.Move,Face=attackCursor.Facing,AnimTime=attackBody.AnimTime(attackCursor.Anim,attackCursor.Air)};
            }else{
                Eq(f.PeerState,attackCursor.State,at+" derived peer active state");Eq(f.PeerTime,attackCursor.Time,at+" derived peer active time");Eq(f.PeerMove,attackCursor.Move,at+" derived peer active movetype");
                f=f with{PeerState=attackCursor.State,PeerTime=attackCursor.Time,PeerMove=attackCursor.Move};
            }
        }
        if(prior[seat] is {} prev){
            for(int i=0;i<60;i++)if(prev.Vars[i] is int v){Eq(v,f.PriorVars[i],at+" carried previous end int"+i);comparedCarry++;}
            for(int i=0;i<40;i++)if(prev.Floats[i] is float v){Eq(BitConverter.SingleToUInt32Bits(v),BitConverter.SingleToUInt32Bits(f.PriorFloats[i]),at+" carried previous end float"+i);comparedCarry++;}
            f=f with{PriorVars=prev.Vars.Select(v=>v??0).ToArray(),PriorFloats=prev.Floats.Select(v=>v??0).ToArray(),PriorKnown=prev.Vars.Select(v=>v.HasValue).ToArray(),PriorFloatKnown=prev.Floats.Select(v=>v.HasValue).ToArray()};
        }
        // Thereafter only carried known slots and computed RNG enter the root. The
        // initial bank per seat and root chronology/quiet admission remain exterior.
        if(frames==0){
            void Refuse(SourceCrouchRootBankFacts input,bool pre){try{program.ExecutePreContact(input,pre);throw new Exception("Unadmitted root accepted");}catch(ArgumentException){checks++;}}
            Refuse(f,false);Refuse(f with{State=5000},true);Refuse(f with{Y=-1},true);Refuse(f with{PeerState=400,PeerType="C",PeerMove="A",PeerCtrl=false,State=400,Type="C",Move="A",Ctrl=false},true);
        }
        var snap=JsonSerializer.Serialize(f);var r=program.ExecutePreContact(f,true);Eq(JsonSerializer.Serialize(r),JsonSerializer.Serialize(program.ExecutePreContact(JsonSerializer.Deserialize<SourceCrouchRootBankFacts>(snap)!,true)),at+" restore");restores++;
        Eq(r.Seed,N(n,"expectedSeed"),at+" pre-1 computed RNG");seed=r.Seed;
        var dd=n.GetProperty("draws").EnumerateArray().ToArray();Eq(r.Draws.Length,dd.Length,at+" draw count");
        for(int i=0;i<dd.Length;i++){Eq(r.Draws[i].Before,dd[i][1].GetInt32(),at+" before");Eq(r.Draws[i].After,dd[i][2].GetInt32(),at+" after");}draws+=dd.Length;
        Eq(L(r.Draws.Select(x=>x.Site)),"56,141,142",at+" RNG sites");
        var vi=I(n.GetProperty("expectedBank"));var vf=U(n.GetProperty("expectedFloats"));
        for(int i=0;i<60;i++)if(r.Vars[i] is int v){Eq(v,vi[i],at+" var"+i);knownI++;}else unknownI.Add(i);
        for(int i=0;i<40;i++)if(r.Floats[i] is float v){Eq(BitConverter.SingleToUInt32Bits(v),vf[i],at+" fvar"+i);knownF++;}else unknownF.Add(i);
        if(t!=366||seat!=route[0]-'0'){
            var carry=program.ContinuePreContactBank(f,r,det.At(route,t,seat).Write,sourceOpening,true);
            Eq(carry.Seed,r.Seed,at+" no hidden late RNG");
            Eq(Enumerable.Range(0,60).Where(i=>!carry.Vars[i].HasValue).All(i=>i is 1 or 36 or 37),true,at+" supported mask only");
            if(seat==attacker&&t>366){
                var nf=bodyByTick[t].GetProperty("native");var c=cursor??throw new Exception(at+" missing carried positive cursor");
                Eq(c.State,N(nf,"state"),at+" authored state input");Eq(c.Time,N(nf,"time"),at+" authored time input");Eq(c.Air,N(nf,"air"),at+" authored AIR input");Eq(c.Move,S(nf,"move"),at+" authored move input");Eq(c.Anim,N(nf,"anim"),at+" authored animation input");Eq(c.Facing,N(nf,"facing"),at+" authored facing input");Eq(L(c.Once),L(I(nf.GetProperty("once"))),at+" authored persistence input");
                Eq(carry.Seed,N(nf,"seed"),at+" continuous active body seed");var bank=new SourceOpeningBank(carry.Vars.Select(v=>v??0).ToArray(),carry.Floats.Select(v=>v??0).ToArray());
                Eq(Enumerable.Range(0,60).Where(i=>!carry.Vars[i].HasValue).All(i=>i is 1 or 36 or 37),true,at+" attack body no unresolved slot read");
                var vv=I(nf.GetProperty("vars"));var ff=U(nf.GetProperty("fvarBits"));
                for(int i=0;i<60;i++)if(carry.Vars[i].HasValue)Eq(bank.Vars[i],vv[i],at+" active entry int"+i);
                Eq(L(bank.Floats.Select(BitConverter.SingleToUInt32Bits)),L(ff),at+" active entry float bank");
                var exterior=new SourceCrouchAttackExternal(carry.Seed,bank,epoch.GetProperty("entry").GetProperty("config")[0].GetInt32(),2,f.PeerMove,false,0,0,0,0);
                var step=clock.Step(c,exterior);var result=step.Body;cursor=step.Attack;
                var known=carry.Vars.Select(v=>v.HasValue).ToArray();
                entriesOut.Add((route,t),new(new SourceCrouchExchangeAttackFacts(exterior.Seed,exterior.Bank,exterior.Config0,exterior.RoundState),c,result,step.Attack,known));
                var replay=clock.Step(JsonSerializer.Deserialize<SourceCrouchAttackCursor>(JsonSerializer.Serialize(c))!,JsonSerializer.Deserialize<SourceCrouchAttackExternal>(JsonSerializer.Serialize(exterior))!);
                Eq(JsonSerializer.Serialize(step),JsonSerializer.Serialize(replay),at+" active body restoration");
                Eq(result.State,N(nf,"expectedState"),at+" active result state");Eq(result.Move,S(nf,"expectedMove"),at+" active result move");Eq(result.Seed,N(nf,"expectedSeed"),at+" active result seed");
                Eq(L(result.Fired),L(I(nf.GetProperty("direct"))),at+" active sites");Eq(L(result.Once),L(I(nf.GetProperty("expectedOnce"))),at+" active persistence");Eq(L(result.RngDraws.Select(x=>$"{x.Before}:{x.After}")),L(nf.GetProperty("draws").EnumerateArray().Select(x=>$"{x[0].GetInt32()}:{x[1].GetInt32()}")),at+" active source RNG draws");
                var hits=nf.GetProperty("hits").EnumerateArray().ToArray();Eq(result.Hits.Length,hits.Length,at+" hitdef count");
                for(int i=0;i<hits.Length;i++){Eq(result.Hits[i].Site,N(hits[i],"site"),at+" hitdef site");Eq(L(result.Hits[i].AttrStages),L(I(hits[i].GetProperty("attrs"))),at+" hitdef attrs");}

                var ev=I(nf.GetProperty("expectedVars"));for(int i=0;i<60;i++)if(carry.Vars[i].HasValue)Eq(result.Bank.Vars[i],ev[i],at+" active output int"+i);
                Eq(L(result.Bank.Floats.Select(BitConverter.SingleToUInt32Bits)),L(U(nf.GetProperty("expectedFvarBits"))),at+" active output floats");
                carry=carry with{Vars=result.Bank.Vars.Select((v,i)=>carry.Vars[i].HasValue?(int?)v:null).ToArray(),Floats=result.Bank.Floats.Select((v,i)=>carry.Floats[i].HasValue?(float?)v:null).ToArray(),Seed=result.Seed};
                seed=result.Seed;activeBodies++;
            }
            Eq(L(carry.Writes),L(I(n.GetProperty("late"))),at+" computed quiet late bank sites");
            var ei=I(n.GetProperty("endBank"));var ef=U(n.GetProperty("endFloats"));
            for(int i=0;i<60;i++)if(carry.Vars[i] is int v)Eq(v,ei[i],at+" quiet end int"+i);
            for(int i=0;i<40;i++)if(carry.Floats[i] is float v)Eq(BitConverter.SingleToUInt32Bits(v),ef[i],at+" quiet end float"+i);
            prior[seat]=carry;carryFrames++;
        }else{
            var ei=entries[route].GetProperty("entry");var n0=entries[route].GetProperty("frames")[0].GetProperty("native");
            // Original first 78 guards are computed from the continuous masked bank
            // and physical input. Only native-observed unproved slots 36/37 are supplied
            // at the actual positive body (no observed state, result, or RNG is fed).
            var ks=r.Vars.Select(v=>v.HasValue).ToArray();var bank0=r.Vars.Select(v=>v??0).ToArray();
            var pf=new SourceCrouchPrefixRootFacts(f.State,f.Type,f.Ctrl,2,bank0,r.Power??N(n,"expectedPower"),r.Life??N(n,"expectedLife"),56+seat,true,ks);
            var selection=det.Select(route,seat,pf);Eq(selection.Site,I(n.GetProperty("late"))[0],at+" actual ordered selector");Eq(selection.Destination,N(n0,"state"),at+" actual selected state");
            Eq(ks[59]&&ks[2],true,at+" known selector latches");Eq(L(Enumerable.Range(0,60).Where(i=>!ks[i])),"36,37",at+" two explicit external bank slots");
            var observed=I(n.GetProperty("expectedBank"));bank0[36]=observed[36];bank0[37]=observed[37];
            var bank=new SourceOpeningBank(bank0,r.Floats.Select(v=>v??throw new Exception("Unproved positive float slot")).ToArray());
            Eq(L(bank.Vars),L(I(n0.GetProperty("vars"))),at+" actual first-body bank");Eq(L(bank.Floats.Select(BitConverter.SingleToUInt32Bits)),L(U(n0.GetProperty("fvarBits"))),at+" actual first-body float bank");Eq(r.Seed,N(n0,"seed"),at+" continuous first-body RNG");
            var bf=new SourceCrouchSelectorFacts(f.State,f.Type,f.Ctrl,2,bank0[59],bank0[2],false,true,named,selection.HelperLow);
            var actual=selector.Enter(bf,attackBody,bank,r.Seed,f.Face,ei.GetProperty("config")[0].GetInt32(),f.PeerMove)??throw new Exception("Missing authored first body");
            Eq(actual.Selection.State,selection.Destination,at+" source selection agreement");Eq(actual.Body.State,N(n0,"expectedState"),at+" body state");Eq(actual.Body.Seed,N(n0,"expectedSeed"),at+" body RNG output");Eq(L(actual.Body.Bank.Vars),L(I(n0.GetProperty("expectedVars"))),at+" body integer bank output");Eq(L(actual.Body.Bank.Floats.Select(BitConverter.SingleToUInt32Bits)),L(U(n0.GetProperty("expectedFvarBits"))),at+" body float output");Eq(L(actual.Body.Fired),L(I(n0.GetProperty("direct"))),at+" real first active controller sites");firstBodies++;
            cursor=new SourceCrouchAttackCursor(actual.Body.State,1,actual.Body.Anim,1,actual.Body.Move,f.Face,actual.Body.Once);clock.Validate(cursor);
            var firstCursor=clock.Begin(bf,f.Face)??throw new Exception(at+" no first source cursor");
            entriesOut.Add((route,t),new(new SourceCrouchExchangeAttackFacts(r.Seed,bank,ei.GetProperty("config")[0].GetInt32(),2),firstCursor,actual.Body,cursor,ks));
            prior[seat]=new SourceCrouchRootBankChain.QuietCarry(actual.Body.Bank.Vars.Select((v,i)=>ks[i]?(int?)v:null).ToArray(),actual.Body.Bank.Floats.Select(v=>(float?)v).ToArray(),[],actual.Body.Seed);seed=actual.Body.Seed;
        }
        frames++;
    }
    var frontier=scene.GetProperty("frontier");Eq(N(rows[^1],"tick"),N(frontier,"tick"),route+" actual frontier");
    if(B(frontier,"contact")){Eq(cursor!=null,true,route+" attack still present at contact");contactEnds++;}else{Eq(cursor==null,true,route+" actual whiff return");whiffs++;}
    if(frontiers!=null && B(frontier,"contact"))frontiers.Add(route,new(N(frontier,"tick"),seed,prior.Select(v=>v??throw new Exception("Unproved final carry")).ToArray()));
    handoffs++;
}
Eq(frames,1908,"source roots");Eq(draws,5724,"all authored draws");Eq(handoffs,32,"first selected roots");Eq(restores,frames,"restores");
Eq(carryFrames,1876,"nonselected late bank carries");Eq(firstBodies,32,"continuous first positive bodies");
Eq(contactEnds,24,"contact boundaries");Eq(whiffs,8,"whiff returns");Eq(activeBodies,314,"active bodies");Eq(L(unknownI.Order()),"1,36,37","explicit unresolved root masks");Eq(unknownF.Count,0,"complete float bank");
Console.WriteLine($"Q230 PRECONTACT PASS: {handoffs} routes, {frames} root steps/restores, {draws} ordered draws from one initial seed per route; {knownI} integer/{knownF} float derived values, unknown {L(unknownI.Order())}/{L(unknownF.Order())}, {checks} checks; {carryFrames} late bank/end carries, {comparedCarry} comparisons of computed prior-bank values; {firstBodies} computed first positive bodies, {activeBodies} further bodies, {contactEnds} contact endpoints, {whiffs} whiff returns.");

Eq(entriesOut.Count,346,"computed only positive inputs through contact/whiff");
return entriesOut;
    }
}
