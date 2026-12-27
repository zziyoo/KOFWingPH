using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
if(args.Length!=1)throw new ArgumentException("PostureCheck <fixtures>");
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
InputBits[][] buttons=[[InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick],
    [InputBits.HeavyKick,InputBits.HeavyPunch,InputBits.LightPunch,InputBits.LightKick]];
int[] baseStates=[310,817],damage=[13,19];
int frames=0,restores=0,standingStarts=0,crouchStarts=0,returns=0,hits=0,crouchHits=0,blockedAttempts=0,crouchPreps=0,rejects=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
foreach(bool near in new[]{false,true})
{
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();int id=first^seat,dist=near?20:160;
    var state=new BattleState(0,[FighterState.Create(0,1000,-dist,Facing.Right),FighterState.Create(1,1000,dist,Facing.Left)],BattleState.CurrentStateVersion);
    int completed=0,started=-1,returnAt=-1,ready=-1;
    for(int t=0;t<130;t++)
    {
        var before=state.Fighter(seat);InputBits bits=0;bool expected=false;
        if(t==1){bits=buttons[id][2];blockedAttempts++;}
        else if(before.MoveId is not null)
        {
            if(started>=2)bits=InputBits.Down;
            if(t%2==0){bits|=buttons[id][(started+1)%4];blockedAttempts++;}
        }
        else if(completed<2&&(t==3||t==returnAt+2))
        {bits=buttons[id][completed];expected=true;}
        else if(completed is 2 or 3)
        {
            if(before.SourceNeutral?.State==0&&t==returnAt+(completed==3?1:2))bits=InputBits.Down;
            else if(before.SourceNeutral?.State==10){bits=InputBits.Down|buttons[id][completed];blockedAttempts++;}
            else if(before.SourceNeutral?.State==11)
            {
                bits=InputBits.Down;
                if(t==ready+1){bits|=buttons[id][0];blockedAttempts++;}
                else if(t==ready+2){bits|=buttons[id][2]|buttons[id][3];blockedAttempts++;}
                else if(t==ready+4){bits|=buttons[id][completed];expected=true;}
            }
        }
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"posture restore drift");frames++;restores++;
        var after=next.Fighter(seat);
        if(before.SourceNeutral?.State!=10&&after.SourceNeutral?.State==10){crouchPreps++;ready=-1;}
        if(before.SourceNeutral?.State==10&&after.SourceNeutral?.State==11)ready=t;
        if(before.MoveId==null&&after.MoveId!=null)
        {
            Check(expected&&completed<4&&after.MoveId==labels[id]+"State"+(baseStates[id]+11*completed),"wrong pose or locked command at "+t);
            Check(completed<2?before.SourceNeutral?.State==0:before.SourceNeutral?.State==11,"wrong source root entry");
            if(completed<2)standingStarts++;else crouchStarts++;
            started=completed;
        }
        int delta=state.Fighter(1-seat).Health-next.Fighter(1-seat).Health;
        if(delta>0){Check(near&&started>=0&&delta==damage[id]+7*started,"wrong posture hit damage");hits++;if(started>=2)crouchHits++;}
        if(before.MoveId!=null&&after.MoveId==null)
        {
            Check(after.SourceNeutral is {State:0,Ticks:1}&&after.LogicState==FighterLogicState.Standing,"missing owned posture return "+t);
            completed++;returnAt=t;returns++;
        }
        state=next;
    }
    Check(completed==4,"mixed pose incomplete "+first+","+seat+","+near+" completed="+completed);
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad posture definition accepted");}
Reject(j=>j["sourceNeutral"]!["commonEntries"]![2]!["posture"]="S");
Reject(j=>j["sourceNeutral"]!["commonEntries"]![2]!["posture"]="A");
Reject(j=>j["sourceNeutral"]!["commonEntries"]![2]!.AsObject().Remove("posture"));
Reject(j=>j["sourceNeutral"]!["commonEntries"]![2]!["button"]="LightPunch");
Reject(j=>j["sourceNeutral"]!["commonHost"]="controlled-standing-common-crouch-jump-set-v1");
Reject(j=>{
    j["sourceNeutral"]!["commonHost"]="controlled-standing-common-crouch-jump-set-v1";
    foreach(var e in j["sourceNeutral"]!["commonEntries"]!.AsArray())e!.AsObject().Remove("posture");
});
Check(frames==1040&&restores==1040&&standingStarts==16&&crouchStarts==16&&returns==32&&hits==16&&crouchHits==8&&crouchPreps==16&&rejects==6,"incomplete posture matrix");
var fullActors=labels.Select(id=>FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(args[0],id+"Full","out","fighter.json")),id).Definition).ToArray();
int fullFrames=0,fullRestores=0,fullStanding=0,fullCrouch=0,fullReturns=0,fullHits=0,fullCrouchHits=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
foreach(bool near in new[]{false,true})
{
    BattleSimulation Make()=>new(new FightRoster(fullActors[first],fullActors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();int id=first^seat,dist=near?20:160;
    var state=new BattleState(0,[FighterState.Create(0,1000,-dist,Facing.Right),FighterState.Create(1,1000,dist,Facing.Left)],BattleState.CurrentStateVersion);
    int completed=0,started=-1,returnAt=-1,ready=-1;
    for(int t=0;t<220;t++)
    {
        var before=state.Fighter(seat);InputBits bits=0;bool expected=false;
        if(before.MoveId is not null){if(started>=4)bits=InputBits.Down;}
        else if(completed<4&&(t==3||t==returnAt+2)){bits=buttons[id][completed];expected=true;}
        else if(completed is >=4 and <8)
        {
            if(before.SourceNeutral?.State==0&&t==returnAt+1)bits=InputBits.Down;
            else if(before.SourceNeutral?.State==10)bits=InputBits.Down;
            else if(before.SourceNeutral?.State==11)
            {
                bits=InputBits.Down;
                if(t==ready+2){bits|=buttons[id][completed-4];expected=true;}
            }
        }
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"shared button restore drift");
        fullFrames++;fullRestores++;
        var after=next.Fighter(seat);
        if(before.SourceNeutral?.State==10&&after.SourceNeutral?.State==11)ready=t;
        if(before.MoveId==null&&after.MoveId!=null)
        {
            int target=baseStates[id]+11*(completed%4)+(completed>=4?100:0);
            Check(expected&&after.MoveId==labels[id]+"State"+target,"same button chose wrong posture at "+t+" expected "+target+" got "+after.MoveId);
            if(completed<4)fullStanding++;else fullCrouch++;
            started=completed;
        }
        int delta=state.Fighter(1-seat).Health-next.Fighter(1-seat).Health;
        if(delta>0){Check(near&&started>=0&&delta==damage[id]+7*(started%4),"shared button damage");fullHits++;if(started>=4)fullCrouchHits++;}
        if(before.MoveId!=null&&after.MoveId==null)
        {Check(after.SourceNeutral is {State:0,Ticks:1},"shared button return");completed++;returnAt=t;fullReturns++;}
        state=next;
    }
    Check(completed==8,"eight pose commands incomplete: "+completed);
}
var badFull=JsonNode.Parse(File.ReadAllText(Path.Combine(args[0],"AmberFull","out","fighter.json")))!;
badFull["sourceNeutral"]!["commonEntries"]![5]!["button"]="LightPunch";
try{FighterDataLoader.LoadDocument(badFull.ToJsonString(),"same-pose collision");throw new InvalidOperationException("duplicate same-pose button admitted");}
catch(FighterDataException){rejects++;}
Check(rejects==7&&fullFrames==1760&&fullRestores==1760&&fullStanding==32&&fullCrouch==32&&fullReturns==64&&fullHits==32&&fullCrouchHits==16,"incomplete eight-pose matrix");
Console.WriteLine(JsonSerializer.Serialize(new{frames,restores,standingStarts,crouchStarts,returns,hits,crouchHits,blockedAttempts,crouchPreps,rejects,
    fullFrames,fullRestores,fullStanding,fullCrouch,fullReturns,fullHits,fullCrouchHits}));
