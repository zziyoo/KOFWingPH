using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
static SourceUnifiedRootProgram Read(string dir)
{
    byte[] FileBytes(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
    var m=FileBytes("source-unified-root.json");
    return SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),FileBytes("source-command-bank.json"),FileBytes("source-ordered-selection.json"),FileBytes("source-ordered-negative.json"),FileBytes("source-action-bank.json"));
}
var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(args[0],i.ToString()))).ToArray();
int horizon=args.Length>1?int.Parse(args[1]):24;
bool reverse=args.Length>2&&args[2]=="right";
if(args.Length>2&&args[2]=="bounds")
{
    var fixture=Read(args[3]);
    var p=new SourceImportedRoundProgram(fixture,fixture,new(-160,160));
    void Reject(Action a){try{a();throw new Exception("invalid boundary accepted");}catch(ArgumentException){}}
    Reject(()=>p.Begin(-5,5,1));
    var cursor=p.Begin(-145,35,1);
    var another=new SourceImportedRoundProgram(fixture,fixture,new(-180,180));
    Reject(()=>another.Step(cursor,new(cursor.Left.Action.Frame,0,0)));
    bool gated=false;
    for(int i=0;i<24;i++)
    {
        var step=p.Step(cursor,new(cursor.Left.Action.Frame,SourceCommandKeys.X,0));
        if(step.Status==SourceImportedRoundStatus.PhysicalBoundary)
        {
            Check(SourceImportedRoundCheckpoint.Capture(cursor).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)),"wall boundary rolled back");
            Console.WriteLine($"wall boundary at tick {cursor.Left.Action.Frame}: {step.Reason}");gated=true;break;
        }
        Check(step.Status==SourceImportedRoundStatus.Advanced,"unexpected wall route "+step.Reason);
        cursor=step.After;
    }
    Check(gated,"wall was not gated");
    Console.WriteLine("overlapping start, stage drift and live wall boundary PASS");
    return;
}
bool native=args.Length>2&&args[2]=="borrowed";
if(native)
{
    foreach(int attacker in new[]{0,1})
    {
        var program=new SourceImportedRoundProgram(banks[attacker==0?3:0],banks[attacker==0?0:3],new(-160,160));
        var cursor=program.Begin(-34,34,1);
        var reached=false;
        for(int i=0;i<24;i++)
        {
            var result=program.Step(cursor,new(cursor.Left.Action.Frame,attacker==0&&i==0?SourceCommandKeys.B:0,attacker==1&&i==0?SourceCommandKeys.B:0));
            if(result.Status!=SourceImportedRoundStatus.Advanced)
            {
                Console.WriteLine($"borrowed {attacker}: {i} frames, {result.Status} {result.Reason}");
                if(result.Status==SourceImportedRoundStatus.ContactPending)
                {
                    var c=result.Contacts.First(x=>x.AttackerSeat==attacker);
                    Check(c.AttackerState==230&&c.Proposal is {State:231,UseAttackerLibrary:true,Facing:1}&&c.Proposal.ActionOwner==banks[3].Actions.Identity&&c.ReceiverOwner==banks[0].Actions.Identity,"borrowed source authority");
                    reached=true;Console.WriteLine(JsonSerializer.Serialize(c));
                }
                break;
            }
            cursor=result.After;
        }
        Check(reached,"mixed borrowed contact did not reach boundary");
    }
    return;
}
int committed=0,contacts=0,refused=0,physical=0,full=0,cases=0,mixedContacts=0;
foreach(int left in Enumerable.Range(0,5))
foreach(int right in Enumerable.Range(0,5))
{
    var program=new SourceImportedRoundProgram(banks[left],banks[right],new(-160,160));
    foreach(var key in new[]{SourceCommandKeys.None,SourceCommandKeys.X,SourceCommandKeys.Y,SourceCommandKeys.A,SourceCommandKeys.B,SourceCommandKeys.Right|SourceCommandKeys.X,SourceCommandKeys.Down|SourceCommandKeys.X})
    {
        var cursor=program.Begin(-35,35,1);
        Check(cursor.Left.Action.Identity==banks[left].Actions.Identity&&cursor.Right.Action.Identity==banks[right].Actions.Identity,"actual two source owners");
        if(left==2)Check(cursor.LeftHitBy?.Any(x=>x.Exclusion&&x.Postures==7&&x.Time==1)==true,"Rugal own source entry mask");
        if(right==2)Check(cursor.RightHitBy?.Any(x=>x.Exclusion&&x.Postures==7&&x.Time==1)==true,"Rugal peer source entry mask");
        cases++;
        bool done=true;
        for(int i=0;i<horizon;i++)
        {
            var held=i==0?key:SourceCommandKeys.None;
            var mirrored=held== (SourceCommandKeys.Right|SourceCommandKeys.X)?SourceCommandKeys.Left|SourceCommandKeys.X:held;
            var input=new SourceImportedRoundInput(cursor.Left.Action.Frame,reverse?SourceCommandKeys.None:held,reverse?mirrored:SourceCommandKeys.None);
            var before=SourceImportedRoundCheckpoint.Capture(cursor);
            var result=program.Step(cursor,input);
            var replay=program.Step(SourceImportedRoundCheckpoint.Restore(before),input);
            Check(result.Status==replay.Status&&result.Reason==replay.Reason&&JsonSerializer.Serialize(result.Contacts)==JsonSerializer.Serialize(replay.Contacts)&&SourceImportedRoundCheckpoint.Capture(result.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact checkpoint replay");
            if(result.Status!=SourceImportedRoundStatus.Advanced)
            {
                Check(before.SequenceEqual(SourceImportedRoundCheckpoint.Capture(result.After)),"blocked frame changed authoritative state");
                if(result.Status==SourceImportedRoundStatus.ContactPending)
                {
                    contacts++;if(left!=right)mixedContacts++;
                    Check(result.Contacts.Count>0&&result.Contacts.All(c=>c.Frame==input.Frame&&c.AttackerOwner==banks[c.AttackerSeat==0?left:right].Actions.Identity&&c.ReceiverOwner==banks[c.ReceiverSeat==0?left:right].Actions.Identity),"source contact ownership");
                    Check(result.Contacts.All(c=>c.Proposal==null||c.Proposal.ActionOwner==c.AttackerOwner),"source receiver proposal owner");
                }
                else if(result.Status==SourceImportedRoundStatus.PhysicalBoundary)physical++;
                else refused++;
                Console.WriteLine($"{left}/{right} {key}: {i} frames, {result.Status} {result.Reason}, contacts={JsonSerializer.Serialize(result.Contacts)}");
                done=false;break;
            }
            Check(result.After.Left.Action.Frame==input.Frame+1&&result.After.Right.Action.Frame==input.Frame+1,"clock advancement");
            cursor=result.After;committed++;
        }
        if(done){full++;Console.WriteLine($"{left}/{right} {key}: {horizon} frames");}
        try{program.Step(cursor,new(cursor.Left.Action.Frame-1,SourceCommandKeys.None,SourceCommandKeys.None));throw new Exception("stale tick accepted");}catch(ArgumentException){}
    }
}
Check(cases==175&&committed>0&&mixedContacts>0,"actual mixed matrix reached independently owned contacts");
Console.WriteLine($"Q313: {cases} cases, {committed} committed pre-contact frames, {full} full horizons, {contacts} contact boundaries ({mixedContacts} mixed), {physical} physical boundaries, {refused} source refusals");
