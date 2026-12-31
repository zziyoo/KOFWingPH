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
foreach(bool synthetic in (args.Length==2?new[]{false,true}:new[]{false}))
foreach(int attackerSeat in new[]{0,1})foreach(bool guard in new[]{false,true})foreach(int location in (synthetic?new[]{1}:new[]{1,0,2}))
{
    bool wall=location!=0;
    var bank=synthetic?Read(args[1]):banks[0];
    var p=new SourceImportedRoundProgram(bank,bank,new(-160,160));
    var c=wall?p.Begin(attackerSeat==0?55:-120,attackerSeat==0?120:-55,1):p.Begin(-35,35,1);
    var toward=attackerSeat==0?SourceCommandKeys.Right:SourceCommandKeys.Left;
    SourceActionCursor A(SourceImportedRoundCursor s)=>attackerSeat==0?s.Left.Action:s.Right.Action;
    SourceActionCursor D(SourceImportedRoundCursor s)=>attackerSeat==0?s.Right.Action:s.Left.Action;
    SourceImportedRoundStep Step(SourceCommandKeys ak,SourceCommandKeys dk)
    {
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,attackerSeat==0?ak:dk,attackerSeat==0?dk:ak);
        var wire=SourceImportedRoundCheckpoint.Capture(c);
        var next=p.StepCornerCombat(c,input);
        Need(next.Status==SourceImportedRoundStatus.Advanced,$"{attackerSeat}/{guard}/{wall}/{c.Left.Action.Frame}: {next.Status} {next.Reason}");
        var replay=p.StepCornerCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
        Need(SourceImportedRoundCheckpoint.Capture(next.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"corner replay");
        c=next.After;return next;
    }
    if(wall)
    {
        for(int i=0;i<70;i++)
        {
            Step(toward,toward);
            if(Math.Abs(D(c).X)>=(location==1?160:148.5f))break;
        }
        Need(location==1?Math.Abs(D(c).X)==160:Math.Abs(D(c).X)>=148.5f&&Math.Abs(D(c).X)<160,"receiver wall approach");
    }
    // Brake the walk for a frame before selecting a normal.
    Step(0,0);
    bool contacted=false,recoiled=false,recovered=false,partial=false;
    float attackX=0;
    for(int i=0;i<80;i++)
    {
        var prev=c;
        Step(i==0?SourceCommandKeys.A:0,guard&&i>=1?toward:0);
        if(c.Ground is not {} hit)continue;
        if(prev.Ground is {CornerPush:{} old} previous)
        {
            var target=D(prev);
            float expected=0,remaining=old.Remaining;
            if(previous.AttackerFreeze==0&&remaining!=0)
            {
                float predict=target.X+target.VelocityX*target.Facing;
                if(predict<=-160||predict>=160)
                {
                    float move=Math.Abs(Math.Clamp(predict,-160,160)-target.X);
                    if(move<Math.Abs(remaining))
                    {
                        expected=remaining-Math.Sign(remaining)*move;
                        if(move>0)partial=true;
                    }
                }
                remaining*=synthetic&&guard?.5f:.7f;
                if(Math.Abs(remaining)<1)remaining=0;
            }
            Need(Math.Abs(A(c).X-A(prev).X-expected)<.0001f,"native per-frame corner offset before body contact");
            Need(hit.CornerPush!.Remaining==remaining,"native hitpause/decay clock");
        }
        if(!hit.Paid)
        {
            Need(hit.Receipt.Guarded==guard&&hit.Receipt.AttackerState==230,"expected source far normal hit or guard");
            float initial=(synthetic?(guard?-5f:0f):-6f*1.3f)*A(c).Facing;
            Need(hit.CornerPush is {} cp&&cp.Initial==initial&&cp.Remaining==cp.Initial&&cp.Multiplier==(synthetic&&guard?.5f:.7f),"native finalized and authored corner values");
            try{p.StepPushingCombat(c,new(c.Left.Action.Frame,0,0));throw new Exception("mixed corner checkpoint accepted");}
            catch(ArgumentException){}
            contacted=true;attackX=A(c).X;
            Console.WriteLine($"contact {attackerSeat}/{guard}/{wall}: {A(c).X:R} {D(c).X:R} state={hit.Receipt.AttackerState} activation={hit.ActivationTime} vx={hit.Receipt.XVelocity:R} pause={hit.AttackerFreeze}");
        }
        if(A(prev).X!=A(c).X)Console.WriteLine($"move {i}: {A(prev).X:R}->{A(c).X:R} defender={D(prev).X:R}->{D(c).X:R} dv={D(c).VelocityX:R}");
        if((A(c).X-attackX)*A(c).Facing<-.1f)recoiled=true;
        if(hit.Paid&&hit.Recovered){recovered=true;break;}
    }
    Need(contacted&&recovered&&recoiled==(wall&&(!synthetic||guard)),$"native corner recoil {attackerSeat}/{guard}/{wall}: contact {contacted}, recoil {recoiled}, recovery {recovered}");
    Need(c.Continuity!.Paid.Count==1,"single payment");
    if(location==2)Need(partial,"actual partial target movement subtracted");
    Console.WriteLine($"PASS {(synthetic?"fixture":"corner")} {attackerSeat}/{guard}/{location} {c.Left.Action.Frame-1} frames");
}
