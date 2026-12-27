using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
int[] baseStates=[310,817];
int steps=0,restores=0,motions=0,hits=0,recognitions=0,negative=0,rejects=0,lockedAttempts=0,missingHistory=0,walkFallbacks=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
for(int kind=0;kind<2;kind++)
{
    int id=first^seat;
    var actor=actors[id];
    var target=labels[id]+"State"+(baseStates[id]+11*(kind+1));
    var command=actor.Commands.Single(c=>c.CommandId==target);
    var normal=actor.Commands.Single(c=>c.CommandId==labels[id]+"State"+baseStates[id]);
    var facing=seat==0?Facing.Right:Facing.Left;
    var end=(seat==0)==(kind==0)?InputBits.Right:InputBits.Left;
    var opposite=end==InputBits.Right?InputBits.Left:InputBits.Right;
    foreach(int variant in Enumerable.Range(0,6))
    {
        var h=RecognitionState.Empty;
        for(int t=0;t<18;t++)
        {
            InputBits raw=t==0?InputBits.Down:t==(variant==1?15:1)?InputBits.Down|(variant==2?opposite:end):
                t==(variant==1?16:2)?(variant==3?opposite:end)|(variant==4?normal.RequiredButtons:command.RequiredButtons)|(variant==5?normal.RequiredButtons:0):0;
            if(variant==1&&t>0&&t<15)raw=InputBits.Down;
            h=h.Advance(raw,facing,t,seat,[command]);
            bool expected=variant==0&&t==2;
            Check((h.Last?.CommandId==target&&h.Last.RecognizedFrame==t)==expected,"motion recognition mismatch "+variant+" "+t);
            if(expected)recognitions++;
        }
        if(variant>0)negative++;
    }
    foreach(bool near in new[]{false,true})
    foreach(int hostCase in near?new[]{0}:new[]{0,1,2})
    {
        BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
        var sim=Make();int dist=near?20:160;
        var state=new BattleState(0,[FighterState.Create(0,1000,-dist,Facing.Right),FighterState.Create(1,1000,dist,Facing.Left)],BattleState.CurrentStateVersion);
        int completed=0,starts=0;bool finalInput=false;
        var normalMove=actor.Moves.Single(m=>m.MoveId==normal.CommandId);
        for(int t=0;t<80;t++)
        {
            var before=state.Fighter(seat);
            InputBits bits=0;
            if(t==1)bits=normal.RequiredButtons;
            else if(completed==0&&before.MoveId==normal.CommandId&&before.HitstopRemainingFrames==0)
            {
                if(hostCase==2&&before.MoveElapsedFrames==normalMove.TotalFrames-3)bits=InputBits.Down;
                if(before.MoveElapsedFrames==normalMove.TotalFrames-2)bits=hostCase==1?0:hostCase==2?InputBits.Down|end:InputBits.Down;
                if(before.MoveElapsedFrames==normalMove.TotalFrames-1)
                {
                    bits=hostCase==2?end|command.RequiredButtons:InputBits.Down|end;
                    if(hostCase==2)
                    {
                        var probe=before.RecognitionState.Advance(bits,before.Facing,t,seat,actor.Commands,sourceHistory:true);
                        Check(probe.Buffer.Any(b=>b.Match.CommandId==target&&b.Match.RecognizedFrame==t),"locked motion not actually recognized");
                        lockedAttempts++;
                    }
                }
            }
            else if(!finalInput&&completed==1&&starts==1&&before.SourceNeutral is {State:0,Ticks:1})
            {
                bits=end|command.RequiredButtons;finalInput=true;
                if(hostCase==1)missingHistory++;
            }
            var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
            var next=sim.Step(state,input).State;
            var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
            Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"motion restore drift");
            steps++;restores++;
            var after=next.Fighter(seat);
            if(before.MoveId==null&&after.MoveId!=null)
            { Check(after.MoveId==(starts==0?normal.CommandId:target),"incorrect command "+after.MoveId);starts++;if(starts==2)motions++; }
            if(before.MoveId!=null&&after.MoveId==null)completed++;
            if(state.Fighter(1-seat).Health>next.Fighter(1-seat).Health)hits++;
            if(hostCase!=0&&after.SourceNeutral?.State==20&&before.SourceNeutral?.State!=20)walkFallbacks++;
            state=next;
        }
        Check(starts==(hostCase==0?2:1)&&completed==starts,"missing actual source motion "+first+" "+seat+" "+kind+" "+starts+"/"+completed);
    }
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad motion definition accepted");}
Reject(j=>j["sourceNeutral"]!["commonEntries"]![1]!["time"]=13);
Reject(j=>j["commands"]![1]!["maxSequenceFrames"]=13);
Reject(j=>j["commands"]![1]!["directions"]![1]="DownBack");
Reject(j=>j["commands"]![1]!["buttonToleranceFrames"]=1);
Reject(j=>j["commands"]![1]!["priority"]=1);
Reject(j=>j["commands"]![1]!["bufferLifetimeFrames"]=1);
Check(steps==2560&&restores==steps&&motions==16&&hits==16&&recognitions==8&&negative==40&&rejects==6&&lockedAttempts==8&&missingHistory==8&&walkFallbacks==16,"incomplete host matrix");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,motions,hits,recognitions,negative,rejects,lockedAttempts,missingHistory,walkFallbacks}));
