using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
if(args.Length!=1)throw new ArgumentException("Pass the isolated generated VarRangeSet directory.");
void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
var fighter=FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(args[0],"fighter.json")),"owned range fixture").Definition;
var roster=new FightRoster(fighter,fighter);
var doc=new SourceObjectPlanDocument(fighter,File.ReadAllText(Path.Combine(args[0],"source-object-plan.json")),"owned range graph");
var plan=SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster);
// Remove only the writer from a copy, retaining the inherited schema, sibling definition,
// valid root high-slot proof and valid opposite seat. None may certify the missing claimant.
var unowned=JsonNode.Parse(File.ReadAllText(Path.Combine(args[0],"source-object-plan.json")))!;
var owner=unowned["definitions"]!.AsArray().Single(x=>(int)x!["program"]!["state"]! ==701)!;
var rows=owner["program"]!["controllers"]!.AsArray();
foreach(var row in rows.Where(r=>(string?)r!["kind"]=="varrangeset" && r["values"]!["fvalue"] is not null).ToArray())
    rows.Remove(row);
var invalidDoc=new SourceObjectPlanDocument(fighter,unowned.ToJsonString(),"missing per-owner high bank");
bool rejected=false;try{SourceObjectPlanLoader.Load(doc,invalidDoc);}catch(Exception ex) when(ex.ToString().Contains("Unowned or ambiguous range slot")){rejected=true;}
Check(rejected,"unowned float slots admitted by another owner or seat");
int resumed=0,cases=0,rootTicks=0,objectTicks=0,inherited=0;
foreach(int seats in new[]{1,2,3})foreach(bool flip in new[]{false,true}){
 var stage=new StageDefinition(-640,640,0,1);
 var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,rules=>new(0,[
    FighterState.Create(0,1000,flip?300:-300,flip?Facing.Left:Facing.Right),
    FighterState.Create(1,1000,flip?-300:300,flip?Facing.Right:Facing.Left)],30,roundTimerRemainingFrames:rules.RoundTimerFrames),
    stageFactory:_=>stage,sourceObjectsForRoster:_=>plan);match.StartMatch();
 for(int round=1;round<=2;round++){
    if(round==2)match.StartNextRound();
    var sim=new BattleSimulation(roster,stage,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,winnerRoundNumber:round);
    BattleState? replay=null;int firstRoot=rootTicks,firstActor=objectTicks;
    for(int tick=0;tick<360 && match.State.IsRoundLive;tick++){
        var state=match.CurrentBattleState!;
        var input=new FrameInput(state.Frame,tick==0 && (seats&1)!=0?InputBits.LightPunch:0,tick==0 && (seats&2)!=0?InputBits.LightPunch:0);
        match.StepExact(1,_=>input);state=match.CurrentBattleState!;
        if(replay is not null){replay=sim.Step(replay,input).State;Check(BattleCheckpoint.Write(state).SequenceEqual(BattleCheckpoint.Write(replay)),"mid-state actor bank diverged");resumed++;}
        if(tick==3){replay=BattleCheckpoint.Read(BattleCheckpoint.Write(state));Check(replay.Fighters.Any(f=>f.SourceAction?.RangeTeamAge==round-1),"missing round-age witness");}
        for(int seat=0;seat<2;seat++)if((seats&(1<<seat))!=0 && tick<5){
            var v=state.Fighter(seat).SourceAction!.Variables;Check(v.Count==120 && v["var(8)"]==15 && v["var(9)"]==13 && v["fvar(8)"]==5 &&
                v["var(59)"]==(round==1?0:93) && v["fvar(59)"]==(round==1?0:73),"root typed range, order or team age differs");rootTicks++;}
        foreach(var obj in state.SourceObjects?.Instances??[])if(obj.StateNumber!=701){
             Check(obj.Execution.Variables["fvar(59)"]==17,"proven high float slot lost at helper state change");inherited++;}
        foreach(var obj in state.SourceObjects?.Instances??[])if(obj.StateNumber==701 && obj.StateTicks>0){
            var v=obj.Execution.Variables;Check(v["var(2)"]==21 && v["var(3)"]==21 && v["fvar(2)"]==-9 && v["fvar(3)"]==-9,"independent helper range differs");objectTicks++;}
    }
    Check(rootTicks>firstRoot && objectTicks>firstActor,"missing actual controller execution");cases++;
 }
}
Check(inherited>0,"no different helper state witnessed");
Console.WriteLine($"{inherited} cross-state inherited high-slot observations; {cases} two-round/seat/mirror source runs, {rootTicks} own-root observations, {objectTicks} helper observations, {resumed} restored frames; actual MatchSession.");
