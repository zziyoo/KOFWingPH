using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir,string mode="")
{
    byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var act=F("source-action-bank.json");var m=F("source-unified-root.json");
    if(mode!=""){
        var doc=JsonNode.Parse(act)!;var man=JsonNode.Parse(m)!;
        foreach(var row in doc["animations"]!.AsArray())
          foreach(var f in row!["elements"]!.AsArray()){
            if(mode=="guard-same")f!["guard"]=f["hurt"]!.DeepClone();
            if(mode=="guard-wide")f!["guard"]=JsonNode.Parse("[[-120,-110,120,0]]");
            if(mode=="guard-empty")f!["guard"]=JsonNode.Parse("[]");
            if(mode.StartsWith("gp")){
                int anim=row["id"]!.GetValue<int>();
                if(mode!="gp-active"||anim==200){
                    f!["guardPoint"]=JsonNode.Parse("[[-120,-110,120,0]]");
                    f["guardPointRule"]=JsonNode.Parse("{\"mode\":\"forceGuard\",\"postures\":\"SCA\",\"classes\":\""+(mode=="gp-excluded"?"SA":"NA,SA,HA,SP")+"\"}");
                    if(mode=="gp-active")foreach(var b in f["attack"]!.AsArray()){b![0]=-260;b[2]=-200;}
                }
            }
            if(mode=="throw") {f!["throwAttack"]=JsonNode.Parse("[[-150,-110,150,0]]");f["throwHurt"]=JsonNode.Parse("[]");}
        }
        act=JsonSerializer.SerializeToUtf8Bytes(doc);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);
    }
    return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var root=Path.Combine(args[0],"banks");var attacker=Read(Path.Combine(root,"0"));int ticks=0;
foreach(bool swap in new[]{false,true})foreach(string mode in new[]{"gp","gp-active","gp-excluded","gp-projectile"}){
 var defender=Read(Path.Combine(root,"1"),mode);
 bool projectile=mode=="gp-projectile";var source=projectile?Read(Path.Combine(root,"2")):attacker;
 var p=new SourceImportedRoundProgram(swap?defender:source,swap?source:defender,new(-160,160));
 int distance=projectile?90:30;
 var c=p.Begin(-distance,distance,1);int seat=swap?1:0;bool seen=false;SourceImportedGuardPointProof? proof=null;
 for(int i=0;i<180;i++){
  K f=swap?K.Left:K.Right;
  K a=projectile?(i switch{0=>K.Down,1=>K.Down|f,2=>f,3=>K.X,_=>K.None}):(i==1?K.X:K.None);
  K d=i==1&&mode=="gp-active"?K.X:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?d:a,swap?a:d);
  var r=p.StepAirCombat(c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"{mode} swap={swap} tick={i}: {r.Status} {r.Reason}");
  var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback");
  c=r.After;ticks++;
  if(r.Contacts.Count>0){
   Need(r.Contacts.Any(x=>x.Layer==SourceImportedContactLayer.GuardPoint),"GP geometry missing");
   Need(c.Ground?.Receipt.AttackerSeat==seat&&c.Ground.Receipt.Guarded==(mode!="gp-excluded"),"wrong GP disposition");
   Need(c.Ground!.Receipt.GuardPoint==(mode!="gp-excluded"),"wrong guard point proof marker");
   if(mode=="gp-active"){
    var gp=r.Contacts.First(x=>x.Layer==SourceImportedContactLayer.GuardPoint).GuardPointSite!;
    var frame=defender.Actions.ReadAir(gp.Animation,gp.Clock,gp.Element).Pose.Frame;
    Need(frame.Attack.Count>0&&frame.Hurt.Count>0&&frame.GuardPoint?.Count>0&&
        (swap?c.Left.Action:c.Right.Action).State==150&&(swap?c.Left.Action:c.Right.Action).ActiveHit==null,"actual attack/hurt/GP in same AIR frame and guard transition");
   }
   if(mode!="gp-excluded"){
    proof=c.Continuity!.GuardPointProof;
    Need(proof!=null&&c.Ground.Paid==false,"missing actual GP provenance");
    if(projectile)Need(c.Ground.Receipt.Damage==11&&c.Ground.Receipt.ProjectileInstance!=null,$"native projectile chip damage={c.Ground.Receipt.Damage} projectile={c.Ground.Receipt.ProjectileInstance}");
    var fresh=new SourceImportedRoundProgram(swap?defender:source,swap?source:defender,new(-160,160));
    var ni=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
    var nr=fresh.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),ni);
    Need(nr.Status==SourceImportedRoundStatus.Advanced&&nr.After.Continuity!.Paid.Count==1,"fresh pending GP");
   }
   seen=true;
  }
  if(i>4&&c.Continuity?.Paid.Count==1&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Projectiles?.Instances.Count is null or 0)break;
 }
 Need(seen&&c.Continuity?.Paid.Count==1&&c.Left.Action.State==0&&c.Right.Action.State==0,"GP full settlement");
 if(proof!=null){
  var fresh=new SourceImportedRoundProgram(swap?defender:source,swap?source:defender,new(-160,160));
  var ni=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
  var restored=fresh.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),ni);
  Need(restored.Status==SourceImportedRoundStatus.Advanced,"fresh paid GP");
  var incorrect=proof.Payment with{Receipt=proof.Payment.Receipt with{Damage=proof.Payment.Receipt.Damage+1,ReceiverLifeAfter=proof.Payment.Receipt.ReceiverLifeAfter-1}};
  var forged=c with{Continuity=c.Continuity! with{Paid=[incorrect],GuardPointProof=proof with{Payment=incorrect}}};
  bool rejected=false;try{fresh.StepAirCombat(forged,ni);}catch(ArgumentException){rejected=true;}Need(rejected,"forged GP entry accepted");
 }
 Console.WriteLine($"PASS {mode} swap={swap} hit={c.Continuity!.Paid[0].Receipt.Damage} guard={c.Continuity.Paid[0].Receipt.Guarded}");
}
Console.WriteLine($"PASS ticks={ticks}");
