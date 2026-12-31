using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
static SourceUnifiedRootProgram Read(string dir)
{
    byte[] F(string name)=>File.ReadAllBytes(Path.Combine(dir,name));
    var m=F("source-unified-root.json");
    return SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
static void Need(bool ok,string reason){if(!ok)throw new Exception(reason);}
var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(args[0],i.ToString()))).ToArray();
var doc=JsonNode.Parse(File.ReadAllText(Path.Combine(args[0],"1","source-action-bank.json")))!;
var called=doc["states"]!.AsArray().SelectMany(s=>s!["controllers"]!.AsArray()).First(c=>c!["callPath"]!=null)!;
called["callOrdinal"]=7;
var forged=JsonSerializer.SerializeToUtf8Bytes(doc);
try{SourceActionBank.Parse(forged,Convert.ToHexString(SHA256.HashData(forged)).ToLowerInvariant());throw new Exception("forged call order admitted");}
catch(ArgumentException){}
int closed=0;
foreach(int d in new[]{0,1})foreach(int seat in new[]{0,1})foreach(string mode in new[]{"high","low","hit"})
{
    if(args.Length>1&&args[1]!=$"{d}/{seat}/{mode}")continue;
    bool guard=mode!="hit",low=mode=="low";
    var p=new SourceImportedRoundProgram(seat==0?banks[0]:banks[d],seat==0?banks[d]:banks[0],new(-160,160));
    var c=p.Begin(-35,35,1);bool saw=false,reacted=false,visual=false;
    for(int tick=0;tick<100;tick++)
    {
        var back=seat==0?SourceCommandKeys.Right:SourceCommandKeys.Left;
        var defense=guard&&tick>=1?back:0;
        if(low&&tick>=2)defense|=SourceCommandKeys.Down;
        var attackKey=d==1&&low?SourceCommandKeys.Y:SourceCommandKeys.A;
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,seat==0?(tick==0?attackKey:0):defense,seat==1?(tick==0?attackKey:0):defense);
        var wire=SourceImportedRoundCheckpoint.Capture(c);
        SourceImportedRoundStep Run(SourceImportedRoundCursor s)=>guard?p.StepGuardCombat(s,input):p.StepGroundCombat(s,input);
        var step=Run(c);var replay=Run(SourceImportedRoundCheckpoint.Restore(wire));
        Need(step.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"checkpoint replay");
        if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception($"{d}/{seat}/{mode}/{tick}: {step.Status} {step.Reason}");
        Need(JsonSerializer.Serialize(step.ReactionVisuals)==JsonSerializer.Serialize(replay.ReactionVisuals),"reaction visual receipts replay");
        foreach(var v in step.ReactionVisuals??[])
        {
            Need(d==1&&v.Seat==1-seat&&v.Effect.State==-2&&v.Effect.Line==582&&v.Effect.Kind=="afterimage"&&v.Effect.Values["time"].AsInt==1,"exact original Kyo reaction visual receipt");
            visual=true;
        }
        c=step.After;
        var receiver=seat==0?c.Right:c.Left;var attacker=seat==0?c.Left:c.Right;
        var g=c.Ground;
        Console.WriteLine($"{d}/{seat}/{mode}/{tick}: {receiver.Action.State}:{receiver.Action.Time} {receiver.Action.Execution.StateType}/{receiver.Action.Animation}, ctrl={receiver.Action.Control} x={receiver.Action.X:R}, guard={c.Guard}, reaction={g?.Reaction}");
        if(g==null)continue;
        if(!g.Paid)
        {
            saw=true;
            var hit=attacker.Action.ActiveHit??throw new Exception("missing active HitDef");
            try{banks[0].Adopt(attacker.Action with{ActiveHit=hit with{CallPath=new[]{123},CallOrdinal=1}},attacker.Commands);throw new Exception("forged active HitDef provenance accepted");}
            catch(ArgumentException){}
            Need(g.Receipt.Guarded==guard&&g.Receipt.ReceiverState==(guard?low?152:150:5000)&&receiver.Action.ReactionEntryPending,"actual source first contact");
            Console.WriteLine(JsonSerializer.Serialize(g.Receipt));
        }
        if(receiver.Action.State==(guard?low?153:151:5001))reacted=true;
        if(g.Paid)
            Need(g.ReceiverLife==g.Receipt.ReceiverLifeAfter&&receiver.Action.Power==g.Receipt.ReceiverPowerAfter&&attacker.Action.Power==g.Receipt.AttackerPowerAfter,"single source settlement");
        if(g.Recovered)
        {
            Need(saw&&reacted&&receiver.Action.Execution.MoveType=="I"&&(d!=1||visual),"common recovery path");
            Console.WriteLine($"PASS {d}/{seat}/{mode} {tick+1} frames");closed++;break;
        }
    }
    Need(saw,"no source contact");
}
Need(closed==(args.Length>1?1:12),"all selected common-source routes recovered");
