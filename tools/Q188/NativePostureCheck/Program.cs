using NewKOF.BattleCore.Combat;
using System.Text.Json;
using System.Security.Cryptography;

const string NativeDigest="86248d7f070ec07fbbb8553ba8755260e0e696ee776cdbde0aaa58ba4f15e25d";
const string CasesDigest="a71d6eca1ec870a8dcd3e1dcd1affa127cb4f17cd4975e83e7ada02459d65bca";
var body=SourceAuthoredPostureBodyProgram.Parse(File.ReadAllBytes(args[0]));
var casesBytes=File.ReadAllBytes(args[1]);
if(Convert.ToHexString(SHA256.HashData(casesBytes)).ToLowerInvariant()!=CasesDigest)
    throw new Exception("Unproved native body projection");
using var doc=JsonDocument.Parse(casesBytes);
var root = doc.RootElement;
if(root.GetProperty("nativeDigest").GetString()!=NativeDigest||root.GetProperty("rounds").GetInt32()!=2)
    throw new Exception("Unproved native proof");
var cases=root.GetProperty("cases");
if(cases.GetArrayLength()!=5506)throw new Exception("Incomplete native cases");
int checks=0,targets=0,animations=0;
var unique=new HashSet<string>();
foreach(var c in cases.EnumerateArray())
{
    int N(string k)=>c.GetProperty(k).GetInt32();
    uint U(string k)=>c.GetProperty(k).GetUInt32();
    int? May(string k)=>c.GetProperty(k).ValueKind==JsonValueKind.Null?null:N(k);
    string S(string k)=>c.GetProperty(k).GetString()!;
    bool B(string k)=>c.GetProperty(k).GetBoolean();
    string id=$"{S("route")}:{N("seat")}:{N("tick")}:{N("seq")}";
    if(!unique.Add(id))throw new Exception("Duplicate native body "+id);
    void Eq<T>(T actual,T expected,string field)
    {
        if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"{id} {field}: got {actual}, expected {expected}");
        checks++;
    }
    // Sprite priority is absent from native Q182 observations; provide a legal
    // source-domain value, but do not claim a native priority comparison.
    var frame=new SourceAuthoredPostureFrame(N("state"),N("time"),S("stateType"),S("physics"),N("animation"),N("animTime"),B("control"),0,U("velocityX"));
    var result=body.Evaluate(frame);
    Eq(string.Join(',',result.FiredSites),string.Join(',',c.GetProperty("sites").EnumerateArray().Select(e=>e.GetInt32())),"ordered native controller sites");
    Eq(result.TargetState,May("targetState"),"immediate native state target");
    Eq(result.ChangeAnimation,May("changeAnimation"),"immediate native animation target");
    Eq(result.Frame.VelocityX,U("expectedVelocityX"),"native body velocity binary32");
    Eq(result.Frame.Control,B("expectedControl"),"native immediate control");
    if(result.TargetState!=null)targets++;
    if(result.ChangeAnimation!=null)animations++;
}
Console.WriteLine(JsonSerializer.Serialize(new{nativeBodies=unique.Count,checks,targets,animations,sourceBodyOnly=true,nativeClockInputs=true,productionHost=false,fullCharacter=false}));
