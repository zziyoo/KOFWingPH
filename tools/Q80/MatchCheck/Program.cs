using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length is <2 or >3)throw new ArgumentException("MatchCheck PRIVATE_PRODUCTS PRIVATE_NATIVE_LOGS [--jump|--exchange|--air]");
bool coreOnly=args[1]=="--core-only";
if(coreOnly)Console.WriteLine("Core-only rehearsal: no native comparison. All original Step/restore/route assertions remain active.");
string mode=args.Length==2?"ground":args[2];
if(mode is not("ground" or "--jump" or "--exchange" or "--air"))throw new ArgumentException("Unknown route.");
bool jumping=mode!="ground",exchange=mode=="--exchange",air=mode=="--air";
int duration=air?2816:exchange?3078:jumping?2798:2636;
byte[] Read(string file)=>File.ReadAllBytes(Path.Combine(args[0],file+".json"));
var names=new[]{"battle","root","motion","mixed","peer","session","roll","match","knockout","victory","jump"};
if(air)names=[..names,"air"];
var files=names.Select(Read).ToArray();
SourceActualNeutralProgram Load()=>SourceActualNeutralProgram.ParseMatchSession(files[0],files[1],files[2],
    files[3],files[4],files[5],files[6],files[7],files[8],files[9],files[10],air?files[11]:null);
var stage=new StageDefinition(-160,160,0,0);
BattleSimulation Host(int seat)=>BattleSimulation.ForMixedOwnedBattle(Load(),seat,stage);
static void Check(bool valid,string why)
{
    if(!valid)throw new InvalidDataException(why);
}

int rejected=0;
void Reject(Action f,string label)
{
    try{f();}
    catch(Exception e)when(e is ArgumentException or InvalidOperationException or JsonException or InvalidDataException)
    {rejected++;return;}
    throw new Exception("Accepted "+label);
}
for(int i=0;i<files.Length;i++)
{
    var saved=files[i];
    files[i]=[..saved,32];
    Reject(()=>Load(),names[i]);
    files[i]=saved;
}
Reject(()=>BattleSimulation.ForMixedOwnedBattle(Load(),0,new StageDefinition(-600,600,0,0)),"stage");
var legacy=BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParseCrossingSession(files[0],
    files[1],files[2],files[3],files[4],files[5],files[6]),0,stage);
Reject(()=>Host(0).Step(legacy.CreateOwnedBattleStart(-35,35,1),FrameInput.Empty(0)),"Q74 as match");

for(int z=0;z<=1;z++)
{
    int k=1-z;
    var check=coreOnly?null:new Native(Path.Combine(args[1],$"full-{z}.log"),z,duration,args[0],air);
    var sim=Host(z);
    int centre=air?45:35;
    var state=sim.CreateOwnedBattleStart(-centre,centre,1);
    if(air)
    {
        var ground=BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParseMatchSession(
            files[0],files[1],files[2],files[3],files[4],files[5],files[6],files[7],files[8],files[9],files[10]),z,stage);
        Reject(()=>ground.Step(state,FrameInput.Empty(0)),"air as ground");
        Reject(()=>sim.Step(ground.CreateOwnedBattleStart(-45,45,1),FrameInput.Empty(0)),"ground as air");
        // Compare the last excluded gap with the first one proved clear
        // by all pairs of attack and idle boxes. Also reject the native
        // contact at 70, even though the jump itself is already linked.
        foreach(int gap in new[]{70,75,76})
        {
            var probe=sim.CreateOwnedBattleStart(-gap/2f,gap/2f,1);
            FrameInput Input(InputBits own)=>new(probe.Frame,z==0?own:0,z==1?own:0);
            void Step(InputBits own=0)=>probe=sim.Step(probe,Input(own)).State;
            while(!probe.Fighter(z).SourceActualNeutralHost!.OwnedRound!.Control)Step();
            for(int i=0;i<4;i++)Step();
            for(int i=0;i<21;i++)Step(i<6?InputBits.Up:0);
            var snapshot=BattleCheckpoint.Write(probe);
            if(gap<76)
            {
                Reject(()=>Step(InputBits.LightPunch),"unsafe aerial approach");
                Check(snapshot.SequenceEqual(BattleCheckpoint.Write(probe)),"rejected press changed source state");
                continue;
            }
            Step(InputBits.LightPunch);
            int occupied=0;
            for(int i=0;i<30;i++)
            {
                if(probe.Fighter(z).SourceActualNeutralHost!.OwnedRound!.Match!.Jump?.Air?.HasClsn1==true)occupied++;
                Step();
            }
            Check(occupied==12&&probe.Fighter(k).Health==1200&&
                probe.Fighter(z).SourceActualNeutralHost!.Root.State==0,"minimum whiff gap or landing");
        }
    }
    if(z==0)Reject(()=>legacy.Step(state,FrameInput.Empty(0)),"match as Q74");
    var replay=Host(z);
    int active=0,airDefs=0,guards=0,finishes=0,koCount=0,flashes=0,voices=0,sparks=0,restored=0,impacts=0,starts=0,paid=0,hits=0;
    int[] winPoses=new int[2];
    void Corrupt(int seat,string key,Action<JsonNode> mutate)
    {
        var tree=JsonNode.Parse(BattleCheckpoint.Write(state))!;
        mutate(tree["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!["OwnedRound"]!["Match"]!);
        Reject(()=>sim.Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)),FrameInput.Empty(state.Frame)),key);
    }
    SourceActualNeutralHostState Actor(int i)=>state.Fighter(i).SourceActualNeutralHost!;
    SourceOwnedRound Round(int i)=>Actor(i).OwnedRound!;
    SourceMatchClock Clock()=>Round(z).Match!.Clock;
    float X(int i)=>BitConverter.UInt32BitsToSingle(Actor(i).Root.PositionX);
    void Tick(InputBits a=0,InputBits b=0)
    {
        var input=new FrameInput(state.Frame,z==0?a:b,z==0?b:a);
        var before=BattleCheckpoint.Write(state);
        if(state.Frame==0)
        {
            var wire=JsonNode.Parse(before)!;
            Check((string?)wire["RootSchema"]==(air?"Q80/C/MixedMatchAir":"Q80/C/MixedMatch"),"schema");
            wire["RootSchema"]="Q74/C/MixedGroundCrossing";
            Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)),"schema downgrade");
        }
        BattleStepResult result;
        try{result=sim.Step(state,input);}
        catch(Exception e){throw new Exception($"seat={z} frame={state.Frame} roots={Actor(z).Root.State}/{Actor(k).Root.State}",e);}
        var again=replay.Step(BattleCheckpoint.Read(before),input);
        Check(before.SequenceEqual(BattleCheckpoint.Write(state))&&
            BattleCheckpoint.Write(again.State).SequenceEqual(BattleCheckpoint.Write(result.State))&&
            again.Events.SequenceEqual(result.Events),"checkpoint replay "+input.Frame);
        restored++;
        if(state.Round.IsFinished)
        {
            Check(result.State.Fighter(k).Health==1200&&result.State.Fighter(z).Health==1500&&
                result.State.Fighter(k).Power==state.Fighter(k).Power&&result.State.Fighter(z).Power==state.Fighter(z).Power&&
                !result.State.Round.IsFinished&&result.State.SourceRandom!.Value.Draws>state.SourceRandom!.Value.Draws,
                "restart payment, health or RNG");
        }
        state=result.State;
        foreach(var e in result.Events)
        {
            if(e.Type==BattleEventType.MoveStarted)starts++;
            if(e.Type==BattleEventType.AttackActive&&e.MoveId=="source-state-600")airDefs++;
            if(e.Type==BattleEventType.Blocked)guards++;
            if(e.Type==BattleEventType.Hit)
            {
                hits++;paid+=e.Amount;
                Check(e.SourceFighterId==z?e.TargetFighterId==k&&e.Amount==(state.Fighter(k).Health==0?24:56):
                    exchange&&e.TargetFighterId==z&&e.Amount==30,"payment");
            }
            if(e.Type==BattleEventType.Knockout)
            {
                Check(e.SourceFighterId==z&&e.TargetFighterId==k&&Clock().Over,"KO outcome");
                koCount++;
            }
            if(e.Type==BattleEventType.RoundEnded)
            {
                Check(e.Amount==(int)state.Round.Outcome&&e.SourceFighterId==z&&Clock().Over,"round outcome");
                finishes++;
            }
            if(e.ActualSound is {Group:11,Sample:0,Channel:-1}&&e.SourceFighterId==k)
            {
                Check(Round(k).Match!.Knockout?.ActiveTicks==1,"KO voice");
                voices++;
            }
            if(e.ActualAux is {Kind:"envcolor"} color)
            {
                int age=Round(z).Match!.FlashTime-1;
                int component=age%2==0?255:0;
                Check(age==flashes%11&&color.A==255&&color.B==component&&color.C==component&&
                    color.D==(age==10?1:2)&&e.SourceFighterId==z,"flash order, color or duration");
                flashes++;
            }
            if(e.ActualAux is {Kind:"hitspark"})sparks++;
            if(e.ActualAux is {Kind:"gamemakeanim"})impacts++;
        }
        if(Round(z).Match!.Sparks.Count>0&&hits==1&&Round(z).LastContact==input.Frame)
            Corrupt(z,"spark lifetime",m=>m["Sparks"]![0]!["Duration"]=999);
        if(Actor(z).Root.State==600)
        {
            var receipt=Round(z).Match!.Jump!.Air!;
            if(receipt.HasClsn1)active++;
            if(receipt.BodyTicks==5)
            {
                Corrupt(z,"aerial activation",m=>m["Jump"]!["Air"]!["HitDefActive"]=false);
                Reject(()=>sim.Step(state,new(state.Frame,z==0?InputBits.LightPunch:0,z==1?InputBits.LightPunch:0)),"cancel");
            }
        }
        if(Actor(z).Root.State is 181 or 182)winPoses[Clock().Number-1]=Actor(z).Root.State;
        if(Round(k).Match!.Knockout is {} ko)
        {
            if(ko.ActiveTicks==0)Reject(()=>sim.Step(state,new(state.Frame,InputBits.LightPunch,0)),"queued lethal re-hit");
            if(ko.ActiveTicks==1)Corrupt(k,"launch",m=>m["Knockout"]!["VelocityY"]=1);
            if(ko.ActiveTicks==2)Corrupt(z,"flash age",m=>m["FlashTime"]=5);
            if(ko.ActiveTicks==120)Corrupt(k,"intro",m=>m["Clock"]!["Intro"]=-100);
            if(ko.ActiveTicks==300)Corrupt(z,"pose",m=>m["Clock"]!["RoundNotOver"]=false);
        }
        if(Clock().Number==2&&state.Frame==Clock().StartFrame+1)
            Corrupt(k,"power",m=>m["OpeningPower"]=0);
        check?.Compare(state);
    }

    // Inputs depend only on the committed public state. No trace seek,
    // state injection, position correction or life override is available.
    for(int round=1;round<=2;round++)
    {
        do Tick();while(Clock().Phase!=2||!Round(z).Control||!Round(k).Control);
        for(int i=0;i<4;i++)Tick();
        if(jumping)
        {
            int hold=exchange||air?6:1;
            for(int t=0;t<81;t++)
            {
                Tick(t<hold?InputBits.Up:air&&t==21?InputBits.LightPunch:0);
                if(t==6)
                {
                    Check(state.Fighter(z).JumpKind==(exchange||air?JumpKind.HighJump:JumpKind.ShortHop),"jump kind");
                    Corrupt(z,"jump height",m=>m["Jump"]!["PositionY"]=0);
                    Reject(()=>sim.Step(state,new(state.Frame,InputBits.LightPunch,InputBits.LightPunch)),"aerial contact");
                    Reject(()=>sim.Step(state,new(state.Frame,z==0?InputBits.Up:0,z==1?InputBits.Up:0)),"repeat jump");
                }
            }
            Check(Actor(z).Root.State==0&&Round(z).Control&&Round(z).Match!.Jump==null,"landing");
        }
        if(air)
        {
            Check(state.Fighter(k).Health==1200&&Round(k).Received==0&&active==12*round&&airDefs==round,
                "air whiff without payment");
            while((X(k)-X(z))*Actor(z).Root.Facing>70)
                Tick(0,Actor(k).Root.Facing==1?InputBits.Right:InputBits.Left);
            Tick();
        }
        if(exchange)
        {
            InputBits Direction(int seat,int sign)=>Actor(seat).Root.Facing*sign==1?InputBits.Right:InputBits.Left;
            void Approach(int seat)
            {
                while((X(k)-X(z))*Actor(z).Root.Facing>68)
                    Tick(seat==z?Direction(z,1):0,seat==k?Direction(k,1):0);
                Tick();
            }
            Tick(0,InputBits.LightPunch);
            for(int i=1;i<40;i++)Tick();
            Check(state.Fighter(z).Health==1470&&Round(z).Control,"peer hit and recovery");
            Approach(z);
            for(int i=0;i<24;i++)Tick(i==0?InputBits.LightPunch:0,i<8?Direction(k,-1):0);
            Approach(k);
            for(int i=0;i<40;i++)Tick(i<24?Direction(z,-1):0,i==0?InputBits.LightPunch:0);
            Approach(z);
            Check(Round(z).Blocks==1&&Round(k).Blocks==1,"two guards");
        }
        while(true)
        {
            Tick(InputBits.LightPunch);
            for(int i=0;i<24;i++)Tick();
            if(state.Fighter(k).Health==0)break;
            while((X(k)-X(z))*Actor(z).Root.Facing>70)
                Tick(0,Actor(k).Root.Facing==1?InputBits.Right:InputBits.Left);
            Tick();
        }
        while(!Clock().Over)Tick();
        Check(state.Round.IsFinished&&state.Round.WinnerFighterId==z&&Clock().Wins==round,"Missing round result.");
    }
    Check(koCount==2&&finishes==2&&flashes==22&&voices==2&&sparks==(exchange?46:44)&&impacts==4&&
        starts==(exchange?50:air?46:44)&&guards==(exchange?4:0)&&hits==sparks&&paid==(exchange?2460:2400),"event totals");
    Reject(()=>sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),FrameInput.Empty(state.Frame)),"third round");
    check?.Done();
    Check(restored==duration,"route frame count");
    Console.WriteLine($"restores={restored} wins={finishes} KO={koCount} poses={string.Join('/',winPoses)} hits={hits} guards={guards} damage={paid} flash={flashes} airBoxes={active}");
}
Console.WriteLine($"rejected={rejected}");
