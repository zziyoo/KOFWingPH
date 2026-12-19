using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=1)throw new ArgumentException("Pass the generated original runtime directory.");
string At(string leaf)=>Path.Combine(args[0],leaf);
var fighter=FighterDataLoader.LoadDocument(File.ReadAllText(At("fighter.json")),"original runtime").Definition;
var roster=new FightRoster(fighter,fighter);
var doc=new SourceObjectPlanDocument(fighter,File.ReadAllText(At("source-object-plan.json")),"original runtime");
var plan=SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster);
var cases=new List<object>();
foreach(int winner in new[]{0,1})Run(winner);
File.WriteAllText(At("runtime-execution.json"),JsonSerializer.Serialize(new{cases},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine("2/2 actual cross-phase source chains, same helper identity, creator-owned effects, parent writes, sound events and byte-exact restore.");
void Check(bool ok,string message){if(!ok)throw new Exception(message);}
void Run(int winner)
{
    int scores=0;
    var match=new MatchSession(new(),(_,_)=>roster,_=>new BattleState(0,[
        FighterState.Create(0,100,-24,Facing.Right) with{Health=winner==0?100:8},
        FighterState.Create(1,100,24,Facing.Left) with{Health=winner==1?100:8}],30),
        roundEndOutro:true,sourceObjectsForRoster:_=>plan,eventsCommitted:e=>{if(e.RoundEvent.Type==BattleEventType.RoundEnded)scores++;});
    match.StartMatch();var simulation=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
    BattleState? restored=null;var beforeIds=new Dictionary<int,int>();var effectIds=new HashSet<int>();
    int verdict=-1,release=-1,retired=-1,admitted=-1,exact=0,signals=0;
    for(int frame=0;match.State.IsRoundLive && frame<500;frame++) {
        var before=match.CurrentBattleState!;
        var press=frame==6?InputBits.LightPunch:InputBits.None;
        var input=new FrameInput(frame,winner==0?press:0,winner==1?press:0);
        match.StepExact(1,_=>input);var after=match.CurrentBattleState!;
        if(restored is not null){restored=simulation.Step(restored,input).State;Check(BattleCheckpoint.Write(after).SequenceEqual(BattleCheckpoint.Write(restored)),"phase checkpoint divergence");exact++;}
        if(frame==4)restored=BattleCheckpoint.Read(BattleCheckpoint.Write(after));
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
    cases.Add(new{winner,verdict,release,retired,admitted,exactRestoredFrames=exact,sounds=signals,effects=effectIds.Count});
}
