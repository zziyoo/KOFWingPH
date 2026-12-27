using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
if(args.Length!=1)throw new ArgumentException("PublicJumpCheck <fixtures>");
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
InputBits[][] buttons=[[InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick],
    [InputBits.HeavyKick,InputBits.HeavyPunch,InputBits.LightPunch,InputBits.LightKick]];
int[] baseStates=[310,817];
int frames=0,restores=0,preps=0,flights=0,landings=0,returns=0,postCommands=0,prepTicks=0,flightTicks=0,rejects=0,checkpointRejects=0,entryRejects=0;
var gravity=FixedPoint.FromFraction(1,2);
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
for(int route=0;route<5;route++)
{
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();int id=first^seat,duration=id==0?3:4;
    var state=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
    InputBits forward=seat==0?InputBits.Right:InputBits.Left,back=seat==0?InputBits.Left:InputBits.Right;
    int returned=-1,age=0,prepared=0,remembered=0;bool sawFlight=false,sawCommand=false;
    for(int t=0;t<70;t++)
    {
        var before=state.Fighter(seat);
        InputBits bits=InputBits.None;
        bool prepPhase=t>=1&&t<=duration+1;
        if(prepPhase)
        {
            // 0 neutral; 1 initial forward and release; 2 initial back and release;
            // 3 forward then final-tick back; 4 back then final-tick forward.
            if(t==1)bits=InputBits.Up|(route is 1 or 3?forward:route is 2 or 4?back:0);
            if(t==duration+1)bits=route==3?back:route==4?forward:0;
            if((bits&back)!=0)remembered=-1;else if((bits&forward)!=0)remembered=1;
        }
        else if(before.SourceNeutral?.State==52)bits=buttons[id][route%4];
        else if(returned>=0&&t==returned+2)bits=buttons[id][route%4];
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"public jump restore drift");frames++;restores++;
        var after=next.Fighter(seat);
        if(after.LogicState==FighterLogicState.PreJump)
        {
            var prep=after.SourceNeutral??throw new InvalidOperationException("public prep lost source");
            prepared++;prepTicks++;
            Check(prep.State==40&&prep.Ticks==prepared&&prep.CommonJumpDirection==remembered,"source sysVar(1) loss");
            if(prepared==1)preps++;
            if(first==0&&seat==0&&route==1&&prepared==2)
            {
                foreach(var bad in new[]{prep with{CommonJumpDirection=null},prep with{CommonJumpDirection=2}})
                {
                    try{Make().Step(new BattleState(next.Frame,[after with{SourceNeutral=bad},next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));}
                    catch(ArgumentException){checkpointRejects++;continue;}
                    throw new InvalidOperationException("invalid direction checkpoint admitted");
                }
            }
        }
        if(after.LogicState==FighterLogicState.Airborne)
        {
            var flight=after.SourceNeutral??throw new InvalidOperationException("public flight lost source");
            Check(flight.State==50&&flight.CommonJumpDirection==null&&flight.Animation==(remembered==0?41:remembered>0?42:43),"public flight owner");
            flightTicks++;age++;
            Check(flight.Ticks==age,"flight clock drift");
            if(!sawFlight)
            {
                Check(before.SourceNeutral is {State:40} p&&p.Ticks==duration,"skipped prep boundary");
                int numerator=remembered<0?(id==0?-4:-7):remembered>0?(id==0?6:3):0;
                var vx=FixedPoint.FromFraction(seat==0?numerator:-numerator,2);
                var vy=FixedPoint.FromInt(id==0?6:5);
                Check(after.PositionX==before.PositionX+vx&&after.VelocityX==vx&&after.PositionY==vy&&after.VelocityY==vy-gravity,"public literal direction/velocity not applied");
                sawFlight=true;flights++;
            }
            else Check(after.PositionX==before.PositionX+before.VelocityX&&after.PositionY==before.PositionY+before.VelocityY&&after.VelocityY==before.VelocityY-gravity,"flight physics drift");
        }
        if(after.SourceNeutral?.State==52&&before.SourceNeutral?.State==50)landings++;
        if(before.SourceNeutral?.State==52&&after.SourceNeutral?.State!=52)
        {Check(after.SourceNeutral is {State:0,Ticks:1}&&after.MoveId==null,"landing stolen");returned=t;returns++;}
        if(!sawCommand&&after.MoveId!=null)
        {Check(returned>0&&t==returned+2&&after.MoveId==labels[id]+"State"+(baseStates[id]+11*(route%4)),"wrong command return");sawCommand=true;postCommands++;}
        state=next;
    }
    Check(prepared==duration&&sawFlight&&sawCommand,"missing public lifecycle");
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad public jump document accepted");}
Reject(j=>j["sourceNeutral"]!.AsObject().Remove("commonJumpStart"));
Reject(j=>j["sourceNeutral"]!["commonJumpStart"]!["state"]=41);
Reject(j=>j["sourceNeutral"]!["commonJumpStart"]!["durations"]![0]=2);
Reject(j=>j["sourceNeutral"]!["commonJumpStart"]!["constants"]!["velocity.jump.fwd.x"]=1);
Reject(j=>j["sourceNeutral"]!["commonJumpStart"]!["instructions"]![0]![0]=95);
// The narrow host intentionally does not infer the source facep2 transition
// from an unproved facing or a missing standing root receipt.
BattleSimulation New()=>new(new FightRoster(actors[0],actors[1]),new StageDefinition(-640,640,0,1));
var initial=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
var idle=New().Step(initial,FrameInput.Empty(0)).State;
var wrongFace=new BattleState(idle.Frame,[idle.Fighter(0) with {Facing=Facing.Left},idle.Fighter(1)],idle.StateVersion);
foreach(var outside in new[]{initial,wrongFace})
{
    try{New().Step(outside,new FrameInput(outside.Frame,InputBits.Up,InputBits.None));}
    catch(ArgumentException){entryRejects++;continue;}
    throw new InvalidOperationException("unproved public entry accepted");
}
Check(entryRejects==2&&frames==1400&&restores==1400&&preps==20&&flights==20&&landings==20&&returns==20&&postCommands==20&&prepTicks==70&&rejects==5&&checkpointRejects==2,"incomplete public jump coverage");
Console.WriteLine(JsonSerializer.Serialize(new{frames,restores,preps,prepTicks,flights,flightTicks,landings,returns,postCommands,rejects,checkpointRejects,entryRejects}));
