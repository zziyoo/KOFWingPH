using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
static SourceUnifiedRootProgram Read(string dir)
{
    byte[] ReadFile(string name)=>File.ReadAllBytes(Path.Combine(dir,name));
    var manifest=ReadFile("source-unified-root.json");
    return SourceUnifiedRootProgram.Parse(manifest,Convert.ToHexString(SHA256.HashData(manifest)).ToLowerInvariant(),ReadFile("source-command-bank.json"),ReadFile("source-ordered-selection.json"),ReadFile("source-ordered-negative.json"),ReadFile("source-action-bank.json"));
}
var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(args[0],i.ToString()))).ToArray();
if(args.Length>1&&args[1]=="fixture")
{
    var b=Read(args[2]);var p=new SourceImportedRoundProgram(b,b,new(-160,160));
    var tests=new[]{(SourceCommandKeys.X,SourceCommandKeys.None,SourceImportedContactKind.Hit,5000,100,70,60,5,6,16),
        (SourceCommandKeys.X,SourceCommandKeys.Right,SourceImportedContactKind.Guard,150,5,35,30,4,3,11),
        (SourceCommandKeys.X,SourceCommandKeys.Right|SourceCommandKeys.Down,SourceImportedContactKind.Guard,152,5,35,30,4,3,11),
        (SourceCommandKeys.A,SourceCommandKeys.Right|SourceCommandKeys.Down,SourceImportedContactKind.Miss,0,0,0,0,0,0,0),
        (SourceCommandKeys.X,SourceCommandKeys.Y,SourceImportedContactKind.Miss,0,0,0,0,0,0,0),
        (SourceCommandKeys.X,SourceCommandKeys.X,SourceImportedContactKind.Unlinked,0,0,0,0,0,0,0)};
    foreach(var (l,r,kind,stateNum,damage,ap,dp,freeze,shake,time) in tests)
    {
        var before=p.Begin(-30,30,1);var input=new SourceImportedRoundInput(before.Left.Action.Frame,l,r);
        var result=p.StepCombat(before,input);var decision=result.Decisions?.Single()??throw new Exception($"Missing fixture contact {l}/{r}: {result.Status} {result.Reason}");
        Check(decision.Kind==kind,$"fixture {l}/{r} {decision.Kind} {decision.Reason}, expected {kind}");
        var replay=p.StepCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(before)),input);
        Check(JsonSerializer.Serialize(decision)==JsonSerializer.Serialize(replay.Decisions!.Single()),"exact decision replay");
        if(kind==SourceImportedContactKind.Miss)
            Check(result.Status==SourceImportedRoundStatus.Advanced&&result.After.Left.Action.Frame==before.Left.Action.Frame+1&&decision.Receipt==null,"miss safely advances");
        else
        {
            Check(SourceImportedRoundCheckpoint.Capture(before).SequenceEqual(SourceImportedRoundCheckpoint.Capture(result.After)),"unlinked contact does not pay or advance");
            if(kind!=SourceImportedContactKind.Unlinked)
            {
                var x=decision.Receipt!;
                Check(x.ReceiverState==stateNum&&x.Damage==damage&&x.AttackerPowerAfter==ap&&x.ReceiverPowerAfter==dp&&
                    x.AttackerFreeze==freeze&&x.ReceiverShake==shake&&x.HitTime==time,$"native fixture payment: {JsonSerializer.Serialize(x)}");
                Check(x.ReceiverStateOwner==b.Actions.Identity&&x.ReceiverAnimationOwner==b.Actions.Identity&&x.ReceiverStateOwnerSeat==x.ReceiverSeat&&x.ReceiverAnimationOwnerSeat==x.ReceiverSeat,"own guard/hit routing, including identical bank mirrors");
            }
        }
        Console.WriteLine($"{l}/{r}: {kind}");
    }
    var mixed=new SourceImportedRoundProgram(b,banks[0],new(-160,160));
    var initial=mixed.Begin(-30,30,1);
    var borrowed=mixed.StepCombat(initial,new(initial.Left.Action.Frame,SourceCommandKeys.B,0)).Decisions!.Single().Receipt!;
    Check(borrowed.ReceiverState==5000&&borrowed.ReceiverStateOwner==b.Actions.Identity&&borrowed.ReceiverStateOwnerSeat==0&&borrowed.ReceiverAnimationOwner==banks[0].Actions.Identity&&borrowed.ReceiverAnimationOwnerSeat==1,
        "explicit p2getp1state alone borrows default common hit state; animation remains receiver-owned");
    Console.WriteLine("Standalone p2getp1state: borrowed common state 5000");
    return;
}
if(args.Length>1&&args[1]=="nativeguard")
{
    var receiver=Read(args[2]);
    foreach(int attacker in new[]{0,1})
    {
        var p=new SourceImportedRoundProgram(attacker==0?banks[3]:receiver,attacker==0?receiver:banks[3],new(-160,160));
        var cursor=p.Begin(-34,34,1);bool found=false;
        for(int i=0;i<24;i++)
        {
            // Actual Zero source attack; the receiver uses a self-authored guard-entry pose,
            // not a claim that the original Kriz guard-entry host is already wired.
            var input=new SourceImportedRoundInput(cursor.Left.Action.Frame,attacker==0?(i==0?SourceCommandKeys.B:0):SourceCommandKeys.Left,
                attacker==1?(i==0?SourceCommandKeys.B:0):SourceCommandKeys.Right);
            var step=p.StepCombat(cursor,input);
            if(step.Status!=SourceImportedRoundStatus.Advanced)
            {
                var decision=step.Decisions?.Single()??throw new Exception(step.Reason);
                Check(decision.Kind==SourceImportedContactKind.Guard,decision.Reason??"expected guard");
                var x=decision.Receipt!;
                Check(x.AttackerState==230&&x.ReceiverState==150&&x.Guarded&&x.ReceiverStateOwner==receiver.Actions.Identity&&
                    x.ReceiverLifeBefore==1200&&x.ReceiverLifeAfter==1200&&x.AttackerPowerAfter==125&&x.ReceiverPowerAfter==20&&
                    x.AttackerFreeze==10&&x.ReceiverShake==9&&x.HitTime==17&&x.SlideTime==17&&!x.Fall&&x.AnimType==2&&
                    x.XVelocity==(attacker==0?10.35f:-10.35f)&&x.YVelocity==0&&x.YAcceleration==.55f,"original source native guard receipt");
                Console.WriteLine(JsonSerializer.Serialize(x));found=true;break;
            }
            cursor=step.After;
        }
        Check(found,"original source guard candidate not found");
    }
    return;
}
if(args.Length>1&&args[1]=="matrix")
{
    bool reverse=args.Length>2&&args[2]=="right";int horizon=24,accepted=0,misses=0,unlinked=0,hit=0,guard=0,full=0;
    foreach(int l in Enumerable.Range(0,5))foreach(int r in Enumerable.Range(0,5))
    {
        var p=new SourceImportedRoundProgram(banks[l],banks[r],new(-160,160));
        foreach(var key in new[]{SourceCommandKeys.None,SourceCommandKeys.X,SourceCommandKeys.Y,SourceCommandKeys.A,SourceCommandKeys.B,SourceCommandKeys.Right|SourceCommandKeys.X,SourceCommandKeys.Down|SourceCommandKeys.X})
        {
            var cursor=p.Begin(-35,35,1);bool complete=true;
            for(int i=0;i<horizon;i++)
            {
                var held=i==0?key:0;var mirror=held==(SourceCommandKeys.Right|SourceCommandKeys.X)?SourceCommandKeys.Left|SourceCommandKeys.X:held;
                var input=new SourceImportedRoundInput(cursor.Left.Action.Frame,reverse?0:held,reverse?mirror:0);
                var stateBytes=SourceImportedRoundCheckpoint.Capture(cursor);var result=p.StepCombat(cursor,input);
                var replay=p.StepCombat(SourceImportedRoundCheckpoint.Restore(stateBytes),input);
                Check(result.Status==replay.Status&&JsonSerializer.Serialize(result.Decisions)==JsonSerializer.Serialize(replay.Decisions)&&SourceImportedRoundCheckpoint.Capture(result.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"actual source decision deterministic replay");
                if(result.Decisions?.Any(d=>d.Kind==SourceImportedContactKind.Miss)==true)misses++;
                if(result.Status==SourceImportedRoundStatus.Advanced){accepted++;cursor=result.After;continue;}
                Check(stateBytes.SequenceEqual(SourceImportedRoundCheckpoint.Capture(result.After)),"unlinked source did not roll back");
                var d=result.Decisions?.Single();
                if(d?.Kind==SourceImportedContactKind.Hit)hit++;
                else if(d?.Kind==SourceImportedContactKind.Guard)guard++;
                else unlinked++;
                Console.WriteLine($"{l}/{r} {key}: {i} frames {d?.Kind.ToString()??result.Status.ToString()} {d?.Reason??result.Reason} {JsonSerializer.Serialize(d?.Receipt)}");
                complete=false;break;
            }
            if(complete){full++;Console.WriteLine($"{l}/{r} {key}: {horizon} frames");}
        }
    }
    Check(hit==140&&unlinked==0&&full==35,"all original first-contact cases must resolve or complete horizon");
    Console.WriteLine($"Q314 {args[2]}: 175 cases, {accepted} advanced, {hit} hit receipts, {guard} guard receipts, {misses} immune/mask frames, {unlinked} unlinked, {full} full");
    return;
}
if(args.Length>1&&args[1]=="delayed")
{
    var p=new SourceImportedRoundProgram(banks[3],banks[0],new(-160,160));
    var cursor=p.Begin(-34,34,1);
    for(int i=0;i<6;i++)
    {
        var next=p.StepCombat(cursor,new(cursor.Left.Action.Frame,0,0));
        Check(next.Status==SourceImportedRoundStatus.Advanced,"delayed neutral frame");cursor=next.After;
    }
    for(int i=0;i<24;i++)
    {
        var result=p.StepCombat(cursor,new(cursor.Left.Action.Frame,i==0?SourceCommandKeys.B:0,0));
        if(result.Status==SourceImportedRoundStatus.Advanced){cursor=result.After;continue;}
        var receipt=result.Decisions!.Single().Receipt!;
        Check(receipt.Frame!=8&&receipt.AttackerTime==8,"borrowed contact uses action time, not world frame");
        var phase=SourceImportedBorrowedReceiverPhase.Bind(receipt,banks[3].Actions,banks[0].Actions,File.ReadAllBytes(args[2]),File.ReadAllBytes(args[3]),File.ReadAllBytes(args[4]));
        Check(phase.Advance(phase.Enter()).Paid,"delayed real source receipt pays on receiver update");
        Console.WriteLine($"Delayed contact world={receipt.Frame}, action={receipt.AttackerTime} PASS");
        return;
    }
    throw new Exception("delayed contact not found");
}
foreach(int attacker in new[]{0,1})
{
    var p=new SourceImportedRoundProgram(banks[attacker==0?3:0],banks[attacker==0?0:3],new(-160,160));
    var state=p.Begin(-34,34,1);bool found=false;
    for(int i=0;i<24;i++)
    {
        var input=new SourceImportedRoundInput(state.Left.Action.Frame,attacker==0&&i==0?SourceCommandKeys.B:0,attacker==1&&i==0?SourceCommandKeys.B:0);
        var before=SourceImportedRoundCheckpoint.Capture(state);
        var result=p.StepCombat(state,input);
        if(result.Status!=SourceImportedRoundStatus.Advanced)
        {
            var decision=result.Decisions!.Single();var receipt=decision.Receipt!;
            Check(decision.Kind==SourceImportedContactKind.Hit&&receipt.Frame==8&&receipt.AttackerTime==8&&receipt.ReceiverState==231&&receipt.ReceiverStateOwner==banks[3].Actions.Identity&&receipt.ReceiverAnimationOwner==banks[0].Actions.Identity,"native borrowed state and animation ownership");
            Check(receipt.Damage==118&&receipt.ReceiverLifeBefore==1200&&receipt.ReceiverLifeAfter==1082&&receipt.AttackerPowerAfter==125&&receipt.ReceiverPowerAfter==20,"native pending payment");
            Check(receipt.AttackerFreeze==10&&receipt.ReceiverShake==11&&receipt.HitTime==61&&receipt.Fall&&receipt.AnimType==3&&receipt.GroundType==2,"native hit timings");
            Check(receipt.XVelocity==(attacker==0?10.35f:-10.35f)&&receipt.YVelocity==-.001f&&receipt.YAcceleration==.55f,"native reaction velocities");
            Check(before.SequenceEqual(SourceImportedRoundCheckpoint.Capture(result.After)),"unlinked receiver keeps authoritative pair uncommitted");
            Console.WriteLine(JsonSerializer.Serialize(receipt));
            if(args.Length>1&&args[1]=="receiver")
            {
                var phase=SourceImportedBorrowedReceiverPhase.Bind(receipt,banks[3].Actions,banks[0].Actions,File.ReadAllBytes(args[2]),File.ReadAllBytes(args[3]),File.ReadAllBytes(args[4]));
                var f=phase.Enter();Check(!f.Paid&&f.ReceiverLife==1200&&f.AttackerPower==0,"pending at collision");
                Console.WriteLine($"PHASE {attacker} "+JsonSerializer.Serialize(f));
                try{phase.Advance(f with{ReceiverLife=1});throw new Exception("forged payment accepted");}catch(ArgumentException){}
                int count=0;
                while(!f.Reaction.Returned)
                {
                    var restored=JsonSerializer.Deserialize<SourceImportedBorrowedReceiverCursor>(JsonSerializer.Serialize(f))!;
                    var next=phase.Advance(f);
                    Check(next==phase.Advance(restored),"borrowed payment and receiver replay");
                    Check(next.Paid&&next.ReceiverLife==1082&&next.AttackerPower==125&&next.ReceiverPower==20,"payment applied once at next update");
                    f=next;count++;
                    Console.WriteLine($"PHASE {attacker} "+JsonSerializer.Serialize(f));
                }
                Check(count==81&&f.Reaction.State==0&&f.Reaction.StateOwned&&f.Reaction.AnimationOwned,"verified receiver returned to own standing");
            }
            found=true;break;
        }
        state=result.After;
    }
    Check(found,"no verified borrowed hit");
}
Console.WriteLine("Actual Zero/Kriz first-contact receipt and native pending damage/gauge/timers PASS");
