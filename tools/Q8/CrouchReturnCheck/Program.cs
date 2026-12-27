using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
if(args.Length!=1)throw new ArgumentException("CrouchReturnCheck <fixtures>");
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
InputBits[][] buttons=[[InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick],
    [InputBits.HeavyKick,InputBits.HeavyPunch,InputBits.LightPunch,InputBits.LightKick]];
int[] baseStates=[310,817],damage=[13,19];
int frames=0,restores=0,crouchStarts=0,standingStarts=0,crouchReturns=0,standReturns=0,preps=0,releaseReturns=0,hits=0,blockedAttempts=0,rejects=0,checkpointRejects=0,immediateFollowUps=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
foreach(bool near in new[]{false,true})
foreach(bool hold in new[]{false,true})
{
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();int id=first^seat,dist=near?20:160;
    var state=new BattleState(0,[FighterState.Create(0,1000,-dist,Facing.Right),FighterState.Create(1,1000,dist,Facing.Left)],BattleState.CurrentStateVersion);
    int completed=0,started=-1,ready=-1,lastReturn=-1;
    bool releasePending=false;
    for(int t=0;t<150;t++)
    {
        var before=state.Fighter(seat);InputBits bits=0;bool expected=false;
        if(before.MoveId is not null)
        {
            if(hold&&started<4)bits=InputBits.Down;
            if(t%2==0){bits|=buttons[id][hold?started%4:(started+1)%4];blockedAttempts++;}
        }
        else if(completed<4)
        {
            if(before.SourceNeutral?.State==0&&(t==1||t==lastReturn+2))bits=InputBits.Down;
            else if(before.SourceNeutral?.State==10)bits=InputBits.Down;
            else if(before.SourceNeutral?.State==11&&!releasePending)
            {
                bits=InputBits.Down;
                if(t==ready+(hold?1:2)){bits|=buttons[id][completed];expected=true;}
            }
        }
        else if(completed==4&&before.SourceNeutral?.State==0&&t==lastReturn+2)
        {bits=buttons[id][0];expected=true;}
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"return restore drift");frames++;restores++;
        var after=next.Fighter(seat);
        if(before.SourceNeutral?.State!=10&&after.SourceNeutral?.State==10)preps++;
        if(before.SourceNeutral?.State==10&&after.SourceNeutral?.State==11)ready=t;
        if(before.SourceNeutral?.State==12&&after.SourceNeutral?.State==0)
        {Check(releasePending,"unexpected standing release");releasePending=false;lastReturn=t;releaseReturns++;}
        if(before.MoveId==null&&after.MoveId!=null)
        {
            int target=baseStates[id]+(completed<4?100+11*completed:0);
            Check(expected&&after.MoveId==labels[id]+"State"+target,"wrong or locked return entry");
            if(completed<4){Check(before.SourceNeutral?.State==11,"missing crouch owner");crouchStarts++;if(hold&&completed>0&&t==ready+1)immediateFollowUps++;}
            else{Check(before.SourceNeutral?.State==0,"standing origin");standingStarts++;}
            started=completed;
        }
        int delta=state.Fighter(1-seat).Health-next.Fighter(1-seat).Health;
        if(delta>0){Check(near&&started>=0&&delta==damage[id]+7*(started%4),"wrong return attack damage");hits++;}
        if(before.MoveId!=null&&after.MoveId==null)
        {
            if(started<3)
            {
                Check(after.SourceNeutral is {State:11,Ticks:1,Animation:11,AnimationTick:0,AirControlTick:1}&&
                      after.LogicState==FighterLogicState.Crouching,"authored return skipped 11");
                crouchReturns++;ready=t;releasePending=!hold;
                if(first==0&&seat==0&&!near&&hold&&started==0)
                {
                    var cursor=after.SourceNeutral!;
                    foreach(var bad in new[]{cursor with{Animation=10},cursor with{AirControlTick=0},cursor with{Ticks=2}})
                    {
                        try{Make().Step(new BattleState(next.Frame,[after with{SourceNeutral=bad},next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));}
                        catch(ArgumentException){checkpointRejects++;continue;}
                        throw new InvalidOperationException("invalid authored return cursor accepted");
                    }
                }
            }
            else{Check(after.SourceNeutral is {State:0,Ticks:1}&&after.LogicState==FighterLogicState.Standing,"missing literal 0 return");standReturns++;}
            completed++;lastReturn=t;
        }
        state=next;
    }
    Check(completed==5,"incomplete return route "+first+","+seat+","+near+","+hold+" "+completed);
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad return definition accepted");}
Reject(j=>j["sourceNeutral"]!["commonEntries"]![0]!["returnState"]=11);
Reject(j=>j["sourceNeutral"]!["commonEntries"]![4]!["returnState"]=0);
Reject(j=>j["sourceNeutral"]!["commonEntries"]![4]!["returnState"]=12);
Reject(j=>j["sourceNeutral"]!["commonHost"]="controlled-posture-common-walk-crouch-jump-set-v1");
Reject(j=>{
    j["sourceNeutral"]!["commonHost"]="controlled-posture-common-walk-crouch-jump-set-v1";
    foreach(var e in j["sourceNeutral"]!["commonEntries"]!.AsArray())e!.AsObject().Remove("returnState");
});
Check(frames==2400&&restores==2400&&crouchStarts==64&&standingStarts==16&&crouchReturns==48&&standReturns==32&&preps==40&&releaseReturns==24&&hits==40&&rejects==5&&checkpointRejects==3&&immediateFollowUps==24,"incomplete crouch return matrix");
Console.WriteLine(JsonSerializer.Serialize(new{frames,restores,crouchStarts,standingStarts,crouchReturns,standReturns,preps,releaseReturns,hits,blockedAttempts,rejects,checkpointRejects,immediateFollowUps}));
