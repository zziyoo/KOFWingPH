using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;

static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var bank=Path.Combine(args[0],"banks");var terry=Read(Path.Combine(bank,"4"));var kriz=Read(Path.Combine(bank,"0"));
if(args.Contains("--floor-proof-only")){Need(terry.Actions.BorrowedFloorExit(5621) is {Target:5622},"source 5622 animation prefix before floor reset");return;}
int onlyAt=Array.IndexOf(args,"--case");int only=onlyAt>=0?int.Parse(args[onlyAt+1]):-1;int index=-1;
foreach(bool swap in new[]{false,true})
foreach(K button in new[]{K.A,K.B})
foreach(float space in new[]{34f,112f}){
 index++;if(only>=0&&only!=index)continue;
 if(args.Contains("--first")&&(swap||button!=K.A||space!=34))continue;
 int seat=swap?1:0;
 var p=new SourceImportedRoundProgram(swap?kriz:terry,swap?terry:kriz,new(-160,160));
 K[] grant=[K.Up,K.None,K.Up,K.Down,K.None,K.Down,K.Up,K.Down];
 K[] kain=[K.Down,K.None,K.Down,K.Up,K.None,K.Up,K.Down,K.Up];
 var options=new K[35];Array.Copy(grant,0,options,0,8);Array.Copy(kain,0,options,11,8);Array.Copy(grant,0,options,22,8);options[34]=K.Start;
 var inputs=options.Select(k=>new SourceTrainingModeInput(swap?K.None:k,swap?k:K.None)).ToArray();
 var trace=new List<byte[]>();var sounds=new List<int>();
 var c=p.PrepareTrainingRound(-space,space,1,swap?1:10,swap?10:1,inputs,f=>{
  trace.Add(SourceImportedRoundCheckpoint.Capture(f.After));
  sounds.AddRange(f.Sounds.Where(x=>x.Seat==seat&&x.Effect.Values["value.group"].AsInt==14).Select(x=>x.Effect.Values["value.number"].AsInt));
 });
 var trace2=new List<byte[]>();
 var replayPrep=p.PrepareTrainingRound(-space,space,1,swap?1:10,swap?10:1,inputs,f=>trace2.Add(SourceImportedRoundCheckpoint.Capture(f.After)));
 Need(trace.Count==43&&trace2.Count==43&&trace.Zip(trace2).All(x=>x.First.SequenceEqual(x.Second))&&SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replayPrep)),"exact preparation replay");
 var actor=swap?c.Right:c.Left;
 Need(actor.Palette==10&&actor.Action.Execution.Variables["var(10)"]==2&&c.Meters!=null&&c.Continuity!=null&&sounds.SequenceEqual(new[]{10,11,10,1}),"native mode and prepared handoff");
 Console.WriteLine($"PREP {swap} {button} {space} frame={c.Left.Action.Frame} mode={actor.Action.Execution.Variables["var(10)"]} sounds={string.Join(',',sounds)}");
 K fwd=swap?K.Left:K.Right,back=swap?K.Right:K.Left;
 K[] starter=[back,back|K.Down,K.Down,K.Down|fwd,fwd,button];
 K[] follow=[fwd,K.None,fwd,button,K.None];
 bool complete=false;int previous=-1,entry=-1,follow1=-1,follow2=-1;var states=new List<int>();
 for(int t=0;t<360;t++){
  int st=(swap?c.Right:c.Left).Action.State;
  if(st!=previous){states.Add(st);previous=st;Console.WriteLine($"STATE t={t} {st}");}
  if(st==(button==K.A?1550:1560)&&entry<0){entry=t;follow1=t+4;}
  if(st==(button==K.A?1551:1561)&&follow2<0)follow2=t+4;
  K held=t>=12&&t-12<starter.Length?starter[t-12]:K.None;
  if(follow1>=0&&t>=follow1&&t-follow1<follow.Length)held=follow[t-follow1];
  if(follow2>=0&&t>=follow2&&t-follow2<follow.Length)held=follow[t-follow2];
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);
  var step=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"live rollback");
  if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"BLOCK {swap} {button} {space} t={t} {step.Reason} roots={c.Left.Action.State}/{c.Left.Action.Y}/{c.Left.Action.VelocityY}/{c.Left.Action.BorrowedStateOwner} {c.Right.Action.State}/{c.Right.Action.Y}/{c.Right.Action.VelocityY}/{c.Right.Action.BorrowedStateOwner}");Console.WriteLine(JsonSerializer.Serialize(step.Decisions));throw new Exception("prepared live route refused");}
  c=step.After;
  var a=(swap?c.Right:c.Left);var d=(swap?c.Left:c.Right);
  Need(a.Palette==10&&a.Action.Execution.Variables["var(10)"]==2,"preserve original mode and palette");
  if(t>24&&entry>=0&&a.Action.State==0&&d.Action.State==0&&a.Action.Control&&d.Action.Control){
   Console.WriteLine($"FULL {swap} {button} {space} frames={t+1} paid={c.Continuity!.Paid.Count} states={string.Join(',',states)}");complete=true;break;}
 }
 Need(complete&&entry>=0&&follow2>=0&&states.Contains(1552),"authentic starter and both followups");
}
