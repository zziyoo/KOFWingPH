using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var p=SourceActualNeutralProgram.Parse(doc);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,60));
int steps=0,restores=0,punchHits=0,kickHits=0,returns=0,walks=0,rejects=0,sessions=0,switches=0,capRejects=0;
void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("invalid mixed route accepted");}
float X(FighterState f)=>BitConverter.UInt32BitsToSingle(f.SourceActualNeutralHost!.Root.PositionX);
for(int first=0;first<2;first++)for(int initial=0;initial<2;initial++)for(int seed=1;seed<=4;seed++)
{
 int profile=first==0?200:230;float start=profile==200?78:120;
 var sim=Make();var state=sim.CreateActualNeutralStart(-start/2,start/2,seed,new int[60],new int[60]);
 var damage=new int[2];var powers=new int[2];int attacker=initial,phase=0,nextStart=3,walkEnd=-1,count=0;
 bool forward=false;int lastProfile=0;
 for(int t=0;t<450;t++)
 {
   InputBits Input(int seat)=>seat!=attacker?0:phase==0&&t==nextStart?(profile==200?InputBits.LightPunch:InputBits.LightKick):
       phase==2&&t<walkEnd?((seat==0)==forward?InputBits.Right:InputBits.Left):0;
   var input=new FrameInput(t,Input(0),Input(1));var bytes=BattleCheckpoint.Write(state);
   var step=sim.Step(state,input);var again=Make().Step(BattleCheckpoint.Read(bytes),input);
   Check(BattleCheckpoint.Write(step.State).SequenceEqual(BattleCheckpoint.Write(again.State))&&step.Events.SequenceEqual(again.Events),"mixed restore");
   Check(BattleCheckpoint.Write(state).SequenceEqual(bytes),"prior mutated");steps++;restores++;
   int expectedRandom=state.Fighters.Sum(f=>{
       var root=f.SourceActualNeutralHost!.Root;var raw=input.ForPlayer(f.Id);bool dir=raw is InputBits.Right or InputBits.Left;
       int clock=root.State is 0 or 20&&(dir!=(root.State==20))?0:root.Time;
       return f.HitstopRemainingFrames>0?0:clock==1?3:1;
   })+step.Events.Count(e=>e.Type==BattleEventType.SourceActualSoundRequested&&e.ActualSound?.Group==10);
   Check(step.State.SourceRandom!.Value.Draws-state.SourceRandom!.Value.Draws==expectedRandom,"mixed shared random");
   state=step.State;
   Check(JsonNode.Parse(BattleCheckpoint.Write(state))!["RootSchema"]!.GetValue<string>()=="Q48/C/ActualNormalSetSession","set tag");
   foreach(var hit in step.Events.Where(e=>e.Type==BattleEventType.Hit))
   {
      int amount=profile==200?30:35,ap=profile==200?21:24,rp=profile==200?18:21;
      Check(hit.Amount==amount&&hit.SourceFighterId==attacker&&hit.TargetFighterId==1-attacker&&hit.MoveId=="source-state-"+profile,"mixed debit owner");
      damage[1-attacker]+=amount;powers[attacker]+=ap;powers[1-attacker]+=rp;
      if(profile==200)punchHits++;else kickHits++;
   }
   for(int i=0;i<2;i++){
      var f=state.Fighter(i);Check(f.Health==1200-damage[i]&&f.Power==powers[i],"mixed cumulative ledger");
      if(f.SourceActualNeutralHost!.Root.State==20)walks++;
   }
   var a=state.Fighter(attacker).SourceActualNeutralHost!.Root;var d=state.Fighter(1-attacker).SourceActualNeutralHost!.Root;
   if(phase==0&&t==nextStart)
   {
       Check(a.State==profile&&step.Events.Any(e=>e.Type==BattleEventType.MoveStarted&&e.MoveId=="source-state-"+profile),"actual mixed command");
       if(lastProfile!=0&&lastProfile!=profile)switches++;
       lastProfile=profile;phase=1;
   }
   if(phase==1&&d.Hit is {Clock.Reaction.TerminalRequested:true})
   {
      count++;returns++;Check(a.State==0&&d.State==0,"mixed full return");
      if(count==4){phase=3;nextStart=t+1;}
      else
      {
         profile=profile==200?230:200;
         if(seed%2==0)attacker=1-attacker;
         float gap=X(state.Fighter(1))-X(state.Fighter(0)),target=profile==200?78:120;
         forward=gap>target;int n=(int)MathF.Round(MathF.Abs(gap-target)/(forward?2.8f:2.4f));
         Check(n>0&&n<40,"unproved approach");
         phase=2;walkEnd=t+1+n;nextStart=walkEnd+40;
      }
   }
   if(phase==2&&t==walkEnd+39)
   {
      float gap=X(state.Fighter(1))-X(state.Fighter(0));
      Check(profile==200?gap>=72&&gap<=85:gap>=110&&gap<=130,"mixed gap "+gap);
      phase=0;
   }
   if(phase==3&&t==nextStart)
   {
      Check(damage.Sum()==130&&powers.Sum()==168&&state.Fighters.All(f=>f.SourceActualNeutralHost!.Root.Session is {Count:4}&&f.SourceActualNeutralHost.Root.Hit==null),"mixed ledger final");
      var ledger=state.Fighter(0).SourceActualNeutralHost!.Root.Session!;
      Check(ledger.Select(h=>h.Boundary.SourceSite).Distinct().Count()==2,"lost distinct sites");
      var node=JsonNode.Parse(BattleCheckpoint.Write(state))!;
      var altered=node.DeepClone();
      for(int i=0;i<2;i++)altered["Fighters"]![i]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Session"]![0]!["Boundary"]!["SourceSite"]=ledger[1].Boundary.SourceSite;
      Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(altered.ToJsonString())),new(t+1,0,0)));
      // An actual fifth overlap in the other profile still belongs to
      // the same four-contact cap, rather than a fresh per-profile cap.
      int fifth=profile==200?230:200;
      float distance=X(state.Fighter(1))-X(state.Fighter(0)),target=fifth==200?78:120;
      bool ahead=distance>target;int n=(int)MathF.Round(MathF.Abs(distance-target)/(ahead?2.8f:2.4f));
      var cap=state;
      for(int i=0;i<n+40+(fifth==200?2:4);i++)
      {
         var raw=i<n?((attacker==0)==ahead?InputBits.Right:InputBits.Left):i==n+40?(fifth==200?InputBits.LightPunch:InputBits.LightKick):0;
         var command=new FrameInput(cap.Frame,attacker==0?raw:0,attacker==1?raw:0);
         var before=BattleCheckpoint.Write(cap);var tail=sim.Step(cap,command);var replay=Make().Step(BattleCheckpoint.Read(before),command);
         Check(BattleCheckpoint.Write(tail.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&tail.Events.SequenceEqual(replay.Events),"mixed cap replay");
         steps++;restores++;cap=tail.State;
      }
      byte[] last=BattleCheckpoint.Write(cap);
      try{sim.Step(cap,new(cap.Frame,0,0));throw new Exception("fifth mixed overlap accepted");}
      catch(ArgumentException ex){Check(ex.Message=="Actual contact session limit reached.","wrong mixed cap rejection "+ex.Message);rejects++;}
      Check(BattleCheckpoint.Write(cap).SequenceEqual(last),"fifth overlap mutated prior");
      capRejects++;sessions++;break;
   }
 }
 Check(count==4,"four mixed contacts");
}
// Explicitly isolate cross-button history, not just active-state mismatch.
var idle=Make().CreateActualNeutralStart(-120,120,1,new int[60],new int[60]);
var host=Make();
Reject(()=>host.Step(idle,new(0,InputBits.LightPunch|InputBits.LightKick,0)));
idle=host.Step(idle,new(0,InputBits.LightPunch,0)).State;
var wrongHistory=JsonNode.Parse(BattleCheckpoint.Write(idle))!;
wrongHistory["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["Punch"]!["LastProfile"]=230;
Reject(()=>host.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(wrongHistory.ToJsonString())),new(1,0,0)));
for(int t=1;t<14;t++)idle=host.Step(idle,new(t,0,0)).State;
Check(idle.Fighter(0).SourceActualNeutralHost!.Root.State==0,"whiff idle");
Reject(()=>host.Step(idle,new(14,InputBits.LightKick,0)));
var foreign=JsonNode.Parse(doc.GetRawText())!;
foreign["profiles"]![1]!["archiveSha256"]=new string('0',64);
Reject(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(foreign.ToJsonString()).RootElement));
var changedGlobals=JsonNode.Parse(doc.GetRawText())!;
changedGlobals["profiles"]![1]!["states"]![0]!["controllers"]![0]!["line"]=999999;
Reject(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(changedGlobals.ToJsonString()).RootElement));
if(args.Length>=3)
{
  foreach(string f in args.Skip(1).Take(2))
  {
    var single=BattleSimulation.ForActualNeutral(SourceActualNeutralProgram.Parse(JsonDocument.Parse(File.ReadAllText(f)).RootElement),new StageDefinition(-600,600,0,60));
    var detached=single.CreateActualNeutralStart(-120,120,1,new int[60],new int[60]);
    Reject(()=>Make().Step(detached,new(0,0,0)));
    var set=Make().CreateActualNeutralStart(-120,120,1,new int[60],new int[60]);
    Reject(()=>single.Step(set,new(0,0,0)));
  }
}
Check(sessions==16&&punchHits==32&&kickHits==32&&returns==64&&switches==48,"mixed coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,punchHits,kickHits,returns,walks,rejects,sessions,switches,capRejects}));
