using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var p=SourceActualNeutralProgram.Parse(JsonDocument.Parse(File.ReadAllText(args[0])).RootElement);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,30));
float X(FighterState f)=>BitConverter.UInt32BitsToSingle(f.SourceActualNeutralHost!.Root.PositionX);
int steps=0,hits=0,nearHits=0,farHits=0,walks=0,returns=0,sessions=0,rejects=0,capRejects=0;
for(int seed=1;seed<=4;seed++)for(int first=0;first<2;first++)for(int initial=0;initial<2;initial++){
 var sim=Make();int selected=first==0?205:200,seat=initial;
 float gap=first==0?43:65;
 var state=sim.CreateActualNeutralStart(-gap/2,gap/2,seed,new int[60],new int[60]);
 int nextStart=3,walkStart=-1,walkEnd=-1,last=3,count=0,phase=0;
 bool forward=false;
 var damage=new int[2];var power=new int[2];
 for(int t=0;t<550;t++){
   InputBits raw=phase==0&&t==nextStart?InputBits.LightPunch:phase==2&&t>=walkStart&&t<walkEnd?((seat==0)==forward?InputBits.Right:InputBits.Left):0;
   var input=new FrameInput(t,seat==0?raw:0,seat==1?raw:0);var before=BattleCheckpoint.Write(state);
   var result=sim.Step(state,input);var replay=Make().Step(BattleCheckpoint.Read(before),input);
   Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&result.Events.SequenceEqual(replay.Events),"session restore");
   Check(BattleCheckpoint.Write(state).SequenceEqual(before),"prior mutated");steps++;
   state=result.State;Check(JsonNode.Parse(BattleCheckpoint.Write(state))!["RootSchema"]!.GetValue<string>()=="Q57/C/ActualQuietNearFarSession","schema");
   foreach(var h in result.Events.Where(e=>e.Type==BattleEventType.Hit)){
      Check(h.Amount==23&&h.SourceFighterId==seat&&h.MoveId=="source-state-"+selected,"actual source debit");
      damage[1-seat]+=23;power[seat]+=16;power[1-seat]+=13;hits++;if(selected==205)nearHits++;else farHits++;
   }
   for(int i=0;i<2;i++){var f=state.Fighter(i);Check(f.Health==1000-damage[i]&&f.Power==power[i],"cumulative debit");if(f.SourceActualNeutralHost!.Root.State==20)walks++;}
   var a=state.Fighter(seat).SourceActualNeutralHost!.Root;var d=state.Fighter(1-seat).SourceActualNeutralHost!.Root;
   if(phase==0&&t==nextStart){Check(a.State==selected,"source selected profile "+a.State+" gap "+gap);last=t;phase=1;}
   if(phase==1&&d.Hit is {Clock.Reaction.TerminalRequested:true}){
      count++;returns++;Check(a.State==0&&d.State==0,"both return");
      if(count==4){phase=3;nextStart=t+1;}
      else{
         selected=selected==205?200:205;if(seed%2==0)seat=1-seat;
         gap=X(state.Fighter(1))-X(state.Fighter(0));float target=selected==205?42:64;
         forward=gap>target;int n=Math.Max(0,(int)MathF.Round((MathF.Abs(gap-target)-2.2f)/(forward?2.6f:2.5f)));
         walkStart=Math.Max(t+1,last+37);walkEnd=walkStart+n;nextStart=walkEnd+38;phase=2;
      }
   }
   if(phase==2&&t==nextStart-1){gap=X(state.Fighter(1))-X(state.Fighter(0));Check(selected==205?gap>=33&&gap<50:gap>=50&&gap<=71,"actual approach gap "+gap);phase=0;}
   if(phase==3&&t==nextStart){
      Check(state.Fighters.All(f=>f.SourceActualNeutralHost!.Root.Session is {Count:4}&&f.SourceActualNeutralHost.Root.Hit==null),"completed ledger");
      Check(damage.Sum()==92&&power.Sum()==116,"four payment totals");
      var ledger=state.Fighter(0).SourceActualNeutralHost!.Root.Session!;
      Check(ledger.Select(h=>h.Boundary.SourceSite).Distinct().Count()==2&&ledger.All(h=>h.VoiceRoll is >=0 and <=30),"owned contact and voice receipts");
      var node=JsonNode.Parse(BattleCheckpoint.Write(state))!;
      void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("bad session accepted");}
      foreach(string field in new[]{"SourceSite","VoiceRoll"}){
          var forged=node.DeepClone();
          for(int i=0;i<2;i++){
             var entry=forged["Fighters"]![i]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Session"]![0]!;
             if(field=="SourceSite")entry["Boundary"]!["SourceSite"]=ledger[1].Boundary.SourceSite;
             else entry["VoiceRoll"]=31;
          }
          Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forged.ToJsonString())),new(state.Frame,0,0)));
      }
      // Fifth overlap uses a different source profile, but the same global cap.
      var cap=state;int fifth=selected==205?200:205;gap=X(cap.Fighter(1))-X(cap.Fighter(0));float target=fifth==205?42:64;
      bool ahead=gap>target;int n=Math.Max(0,(int)MathF.Round((MathF.Abs(gap-target)-2.2f)/(ahead?2.6f:2.5f)));
      int begin=Math.Max(cap.Frame,last+37),release=begin+n,fire=release+38;
      while(cap.Frame<fire+2){
        int f=cap.Frame;var command=f>=begin&&f<release?((seat==0)==ahead?InputBits.Right:InputBits.Left):f==fire?InputBits.LightPunch:0;
        var input2=new FrameInput(f,seat==0?command:0,seat==1?command:0);var old=BattleCheckpoint.Write(cap);
        var tail=sim.Step(cap,input2);var restored=Make().Step(BattleCheckpoint.Read(old),input2);
        Check(BattleCheckpoint.Write(tail.State).SequenceEqual(BattleCheckpoint.Write(restored.State))&&tail.Events.SequenceEqual(restored.Events),"fifth prefix replay");steps++;cap=tail.State;
      }
      var immutable=BattleCheckpoint.Write(cap);
      try{sim.Step(cap,new(cap.Frame,0,0));throw new Exception("fifth hit accepted");}
      catch(ArgumentException e){Check(e.Message=="Actual contact session limit reached.","wrong cap "+e.Message);rejects++;capRejects++;}
      Check(BattleCheckpoint.Write(cap).SequenceEqual(immutable),"cap mutated prior");
      sessions++;break;
   }
 }
 Check(count==4,"four contacts");
}
Check(sessions==16&&hits==64&&nearHits==32&&farHits==32&&returns==64&&walks>0&&capRejects==16&&rejects==48,"coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,hits,nearHits,farHits,walks,returns,sessions,rejects,capRejects}));
