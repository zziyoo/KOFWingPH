using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

bool full=args.Length==2 && args[1]=="--full-combat";
if(args.Length!=1 && !full && !(args.Length==2 && args[1] is "--contact-qualification" or "--own-hitstop-qualification"))throw new ArgumentException("Pass the generated original runtime directory.");
string At(string leaf)=>Path.Combine(args[0],leaf);
var fighter=FighterDataLoader.LoadDocument(File.ReadAllText(At("fighter.json")),"original runtime").Definition;
var roster=new FightRoster(fighter,fighter);
var doc=new SourceObjectPlanDocument(fighter,File.ReadAllText(At("source-object-plan.json")),"original runtime");
var plan=SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster);
if(args.Length==2 && args[1]=="--contact-qualification"){FilterCombat.Run(args[0],roster,plan);return;}
if(args.Length==2 && args[1]=="--own-hitstop-qualification"){FilterCombat.RunOwnHitstop(args[0],roster,plan);return;}
var cases=new List<object>();var executedObjects=new HashSet<int>();var rootPoses=new HashSet<int>();
foreach(int winner in new[]{0,1})foreach(string scenario in new[]{"hold","edge","idle","idle-late"})Run(winner,scenario);
if(full){
    executedObjects.UnionWith(FullCombatCases.Run(args[0],roster,plan));
    using var raw=JsonDocument.Parse(doc.Json);
    var expected=raw.RootElement.GetProperty("definitions").EnumerateArray().SelectMany(d=>new[]{d.GetProperty("program").GetProperty("state").GetInt32()}.Concat(
        d.TryGetProperty("states",out var states)?states.EnumerateArray().Select(s=>s.GetProperty("program").GetProperty("state").GetInt32()):[])).ToHashSet();
    Check(executedObjects.SetEquals(expected),"a linked object state was never actually executed in this full configuration");
    Check(rootPoses.SetEquals(raw.RootElement.GetProperty("winnerRootBranches").EnumerateArray().Select(r=>r.GetProperty("sourceState").GetInt32())),"a linked winner root pose was never executed");
}
File.WriteAllText(At("runtime-execution.json"),JsonSerializer.Serialize(new{cases,executedObjects=executedObjects.Order().ToArray(),rootPoses=rootPoses.Order().ToArray()},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine("8/8 actual cross-phase source chains, same helper identity, creator-owned effects, parent writes, sound events and byte-exact restore.");
void Check(bool ok,string message){if(!ok)throw new Exception(message);}
void Run(int winner,string scenario)
{
    int scores=0;
    var match=new MatchSession(new(),(_,_)=>roster,_=>new BattleState(0,[
        FighterState.Create(0,100,-24,Facing.Right) with{Health=winner==0?100:8},
        FighterState.Create(1,100,24,Facing.Left) with{Health=winner==1?100:8}],30),
        roundEndOutro:true,sourceObjectsForRoster:_=>plan,eventsCommitted:e=>{if(e.RoundEvent.Type==BattleEventType.RoundEnded)scores++;});
    match.StartMatch();var simulation=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
    BattleState? restored=null;var beforeIds=new Dictionary<int,int>();var effectIds=new HashSet<int>();
    var objectStates=new HashSet<int>();string? selected=null;
    int verdict=-1,release=-1,retired=-1,admitted=-1,exact=0,signals=0;
    for(int frame=0;match.State.IsRoundLive && frame<500;frame++) {
        var before=match.CurrentBattleState!;
        var press=frame==(scenario=="idle-late"?20:6)?InputBits.LightPunch:InputBits.None;
        if(before.RoundOutro.WinnerTick is int tick && tick<=2)press=scenario=="hold"?InputBits.LightPunch:scenario=="edge" && tick==2?InputBits.LightKick:0;
        var input=new FrameInput(frame,winner==0?press:0,winner==1?press:0);
        match.StepExact(1,_=>input);var after=match.CurrentBattleState!;
        if(restored is not null){restored=simulation.Step(restored,input).State;Check(BattleCheckpoint.Write(after).SequenceEqual(BattleCheckpoint.Write(restored)),"phase checkpoint divergence");exact++;}
        if(frame==4)restored=BattleCheckpoint.Read(BattleCheckpoint.Write(after));
        if(after.RoundOutro.WinnerBranch is {} choice)selected=choice.Branch;
        foreach(var item in after.SourceObjects!.Instances.Where(i=>i.OwnerSeat==winner))objectStates.Add(item.StateNumber);
        if(plan.WinnerRootPose(after) is {} pose)rootPoses.Add(pose.SourceState);
        var objects=after.SourceObjects!.Instances.Where(i=>i.SourceId==94).ToArray();
        if(!before.RoundOutro.IsActive && !after.RoundOutro.IsActive && !after.Round.IsFinished)
            foreach(var i in objects){beforeIds.TryAdd(i.OwnerSeat,i.InstanceId);Check(i.StateNumber==760,"premature verdict state");}
        if(after.RoundOutro.IsActive && verdict<0)verdict=after.Frame;
        foreach(var i in objects) {
            Check(beforeIds[i.OwnerSeat]==i.InstanceId,"cross-phase helper was recreated");
            Check(i.Execution.Variables["var(4)"]==3,"successor lost instance variable");
            if(i.StateNumber==761){release=release<0?after.Frame:release;
                Check(after.SourceObjects.RootVariables![i.OwnerSeat]["var(12)"]==3,"source parent writes did not commit in order");}
        }
        foreach(var e in after.SourceObjects.Explods?.Instances??[]) {
            Check(e.Owner.HelperId==beforeIds[e.Owner.Seat],"effect ownership escaped its exact helper");
            effectIds.Add(e.InstanceId);
        }
        signals+=after.SourceObjects.Signals?.Count??0;
        if(verdict>=0 && objects.Length==0 && retired<0)retired=after.Frame;
        if(after.RoundOutro.WinnerTick==0){admitted=after.Frame;Check(retired==admitted-1,"winner entry did not observe actual prior retirement");}
    }
    var final=match.CurrentBattleState!;
    Check(final.Round.IsFinished && scores==1,"round adjudication did not commit exactly once");
    Check(beforeIds.Count==2 && effectIds.Count==2 && signals==2,"source objects/effects/sound chain incomplete");
    Check(verdict>0 && release>verdict && retired>release && admitted>retired,"match phase ordering failed");
    Check(final.SourceObjects!.Instances.Count==0 && final.SourceObjects.Explods!.Instances.Count==0,"round cleanup leaked objects");
    match.StartNextRound();Check(match.CurrentBattleState!.SourceObjects is null,"next round retained prior object domain");
    Check(scenario.StartsWith("idle") || selected==(scenario=="hold"?"left":"right"),"source input failed to select its real winner branch");
    executedObjects.UnionWith(objectStates);
    cases.Add(new{winner,scenario,selected,objectStates=objectStates.Order().ToArray(),verdict,release,retired,admitted,exactRestoredFrames=exact,sounds=signals,effects=effectIds.Count});
}
