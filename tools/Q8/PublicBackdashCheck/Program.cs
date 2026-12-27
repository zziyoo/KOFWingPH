using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
int frames=0,restores=0,entries=0,air=0,land=0,landTicks=0,returns=0,stops=0,dust=0,over=0,locked=0,attacks=0,negatives=0,rejects=0,cursorRejects=0,stageRejects=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
for(int variant=0;variant<4;variant++)
{
    int id=first^seat,sign=seat==0?1:-1;
    var model=SourceCommonBackdashProgram.Parse(JsonDocument.Parse(Read(labels[id])).RootElement.GetProperty("sourceNeutral").GetProperty("commonBackdash"));
    InputBits back=seat==0?InputBits.Left:InputBits.Right,forward=seat==0?InputBits.Right:InputBits.Left;
    InputBits normal=actors[id].Commands[0].RequiredButtons;
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-130,Facing.Right),FighterState.Create(1,1000,130,Facing.Left)],BattleState.CurrentStateVersion);
    bool entered=false,done=false,attackSent=false;int second=-1;
    for(int t=0;t<84;t++)
    {
        var before=state.Fighter(seat);InputBits bits=0;
        if(t==1)bits=back;
        else if(variant==2&&t>1&&t<5)bits=back;
        else if(variant==1&&t==4)bits=forward;
        else if(!entered&&second<0&&t>=4&&before.SourceNeutral is {State:0,CommonWalkVelocityBits:null}&&
            (variant==0||variant==1&&t>4||variant==3&&t>=20))
        {bits=back;second=t;}
        bool active=before.SourceNeutral?.CommonBackdashCursor.HasValue==true;
        if(active&&t%2==0){bits=normal;locked++;}
        if(done&&!attackSent){bits=normal;attackSent=true;}
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"BB rollback");frames++;restores++;
        var after=next.Fighter(seat);
        if(active||after.SourceNeutral?.CommonBackdashCursor.HasValue==true)
        {
            Check(variant==0&&!done&&after.MoveId==null,"unproved BB action");
            var prev=before.SourceNeutral?.CommonBackdashCursor??model.Enter();
            var expected=model.Step(prev,Bits(1));var bb=expected.After;
            if(!entered){Check(second==t&&bb.State==105&&bb.Time==1,"actual second press");entered=true;entries++;}
            Check((after.PositionX-before.PositionX).ToDouble()*sign==BitConverter.UInt32BitsToSingle(expected.LocalDisplacementX),"BB X position");
            Check(after.PositionY.ToDouble()==Math.Max(0,-BitConverter.UInt32BitsToSingle(bb.PositionY)),"BB Y projection");
            Check(after.VelocityX==FixedPoint.Zero&&after.VelocityY==FixedPoint.Zero,"double host velocity");
            var cur=after.SourceNeutral??throw new InvalidOperationException("BB owner lost");
            Check(cur.State==bb.State&&cur.Ticks==bb.Time&&cur.Animation==bb.Animation&&cur.CommonBackdashDust==expected.Dust,"BB source and dust receipt");
            if(cur.CommonBackdashCursor.HasValue)Check(cur.CommonBackdashCursor==bb,"source cursor drift");
            else{Check(bb.State==0&&bb.VelocityX==0&&bb.Time>1,"premature release");done=true;}
            if(bb.State==105){Check(after.LogicState==FighterLogicState.BackDash,"105 host posture");air++;if(BitConverter.UInt32BitsToSingle(bb.PositionY)>0){Check(after.PositionY==FixedPoint.Zero,"overshoot clamp");over++;}}
            if(bb.State==106){Check(after.LogicState==FighterLogicState.BackDashLanding&&after.StunRemainingFrames==8-bb.Time,"106 host lock");landTicks++;}
            if(bb.State==0){Check(after.LogicState==FighterLogicState.Standing,"0 host posture");if(!expected.Entered0)stops++;}
            if(expected.Entered106)land++;
            if(expected.Entered0)returns++;
            if(expected.Dust.HasValue)
            {
                dust++;
                if(first==0&&seat==0)
                {
                    try{Make().Step(new BattleState(next.Frame,[after with{SourceNeutral=cur with{CommonBackdashDust=null}},next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));}
                    catch(ArgumentException){cursorRejects++;}
                    Check(cursorRejects==4,"missing dust receipt accepted");
                }
            }
            if(first==0&&seat==0&&bb.State==105&&bb.Time==2)
            {
                foreach(var bad in new[]{cur with{CommonBackdashCursor=null},cur with{CommonBackdashCursor=bb with{PositionY=0}},cur with{CommonBackdashDust=new SourceCommonDustRequest(106,2,0,0,1)}})
                {
                    try{Make().Step(new BattleState(next.Frame,[after with{SourceNeutral=bad},next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));}
                    catch(ArgumentException){cursorRejects++;continue;}
                    throw new InvalidOperationException("tampered BB accepted");
                }
            }
        }
        if(before.MoveId==null&&after.MoveId!=null){Check(done&&attackSent,"locked BB attack");attacks++;}
        state=next;
    }
    Check(variant==0?entered&&done&&attackSent:!entered,"missing BB route "+first+","+seat+","+variant);
    if(variant!=0){Check(second>=0||variant==2,"negative trace lacked second edge");negatives++;}
}
// Near an unproved stage clamp, source movement must stop rather
// than silently rewrite its native displacement.
{
    var sim=new BattleSimulation(new FightRoster(actors[0],actors[1]),new StageDefinition(-640,640,0,1));
    var state=new BattleState(0,[FighterState.Create(0,1000,-630,Facing.Right),FighterState.Create(1,1000,130,Facing.Left)],BattleState.CurrentStateVersion);
    bool sent=false;
    for(int t=0;t<40;t++)
    {
        InputBits bits=t==1?InputBits.Left:0;
        if(t>=4&&!sent&&state.Fighter(0).SourceNeutral is {State:0,CommonWalkVelocityBits:null})
        {bits=InputBits.Left;sent=true;}
        try{state=sim.Step(state,new FrameInput(t,bits,0)).State;}
        catch(ArgumentException e) when(e.Message.Contains("backdash stage clamp")){stageRejects++;break;}
    }
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad BB definition accepted");}
Reject(j=>j["sourceNeutral"]!["commonBackdashEntry"]!["time"]=13);
Reject(j=>j["sourceNeutral"]!["commonBackdashEntry"]!["directions"]![1]="Forward");
Reject(j=>j["sourceNeutral"]!["commonBackdash"]!["program"]!["constants"]!["velocity.run.back.x"]=Bits(-6.1f));
Reject(j=>j["sourceNeutral"]!["commonBackdash"]!["standingProgram"]!["movement"]!["stand.friction"]=Bits(.5f));
Check(frames==1344&&restores==frames&&entries==4&&land==4&&returns==4&&dust==4&&attacks==4&&negatives==12&&rejects==4&&cursorRejects==4&&stageRejects==1&&over>0&&locked>0,"incomplete BB matrix");
Console.WriteLine(JsonSerializer.Serialize(new{frames,restores,entries,air,land,landTicks,returns,stops,dust,over,locked,attacks,negatives,rejects,cursorRejects,stageRejects}));
