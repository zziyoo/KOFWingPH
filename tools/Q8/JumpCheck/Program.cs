using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
if(args.Length!=1)throw new ArgumentException("JumpCheck <original fixtures>");
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
InputBits[] buttons=[InputBits.LightPunch,InputBits.HeavyKick];
int preps=0,prepTicks=0,flights=0,airTicks=0,landings=0,returns=0,restores=0,frames=0,postCommands=0,rejects=0,checkpointRejects=0,prepRejects=0;
var gravity=FixedPoint.FromFraction(1,2);
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
foreach(int relative in new[]{0,1,-1})
{
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();int id=first^seat;int prepDuration=id==0?3:4;int distance=160;
    var state=new BattleState(0,[FighterState.Create(0,1000,-distance,Facing.Right),FighterState.Create(1,1000,distance,Facing.Left)],BattleState.CurrentStateVersion);
    InputBits horizontal=relative==0?InputBits.None:(seat==0?relative:-relative)==1?InputBits.Right:InputBits.Left;
    int n=0,returned=-1,landed=0;bool sawFlight=false,sawCommand=false;
    for(int t=0;t<60;t++)
    {
        var before=state.Fighter(seat);
        InputBits bits=t is >=1 and <=4 ? InputBits.Up|horizontal:
            before.SourceNeutral?.State==52?buttons[id]:returned>=0&&t==returned+2?buttons[id]:InputBits.None;
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"flight restore drift");frames++;restores++;
        var after=next.Fighter(seat);
        if(after.LogicState==FighterLogicState.PreJump)
        {
            var prep=after.SourceNeutral??throw new InvalidOperationException("missing authored prep");
            Check(prep.State==40&&prep.Animation==40&&prep.Ticks==prepDuration+1-after.PhaseRemainingFrames &&
                  prep.AnimationTick==prep.Ticks-1&&prep.AirControlTick==prep.Ticks,"wrong authored preparation clock");
            if(prep.Ticks==1)preps++;
            prepTicks++;
            if(first==0&&seat==0&&relative==0&&prep.Ticks==2)
            {
                foreach(var tampered in new[]{prep with{Animation=5},prep with{Ticks=0,AirControlTick=0,AnimationTick=0},
                    prep with{Ticks=1,AirControlTick=1,AnimationTick=0}})
                {
                    try
                    {
                        var checkpoint=new BattleState(next.Frame,[after with{SourceNeutral=tampered},next.Fighter(1)],next.StateVersion);
                        Make().Step(checkpoint,FrameInput.Empty(next.Frame));
                    }
                    catch(ArgumentException){prepRejects++;continue;}
                    throw new InvalidOperationException("tampered prep checkpoint accepted");
                }
            }
        }
        if(after.LogicState==FighterLogicState.Airborne)
        {
            var flight=after.SourceNeutral??throw new InvalidOperationException("missing live flight");
            Check(flight.State==50&&flight.Animation==41,"wrong source flight animation");
            if(!sawFlight){
                Check(before.SourceNeutral is {State:40} p && p.Ticks==prepDuration,"launch skipped authored 40");
                int expected=id==0?6:5;
                Check(after.PositionY==FixedPoint.FromInt(expected)&&after.VelocityY==FixedPoint.FromInt(expected)-gravity&&after.VelocityX==FixedPoint.Zero,"literal launch replaced by host direction or height");
                flights++;sawFlight=true;
            }
            n++;airTicks++;
            Check(flight.Ticks==n&&flight.AnimationTick==Math.Min(n-1,2)&&flight.AirControlTick==Math.Min(n,3),"wrong held source AIR clock");
            if(first==0&&seat==0&&relative==0&&n==2)
            {
                foreach(var tampered in new[]{flight with{Animation=5},flight with{Ticks=flight.Ticks+1},flight with{Ticks=0,AnimationTick=0,AirControlTick=0}})
                {
                    var bad=after with{SourceNeutral=tampered};
                    try
                    {
                        var checkpoint=new BattleState(next.Frame,[bad,next.Fighter(1)],next.StateVersion);
                        Make().Step(checkpoint,FrameInput.Empty(next.Frame));
                    }
                    catch(ArgumentException){checkpointRejects++;continue;}
                    throw new InvalidOperationException("tampered flight checkpoint accepted");
                }
            }
            if(before.SourceNeutral?.State==50)
            {
                Check(after.PositionY==before.PositionY+before.VelocityY&&after.VelocityY==before.VelocityY-gravity,"gravity or position phase drift");
                Check(after.PositionX==before.PositionX+before.VelocityX,"horizontal flight drift");
            }
        }
        if(after.SourceNeutral?.State==52){if(landed++==0){Check(sawFlight&&before.SourceNeutral?.State==50,"not a linked landing");landings++;}}
        else if(before.SourceNeutral?.State==52){Check(after.SourceNeutral is {State:0,Ticks:1},"no 52 -> 0");returned=t;returns++;}
        if(!sawCommand&&after.MoveId!=null){Check(returned>0&&t==returned+2,"input stole landing");sawCommand=true;postCommands++;}
        state=next;
    }
    Check(sawFlight&&sawCommand&&landed>0,$"flight round trip missing first={first} seat={seat} rel={relative} sawFlight={sawFlight} sawCommand={sawCommand} landTicks={landed} returned={returned}");
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("wrong flight document accepted");}
Reject(j=>j["sourceNeutral"]!["commonFlight"]!["state"]=0);
Reject(j=>j["sourceNeutral"]!["commonFlight"]!["animations"]![0]!["durations"]![1]=3);
Reject(j=>j["sourceNeutral"]!["commonFlight"]!["movement"]!["yaccel"]=1);
Reject(j=>j["sourceNeutral"]!.AsObject().Remove("commonLanding"));
Reject(j=>j["sourceNeutral"]!["authoredJump"]!["target"]=51);
Reject(j=>j["sourceNeutral"]!["authoredJump"]!["velocity"]![0]=1);
Reject(j=>j["sourceNeutral"]!["authoredJump"]!["ticks"]=2);
Reject(j=>j["sourceNeutral"]!.AsObject().Remove("authoredJump"));
Check(preps==12&&prepTicks==42&&flights==12&&landings==12&&returns==12&&postCommands==12&&rejects==8&&checkpointRejects==3&&prepRejects==3,"incomplete flight coverage");
Console.WriteLine(JsonSerializer.Serialize(new {frames,restores,preps,prepTicks,flights,airTicks,landings,returns,postCommands,rejects,checkpointRejects,prepRejects}));
