using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
var bytes=File.ReadAllBytes(Path.Combine(args[0],"source-action-bank.json"));
SourceActionBank Parse(byte[] b)=>SourceActionBank.Parse(b,Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant());
var bank=Parse(bytes);
if(args.Contains("--compat")){Console.WriteLine($"PASS previous bank parsed states={bank.States.Count}");return;}
if(args.Contains("--actual"))
{
 if(!new[]{5610,5611,5612,5613,5614,5615,5616,5692}.All(bank.BorrowedReactionCandidates.Contains))
    throw new Exception("Terry authored borrowed body family not preserved");
 Console.WriteLine($"PASS actual parsed states={bank.States.Count}, candidates={string.Join(",",bank.BorrowedReactionCandidates)}");
 return;
}
if(!bank.BorrowedReactionCandidates.SequenceEqual(new[]{6000,6001})||bank.States.Contains(6002)||bank.States.Contains(7000))throw new Exception("borrowed graph wrong");
void Reject(Action<JsonObject> rewrite)
{
 var root=JsonNode.Parse(bytes)!.AsObject();rewrite(root);
 try{_ = Parse(JsonSerializer.SerializeToUtf8Bytes(root));throw new Exception("unreachable H body accepted");}
 catch(ArgumentException e)when(e.Message.Contains("borrowed reaction reachability")){Console.WriteLine($"PASS rejected disconnected body: {e.Message}");}
}
JsonObject State(JsonObject root,int n)=>root["states"]!.AsArray().Single(x=>x!["state"]!.GetValue<int>()==n)!.AsObject();
Reject(root=>State(root,9000)["controllers"]![0]!["values"]!.AsObject().Remove("p2stateno"));
Reject(root=>State(root,6000)["controllers"]![2]!["kind"]="selfstate");
Reject(root=>State(root,9000)["controllers"]![0]!["values"]!["p2getp1state"]=JsonNode.Parse("{\"kind\":\"number\",\"value\":\"0\",\"args\":[]}"));
var select=new SourceActionSelection(bank.Archive,bank.CommandSource,6000,Definition:bank.Definition,DefinitionSource:bank.DefinitionSource);
var origin=new SourceActionOrigin(0,0,"S","I","N",false,1,0,0,0,0,0,bank.Profile.PowerMax,
 Enumerable.Range(0,60).ToDictionary(i=>i,_=>0),Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f),0,0,SourceRandomState.Begin(1));
var facts=new SourceActionFacts(0,default,Commands:[],Life:bank.Profile.Life,LifeMax:bank.Profile.Life,RoundState:2,PalNo:1,GameTime:0,AutoTurn:false,Alive:true)
 {Reaction=new(0,5,0,0,10,3,2,0,0,0,.5f,false,true){FallFacts=new(true,4,0,30,null,-3.5f)}};
try{bank.BeginSelected(select,origin,facts);throw new Exception("foreign candidate treated as live own state");}
catch(SourceActionRefusedException e)when(e.Message.Contains("ground reaction state authority")){Console.WriteLine("PASS candidate remains non-executable as own state");}
Console.WriteLine("PASS source-derived borrowed candidate graph and parse verification");
