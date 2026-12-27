using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
if(args.Length!=1)throw new ArgumentException("PublicCrouchCheck <fixtures>");
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
InputBits[][] buttons=[[InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick],
    [InputBits.HeavyKick,InputBits.HeavyPunch,InputBits.LightPunch,InputBits.LightKick]];
int[] baseStates=[310,817];
int frames=0,restores=0,entries=0,enterTicks=0,heldTicks=0,exitTicks=0,heldEntries=0,exits=0,returns=0,
    flights=0,landReturns=0,postCommands=0,actionReturns=0,lockedAttempts=0,rejects=0,checkpointRejects=0,entryRejects=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
foreach(bool longHold in new[]{false,true})
{
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();int id=first^seat,duration=id==0?3:4,stage=0,returnAt=-1;
    var state=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
    int[] tracked=new int[3];
    for(int t=0;t<100;t++)
    {
        var before=state.Fighter(seat);int? old=before.SourceNeutral?.State;InputBits bits=0;
        bool requestCommand=false;
        if(t==1||stage==0&&longHold&&t>=1&&t<=duration+7)bits=InputBits.Down;
        if(old is 10 or 11 or 12)
        {
            if(t%2==0){bits|=buttons[id][1];lockedAttempts++;}
            if(old==12&&t%2==1){bits|=seat==0?InputBits.Right:InputBits.Left;lockedAttempts++;}
        }
        else if((stage==1||stage==4)&&t==returnAt+2){bits=stage==1?buttons[id][0]:buttons[id][3];requestCommand=true;}
        else if(stage==3&&t==returnAt+2)bits=InputBits.Up;
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"source crouch restore drift");
        frames++;restores++;
        var after=next.Fighter(seat);var source=after.SourceNeutral;
        if(source?.State is 10 or 11 or 12)
        {
            int n=source.State,index=n-10;tracked[index]++;
            Check(source.Animation==n&&source.Ticks==tracked[index]&&
                source.AnimationTick==(n==11?Math.Min(tracked[index]-1,2):tracked[index]-1)&&
                after.LogicState==(n==12?FighterLogicState.Standing:FighterLogicState.Crouching)&&
                after.MoveId==null&&after.PositionX==before.PositionX&&after.PositionY==FixedPoint.Zero,"source crouch posture/clock/motion");
            if(n==10){enterTicks++;if(old!=10)entries++;}
            if(n==11){heldTicks++;if(old!=11){Check(old==10,"11 did not follow 10");heldEntries++;}}
            if(n==12){exitTicks++;if(old!=12){Check(old==11,"12 did not follow 11");exits++;}}
            if(first==0&&seat==0&&longHold&&n==10&&source.Ticks==2)
            {
                foreach(var bad in new SourceRootNeutralState?[]{source with{Animation=12},source with{Ticks=source.Ticks+1},source with{AirControlTick=0},null})
                {
                    try{Make().Step(new BattleState(next.Frame,[after with{SourceNeutral=bad},next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));}
                    catch(ArgumentException){checkpointRejects++;continue;}
                    throw new InvalidOperationException("tampered crouch checkpoint accepted");
                }
            }
        }
        if(old==12&&source?.State!=12){Check(source is {State:0,Ticks:1}&&after.MoveId==null,"missing crouch return");stage=1;returnAt=t;returns++;}
        if(before.MoveId==null&&after.MoveId!=null)
        {Check(requestCommand&&after.MoveId==labels[id]+"State"+(baseStates[id]+(stage==4?33:0)),"locked or wrong command");postCommands++;stage=stage==1?2:5;}
        if(before.MoveId!=null&&after.MoveId==null)
        {Check(source is {State:0,Ticks:1},"missing action return");actionReturns++;if(stage==2){stage=3;returnAt=t;}else stage=6;}
        if(source?.State==50&&old==40)flights++;
        if(old==52&&source?.State==0){landReturns++;stage=4;returnAt=t;}
        state=next;
    }
    Check(stage==6&&tracked[0]==duration&&tracked[2]==duration&&tracked[1]>0&&(longHold?tracked[1]>2:tracked[1]==1),
          $"incomplete crouch route {first},{seat},{longHold}: {stage} [{string.Join(',',tracked)}]");
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad crouch document accepted");}
Reject(j=>j["sourceNeutral"]!.AsObject().Remove("commonCrouch"));
Reject(j=>j["sourceNeutral"]!["commonCrouch"]!["states"]![0]!["state"]=11);
Reject(j=>j["sourceNeutral"]!["commonCrouch"]!["animations"]![0]!["durations"]![0]=2);
Reject(j=>j["sourceNeutral"]!["commonCrouch"]!["states"]![2]!["control"]=true);
BattleSimulation New()=>new(new FightRoster(actors[0],actors[1]),new StageDefinition(-640,640,0,1));
var initial=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
try{New().Step(initial,new FrameInput(0,InputBits.Down,InputBits.None));}
catch(ArgumentException){entryRejects++;}
Check(entryRejects==1&&frames==800&&restores==800&&entries==8&&heldEntries==8&&exits==8&&returns==8&&enterTicks==28&&exitTicks==28&&flights==8&&landReturns==8&&postCommands==16&&actionReturns==16&&rejects==4&&checkpointRejects==4,"incomplete public crouch coverage");
Console.WriteLine(JsonSerializer.Serialize(new{frames,restores,entries,enterTicks,heldTicks,exitTicks,heldEntries,exits,returns,flights,landReturns,postCommands,actionReturns,lockedAttempts,rejects,checkpointRejects,entryRejects}));
