using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
if(args.Length==3&&args[0] is "--round" or "--round-guard"){RunRound(args[1],args[2],args[0]=="--round-guard");return;}
var wire=File.ReadAllBytes(args[0]);
var bank=SourceActionBank.Parse(wire,Convert.ToHexString(SHA256.HashData(wire)).ToLowerInvariant());
void Need(bool b,string why){if(!b)throw new Exception(why);}
SourceActionSelection Sel(int id)=>new(bank.Archive,bank.CommandSource,id,Definition:bank.Definition,DefinitionSource:bank.DefinitionSource);
var origin=new SourceActionOrigin(0,0,"S","I","N",false,1,0,0,0,0,0,bank.Profile.PowerMax,
    Enumerable.Range(0,60).ToDictionary(i=>i,_=>0),Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f),0,0,SourceRandomState.Begin(1));
var enemy=new SourceActionSubject(0,999,4,0,"A","A",true,-1,100){NativeId=64,Alive=false,VelocityX=-2.5f};
var target=new SourceActionSubject(0,55,2,0,"H","S",false,-1,800){NativeId=91,Alive=true,VelocityX=1.25f};
var facts=new SourceActionFacts(0,default,Commands:[],Life:bank.Profile.Life,LifeMax:bank.Profile.Life,RoundState:2,
    PalNo:1,GameTime:0,AutoTurn:false,Alive:true,HitCounts:new(0,0,0),NativeActorId:17,
    Subjects:new(Enemies:[enemy],NearestEnemies:[enemy],TargetHitIds:[17]){Targets=[new(17,target)]});
var step=bank.BeginSelected(Sel(9000),origin,facts);
Need(step.After.Execution.Variables["var(1)"]==11&&step.After.Execution.Variables["var(2)"]==22&&step.After.Execution.Variables["var(3)"]==0,"target ID/actual target distinct from enemy");
Need(step.After.Floats[4]==-2.5f,"enemy velocity local sign");
Need(step.Effects.Any(e=>e.Kind=="assertspecial"&&e.Values["flag"].Text=="UNGUARDABLE"),"unguardable effect");
void Refuse(SourceActionFacts f,int state,string reason)
{
 try{bank.BeginSelected(Sel(state),origin,f);throw new Exception("expected refusal "+reason);}
 catch(SourceActionRefusedException e){Need(e.Message.Contains(reason),e.Message);}
}
Refuse(facts,9001,"target(99)");
Refuse(facts with{Subjects=facts.Subjects! with{Targets=[new(99,target)]}},9000,"target");
Refuse(facts with{Subjects=facts.Subjects! with{Targets=null}},9000,"target");
Refuse(facts with{Subjects=facts.Subjects! with{Enemies=[enemy with{VelocityX=null}]}},9000,"vel x");
Console.WriteLine("PASS synthetic target selector, wrong selector/unknown/contradictory inventory, enemy velocity and unguardable");

static void RunRound(string attacker,string receiver,bool guard)
{
 SourceUnifiedRootProgram Read(string dir)
 {
  byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
  var m=F("source-unified-root.json");
  return SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
 }
 var round=new SourceImportedRoundProgram(Read(attacker),Read(receiver),new(-160,160));
 var cursor=round.Begin(-35,35,1);
 bool captured=false,paid=false;
 for(int i=0;i<80;i++)
 {
  var input=new SourceImportedRoundInput(cursor.Left.Action.Frame,i==15?K.X:K.None,guard&&i>=15?K.Right:K.None);
  var step=round.StepAirCombat(cursor,input);
  var replay=round.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(cursor)),input);
  if(step.Status!=replay.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("rollback differs");
  if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception($"round {i} {step.Status}: {step.Reason}");
  cursor=step.After;
  if(cursor.Ground is {} g&&g.Receipt.Helper is {})
  {
   captured=true;
   if(g.Paid)
   {
    if(cursor.Left.Action.Execution.Variables["var(17)"]!=14||g.Receipt.Guarded!=guard||g.Receipt.Damage!=(guard?6:60)||cursor.Left.Action.Power!=(guard?21:42)||cursor.Right.Action.Power!=(guard?8:16)||
       cursor.Continuity!.Paid.Count!=1||cursor.Left.Action.HitCounts is not {Hits:0,Guards:0})throw new Exception($"independent receipt/parent write at {i}: {g.Receipt}, root var17={cursor.Left.Action.Execution.Variables["var(17)"]}");
    paid=true;
   }
  }
  if(paid&&cursor.Pair.Helpers!.Instances.All(h=>h.Birth.SourceId!=77)&&cursor.Left.Action.State==0&&(guard?cursor.Right.Action.Execution.MoveType=="I":cursor.Right.Action.State==0)&&cursor.Left.Action.Control&&cursor.Right.Action.Control)
  {
   if(cursor.Left.Action.Execution.Variables["var(18)"]!=1)throw new Exception("native target was not dropped after receiver recovery");
   Console.WriteLine($"PASS synthetic helper captured={captured} paid={paid} guard={guard} full recovery {i+1} ticks");
   return;
  }
 }
 throw new Exception($"helper did not recover, captured={captured} paid={paid}");
}
