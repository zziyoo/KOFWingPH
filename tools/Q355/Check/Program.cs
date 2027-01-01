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
                if(mode=="high")values["priority"]=JsonNode.Parse("{\"kind\":\"number\",\"value\":\"4\",\"args\":[]}");
                if(mode=="tie")values["priority"]=JsonNode.Parse("{\"kind\":\"number\",\"value\":\"3\",\"args\":[]}");
                if(mode=="flag")values["hitflag"]=JsonNode.Parse("{\"kind\":\"string\",\"value\":\"L\",\"args\":[]}");
            }
        act=JsonSerializer.SerializeToUtf8Bytes(doc);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);
    }
    return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(args[0],i.ToString()))).ToArray();
var authored=Read(Path.Combine(args[0],"0"),"high");
var tie=Read(Path.Combine(args[0],"2"),"tie");var flag=Read(Path.Combine(args[0],"2"),"flag");
int ticks=0;
void Run(SourceUnifiedRootProgram a,SourceUnifiedRootProgram b,int distance,int offset,bool swap,bool boundary=false,bool lower=false)
{
    var p=new SourceImportedRoundProgram(swap?b:a,swap?a:b,new(-160,160));
    var c=p.Begin(-distance,distance,1);int winner=(swap?1:0)^(lower?1:0);int hit=-1;bool overlap=false;
    for(int i=0;i<120;i++){
        K ka=i==1+Math.Max(0,offset)?K.X:K.None,kb=i==1+Math.Max(0,-offset)?K.X:K.None;
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?kb:ka,swap?ka:kb);
        var result=p.StepAirCombat(c,input);
        var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
        Need(result.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(result.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback mismatch");
        ticks++;
        if(result.Contacts.Select(x=>x.AttackerSeat).Distinct().Count()==2){
            overlap=true;Console.WriteLine($"dual swap={swap} d={distance} offset={offset} tick={i} {result.Status} {result.Reason}");
            if(boundary){
                Need(result.Status==SourceImportedRoundStatus.ContactPending&&SourceImportedRoundCheckpoint.Capture(result.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(c)),"unlinked contact not atomic");
                return;
            }
            Need(result.Status==SourceImportedRoundStatus.Advanced,"unequal priority did not settle: "+result.Reason);
            var priorities=result.Contacts.GroupBy(x=>x.AttackerSeat).ToDictionary(g=>g.Key,g=>g.First().Activation.Values.TryGetValue("priority",out var v)?v.AsInt:4);
            Need((lower?priorities[winner]<priorities[1-winner]:priorities[winner]>priorities[1-winner])&&result.After.Ground?.Receipt.AttackerSeat==winner&&result.After.Ground.Receipt.Priority==priorities[winner],"wrong higher-priority receipt");
            Need(result.Decisions?.Count==2&&result.Decisions[0].Kind==SourceImportedContactKind.Hit&&result.Decisions[1].Kind==SourceImportedContactKind.Miss,"invalid priority decisions");
            var loser=winner==0?result.After.Right.Action:result.After.Left.Action;
            Need(loser.Execution.MoveType=="H"&&loser.ActiveHit==null&&loser.ActiveReversal==null,"defeated attack not cleared");
        }
        Need(result.Status==SourceImportedRoundStatus.Advanced,$"{i} {result.Status} {result.Reason}");
        c=result.After;
        if(c.Continuity?.Paid.Count==1&&hit<0){
            var rec=c.Continuity.Paid[0].Receipt;Need(rec.AttackerSeat==winner&&rec.Priority==(lower?3:4)&&rec.Damage>0&&!rec.Guarded,"wrong payment");hit=i;
        }
        if(i>35&&hit>=0&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
    }
    Need(!boundary&&overlap&&hit>=0&&c.Continuity?.Paid.Count==1&&c.Left.Action.State==0&&c.Right.Action.State==0,"failed complete unequal-priority recovery");
    Console.WriteLine($"paid swap={swap} tick={hit} priority={c.Continuity!.Paid[0].Receipt.Priority} damage={c.Continuity!.Paid[0].Receipt.Damage}");
}
foreach(bool swap in new[]{false,true}){
    Run(banks[3],banks[0],25,-1,swap);
    Run(banks[3],banks[1],25,-1,swap);
    Run(authored,banks[1],30,0,swap);
    Run(tie,banks[0],30,-4,swap,true);
    Run(flag,banks[0],30,-4,swap,false,true);
}
Console.WriteLine($"PASS ticks={ticks}");
