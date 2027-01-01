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
            if(mode=="gp")f!["guardPoint"]=JsonNode.Parse("[[-120,-110,120,0]]");
            if(mode=="throw") {f!["throwAttack"]=JsonNode.Parse("[[-150,-110,150,0]]");f["throwHurt"]=JsonNode.Parse("[]");}
        }
        act=JsonSerializer.SerializeToUtf8Bytes(doc);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);
    }
    return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var rugal=Path.Combine(args[0],"2");var kriz=Path.Combine(args[0],"0");
var attack=Read(rugal);var attackerThrow=Read(rugal,"throw");var target=Read(kriz);var targetThrow=Read(kriz,"throw");
var same=Read(kriz,"guard-same");var wide=Read(kriz,"guard-wide");var empty=Read(kriz,"guard-empty");var gp=Read(kriz,"gp");
var originalFrame=attack.Actions.ReadAir(0,0).Pose.Frame;
var changedFrame=attackerThrow.Actions.ReadAir(0,0).Pose.Frame;
var originalLocal=attack.Actions.CollisionLayers(originalFrame,attack.Actions.PlayerBox("S"));
var changedLocal=attackerThrow.Actions.CollisionLayers(changedFrame,attackerThrow.Actions.PlayerBox("S"));
SourceActionEffect Activation(string attr)=>new(0,0,0,1,"hitdef",new Dictionary<string,SourceActionValue>{{"attr",SourceActionValue.Literal(attr)}});
foreach(var attr in new[]{"S,NT","C,ST","A,HT"}){
    Need(originalLocal.HitAttackBoxes(Activation(attr)).SequenceEqual(originalLocal.Attack)&&originalLocal.HitHurtBoxes(Activation(attr)).SequenceEqual(originalLocal.Hurt),"legacy throw fallback");
    Need(changedLocal.HitAttackBoxes(Activation(attr)).Count==1&&changedLocal.HitHurtBoxes(Activation(attr)).Count==0,"explicit typed throw geometry");
}
Need(changedLocal.HitAttackBoxes(Activation("S,NA")).SequenceEqual(originalLocal.Attack)&&changedLocal.HitHurtBoxes(Activation("S,SA")).SequenceEqual(originalLocal.Hurt)&&changedLocal.Player==originalLocal.Player,"typed geometry leaked into strike or push");
K[] left=[K.Down,K.Down|K.Right,K.Right,K.X],right=[K.Down,K.Down|K.Left,K.Left,K.X];
K At(K[] seq,int i)=>i>=0&&i<seq.Length?seq[i]:K.None;
int ticks=0;
(int frame,int damage,bool guard) Run(SourceUnifiedRootProgram l,SourceUnifiedRootProgram r,bool swap,bool projectile,bool block,bool stopGP=false,bool seeBoth=false)
{
    var p=new SourceImportedRoundProgram(swap?r:l,swap?l:r,new(-160,160));int spacing=projectile?90:30;var c=p.Begin(-spacing,spacing,1);
    int owner=swap?1:0,hit=-1,damage=-1;bool guarded=false,both=false;
    for(int i=0;i<180;i++){
        K k=projectile?(swap?At(right,i):At(left,i)):(i==1?K.X:K.None);
        K d=block&&i>=(projectile?24:1)&&i<95?(swap?K.Left:K.Right):K.None;
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?d:k,swap?k:d);
        var a=p.StepAirCombat(c,input);var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
        Need(a.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(a.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback mismatch");
        ticks++;
        both|=a.Contacts.Any(x=>x.Layer==SourceImportedContactLayer.Guard)&&a.Contacts.Any(x=>x.Layer==SourceImportedContactLayer.Body);
        if(stopGP&&a.Status==SourceImportedRoundStatus.ContactPending){
            Need(a.Reason?.Contains("guard point",StringComparison.OrdinalIgnoreCase)==true||a.Reason?.Contains("guardpoint",StringComparison.OrdinalIgnoreCase)==true,"not a guard point boundary");
            Need(SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(a.After))&&(c.Continuity?.Paid.Count??0)==0,"GP boundary paid");
            Console.WriteLine($"GP boundary {i} swap={swap}");return(i,0,false);
        }
        Need(a.Status==SourceImportedRoundStatus.Advanced,$"{i} {a.Status} {a.Reason}");
        c=a.After;
        if(c.Continuity?.Paid.Count==1&&hit<0){var rec=c.Continuity.Paid[0].Receipt;Need(rec.AttackerSeat==owner,"attack owner changed");hit=i;damage=rec.Damage;guarded=rec.Guarded;}
        if(i>80&&hit>=0&&c.Projectiles?.Instances.Count is null or 0&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
    }
    Need(hit>=0&&(c.Continuity?.Paid.Count??0)==1&&(!seeBoth||both),"missing payoff, layer overlap or duplicate");
    Console.WriteLine($"hit swap={swap} projectile={projectile} block={block} tick={hit} damage={damage} guarded={guarded}");
    return(hit,damage,guarded);
}
foreach(bool swap in new[]{false,true}){
    var native=Run(attack,target,swap,true,true);
    Need(native.guard&&native.damage==10,"baseline guard");
    var exact=Run(attack,same,swap,true,true,false,true);
    Need(exact==native,"equal guard boxes changed native guard");
    var broad=Run(attack,wide,swap,true,true);
    Need(broad.guard&&broad.damage==10&&broad.frame<native.frame,"wide guard not independent");
    var none=Run(attack,empty,swap,true,true);
    Need(!none.guard&&none.damage==108,"empty guard prevented a normal hit");
    var ordinary=Run(attack,target,swap,true,false);
    Need(Run(attack,wide,swap,true,false)==ordinary,"guard did not require active native defense");
    var strike=Run(attack,target,swap,false,false);
    Need(Run(attackerThrow,targetThrow,swap,false,false)==strike,"throw rectangles affected independent strike");
    Run(attack,gp,swap,true,false,true);
}
Console.WriteLine($"PASS ticks={ticks}");
