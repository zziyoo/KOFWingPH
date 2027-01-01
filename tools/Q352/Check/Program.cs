using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Require(bool ok,string reason){if(!ok)throw new Exception(reason);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir,string geometry="default",bool high=false)
{
    byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
    byte[] action=F("source-action-bank.json"), manifest=F("source-unified-root.json");
    if(geometry!="default"||high)
    {
        var doc=JsonNode.Parse(action)!; var man=JsonNode.Parse(manifest)!;
        var wave=doc["animations"]!.AsArray().Single(row=>(int)row!["id"]! ==8110)!;
        foreach(var element in wave["elements"]!.AsArray())
            if(geometry!="default")
                element!["projectileClash"]=JsonNode.Parse(geometry=="empty"?"[]":geometry=="wide"?"[[-70,-69,70,-2]]":"[[1,2,-1,4]]");
        if(high)
            foreach(var root in doc["states"]!.AsArray().Where(row=>(int)row!["state"]! is 1100 or 1150))
                foreach(var op in root!["controllers"]!.AsArray().Where(c=>(string?)c!["kind"]=="projectile"))
                    op!["values"]!["projpriority"]!["value"]="11";
        action=System.Text.Encoding.UTF8.GetBytes(doc.ToJsonString());
        man["products"]!["source-action-bank.json"]=Hash(action);
        manifest=System.Text.Encoding.UTF8.GetBytes(man.ToJsonString());
    }
    return SourceUnifiedRootProgram.Parse(manifest,Hash(manifest),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),action);
}
var rugal=Path.Combine(args[0],"2");
var original=Read(rugal);
var frame=original.Actions.ReadAir(8110,0).Pose.Frame;
var wide=Read(rugal,"wide");var empty=Read(rugal,"empty");var high=Read(rugal,"wide",true);
Require(wide.Actions.ReadAir(8110,0).Pose.Frame.Hurt.SequenceEqual(frame.Hurt),"clash changed original body");
Require(wide.Actions.ReadAir(8110,0).Pose.Frame.Attack.SequenceEqual(frame.Attack),"clash changed original attack");
bool invalid=false;try{Read(rugal,"bad");}catch(ArgumentException){invalid=true;}Require(invalid,"inverted clash accepted");
K[] qcf=[K.Down,K.Down|K.Right,K.Right,K.X],qcb=[K.Down,K.Down|K.Left,K.Left,K.X];
K At(K[] seq,int i)=>i>=0&&i<seq.Length?seq[i]:K.None;
int ticks=0;
int Run(SourceUnifiedRootProgram l,SourceUnifiedRootProgram r,int stop,bool expectBoth,int? superior=null)
{
    var p=new SourceImportedRoundProgram(l,r,new(-160,160));var c=p.Begin(-90,90,1);
    int clash=-1;
    for(int i=0;i<=stop;i++){
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,At(qcf,i),At(qcb,i));
        var a=p.StepAirCombat(c,input);
        var copy=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
        Require(a.Status==copy.Status&&SourceImportedRoundCheckpoint.Capture(a.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(copy.After)),"rollback mismatch");
        Require(a.Status==SourceImportedRoundStatus.Advanced,$"{i}: {a.Reason}");
        c=a.After;ticks++;
        Require((c.Continuity?.Paid.Count??0)==0,"unrelated payment before clash window");
        bool lc=c.Projectiles?.Left.Kind==SourceProjectileContactKind.Cancelled,rc=c.Projectiles?.Right.Kind==SourceProjectileContactKind.Cancelled;
        if(lc||rc){
            Require(expectBoth?lc&&rc:superior==0?!lc&&rc:superior==1?lc&&!rc:false,"wrong cancellation result");
            if(superior is int seat)
                Require(c.Projectiles!.Instances.Any(w=>w.Seat==seat&&w.Phase==SourceImportedProjectilePhase.Active&&w.Priority==10),"superior wave did not survive with debited priority");
            clash=i;break;
        }
    }
    if(expectBoth||superior!=null)Require(clash>=0,"clash not reached");
    else Require(clash<0&&c.Projectiles?.Instances.Count(w=>w.Phase==SourceImportedProjectilePhase.Active)==2,"empty rectangle did not retain both waves");
    return clash;
}
int normal=Run(original,original,60,true);Console.WriteLine($"native default clash={normal}");
int early=Run(wide,original,normal,true);
Require(early<normal&&Run(original,wide,normal,true)==early,"authored wide clash should occur earlier in both seats");
Run(empty,original,normal+2,false);Run(original,empty,normal+2,false);
Require(Run(high,original,normal,false,0)==early&&Run(original,high,normal,false,1)==early,"priority or seat asymmetry");
var opponent=Read(Path.Combine(args[0],"0"));
var counter=Read(Path.Combine(args[0],"1"));
int Single(SourceUnifiedRootProgram projectile,SourceUnifiedRootProgram rival,bool swapped,bool anti)
{
    var p=new SourceImportedRoundProgram(swapped?rival:projectile,swapped?projectile:rival,new(-160,160));
    int distance=anti?110:90;var c=p.Begin(-distance,distance,1);int owner=swapped?1:0;int receiptFrame=-1;
    for(int i=0;i<220;i++){
        K left=swapped?(anti?At(qcf,i-14):K.None):At(qcf,i);
        K right=swapped?At(qcb,i):(anti?At(qcb,i-14):K.None);
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,left,right);
        var a=p.StepAirCombat(c,input);
        var copy=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
        Require(a.Status==copy.Status&&SourceImportedRoundCheckpoint.Capture(a.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(copy.After)),"single rollback mismatch");
        Require(a.Status==SourceImportedRoundStatus.Advanced,$"single {i}: {a.Reason}");
        c=a.After;ticks++;
        if(anti&&c.Projectiles?.RootCancels?.Count==1){
            var cancel=c.Projectiles.RootCancels[0];
            Require(cancel.Seat==1-owner&&cancel.ProjectileSeat==owner&&(c.Continuity?.Paid.Count??0)==0,"root anti authority changed");
            if(receiptFrame<0)receiptFrame=i;
        }
        if(!anti&&c.Continuity?.Paid.Count==1){
            var receipt=c.Continuity.Paid[0].Receipt;
            Require(receipt.AttackerSeat==owner&&receipt.ProjectileInstance!=null&&receipt.Damage==108,"body hit changed by clash shape");
            if(receiptFrame<0)receiptFrame=i;
        }
        if(i>80&&c.Projectiles?.Instances.Count==0&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
    }
    Require(receiptFrame>=0,"missing root cancellation or role hit");
    Console.WriteLine($"single swapped={swapped} anti={anti} receipt={receiptFrame} ticks={c.Left.Action.Frame}");
    Require(anti?(c.Projectiles?.RootCancels?.Count==1&&c.Continuity?.Paid.Count==0):(c.Continuity?.Paid.Count==1),"duplicate/incorrect payment");
    return receiptFrame;
}
foreach(bool swapped in new[]{false,true}){
    int body=Single(original,opponent,swapped,false);
    Require(Single(empty,opponent,swapped,false)==body&&Single(wide,opponent,swapped,false)==body,"projectile attack changed by clash geometry");
    int anti=Single(original,counter,swapped,true);
    Require(Single(empty,counter,swapped,true)==anti&&Single(wide,counter,swapped,true)==anti,"root anti-projectile changed by clash geometry");
}
Console.WriteLine($"PASS default={normal} wide={early} empty=two seats priority=two seats ticks={ticks}");
