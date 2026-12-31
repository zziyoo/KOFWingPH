using System.Security.Cryptography;
using System.Text.Json;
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
int closed=0;
foreach(int d in new[]{3,2})foreach(int seat in new[]{0,1})foreach(bool guard in new[]{false,true})
{
    if(args.Length>1&&args[1]!=$"{d}/{seat}/{guard}")continue;
    var p=new SourceImportedRoundProgram(seat==0?banks[0]:banks[d],seat==0?banks[d]:banks[0],new(-160,160));
    var c=p.Begin(-35,35,1);
    var received=new List<SourceImportedContactReceipt>();
    for(int tick=0;tick<100;tick++)
    {
        var defend=guard&&tick>=1?(seat==0?SourceCommandKeys.Right:SourceCommandKeys.Left):0;
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,seat==0?(tick==0?SourceCommandKeys.Y:0):defend,seat==1?(tick==0?SourceCommandKeys.Y:0):defend);
        var old=c;
        var wire=SourceImportedRoundCheckpoint.Capture(c);
        SourceImportedRoundStep Run(SourceImportedRoundCursor x)=>guard?p.StepContinuousGuardCombat(x,input):p.StepContinuousCombat(x,input);
        var step=Run(c);
        var replay=Run(SourceImportedRoundCheckpoint.Restore(wire));
        Need(step.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback");
        if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception($"{d}/{seat}/{guard}/{tick}: {step.Status} {step.Reason}");
        c=step.After;
        var g=c.Ground;
        if(g==null)continue;
        if(!g.Paid)
        {
            var r=g.Receipt;
            if(received.Count==1)Need(old.Ground is {Paid:true,Recovered:false},"second native contact before recovery");
            Need(r.Guarded==guard&&r.Damage==(guard?0:d==3?45:23)&&r.ReceiverLifeBefore==(received.Count==0?banks[d].Actions.Profile.Life:received[^1].ReceiverLifeAfter),"persistent life");
            Need(g.ComboHit==(!guard&&received.Count==1),"native ongoing combo flag");
            Need(c.Continuity!.ReceivedHitCount(1-seat,g)==(guard?0:received.Count+1),"native gethitvar hitcount");
            received.Add(r);
            Console.WriteLine(JsonSerializer.Serialize(r));
        }
        if(g.Paid)
        {
            Need(c.Continuity!.Paid.Count==received.Count&&c.Continuity.Life(1-seat)==g.Receipt.ReceiverLifeAfter,
                "payments accumulate once");
            Need(c.Continuity.ReceivedHitCount(1-seat,g)==(guard?0:received.Count),"paid native hit count");
            var attacker=seat==0?c.Left:c.Right;var receiver=seat==0?c.Right:c.Left;
            Need(attacker.Action.Power==g.Receipt.AttackerPowerAfter&&receiver.Action.Power==g.Receipt.ReceiverPowerAfter,"cumulative power");
            var counts=attacker.Action.HitCounts!.Value;
            Need((guard?counts.Guards:counts.Hits)==received.Count,"cumulative move hit/guard count");
        }
        if(g.Paid&&g.Recovered)
        {
            Need(received.Count==2,"both actual HitDefs must hit exactly once");
            Console.WriteLine($"PASS {d}/{seat}/{guard} {tick+1} frames");
            closed++;break;
        }
    }
    Need(received.Count==2,"two actual native contacts");
}
Need(closed==(args.Length>1?(args[1]=="sequential"?0:1):8),"eight completed original multihit routes");
if(args.Length==1||args[1]=="sequential")
{
    int recovered=0;
    foreach(int first in new[]{0,1})foreach(bool swap in new[]{false,true})
    {
        var p=new SourceImportedRoundProgram(banks[0],banks[0],new(-220,220));
        var c=p.Begin(-30,30,1);var receipts=new List<SourceImportedContactReceipt>();
        bool secondSent=false;int idle=0;
        for(int tick=0;tick<140;tick++)
        {
            int actor=-1;
            if(tick==0)actor=first;
            else if(!secondSent&&c.Continuity?.Paid.Count==1&&(c.Ground==null||c.Ground.Recovered)&&
                c.Left.Action.Control&&c.Right.Action.Control&&c.Left.Action.Execution.MoveType=="I"&&c.Right.Action.Execution.MoveType=="I")
            {actor=swap?1-first:first;secondSent=true;}
            var wire=SourceImportedRoundCheckpoint.Capture(c);
            var input=new SourceImportedRoundInput(c.Left.Action.Frame,actor==0?SourceCommandKeys.A:0,actor==1?SourceCommandKeys.A:0);
            var step=p.StepContinuousCombat(c,input);
            var replay=p.StepContinuousCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
            Need(step.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"post-recovery rollback");
            if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception($"recovered/{first}/{swap}/{tick}: {step.Status} {step.Reason}");
            c=step.After;
            var progress=c.Continuity!;
            if(c.Ground is {Paid:false} g)
            {
                Need(!g.ComboHit&&g.Receipt.ReceiverLifeBefore==progress.Life(g.Receipt.ReceiverSeat),"new independent hit after recovery");
                receipts.Add(g.Receipt);Console.WriteLine(JsonSerializer.Serialize(g.Receipt));
            }
            if(progress.Paid.Count>0)
            {
                var last=progress.Paid[^1];
                Need(last.TargetActorId==(last.Receipt.ReceiverSeat==0?c.Left.NativeActorId:c.Right.NativeActorId),"actual target identity");
                var wrong=c with{Continuity=progress with{Paid=progress.Paid.Take(progress.Paid.Count-1).Append(last with{TargetActorId=-1}).ToArray()}};
                try{SourceImportedRoundCheckpoint.Capture(wrong);throw new Exception("forged target accepted");}catch(ArgumentException){}
                var duplicate=c with{Continuity=progress with{Paid=progress.Paid.Append(last).ToArray()}};
                try{SourceImportedRoundCheckpoint.Capture(duplicate);throw new Exception("duplicated payment accepted");}catch(ArgumentException){}
            }
            if(progress.Paid.Count==2&&c.Ground==null)
            {
                for(int s=0;s<2;s++)Need(progress.Life(s)==banks[0].Actions.Profile.Life-receipts.Where(r=>r.ReceiverSeat==s).Sum(r=>r.Damage),"both lives persist after retiring recovery");
                var previous=progress.Paid[^1];
                var forged=c with{Continuity=progress with{Paid=progress.Paid.Take(progress.Paid.Count-1).Append(previous with{ActivationSite=int.MaxValue}).ToArray()}};
                try{p.StepContinuousCombat(forged,new(forged.Left.Action.Frame,0,0));throw new Exception("forged historical HitDef site accepted");}catch(ArgumentException){}
                if(++idle==6)
                {
                    Need(receipts.Count==2&&secondSent&&receipts[1].AttackerSeat==(swap?1-first:first),"two successive real actions");
                    Console.WriteLine($"PASS recovered/{first}/{swap} {tick+1} frames, lives {progress.Life(0)}/{progress.Life(1)}");
                    recovered++;break;
                }
            }
        }
    }
    Need(recovered==4,"four post-recovery continuous routes");
}
