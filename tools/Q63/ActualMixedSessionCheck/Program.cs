using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var p=args.Take(2).Select(f=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(File.ReadAllText(f)).RootElement)).ToArray();
int steps=0,hits=0,kyo=0,kriz=0,returns=0,walks=0,sessions=0,rejects=0,capRejects=0;
int[] Bank(int i){var a=new int[60];if(i==1){a[5]=6;a[7]=9;a[8]=a[9]=a[11]=a[12]=1;}return a;}
float X(FighterState f)=>BitConverter.UInt32BitsToSingle(f.SourceActualNeutralHost!.Root.PositionX);
for(int swap=0;swap<2;swap++)for(int first=0;first<2;first++)for(int seed=1;seed<=4;seed++){
 int seat=first;bool Kyo()=> (seat^swap)==0;
 BattleSimulation Make()=>BattleSimulation.ForActualMixedSession(p[swap],p[1-swap],new StageDefinition(-600,600,0,60));
 var sim=Make();float gap=Kyo()?70:79;
 var state=sim.CreateActualNeutralStart(-gap/2,gap/2,seed,Bank(swap),Bank(1-swap));
 int phase=0,nextStart=3,last=3,walkStart=-1,walkEnd=-1,count=0;bool forward=false;
 var damage=new int[2];var power=new int[2];
 for(int t=0;t<560;t++){
  InputBits raw=phase==0&&t==nextStart?InputBits.LightPunch:phase==2&&t>=walkStart&&t<walkEnd?((seat==0)==forward?InputBits.Right:InputBits.Left):0;
  var input=new FrameInput(t,seat==0?raw:0,seat==1?raw:0);var before=BattleCheckpoint.Write(state);
  BattleStepResult r;try{r=sim.Step(state,input);}catch(Exception e){throw new Exception($"swap{swap} first{first} seed{seed} count{count} phase{phase} t{t} seat{seat} gap={X(state.Fighter(1))-X(state.Fighter(0))} walk={walkStart}..{walkEnd} next={nextStart}",e);}var replay=Make().Step(BattleCheckpoint.Read(before),input);
  Check(BattleCheckpoint.Write(r.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&r.Events.SequenceEqual(replay.Events),"mixed session restore");
  Check(BattleCheckpoint.Write(state).SequenceEqual(before),"prior mutation");steps++;
  state=r.State;Check(JsonNode.Parse(BattleCheckpoint.Write(state))!["RootSchema"]!.GetValue<string>()=="Q63/C/ActualMixedSession","schema");
  foreach(var h in r.Events.Where(e=>e.Type==BattleEventType.Hit)){
   int d=Kyo()?23:30,ap=Kyo()?16:21,rp=Kyo()?13:18;
   Check(h.Amount==d&&h.SourceFighterId==seat,"actual mixed debit");damage[1-seat]+=d;power[seat]+=ap;power[1-seat]+=rp;hits++;if(Kyo())kyo++;else kriz++;
  }
  for(int i=0;i<2;i++){var f=state.Fighter(i);Check(f.Health==((i^swap)==0?1000:1200)-damage[i]&&f.Power==power[i],"accumulated debit");if(f.SourceActualNeutralHost!.Root.State==20)walks++;}
  var a=state.Fighter(seat).SourceActualNeutralHost!.Root;var droot=state.Fighter(1-seat).SourceActualNeutralHost!.Root;
  if(phase==0&&t==nextStart){Check(a.State==200,"actual command");last=t;phase=1;}
  if(phase==1&&droot.Hit is {Clock.Reaction.TerminalRequested:true}){
    count++;returns++;Check(a.State==0&&droot.State==0,"both return");
    if(count==4){phase=3;nextStart=t+1;}
    else{
      seat=1-seat;gap=X(state.Fighter(1))-X(state.Fighter(0));float target=Kyo()?70:78;
      forward=gap>target;float speed=Kyo()?(forward?2.6f:2.5f):(forward?2.8f:2.4f);float tail=Kyo()?speed*.85f:0;
      int n=Math.Max(0,(int)MathF.Round((MathF.Abs(gap-target)-tail)/speed));
      walkStart=Math.Max(t+1,last+41);walkEnd=walkStart+n;nextStart=walkEnd+41;phase=2;
    }
  }
  if(phase==2&&t==nextStart-1){gap=X(state.Fighter(1))-X(state.Fighter(0));Check(Kyo()?gap>=69&&gap<=71:gap>=72&&gap<=85,"approach gap "+gap);phase=0;}
  if(phase==3&&t==nextStart)
  {
    Check(state.Fighters.All(f=>f.SourceActualNeutralHost!.Root.Session is {Count:4}&&f.SourceActualNeutralHost.Root.Hit==null),"ledger retirement");
    Check(damage.Sum()==106&&power.Sum()==136,"totals");
    var ledger=state.Fighter(0).SourceActualNeutralHost!.Root.Session!;
    Check(ledger.Select(h=>h.Boundary.SourceOwner).Distinct().Count()==2&&ledger.All(h=>h.Boundary.SourceOwner!=h.Boundary.ReceiverOwner),"distinct owner ledger");
    int kyoReceiver=Array.FindIndex(ledger.ToArray(),h=>(h.Boundary.Defender^swap)==0);
    Check(kyoReceiver>=0&&ledger[kyoReceiver].VoiceRoll is >=0 and <=30,"actual voice ledger");
    void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("unproved ledger accepted");}
    var node=JsonNode.Parse(BattleCheckpoint.Write(state))!;
    foreach(string field in new[]{"SourceOwner","ReceiverOwner","VoiceRoll","Damage"}){
      var forged=node.DeepClone();
      for(int i=0;i<2;i++){
        var entry=forged["Fighters"]![i]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Session"]![kyoReceiver]!;
        if(field=="SourceOwner")entry["Boundary"]![field]=ledger[kyoReceiver].Boundary.ReceiverOwner;
        else if(field=="ReceiverOwner")entry["Boundary"]![field]=ledger[kyoReceiver].Boundary.SourceOwner;
        else entry[field]=field=="VoiceRoll"?31:1;
      }
      Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forged.ToJsonString())),new(state.Frame,0,0)));
    }
    // Attempt another actual Krizalid overlap after the same shared cap;
    // choose the wider proved hit envelope, not any invented position reset.
    var cap=state;seat=1^swap;gap=X(cap.Fighter(1))-X(cap.Fighter(0));
    bool ahead=gap>78;int n=Math.Max(0,(int)MathF.Round(MathF.Abs(gap-78)/(ahead?2.8f:2.4f)));
    int begin=Math.Max(cap.Frame,last+41),release=begin+n,fire=release+41;
    while(cap.Frame<fire+2){
      int f=cap.Frame;var command=f>=begin&&f<release?((seat==0)==ahead?InputBits.Right:InputBits.Left):f==fire?InputBits.LightPunch:0;
      var input2=new FrameInput(f,seat==0?command:0,seat==1?command:0);var old=BattleCheckpoint.Write(cap);
      var tail=sim.Step(cap,input2);var restored=Make().Step(BattleCheckpoint.Read(old),input2);
      Check(BattleCheckpoint.Write(tail.State).SequenceEqual(BattleCheckpoint.Write(restored.State))&&tail.Events.SequenceEqual(restored.Events),"fifth prefix restore");steps++;cap=tail.State;
    }
    var immutable=BattleCheckpoint.Write(cap);
    try{sim.Step(cap,new(cap.Frame,0,0));throw new Exception("fifth mixed hit accepted");}
    catch(ArgumentException e){Check(e.Message=="Actual mixed contact session limit reached.","wrong cap "+e.Message);capRejects++;rejects++;}
    Check(BattleCheckpoint.Write(cap).SequenceEqual(immutable),"cap changed prior");
    sessions++;break;
  }
 }
 Check(count==4,"four mixed contacts");
}
Check(sessions==16&&hits==64&&kyo==32&&kriz==32&&returns==64&&walks>0&&rejects==80&&capRejects==16,"coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,hits,kyo,kriz,returns,walks,sessions,rejects,capRejects}));
