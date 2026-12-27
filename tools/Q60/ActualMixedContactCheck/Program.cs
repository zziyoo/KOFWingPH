using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var docs=args.Take(2).Select(f=>JsonDocument.Parse(File.ReadAllText(f)).RootElement).ToArray();
var p=docs.Select(SourceActualNeutralProgram.Parse).ToArray();
int steps=0,restores=0,contacts=0,whiffs=0,kyoHits=0,krizHits=0,rejects=0;
int[] Bank(int i){var a=new int[60];if(i==1){a[5]=6;a[7]=9;a[8]=a[9]=a[11]=a[12]=1;}return a;}
for(int swap=0;swap<2;swap++)for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++){
 int own=seat^swap;bool kyo=own==0;
 BattleSimulation Make()=>BattleSimulation.ForActualMixedContact(p[swap],p[1-swap],new StageDefinition(-600,600,0,60));
 var sim=Make();
 foreach(float gap in kyo?new[]{69f,70f,71f,71.5f,72f,85f,240f}:new[]{72f,80f,84f,85f,85.5f,100f,240f}){
  var state=sim.CreateActualNeutralStart(-gap/2,gap/2,seed,Bank(swap),Bank(1-swap));
  bool expectHit=gap<=(kyo?71:85),hit=false;
  for(int t=0;t<15;t++){
   var input=new FrameInput(t,t==3&&seat==0?InputBits.LightPunch:0,t==3&&seat==1?InputBits.LightPunch:0);var before=BattleCheckpoint.Write(state);
   try{
    var r=sim.Step(state,input);
    Check(!expectHit||t<5,"missed mixed source overlap");
    var replay=Make().Step(BattleCheckpoint.Read(before),input);
    Check(BattleCheckpoint.Write(r.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&r.Events.SequenceEqual(replay.Events),"mixed contact restore");
    Check(BattleCheckpoint.Write(state).SequenceEqual(before),"prior mutation");steps++;restores++;
    Check(JsonNode.Parse(BattleCheckpoint.Write(r.State))!["RootSchema"]!.GetValue<string>()=="Q60/C/ActualMixedContact","schema");
    Check(r.State.Fighters.All(f=>f.Health==f.MaxHealth&&f.Power==0),"unexpected settlement");
    state=r.State;
   }catch(SourceActualContactBoundaryException ex){
    var c=ex.Receipt;
    Check(expectHit&&t==5&&c.Attacker==seat&&c.Defender==1-seat&&c.AttackElement==2&&c.Frame==5,"mixed contact timeline");
    // Kyo active punch intersects Krizalid upper torso (hurt box 1).
    // Krizalid far-reaching third attack box intersects Kyo's standing body.
    Check(c.AttackBox==(kyo?0:2)&&c.HurtBox==(kyo?1:0)&&c.OverlapX==(kyo?71:85)-gap&&c.OverlapY==(kyo?18:19),"mixed owner geometry");
    var sourceHit=docs[own].GetProperty("states").EnumerateArray().Single(s=>s.GetProperty("state").GetInt32()==200).GetProperty("controllers")[0];
    Check(c.SourceSite==sourceHit.GetProperty("line").GetInt32()&&string.Equals(c.HitDefPayloadSha256,sourceHit.GetProperty("effect").GetProperty("sourcePayloadSha256").GetString(),StringComparison.OrdinalIgnoreCase),"actual source site/payload receipt");
    var priorAttack=state.Fighter(seat).SourceActualNeutralHost!.Root.Attack!;
    Check(priorAttack.EntryFrame==3&&(kyo?priorAttack.ActivatedFrame==3:priorAttack.ActivatedFrame==null),"separate source activation clocks");
    Check(c.SourceOwner==state.Fighter(seat).SourceActualNeutralHost!.Root.Owner&&c.ReceiverOwner==state.Fighter(1-seat).SourceActualNeutralHost!.Root.Owner&&c.SourceOwner!=c.ReceiverOwner,"distinct receipt owners");
    Check(BattleCheckpoint.Write(state).SequenceEqual(before),"boundary mutated state");
    try{Make().Step(BattleCheckpoint.Read(before),input);throw new Exception("restored boundary accepted");}
    catch(SourceActualContactBoundaryException other){Check(c==other.Receipt,"mixed receipt replay");restores++;}
    contacts++;if(kyo)kyoHits++;else krizHits++;hit=true;break;
   }
  }
  Check(hit==expectHit,"contact coverage");if(!hit)whiffs++;
 }
 var initial=sim.CreateActualNeutralStart(-40,40,seed,Bank(swap),Bank(1-swap));
 void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}throw new Exception("unproved mixed contact accepted");}
 Reject(()=>sim.CreateActualNeutralStart(-34,34,seed,Bank(swap),Bank(1-swap)));
 for(int t=0;t<3;t++)initial=sim.Step(initial,new(t,0,0)).State;
 Reject(()=>sim.Step(initial,new(3,InputBits.LightPunch,InputBits.LightPunch)));
 Reject(()=>sim.Step(initial,new(3,InputBits.LightPunch,InputBits.Left)));
 if(!kyo)foreach(float small in new[]{69f,70f,71f}){
   var near=sim.CreateActualNeutralStart(-small/2,small/2,seed,Bank(swap),Bank(1-swap));
   for(int t=0;t<5;t++)near=sim.Step(near,new(t,t==3&&seat==0?InputBits.LightPunch:0,t==3&&seat==1?InputBits.LightPunch:0)).State;
   byte[] before=BattleCheckpoint.Write(near);
   try{sim.Step(near,new(5,0,0));throw new Exception("unproved mixed push accepted");}
   catch(ArgumentException e){Check(e.Message=="Unproved mixed player push scope.","wrong push rejection "+e.Message);rejects++;}
   Check(BattleCheckpoint.Write(near).SequenceEqual(before),"push refusal mutation");
 }
 var edited=JsonNode.Parse(BattleCheckpoint.Write(initial))!;
 edited["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["MixedContact"]=false;
 Reject(()=>sim.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(edited.ToJsonString())),new(3,0,0)));
}
Check(contacts==56&&whiffs==56&&kyoHits==24&&krizHits==32&&rejects==88,"matrix");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,contacts,whiffs,kyoHits,krizHits,rejects}));
