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
var outside=new SourceImportedRoundProgram(banks[0],banks[3],new(-160,160));
var idle=outside.Begin(-100,100,1);
var retreat=outside.StepGuardCombat(idle,new(idle.Left.Action.Frame,0,SourceCommandKeys.Right));
Need(retreat.Status==SourceImportedRoundStatus.PhysicalBoundary&&SourceImportedRoundCheckpoint.Capture(retreat.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(idle)),"outside proximity does not fabricate guard");
int closed=0;
foreach(var d in new[]{3,2})foreach(var seat in new[]{0,1})foreach(string mode in new[]{"high","low","late"})
{
    bool crouch=mode=="low",late=mode=="late";
    var p=new SourceImportedRoundProgram(seat==0?banks[0]:banks[d],seat==0?banks[d]:banks[0],new(-160,160));
    var c=p.Begin(-35,35,1);bool saw=false,shaking=false,slide=false,entry=false;
    for(int tick=0;tick<100;tick++)
    {
        var back=seat==0?SourceCommandKeys.Right:SourceCommandKeys.Left;
        var defense=tick>=(late?4:1)?back:0;
        if(crouch&&tick>=2)defense|=SourceCommandKeys.Down;
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,seat==0?(tick==0?SourceCommandKeys.A:0):defense,
            seat==1?(tick==0?SourceCommandKeys.A:0):defense);
        var old=c;
        var prior=SourceImportedRoundCheckpoint.Capture(c);
        var step=p.StepGuardCombat(c,input);
        var replay=p.StepGuardCombat(SourceImportedRoundCheckpoint.Restore(prior),input);
        Need(step.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"guard replay");
        if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception( $"{d}/{seat}/{mode}/{tick}: {step.Status}: {step.Reason}");
        c=step.After;var receiver=seat==0?c.Right:c.Left;
        if(c.Ground==null)
        {
            if(receiver.Action.State is 120 or 130 or 131)entry=true;
            if(tick==0)
            {
                var invalid=c with{Guard=seat==0?c.Guard! with{Right=c.Guard.Right with{InGuardDistance=false}}:c.Guard! with{Left=c.Guard.Left with{InGuardDistance=false}}};
                try{SourceImportedRoundCheckpoint.Capture(invalid);throw new Exception("forged proximity accepted");}
                catch(ArgumentException){}
            }
            Console.WriteLine( $"{d}/{seat}/{mode}/{tick}: pre={receiver.Action.State}:{receiver.Action.Time}, {receiver.Action.Execution.StateType}, {receiver.Action.Animation}, guard={c.Guard}");
            continue;
        }
        var live=c.Ground;saw=true;
        if(!live.Paid)
        {
            Need((entry||late&&live.Receipt.ReceiverPriorAnimation==(d==2?125:120))&&live.Receipt.Guarded&&live.Receipt.ReceiverState==(crouch?152:150)&&receiver.Action.ReactionEntryPending,"original guard entry and correct posture");
            Need(live.ReceiverLife==live.Receipt.ReceiverLifeBefore,"no premature chip");
            var mask=step.Contacts.SelectMany(x=>x.ReceiverHitBy??[]).FirstOrDefault(x=>x.Exclusion&&x.Postures==0&&x.Attacks==146);
            var priorReceiver=seat==0?old.Right.Action:old.Left.Action;
            bool maskExpected=priorReceiver.State is >=130 and <=154;
            Need(!maskExpected?mask==null:mask!=null&&mask.Time==1&&mask.Allows("S","NA")&&!mask.Allows("S","NT")&&!mask.Allows("C","ST")&&!mask.Allows("A","HT"),"source negative throw-only mask timing");
            Need(live.Receipt.ReceiverPowerAfter>0&&live.Receipt.AttackerPowerAfter>0,"guard gauge payments");
            var invalid=c with{Ground=live with{Paid=true,Reaction=live.Reaction with{Damage=0}}};
            try{SourceImportedRoundCheckpoint.Capture(invalid);throw new Exception("forged guard payment accepted");}
            catch(ArgumentException){}
            Console.WriteLine(JsonSerializer.Serialize(live.Receipt));
        }
        if(receiver.Action.State==(crouch?152:150)&&receiver.Action.Time>0)shaking=true;
        if(receiver.Action.State==(crouch?153:151))slide=true;
        if(live.Paid)
        {
            var attacker=seat==0?c.Left:c.Right;
            Need(live.ReceiverLife==live.Receipt.ReceiverLifeAfter&&receiver.Action.Power==live.Receipt.ReceiverPowerAfter&&attacker.Action.Power==live.Receipt.AttackerPowerAfter,"guard payments once");
            if(old.Ground is {AttackerFreeze:>0})
            {
                var priorAttack=seat==0?old.Left.Action:old.Right.Action;
                Need(attacker.Action.Time==priorAttack.Time&&attacker.Action.State==priorAttack.State&&attacker.Action.AirTime==priorAttack.AirTime,"actual attack freeze");
            }
        }
        Console.WriteLine( $"{d}/{seat}/{mode}/{tick}: {receiver.Action.State}:{receiver.Action.Time} {receiver.Action.Execution.StateType}/{receiver.Action.Animation}, X={receiver.Action.X:R}, shake={live.Reaction.ShakeTime} hit={live.Reaction.HitTime} paid={live.Paid}");
        if(live.Recovered)
        {
            bool near=seat==0?old.Guard!.Right.InGuardDistance:old.Guard!.Left.InGuardDistance;
            Need(shaking&&slide&&receiver.Action.Execution.MoveType=="I"&&
                (near?receiver.Action.State==(crouch?131:130):receiver.Action.State is 140 or 0 or 11&&receiver.Action.Control),"original guard reaction and source guard-end/recovery");
            var terminal=p.StepGuardCombat(c,new(c.Left.Action.Frame,0,0));
            Need(terminal.Status==SourceImportedRoundStatus.PhysicalBoundary&&SourceImportedRoundCheckpoint.Capture(terminal.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(c)),"unlinked later exchange boundary");
            closed++;break;
        }
    }
    Need(saw,"no guard contact");
}
Need(closed==12,"12 source-owned high/low/late guard recoveries");
Console.WriteLine("Q316 guard actual dual-root routes PASS");
if(args.Length>1)
{
    var fixture=Read(args[1]);
    int chipCases=0;
    foreach(var d in new[]{3})
    {
        var p=new SourceImportedRoundProgram(fixture,banks[d],new(-160,160));
        var c=p.Begin(-30,30,1);
        for(int tick=0;tick<60;tick++)
        {
            var input=new SourceImportedRoundInput(c.Left.Action.Frame,tick==0?SourceCommandKeys.X:0,tick>=1?SourceCommandKeys.Right:0);
            var wire=SourceImportedRoundCheckpoint.Capture(c);
            var step=p.StepGuardCombat(c,input);
            var replay=p.StepGuardCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
            Need(step.Status==SourceImportedRoundStatus.Advanced&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),
                $"fixture guard {d}/{tick}: {step.Status} {step.Reason}");
            c=step.After;
            if(c.Ground is not {} g)continue;
            int damage=5;
            Need(g.Receipt.Guarded&&g.Receipt.Damage==damage&&g.ReceiverLife==g.Receipt.ReceiverLifeBefore-(g.Paid?damage:0),"controlled nonzero chip exact payment");
            if(g.Recovered){chipCases++;Console.WriteLine($"fixture chip {d}: {damage}, recovered {c.Right.Action.State}");break;}
        }
    }
    Need(chipCases==1,"nonzero chip control fixture");
}
