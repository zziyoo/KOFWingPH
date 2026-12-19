using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class FullCombatCases
{
    internal static IReadOnlySet<int> Run(string directory,FightRoster roster,SourceObjectPlan plan)
    {
        var immutable=new[]{"fighter.json","binding.json","source-object-plan.json","import-report.json"}.ToDictionary(n=>n,n=>SHA256.HashData(File.ReadAllBytes(Path.Combine(directory,n))));
        using var raw=JsonDocument.Parse(File.ReadAllText(Path.Combine(directory,"source-object-plan.json")));
        bool actorCapture=raw.RootElement.GetProperty("definitions").EnumerateArray().Any(d=>d.TryGetProperty("combat",out var body) &&
            body.GetProperty("phases").EnumerateArray().Any(p=>p.TryGetProperty("sourceHitDefController",out _)));
        bool liveHold=raw.RootElement.ToString().Contains("\"rootheld\"",StringComparison.Ordinal);
        bool liveEdge=raw.RootElement.ToString().Contains("\"rootedge\"",StringComparison.Ordinal);
        bool liveClock=raw.RootElement.ToString().Contains("\"rootclockedge\"",StringComparison.Ordinal);
        liveEdge |= liveClock;
        if(liveClock) NewKOF.F42Probe.ClockDuels.Run(directory,roster,plan);
        var cases=new List<object>();var executed=new HashSet<int>();
        foreach(int seat in new[]{0,1})foreach(string mode in new[]{"normal-hit","reverse-hit","normal-guard","normal-whiff","object-hit","object-guard","object-whiff","dynamic-direct","dynamic-provider","dynamic-guard","dynamic-whiff","cancel-hit","cancel-guard","cancel-whiff"})
            cases.Add(One(seat,mode));
        if(liveHold || liveEdge)foreach(int seat in new[]{0,1})foreach(string mode in new[]{"object-focus-hit","object-focus-guard","object-focus-whiff","object-foe-focus-hit"})
            cases.Add(One(seat,mode));
        foreach(var (leaf,hash) in immutable)Check(hash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(Path.Combine(directory,leaf)))),"generated configuration was modified");
        File.WriteAllText(Path.Combine(directory,"full-combat-execution.json"),JsonSerializer.Serialize(new{cases},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"{cases.Count}/{cases.Count} same-configuration original combat cases; normal/object hit, block, whiff, dynamic activation and cancels.");
        return executed;

        object One(int seat,string mode)
        {
            bool guard=mode.EndsWith("guard"),whiff=mode.EndsWith("whiff"),cancel=mode.StartsWith("cancel");
            int distance=whiff?140:mode.StartsWith("object")||mode=="dynamic-provider"?40:24;
            var match=new MatchSession(new(),(_,_)=>roster,_=>new BattleState(0,[FighterState.Create(0,1000,-distance,Facing.Right),FighterState.Create(1,1000,distance,Facing.Left)],30),
                sourceObjectsForRoster:_=>plan);
            match.StartMatch();var replay=new BattleSimulation(roster,sourceObjects:plan);BattleState? restored=null;
            bool sawActorCapture=false,snapshotAfterCapture=false;
            var moves=new HashSet<string>();var captures=new List<object>();var contacts=new List<SourceObjectContact>();
            var events=new List<BattleEvent>();int exact=0,effects=0;bool cancelled=false,neutralFollowUp=false,attempted=false,sawProvider=false;
            var activationInstances=new HashSet<int>();var objectStates=new HashSet<int>();
            for(int frame=0;frame<100;frame++) {
                var before=match.CurrentBattleState!;var own=before.Fighter(seat);InputBits press=0;
                InputBits forward=seat==0?InputBits.Right:InputBits.Left;
                if(frame==6)press=mode.StartsWith("object")||mode=="dynamic-provider"?InputBits.HeavyKick:
                    mode=="reverse-hit"?InputBits.HeavyPunch:mode.StartsWith("dynamic")?0:InputBits.LightPunch;
                if(mode.StartsWith("dynamic") && frame==8)press=forward|InputBits.LightKick;
                if(cancel && !attempted && own.MoveId=="LanternPilotState410" && own.MoveElapsedFrames>=5) {
                    press=forward|InputBits.LightKick;attempted=true;
                }
                var foe=guard?forward:InputBits.None;
                bool focused=mode.StartsWith("object-focus",StringComparison.Ordinal);
                bool otherFocus=mode=="object-foe-focus-hit";
                if(frame>=7 && frame<=(liveEdge?7:9)) {
                    if(focused)press|=InputBits.LightKick;
                    if(otherFocus)foe|=InputBits.LightKick;
                }
                var input=new FrameInput(frame,seat==0?press:foe,seat==1?press:foe);
                match.StepExact(1,_=>input);var after=match.CurrentBattleState!;
                if(restored is not null){restored=replay.Step(restored,input).State;Check(BattleCheckpoint.Write(after).SequenceEqual(BattleCheckpoint.Write(restored)),"full combat checkpoint divergence");exact++;}
                if(frame==8)restored=BattleCheckpoint.Read(BattleCheckpoint.Write(after));
                var actual=after.Fighter(seat);
                if((liveHold || liveEdge) && (focused||otherFocus) && frame is >=6 and <=12) {
                    for(int player=0;player<2;player++) {
                        if(before.Fighter(player).HitstopRemainingFrames!=0)continue;
                        bool asserted=liveEdge?(frame is >=7 and <=9) && player==(focused?seat:1-seat):(input.ForPlayer(player)&InputBits.LightKick)!=0;
                        int want=asserted?6:5;
                        Check(after.SourceObjects!.RootVariables![player]["var(41)"]==want,"global command sampled stale/wrong seat");
                    }
                }
                foreach(var item in after.SourceObjects!.Instances.Where(i=>i.OwnerSeat==seat))objectStates.Add(item.StateNumber);
                if(actorCapture && after.SourceObjects.Instances.SingleOrDefault(i=>i.OwnerSeat==seat && i.SourceId==62) is {} actor &&
                    actor.Execution.EvaluatedHitDef is {} shot) {
                    Check(shot.Fault==SourceHitDefFault.None && shot.Tick==2 && shot.Damage==(focused || liveEdge && mode=="dynamic-provider"?23:22) && shot.GuardDamage==4 &&
                        shot.HitPauseAttacker==4 && shot.HitPauseDefender==5 && shot.GuardPauseAttacker==2 && shot.GuardPauseDefender==6 &&
                        actor.Execution.Variables["var(9)"]==8,"actor's six fields were not captured in source order");
                    if(match.CurrentRound!.LastCommittedStep!.ObjectContacts.Any(c=>c.InstanceId==actor.InstanceId && !c.Incoming)) {
                        Check(actor.Combat!.Value.HitstopRemaining==(guard?2:4) &&
                            after.Fighter(1-seat).HitstopRemainingFrames==(guard?6:5),
                            "dynamic HitDef hitstop was not applied to actual object and opposing fighter");
                    }
                    sawActorCapture=true;
                    if(!snapshotAfterCapture) {
                        restored=BattleCheckpoint.Read(BattleCheckpoint.Write(after));
                        snapshotAfterCapture=true;
                    }
                }
                if(actual.MoveId is {} move)moves.Add(move);
                if(before.Fighter(seat).MoveId=="LanternPilotState410" && actual.MoveId=="LanternPilotState188") {
                    bool beforeBoundary=before.Fighter(seat).MoveElapsedFrames<roster.Fighter(seat).FindMoveById("LanternPilotState410")!.TotalFrames-1;
                    cancelled|=beforeBoundary;neutralFollowUp|=!beforeBoundary;
                }
                foreach(var e in match.LastEvents.Select(e=>e.RoundEvent).Where(e=>e.Type is BattleEventType.Hit or BattleEventType.Blocked))events.Add(e);
                contacts.AddRange(match.CurrentRound!.LastCommittedStep!.ObjectContacts);
                sawProvider|=after.SourceObjects!.Instances.Any(o=>o.OwnerSeat==seat && o.SourceId==62 && o.Execution.Variables["var(0)"]==6);
                effects+=after.SourceObjects.Explods?.Instances.Count(e=>e.Owner.Seat==seat && e.SourceId==88)??0;
                if(actual.SourceAction?.EvaluatedHitDef is {Fault:SourceHitDefFault.None} capture && actual.MoveId=="LanternPilotState188" && activationInstances.Add(actual.MoveStartedFrame)) {
                    var bank=before.SourceObjects!.RootVariables![seat];
                    var provider=before.SourceObjects.ReadUnique(seat,61,"var(2)");
                    Check(provider.Kind==SourceObjectReadKind.Found,"dynamic operand has no actual source provider");
                    int expected=7+bank["var(8)"]+bank["var(7)"]+provider.Value!.Value+1;
                    Check(capture.Damage==expected,"HitDef did not capture its live variables and NumExplod");
                    captures.Add(new{frame,damage=capture.Damage,root=bank["var(8)"],observed=bank["var(7)"],helper=provider.Value,numExplod=1});
                }
            }
            var final=match.CurrentBattleState!;int lost=1000-final.Fighter(1-seat).Health;
            Check(final.Fighter(seat).Health==1000,"attacker unexpectedly injured");
            Check(final.Fighter(seat).MoveId is null && final.Fighter(seat).LogicState==FighterLogicState.Standing,"control did not return");
            Check(final.SourceObjects!.Instances.All(i=>i.SourceId is 61 or 94),"finite source combat/presentation object leaked");
            Check(final.SourceObjects.Explods?.Instances.Count is null or 0,"source effect leaked");
            Check(exact==91,"missing full combat replay interval");
            if(whiff)Check(lost==0 && events.Count==0,"whiff produced a contact");
            else Check(lost>0 && events.Count>0,"expected real contact is missing");
            if(guard)Check(events.All(e=>e.Type==BattleEventType.Blocked),"guard case contains an unblocked hit");
            if(mode.StartsWith("object")) {
                if(actorCapture)Check(sawActorCapture && snapshotAfterCapture && lost==(whiff?0:guard?4:mode.StartsWith("object-focus")?23:22),$"dynamic object failed settlement seat={seat} mode={mode} hpLost={lost} saw={sawActorCapture} contacts={contacts.Count}, moves={string.Join(",",moves)}");
                Check(sawProvider,"independent object's variable did not advance");
                Check(whiff?contacts.Count==0:contacts.Any(c=>!c.Incoming && c.Blocked==guard && c.AttackerSeat==seat),"independent attack object did not settle its own contact");
            }
            if(mode.StartsWith("dynamic") || cancel && !whiff)Check(captures.Count==1 && effects>0,"dynamic source attack/effect chain never executed");
            if(cancel)Check(attempted && cancelled==!whiff,$"contact-confirmed cancellation or whiff rejection failed: mode={mode}, attempted={attempted}, cancelled={cancelled}, moves={string.Join(",",moves)}");
            if(mode=="dynamic-provider")Check(sawProvider,"dynamic attack lost the independent provider chain");
            var receipt=new{seat,mode,lost,moves=moves.Order().ToArray(),captures,objectStates=objectStates.Order().ToArray(),objectContacts=contacts.Count,exactRestoredFrames=exact,cancelled,neutralFollowUp,effectPoseSamples=effects};
            executed.UnionWith(objectStates);Console.WriteLine(JsonSerializer.Serialize(receipt));return receipt;
        }
    }
    private static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
}
