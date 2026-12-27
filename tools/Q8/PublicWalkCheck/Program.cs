using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
if(args.Length!=1)throw new ArgumentException("PublicWalkCheck <fixtures>");
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
int frames=0,restores=0,walkTicks=0,walkRoutes=0,stopTicks=0,driftCases=0,reversals=0,loops=0,commands=0,returns=0,rejects=0,checkpointRejects=0;
uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
foreach(int route in new[]{0,1,2,3})
{
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();int id=first^seat;
    float forward=id==0?3:2.5f,back=id==0?-2.5f:-1.5f,friction=id==0?.75f:.5f,velocity=0;
    var state=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
    InputBits fwd=seat==0?InputBits.Right:InputBits.Left,bwd=seat==0?InputBits.Left:InputBits.Right;
    InputBits button=id==0?InputBits.LightPunch:InputBits.HeavyKick;
    int anim=-1,clock=-1,stopTime=0,stopped=-1;bool drift=false,sawCommand=false;
    for(int t=0;t<50;t++)
    {
        var before=state.Fighter(seat);
        bool walking=t is >=1 and <=12;
        bool goForward=route==0||route==2&&t<=8||route==3&&t>8;
        InputBits bits=walking?(goForward?fwd:bwd):stopped>=0&&t==stopped+2?button:0;
        if(t is 6 or 13)bits|=button; // walk and stop cannot steal a command.
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"public walk restore drift");frames++;restores++;
        var after=next.Fighter(seat);
        if(walking)
        {
            velocity=goForward?forward:back;
            int target=goForward?20:21,duration=target==20?(id==0?5:6):(id==0?6:5);
            if(anim!=target){if(anim>=0)reversals++;anim=target;clock=0;}
            else{clock++;if(clock==duration){clock=1;loops++;}}
            var expected=SourceFloat32.Project(Bits(seat==0?velocity:-velocity));
            Check(after.PositionX==before.PositionX+expected&&after.PositionY==FixedPoint.Zero&&after.MoveId is null,"source walk step");
            velocity*=friction;if(Math.Abs(velocity)<1)velocity=0;
            Check(after.SourceNeutral is {State:20} s&&s.Animation==anim&&s.AnimationTick==clock&&s.CommonWalkVelocityBits==Bits(velocity)&&
                after.VelocityX==FixedPoint.Zero,"walk source cursor/velocity");
            walkTicks++;if(t==1)walkRoutes++;
            if(first==0&&seat==0&&route==0&&t==2)
            {
                var s0=after.SourceNeutral!;
                foreach(var bad in new[]{s0 with{CommonWalkVelocityBits=null},s0 with{CommonWalkVelocityBits=0x7f800000u},s0 with{CommonWalkVelocityBits=Bits(2)},s0 with{Animation=40}})
                {
                    try{Make().Step(new BattleState(next.Frame,[after with{SourceNeutral=bad},next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));}
                    catch(ArgumentException){checkpointRejects++;continue;}
                    throw new InvalidOperationException("bad walk checkpoint admitted");
                }
            }
        }
        else if(t>=13&&stopped<0)
        {
            if(stopTime==4||Math.Abs(velocity)<2)velocity=0;
            var step=SourceFloat32.Project(Bits(seat==0?velocity:-velocity));
            Check(after.PositionX==before.PositionX+step&&after.MoveId is null,"residual stand displacement");
            if(velocity!=0)drift=true;
            velocity*=friction;if(Math.Abs(velocity)<1)velocity=0;
            Check(after.SourceNeutral is {State:0} stop&&stop.CommonWalkVelocityBits==(velocity==0?(uint?)null:Bits(velocity)),"stand stop cursor");
            stopTicks++;stopTime++;
            if(velocity==0){stopped=t;if(drift)driftCases++;}
        }
        if(before.MoveId==null&&after.MoveId!=null)
        {Check(t==stopped+2,"walk stop stole entry");commands++;sawCommand=true;}
        if(before.MoveId!=null&&after.MoveId==null){Check(after.SourceNeutral is {State:0,Ticks:1},"command did not return");returns++;}
        state=next;
    }
    Check(stopped>=13&&sawCommand,"missing walk-stop-command chain");
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad public walk definition accepted");}
Reject(j=>j["sourceNeutral"]!.AsObject().Remove("commonWalk"));
Reject(j=>j["sourceNeutral"]!["commonWalk"]!["constants"]!["movement.stand.friction"]=BitConverter.SingleToUInt32Bits(.82f));
Reject(j=>j["sourceNeutral"]!["commonWalk"]!["animations"]![2]!["loopStart"]=0);
Reject(j=>j["sourceNeutral"]!["commonWalk"]!["constants"]!["velocity.walk.fwd.x"]=1);
Check(frames==800&&restores==800&&walkRoutes==16&&walkTicks==192&&commands==16&&returns==16&&driftCases>0&&reversals==8&&loops>0&&rejects==4&&checkpointRejects==4,"incomplete public walk coverage");
Console.WriteLine(JsonSerializer.Serialize(new{frames,restores,walkTicks,walkRoutes,stopTicks,driftCases,reversals,loops,commands,returns,rejects,checkpointRejects}));
