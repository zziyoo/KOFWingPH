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
foreach(int who in (args.Length>2?Array.Empty<int>():new[]{3,4}))foreach(int seat in new[]{0,1})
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
    bool contact=false,refused=false;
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
            refused=true;break;
        }
        c=next.After;
        if(c.Ground is {} g)
        {
            Need(g.CornerPush is {Initial:0,Remaining:0},"original authored zero cornerpush");
            if(g.Paid&&g.Recovered){contact=true;break;}
        }
    }
    Need(contact||refused,"near attack has an explicit outcome");
    c=beforeAttack;
    bool cleared=false;
    var retreat=seat==0?SourceCommandKeys.Left:SourceCommandKeys.Right;
    for(int i=0;i<20;i++)
    {
        Step(retreat,retreat);
        if(A(c).Width==default&&Math.Abs(D(c).X)<145){cleared=true;break;}
    }
    Need(cleared,"source width reset when no longer near the edge");
    Console.WriteLine($"PASS width {who}/{seat} {c.Left.Action.Frame-1} frames");
}
if(args.Length>1)
{
    var bank=Read(args[1]);var p=new SourceImportedRoundProgram(bank,bank,new(-160,160));
    var c=p.Begin(-35,35,1);
    void Step(SourceCommandKeys l,SourceCommandKeys r)
    {
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,l,r);
        var saved=SourceImportedRoundCheckpoint.Capture(c);
        var step=p.StepCornerCombat(c,input);
        Need(step.Status==SourceImportedRoundStatus.Advanced,$"synthetic Width phase {step.Status}: {step.Reason}");
        var replay=p.StepCornerCombat(SourceImportedRoundCheckpoint.Restore(saved),input);
        Need(SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"synthetic width replay");
        c=step.After;
    }
    Step(0,0);
    Need(c.Left.Action.Width==new SourceActionWidth(7,8,12,0)&&c.Right.Action.Width==new SourceActionWidth(7,8,12,0),"ordered -3 then -2 live geometry");
    Step(SourceCommandKeys.A,0);
    Need(c.Left.Action.Width==new SourceActionWidth(2,1,2,1),"command phase value supersedes previous width");
    Step(0,0);
    Need(c.Left.Action.Width==default,"next nonfrozen action reset");
    bool frozen=false,thawed=false;
    for(int i=0;i<40;i++)
    {
        var before=c;
        Step(0,0);
        if(c.Ground is {Paid:false})Need(c.Left.Action.Width==new SourceActionWidth(0,0,9,0),"authored active hit width");
        if(before.Ground is {AttackerFreeze:>0})
        {
            Need(c.Left.Action.Width==new SourceActionWidth(0,0,9,0),"hitpause retains width");
            frozen=true;
        }
        else if(frozen&&before.Ground is {AttackerFreeze:0})
        {
            Need(c.Left.Action.Width==default,"unfrozen prep clears width");
            thawed=true;break;
        }
    }
    Need(frozen&&thawed,"actual width hitpause and reset");
    Console.WriteLine($"PASS synthetic ordered Width {c.Left.Action.Frame-1} frames");
}
