using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException(what); }
if (args.Length != 1) throw new ArgumentException("SetCheck <generated original archives>");
string Read(string id) => File.ReadAllText(Path.Combine(args[0], id, "out", "fighter.json"));
var labels = new[] { "Amber", "Slate" };
var actors = labels.Select(id => FighterDataLoader.LoadDocument(Read(id), id).Definition).ToArray();
InputBits[] firstButtons = [InputBits.LightPunch, InputBits.HeavyKick];
int[] firstStates = [310,817], damages = [13,19];
int starts=0, returns=0, restores=0, hits=0, rejected=0, frames=0;
for (int first=0; first<2; first++)
for (int seat=0; seat<2; seat++)
foreach (bool near in new[] { false,true })
{
    BattleSimulation Make()=> new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make(); int id=first^seat;
    var state=new BattleState(0,[FighterState.Create(0,1000,near?-20:-160,Facing.Right),FighterState.Create(1,1000,near?20:160,Facing.Left)],BattleState.CurrentStateVersion);
    int stage=0, lastReturn=-1; bool firedAlternate=false; string? previous=null;
    for (int t=0; t<60; t++)
    {
        var before=state.Fighter(seat);
        var bits=t==1? firstButtons[id]|InputBits.HeavyPunch:t==3?firstButtons[id]:
            stage==1 && before.MoveId!=null? InputBits.HeavyPunch:
            stage==2 && t==lastReturn+2? InputBits.HeavyPunch:InputBits.None;
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"restore drift");
        frames++;restores++;
        var after=next.Fighter(seat);
        if(after.MoveId!=null && previous==null)
        {
            int intended=stage==0?firstStates[id]:firstStates[id]+11;
            Check((stage==0&&t==3||stage==2&&t==lastReturn+2)&&after.MoveId==labels[id]+"State"+intended,"wrong input or buffered entry");
            starts++; firedAlternate|=stage==2;stage++;
        }
        if(previous!=null&&after.MoveId==null)
        {
            Check(after.SourceNeutral is {State:0,Ticks:1},"missing owned common return");
            returns++;stage++;lastReturn=t;
        }
        int delta=state.Fighter(1-seat).Health-next.Fighter(1-seat).Health;
        if (delta>0){Check(near&&delta==(stage==1?damages[id]:damages[id]+7),"wrong move damage");hits++;}
        previous=after.MoveId;state=next;
    }
    Check(stage==4&&firedAlternate,"second move never executed");
}
void Reject(Action<JsonNode> edit)
{
    var j=JsonNode.Parse(Read("Amber"))!;edit(j);
    try{FighterDataLoader.LoadDocument(j.ToJsonString(),"invalid");}
    catch(FighterDataException){rejected++;return;}
    throw new InvalidOperationException("invalid set admitted");
}
Reject(j=>j["sourceNeutral"]!["commonEntries"]![1]!["button"]="LightPunch");
Reject(j=>j["sourceNeutral"]!["commonEntries"]![1]!["state"]=310);
Reject(j=>j["sourceNeutral"]!["commonEntries"]![1]!["state"]=555);
Reject(j=>j["sourceNeutral"]!["commonEntries"]![1]!["button"]="LightKick");
Reject(j=>j["moves"]!.AsArray().RemoveAt(1));
Reject(j=>j["commands"]!.AsArray().RemoveAt(1));
Reject(j=>j["moves"]![1]!["sourceProgram"]!["rootNeutralReturn"]=1);
Reject(j=>j["sourceNeutral"]!["commonHost"]="controlled-standing-v1");
Check(starts==16&&returns==16&&hits==8&&rejected==8,"missing coverage");
int fourFrames=0,fourRestores=0,fourStarts=0,fourReturns=0,fourHits=0;
var fourActors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id+"Four"),id).Definition).ToArray();
InputBits[][] fourButtons=[[InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick],
                            [InputBits.HeavyKick,InputBits.HeavyPunch,InputBits.LightPunch,InputBits.LightKick]];
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
foreach(bool near in new[]{false,true})
{
    BattleSimulation Make()=>new(new FightRoster(fourActors[first],fourActors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();int id=first^seat, cursor=0, started=-1, returned=-1;
    var state=new BattleState(0,[FighterState.Create(0,1000,near?-20:-160,Facing.Right),FighterState.Create(1,1000,near?20:160,Facing.Left)],BattleState.CurrentStateVersion);
    string? previous=null;
    for(int t=0;t<100;t++)
    {
        var bits=t==1?fourButtons[id][0]|fourButtons[id][1]:previous!=null&&cursor<3?fourButtons[id][cursor+1]:
            previous==null&&cursor<4&&(t==3||t==returned+2&&returned>=0)?fourButtons[id][cursor]:InputBits.None;
        var input=new FrameInput(t,seat==0?bits:0,seat==1?bits:0);
        var next=sim.Step(state,input).State;
        var replay=Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
        Check(BattleCheckpoint.Write(next).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay)),"four restore drift");
        fourFrames++;fourRestores++;
        var after=next.Fighter(seat);
        if(after.MoveId!=null&&previous==null)
        {
            Check(cursor<4&&(t==3||t==returned+2)&&after.MoveId==labels[id]+"State"+(firstStates[id]+11*cursor),"four input ownership");
            started=cursor;fourStarts++;
        }
        int delta=state.Fighter(1-seat).Health-next.Fighter(1-seat).Health;
        if(delta>0){Check(near&&started>=0&&delta==damages[id]+7*started,"four damage drift");fourHits++;}
        if(previous!=null&&after.MoveId==null)
        {
            Check(after.SourceNeutral is {State:0,Ticks:1},"four lost root return");
            cursor++;returned=t;fourReturns++;
        }
        previous=after.MoveId;state=next;
    }
    Check(cursor==4,"all four moves must execute");
}
Check(fourStarts==32&&fourReturns==32&&fourHits==16,"incomplete four coverage");
Console.WriteLine(JsonSerializer.Serialize(new {frames,restores,starts,returns,hits,rejected,fourFrames,fourRestores,fourStarts,fourReturns,fourHits}));
