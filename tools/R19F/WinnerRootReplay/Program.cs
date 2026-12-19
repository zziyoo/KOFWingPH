using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=1)throw new ArgumentException("Pass the unified original winner root artifact directory.");
string PathOf(string n)=>Path.Combine(args[0],n);
string wire=File.ReadAllText(PathOf("source-object-plan.json"));
string fighter=File.ReadAllText(PathOf("fighter.json"));
var p1=FighterDataLoader.LoadDocument(fighter,"original winner P1").Definition;
var p2=FighterDataLoader.LoadDocument(fighter,"original winner P2").Definition;
var roster=new FightRoster(p1,p2);
var plan=SourceObjectPlanLoader.Load(new(p1,wire,"F31"),new(p2,wire,"F31"))!.ForRoster(roster);
using var json=JsonDocument.Parse(wire);
using var bind=JsonDocument.Parse(File.ReadAllText(PathOf("visual/binding.json")));
using var manifest=JsonDocument.Parse(File.ReadAllText(PathOf("visual/manifest.json")));
var raw=json.RootElement;
var selector=raw.GetProperty("winnerSelector");
int? carryId=raw.TryGetProperty("winnerWaitFor",out var waitFor)?waitFor.GetProperty("sourceId").GetInt32():null;
int gate=selector.GetProperty("inputOpenTick").GetInt32(),decision=selector.GetProperty("decisionTick").GetInt32();
var known=raw.GetProperty("definitions").EnumerateArray().ToDictionary(d=>d.GetProperty("id").GetString()!);
var births=raw.GetProperty("spawnRules").EnumerateArray().Where(s=>s.GetProperty("phase").GetString()=="WinnerOutro")
    .ToDictionary(r=>r.GetProperty("winnerBranch").GetString()!);
var ids=births.Values.Select(x=>known[x.GetProperty("targetDefinitionId").GetString()!].GetProperty("sourceId").GetInt32()).ToHashSet();
var actions=manifest.RootElement.GetProperty("actions").EnumerateArray().ToDictionary(a=>a.GetProperty("action").GetInt32());
var sprites=manifest.RootElement.GetProperty("sprites");
var receipts=new List<object>();
foreach(var reason in selector.GetProperty("finishKinds").EnumerateArray().Select(x=>x.GetString()=="TimeOver"))
foreach(int winner in new[]{0,1})
foreach(string scenario in new[]{"hold","edge","idle"}){
    var events=new List<BattleEventType>();
    var match=new MatchSession(new MatchRules(),(_,_)=>roster,_=>new BattleState(0,[
        FighterState.Create(0,100,-24,Facing.Right) with {Health=winner==0?100:8},
        FighterState.Create(1,100,24,Facing.Left) with {Health=winner==1?100:8}],30,
        roundTimerRemainingFrames:reason?4:null),
        roundEndOutro:true,sourceObjectsForRoster:_=>plan,eventsCommitted:e=>events.Add(e.RoundEvent.Type));
    match.StartMatch();
    var replay=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
    var restored=new List<BattleState>();
    var poseSamples=new List<(int Frame,int AirTick,int Element,int Sprite,int X)>();
    int start=-1,born=-1,settle=-1,exact=0;string? selected=null;
    int discardedLoser=-1,retired=-1,carryFirst=-1,carrySwitch=-1,carryLastTick=-1;
    SourceObjectInstance? original=null;
    var carryStates=new List<(int Frame,int State,int Tick,int InstanceId,int CreatedFrame)>();
    while(match.State.IsRoundLive){
        var before=match.CurrentBattleState!;
        InputBits press=!reason&&before.Frame==(carryId.HasValue?6:0)?InputBits.LightPunch:0;
        if(before.RoundOutro.WinnerTick is int tick && tick<=decision)
            press=scenario switch {"hold"=>InputBits.LightPunch,
                "edge"=>tick==decision?InputBits.LightPunch|InputBits.LightKick:0,_=>0};
        var other=before.RoundOutro.IsActive?InputBits.LightPunch|InputBits.LightKick:0;
        var sample=new FrameInput(before.Frame,winner==0?press:other,winner==1?press:other);
        match.StepExact(1,_=>sample);
        var after=match.CurrentBattleState!;
        var pose=plan.WinnerRootPose(after);
        var bytes=BattleCheckpoint.Write(after);
        for(int i=0;i<restored.Count;i++){
            restored[i]=replay.Step(restored[i],sample).State;
            Check(bytes.SequenceEqual(BattleCheckpoint.Write(restored[i])) && pose==plan.WinnerRootPose(restored[i]),
                "restored root pose, child, or canonical state diverged");
            exact++;
        }
        if(after.RoundOutro.IsActive&&!before.RoundOutro.IsActive || after.RoundOutro.WinnerTick is 0 ||
            after.RoundOutro.WinnerTick==decision+1)restored.Add(BattleCheckpoint.Read(bytes));
        var alive=after.SourceObjects?.Instances??[];
        if(after.RoundOutro.WinnerTick is 0)start=after.Frame;
        if(carryId is int help) {
            var actual=alive.Where(x=>x.SourceId==help).ToArray();
            if(after.RoundOutro.KnockoutWaitSourceId.HasValue){
                Check(after.RoundOutro.KnockoutWaitSourceId==help && original is not null && (after.RoundOutro.Outcome==(winner==0?RoundOutcome.P1Win:RoundOutcome.P2Win)),
                    "genuine committed KO did not retain the exact prespawned helper and winner");
                if(!before.RoundOutro.IsActive){
                    var inherited=before.SourceObjects!.Instances.Single(x=>x.SourceId==help && x.OwnerSeat!=winner);
                    discardedLoser=inherited.InstanceId;carryFirst=after.Frame;
                    Check(actual.Length==1 && actual[0].StateNumber==original!.StateNumber && actual[0].StateTicks>=original.StateTicks,
                        "KO was read before the verdict was committed, or prior state was reset");
                    restored.Add(BattleCheckpoint.Read(bytes));
                }
                if(actual.Length==0){Check(retired<0,"helper reappeared or held the settled gate after committed absence");retired=after.Frame;}
                else {
                    var keep=actual.Single();
                    Check(original is not null && keep.InstanceId==original.InstanceId && keep.CreatedFrame==original.CreatedFrame &&
                        keep.OwnerSeat==winner && keep.InstanceId!=discardedLoser &&
                        keep.Execution.Variables.SequenceEqual(original.Execution.Variables),"KO changed identity or own variable bank");
                    if(keep.StateNumber!=original!.StateNumber){
                        if(carrySwitch<0){carrySwitch=after.Frame;restored.Add(BattleCheckpoint.Read(bytes));}
                        carryLastTick=keep.StateTicks;
                    }
                    carryStates.Add((after.Frame,keep.StateNumber,keep.StateTicks,keep.InstanceId,keep.CreatedFrame));
                }
            } else if(after.RoundOutro.WinnerTick is 0) {
                Check(retired>0 && start==retired+1 && actual.Length==0,"winner selector did not observe committed helper absence exactly once");
            } else if(!after.RoundOutro.IsActive && !after.Round.IsFinished){
                original=actual.SingleOrDefault(x=>x.OwnerSeat==winner);
            } else Check(actual.Length==0,"helper leaked into winner animation or ended round");
        }
        if(after.RoundOutro.WinnerTick is not int local || local<decision+2) {
            Check(pose is null && !alive.Any(x=>ids.Contains(x.SourceId)),"winner AIR/body appeared before branch start or after settlement");
            continue;
        }
        var p=pose??throw new InvalidOperationException("missing committed root AIR pose");
        var row=births[p.Branch];
        var authored=known[row.GetProperty("targetDefinitionId").GetString()!];
        int expectedId=authored.GetProperty("sourceId").GetInt32();
        int birthTick=row.GetProperty("winnerTick").GetInt32();
        if(scenario=="hold")Check(p.Branch=="left","held native alias did not remain active after opening");
        if(scenario=="edge")Check(p.Branch=="right","authored B edge did not select the final branch");
        Check(p.Seat==winner && p.Facing==after.Fighter(winner).Facing,"unexpected root side/facing");
        selected??=p.Branch;
        Check(p.Branch==selected,"root branch was re-evaluated after lock");
        var clip=bind.RootElement.GetProperty("clips").GetProperty(p.Clip);
        var action=actions[p.Animation];
        Check(clip.GetProperty("action").GetInt32()==p.Animation &&
            !clip.GetProperty("loop").GetBoolean() && action.GetProperty("loop_start").ValueKind==JsonValueKind.Null,
            "wrong source binding or unproved AIR loop");
        int at=0,element=0;var frames=action.GetProperty("frames").EnumerateArray().ToArray();
        for(int n=0;n<frames.Length;n++){
            Check(p.Profile.FrameStarts[n]==at,"bound source AIR intervals disagree with the sidecar");
            if(at<=p.AnimationTick)element=n+1;
            int time=frames[n].GetProperty("time").GetInt32();
            bool terminal=p.Profile.TerminalHold && n==frames.Length-1;
            Check(terminal?time==-1:time>0,"source terminal hold does not match actual AIR duration");
            at+=terminal?1:time;
        }
        Check(at==p.Profile.TotalFrames && element==p.AnimElem &&
            p.AnimationTick==(p.Profile.TerminalHold?local-decision-2:Math.Min(local-decision-2,at-1)) &&
            p.ElementElapsed==p.AnimationTick-p.Profile.FrameStarts[element-1],
            "authoritative root pose did not traverse real frame starts, or stopped the terminal clock");
        var air=frames[element-1];int sprite=air.GetProperty("sprite_index").GetInt32();
        Check(sprites[sprite].GetProperty("image").GetInt32()==air.GetProperty("image").GetInt32(),"bound atlas source mismatch");
        poseSamples.Add((after.Frame,p.AnimationTick,element,sprite,air.GetProperty("x").GetInt32()));
        if(local==decision+2)restored.Add(BattleCheckpoint.Read(bytes));
        if(local<=birthTick)Check(alive.Count==0,"child appeared before its own AIR element");
        else {
            var child=alive.Single();
            Check(child.OwnerSeat==winner&&child.SourceId==expectedId&&child.CreatedFrame==start+birthTick,
                "wrong branch child or wrong birth tick");
            if(born<0){
                born=child.CreatedFrame;
                restored.Add(BattleCheckpoint.Read(bytes));
                Check(p.AnimElem==row.GetProperty("winnerAnimElem").GetInt32() && p.AnimationTick==birthTick-(decision+1),
                    "child did not appear on its source branch AIR element boundary");
            }
        }
        if(local==decision+2+at)restored.Add(BattleCheckpoint.Read(bytes));
    }
    var final=match.CurrentBattleState!;settle=final.Frame;
    Check(selected is not null && born>start && poseSamples.Count>5 && poseSamples.Select(s=>s.X).Distinct().Count()>1 &&
        exact>10 && events.Count(x=>x==BattleEventType.RoundEnded)==1 &&
        final.Round.Reason==(reason?RoundEndReason.TimeOver:RoundEndReason.Knockout),"original victory did not finish correctly");
    Check(final.SourceObjects!.Instances.Count==0 && plan.WinnerRootPose(final) is null,"root or object survived result");
    match.StartNextRound();
    Check(plan.WinnerRootPose(match.CurrentBattleState!) is null && match.CurrentBattleState!.SourceObjects is null,
        "presentation leaked into the next round");
    var poseRows=poseSamples.Select(p=>new {p.Frame,p.AirTick,p.Element,p.Sprite,p.X}).ToArray();
    if(carryId is int own){
        Check(retired>carrySwitch && carrySwitch==carryFirst+1 && carryLastTick>8 && settle==start+13 &&
            events.Count(x=>x==BattleEventType.RoundEnded)==1,"the real helper lifecycle was not observed before explicit source exit");
        receipts.Add(new {winner,reason="Knockout",scenario,selected,gate,decision,start,born,settle,exact,poseSamples=poseRows,
            carry=new {sourceId=own,carryFirst,carrySwitch,carryLastTick,retired,discardedLoser,
                samples=carryStates.Select(z=>new {z.Frame,z.State,z.Tick,z.InstanceId,z.CreatedFrame}).ToArray()}});
    }else receipts.Add(new {winner,reason=reason?"TimeOver":"Knockout",scenario,selected,gate,decision,start,born,settle,exact,poseSamples=poseRows});
}
File.WriteAllText(PathOf("winner-root-core-receipt.json"),JsonSerializer.Serialize(new {
    cases=receipts,atlasSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(PathOf("visual/atlas-000.png"))))
},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"{receipts.Count}/{receipts.Count} real MatchSession winner root AIR and child cases; no renderer claim.");
static void Check(bool pass,string why){if(!pass)throw new InvalidOperationException(why);}
