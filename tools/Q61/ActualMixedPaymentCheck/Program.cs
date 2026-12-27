using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var docs=args.Take(2).Select(f=>JsonDocument.Parse(File.ReadAllText(f)).RootElement).ToArray();
var p=docs.Select(SourceActualNeutralProgram.Parse).ToArray();
var bodies=docs.Select(d=>SourceCommonGroundHitProgram.Parse(d.GetProperty("normalAttack").GetProperty("settlement").GetProperty("groundHit"))).ToArray();
int steps=0,payments=0,hits=0,whiffs=0,rejects=0,kyo=0,kriz=0;
int[] Bank(int i){var a=new int[60];if(i==1){a[5]=6;a[7]=9;a[8]=a[9]=a[11]=a[12]=1;}return a;}
for(int swap=0;swap<2;swap++)for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++){
 bool k= (seat^swap)==0;int damage=k?23:30,ap=k?16:21,rp=k?13:18,freeze=k?8:9,life=k?1200:1000;
 BattleSimulation Make()=>BattleSimulation.ForActualMixedSettlement(p[swap],p[1-swap],new StageDefinition(-600,600,0,60));
 var sim=Make();
 foreach(float gap in k?new[]{69f,71f,71.5f,100f}:new[]{72f,85f,85.5f,100f}){
  var state=sim.CreateActualNeutralStart(-gap/2,gap/2,seed,Bank(swap),Bank(1-swap));bool hit=gap<=(k?71:85);
  for(int t=0;t<(hit?7:15);t++){
   var input=new FrameInput(t,t==3&&seat==0?InputBits.LightPunch:0,t==3&&seat==1?InputBits.LightPunch:0);var before=BattleCheckpoint.Write(state);
   var r=sim.Step(state,input);var replay=Make().Step(BattleCheckpoint.Read(before),input);
   Check(BattleCheckpoint.Write(r.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&r.Events.SequenceEqual(replay.Events),"mixed payment restore");
   Check(BattleCheckpoint.Write(state).SequenceEqual(before),"prior mutation");steps++;
   Check(JsonNode.Parse(BattleCheckpoint.Write(r.State))!["RootSchema"]!.GetValue<string>()=="Q61/C/ActualMixedPayment","schema");
   var a=r.State.Fighter(seat);var d=r.State.Fighter(1-seat);
   if(hit&&t==5){
    Check(d.Health==life&&d.Power==0&&a.Power==0&&a.HitstopRemainingFrames==freeze&&d.SourceActualNeutralHost!.Root.Hit is {Paid:false},"pending");hits++;
    var receipt=d.SourceActualNeutralHost!.Root.Hit!;int receiver=(1-seat)^swap;
    var proof=docs[receiver].GetProperty("normalAttack").GetProperty("settlement");
    int facing=seat==0?-1:1;
    var ownContact=new SourceGroundHitContact(1,0,BitConverter.SingleToUInt32Bits((k?-4.5f:-5f)*facing),facing,k?8:11,
      proof.GetProperty("standFriction").GetUInt32(),proof.GetProperty("crouchFriction").GetUInt32());
    Check(receipt.Clock.Reaction==bodies[receiver].Enter(false,ownContact)&&receipt.Clock.Reaction.Fingerprint!=bodies[seat^swap].Enter(false,ownContact).Fingerprint,"actual receiver body fingerprint");
    Check(receipt.Boundary.SourceOwner==a.SourceActualNeutralHost!.Root.Owner&&receipt.Boundary.ReceiverOwner==d.SourceActualNeutralHost.Root.Owner&&receipt.Clock.Shake==10&&receipt.Clock.Hit==(k?11:15),"distinct owner contact parameters");
    var node=JsonNode.Parse(BattleCheckpoint.Write(r.State))!;
    void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}throw new Exception("forged payment accepted");}
    Reject(()=>sim.Step(r.State,new(6,InputBits.Right,0)));
    foreach(string field in new[]{"ReceiverOwner","SourceSite","OverlapX"}){
      var forged=node.DeepClone();var boundary=forged["Fighters"]![1-seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Hit"]!["Boundary"]!;
      if(field=="ReceiverOwner")boundary[field]=receipt.Boundary.SourceOwner;else boundary[field]=1;
      Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forged.ToJsonString())),new(6,0,0)));
    }
   }
   else if(hit&&t==6){Check(d.Health==life-damage&&a.Power==ap&&d.Power==rp&&a.HitstopRemainingFrames==freeze-1&&d.SourceActualNeutralHost!.Root.Hit is {Paid:true},"payment");
     var old=state.Fighter(1-seat).SourceActualNeutralHost!.Root.Hit!;var nextHit=d.SourceActualNeutralHost!.Root.Hit!;
     Check(nextHit.Clock.Reaction==bodies[(1-seat)^swap].Step(old.Clock.Reaction,new(false,false,false)).After&&nextHit.Clock.Shake==9&&nextHit.Clock.Hit==(k?11:15),"actual distinct receiver first body");
     Check(r.Events.Count(e=>e.Type==BattleEventType.Hit&&e.Amount==damage&&e.SourceFighterId==seat)==1,"single payment event");payments++;if(k)kyo++;else kriz++;
     try{sim.Step(r.State,new(7,0,0));throw new Exception("unproved paid continuation");}catch(ArgumentException){rejects++;}
   }else Check(d.Health==life&&a.Power==0&&d.Power==0,"false payment");
   state=r.State;
  }
  if(!hit)whiffs++;
 }
}
Check(hits==32&&payments==32&&whiffs==32&&rejects==160&&kyo==16&&kriz==16,"matrix");
Console.WriteLine(JsonSerializer.Serialize(new{steps,hits,payments,whiffs,rejects,kyo,kriz}));
