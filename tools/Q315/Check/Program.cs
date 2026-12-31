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
int closed=0,secondContact=0;
var mirrors=new Dictionary<(int,SourceCommandKeys),(float x,int frame)>();
foreach(var d in new[]{3,2})foreach(var seat in new[]{0,1})foreach(var key in new[]{SourceCommandKeys.X,SourceCommandKeys.A,SourceCommandKeys.Y})
{
    var p=new SourceImportedRoundProgram(seat==0?banks[0]:banks[d],seat==0?banks[d]:banks[0],new(-160,160));
    var c=p.Begin(-35,35,1);
    bool saw=false;
    for(int tick=0;tick<100;tick++)
    {
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,seat==0&&tick==0?key:0,seat==1&&tick==0?key:0);
        var previous=c;
        var prior=SourceImportedRoundCheckpoint.Capture(c);
        var step=p.StepGroundCombat(c,input);
        var replay=p.StepGroundCombat(SourceImportedRoundCheckpoint.Restore(prior),input);
        Need(SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After))&&step.Status==replay.Status,"replay");
        if(step.Status==SourceImportedRoundStatus.ContactPending&&key==SourceCommandKeys.Y&&c.Ground is {Paid:true,Recovered:false})
        {
            Need(prior.SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After))&&step.Contacts.Count>0,"additional real hit must roll back");
            Console.WriteLine($"{d}/{seat}/{key}/{tick}: further real contact refused atomically");
            secondContact++;break;
        }
        if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception($"{d}/{seat}/{key}/{tick}: {step.Status}: {step.Reason}");
        c=step.After;
        var live=c.Ground;
        if(live==null)continue;
        var receiver=seat==0?c.Right:c.Left;
        var attacker=seat==0?c.Left:c.Right;
        saw=true;
        if(!live.Paid)
        {
            Need(step.Contacts.Count>0&&step.Decisions?.Single().Receipt==live.Receipt&&receiver.Action.Time==0&&receiver.Action.ReactionEntryPending,"live deferred entry and receipt");
            Need(live.ReceiverLife==live.Receipt.ReceiverLifeBefore,"pending native life");
            var invalid=c with{Ground=live with{Paid=true,Reaction=live.Reaction with{Damage=0}}};
            try{SourceImportedRoundCheckpoint.Capture(invalid);throw new Exception("forged payment accepted");}
            catch(ArgumentException){}
            Console.WriteLine(JsonSerializer.Serialize(live.Receipt));
        }
        if(previous.Ground is {AttackerFreeze:>0})
        {
            var old=seat==0?previous.Left.Action:previous.Right.Action;
            Need(attacker.Action.State==old.State&&attacker.Action.Time==old.Time&&attacker.Action.AirTime==old.AirTime,"attacker frozen while receiver executes");
        }
        if(live.Paid)
        {
            Need(live.ReceiverLife==live.Receipt.ReceiverLifeAfter,"real damage");
            Need(receiver.Action.Power==live.Receipt.ReceiverPowerAfter&&attacker.Action.Power==live.Receipt.AttackerPowerAfter,"both source power payments");
        }
        Console.WriteLine($"{d}/{seat}/{key}/{tick}: {receiver.Action.State}:{receiver.Action.Time}, {receiver.Action.Animation}, X={receiver.Action.X:R}, attacker={attacker.Action.State}:{attacker.Action.Time}, shake={live.Reaction.ShakeTime} hit={live.Reaction.HitTime} paid={live.Paid}, helpers={c.Pair.Helpers?.Instances.Count}");
        if(live.Recovered)
        {
            Need(receiver.Action.Execution.MoveType=="I"&&receiver.Action.Control&&attacker.Action.Execution.MoveType=="I","both recovered");
            var terminal=p.StepGroundCombat(c,new(c.Left.Action.Frame,0,0));
            Need(terminal.Status==SourceImportedRoundStatus.PhysicalBoundary&&SourceImportedRoundCheckpoint.Capture(terminal.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(c)),"further unproved contact boundary");
            var mirror=(d,key);
            if(seat==0)mirrors.Add(mirror,(receiver.Action.X,receiver.Action.Frame));
            else Need(mirrors[mirror]==(-receiver.Action.X,receiver.Action.Frame),"mirrored real recovery coordinates and clock");
            closed++;break;
        }
    }
    Need(saw,"no contact");
}
Need(closed==8&&secondContact==4,"eight actual mixed grounded recovery routes and four explicit additional-contact refusals");
Console.WriteLine($"Q315: {closed} source-owned dual-root recoveries, {secondContact} further-contact refusals, exact checkpoint replay and single payment.");
