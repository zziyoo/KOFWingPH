using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

bool coreOnly=args.Contains("--core-only");
args=args.Where(a=>a!="--core-only").ToArray();
if(args.Length is not (4 or 5))throw new ArgumentException("BirthCheck CONTROL Q69 NATIVE OTHER_MOTION [TERRY] [--core-only]");
static byte[] Read(string dir,string name)=>File.ReadAllBytes(Path.Combine(dir,name+".json"));
static void Check(bool test,string why)
{
    if(!test)throw new InvalidDataException(why);
}
int rejected=0,steps=0,hits=0,ai=0,terry=0;
void Reject(Action test,string why,string? reason=null)
{
    try{test();}
    catch(ArgumentException e) when(reason==null||e.Message.Contains(reason)){rejected++;return;}
    throw new InvalidDataException("Accepted "+why);
}
var stage=new StageDefinition(-600,600,0,50);
var motion=Read(args[0],"motion");
Check(motion.SequenceEqual(Read(args[1],"motion")),"motion ABI drift");
SourceActualNeutralProgram Load()=>SourceActualNeutralProgram.ParseOwnedBattle(Read(args[1],"battle"),Read(args[1],"root"),motion);
var program=Load();
var legacy=BattleSimulation.ForOwnedBattle(program,stage);
var old=legacy.CreateOwnedBattleStart(-40,40,1);
Check(!System.Text.Encoding.UTF8.GetString(BattleCheckpoint.Write(old)).Contains("BirthPalette"),"changed legacy ABI");
SourceOwnedRootBirth Birth(int n)=>SourceOwnedRootBirth.Parse(Read(args[0],"birth-"+n),motion);
var first=Birth(1);
Check(first.Palette.ActSha256==Birth(7).Palette.ActSha256&&first.Palette!=Birth(7).Palette,"slot alias");
Check(Birth(2).Palette.ActSha256==Birth(12).Palette.ActSha256&&Birth(2).Palette!=Birth(12).Palette,"slot alias");
Reject(()=>SourceOwnedRootBirth.Parse([..Read(args[0],"birth-1"),32],motion),"birth bytes");
Reject(()=>SourceOwnedRootBirth.Parse(Read(args[0],"birth-1"),[..motion,32]),"motion bytes");
Reject(()=>SourceOwnedRootBirth.Parse(Read(args[0],"birth-1"),motion,[]),"unproved plan");
var otherMotion=File.ReadAllBytes(args[3]);
SourceOwnedCommonMotionProgram.Parse(otherMotion);
Reject(()=>SourceOwnedRootBirth.Parse(Read(args[0],"birth-1"),otherMotion),"other confirmed owner","Foreign birth");
foreach(string key in new[]{"actSha256","sffSha256","archiveSha256","definitionSha256","rgbaSha256","owner","slot","finalLinked"})
{
    var node=JsonNode.Parse(Read(args[0],"birth-1"))!;
    if(key=="slot")node[key]=2;
    else if(key=="finalLinked")node[key]=true;
    else node[key]=new string('0',64);
    Reject(()=>SourceOwnedRootBirth.Parse(JsonSerializer.SerializeToUtf8Bytes(node),motion),"changed "+key);
}

static string View(BattleState state,int i)
{
    var f=state.Fighter(i);
    var h=f.SourceActualNeutralHost!;
    var r=h.Root;
    var round=h.OwnedRound!;
    return $"{r.State}/{r.Time}/{r.Animation}/{(round.Control?"true":"false")}/{r.PositionX:x8}/{r.VelocityX:x8}/"+
        $"{f.Health}/{r.Power}/{r.Variables[59]}/{round.BirthPalette!.Slot}/{f.HitstopRemainingFrames}/{r.Facing}";
}
foreach(int slot in new[]{7,12,1,2})
foreach(int seat in new[]{0,1})
{
    var chosen=Birth(slot);
    BattleSimulation Make(bool fresh=false)=>BattleSimulation.ForOwnedBattle(fresh?Load():program,stage,
        seat==0?chosen:first,seat==1?chosen:first);
    var sim=Make();
    int other=1-seat;
    var state=sim.CreateOwnedBattleStart(-40,40,1);
    Check(state.Fighter(seat).SourceActualNeutralHost!.Root.State==5900,"missing 5900");
    Reject(()=>sim.Step(old,FrameInput.Empty(0)),"implicit checkpoint");
    Reject(()=>legacy.Step(state,FrameInput.Empty(0)),"explicit checkpoint in legacy host");
    if(slot!=1)
        Reject(()=>BattleSimulation.ForOwnedBattle(program,stage,first,first).Step(state,FrameInput.Empty(0)),"reassigned selection");
    string[] rows=[];
    if(!coreOnly)
    {
        var lines=File.ReadAllLines(Path.Combine(args[2],$"control-{slot}-{seat}.log"));
        Check(lines.Contains($"BIRTH {seat} {slot} {chosen.RgbaSha256}")&&lines.Contains($"BIRTH {other} 1 {first.RgbaSha256}")&&
            lines.Contains("PASS"),"native key bank/ACT mismatch");
        rows=lines.Where(l=>l.StartsWith("STEP ")).ToArray();
        Check(rows.Length==(slot>=7?360:166),"native length");
    }
    var cursor=new SourceRandomFrame(SourceRandomState.Begin(1));
    int paid=0;
    for(int t=0;t<(coreOnly?(slot>=7?360:166):rows.Length);t++)
    {
        var before=BattleCheckpoint.Write(state);
        if(slot>=7&&t==1)
        {
            Check(coreOnly||rows[t].Split(' ')[5].Split('/')[8]=="1"&&rows[120].Split(' ')[5].Split('/')[0]!="0",
                "native global AI activation missing");
            Reject(()=>sim.Step(state,FrameInput.Empty(t)),"human AI override","global write 59");
            Reject(()=>Make(true).Step(BattleCheckpoint.Read(before),FrameInput.Empty(t)),"restored AI override","global write 59");
            Check(before.SequenceEqual(BattleCheckpoint.Write(state)),"rejection mutated checkpoint");
            ai++;
            break;
        }
        var key=t==125?InputBits.LightPunch:t is >=157 and <=159?(seat==0?InputBits.Left:InputBits.Right):0;
        var input=new FrameInput(t,seat==0?key:0,seat==1?key:0);
        int nativeKey=t==125?128:t is >=157 and <=159?(seat==0?4:8):0;
        var step=sim.Step(state,input);
        var replay=Make(t is 0 or 119 or 125 or 128 or 129 or 157).Step(BattleCheckpoint.Read(before),input);
        Check(BattleCheckpoint.Write(step.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&
            step.Events.SequenceEqual(replay.Events)&&before.SequenceEqual(BattleCheckpoint.Write(state)),"replay");
        state=step.State;
        Check(state.Fighter(seat).SourceActualNeutralHost!.OwnedRound!.BirthPalette==chosen.Palette&&
            state.Fighter(other).SourceActualNeutralHost!.OwnedRound!.BirthPalette==first.Palette,"lost palette");
        if(!coreOnly)
        {
            var row=rows[t].Split(' ');
            int limit=16;
            while(cursor.State.Seed!=int.Parse(row[4])&&limit-->0)cursor.Next();
            Check(state.SourceRandom==cursor.State,"random call count "+t);
            var expected=$"STEP {t} {nativeKey} 0 {cursor.State.Seed} {View(state,seat)} {View(state,other)}";
            Check(rows[t]==expected,$"native mismatch {seat}/{slot} {rows[t]} vs {expected}");
        }
        else if(slot<7)
        {
            var a=state.Fighter(seat).SourceActualNeutralHost!;
            var b=state.Fighter(other).SourceActualNeutralHost!;
            if(t==120)Check(a.OwnedRound!.Control&&b.OwnedRound!.Control,"control at reported boundary");
            if(t==125)Check(a.Root.State==200,"original light punch");
            if(t==129)Check(a.Root.Power==62&&b.Root.Power==20&&state.Fighter(other).Health==1444,"original payment and power");
            if(t is >=157 and <=159)Check(a.Root.State==20&&a.Root.Animation==21,"original back walk");
            if(t==160)Check(a.Root.State==0,"original walk recovery");
        }
        int count=step.Events.Count(e=>e.Type==BattleEventType.Hit);
        Check(count==(t==129?1:0),"payment timing");
        paid+=count;
        steps++;
        if(t==125)
        {
            var bad=JsonNode.Parse(BattleCheckpoint.Write(state))!;
            bad["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!["OwnedRound"]!["BirthPalette"]!["Slot"]=7;
            Reject(()=>sim.Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(bad)),FrameInput.Empty(t+1)),"snapshot palette replacement");
        }
    }
    Check(paid==(slot>=7?0:1),"missing/duplicate hit");
    hits+=paid;
}

if(args.Length==5)
{
    byte[] Get(string name)=>Read(args[4],name);
    foreach(int slot in new[]{1,2,4,12})
    {
        var body=Get("motion");
        var birth=Get("birth-"+slot);
        var plan=Get("local-"+slot);
        var selected=SourceOwnedRootBirth.Parse(birth,body,plan);
        var previous=SourceOwnedRootBirth.Parse(birth,Get("motion-legacy"),plan);
        Check(selected.Palette.Slot==slot&&previous.Palette==selected.Palette,"wrong Terry slot");
        if(!coreOnly)foreach(int seat in new[]{0,1})
        {
            var observed=File.ReadAllLines(Path.Combine(args[2],$"terry-{slot}-{seat}.log"));
            Check(observed.Contains($"BIRTH {seat} {slot} {selected.RgbaSha256}")&&
                observed.Contains($"BIRTH {1-seat} 1 {first.RgbaSha256}")&&observed.Contains("PASS")&&
                observed.Count(l=>l.StartsWith("STEP "))==360,"Terry native selection");
        }
        foreach(var facing in new[]{1,-1})
        foreach(var mode in new[]{0,2})
        {
            // These are Q65 isolated bodies, never a root startup.
            var cursorA=selected.Motion.Start(facing,mode,0);
            var cursorB=previous.Motion.Start(facing,mode,0);
            foreach(var direction in new[]{0,1,1,0,-1,0})
            {
                var a=selected.Motion.Step(cursorA,direction);
                var b=previous.Motion.Step(cursorB,direction);
                Check(a==b,"owned motion wire disagreement");
                cursorA=a.After;
                cursorB=b.After;
            }
        }
        Reject(()=>SourceOwnedRootBirth.Parse(birth,body),"missing Q7 plan");
        Reject(()=>SourceOwnedRootBirth.Parse(birth,body,Get(slot==1?"local-4":"local-1")),"foreign Q7 slot");
        Reject(()=>SourceOwnedRootBirth.Parse(birth,motion,plan),"foreign motion");
        Reject(()=>BattleSimulation.ForOwnedBattle(program,stage,first,selected),"foreign opening");
        Reject(()=>BattleSimulation.ForOwnedBattle(program,stage,selected,first),"foreign opening");
        terry++;
    }
}
if(coreOnly)Console.WriteLine("Core-only: no native logs compared; Terry motion isolated, not BattleSimulation opening.");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores=steps,hits,ai,rejected,terry}));
