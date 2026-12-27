using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
int frames=0,restores=0,runs=0,runTicks=0,exits=0,stops=0,loops=0,locked=0,negatives=0,attacks=0,rejects=0,cursorRejects=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
for(int variant=0;variant<4;variant++)
{
    int id=first^seat;float speed=id==0?6:4.5f,friction=id==0?.75f:.5f;
    int total=id==0?5:6,sign=seat==0?1:-1;
    InputBits forward=seat==0?InputBits.Right:InputBits.Left;
    InputBits normal=actors[id].Commands[0].RequiredButtons;
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-180,Facing.Right),FighterState.Create(1,1000,180,Facing.Left)],BattleState.CurrentStateVersion);
    bool entered=false,released=false,done=false,attackSent=false;int second=-1;float vx=0;
    for(int t=0;t<78;t++)
    {
        var before=state.Fighter(seat);InputBits bits=0;
        if(t==1)bits=forward;
        else if(variant==2&&t<5&&t>1)bits=forward; // no second edge (held F)
        else if(variant==1&&t==4)bits=seat==0?InputBits.Left:InputBits.Right;
        else if(!entered&&second<0&&t>=4&&before.SourceNeutral is {State:0,CommonWalkVelocityBits:null}&&
            (variant==0||variant==1&&t>4||variant==3&&t>=20))
        {bits=forward;second=t;}
        if(entered&&!released)
        {
            if(before.SourceNeutral?.Ticks<11){bits=forward;if(t%2==0){bits|=normal;locked++;}}
            else bits=0;
        }
        if(released&&before.SourceNeutral is {State:0,CommonRunVelocityBits:null}&&!attackSent)
        {bits=normal;attackSent=true;}
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"run checkpoint drift");
        frames++;restores++;
        var after=next.Fighter(seat);
        if(after.SourceNeutral is {State:100} r)
        {
            Check(variant==0&&!released&&after.MoveId==null,"unexpected run");
            if(!entered){entered=true;runs++;Check(r.Ticks==1,"run entry clock");}
            double delta=(after.PositionX-before.PositionX).ToDouble()*sign;
            Check(delta==speed,"run position "+delta+" vs "+speed);
            vx=speed*friction;if(vx<1)vx=0;
            Check(r.CommonRunVelocityBits==Bits(vx)&&r.Animation==100,"run velocity/animation");
            int draw=r.Ticks-1<total?r.Ticks-1:1+(r.Ticks-1-total)%(total-1);
            Check(r.AnimationTick==draw&&r.AirControlTick==draw+1,"run AIR loop clock");
            if(draw==1&&r.Ticks>total)loops++;
            runTicks++;
            if(first==0&&seat==0&&r.Ticks==2)
            {
                foreach(var bad in new[]{r with{CommonRunVelocityBits=null},r with{CommonRunVelocityBits=Bits(speed)},r with{Animation=0}})
                {
                    try{Make().Step(new BattleState(next.Frame,[after with{SourceNeutral=bad},next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));}
                    catch(ArgumentException){cursorRejects++;continue;}
                    throw new InvalidOperationException("bad run cursor accepted");
                }
            }
        }
        else if(before.SourceNeutral?.State==100)
        {
            Check(after.SourceNeutral is {State:0,Ticks:1,Animation:0,AnimationTick:0}&&after.MoveId==null,"same tick source0");
            Check((after.PositionX-before.PositionX).ToDouble()*sign==speed,"release must use freshly set speed");
            Check(after.SourceNeutral!.CommonRunVelocityBits==Bits(vx),"release friction");
            released=true;exits++;
        }
        else if(before.SourceNeutral?.CommonRunVelocityBits.HasValue==true)
        {
            if(before.SourceNeutral.Ticks==4||vx<2)vx=0;
            Check((after.PositionX-before.PositionX).ToDouble()*sign==vx,"residual stop displacement");
            vx*=friction;if(vx<1)vx=0;
            Check(after.SourceNeutral?.CommonRunVelocityBits==(vx==0?(uint?)null:Bits(vx)),"residual stop speed");
            stops++;if(vx==0)done=true;
        }
        if(after.MoveId!=null&&before.MoveId==null){Check(attackSent&&done,"locked attack leaked");attacks++;}
        state=next;
    }
    Check(variant==0?entered&&released&&done&&attackSent:!entered,"run matrix failed "+first+","+seat+","+variant);
    if(variant!=0){Check(second>=0||variant==2,"negative did not attempt second edge");negatives++;}
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad run definition accepted");}
Reject(j=>j["sourceNeutral"]!["commonRunEntry"]!["time"]=0);
Reject(j=>j["sourceNeutral"]!["commonRunEntry"]!["time"]=13);
Reject(j=>j["sourceNeutral"]!["commonRunEntry"]!["directions"]![1]="Back");
Reject(j=>j["sourceNeutral"]!["commonRun"]!["standingProgram"]!["movement"]!["stand.friction"]=Bits(.5f));
Reject(j=>j["sourceNeutral"]!["commonRun"]!["program"]!["constants"]!["velocity.run.fwd.x"]=Bits(6.1f));
Check(frames==16*78&&restores==frames&&runs==4&&exits==4&&attacks==4&&negatives==12&&rejects==5&&cursorRejects==3,"incomplete run matrix");
Console.WriteLine(JsonSerializer.Serialize(new{frames,restores,runs,runTicks,exits,stops,loops,locked,negatives,attacks,rejects,cursorRejects}));
