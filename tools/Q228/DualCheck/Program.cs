using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
var program=SourceCrouchRootBankChain.Parse(File.ReadAllBytes(args[0]),File.ReadAllBytes(args[1]),File.ReadAllBytes(args[2]));
byte[] raw=File.ReadAllBytes(args[3]);if(Hash(raw)!="a21a34b9dd39991ab132c3fda1360635539ba3666a6ecffe44619b67c66b7b40")throw new Exception("Unreviewed dual native projection");
static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
static int[] I(JsonElement e)=>e.EnumerateArray().Select(x=>x.GetInt32()).ToArray();
static uint[] U(JsonElement e)=>e.EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
static float F(JsonElement e,string k)=>BitConverter.UInt32BitsToSingle(e.GetProperty(k).GetUInt32());
static string L<T>(IEnumerable<T>x)=>string.Join(',',x);
int frames=0,checks=0,knownI=0,knownF=0,draws=0,restores=0,handoffs=0;HashSet<int> unknownI=[],unknownF=[];
void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
var det=new DetectorGate(args[4],args[5],File.ReadAllBytes(args[6]),File.ReadAllBytes(args[7]),File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),File.ReadAllBytes(args[0]));
byte[] sourceOpening=File.ReadAllBytes(args[10]);program.ProveQuietContinuation(sourceOpening);int comparedCarry=0,carryFrames=0,firstBodies=0;
var selector=SourceCrouchNormalSelector.Parse(File.ReadAllBytes(args[11]),SourceCrouchNormalSelector.Fingerprint);
var attackBody=SourceGroundNormalBodyProgram.ParseCrouch(File.ReadAllBytes(args[12]),SourceGroundNormalBodyProgram.CrouchFingerprint);
var entryBytes=File.ReadAllBytes(args[13]);Eq(Hash(entryBytes),"c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f","original first-body native projection");
using var nativeEntry=JsonDocument.Parse(entryBytes);
var entries=nativeEntry.RootElement.GetProperty("epochs").EnumerateArray().ToDictionary(x=>S(x.GetProperty("entry"),"route").Replace(".log.gz",""),x=>x.Clone());
using var doc=JsonDocument.Parse(raw);Eq(N(doc.RootElement,"rounds"),2,"two independent source observations");
foreach(var scene in doc.RootElement.GetProperty("cases").EnumerateArray())
{
    string route=S(scene,"route");var rows=scene.GetProperty("frames").EnumerateArray().ToArray();int seed=N(rows[0],"seed");
    var prior=new SourceCrouchRootBankChain.QuietCarry?[2];
    foreach(var n in rows)
    {
        int t=N(n,"tick"),seat=N(n,"seat");string at=$"{route}:{t}:seat{seat}";
        Eq(seed,N(n,"seed"),at+" continuous global RNG input");
        var named=det.At(route,t,seat).Names;Eq(L(named.Order(StringComparer.Ordinal)),L(n.GetProperty("names").EnumerateArray().Select(x=>x.GetString()!)),at+" derived physical names");
        var f=new SourceCrouchRootBankFacts(N(n,"state"),N(n,"previous"),N(n,"time"),N(n,"anim"),N(n,"animTime"),S(n,"type"),S(n,"move"),B(n,"ctrl"),N(n,"face"),F(n,"x"),F(n,"y"),F(n,"vx"),F(n,"vy"),N(n,"life"),N(n,"power"),seed,I(n.GetProperty("bank")),U(n.GetProperty("floats")).Select(BitConverter.UInt32BitsToSingle).ToArray(),N(n,"peerState"),N(n,"peerTime"),S(n,"peerType"),S(n,"peerMove"),B(n,"peerCtrl"),N(n,"peerLife"),F(n,"peerX"),F(n,"peerY"),F(n,"peerVy"),named);
        if(prior[seat] is {} prev){
            for(int i=0;i<60;i++)if(prev.Vars[i] is int v){Eq(v,f.PriorVars[i],at+" carried previous end int"+i);comparedCarry++;}
            for(int i=0;i<40;i++)if(prev.Floats[i] is float v){Eq(BitConverter.SingleToUInt32Bits(v),BitConverter.SingleToUInt32Bits(f.PriorFloats[i]),at+" carried previous end float"+i);comparedCarry++;}
            f=f with{PriorVars=prev.Vars.Select(v=>v??0).ToArray(),PriorFloats=prev.Floats.Select(v=>v??0).ToArray(),PriorKnown=prev.Vars.Select(v=>v.HasValue).ToArray(),PriorFloatKnown=prev.Floats.Select(v=>v.HasValue).ToArray()};
        }
        // Thereafter only carried known slots and computed RNG enter the root. The
        // initial bank per seat and root chronology/quiet admission remain exterior.
        var snap=JsonSerializer.Serialize(f);var r=program.ExecuteQuiet(f);Eq(JsonSerializer.Serialize(r),JsonSerializer.Serialize(program.ExecuteQuiet(JsonSerializer.Deserialize<SourceCrouchRootBankFacts>(snap)!)),at+" restore");restores++;
        Eq(r.Seed,N(n,"expectedSeed"),at+" pre-1 computed RNG");seed=r.Seed;
        var dd=n.GetProperty("draws").EnumerateArray().ToArray();Eq(r.Draws.Length,dd.Length,at+" draw count");
        for(int i=0;i<dd.Length;i++){Eq(r.Draws[i].Before,dd[i][1].GetInt32(),at+" before");Eq(r.Draws[i].After,dd[i][2].GetInt32(),at+" after");}draws+=dd.Length;
        Eq(L(r.Draws.Select(x=>x.Site)),"56,141,142",at+" RNG sites");
        var vi=I(n.GetProperty("expectedBank"));var vf=U(n.GetProperty("expectedFloats"));
        for(int i=0;i<60;i++)if(r.Vars[i] is int v){Eq(v,vi[i],at+" var"+i);knownI++;}else unknownI.Add(i);
        for(int i=0;i<40;i++)if(r.Floats[i] is float v){Eq(BitConverter.SingleToUInt32Bits(v),vf[i],at+" fvar"+i);knownF++;}else unknownF.Add(i);
        if(t!=366||seat!=route[0]-'0'){
            var carry=program.ContinueQuietBank(f,r,det.At(route,t,seat).Write,sourceOpening);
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
        }
        frames++;
    }
    handoffs++;
}
Eq(frames,1264,"source roots");Eq(draws,3792,"all authored draws");Eq(handoffs,32,"first selected roots");Eq(restores,frames,"restores");
Eq(carryFrames,1232,"nonselected quiet carries");Eq(firstBodies,32,"continuous first positive bodies");
Console.WriteLine($"Q228 DUAL RNG PASS: {handoffs} routes, {frames} root steps/restores, {draws} ordered draws from one initial seed per route; {knownI} integer/{knownF} float derived values, unknown {L(unknownI.Order())}/{L(unknownF.Order())}, {checks} checks; {carryFrames} quiet end carries, {comparedCarry} comparisons of computed prior-bank values; {firstBodies} computed first positive bodies.");
