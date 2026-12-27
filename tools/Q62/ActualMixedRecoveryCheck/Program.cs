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
int steps=0,payments=0,hits=0,whiffs=0,rejects=0,kyo=0,kriz=0,returns=0,motion=0,frozen=0,voiceRolls=0,voiceRequests=0,afterimages=0,draws=0;
int[] Bank(int i){var a=new int[60];if(i==1){a[5]=6;a[7]=9;a[8]=a[9]=a[11]=a[12]=1;}return a;}
for(int swap=0;swap<2;swap++)for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++){
 bool k= (seat^swap)==0;int damage=k?23:30,ap=k?16:21,rp=k?13:18,freeze=k?8:9,life=k?1200:1000;
 BattleSimulation Make()=>BattleSimulation.ForActualMixedRecovery(p[swap],p[1-swap],new StageDefinition(-600,600,0,60));
 var sim=Make();
 foreach(float gap in k?new[]{69f,71f,71.5f,100f}:new[]{72f,85f,85.5f,100f}){
  var state=sim.CreateActualNeutralStart(-gap/2,gap/2,seed,Bank(swap),Bank(1-swap));bool hit=gap<=(k?71:85),done=false;
  int hitsInCase=0;float rx=seat==0?gap/2:-gap/2;
  for(int t=0;t<(hit?70:15);t++){
   var input=new FrameInput(t,t==3&&seat==0?InputBits.LightPunch:0,t==3&&seat==1?InputBits.LightPunch:0);var before=BattleCheckpoint.Write(state);
   var r=sim.Step(state,input);var replay=Make().Step(BattleCheckpoint.Read(before),input);
   Check(BattleCheckpoint.Write(r.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&r.Events.SequenceEqual(replay.Events),"mixed recovery restore");
   Check(BattleCheckpoint.Write(state).SequenceEqual(before),"prior mutation");steps++;
   Check(JsonNode.Parse(BattleCheckpoint.Write(r.State))!["RootSchema"]!.GetValue<string>()=="Q62/C/ActualMixedRecovery","schema");
   var a=r.State.Fighter(seat);var d=r.State.Fighter(1-seat);var ar=a.SourceActualNeutralHost!.Root;var dr=d.SourceActualNeutralHost!.Root;
   if(hit&&t>=5){
    if(t==5){
     Check(d.Health==life&&a.HitstopRemainingFrames==freeze&&dr.Hit is {Paid:false},"pending");hits++;
     var receipt=dr.Hit!;var receiver=(1-seat)^swap;var proof=docs[receiver].GetProperty("normalAttack").GetProperty("settlement");
     var bodyContact=new SourceGroundHitContact(1,0,BitConverter.SingleToUInt32Bits((k?-4.5f:-5f)*dr.Facing),dr.Facing,k?8:11,proof.GetProperty("standFriction").GetUInt32(),proof.GetProperty("crouchFriction").GetUInt32());
     Check(receipt.Clock.Reaction==bodies[receiver].Enter(false,bodyContact)&&receipt.Clock.Reaction.Fingerprint!=bodies[seat^swap].Enter(false,bodyContact).Fingerprint,"distinct initial receiver body");
     Check(receipt.Origin is {InitialFreeze:var f}&&f==freeze&&receipt.Boundary.SourceOwner==ar.Owner&&receipt.Boundary.ReceiverOwner==dr.Owner,"mixed origin proof");
    }
    else{
     Check(d.Health==life-damage&&a.Power==ap&&d.Power==rp&&dr.Hit is {Paid:true},"exact debit");
     int events=r.Events.Count(e=>e.Type==BattleEventType.Hit&&e.Amount==damage&&e.SourceFighterId==seat);hitsInCase+=events;
     if(t==6){Check(events==1,"first event");payments++;if(k)kyo++;else kriz++;}
     else Check(events==0,"duplicate debit");
     var old=state.Fighter(1-seat).SourceActualNeutralHost!.Root.Hit!;
     var next=dr.Hit!;
     int returnTick=k?27:31,attackerReturn=k?19:22,n=t-5;
     Check(dr.State==(t<=15?5000:t<returnTick?5001:0),"receiver source state timeline");
     Check(ar.State==(t<attackerReturn?200:0),"attacker source state timeline");
     if(t==attackerReturn)Check(ar.Time==1&&ar.Animation==0,"attacker owned standing return");
     Check(next.Clock.Shake==Math.Max(0,10-n)&&next.Clock.Hit==Math.Max(-1,(k?11:15)-Math.Max(0,n-9)),"receiver attack-derived clock");
     if(!k){
       var trails=r.Events.Where(e=>e.ActualAux?.Kind=="afterimage").ToArray();
       Check(trails.Length==1&&trails[0].SourceFighterId==1-seat&&trails[0].ActualAux?.A==1,"receiver Kyo own afterimage cue");afterimages++;
       if(t==7){Check(dr.Variables[4] is >=0 and <=30,"receiver own ranged random");voiceRolls++;}
       if(t>=8)Check(dr.Variables[4]==state.Fighter(1-seat).SourceActualNeutralHost!.Root.Variables[4],"receiver bank persists");
       voiceRequests+=r.Events.Count(e=>e.SourceFighterId==1-seat&&e.ActualSound!=null);
     }else voiceRequests+=r.Events.Count(e=>e.SourceFighterId==1-seat&&e.ActualSound!=null);
     if(t==17){
       var node=JsonNode.Parse(BattleCheckpoint.Write(r.State))!;
       void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}throw new Exception("bad recovery accepted");}
       Reject(()=>sim.Step(r.State,new(t+1,InputBits.Right,0)));
       foreach(string field in new[]{"ReceiverX","AttackerX","InitialFreeze"}){
         var forged=node.DeepClone();var origin=forged["Fighters"]![1-seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Hit"]!["Origin"]!;
         origin[field]=1;
         Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forged.ToJsonString())),new(t+1,0,0)));
       }
     }
     var expected=bodies[(1-seat)^swap].Step(old.Clock.Reaction,new(false,old.Clock.Shake<=0,old.Clock.Hit<0));
     Check(expected.After==next.Clock.Reaction,"distinct receiver source body");
     rx+=BitConverter.UInt32BitsToSingle(expected.LocalDisplacementX)*dr.Facing;
     Check(BitConverter.SingleToUInt32Bits(rx)==dr.PositionX,"distinct receiver displacement");
     if(expected.LocalDisplacementX!=0)motion++;
     if(t<=5+freeze){frozen++;Check(ar.ContactFreeze==5+freeze-t,"attack freeze");}
     if(dr.State==0){
       Check(ar.State==0&&dr.Hit!.Clock.Reaction.TerminalRequested&&d.StunRemainingFrames==0&&hitsInCase==1,"complete mixed recovery");
       returns++;done=true;
       try{sim.Step(r.State,new(t+1,0,0));throw new Exception("unproved further route");}catch(ArgumentException){rejects++;}
     }
    }
   }else Check(d.Health==life&&a.Power==0&&d.Power==0,"false payment");
   draws+=(int)(r.State.SourceRandom!.Value.Draws-state.SourceRandom!.Value.Draws);state=r.State;if(done)break;
  }
  if(!hit)whiffs++;else Check(done,"incomplete mixed recovery");
 }
}
Check(hits==32&&payments==32&&whiffs==32&&rejects==160&&kyo==16&&kriz==16&&returns==32&&motion==304&&frozen==272&&voiceRolls==16&&afterimages==416,"matrix");
Console.WriteLine(JsonSerializer.Serialize(new{steps,hits,payments,whiffs,rejects,kyo,kriz,returns,motion,frozen,voiceRolls,voiceRequests,afterimages,draws}));
