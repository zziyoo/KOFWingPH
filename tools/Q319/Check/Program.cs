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
var velocities=Enumerable.Range(0,5).Select(i=>JsonDocument.Parse(File.ReadAllBytes(Path.Combine(args[0],i.ToString(),"source-action-bank.json"))).RootElement.GetProperty("velocity")).ToArray();
int passed=0;
foreach(int d in Enumerable.Range(0,5))foreach(int seat in new[]{0,1})
{
    if(args.Length>1&&args[1]!=$"{d}/{seat}")continue;
    var p=new SourceImportedRoundProgram(seat==0?banks[d]:banks[0],seat==0?banks[0]:banks[d],new(-160,160));
    var c=p.Begin(-65,65,1);
    var forward=seat==0?SourceCommandKeys.Right:SourceCommandKeys.Left;
    var back=seat==0?SourceCommandKeys.Left:SourceCommandKeys.Right;
    SourceActionCursor Actor(SourceImportedRoundCursor x)=>seat==0?x.Left.Action:x.Right.Action;
    SourceImportedRoundCursor Step(SourceCommandKeys keys)
    {
        var wire=SourceImportedRoundCheckpoint.Capture(c);
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,seat==0?keys:0,seat==1?keys:0);
        var step=p.StepDirectionalCombat(c,input);
        var replay=p.StepDirectionalCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
        Need(step.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"direction rollback");
        if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception($"{d}/{seat}/{c.Left.Action.Frame}: {step.Status} {step.Reason}");
        var a=Actor(step.After);Console.WriteLine($"{d}/{seat}/{a.Frame}: {a.State}:{a.Time} {a.Execution.StateType}/{a.Animation}, x={a.X:R} vx={a.VelocityX:R}");
        return step.After;
    }
    float ReadVelocity(string key)=>BitConverter.UInt32BitsToSingle(velocities[d].GetProperty(key).GetUInt32());
    for(int i=0;i<4;i++)
    {
        var a=Actor(c);c=Step(forward);var b=Actor(c);
        if(i==0)
        {
            try{p.StepContinuousGuardCombat(c,new(c.Left.Action.Frame,0,0));throw new Exception("mixed host accepted");}
            catch(ArgumentException){}
            var bad=c with{Pair=seat==0?c.Pair with{Left=c.Left with{Action=b with{DirectionEntryPending=true}}}:c.Pair with{Right=c.Right with{Action=b with{DirectionEntryPending=true}}}};
            try{SourceImportedRoundCheckpoint.Capture(bad);throw new Exception("staged direction checkpoint accepted");}
            catch(ArgumentException){}
        }
        Need(b.State==20&&b.Animation==20&&Math.Abs((b.X-a.X)*b.Facing-ReadVelocity("velocity.walk.fwd.x"))<.0001f,"native forward walk");
    }
    c=Step(0);Need(Actor(c).State==0,"native brake to stand");
    for(int i=0;i<4;i++)
    {
        var a=Actor(c);c=Step(back);var b=Actor(c);
        Need(b.State==20&&b.Animation==21&&Math.Abs((b.X-a.X)*b.Facing-ReadVelocity("velocity.walk.back.x"))<.0001f,"native backward walk");
    }
    c=Step(0);Need(Actor(c).State==0,"native brake to stand");
    c=Step(SourceCommandKeys.Down);
    Need(Actor(c).State is 10 or 11&&Actor(c).Execution.StateType=="C","native crouch entry");
    for(int i=0;i<30&&Actor(c).State!=11;i++)c=Step(SourceCommandKeys.Down);
    Need(Actor(c).State==11,"actual crouch held");
    c=Step(0);Need(Actor(c).State is 12 or 0&&Actor(c).Execution.StateType=="S","native stand entry");
    for(int i=0;i<30&&Actor(c).State!=0;i++)c=Step(0);
    Need(Actor(c).State==0&&Actor(c).Control,"actual standing recovery");
    Console.WriteLine($"PASS direction {d}/{seat} {c.Left.Action.Frame-1} frames");passed++;
}
Need(passed==(args.Length>1?(args[1] is "crouch" or "guard"?0:1):10),"all native direction routes");
if(args.Length==1||args[1]=="crouch")
{
    int hits=0;
    foreach(int d in new[]{1,3})foreach(int seat in new[]{0,1})
    {
        var p=new SourceImportedRoundProgram(seat==0?banks[0]:banks[d],seat==0?banks[d]:banks[0],new(-160,160));
        var c=p.Begin(-35,35,1);
        bool sent=false,contact=false,knockback=false;
        for(int tick=0;tick<120;tick++)
        {
            var l=SourceCommandKeys.Down;var r=SourceCommandKeys.Down;
            if(!sent&&c.Left.Action.State==11&&c.Right.Action.State==11&&c.Left.Action.Control&&c.Right.Action.Control)
            {
                if(seat==0)l|=SourceCommandKeys.X;else r|=SourceCommandKeys.X;
                sent=true;
            }
            var wire=SourceImportedRoundCheckpoint.Capture(c);
            var step=p.StepDirectionalCombat(c,new(c.Left.Action.Frame,l,r));
            var replay=p.StepDirectionalCombat(SourceImportedRoundCheckpoint.Restore(wire),new(c.Left.Action.Frame,l,r));
            Need(step.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"crouch normal rollback");
            if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception($"crouch/{d}/{seat}/{tick}: {step.Status} {step.Reason}");
            var old=c;c=step.After;
            var receiver=seat==0?c.Right.Action:c.Left.Action;
            var attacker=seat==0?c.Left.Action:c.Right.Action;
            Console.WriteLine($"crouch/{d}/{seat}/{tick}: a={attacker.State}:{attacker.Time} r={receiver.State}:{receiver.Time} {receiver.Execution.StateType}/{receiver.Animation}");
            if(c.Ground is not {} g)continue;
            if(!g.Paid)
            {
                Need(!g.Receipt.Guarded&&g.Receipt.ReceiverState==5010&&g.Receipt.AttackerState==400&&
                     old.Left.Action.Execution.StateType=="C"&&old.Right.Action.Execution.StateType=="C"&&receiver.ReactionEntryPending,"actual crouching HitDef and crouch reception");
                contact=true;Console.WriteLine(JsonSerializer.Serialize(g.Receipt));
            }
            if(receiver.State==5011)knockback=true;
            if(g.Paid&&g.Recovered)
            {
                Need(contact&&knockback&&receiver.State==11&&receiver.Control&&c.Continuity!.Paid.Count==1,"actual crouching reaction and recovery");
                Console.WriteLine($"PASS crouch {d}/{seat} {tick+1} frames");
                hits++;break;
            }
        }
    }
    Need(hits==4,"four actual crouching ground hit routes");
}

if(args.Length==1||args[1]=="guard")
{
    int guards=0;
    foreach(int seat in new[]{0,1})
    {
        var p=new SourceImportedRoundProgram(seat==0?banks[0]:banks[1],seat==0?banks[1]:banks[0],new(-160,160));
        var c=p.Begin(-35,35,1);
        bool guardPose=false,received=false;
        for(int tick=0;tick<100;tick++)
        {
            var defend=tick>=1?(seat==0?SourceCommandKeys.Right:SourceCommandKeys.Left)|SourceCommandKeys.Down:0;
            var l=seat==0?(tick==0?SourceCommandKeys.Y:0):defend;
            var r=seat==1?(tick==0?SourceCommandKeys.Y:0):defend;
            var input=new SourceImportedRoundInput(c.Left.Action.Frame,l,r);
            var snap=SourceImportedRoundCheckpoint.Capture(c);
            var step=p.StepDirectionalCombat(c,input);
            var replay=p.StepDirectionalCombat(SourceImportedRoundCheckpoint.Restore(snap),input);
            Need(step.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"directional guard replay");
            if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception($"guard/{seat}/{tick}: {step.Status} {step.Reason}");
            c=step.After;
            var receiver=seat==0?c.Right.Action:c.Left.Action;
            Console.WriteLine($"guard/{seat}/{tick}: {receiver.State}:{receiver.Time} {receiver.Execution.StateType}/{receiver.Animation}, x={receiver.X:R}");
            if(receiver.State is 120 or 131&&receiver.Execution.StateType=="C")guardPose=true;
            if(c.Ground is not {} g)
            {
                Need(receiver.X==(seat==0?35:-35),"no walkback when guarding in range");
                continue;
            }
            if(!g.Paid)
            {
                Need(guardPose&&g.Receipt.Guarded&&g.Receipt.ReceiverState==152,"actual native back/down guard, not walk or normal hit");
                received=true;Console.WriteLine(JsonSerializer.Serialize(g.Receipt));
            }
            if(g.Paid&&g.Recovered)
            {
                Need(received&&c.Continuity!.Paid.Count==1&&receiver.Execution.StateType=="C","directional low guard recovery");
                int total=tick+1;
                bool released=false;
                for(int i=0;i<30;i++)
                {
                    var snap2=SourceImportedRoundCheckpoint.Capture(c);
                    var release=new SourceImportedRoundInput(c.Left.Action.Frame,seat==1?SourceCommandKeys.Down:0,seat==0?SourceCommandKeys.Down:0);
                    var next=p.StepDirectionalCombat(c,release);
                    var replay2=p.StepDirectionalCombat(SourceImportedRoundCheckpoint.Restore(snap2),release);
                    Need(next.Status==SourceImportedRoundStatus.Advanced&&SourceImportedRoundCheckpoint.Capture(next.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay2.After)),"guard release rollback");
                    c=next.After;total++;
                    var a=seat==0?c.Right.Action:c.Left.Action;
                    Need(c.Continuity!.Paid.Count==1,"no duplicate contact on guard release");
                    if(a.State==11&&a.Control){released=true;break;}
                }
                Need(released,"native guard release returns to crouch");
                Console.WriteLine($"PASS guard {seat} {total} frames");guards++;break;
            }
        }
    }
    Need(guards==2,"both mirrored directional guard routes");
}
