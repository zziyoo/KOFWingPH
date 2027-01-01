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
        foreach(var row in doc["states"]!.AsArray().Where(s=>s!["state"]!.GetValue<int>()==200))
            foreach(var controller in row!["controllers"]!.AsArray().Where(c=>c!["kind"]!.GetValue<string>()=="hitdef"&&c["barrier"]==null)){
                var values=controller!["values"]!;
                if(mode.Contains("high"))values["priority"]=JsonNode.Parse("{\"kind\":\"number\",\"value\":\"4\",\"args\":[]}");
                if(mode=="tie")values["priority"]=JsonNode.Parse("{\"kind\":\"number\",\"value\":\"3\",\"args\":[]}");
                if(mode.Contains("repeat"))values["ground.velocity"]=JsonNode.Parse("{\"kind\":\"number\",\"value\":\"0\",\"args\":[]}");
                if(mode.Contains("flag"))values["hitflag"]=JsonNode.Parse("{\"kind\":\"string\",\"value\":\"L\",\"args\":[]}");
            }
        if(mode.Contains("geom"))
            foreach(var row in doc["animations"]!.AsArray().Where(a=>a!["id"]!.GetValue<int>()==200))
                foreach(var el in row!["elements"]!.AsArray())el!["attack"]=new JsonArray();
        act=JsonSerializer.SerializeToUtf8Bytes(doc);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);
    }
    return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(args[0],i.ToString()))).ToArray();
var high=Read(Path.Combine(args[0],"0"),"high");
var flag=Read(Path.Combine(args[0],"0"),"high-flag");
var geom=Read(Path.Combine(args[0],"0"),"high-geom");
int ticks=0;
void Run(SourceUnifiedRootProgram a,SourceUnifiedRootProgram b,bool swap,string mode)
{
    var p=new SourceImportedRoundProgram(swap?b:a,swap?a:b,new(-160,160));
    int distance=mode=="native"?25:30;var c=p.Begin(-distance,distance,1);int winner=swap?0:1;bool overlap=false;
    for(int i=0;i<100;i++){
        if(i==3&&mode=="hitby"){
            // Explicit controlled checkpoint: lower-priority root immune to NA
            // for the actual contact frame, not a claim of native source authorship.
            SourceCandidateHitBySlot[] mask=[new(0,2,0,1,true)];
            c=winner==0?c with{LeftHitBy=mask}:c with{RightHitBy=mask};
        }
        K k=i==1?K.X:K.None;
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,k,k);
        var result=p.StepAirCombat(c,input);
        var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
        Need(result.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(result.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback mismatch");
        ticks++;
        if(result.Contacts.Count!=0){
            var n=result.Contacts.Select(x=>x.AttackerSeat).Distinct().Count();
            Console.WriteLine($"{mode} swap={swap} tick={i} candidates={n} {result.Status} {result.Reason}");
            Need(result.Status==SourceImportedRoundStatus.Advanced,"eligible low-priority strike refused: "+result.Reason);
            Need(n==(mode is "geom" or "native"?1:2)&&result.After.Ground?.Receipt.AttackerSeat==winner&&result.After.Ground.Receipt.Priority==3,"wrong unilateral receipt");
            var loser=winner==0?result.After.Right.Action:result.After.Left.Action;
            Need(loser.Execution.MoveType=="H"&&loser.ActiveHit==null,"active high-priority loser not interrupted");
            overlap=true;
        }
        Need(result.Status==SourceImportedRoundStatus.Advanced,$"{i} {result.Status} {result.Reason}");
        c=result.After;
        if(i>35&&c.Continuity?.Paid.Count==1&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
    }
    Need(overlap&&c.Continuity?.Paid.Count==1&&c.Continuity.Paid[0].Receipt.AttackerSeat==winner&&c.Continuity.Paid[0].Receipt.Damage>0&&c.Left.Action.State==0&&c.Right.Action.State==0,"unilateral recovery/payment");
    Console.WriteLine($"paid {mode} swap={swap} damage={c.Continuity!.Paid[0].Receipt.Damage}");
}
foreach(bool swap in new[]{false,true}){
    Run(flag,banks[1],swap,"flag");
    Run(geom,banks[1],swap,"geom");
    Run(high,banks[1],swap,"hitby");
    Run(banks[3],banks[0],swap,"native");
}
void Repeat(SourceUnifiedRootProgram a,SourceUnifiedRootProgram b,bool swap)
{
    var p=new SourceImportedRoundProgram(swap?b:a,swap?a:b,new(-160,160));var c=p.Begin(-30,30,1);
    int winner=swap?1:0;bool second=false;int overlaps=0;
    for(int i=0;i<150;i++){
        bool ready=c.Continuity?.Paid.Count==1&&c.Ground is {Recovered:true,Paid:true,AttackerFreeze:0}&&c.Left.Action.State==0&&c.Right.Action.State==0;
        bool press=i==1||ready&&!second;
        if(ready&&!second){second=true;Console.WriteLine($"second start {i} positions {c.Left.Action.X}/{c.Right.Action.X}");}
        var k=press?K.X:K.None;var input=new SourceImportedRoundInput(c.Left.Action.Frame,k,k);
        var result=p.StepAirCombat(c,input);
        var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
        Need(result.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(result.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"repeat rollback");
        ticks++;
        Need(result.Status==SourceImportedRoundStatus.Advanced,$"repeat {i} {result.Status} {result.Reason}");
        if(result.Contacts.Count!=0){
            Need(result.Contacts.Select(x=>x.AttackerSeat).Distinct().Count()==2&&result.After.Ground?.Receipt.AttackerSeat==winner,"repeat priority receipt");
            overlaps++;
        }
        c=result.After;
        if(c.Continuity?.Paid.Count==2&&c.Ground is {Recovered:true}&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
    }
    Need(second&&overlaps==2&&c.Continuity?.Paid.Count==2&&c.Continuity.Paid.All(p=>p.Receipt.AttackerSeat==winner&&p.Receipt.Priority==4)&&c.Continuity.Paid[0].ActivationStarted<c.Continuity.Paid[1].ActivationStarted&&c.Left.Action.State==0&&c.Right.Action.State==0,"repeat activation payment");
    Console.WriteLine($"repeat swap={swap} paid={c.Continuity!.Paid.Count}");
}
var repeatHigh=Read(Path.Combine(args[0],"0"),"high-repeat");var repeatLow=Read(Path.Combine(args[0],"1"),"repeat");
foreach(bool swap in new[]{false,true})Repeat(repeatHigh,repeatLow,swap);
Console.WriteLine($"PASS ticks={ticks}");
