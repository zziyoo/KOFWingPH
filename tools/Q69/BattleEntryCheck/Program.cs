using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=1)throw new ArgumentException("BattleEntryCheck PRIVATE_OUTPUT");
byte[] Read(string name)=>File.ReadAllBytes(Path.Combine(args[0],name+".json"));
var battle=Read("battle");
var root=Read("root");
var motion=Read("motion");
SourceActualNeutralProgram Load()=>SourceActualNeutralProgram.ParseOwnedBattle(battle,root,motion);
var program=Load();
var stage=new StageDefinition(-600,600,0,50);
BattleSimulation Make(bool fresh=false)=>BattleSimulation.ForOwnedBattle(fresh?Load():program,stage);
static void Check(bool ok,string message)
{
    if(!ok)throw new Exception(message);
}
static float Float(uint value)=>BitConverter.UInt32BitsToSingle(value);
int sessions=0,steps=0,restores=0,hits=0,blocked=0,starts=0,cancels=0,refused=0;
int switches=0,exits=0,voices=0,sparks=0,held=0,returns=0,postWalks=0,feedback=0;
int hitBoundary=0,whiffBoundary=0,rehitBoundary=0,missBoundary=0;
void Reject(Action action,string label)
{
    try{action();}
    catch(Exception e)when(e is ArgumentException or JsonException or InvalidDataException)
    {refused++;return;}
    throw new Exception("Admitted "+label);
}
static SourceActualNeutralHostState Seat(BattleState state,int index)=>state.Fighter(index).SourceActualNeutralHost!;
static JsonNode Host(JsonNode tree,int i)=>tree["Fighters"]![i]!["State"]!["SourceActualNeutralHost"]!;
void Change(BattleState state,int index,Action<JsonNode> mutate,string label)
{
    var tree=JsonNode.Parse(BattleCheckpoint.Write(state))!;
    mutate(Host(tree,index));
    Reject(()=>Make().Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)),FrameInput.Empty(state.Frame)),label);
}
var cases=new[]{
    // attack input after the original intro. First hit is on the fourth
    // AIR tick; second edge offsets 7 and 8 see MoveContact 4 and 5.
    (gap:80,edge:8,guard:false,hold:false,want:2),
    (gap:86,edge:8,guard:false,hold:false,want:2),
    (gap:87,edge:8,guard:false,hold:false,want:1),
    (gap:80,edge:7,guard:false,hold:false,want:1),
    (gap:80,edge:0,guard:false,hold:true,want:1),
    (gap:122,edge:0,guard:false,hold:false,want:1),
    (gap:123,edge:0,guard:false,hold:false,want:0),
    (gap:80,edge:0,guard:true,hold:false,want:0)
};
foreach(int seat in new[]{0,1})
foreach(int seed in new[]{1,1234567})
foreach(var test in cases)
{
    sessions++;
    int other=1-seat;
    var sim=Make();
    var state=sim.CreateOwnedBattleStart(-test.gap/2f,test.gap/2f,seed);
    var opening=Seat(state,seat);
    Check(opening.Root.State==5900 && opening.Root.Animation==0 && !opening.OwnedRound!.Control &&
        !opening.OwnedRound.SwitchAlive && opening.Root.Owned!.HelperId==0,"unauthored start");
    int payments=0,guards=0,attempts=0,receipts=0;
    bool tamper=seed==1&&test.gap==80&&test.edge==8;
    var rng=new SourceRandomFrame(SourceRandomState.Begin(seed));
    for(int t=0;t<164;t++)
    {
        var a=Seat(state,seat);
        var b=Seat(state,other);
        InputBits punch=t==125||test.edge!=0&&t==125+test.edge||test.hold&&t is >=126 and <=134?InputBits.LightPunch:0;
        InputBits back=other==0?InputBits.Left:InputBits.Right;
        var defense=test.guard&&t is >=125 and <=129 || t is >=157 and <=159 ?back:0;
        var input=new FrameInput(t,seat==0?punch:defense,seat==1?punch:defense);
        var before=BattleCheckpoint.Write(state);
        var s=sim.Step(state,input);
        var replay=Make(tamper && t is 0 or 1 or 116 or 120 or 125 or 129 or 133 or 137)
            .Step(BattleCheckpoint.Read(before),input);
        Check(BattleCheckpoint.Write(s.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&
              s.Events.SequenceEqual(replay.Events)&&before.SequenceEqual(BattleCheckpoint.Write(state)),"restore or mutation");
        steps++;restores++;
        var left=Seat(s.State,seat);
        var right=Seat(s.State,other);
        var x=left.OwnedRound!;
        var y=right.OwnedRound!;
        var events=s.Events;
        var normal=events.Count(e=>e.Type==BattleEventType.MoveStarted);
        attempts+=normal;starts+=normal;
        int actionReads=a.Root.State==200||normal==1?1:0;
        int voiceRead=b.OwnedRound!.Reaction is {ActiveTicks:0}?1:0;
        for(int draws=0;draws<2+actionReads+voiceRead;draws++)rng.Next();
        Check(s.State.SourceRandom==rng.State,"random cursor "+t);
        if(t<116)
        {
            Check(left.Root.State==190&&left.Root.Animation==190&&left.Root.Time==t+1&&left.Root.AirTime==t+1&&
                x.Intro&&x.HideBar&&!x.Control&&x.SwitchAlive&&x.SwitchTicks==t+1&&
                left.Root.Owned!.HelperTime==t+1&&left.Root.Owned.DisplayIds.Count==0,"opening AIR or switch");
        }
        if(t==0)
        {
            Check(events.Count(e=>e.ActualAux?.Kind=="helper")==4 &&
                events.TakeWhile(e=>e.MoveId!="source-state-8000").Count(e=>e.ActualAux?.Kind=="helper")==4,
                "helper creation / action slot order");
            Check(left.Root.Variables.All(v=>v==0)&&left.Root.Owned!.Float1==0,"5900 variable reset order");
            switches+=2;
        }
        if(t==1)Check(left.Root.Variables[8]==1&&left.Root.Owned!.Float1==0x3f800000,"resumed negative states");
        if(t==5)
        {
            int count=events.Count(e=>e.MoveId=="source-state-190"&&e.Type==BattleEventType.SourceActualSoundRequested);
            Check(count==2,"intro sound");voices+=count;
        }
        if(t==116)Check(left.Root.State==0&&left.Root.PreviousState==190&&left.Root.Time==1&&
            left.Root.AirTime==1&&x.Intro&&!x.Control,"same-tick authored exit");
        if(t is >=117 and <=119)Check(!x.Intro&&x.HideBar&&!x.Control,"unearned authority");
        if(t==120)Check(x.Control&&!x.HideBar&&x.Countdown==0&&left.Root.Owned!.DisplayIds.Count==2&&
            events.Count(e=>e.ActualAux?.Kind=="explod")==4,"first playable display requests");
        if(t==125)
        {
            Check(left.Root.State==200&&left.Root.Time==1&&left.Root.Attack is {HitDefActive:true}&&
                normal==1&&!x.SwitchAlive&&left.Root.Variables[59]==0&&
                events.Count(e=>e.ActualAux?.Kind=="destroyself")== (test.guard?2:1),"first x edge");
            exits+=test.guard?2:1;
        }
        if(t==128)
        {
            if(test.guard)Check(right.Root.State==150&&y.GuardHit is {ActiveTicks:0}&&x.Blocks==1,"guard contact");
            else if(test.want>0)Check(right.Root.State==5000&&y.Reaction is {ActiveTicks:0}&&x.MoveContact==1,"contact");
            Check(left.Root.Power==0&&s.State.Fighter(other).Health==1500,"premature payment");
            if(test.gap==122)hitBoundary++;
            if(test.gap==123)whiffBoundary++;
        }
        if(test.guard)
        {
            if(t==125)Check(right.Root.State==20&&y.InGuardDistance&&y.GuardReady,"physical back input");
            if(t==126)Check(right.Root.State==120&&!y.ThrowImmunity,"guard preparation");
            if(t==128)Check(right.Root.PreviousState==130,"guard hold before collision");
            if(t==130)Check(y.ThrowImmunity&&right.Root.State==151,"guard recoil");
            if(t==139)Check(right.Root.State==140&&right.Root.Time==1,"guard release");
            if(t==149)Check(right.Root.State==0&&right.Root.PreviousState==140,"guard return");
        }
        if(t==133&&test.edge==8)
        {
            Check(a.OwnedRound!.MoveContact==5&&left.Root is {State:200,PreviousState:200,Time:1}&&
                x.Cancels==1&&left.Root.Attack!.EntryFrame==133&&x.MoveContact==0,"re-entry permission");
            cancels++;
        }
        if(t==136&&test.edge==8)
        {
            if(test.gap==86){Check(x.Hits==2&&right.Root.PreviousState==5001,"re-hit boundary");rehitBoundary++;}
            if(test.gap==87){Check(x.Hits==1,"re-hit miss boundary");missBoundary++;}
        }
        if(t==132&&test.edge==7)Check(normal==0&&x.Cancels==0,"too-early cancel");
        if(t==134&&test.hold){Check(attempts==1,"repeat while held");held++;}
        foreach(var e in events)
        {
            if(e.Type is BattleEventType.Hit or BattleEventType.Blocked)
            {
                Check(e.SourceFighterId==seat&&e.TargetFighterId==other&&e.Amount==(test.guard?0:56)&&
                    t is 129 or 137,"payment packet");
                if(test.guard){guards++;blocked++;}else{payments++;hits++;}
            }
            if(e.ActualAux?.Kind is "hitspark" or "guardspark")
            {
                Check(e.ActualAux.Value.A==(test.guard?7100:7000),"spark owner");
                sparks++;receipts++;
            }
            if(e.ActualAux?.Kind=="forcefeedback")
            {
                Check(e.ActualAux.Value.A==(test.guard?3:6),"feedback duration");feedback++;
            }
        }
        Check(s.State.Fighter(other).Health==1500-payments*56&&left.Root.Power==(payments+guards)*62&&
            right.Root.Power==(payments+guards)*20,"life or meter");
        if(t==155)
        {
            Check(left.Root.State==0&&right.Root.State==0&&x.Control&&y.Control&&
                left.Root.Attack==null&&y.Reaction==null&&y.Guard==null&&y.GuardHit==null,"return to control");
            returns++;
        }
        if(t==157){Check(right.Root.State==20&&right.Root.Animation==21&&Float(right.Root.VelocityX)<0,"post-return input");postWalks++;}
        if(tamper)
        {
            if(t==0)
            {
                Change(s.State,seat,h=>h["OwnedRound"]!["SwitchAlive"]=false,"lost keyctrl child");
                Change(s.State,seat,h=>h["Root"]!["State"]=0,"skip opening");
                Change(s.State,seat,h=>h["OwnedRound"]!["Countdown"]=0,"forced control");
                Reject(()=>sim.Step(state,new(t,InputBits.LightPunch,0)),"pre-round command");
            }
            if(t==122)
            {
                Reject(()=>sim.Step(state,new(t,InputBits.Up,0)),"unsupported jump");
                Reject(()=>sim.Step(state,new(t,InputBits.LightPunch,InputBits.LightPunch)),"unlinked trade");
                Reject(()=>sim.Step(state,FrameInput.Empty(t+1)),"input cursor");
            }
            if(t==128)
            {
                Change(s.State,other,h=>h["OwnedRound"]!["Reaction"]!["Shake"]=0,"forged shake");
                Change(s.State,seat,h=>h["Root"]!["Attack"]!["HitDefActive"]=true,"replay old HitDef");
                Change(s.State,other,h=>h["Root"]!["Owner"]=new string('A',64),"rebound common library");
                Change(s.State,seat,h=>h["OwnedRound"]!["MoveContact"]=5,"counterfeit cancel");
                Change(s.State,seat,h=>h["OwnedRound"]=null,"legacy substitution");
            }
        }
        state=s.State;
    }
    Check(attempts==(test.edge==8?2:1)&&payments==test.want&&guards==(test.guard?1:0)&&receipts==payments+guards,
        $"wrong outcomes {seat} {test} attempts {attempts} payments {payments} guards {guards}");
}
Reject(()=>SourceActualNeutralProgram.ParseOwnedBattle([..battle,32],root,motion),"changed battle");
Reject(()=>SourceActualNeutralProgram.ParseOwnedBattle(battle,[..root,32],motion),"changed root");
Reject(()=>SourceActualNeutralProgram.ParseOwnedBattle(battle,root,[..motion,32]),"changed motion");
Reject(()=>BattleSimulation.ForOwnedBattle(SourceActualNeutralProgram.ParseOwned(root,motion),stage),"Q66 direct bind");
Reject(()=>Make().CreateOwnedBattleStart(-27,27,1),"unproved close normal");
Reject(()=>Make().CreateOwnedBattleStart(-580,80,1),"wall");
Check(hits==sparks-blocked&&feedback==sparks&&starts==sessions+cancels&&sessions==returns&&steps==restores,"coverage");
Console.WriteLine(JsonSerializer.Serialize(new{sessions,steps,restores,hits,blocked,starts,cancels,refused,switches,
    exits,voices,sparks,feedback,returns,postWalks,held,hitBoundary,whiffBoundary,rehitBoundary,missBoundary}));
