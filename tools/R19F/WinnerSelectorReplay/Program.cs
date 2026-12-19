using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=1)throw new ArgumentException("Pass the generated original branch fixture directory.");
string At(string f)=>Path.Combine(args[0],f);
string wire=File.ReadAllText(At("source-object-plan.json"));
var a=FighterDataLoader.LoadDocument(File.ReadAllText(At("fighter.json")),"original winner").Definition;
var b=FighterDataLoader.LoadDocument(File.ReadAllText(At("fighter.json")),"original winner").Definition;
var roster=new FightRoster(a,b);
var plan=SourceObjectPlanLoader.Load(new(a,wire,"original winner P1"),new(b,wire,"original winner P2"))!.ForRoster(roster);
using var sidecar=JsonDocument.Parse(wire);
var defs=sidecar.RootElement.GetProperty("definitions").EnumerateArray().ToDictionary(d=>d.GetProperty("id").GetString()!);
var sites=sidecar.RootElement.GetProperty("spawnRules").EnumerateArray().Where(r=>r.GetProperty("phase").GetString()=="WinnerOutro")
    .ToDictionary(s=>s.GetProperty("winnerBranch").GetString()!);
var selector=sidecar.RootElement.GetProperty("winnerSelector");
int decision=selector.GetProperty("decisionTick").GetInt32();
var receipts=new List<object>();
foreach(int winner in new[]{0,1})foreach(bool timeout in new[]{false,true})foreach(string scenario in new[]{"hold","edge","random"}) {
    var events=new List<BattleEventType>();
    var match=new MatchSession(new MatchRules(),(_,_)=>roster,_=>new BattleState(0,[
        FighterState.Create(0,100,-24,Facing.Right) with {Health=winner==0?100:8},
        FighterState.Create(1,100,24,Facing.Left) with {Health=winner==1?100:8}],30,
        roundTimerRemainingFrames:timeout?4:null),
        roundEndOutro:true,sourceObjectsForRoster:_=>plan,eventsCommitted:e=>events.Add(e.RoundEvent.Type));
    var folded=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
    match.StartMatch();
    var restores=new List<BattleState>();int exact=0,birth=-1,open=-1,poses=0,pastAir=0;
    string? branch=null;var draws=new List<int>();var states=new List<string>();
    while(match.State.IsRoundLive) {
        var before=match.CurrentBattleState!;
        var bits=!timeout&&before.Frame==0?InputBits.LightPunch:InputBits.None;
        if(before.RoundOutro.WinnerTick is int tick && tick<=decision)
            bits=scenario switch {
                "hold"=>InputBits.LightPunch,
                "edge"=>tick==decision?InputBits.LightPunch|InputBits.LightKick:0,
                _=>0
            };
        var foe=before.RoundOutro.IsActive?InputBits.LightPunch|InputBits.LightKick:InputBits.None;
        var input=new FrameInput(before.Frame,winner==0?bits:foe,winner==1?bits:foe);
        match.StepExact(1,_=>input);var after=match.CurrentBattleState!;
        Check(after.Frame<246,"original MatchSession did not complete in the existing bound");
        byte[] checkpoint=BattleCheckpoint.Write(after);
        for(int i=0;i<restores.Count;i++) {
            restores[i]=folded.Step(restores[i],input).State;
            Check(checkpoint.SequenceEqual(BattleCheckpoint.Write(restores[i])),"restore changed winner outcome, random stream or phase");
            exact++;
        }
        if(after.RoundOutro.IsActive && !before.RoundOutro.IsActive)restores.Add(BattleCheckpoint.Read(checkpoint));
        if(after.RoundOutro.WinnerTick is not int t){
            Check(after.SourceObjects?.Instances.Count==0 || after.SourceObjects is null,
                "fixture unexpectedly created an object outside winner window");
            continue;
        }
        if(t is 0 || t==decision || t==decision+2)restores.Add(BattleCheckpoint.Read(checkpoint));
        if(t==0)open=after.Frame;
        var selected=after.RoundOutro.WinnerBranch!.Value;
        if(t<=decision+1){draws.Add(selected.Draws);states.Add(selected.Branch);}
        else Check(selected.Branch==states[^1]&&selected.Draws==draws[^1],"branch or RNG expired despite having been committed");
        if(t>decision){
            branch=selected.Branch;
            if(scenario=="hold")Check(branch=="left"&&selected.Draws==0,"continuous A did not hold source branch or bypass random");
            if(scenario=="edge")Check(branch=="right","final B edge did not override earlier row");
            if(scenario=="random")Check(selected.Draws==decision+1,"idle branch did not consume one draw per eligible row");
            var site=sites[branch];
            var def=defs[site.GetProperty("targetDefinitionId").GetString()!];
            int birthAt=site.GetProperty("winnerTick").GetInt32(),air=def.GetProperty("totalFrames").GetInt32();
            if(t<=birthAt){Check(after.SourceObjects!.Instances.Count==0,"object born before selected site");continue;}
            var instance=after.SourceObjects!.Instances.Single();var pose=plan.VisualPoses(after).Single();
            Check(instance.OwnerSeat==winner && instance.SourceId==def.GetProperty("sourceId").GetInt32() &&
                instance.CreatedFrame==open+birthAt,"nonwinning or unselected entity created");
            birth=instance.CreatedFrame;
            var pos=site.GetProperty("space");int dx=pos.GetProperty("x").GetInt32()*(pose.Facing==Facing.Right?1:-1);
            Check(pose.X==after.Fighter(winner).PositionX+FixedPoint.FromInt(dx) &&
                pose.Y==after.Fighter(winner).PositionY-FixedPoint.FromInt(pos.GetProperty("y").GetInt32()) &&
                pose.AnimationTick==Math.Min(air-1,instance.StateTicks-1),"selected prop did not follow its authored visual contract");
            poses++;if(instance.StateTicks>air)pastAir++;
        }
    }
    var final=match.CurrentBattleState!;
    var correct=timeout?BattleEventType.TimeOver:BattleEventType.Knockout;
    var incorrect=timeout?BattleEventType.Knockout:BattleEventType.TimeOver;
    Check(events.Count(x=>x==correct)==1 && events.Count(x=>x==BattleEventType.RoundEnded)==1 &&
        !events.Contains(incorrect) && final.Round.WinnerFighterId==winner && final.SourceObjects!.Instances.Count==0,
        "winner should commit one legitimate event and remove the branch object");
    Check(branch is not null && birth>open && pastAir>0 && exact>10,"missing selected lifetime or checkpoint coverage");
    match.StartNextRound();
    Check(match.CurrentBattleState is {Frame:0,SourceObjects:null},"winner selector leaked into following round");
    receipts.Add(new {winner,timeout,scenario,branch,open,birth,poses,pastAir,draws,states,
        roundEnd=final.Frame,exactRestoredFrames=exact,checkpointSha256=Convert.ToHexString(SHA256.HashData(BattleCheckpoint.Write(final)))});
}
File.WriteAllText(At("winner-selector-core-receipt.json"),JsonSerializer.Serialize(new {
    cases=receipts,planSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(At("source-object-plan.json"))))
},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine("12/12 true MatchSession KO/TimeOver original winner branch cases; no Godot/Windows claim.");
static void Check(bool yes,string message){if(!yes)throw new InvalidOperationException(message);}
