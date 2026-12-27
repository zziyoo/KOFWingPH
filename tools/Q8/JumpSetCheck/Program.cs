using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

static void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
if(args.Length!=1)throw new ArgumentException("JumpSetCheck <generated fixtures>");
var labels=new[]{"Amber","Slate"};
string Read(int id,int count)=>File.ReadAllText(Path.Combine(args[0],labels[id]+count,"out","fighter.json"));
InputBits[][] buttons=[[InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick],
                       [InputBits.HeavyKick,InputBits.HeavyPunch,InputBits.LightPunch,InputBits.LightKick]];
int[] baseStates=[310,817],damage=[13,19];
int frames=0,restores=0,starts=0,returns=0,hits=0,preps=0,prepTicks=0,flights=0,flightTicks=0,
    landings=0,landReturns=0,lockedCommands=0,rejects=0,checkpointRejects=0;
var gravity=FixedPoint.FromFraction(1,2);
foreach(int count in new[]{2,3,4})
{
    var actors=labels.Select((_,id)=>FighterDataLoader.LoadDocument(Read(id,count),labels[id]).Definition).ToArray();
    for(int first=0;first<2;first++)
    for(int seat=0;seat<2;seat++)
    foreach(bool near in new[]{false,true})
    {
        BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
        var sim=Make();int id=first^seat,prepDuration=id==0?3:4;
        int distance=near?20:160,completed=0,started=-1,lastReturn=-1,flightAge=0;
        bool jumpRequested=false,jumpReturned=false;string? previous=null;
        var state=new BattleState(0,[FighterState.Create(0,1000,-distance,Facing.Right),FighterState.Create(1,1000,distance,Facing.Left)],BattleState.CurrentStateVersion);
        for(int t=0;t<180;t++)
        {
            var before=state.Fighter(seat);
            InputBits bits=InputBits.None;
            bool allowedCommand=false,requestJump=false;
            if(t==1)bits=buttons[id][0]|buttons[id][1]; // competing exact buttons
            else if(before.MoveId is not null)
            {
                // An input on every other locked beat cannot buffer the next attack.
                if(t%2==0){bits=buttons[id][(started+1)%count];lockedCommands++;}
            }
            else if(before.SourceNeutral?.State is 40 or 50 or 52)
            {
                if(t%2==0){bits=buttons[id][completed%count];lockedCommands++;}
            }
            else if(!jumpRequested&&completed==count&&t==lastReturn+2)
            {
                bits=InputBits.Up|(seat==0?InputBits.Right:InputBits.Left);
                jumpRequested=true;requestJump=true;
            }
            else if(completed<2*count&&(completed<count||jumpReturned)&&(t==3||t==lastReturn+2))
            {
                // Every owned button is executed before and after the jump.
                bits=buttons[id][completed%count];allowedCommand=true;
            }
            var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
            var next=sim.Step(state,input).State;
            var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
            Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"combined restore drift");
            frames++;restores++;
            var after=next.Fighter(seat);
            if(after.MoveId!=null&&previous==null)
            {
                Check(allowedCommand&&after.MoveId==labels[id]+"State"+(baseStates[id]+11*(completed%count)),"wrong or locked command entry");
                started=completed%count;starts++;
            }
            if(previous!=null&&after.MoveId==null)
            {
                Check(after.SourceNeutral is {State:0,Ticks:1},"lost common root return");
                completed++;lastReturn=t;returns++;
            }
            int delta=state.Fighter(1-seat).Health-next.Fighter(1-seat).Health;
            if(delta>0){Check(near&&started>=0&&delta==damage[id]+7*started,"wrong authored damage");hits++;}
            if(after.LogicState==FighterLogicState.PreJump)
            {
                var prep=after.SourceNeutral??throw new InvalidOperationException("missing prep");
                Check(prep.State==40&&prep.Animation==40&&prep.Ticks==prepDuration+1-after.PhaseRemainingFrames,"prep ownership");
                if(prep.Ticks==1){Check(requestJump,"unexpected jump");preps++;}
                prepTicks++;
                if(count==4&&first==0&&seat==0&&!near&&prep.Ticks==2)
                {
                    foreach(var invalid in new FighterState[]{after with{SourceNeutral=null},after with{SourceNeutral=prep with{Ticks=1,AirControlTick=1,AnimationTick=0}}})
                    {
                        try{Make().Step(new BattleState(next.Frame,[invalid,next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));}
                        catch(ArgumentException){checkpointRejects++;continue;}
                        throw new InvalidOperationException("invalid mixed prep snapshot accepted");
                    }
                }
            }
            if(after.LogicState==FighterLogicState.Airborne)
            {
                var flight=after.SourceNeutral??throw new InvalidOperationException("missing flight");
                Check(flight.State==50&&flight.Animation==41,"flight ownership");
                if(flightAge==0)
                {
                    Check(before.SourceNeutral is {State:40} p&&p.Ticks==prepDuration,"skipped prep");
                    int velocity=id==0?6:5;
                    Check(after.PositionY==FixedPoint.FromInt(velocity)&&after.VelocityY==FixedPoint.FromInt(velocity)-gravity&&after.VelocityX==FixedPoint.Zero,"host launch replaced source");
                    flights++;
                }
                else Check(after.PositionY==before.PositionY+before.VelocityY&&after.VelocityY==before.VelocityY-gravity,"flight physics");
                flightAge++;flightTicks++;
                Check(flight.Ticks==flightAge,"flight clock");
            }
            if(after.SourceNeutral?.State==52&&before.SourceNeutral?.State==50)landings++;
            if(before.SourceNeutral?.State==52&&after.SourceNeutral?.State!=52)
            {
                Check(after.SourceNeutral is {State:0,Ticks:1}&&after.MoveId==null,"command stole landing return");
                jumpReturned=true;lastReturn=t;landReturns++;
            }
            previous=after.MoveId;state=next;
        }
        Check(completed==2*count&&jumpReturned,"missing joint lifecycle");
    }
}
void Reject(Action<JsonNode> edit)
{
    var json=JsonNode.Parse(Read(0,4))!;edit(json);
    try{FighterDataLoader.LoadDocument(json.ToJsonString(),"invalid");}
    catch(FighterDataException){rejects++;return;}
    throw new InvalidOperationException("invalid joint document admitted");
}
Reject(j=>j["sourceNeutral"]!["commonEntries"]![1]!["button"]="LightPunch");
Reject(j=>j["sourceNeutral"]!["commonEntries"]![1]!["state"]=310);
Reject(j=>j["sourceNeutral"]!["commonEntries"]![1]!["state"]=40);
Reject(j=>j["sourceNeutral"]!["commonEntries"]!.AsArray().RemoveAt(1));
Reject(j=>j["sourceNeutral"]!["commonEntries"]!.AsArray().Add(JsonNode.Parse("""{"state":999,"button":"HeavyKick"}""")));
Reject(j=>j["moves"]!.AsArray().RemoveAt(1));
Reject(j=>j["moves"]![1]!["sourceProgram"]!["rootNeutralReturn"]=1);
Reject(j=>j["sourceNeutral"]!.AsObject().Remove("authoredJump"));
Reject(j=>j["sourceNeutral"]!.AsObject().Remove("commonFlight"));
Reject(j=>j["sourceNeutral"]!["commonHost"]="controlled-standing-authored-jump-v1");
Check(frames==4320&&restores==4320&&starts==144&&returns==144&&hits==72&&preps==24&&flights==24&&landings==24&&landReturns==24&&rejects==10&&checkpointRejects==2,"incomplete combined coverage");
// Simultaneous activity: two different source libraries and clocks are
// live in the same battle, including one player's return while the other
// is still flying. Keep collision out of this additional concurrency check.
int concurrentFrames=0,concurrentReturns=0,concurrentStarts=0,concurrentOverlap=0;
for(int first=0;first<2;first++)
{
    var own=FighterDataLoader.LoadDocument(Read(first,2),labels[first]).Definition;
    var peer=FighterDataLoader.LoadDocument(Read(1-first,4),labels[1-first]).Definition;
    BattleSimulation Make()=>new(new FightRoster(own,peer),new StageDefinition(-640,640,0,1));
    var sim=Make();
    var state=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
    int[] returnAt=[-1,-1];
    for(int t=0;t<100;t++)
    {
        InputBits Press(int seat)
        {
            int id=first^seat;
            if(t==1+seat*3)return InputBits.Up;
            if(t==returnAt[seat]+2&&returnAt[seat]>=0)return buttons[id][seat==0?1:3];
            return InputBits.None;
        }
        var input=new FrameInput(t,Press(0),Press(1));var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"concurrent restore");
        concurrentFrames++;
        if(next.Fighter(0).SourceNeutral?.State==50&&next.Fighter(1).SourceNeutral?.State==50)concurrentOverlap++;
        for(int seat=0;seat<2;seat++)
        {
            var before=state.Fighter(seat);var after=next.Fighter(seat);
            if(before.SourceNeutral?.State==52&&after.SourceNeutral?.State==0)
            {returnAt[seat]=t;concurrentReturns++;}
            if(before.MoveId==null&&after.MoveId!=null)
            {
                Check(t==returnAt[seat]+2&&after.MoveId==labels[first^seat]+"State"+(baseStates[first^seat]+11*(seat==0?1:3)),"cross-library mixed entry");
                concurrentStarts++;
            }
        }
        state=next;
    }
    Check(returnAt.All(x=>x>=0),"concurrent landing missing");
}
Check(concurrentFrames==200&&concurrentReturns==4&&concurrentStarts==4&&concurrentOverlap>0,"concurrent ownership incomplete");
Console.WriteLine(JsonSerializer.Serialize(new {frames,restores,starts,returns,hits,preps,prepTicks,flights,flightTicks,landings,landReturns,lockedCommands,rejects,checkpointRejects,concurrentFrames,concurrentReturns,concurrentStarts,concurrentOverlap}));
