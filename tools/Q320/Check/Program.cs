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
float V(int d,string direction)=>BitConverter.UInt32BitsToSingle(velocities[d].GetProperty("velocity.walk."+direction+".x").GetUInt32());
Need(banks.All(b=>b.Actions.Profile.BodyPush==new SourceBodyPushProfile(100,1)),"five real source profiles");
int passed=0;
foreach(int d in Enumerable.Range(0,5))foreach(int seat in new[]{0,1})
{
    int other=d==4?3:0;
    var p=new SourceImportedRoundProgram(seat==0?banks[d]:banks[other],seat==0?banks[other]:banks[d],new(-160,160));
    var c=p.Begin(-35,35,1);
    bool pushed=false;
    for(int tick=0;tick<32;tick++)
    {
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,SourceCommandKeys.Right,SourceCommandKeys.Left);
        var previous=c;
        var wire=SourceImportedRoundCheckpoint.Capture(c);
        var step=p.StepPushingCombat(c,input);
        if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception($"push {d}/{seat}/{tick}: {step.Status} {step.Reason}");
        var replay=p.StepPushingCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
        c=step.After;
        if(tick==0)
        {
            Need(c.Pushing&&c.Directional,"pushing mode serialized");
            try{p.StepDirectionalCombat(c,new(c.Left.Action.Frame,0,0));throw new Exception("legacy host accepted pushing checkpoint");}
            catch(ArgumentException){}
        }
        Need(SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"push rollback");
        float rawL=previous.Left.Action.X+V(seat==0?d:other,"fwd"),rawR=previous.Right.Action.X-V(seat==0?other:d,"fwd");
        if(c.Left.Action.X<rawL-.0001f&&c.Right.Action.X>rawR+.0001f)
        {
            Need(Math.Abs((rawL-c.Left.Action.X)-(c.Right.Action.X-rawR))<.0001f,$"equal native default weights {d}/{seat}/{tick}: rawL={rawL:R} rawR={rawR:R} l={c.Left.Action.X:R} r={c.Right.Action.X:R} lv={c.Left.Action.VelocityX:R} rv={c.Right.Action.VelocityX:R}");
            var leftBox=banks[seat==0?d:other].Actions.PlayerBox("S",c.Left.Action.Width);
            var rightBox=banks[seat==0?other:d].Actions.PlayerBox("S",c.Right.Action.Width);
            float overlap=Math.Min(rawL+leftBox.Right,rawR-rightBox.Left)-Math.Max(rawL+leftBox.Left,rawR-rightBox.Right);
            Need(Math.Abs(rawL-c.Left.Action.X-overlap/2)<.0001f,"native size box overlap split");
            pushed=true;
        }
        Need(c.Left.Action.X<c.Right.Action.X,"no crossing");
    }
    Need(pushed,"actual body push");
    Console.WriteLine($"PASS body push {d}/{seat} 32 frames");
    passed++;
}
Need(passed==10,"all role pairs mirrored");
foreach(int seat in new[]{0,1})
{
    var p=new SourceImportedRoundProgram(banks[0],banks[0],new(-160,160));
    var c=p.Begin(seat==0?-120:55,seat==0?-55:120,1);
    var toward=seat==0?SourceCommandKeys.Left:SourceCommandKeys.Right;
    bool wall=false,reallocated=false,hit=false;
    for(int tick=0;tick<85;tick++)
    {
        var before=c;
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,toward,toward);
        var wire=SourceImportedRoundCheckpoint.Capture(c);
        var step=p.StepPushingCombat(c,input);
        Need(step.Status==SourceImportedRoundStatus.Advanced,$"wall/{seat}/{tick} {step.Status}: {step.Reason}");
        c=step.After;
        var replay=p.StepPushingCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
        Need(SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"wall rollback");
        var corner=seat==0?c.Left.Action:c.Right.Action;
        var walker=seat==0?c.Right.Action:c.Left.Action;
        if(Math.Abs(corner.X)==160)
        {
            wall=true;
            var previous=seat==0?before.Right.Action:before.Left.Action;
            float raw=previous.X+V(0,"fwd")*walker.Facing;
            float oldDistance=Math.Abs(previous.X-corner.X);
            float distance=Math.Abs(walker.X-corner.X);
            if(Math.Abs(walker.X-raw)>.01f&&Math.Abs(distance-oldDistance)<.001f)reallocated=true;
        }
        Need(c.Left.Action.X>=-160&&c.Right.Action.X<=160&&c.Left.Action.X<c.Right.Action.X,"center stage bounds");
        if(reallocated)break;
    }
    Need(wall&&reallocated,"native wall clamp and remainder");
    for(int tick=0;tick<8;tick++)
    {
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,seat==1&&tick==0?SourceCommandKeys.A:0,seat==0&&tick==0?SourceCommandKeys.A:0);
        var wire=SourceImportedRoundCheckpoint.Capture(c);
        var step=p.StepPushingCombat(c,input);
        var replay=p.StepPushingCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
        Need(SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"wall contact rollback");
        Need(step.Status==SourceImportedRoundStatus.Advanced,$"wall contact/{seat}/{tick} {step.Status}: {step.Reason}");
        c=step.After;
        if(c.Ground is {} g)
        {
            var receiver=seat==0?c.Left.Action:c.Right.Action;
            Need(g.Receipt.ReceiverX==receiver.X,"postpush receipt position");
            hit=true;break;
        }
    }
    Need(hit,"wall approach allows actual attack");
    Console.WriteLine($"PASS wall and hit {seat} {c.Left.Action.Frame-1} frames");
}
