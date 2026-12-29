using NewKOF.BattleCore.Combat;
using System.Text.Json;
using System.Security.Cryptography;

var product=File.ReadAllBytes(args[0]);
var selector=SourceCrouchNormalSelector.Parse(product,SourceCrouchNormalSelector.Fingerprint);
int assertions=0;
void Eq<T>(T actual,T expected,string why)
{
    assertions++;
    if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"{why}: expected {expected}, got {actual}");
}
void Refuse(Action action,string why)
{
    try {action();} catch(ArgumentException){assertions++;return;}
    throw new Exception("Did not refuse "+why);
}
var neutral=new SourceCrouchSelectorFacts(11,"C",true,2,-1,0,false,true,["holddown"],[0,0,0,0]);
Eq(selector.Select(neutral),null,"no normal");
foreach(var (name,target,site) in new[]{("x",400,74),("y",410,75),("a",430,76),("b",440,77)})
{
    Eq(selector.Select(neutral with {Commands=["holddown",name]}),new SourceCrouchSelection(site,target),"direct command "+name);
    Eq(selector.Select(neutral with {Commands=[name]}),null,"no down");
    var h=new int[4];h[new[]{0,2,1,3}[site-74]]=1;
    Eq(selector.Select(neutral with {HelperBank=h}),new SourceCrouchSelection(site,target),"helper only "+name);
}
Eq(selector.Select(neutral with{Commands=["holddown","b","x"]}),new SourceCrouchSelection(74,400),"ordered competing commands");
Eq(selector.Select(neutral with{Commands=["holddown","b"],HelperBank=[0,0,1,0]}),new SourceCrouchSelection(75,410),"ordered earlier helper");
Eq(selector.Select(neutral with{HelperBank=null}),null,"missing helper");
Refuse(()=>selector.Select(neutral with{PrefixAccepted=false}),"unowned earlier prefix");
Refuse(()=>selector.Select(neutral with{State=10}),"unproved posture");
Refuse(()=>selector.Select(neutral with{Control=false}),"unproved cancel");
Refuse(()=>selector.Select(neutral with{Hitpause=true}),"unproved pause");
Refuse(()=>selector.Select(neutral with{Var59=1}),"AI root");
Refuse(()=>selector.Select(neutral with{HelperBank=[1]}),"invalid helper length");
var corrupt=(byte[])product.Clone();corrupt[^2]^=1;
Refuse(()=>SourceCrouchNormalSelector.Parse(corrupt,SourceCrouchNormalSelector.Fingerprint),"mutated source");
int entries=0,nativeCases=0,restores=0,banks=0;
if(args.Length==4)
{
    byte[] bytes=File.ReadAllBytes(args[1]);
    Eq(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),"7e64ef6c267a0a74e557fc0bea9219bc7f94f72337e6646a7713c78d189c7ef1","exact native selector projection");
    using var projected=JsonDocument.Parse(bytes);
    Eq(projected.RootElement.GetProperty("parentDigest").GetString(),"226711ee69b2223dd4531de43e22acea2cad2ce3a549b20505ecd675644227af","Q191 parent");
    Eq(projected.RootElement.GetProperty("rounds").GetInt32(),2,"native repeats");
    var body=SourceGroundNormalBodyProgram.ParseCrouch(File.ReadAllBytes(args[2]),SourceGroundNormalBodyProgram.CrouchFingerprint);
    byte[] old=File.ReadAllBytes(args[3]);
    Eq(Convert.ToHexString(SHA256.HashData(old)).ToLowerInvariant(),"6336a2625333e9bc9feb962f5228bff5f17485a96e12910491e7d3b036465e10","Q191 exact prior body");
    using var previous=JsonDocument.Parse(old);
    int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    int[] Ints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    uint[] Uints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
    var oldEntry=previous.RootElement.GetProperty("cases").EnumerateArray().Where(c=>N(c,"time")==0)
        .ToDictionary(c=>(S(c,"route"),N(c,"seat"),N(c,"tick"),N(c,"seq")));
    foreach(var c in projected.RootElement.GetProperty("cases").EnumerateArray())
    {
        string id=$"{S(c,"route")}:{N(c,"seat")}:{N(c,"tick")}";
        var f=new SourceCrouchSelectorFacts(N(c,"state"),S(c,"type"),c.GetProperty("control").GetBoolean(),N(c,"roundState"),
            N(c,"var59"),N(c,"var2"),c.GetProperty("hitpause").GetBoolean(),c.GetProperty("prefixAccepted").GetBoolean(),
            c.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()!).ToArray(),
            c.GetProperty("helperBank").ValueKind==JsonValueKind.Null?null:Ints(c,"helperBank"));
        var exp=c.GetProperty("expected");
        SourceCrouchSelection? expected=exp.ValueKind==JsonValueKind.Null?null:new(N(exp,"site"),N(exp,"state"));
        Eq(selector.Select(f),expected,id+" native ordered selection");
        var restored=JsonSerializer.Deserialize<SourceCrouchSelectorFacts>(JsonSerializer.Serialize(f))!;
        Eq(selector.Select(restored),expected,id+" restored source input");restores++;nativeCases++;
        if(expected==null)continue;
        var prior=oldEntry[(S(c,"route"),N(c,"seat"),N(c,"tick"),N(exp,"bodySeq"))];
        var bank=new SourceOpeningBank(Ints(c,"vars"),Uints(c,"fvarBits").Select(BitConverter.UInt32BitsToSingle).ToArray());
        var e=selector.Enter(f,body,bank,N(c,"seed"),N(c,"facing"),Ints(c,"config").Single(),S(c,"peerMove"))??throw new Exception(id+" entry was not linked");
        Eq(e.Selection,expected,id+" actual entry selection");
        Eq(e.Input.State,N(prior,"state"),id+" source entry state");Eq(e.Input.Anim,N(prior,"anim"),id+" source animation");
        Eq(e.Input.Seed,N(prior,"seed"),id+" source entry RNG");Eq(e.Input.Air,N(prior,"air"),id+" entry AIR");
        Eq(body.AnimTime(e.Input.Anim,e.Input.Air),N(exp,"bodyAnimTime"),id+" source AIR duration");
        Eq(e.Body.State,N(prior,"expectedState"),id+" first body destination");
        Eq(e.Body.Move,S(prior,"expectedMove"),id+" first body move type");
        Eq(e.Body.Seed,N(prior,"expectedSeed"),id+" first body seed");
        Eq(string.Join(',',e.Body.Fired),string.Join(',',Ints(prior,"direct")),id+" source controller order");
        Eq(string.Join(',',e.Body.Once),string.Join(',',Ints(prior,"expectedOnce")),id+" source persistence");
        for(int i=0;i<60;i++){Eq(e.Body.Bank.Vars[i],Ints(prior,"expectedVars")[i],id+" first body var "+i);banks++;}
        for(int i=0;i<40;i++){Eq(BitConverter.SingleToUInt32Bits(e.Body.Bank.Floats[i]),Uints(prior,"expectedFvarBits")[i],id+" first body fvar "+i);banks++;}
        Eq(e.Body.Hits.Length,prior.GetProperty("hits").GetArrayLength(),id+" first body hit definitions");
        entries++;
    }
    Eq(entries,32,"all real entry links");
}
Console.WriteLine(JsonSerializer.Serialize(new{assertions,nativeCases,entries,restores,banks,sourceOnly=true,fullHost=false}));
