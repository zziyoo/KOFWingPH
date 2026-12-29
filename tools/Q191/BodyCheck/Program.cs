using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

const string Projection="6336a2625333e9bc9feb962f5228bff5f17485a96e12910491e7d3b036465e10";
var body=SourceGroundNormalBodyProgram.ParseCrouch(File.ReadAllBytes(args[0]),SourceGroundNormalBodyProgram.CrouchFingerprint);
var expectedBytes=File.ReadAllBytes(args[1]);
if(Convert.ToHexString(SHA256.HashData(expectedBytes)).ToLowerInvariant()!=Projection)throw new Exception("Unproved native crouch projection");
using var doc=JsonDocument.Parse(expectedBytes);var root=doc.RootElement;
var cases=root.GetProperty("cases");
int assertions=0,banks=0,restores=0,clears=0,ordinary=0,returns=0,guards=0,draws=0,rejections=0;
void Eq<T>(T a,T b,string n){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{n}: got {a}, expected {b}");assertions++;}
void Refuse(Action f,string n){try{f();}catch(ArgumentException){rejections++;return;}throw new Exception("Accepted "+n);}
Eq(cases.GetArrayLength(),1048,"actual native body count");
Eq(root.GetProperty("rounds").GetInt32(),2,"native repeat count");
SourceGroundNormalInput? captured=null;
foreach(var c in cases.EnumerateArray())
{
    int N(string k)=>c.GetProperty(k).GetInt32();string S(string k)=>c.GetProperty(k).GetString()!;bool B(string k)=>c.GetProperty(k).GetBoolean();
    int[] Ints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    uint[] Uints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
    string List<T>(IEnumerable<T> a)=>string.Join(',',a);
    string id=$"{S("route")}:{N("seat")}:{N("tick")}:{N("seq")}";
    var input=new SourceGroundNormalInput(N("state"),N("time"),N("anim"),N("air"),S("move"),N("facing"),N("seed"),
        new(Ints(c,"vars"),Uints(c,"fvarBits").Select(BitConverter.UInt32BitsToSingle).ToArray()),0,N("roundState"),S("peerMove"),B("hitpause"),N("contact"),N("hit"),N("guarded"),N("reversed"),Ints(c,"once"));
    captured??=input;
    Eq(body.AnimTime(input.Anim,input.Air),N("animTime"),id+" native AIR clock");
    byte[] saved=JsonSerializer.SerializeToUtf8Bytes(input);
    var result=body.Run(input);
    Eq(Convert.ToHexString(JsonSerializer.SerializeToUtf8Bytes(input)),Convert.ToHexString(saved),id+" input nonmutation");
    var restored=JsonSerializer.Deserialize<SourceGroundNormalInput>(saved)!;
    var replay=body.Run(restored);
    Eq(Convert.ToHexString(JsonSerializer.SerializeToUtf8Bytes(result)),Convert.ToHexString(JsonSerializer.SerializeToUtf8Bytes(replay)),id+" serialized body replay");restores++;
    Eq(List(result.Fired),List(Ints(c,"direct")),id+" native controller order");
    Eq(result.State,N("expectedState"),id+" native body destination");
    Eq(result.ReturnRequested,N("expectedState")==11,id+" native return request");if(result.ReturnRequested)returns++;
    Eq(result.Move,S("expectedMove"),id+" native move type");
    Eq(result.Seed,N("expectedSeed"),id+" native RNG seed");
    Eq(List(result.Once),List(Ints(c,"expectedOnce")),id+" persistent sites");
    var expectedVars=Ints(c,"expectedVars");var expectedFloats=Uints(c,"expectedFvarBits");
    for(int i=0;i<60;i++){Eq(result.Bank.Vars[i],expectedVars[i],id+" var "+i);banks++;}
    for(int i=0;i<40;i++){Eq(BitConverter.SingleToUInt32Bits(result.Bank.Floats[i]),expectedFloats[i],id+" fvar "+i);banks++;}
    var nativeDraws=c.GetProperty("draws").EnumerateArray().ToArray();Eq(result.RngDraws.Length,nativeDraws.Length,id+" RNG draws");
    for(int i=0;i<nativeDraws.Length;i++){
        Eq(result.RngDraws[i].Before,nativeDraws[i][0].GetInt32(),id+" RNG pre");Eq(result.RngDraws[i].After,nativeDraws[i][1].GetInt32(),id+" RNG post");draws++;
    }
    var hits=c.GetProperty("hits").EnumerateArray().ToArray();Eq(result.Hits.Length,hits.Length,id+" ordered HitDef count");
    for(int i=0;i<hits.Length;i++)
    {
        var native=hits[i];var actual=result.Hits[i];var h=actual.Definition;
        int I(string k)=>native.GetProperty(k).GetInt32();
        string FloatBits(float[] a)=>List(a.Select(BitConverter.SingleToUInt32Bits));
        string NativeBits(string k)=>List(native.GetProperty(k).EnumerateArray().Select(x=>BitConverter.SingleToUInt32Bits(x.GetSingle())));
        Eq(actual.Site,I("site"),id+" HitDef site");Eq(List(actual.AttrStages),List(Ints(native,"attrs")),id+" ordered attribute phases");
        Eq(h.Attr,I("attr"),id+" final attr");Eq(h.HitFlag,I("hitFlag"),id+" HitFlag");Eq(h.GuardFlag,I("guardFlag"),id+" GuardFlag");
        Eq(h.Damage,I("damage"),id+" damage payload");Eq(h.GuardDamage,I("chip"),id+" chip payload");
        Eq(List(new[]{h.GetPower,h.GivePower}),List(Ints(native,"hitPower")),id+" hit power payload");
        Eq(List(new[]{h.GetPower,h.GivePower}),List(Ints(native,"guardPower")),id+" guard power payload");
        Eq(List(h.Pause),List(Ints(native,"pause")),id+" pause payload");Eq(List(h.GuardPause),List(Ints(native,"guardPause")),id+" guard pause payload");
        Eq(h.GroundType,I("ground"),id+" ground reaction");Eq(h.Slide,I("slide"),id+" slide clock");Eq(h.HitTime,I("hitTime"),id+" hit clock");
        Eq(FloatBits(h.GroundVel),NativeBits("groundVel"),id+" ground binary32 velocities");Eq(FloatBits(h.AirVel),NativeBits("airVel"),id+" air binary32 velocities");
        Eq(h.Id,I("idHD"),id+" definition id");Eq(actual.Fall,native.GetProperty("fall").GetBoolean(),id+" fall definition");
        Eq(actual.ClearsPriorHitDef,h.Attr==0,id+" explicit attr reset");if(actual.ClearsPriorHitDef)clears++;else ordinary++;
    }
    if(input.Guarded>0)guards++;
}
Eq(clears,28,"native actual clear sites");Eq(ordinary,66,"native actual ordinary definitions");Eq(returns,32,"real body returns");
var sample=captured!;
Refuse(()=>SourceGroundNormalBodyProgram.ParseCrouch(File.ReadAllBytes(args[0]),SourceGroundNormalBodyProgram.Fingerprint),"foreign source pin");
Refuse(()=>SourceGroundNormalBodyProgram.Parse(File.ReadAllBytes(args[0]),SourceGroundNormalBodyProgram.CrouchFingerprint),"standing parser rejects crouch product");
Refuse(()=>body.Run(sample with{Reversed=1}),"unobserved reversal");Refuse(()=>body.Run(sample with{RoundState=3}),"out of round contact");
Refuse(()=>body.Run(sample with{Contact=5,Guarded=0,Hit=0}),"inconsistent native contact");Refuse(()=>body.Run(sample with{Once=[3]}),"nonpersistent HitDef forged cursor");
Refuse(()=>body.Run(sample with{State=200}),"foreign standing state");
var altered=File.ReadAllBytes(args[0]);altered[^2]^=1;
Refuse(()=>SourceGroundNormalBodyProgram.ParseCrouch(altered,SourceGroundNormalBodyProgram.CrouchFingerprint),"mutated admitted source product");
Console.WriteLine(JsonSerializer.Serialize(new{nativeBodies=cases.GetArrayLength(),assertions,banks,restores,returns,guards,draws,ordinary,clears,rejections,sourceBodyOnly=true,collisionOrPayment=false,fullCharacter=false}));
