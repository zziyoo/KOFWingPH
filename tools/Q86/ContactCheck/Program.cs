using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

bool normals=args.Length==3&&args[2]=="--ground-normals";
if(args.Length is <2 or >3||args.Length==3&&!normals&&args[2]!="--peer-victory")
    throw new ArgumentException("ContactCheck PRIVATE_PRODUCTS PRIVATE_NATIVE_LOGS [--peer-victory | --ground-normals]");
bool both=args.Length==3;
bool coreOnly=args[1]=="--core-only";
if(coreOnly)Console.WriteLine("Core-only rehearsal; native comparison not run.");
byte[] Read(string file)=>File.ReadAllBytes(Path.Combine(args[0],file+".json"));
var names=new[]{"battle","root","motion","mixed","peer","session","roll","match","knockout","victory","jump","air"};
if(both)names=[..names,"owned_ko","peer_victory"];
if(normals)names=[..names,"commands","normals","crouch"];
var files=names.Select(Read).ToArray();
SourceActualNeutralProgram Load()=>normals?
    SourceActualNeutralProgram.ParseGroundNormalSession(files[0],files[1],files[2],files[3],files[4],files[5],
        files[6],files[7],files[8],files[9],files[10],files[11],files[12],files[13],files[14],files[15],files[16]):
    both?
    SourceActualNeutralProgram.ParsePeerVictorySession(files[0],files[1],files[2],files[3],files[4],files[5],
        files[6],files[7],files[8],files[9],files[10],files[11],files[12],files[13]):
    SourceActualNeutralProgram.ParseAirContactSession(files[0],files[1],files[2],
    files[3],files[4],files[5],files[6],files[7],files[8],files[9],files[10],files[11]);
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
for(int z=0;z<=1;z++)
{
    int k=1-z;
    var sim=Host(z);
    var old=BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParseMatchSession(
        files[0],files[1],files[2],files[3],files[4],files[5],files[6],files[7],files[8],files[9],files[10],files[11]),z,stage);
    Reject(()=>old.Step(sim.CreateOwnedBattleStart(-35,35,1),FrameInput.Empty(0)),"contact as whiff authority");
    Reject(()=>sim.Step(old.CreateOwnedBattleStart(-35,35,1),FrameInput.Empty(0)),"whiff as contact authority");
    var close=sim.CreateOwnedBattleStart(-34,35,1);
    void Press(InputBits a=0)=>close=sim.Step(close,new(close.Frame,z==0?a:0,z==1?a:0)).State;
    while(!close.Fighter(z).SourceActualNeutralHost!.OwnedRound!.Control)Press();
    for(int i=0;i<4;i++)Press();
    for(int i=0;i<21;i++)Press(i<6?InputBits.Up:0);
    Reject(()=>Press(InputBits.LightPunch),"unproved gap");
    foreach(var (gap,duration) in new[]{(70,2748),(75,2752),(76,2806)})
    {
        bool contact=gap<76;
        int paused=0,airHits=0,landings=0;
        Console.WriteLine($"gap={gap} seat={z}");
        var check=coreOnly?null:new Native(Path.Combine(args[1],$"gap{gap}",$"full-{z}.log"),z,duration,args[0],true);
        var state=sim.CreateOwnedBattleStart(-(gap/2),gap-gap/2,1);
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
                Check((string?)wire["RootSchema"]==(normals?"Q92/C/MixedGroundNormals":both?"Q86/C/MixedPeerVictory":"Q86/C/MixedAirContact"),"schema");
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
                    bool air=e.MoveId=="source-state-600";
                    if(air)airHits++;
                    Check(e.SourceFighterId==z&&e.TargetFighterId==k&&
                        e.Amount==(air?69:state.Fighter(k).Health>0?56:contact?11:24),"payment "+e);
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
            var jump=Round(z).Match!.Jump;
            if(Actor(z).Root.ContactFreeze>0)paused++;
            if(Actor(z).Root is {State:52,Time:1})landings++;
            if(jump is {Connected:true,FrozenTicks:0})
            {
                Check(Actor(z).Root.ContactFreeze==10&&Round(k).Reaction is {ActiveTicks:0,Shake:11,Hit:10}&&
                    state.Fighter(k).Health==1200&&!jump.HitDefActive,"queued hit");
                Check(result.Events.Count(e=>e.SourceFighterId==z&&e.MoveId=="source-state-600"&&
                    e.ActualSound is {Group:5,Sample:0,Channel:-1})==1&&
                    result.Events.Count(e=>e.SourceFighterId==z&&e.MoveId=="source-state-600"&&
                    e.ActualAux is {Kind:"hitspark",A:7000,B:-10,C:-30} spark&&spark.D==k)==1,"aerial cues");
                Corrupt(z,"repeat",x=>x["Jump"]!["Air"]!["HitDefActive"]=true);
                Corrupt(z,"displaced collision",x=>x["Jump"]!["Distance"]=BitConverter.SingleToUInt32Bits(76));
                Corrupt(k,"wrong HitDef",x=>x.Parent!["Duel"]!["OriginState"]=200);
                Corrupt(k,"missing shake",x=>x.Parent!["Reaction"]!["Shake"]=1);
                Reject(()=>sim.Step(state,new(state.Frame,z==1?InputBits.LightPunch:0,z==0?InputBits.LightPunch:0)),"interruption");
            }
            if(jump?.FrozenTicks==5)
                Corrupt(z,"freeze",x=>x["Jump"]!["FrozenTicks"]=4);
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
            for(int t=0;t<81;t++)Tick(t<6?InputBits.Up:t==21?InputBits.LightPunch:0);
            Check(Round(z).Control&&Actor(z).Root.State==0&&Round(k).Control&&Actor(k).Root.State==0&&
                state.Fighter(k).Health==(contact?1131:1200),"both roots after landing");
            if(contact)Corrupt(z,"lost receipt",x=>x["AirHitFrame"]=-1);
            while((X(k)-X(z))*Actor(z).Root.Facing>70)
                Tick(0,Actor(k).Root.Facing==1?InputBits.Right:InputBits.Left);
            Tick();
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
        Check(koCount==2&&finishes==2&&flashes==22&&voices==2&&sparks==44&&impacts==4&&
            starts==(contact?44:46)&&guards==0&&hits==sparks&&paid==2400&&airDefs==2&&landings==2&&
            airHits==(contact?2:0)&&paused==10*airHits,"event totals");
        Reject(()=>sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),FrameInput.Empty(state.Frame)),"third round");
        check?.Done();
        Check(restored==duration,"route frame count");
        Console.WriteLine($"restores={restored} wins={finishes} KO={koCount} poses={string.Join('/',winPoses)} hits={hits} guards={guards} damage={paid} flash={flashes} airBoxes={active} airHits={airHits} frozen={paused}");
    }
}
Console.WriteLine($"rejected={rejected}");
