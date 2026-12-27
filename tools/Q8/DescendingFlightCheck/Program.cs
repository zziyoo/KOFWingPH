using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
int frames=0,restores=0,flights=0,flightTicks=0,switches=0,missing=0,equalities=0,held=0,landings=0,returns=0,postCommands=0,rejects=0,cursorRejects=0,localCases=0,localRestores=0,restartFrames=0,restartRestores=0,restartFlights=0,restartSwitches=0;
foreach(var label in labels)
{
    var doc=JsonDocument.Parse(Read(label)).RootElement.GetProperty("sourceNeutral").GetProperty("commonFlight");
    var local=SourceCommonStateProgram.Parse(doc,true);
    foreach(int anim in new[]{41,42,43})
    foreach(float vy in new[]{-2.5f,-2f,-1.5f,0f,2f})
    {
        bool exists=label=="Amber"||anim!=42;
        var f=new SourceCommonFrame(4,anim,5,Bits(anim==41?0:anim==42?3:-2),Bits(vy),true,true,0);
        var tick=local.Execute(f);bool change=exists&&vy>-2;
        Check(tick.After.Animation==(change?anim+3:anim)&&tick.After.Fired==(change?2:0),"local descent boundary");
        Check(tick==local.Execute(JsonSerializer.Deserialize<SourceCommonFrame>(JsonSerializer.Serialize(f))),"local restore");
        localCases++;localRestores++;
        if(change)
        {
            var follow=tick.After with{Time=5,VelocityY=Bits(-10)};
            var next=local.Execute(follow);
            Check(next.After.Animation==anim+3&&next.After.Fired==2,"persistent descent reset");
            Check(next==local.Execute(JsonSerializer.Deserialize<SourceCommonFrame>(JsonSerializer.Serialize(follow))),"local fired restore");
            localCases++;localRestores++;
        }
    }
}
var gravity=FixedPoint.FromFraction(1,2);
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
for(int route=0;route<3;route++)
{
    int id=first^seat,duration=id==0?3:4;
    bool available=id==0||route!=1;
    int ascent=41+route,descent=ascent+3,descStart=-1,returned=-1,age=0;
    var normal=actors[id].Commands[0];
    InputBits forward=seat==0?InputBits.Right:InputBits.Left,back=seat==0?InputBits.Left:InputBits.Right;
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
    bool sawFlight=false,sawCommand=false;
    for(int t=0;t<72;t++)
    {
        var before=state.Fighter(seat);InputBits bits=0;
        if(t==1)bits=InputBits.Up|(route==1?forward:route==2?back:0);
        if(before.SourceNeutral?.State==52)bits=normal.RequiredButtons;
        if(returned>=0&&t==returned+2)bits=normal.RequiredButtons;
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"descent restore drift");frames++;restores++;
        var after=next.Fighter(seat);
        if(after.LogicState==FighterLogicState.Airborne)
        {
            var cur=after.SourceNeutral??throw new InvalidOperationException("flight lost owner");
            age++;flightTicks++;
            var sourceY=sawFlight?-before.VelocityY:FixedPoint.FromInt(id==0?-6:-5);
            if(!sawFlight){flights++;sawFlight=true;Check(before.SourceNeutral is {State:40} prep&&prep.Ticks==duration,"prep boundary");}
            else Check(after.PositionX==before.PositionX+before.VelocityX&&after.PositionY==before.PositionY+before.VelocityY&&after.VelocityY==before.VelocityY-gravity,"physics drift");
            Check(cur.Ticks==age&&cur.State==50,"flight clock");
            if(sourceY==FixedPoint.FromInt(-2)){equalities++;Check(cur.Animation==ascent,"strict threshold equality");}
            if(sourceY>FixedPoint.FromInt(-2)&&available&&descStart<0){descStart=age;switches++;}
            if(!available&&sourceY>FixedPoint.FromInt(-2))missing++;
            bool descended=descStart>=0;
            Check(cur.Animation==(descended?descent:ascent)&&cur.CommonDescentStartTick==(descended?descStart:(int?)null),"descent selection/receipt");
            int total=descended?(descent==44?3:4):3;
            int draw=Math.Min(descended?age-descStart:age-1,total-1);
            Check(cur.AnimationTick==draw&&cur.AirControlTick==draw+1,"desc stride/hold");
            if(descended&&draw==total-1)held++;
            if(first==0&&seat==0&&route==0&&age==descStart&&descended)
            {
                foreach(var bad in new[]{cur with{CommonDescentStartTick=null},cur with{CommonDescentStartTick=descStart-1},cur with{Animation=ascent}})
                {
                    try{Make().Step(new BattleState(next.Frame,[after with{SourceNeutral=bad},next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));}
                    catch(ArgumentException){cursorRejects++;continue;}
                    throw new InvalidOperationException("bad descent checkpoint accepted");
                }
            }
            if(first==0&&seat==0&&route==0&&descended&&age==descStart+4)
            {
                var bad=cur with{CommonDescentStartTick=descStart+1};
                try{Make().Step(new BattleState(next.Frame,[after with{SourceNeutral=bad},next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));throw new InvalidOperationException("forged saturated descent origin accepted");}
                catch(ArgumentException){cursorRejects++;}
            }
        }
        if(after.SourceNeutral?.State==52&&before.SourceNeutral?.State==50)
        {Check(after.SourceNeutral.CommonDescentStartTick is null,"landing retained receipt");landings++;}
        if(before.SourceNeutral?.State==52&&after.SourceNeutral?.State!=52)
        {Check(after.SourceNeutral is {State:0,Ticks:1,CommonDescentStartTick:null}&&after.MoveId==null,"landing return");returned=t;returns++;}
        if(!sawCommand&&after.MoveId!=null){Check(returned>0&&t==returned+2&&after.MoveId==normal.CommandId,"post-landing command");sawCommand=true;postCommands++;}
        state=next;
    }
    Check(sawFlight&&sawCommand&&(descStart>=0)==available,"incomplete descent host");
}
// Two uninterrupted jump/land cycles on each seat: the next State50
// must start with a fresh persistent controller and ascent AIR.
for(int seat=0;seat<2;seat++)
{
    BattleSimulation Make()=>new(new FightRoster(actors[0],actors[1]),new StageDefinition(-640,640,0,1));
    var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
    int starts=0,changes=0;
    for(int t=0;t<96;t++)
    {
        var before=state.Fighter(seat);InputBits bits=t is 1 or 48?InputBits.Up:0;
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"restart rollback drift");
        restartFrames++;restartRestores++;
        var after=next.Fighter(seat);
        if(before.SourceNeutral?.State!=50&&after.SourceNeutral is {State:50} enter)
        {Check(enter.Animation==41&&enter.Ticks==1&&enter.CommonDescentStartTick is null,"fresh flight retained old persistent state");starts++;restartFlights++;}
        if(before.SourceNeutral?.CommonDescentStartTick is null&&after.SourceNeutral?.CommonDescentStartTick is not null)
        {changes++;restartSwitches++;}
        state=next;
    }
    Check(starts==2&&changes==2,"second jump did not reset and switch");
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad descending definition accepted");}
Reject(j=>j["sourceNeutral"]!["commonHost"]="controlled-motion-common-run-v1");
Reject(j=>j["sourceNeutral"]!["commonFlight"]!["animations"]![3]!["action"]=47);
Reject(j=>j["sourceNeutral"]!["commonFlight"]!["animations"]![3]!["durations"]![1]=2);
Reject(j=>j["sourceNeutral"]!["commonFlight"]!["animations"]!.AsArray().RemoveAt(0));
Check(frames==864&&restores==frames&&flights==12&&switches==10&&equalities==12&&landings==12&&returns==12&&postCommands==12&&cursorRejects==4&&rejects==4&&missing>0&&held>0&&localCases==localRestores&&restartFrames==192&&restartRestores==192&&restartFlights==4&&restartSwitches==4,"incomplete descent matrix");
Console.WriteLine(JsonSerializer.Serialize(new{frames,restores,flights,flightTicks,switches,missing,equalities,held,landings,returns,postCommands,rejects,cursorRejects,localCases,localRestores,restartFrames,restartRestores,restartFlights,restartSwitches}));
