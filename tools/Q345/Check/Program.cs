using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
var bytes=File.ReadAllBytes(Path.Combine(args[0],"source-action-bank.json"));
var b=SourceActionBank.Parse(bytes,Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
var select=new SourceActionSelection(b.Archive,b.CommandSource,5000,Definition:b.Definition,DefinitionSource:b.DefinitionSource);
var origin=new SourceActionOrigin(0,0,"S","I","N",false,1,0,0,0,0,0,b.Profile.PowerMax,
  Enumerable.Range(0,60).ToDictionary(i=>i,_=>0),Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f),0,0,SourceRandomState.Begin(1));
var observation=new SourceActionReactionFacts(0,5,0,0,10,3,2,0,0,0,.5f,false,true);
var facts=new SourceActionFacts(0,default,Commands:[],Life:b.Profile.Life,LifeMax:b.Profile.Life,RoundState:2,PalNo:1,GameTime:0,AutoTurn:false,Alive:true);
foreach(var (recover,elapsed,expected,canRecover) in new[]{(true,0,1,0),(true,4,1,1),(false,4,2,0)})
{
 var f=facts with{Reaction=observation with{FallFacts=new(recover,4,elapsed,30,null,-3.5f)}};
 var result=b.BeginSelected(select,origin,f);var vals=result.After.Execution.Variables;
 if(vals["var(10)"]!=expected||vals["var(11)"]!=canRecover)throw new Exception("raw flag conflated with elapsed eligibility");
 var saved=JsonSerializer.SerializeToUtf8Bytes(result.After);
 var restored=JsonSerializer.Deserialize<SourceActionCursor>(saved)!;
 var next=b.Step(result.After,f with{GameTime=1});var replay=b.Step(restored,f with{GameTime=1});
 if(!JsonSerializer.SerializeToUtf8Bytes(next.After).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(replay.After)))throw new Exception("rollback");
 Console.WriteLine($"PASS recover={recover} elapsed={elapsed} flag={expected} canRecover={canRecover}");
}
try{b.BeginSelected(select,origin,facts with{Reaction=observation});throw new Exception("missing provenance treated as default");}
catch(SourceActionRefusedException e)when(e.Message.Contains("ghv.fall.recover")){Console.WriteLine($"PASS missing fall facts refused: {e.Message}");}

var resetSelection=select with{State=5120};
var resetFacts=facts with{Reaction=observation with{FallFacts=new(true,4,4,30,null,-3.5f)}};
if(args.Contains("--unsupported-color"))
{
 try{b.BeginSelected(resetSelection,origin,resetFacts);throw new Exception("unexpected get-up color mutation");}
 catch(SourceActionRefusedException e)when(e.Message.Contains("recovery PalFX scope")){Console.WriteLine($"PASS non-reset PalFX refused: {e.Message}");}
 return;
}
var reset=b.BeginSelected(resetSelection,origin,resetFacts);
if(reset.Effects.SingleOrDefault(e=>e.Kind=="palfx") is not {} r||r.State!=5120||r.Time!=0||r.Values.Count!=1||r.Values["time"].AsInt!=1)throw new Exception("missing palette reset");
try{b.BeginSelected(resetSelection,origin,resetFacts with{Reaction=null});throw new Exception("missing fall receipt");}
catch(SourceActionRefusedException e)when(e.Message.Contains("recovery PalFX scope")){Console.WriteLine($"PASS missing receipt refused: {e.Message}");}
Console.WriteLine("PASS get-up one-tick neutral PalFX receipt without visual state claim");
