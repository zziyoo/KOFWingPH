using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

bool normals=args.Length==3&&args[2]=="--ground-normals";
if(args.Length!=2&&!normals) throw new ArgumentException("ReverseCheck PRIVATE_PRODUCTS PRIVATE_REVERSE_LOGS [--ground-normals]");
bool coreOnly=args[1]=="--core-only";
if(coreOnly)Console.WriteLine("Core-only rehearsal; native comparison not run.");
string[] names=["battle","root","motion","mixed","peer","session","roll","match","knockout","victory",
    "jump","air","owned_ko","peer_victory"];
if(normals)names=[..names,"commands","normals","crouch"];
var files=names.Select(name=>File.ReadAllBytes(Path.Combine(args[0],name+".json"))).ToArray();
SourceActualNeutralProgram Load()=>normals?
    SourceActualNeutralProgram.ParseGroundNormalSession(files[0],files[1],files[2],files[3],files[4],files[5],
        files[6],files[7],files[8],files[9],files[10],files[11],files[12],files[13],files[14],files[15],files[16]):
    SourceActualNeutralProgram.ParsePeerVictorySession(
    files[0],files[1],files[2],files[3],files[4],files[5],files[6],files[7],files[8],files[9],
    files[10],files[11],files[12],files[13]);
var stage=new StageDefinition(-160,160,0,0);
BattleSimulation Host(int seat)=>BattleSimulation.ForMixedOwnedBattle(Load(),seat,stage);
static void Check(bool valid,string label)
{
    if(!valid) throw new InvalidDataException(label);
}
int rejected=0;
void Reject(Action test,string label)
{
    try{test();}
    catch(Exception e) when(e is ArgumentException or InvalidOperationException or JsonException or InvalidDataException)
    {
        rejected++;
        return;
    }
    throw new Exception("Accepted "+label);
}

for(int i=0;i<files.Length;i++)
{
    var original=files[i];
    files[i]=[..original,32];
    Reject(()=>Load(),names[i]+" product drift");
    files[i]=original;
}
Reject(()=>BattleSimulation.ForMixedOwnedBattle(Load(),0,new StageDefinition(-600,600,0,0)),"wide stage");
for(int z=0;z<2;z++)
{
    int k=1-z;
    var sim=Host(z);
    var replay=Host(z);
    var prior=BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParseAirContactSession(
        files[0],files[1],files[2],files[3],files[4],files[5],files[6],files[7],files[8],files[9],
        files[10],files[11]),z,stage);
    var state=sim.CreateOwnedBattleStart(-35,35,1);
    Reject(()=>prior.Step(state,FrameInput.Empty(0)),"peer victory as contact");
    Reject(()=>sim.Step(prior.CreateOwnedBattleStart(-35,35,1),FrameInput.Empty(0)),"contact as peer victory");
    var check=coreOnly?null:new ReverseNative(Path.Combine(args[1],$"full-{z}.log"),z,files[12],files[13]);
    int restored=0,starts=0,hits=0,damage=0,sparks=0,knockouts=0,ends=0,voices=0,flags=0,poses=0,landings=0;
    var sounds=new List<(int Time,int Group,int Sample)>();
    var volumes=new List<(int Time,int Raw,int Adjusted)>();
    SourceActualNeutralHostState Actor(int i)=>state.Fighter(i).SourceActualNeutralHost!;
    SourceOwnedRound Round(int i)=>Actor(i).OwnedRound!;
    SourceMatchSeat Match(int i)=>Round(i).Match!;
    SourceMatchClock Clock()=>Match(z).Clock;
    float X(int i)=>BitConverter.UInt32BitsToSingle(Actor(i).Root.PositionX);
    FrameInput Keys(InputBits a=0,InputBits d=0)=>new(state.Frame,z==0?a:d,z==0?d:a);

    void Corrupt(int seat,string label,Action<JsonNode> mutate)
    {
        var tree=JsonNode.Parse(BattleCheckpoint.Write(state))!;
        mutate(tree["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!["OwnedRound"]!["Match"]!);
        Reject(()=>sim.Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)),
            FrameInput.Empty(state.Frame)),label);
    }
    void Tick(InputBits a=0,InputBits d=0)
    {
        var input=Keys(a,d);
        var before=BattleCheckpoint.Write(state);
        if(state.Frame==0)
        {
            var wire=JsonNode.Parse(before)!;
            Check((string?)wire["RootSchema"]==(normals?"Q92/C/MixedGroundNormals":"Q86/C/MixedPeerVictory"),"peer victory schema");
            wire["RootSchema"]="Q86/C/MixedAirContact";
            Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)),"schema downgrade");
        }
        BattleStepResult result;
        try{result=sim.Step(state,input);}
        catch(Exception e)
        {
            throw new Exception($"Reverse seat {z} tick {state.Frame} roots={Actor(z).Root.State}/{Actor(k).Root.State}",e);
        }
        var again=replay.Step(BattleCheckpoint.Read(before),input);
        Check(before.SequenceEqual(BattleCheckpoint.Write(state)) &&
              BattleCheckpoint.Write(again.State).SequenceEqual(BattleCheckpoint.Write(result.State)) &&
              again.Events.SequenceEqual(result.Events),"reverse checkpoint replay "+input.Frame);
        restored++;
        if(state.Round.IsFinished)
        {
            Check(result.State.Fighter(z).Health==1500 && result.State.Fighter(k).Health==1200 &&
                  result.State.Fighter(z).Power==state.Fighter(z).Power && result.State.Fighter(k).Power==state.Fighter(k).Power &&
                  !result.State.Round.IsFinished && result.State.SourceRandom!.Value.Draws>state.SourceRandom!.Value.Draws,
                  "reverse round restart");
        }
        check?.Compare(state,result.State);
        state=result.State;
        var winner=Actor(k).Root;
        var ko=Match(z).OwnedKnockout;
        foreach(var e in result.Events)
        {
            if(e.Type==BattleEventType.MoveStarted)
            {
                Check(e.SourceFighterId==k && e.MoveId=="source-state-200","unexpected attack");
                starts++;
            }
            if(e.Type==BattleEventType.Hit)
            {
                Check(e.SourceFighterId==k && e.TargetFighterId==z && e.Amount==30 &&
                      e.MoveId=="source-state-200","reverse damage "+e);
                hits++;
                damage+=e.Amount;
            }
            if(e.Type==BattleEventType.Knockout)
            {
                Check(e.SourceFighterId==k && e.TargetFighterId==z && Clock().Over,"KO winner");
                knockouts++;
            }
            if(e.Type==BattleEventType.RoundEnded)
            {
                Check(e.Amount==(int)state.Round.Outcome && e.SourceFighterId==k && Clock().Over,"round winner");
                ends++;
            }
            Check(e.Type!=BattleEventType.Blocked && e.ActualAux?.Kind!="envcolor","unexpected block or victory flash");
            if(e.ActualAux is {Kind:"hitspark"}) sparks++;
            if(e.ActualSound is {Group:11,Sample:0,Channel:-1} && e.SourceFighterId==z)
            {
                Check(ko?.ActiveTicks==1,"owned KO voice");
                voices++;
            }
            if(ko?.ActiveTicks==1&&e.SourceFighterId==z&&e.ActualSound is {Group:3,Channel:31} hurt)
                Check(hurt.Sample==1,"lethal negative state must read the fall animation type");
            if(e.ActualAux is {Kind:"explod",A:7300} impact)
            {
                Check(e.SourceFighterId==z && impact.B==7300 && Match(z).KoExplod==7300,"impact ownership");
                landings++;
            }
            if(e.MoveId!="source-state-184") continue;
            Check(winner.State==184 && e.SourceFighterId==k,"victory request owner");
            if(e.ActualSound is {} sound)
            {
                Check(sound.Channel==-1,"victory channel");
                sounds.Add((winner.Time,sound.Group,sound.Sample));
            }
            if(e.ActualAux is {Kind:"sound-volume"} volume) volumes.Add((winner.Time,volume.A,volume.B));
            if(e.ActualAux is {Kind:"roundnotover"} flag)
            {
                Check(flag.A==1 && flag.B==0 && winner.Time<=201 && Clock().RoundNotOver,"victory flags");
                flags++;
            }
        }

        if(ko is {ActiveTicks:0})
        {
            Check(state.Fighter(z).Health==30 && Actor(z).Root.Owned!.CustomDefense>0x3f800000u &&
                  Match(z).FinalDefense==0x3f800000u && winner.ContactFreeze==9,"standing lethal contact");
            Reject(()=>sim.Step(state,Keys(d:InputBits.LightPunch)),"queued lethal re-hit");
            Corrupt(z,"standing defence",m=>m["Defense"]!["Final"]=BitConverter.SingleToUInt32Bits(2));
            Corrupt(z,"wrong fatal origin",m=>m.Parent!["Duel"]!["OriginState"]=600);
        }
        if(ko is {ActiveTicks:1})
        {
            Check(state.Fighter(z).Health==0 && Match(z).FinalDefense==Actor(z).Root.Owned!.CustomDefense,
                "delayed low-life multiplier");
            Corrupt(z,"owned KO velocity",m=>m["OwnedKnockout"]!["VelocityY"]=1);
        }
        if(ko is {ActiveTicks:12})
            Corrupt(z,"missing launch",m=>m["OwnedKnockout"]!["PositionY"]=0);
        if(ko is {ActiveTicks:49})
        {
            Corrupt(z,"missing impact",m=>m["KoExplod"]=0);
            Corrupt(z,"fall multiplier",m=>m["Defense"]!["Fall"]=BitConverter.SingleToUInt32Bits(1));
        }
        if(winner.State==184)
        {
            Check(winner.Variables[2]==3 && winner.PreviousState==180 && Clock().RoundNotOver==(winner.Time<=201),
                "victory draw or hold");
            if(winner.Time==1)
            {
                poses++;
                Reject(()=>sim.Step(state,Keys(d:InputBits.LightPunch)),"late victory key");
                Corrupt(k,"victory selector",m=>m.Parent!.Parent!["Root"]!["Variables"]![2]=2);
                Corrupt(k,"victory age",m=>m.Parent!.Parent!["Root"]!["AirTime"]=2);
                Corrupt(k,"fake score",m=>m["Clock"]!["PeerWins"]=0);
            }
            if(winner.Time==202)
                Corrupt(k,"stale victory hold",m=>m["Clock"]!["RoundNotOver"]=true);
        }
        if(Clock().Number==2 && state.Frame==Clock().StartFrame+1)
        {
            Check(Actor(z).Root.State==5900 && winner.State==0 && Match(z).OpeningPower==900 &&
                  Match(k).OpeningPower==1050 && ko==null && Match(z).KoExplod==0,"second-round entry");
            Corrupt(k,"lost opening power",m=>m["OpeningPower"]=0);
        }
    }

    // The same live-input policy as reverse-native. Neither elapsed
    // trace time nor a predicted contact count decides the next action.
    for(int round=1;round<=2;round++)
    {
        do Tick();while(Clock().Phase!=2 || !Round(z).Control || !Round(k).Control);
        for(int i=0;i<4;i++) Tick();
        int punches=0;
        while(state.Fighter(z).Health>0)
        {
            Check(Round(z).Control && Round(k).Control && Actor(z).Root.State==0 && Actor(k).Root.State==0,
                "unrecovered punch");
            int life=state.Fighter(z).Health;
            punches++;
            Tick(d:InputBits.LightPunch);
            for(int i=1;i<40;i++) Tick();
            Check(state.Fighter(z).Health==life-30 && state.Fighter(k).Health==1200,"expected full light hit");
            if(state.Fighter(z).Health==0) break;
            while((X(k)-X(z))*Actor(z).Root.Facing>70)
                Tick(Actor(z).Root.Facing==1 ? InputBits.Right : InputBits.Left);
            Tick();
        }
        while(!Clock().Over) Tick();
        Check(punches==50 && state.Round.IsFinished && state.Round.WinnerFighterId==k &&
              Clock().Wins==0 && Clock().PeerWins==round && Actor(k).Root.State==184 && Actor(z).Root.State==5150 &&
              state.Fighter(z).Power==900*round && state.Fighter(k).Power==1050*round,"reverse round result");
        Check(sounds.SequenceEqual(new[]{(2,5,0),(71,0,1),(76,7,5)}) &&
              volumes.SequenceEqual(new[]{(2,-40,93),(71,-30,95)}),"victory cue clocks");
        sounds.Clear();
        volumes.Clear();
    }
    Check(starts==100 && hits==100 && damage==3000 && sparks==100 && ends==2 && knockouts==2 &&
          voices==2 && flags==402 && poses==2 && landings==2,"reverse event totals");
    Reject(()=>sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),FrameInput.Empty(state.Frame)),"third round");
    check?.Done();
    Check(restored==5794,"reverse route frame count");
    Console.WriteLine($"restores={restored} wins={ends} KO={knockouts} poses={poses} hits={hits} damage={damage} impacts={landings}");
}
Console.WriteLine($"rejected={rejected}");
