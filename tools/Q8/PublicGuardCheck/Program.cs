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
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
int frames=0,restores=0,entries=0,guardTicks=0,standingReturns=0,crouchingReturns=0,switches=0,threatTicks=0,positive=0,negative=0,geometry=0,held=0,rejects=0,cursorRejects=0,contactRejects=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
for(int variant=0;variant<5;variant++)
{
    int id=first^seat,attackerId=1-id;var model=SourceCommonGuardProgram.Parse(JsonDocument.Parse(Read(labels[id])).RootElement.GetProperty("sourceNeutral").GetProperty("commonGuard"));
    var attacker=actors[attackerId];int range=attackerId==0?160:140;
    int spacing=variant==3?range:variant==4?range+1:110;
    var back=seat==0?InputBits.Left:InputBits.Right;var normal=attacker.Commands[0].RequiredButtons;
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-spacing/2,Facing.Right),FighterState.Create(1,1000,spacing-spacing/2,Facing.Left)],BattleState.CurrentStateVersion);
    bool sawGuard=false,finished=false;
    for(int t=0;t<55;t++)
    {
        var before=state.Fighter(seat);var enemy=state.Fighter(1-seat);
        bool threat=GuardThreat.FromMove(before.PositionX,enemy,attacker);
        if(enemy.MoveId!=null)
        {
            // Test strict front interval against the real active move and owner range.
            int sign=enemy.Facing==Facing.Right?1:-1;
            foreach(int dx in new[]{-1,0,1,range-1,range,range+1})
            {
                Check(GuardThreat.FromMove(enemy.PositionX+FixedPoint.FromInt(sign*dx),enemy,attacker)==(dx>0&&dx<range),"strict guard geometry");geometry++;
            }
        }
        bool down=variant==1||variant==2&&t>=5;
        bool hold=t>=2&&!finished&&(variant!=2||t<8);
        InputBits bits=hold?(back|(down?InputBits.Down:0)):0;
        if(before.SourceNeutral?.CommonGuardCursor.HasValue==true&&down&&!hold)bits=InputBits.Down;
        if(threat)threatTicks++;
        bool expectedEntry=!sawGuard&&before.SourceNeutral is {State:0 or 11,Ticks:>0,CommonWalkVelocityBits:null}&&hold&&threat;
        SourceCommonGuardStep? expected=null;
        if(before.SourceNeutral?.CommonGuardCursor is {} old)expected=model.Step(old,hold,down,threat);
        else if(expectedEntry)expected=model.Step(model.Enter(before.LogicState==FighterLogicState.Crouching,true),hold,down,threat);
        InputBits attack=t==1?normal:0;
        var input=new FrameInput(t,seat==0?bits:attack,seat==1?bits:attack);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"guard rollback");frames++;restores++;
        var after=next.Fighter(seat);
        Check(after.Health==1000,"far guard hit");
        if(expected is {} e)
        {
            var root=after.SourceNeutral??throw new InvalidOperationException("missing guard owner");
            Check(after.PositionX==before.PositionX&&after.PositionY==FixedPoint.Zero,"guard moved");
            if(!sawGuard){sawGuard=true;entries++;}
            if(e.ReturnState.HasValue)
            {
                Check(root.State==e.ReturnState&&root.Ticks==1&&root.CommonGuardCursor is null,"actual neutral return");
                finished=true;if(root.State==0)standingReturns++;else crouchingReturns++;
            }
            else
            {
                Check(root.CommonGuardCursor==e.After&&root.State==e.After.State&&root.Animation==e.After.Animation,"guard source cursor");
                Check(after.LogicState==(e.After.Posture=="C"?FighterLogicState.Crouching:FighterLogicState.Standing),"guard posture");
                guardTicks++;
                if(e.FirstTransfer is 130 or 131)switches++;
                if(e.After.State is 130 or 131&&e.After.ControlTick==model.Duration(e.After.Animation))held++;
                if(first==0&&seat==0&&variant==0&&e.After.Time==2&&root.State==120)
                {
                    foreach(var bad in new[]{root with{CommonGuardCursor=null},root with{CommonGuardCursor=e.After with{ControlTick=0}}})
                    {
                        try{Make().Step(new BattleState(next.Frame,[after with{SourceNeutral=bad},next.Fighter(1)],next.StateVersion),FrameInput.Empty(next.Frame));}
                        catch(ArgumentException){cursorRejects++;continue;}
                        throw new InvalidOperationException("bad guard cursor accepted");
                    }
                }
            }
        }
        else Check(after.SourceNeutral?.CommonGuardCursor is null,"unexpected guard projection");
        state=next;
    }
    Check(variant<3?sawGuard&&finished:!sawGuard,"wrong guard route "+first+","+seat+","+variant);
    if(variant<3)positive++;else negative++;
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad guard definition accepted");}
Reject(j=>j["forwardGuardDistance"]!["numerator"]=159);
Reject(j=>j["sourceNeutral"]!["commonGuardDistance"]!["back"]=1);
Reject(j=>j["moves"]![0]!["guardThreatFrames"]=1);
Reject(j=>j["sourceNeutral"]!["commonGuard"]!["program"]!["bytecodeSha256"]="bad");
{
    var sim=new BattleSimulation(new FightRoster(actors[0],actors[1]),new StageDefinition(-640,640,0,1));
    var state=new BattleState(0,[FighterState.Create(0,1000,-20,Facing.Right),FighterState.Create(1,1000,20,Facing.Left)],BattleState.CurrentStateVersion);
    for(int t=0;t<40;t++)
    {
        var input=new FrameInput(t,t==1?actors[0].Commands[0].RequiredButtons:0,t>=2?InputBits.Right:0);
        try{state=sim.Step(state,input).State;}catch(ArgumentException e) when(e.Message.Contains("guard contact")){contactRejects++;break;}
    }
}
Console.WriteLine(JsonSerializer.Serialize(new{frames,restores,entries,guardTicks,standingReturns,crouchingReturns,switches,threatTicks,positive,negative,geometry,held,rejects,cursorRejects,contactRejects}));
Check(frames==1100&&restores==frames&&entries==12&&standingReturns+crouchingReturns==12&&positive==12&&negative==8&&rejects==4&&cursorRejects==2&&contactRejects==1&&held>0&&switches>0&&geometry>0,"incomplete guard host matrix");
