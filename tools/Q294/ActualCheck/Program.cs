using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static InputBits Translate(int native){InputBits input=0;foreach(var (mask,button) in new[]{(2,InputBits.Down),(4,InputBits.Left),(8,InputBits.Right),(16,InputBits.LightKick),(32,InputBits.HeavyKick),(128,InputBits.LightPunch),(256,InputBits.HeavyPunch)})if((native&mask)!=0)input|=button;return input;}
var bundle=new Bundle(args[0]);var source=bundle.LoadBorrowed(File.ReadAllBytes(args[1]),File.ReadAllBytes(args[2]),File.ReadAllBytes(args[3]),File.ReadAllBytes(args[6]),File.ReadAllBytes(args[7]));
var products=Directory.GetFiles(args[4],"*.bank.json");
var zpath=products.Single(p=>p.Contains("Zero"));var kpath=products.Single(p=>p.Contains("Krizalid"));
(SourceCommandBank,SourceOrderedSelection) Bank(string path){var b=File.ReadAllBytes(path);var bank=SourceCommandBank.Parse(b,Hash(b));var w=File.ReadAllBytes(path.Replace(".bank.json",".selection.json"));return (bank,SourceOrderedSelection.Parse(w,Hash(w),bank));}
var z=Bank(zpath);var k=Bank(kpath);int frames=0,checkedChoices=0,selected=0,matched=0,refused=0,restores=0,invalid=0;var gaps=new Dictionary<string,int>();
foreach(var path in Directory.GetFiles(args[5],"*.gz").Order()){
 var key=Path.GetFileNameWithoutExtension(path).Split('-');int owner=int.Parse(key[1]),gap=int.Parse(key[2]);
 var stage=new StageDefinition(-160,160,0,0);var sim=BattleSimulation.ForMixedOwnedBattle(source,owner,stage);var live=sim.CreateOwnedBattleStart(-(gap/2),gap-gap/2,1);
 var banks=owner==0?new[]{z,k}:new[]{k,z};var clocks=banks.Select(x=>x.Item1.Begin()).ToArray();
 using var fs=File.OpenRead(path);using var gz=new GZipStream(fs,CompressionMode.Decompress);using var rd=new StreamReader(gz);
 while(rd.ReadLine() is string line){if(!line.StartsWith("Q80 "))continue;
  var wr=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);int frame=int.Parse(wr[1]);if(frame>450)break;
  var fields=wr.Skip(2).ToDictionary(w=>w.Split('=',2)[0],w=>w.Split('=',2)[1].Split('/'));
  int[] physical=owner==0?fields["input"].Select(int.Parse).ToArray():fields["input"].Select(int.Parse).Reverse().ToArray();
  Check(live.Frame==frame,"source frame drift");var choices=new SourceRouteChoice?[2];
  for(int s=0;s<2;s++){var host=live.Fighter(s).SourceActualNeutralHost!;clocks[s]=banks[s].Item1.Step(clocks[s],new((SourceCommandKeys)physical[s],host.Root.Facing));}
  bool eligible=physical.All(x=>(x&15)==0)&&live.Fighters.All(f=>f.SourceActualNeutralHost is {Root.State:0,Root.ContactFreeze:0,OwnedRound.Control:true,OwnedRound.Match.Clock.Phase:2});
  if(eligible){for(int s=0;s<2;s++){
   var facts=sim.ReadStandingSourceRouteFacts(live,s,banks[s].Item1);
   var choice=banks[s].Item2.Select(banks[s].Item1,clocks[s],facts);choices[s]=choice;
   if(choice.Status==SourceRouteStatus.Refused){refused++;string why=choice.Reason??"unknown";gaps[why]=gaps.GetValueOrDefault(why)+1;continue;}
   checkedChoices++;if(choice.Status==SourceRouteStatus.Selected)selected++;
   if(frame%31==0){try{sim.ReadStandingSourceRouteFacts(live,s,banks[1-s].Item1);throw new Exception("foreign CMD bank accepted");}catch(ArgumentException){invalid++;}}
   if(frame%11==0){var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(live));var again=sim.ReadStandingSourceRouteFacts(restored,s,banks[s].Item1);var repeated=banks[s].Item2.Select(banks[s].Item1,clocks[s],again);Check(repeated.Status==choice.Status&&repeated.State==choice.State&&repeated.VariableWrites.SequenceEqual(choice.VariableWrites),"restore drift");restores++;}
  }}
  var step=sim.Step(live,new FrameInput(frame,Translate(physical[0]),Translate(physical[1])));live=step.State;
  for(int s=0;s<2;s++){
   var actual=live.Fighter(s).SourceActualNeutralHost!;var native=fields[s==owner?"A":"D"];
   Check(actual.Root.State==int.Parse(native[0])&&actual.Root.Time==int.Parse(native[1]),"historical native state/clock mismatch");
   if(eligible&&choices[s] is {Status:SourceRouteStatus.Selected,State:int target}){Check(actual.Root.State==target,$"actual choice mismatch {path} {s} {frame} expected {target} actual {actual.Root.State}");matched++;}
   if(eligible&&choices[s] is {Status:SourceRouteStatus.None}&&physical[s]!=0)Check(actual.Root.State==0,$"physical button dispatched without source selection {path} {s} {frame}");
  }
  frames++;
 }
}
Console.WriteLine($"actual host/native matching frames={frames}, selected={selected}, matched={matched}, accepted={checkedChoices}, refused={refused}, restores={restores}, rejected wrong bank={invalid}");foreach(var p in gaps)Console.WriteLine($"gap {p.Key}: {p.Value}");Check(frames>0&&checkedChoices>0&&restores>0&&selected>0&&matched==selected&&refused==0&&invalid>0,"no actual selection proof");
