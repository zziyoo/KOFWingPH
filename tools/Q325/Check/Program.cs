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
if(args.Length>1&&args[1]=="fixture")
{
    var b=Read(args[2]);var p=new SourceImportedRoundProgram(b,b,new(-160,160));var c=p.Begin(-35,35,1);
    for(int i=0;i<4;i++)
    {
        var wire=SourceImportedRoundCheckpoint.Capture(c);
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,0,0);
        var step=p.StepCornerCombat(c,input);
        var replay=p.StepCornerCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
        Need(step.Status==SourceImportedRoundStatus.Advanced&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),step.Reason??"ordered position checkpoint");
        c=step.After;
        Need(c.Left.Action.X==-64.75f&&c.Right.Action.X==64.75f,"ordered PosSet, PosAdd, -1 position");
        Need(c.Left.Action.Execution.Variables["var(50)"]==-66&&c.Right.Action.Execution.Variables["var(50)"]==66,"same-phase position trigger");
        Need(c.Left.Action.Y==0&&c.Right.Action.Y==0,"ground y");
        Console.WriteLine($"PASS fixture {i} x={c.Left.Action.X:R}/{c.Right.Action.X:R}");
    }
    return;
}
foreach(int who in (args.Length>1?new[]{int.Parse(args[1])}:new[]{3,4}))foreach(int seat in new[]{0,1})
{
    int victim=who==3?0:3;
    var p=new SourceImportedRoundProgram(seat==0?banks[who]:banks[victim],seat==0?banks[victim]:banks[who],new(-160,160));
    var c=p.Begin(seat==0?55:-120,seat==0?120:-55,1);
    var toward=seat==0?SourceCommandKeys.Right:SourceCommandKeys.Left;
    SourceActionCursor A(SourceImportedRoundCursor s)=>seat==0?s.Left.Action:s.Right.Action;
    SourceActionCursor D(SourceImportedRoundCursor s)=>seat==0?s.Right.Action:s.Left.Action;
    void Step(SourceCommandKeys a,SourceCommandKeys d)
    {
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,seat==0?a:d,seat==0?d:a);
        var bytes=SourceImportedRoundCheckpoint.Capture(c);
        var result=p.StepCornerCombat(c,input);
        var replay=p.StepCornerCombat(SourceImportedRoundCheckpoint.Restore(bytes),input);
        Need(result.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(result.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"width rollback");
        Need(result.Status==SourceImportedRoundStatus.Advanced,$"{who}/{seat}/{c.Left.Action.Frame}: {result.Status} {result.Reason}");
        c=result.After;
        Console.WriteLine($"{who}/{seat}/{c.Left.Action.Frame} x={A(c).X:R},{D(c).X:R} width={A(c).Width}");
    }
    bool authored=false;int limit=0;
    for(int i=0;i<50;i++)
    {
        Step(toward,toward);
        var width=A(c).Width;
        if(width.EdgeFront==(who==3?5:10)&&width.EdgeBack==0&&width.PlayerFront==0&&width.PlayerBack==0)
            authored=true;
        if(authored&&++limit>=12)break;
    }
    Need(authored&&limit>=12,"actual source width reached and sustained");
    Need(Math.Abs(D(c).X)==160,"receiver board edge");
    var beforeAttack=c;
    Step(0,0);
    string refusal=""; bool contact=false,refused=false,velocityFrozen=false,helperAdvanced=false,maskObserved=false,positionMoved=false; int hits=0,attackFrames=0;
    for(int i=0;i<70;i++)
    {
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,seat==0&&i==0?(who==3?SourceCommandKeys.X:SourceCommandKeys.A):0,seat==1&&i==0?(who==3?SourceCommandKeys.X:SourceCommandKeys.A):0);
        var wire=SourceImportedRoundCheckpoint.Capture(c);
        var next=p.StepCornerCombat(c,input);
        var replay=p.StepCornerCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
        Need(next.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(next.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"near attack rollback");
        if(next.Status!=SourceImportedRoundStatus.Advanced)
        {
            Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(next.After)),"new blocker atomic");
            Console.WriteLine($"REFUSE follow-on {who}/{seat}/{c.Left.Action.Frame}: {next.Status} {next.Reason}");
            refused=true;refusal=next.Reason??"";break;
        }
        var previousAttack=c;
        c=next.After;attackFrames++;
        if(who==4&&previousAttack.Left.Action.Frame==42)
        {
            var a=A(previousAttack);var b=A(c);var f=a.Floats[18];
            Console.WriteLine($"Terry position step {seat}: x={a.X:R}->{b.X:R}, fvar18={f:R}, vx={a.VelocityX:R}->{b.VelocityX:R}");
            positionMoved=f==-6f&&a.VelocityX==0&&b.VelocityX==0&&b.X==a.X+a.Facing*f;
        }
        if(previousAttack.Ground is {} prior)
        {
            if(prior.AttackerFreeze>0)Need(A(c).Time==A(previousAttack).Time,"attacker state clock frozen");
            if(who==3&&!prior.Paid)
            {
                var vars=A(c).Execution.Variables;
                float expected=-5.75f-((vars["var(12)"]!=0||vars["var(13)"]!=0)?1.35f:0f);
                float moved=(A(c).X-A(previousAttack).X)*A(c).Facing;
                Console.WriteLine($"zero source vx={A(c).VelocityX:R} expected={expected:R} moved={moved:R} freeze={prior.AttackerFreeze}");
                if(prior.AttackerFreeze>0?A(c).VelocityX==expected:Math.Abs(moved-expected)<.0001f)velocityFrozen=true;
            }
            if(who==4&&prior.AttackerFreeze>0)
            {
                if((seat==0?c.LeftHitBy:c.RightHitBy)?.Any(m=>m.Exclusion&&m.Postures==7&&m.Time==1)==true)maskObserved=true;
                foreach(var helper in previousAttack.Pair.Helpers!.Instances.Where(h=>h.Birth.Seat==seat&&h.Birth.KeyControl))
                {
                    var now=c.Pair.Helpers!.Instances.FirstOrDefault(h=>h.Birth.NativeId==helper.Birth.NativeId);
                    if(now!=null)
                    {
                        Need(now.Cursor.Frame==helper.Cursor.Frame+1&&now.Commands!.Frame==helper.Commands!.Frame+1,"independent helper clock during root freeze");
                        helperAdvanced=true;
                    }
                }
            }
        }
        if(c.Ground is {} g)
        {
            Need(g.CornerPush is {Initial:0,Remaining:0},"original authored zero cornerpush");
            if(!g.Paid)hits++;
            if(g.Paid&&g.Recovered){contact=true;break;}
        }
    }
    Need(hits==1&&c.Continuity!.Paid.Count==1&&contact&&!refused,"actual near source attack once and scoped recovery or follow-on refusal");
    Need(who==3?velocityFrozen:helperAdvanced&&maskObserved&&positionMoved,"source velocity write or independent helper command clock and ordered position observed");
    Console.WriteLine($"PASS actual hit {who}/{seat} {attackFrames} frames, recovered={contact}, followOnRefused={refused}");
    c=beforeAttack;
    bool cleared=false;
    var retreat=seat==0?SourceCommandKeys.Left:SourceCommandKeys.Right;
    for(int i=0;i<20;i++)
    {
        Step(retreat,retreat);
        if(A(c).Width==default&&Math.Abs(D(c).X)<145){cleared=true;break;}
    }
    Need(cleared,"source width reset when no longer near the edge");
    Console.WriteLine($"PASS near attack {who}/{seat} {c.Left.Action.Frame-1} frames");
}
