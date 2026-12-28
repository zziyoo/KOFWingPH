using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=3)throw new ArgumentException("MixedEntryCheck PRIVATE_OUTPUT MIXED_JSON Q63_PEER_JSON");
byte[] Read(string name)=>File.ReadAllBytes(Path.Combine(args[0],name+".json"));
var battle=Read("battle");
var root=Read("root");
var motion=Read("motion");
var mixed=File.ReadAllBytes(args[1]);
var peer=File.ReadAllBytes(args[2]);
SourceActualNeutralProgram Load()=>SourceActualNeutralProgram.ParseMixedOwnedBattle(battle,root,motion,mixed,peer);
var program=Load();
var stage=new StageDefinition(-600,600,0,50);
BattleSimulation Make(int seat,bool fresh=false)=>BattleSimulation.ForMixedOwnedBattle(fresh?Load():program,seat,stage);
var mirror=BattleSimulation.ForOwnedBattle(SourceActualNeutralProgram.ParseOwnedBattle(battle,root,motion),stage);
static SourceActualNeutralHostState Host(BattleState state,int seat)=>state.Fighter(seat).SourceActualNeutralHost!;
static float Float(uint value)=>BitConverter.UInt32BitsToSingle(value);
int sessions=0,steps=0,restores=0,refused=0,helpers=0,intros=0,volumes=0,starts=0,hits=0,whiffs=0;
int sparks=0,feedback=0,voices=0,knockbacks=0,returns=0,hitBoundary=0,whiffBoundary=0;
void Reject(Action action,string label)
{
    try{action();}
    catch(Exception e)when(e is ArgumentException or JsonException or InvalidDataException)
    {refused++;return;}
    throw new Exception("Admitted "+label);
}

foreach(int seat in new[]{0,1})
foreach(int seed in new[]{1,1234567,500})
foreach(float gap in new[]{80f,112f,112.25f})
{
    sessions++;
    int other=1-seat;
    bool hit=gap<=112f;
    var sim=Make(seat);
    var state=sim.CreateOwnedBattleStart(-gap/2,gap/2,seed);
    var a=Host(state,seat).Root;
    var b=Host(state,other).Root;
    int t=0;
    void Check(bool ok,string label)
    {
        if(!ok)throw new Exception($"ownedSeat={seat} seed={seed} gap={gap} t={t} {label}");
    }
    FrameInput Input(InputBits own,InputBits target=0)=>new(t,seat==0?own:target,seat==1?own:target);
    Check(a.State==5900&&b.State==5900&&a.Owner!=b.Owner&&a.Facing==(seat==0?1:-1)&&b.Facing==-a.Facing&&
        a.Owned?.HelperId==0&&b.Owned==null&&state.Fighter(other).Health==1200,"mixed start");
    for(;t<246;t++)
    {
        var input=Input(t==209?InputBits.LightPunch:0);
        var before=BattleCheckpoint.Write(state);
        var result=sim.Step(state,input);
        var replay=Make(seat,t is 0 or 1 or 88 or 200 or 204 or 209 or 212 or 213 or 224)
            .Step(BattleCheckpoint.Read(before),input);
        Check(before.SequenceEqual(BattleCheckpoint.Write(state))&&
            BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&
            result.Events.SequenceEqual(replay.Events),"checkpoint, events or input mutation");
        steps++;restores++;
        var next=result.State;
        var attacker=Host(next,seat);
        var receiver=Host(next,other);
        var f=attacker.Root;
        var d=receiver.Root;
        var x=attacker.OwnedRound!;
        var y=receiver.OwnedRound!;
        var events=result.Events;
        Check(next.Frame==t+1&&f.Owner==a.Owner&&d.Owner==b.Owner&&d.Owned==null&&
            !x.SwitchAlive&&!y.SwitchAlive&&x.SwitchTicks==0&&y.SwitchTicks==0&&
            events.All(e=>e.MoveId!="source-state-20000"),"owner or unearned switch helper");
        var spawned=events.Where(e=>e.ActualAux?.Kind=="helper").ToArray();
        Check(spawned.Length==(t==1?1:0)&&spawned.All(e=>e.SourceFighterId==seat&&e.ActualAux?.A==8000)&&
            f.Owned!.HelperId==(t==0?0:8000)&&f.Owned.HelperTime==t,"meter birth/clock");
        helpers+=spawned.Length;
        Check(x.Intro==(t<=88)&&y.Intro==(t<=200),"intro assertion dwell");
        if(t==0)
        {
            Check(events.Count(e=>e.SourceFighterId==other&&e.ActualAux?.Kind=="varrangeset")==2 &&
                events.Count(e=>e.SourceFighterId==other&&e.ActualAux is {Kind:"remappal",A:1,B:1,C:1,D:1})==1 &&
                !f.Owned!.NoAirGuard&&f.Owned.Float1==0,"public 5900 body or early rival transfer");
        }
        if(t==1)
        {
            Check(events.TakeWhile(e=>e.MoveId!="source-state-8000").Any(e=>
                e.SourceFighterId==other&&e.ActualAux?.Kind=="intro") &&
                events.Any(e=>e.MoveId=="source-state-8000"&&e.ActualAux?.Kind=="assertspecial"),
                "newborn helper inline or deferred");
        }
        Check(events.Count(e=>e.ActualAux?.Kind=="explod")== (t==204?2:0) &&
            f.Owned!.DisplayIds.Count==(t>=204?2:0),"first display requests");
        if(t<88)Check(f.State==193&&f.Animation==193&&f.Time==t+1&&f.AirTime==t+1,"owned special intro");
        if(t<200)Check(d.State==192&&d.Animation==192&&d.Time==t+1&&d.AirTime==t+1,"peer special intro");
        if(t==88)Check(f is { State:0, PreviousState:193, Time:1, Animation:0, AirTime:1 },"owned intro exit");
        if(t==200)Check(d is { State:0, PreviousState:192, Time:1, Animation:0, AirTime:1 },"peer intro exit");
        if(t<209)Check(x.Control==(t>=204)&&y.Control==(t>=204),"round authority");
        var intro=events.Where(e=>e.Type==BattleEventType.SourceActualSoundRequested&&t<204).ToArray();
        Check(intro.Length==(t is 10 or 36?1:0)&&intro.All(e=>t==10?
            e.SourceFighterId==seat&&e.MoveId=="source-state-193"&&e.ActualSound==new ActualSourceSoundCue(0,4,-1,260):
            e.SourceFighterId==other&&e.MoveId=="source-state-192"&&e.ActualSound==new ActualSourceSoundCue(12,4,-1,497)),
            "intro sound provenance");
        var volume=events.Where(e=>e.ActualAux?.Kind=="sound-volume").ToArray();
        Check(volume.Length==(t==36?1:0)&&volume.All(e=>e.SourceFighterId==other&&
            e.ActualAux is {ControllerLine:497,A:60,B:111}),"authored volume or pre-mixer value");
        intros+=intro.Length;volumes+=volume.Length;

        int normal=events.Count(e=>e.Type==BattleEventType.MoveStarted);
        Check(normal==(t==209?1:0)&&events.All(e=>e.Type!=BattleEventType.Blocked),"unexpected command or block");
        starts+=normal;
        if(t==209)Check(f is {State:200,Time:1,Attack:{HitDefActive:true,EntryFrame:209}}&&!x.Control,"entry edge");
        if(t==210)Check(events.Count(e=>e.SourceFighterId==seat&&e.ActualSound is
            {Group:4,Sample:0,ControllerLine:337})==1,"swing sound");
        bool contact=hit&&t==212;
        int spark=events.Count(e=>e.ActualAux?.Kind=="hitspark");
        Check(spark==(contact?1:0)&&events.All(e=>e.ActualAux?.Kind!="hitspark"||
            e.SourceFighterId==seat&&e.ActualAux?.A==7000)&&
            events.Count(e=>e.SourceFighterId==seat&&e.ActualSound is {Group:5,Sample:0,ControllerLine:342})==spark,
            "contact spark or hit sound");
        sparks+=spark;
        if(t==212)
        {
            Check(hit?d is {State:5000,PreviousState:0,Time:0}&&y.Reaction is {ActiveTicks:0,Shake:1}&&
                x.MoveContact==1&&f.Attack?.HitDefActive==false:d.State==0&&y.Reaction==null&&x.MoveContact==0,
                "contact boundary");
            if(gap==112)hitBoundary++;
            if(!hit){whiffs++;whiffBoundary++;}
        }
        int payments=events.Count(e=>e.Type==BattleEventType.Hit);
        Check(payments==(hit&&t==213?1:0)&&events.All(e=>e.Type!=BattleEventType.Hit||
            e.SourceFighterId==seat&&e.TargetFighterId==other&&e.Amount==56),"payment timing or direction");
        hits+=payments;
        int paid=hit&&t>=213?1:0;
        Check(next.Fighter(seat).Health==1500&&next.Fighter(other).Health==1200-56*paid&&
            f.Power==62*paid&&d.Power==20*paid&&next.Fighter(seat).Power==f.Power&&next.Fighter(other).Power==d.Power,
            "health or meter");
        int pulses=events.Count(e=>e.ActualAux?.Kind=="forcefeedback");
        Check(pulses==(hit&&t is 213 or 214?1:0)&&events.All(e=>e.ActualAux?.Kind!="forcefeedback"||
            e.SourceFighterId==other&&e.ActualAux?.A==6),"public 5000 feedback");
        feedback+=pulses;
        // The active attacker runs first. Its global and normal each read
        // Random before the defender's -3 evaluates the optional hit voice.
        int sample=-1;
        if(hit&&t==213)
        {
            var rng=new SourceRandomFrame(state.SourceRandom!.Value);
            rng.Next();rng.Next();
            if(rng.Next()<700)sample=rng.Next()%2;
            Check(next.SourceRandom==rng.State&&d is {State:5000,Animation:5000,Time:1},"hit voice draw order");
        }
        var voice=events.Where(e=>e.ActualSound?.ControllerLine==3177).ToArray();
        Check(voice.Length==(sample<0?0:1)&&voice.All(e=>e.SourceFighterId==other&&
            e.ActualSound==new ActualSourceSoundCue(10,sample,0,3177)),"global receiver voice");
        voices+=voice.Length;
        // Two additional guarded calls on Time=1 belong to the peer.
        // The host ChangeState bypasses the first global RNG expression.
        var cursor=new SourceRandomFrame(state.SourceRandom!.Value);
        int draws=(t==0?1:2)+(Host(state,other).Root.Time==1?2:0)+
            (Host(state,seat).Root.State==200||normal==1?1:0)+(sample<0?0:1);
        for(int i=0;i<draws;i++)cursor.Next();
        Check(next.SourceRandom==cursor.State,"source random cursor");
        if(hit&&t==213)Check(sample==(seed==500?-1:seed==1?0:1),"voice guard or modulo branch");
        float recoil=(Float(d.PositionX)-Float(b.PositionX))*a.Facing;
        Check(f.PositionX==a.PositionX&&(!hit||t<214?recoil==0:recoil>=5.75f),"world displacement");
        if(hit&&t==214)
        {
            Check(d is {State:5001,PreviousState:5000,Time:1}&&recoil==5.75f&&Float(d.VelocityX)<0,"hit velocity");
            knockbacks++;
        }
        if(hit&&t==222)Check(d.State==5001&&d.Animation==5005,"peer held AIR");
        if(hit&&t==224)Check(d is {State:0,PreviousState:5001,Time:1,Animation:0,AirTime:1}&&
            y.Control&&y.Reaction==null,"same-tick receiver retirement");
        if(t==245)
        {
            Check(f.State==0&&d.State==0&&x.Control&&y.Control&&f.Attack==null&&y.Reaction==null&&
                x.Hits==(hit?1:0)&&y.Received==x.Hits&&f.VelocityX==0&&d.VelocityX==0,"recovered pair");
            returns++;
        }
        if(seed==1&&gap==80)
        {
            if(t==0)Reject(()=>sim.Step(state,Input(InputBits.LightPunch)),"pre-round command");
            if(t==209)
            {
                Reject(()=>sim.Step(state,Input(0,InputBits.LightPunch)),"peer attack");
                Reject(()=>sim.Step(state,Input(InputBits.Up)),"jump");
                Reject(()=>sim.Step(state,FrameInput.Empty(t+1)),"wrong input frame");
            }
            if(t==1)
            {
                var altered=JsonNode.Parse(before)!;
                altered["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Owned"]!["HelperId"]=8000;
                Reject(()=>sim.Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(altered)),input),"premature helper");
            }
            if(t==217||t==237)Reject(()=>sim.Step(state,Input(InputBits.LightPunch)),"unlinked second normal");
            if(t==213)
            {
                Reject(()=>Make(other).Step(state,input),"opposite owner host");
                Reject(()=>mirror.Step(state,input),"homogeneous host");
                var tree=JsonNode.Parse(before)!;
                var target=tree["Fighters"]![other]!["State"]!["SourceActualNeutralHost"]!;
                target["OwnedRound"]!["Reaction"]!["Shake"]=0;
                Reject(()=>sim.Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)),input),"forged reaction");
            }
        }
        state=next;
    }
}
Reject(()=>BattleSimulation.ForOwnedBattle(program,stage),"mixed library in homogeneous host");
Reject(()=>BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParseOwnedBattle(battle,root,motion),0,stage),
    "single library in mixed host");
Reject(()=>SourceActualNeutralProgram.ParseMixedOwnedBattle([..battle,32],root,motion,mixed,peer),"changed battle");
Reject(()=>SourceActualNeutralProgram.ParseMixedOwnedBattle(battle,[..root,32],motion,mixed,peer),"changed root");
Reject(()=>SourceActualNeutralProgram.ParseMixedOwnedBattle(battle,root,[..motion,32],mixed,peer),"changed motion");
Reject(()=>SourceActualNeutralProgram.ParseMixedOwnedBattle(battle,root,motion,[..mixed,32],peer),"changed mixed proof");
Reject(()=>SourceActualNeutralProgram.ParseMixedOwnedBattle(battle,root,motion,mixed,[..peer,32]),"changed peer");
if(sessions!=18||steps!=4428||steps!=restores||hits!=12||whiffs!=6||voices!=8||returns!=sessions||starts!=sessions||
    sparks!=hits||feedback!=hits*2||knockbacks!=hits||intros!=sessions*2||volumes!=sessions||helpers!=sessions)
    throw new Exception("Incomplete mixed entry coverage");
Console.WriteLine(JsonSerializer.Serialize(new{sessions,steps,restores,refused,helpers,intros,volumes,starts,hits,whiffs,
    sparks,feedback,voices,knockbacks,returns,hitBoundary,whiffBoundary}));
