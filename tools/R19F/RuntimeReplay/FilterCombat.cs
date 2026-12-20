using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
internal static class FilterCombat
{
    // Only physical input, initial fighter placement, and (for one pair) explicit global freeze.
    // Never install an artificial overlap, source instance, qualification result or contact.
    public static void Run(string path,FightRoster roster,SourceObjectPlan plan) {
        using var document=JsonDocument.Parse(File.ReadAllText(Path.Combine(path,"source-object-plan.json")));
        var definition=document.RootElement.GetProperty("definitions").EnumerateArray()
            .Single(row=>row.GetProperty("sourceId").GetInt32()==62);
        bool staticWindow=definition.GetProperty("combat").GetProperty("phases")[0].TryGetProperty("sourceNotHitBy",out _);
        var refreshed=definition.GetProperty("program").GetProperty("controllers").EnumerateArray()
            .Where(row=>row.GetProperty("kind").GetString()=="nothitby").ToArray();
        Check(refreshed.Length<=1 && (!staticWindow || refreshed.Length==0),"competing source contact filters");
        bool always=refreshed.Length==1 && refreshed[0].GetProperty("condition").GetProperty("kind").GetString()=="number";
        bool posture=refreshed.Length==1 && refreshed[0].GetProperty("values").GetProperty("stateMask").GetProperty("value").GetString()=="1";
        bool filtered=staticWindow || refreshed.Length!=0;
        var receipts=new List<object>();
        foreach(int seat in new[]{0,1})foreach(string kind in new[]{"normal-denied","normal-late","special-allowed","frozen-late","far-whiff"}){
            bool freeze=kind=="frozen-late",far=kind=="far-whiff",special=kind=="special-allowed";
            int tap=kind is "normal-late" or "frozen-late"?4:3;
            int half=far?150:40;
            var sim=new BattleSimulation(roster,sourceObjects:plan);
            var s=new BattleState(0,[FighterState.Create(0,1000,-half,Facing.Right),FighterState.Create(1,1000,half,Facing.Left)],30);
            BattleState? twin=null;int exact=0;var incoming=new List<(int,int)>();var outgoing=new List<int>();var ids=new HashSet<int>();
            BattleState Pause(BattleState a)=>new(a.Frame,a.Fighters,a.StateVersion,a.Round,a.Projectiles,a.NextProjectileId,a.RoundTimerRemainingFrames,a.PendingThrow,new ScriptedPauseState(1,0,true),a.ThrowLock,a.SuperPause,a.RoundOutro,a.SourceObjects);
            for(int f=0;f<48;f++){
                bool paused=freeze && f is >=8 and <=10;
                if(paused){s=Pause(s);if(twin!=null)twin=Pause(twin);}
                var prior=s.SourceObjects?.Instances.SingleOrDefault(i=>i.OwnerSeat==seat&&i.SourceId==62)?.Combat;
                var a=f==6?InputBits.HeavyKick:0;var b=f==tap?(special?InputBits.HeavyPunch:InputBits.LightPunch):0;
                var input=new FrameInput(s.Frame,seat==0?a:b,seat==0?b:a);
                var result=sim.Step(s,input);s=result.State;
                foreach(var obj in s.SourceObjects!.Instances.Where(i=>i.SourceId==62)){Check(obj.OwnerSeat==seat,"wrong seat owns the tested helper");ids.Add(obj.InstanceId);}
                if(paused)Check(prior!=null && prior==s.SourceObjects.Instances.Single(i=>i.SourceId==62).Combat && result.ObjectContacts.Count==0,"freeze spent local window or produced contact");
                foreach(var c in result.ObjectContacts){
                    Check(ids.Contains(c.InstanceId),"contact incorrectly attributed to another actor");
                    if(c.Incoming){Check(!c.Blocked && c.AttackerSeat==1-seat,"incoming owner");incoming.Add((f,c.Damage));}
                    else{Check(c.AttackerSeat==seat,"outgoing owner");outgoing.Add(c.Damage);}
                }
                if(twin!=null){var clone=sim.Step(twin,input);twin=clone.State;Check(BattleCheckpoint.Write(s).SequenceEqual(BattleCheckpoint.Write(twin))&&result.ObjectContacts.SequenceEqual(clone.ObjectContacts),"resume mismatch");exact++;}
                if(f==8)twin=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
            }
            int when=far || filtered && (!special && (kind=="normal-denied" || always) || special && posture)
                ?-1:special?7:filtered?11:tap==3?7:8;
            if(freeze&&when>=8)when+=3;
            Check(incoming.Count==(when<0?0:1) && (when<0 || incoming[0]==(when,special?13:11)),
                $"seat={seat} {kind} filter={filtered} expected={when} got={string.Join("/",incoming)}");
            Check(ids.Count==1 && !s.SourceObjects!.Instances.Any(i=>i.SourceId==62) && exact==39,"instance cleanup or replay horizon");
            Check(far?outgoing.Count==0:outgoing.SequenceEqual(new[]{22}),"outgoing/whiff qualification leaked");
            receipts.Add(new{seat,kind,filtered,staticWindow,refreshed=refreshed.Length==1,posture,always,when,
                damage=incoming.Sum(x=>x.Item2),outgoing,exact,freeze});
        }
        File.WriteAllText(Path.Combine(path,"contact-qualification.json"),JsonSerializer.Serialize(receipts));
        Console.WriteLine($"{receipts.Count}/{receipts.Count} same-source qualification duels; filtered={filtered}.");
    }
    public static void RunOwnHitstop(string path,FightRoster roster,SourceObjectPlan plan)
    {
        var strike=roster.Player1.Moves.Single(m=>m.MoveId=="LanternPilotState411");
        bool held=strike.Attacks.Any(a=>a.Damage==13 && a.ResolveMeleeHitstop(false).DefenderFrames==6);
        bool posture=strike.SourceProgram!.Controllers.Any(c=>c.Kind=="statetypeset");
        var receipts=new List<object>();
        foreach(int own in new[]{0,1}) {
            var sim=new BattleSimulation(roster,sourceObjects:plan);
            var s=new BattleState(0,[FighterState.Create(0,1000,-40,Facing.Right),FighterState.Create(1,1000,40,Facing.Left)],30);
            BattleState? restored=null;
            var hits=new List<(int Frame,int Damage)>();int holds=0,checkpoints=0;
            for(int f=0;f<22;f++) {
                InputBits spawn=f==6?InputBits.HeavyKick:0,hit=f==3?InputBits.HeavyPunch:0;
                var input=new FrameInput(s.Frame,own==0?spawn:hit,own==0?hit:spawn);
                var before=s.SourceObjects?.Instances.SingleOrDefault(i=>i.SourceId==62);
                var result=sim.Step(s,input);s=result.State;
                if(restored is not null) {
                    var replay=sim.Step(restored,input);restored=replay.State;checkpoints++;
                    Check(BattleCheckpoint.Write(s).SequenceEqual(BattleCheckpoint.Write(restored)) &&
                          result.ObjectContacts.SequenceEqual(replay.ObjectContacts),"own hitstop replay differs");
                }
                if(f==7)restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
                if(f==8 && posture)Check(s.Fighter(1-own).SourceAction?.StateType=="C","live attacker posture never changed to crouch");
                var after=s.SourceObjects?.Instances.SingleOrDefault(i=>i.SourceId==62);
                if(before?.Combat is {} prior && prior.HitstopRemaining>0 && after?.Combat is {} body && f<=13) {
                    holds++;
                    Check((prior.Tick,prior.X,prior.Y,before.StateTicks)==(body.Tick,body.X,body.Y,after.StateTicks) &&
                        before.Execution.FiredTicks.SequenceEqual(after.Execution.FiredTicks),"held actor clock, pose or slot advanced");
                    Check(result.ObjectContacts.All(c=>c.Incoming),"held actor emitted an independent outgoing attack");
                    if(f==8)Check(s.Fighter(1-own).SourceAction?.ContactEpoch==1,"real second source contact was not rearmed");
                }
                hits.AddRange(result.ObjectContacts.Where(c=>c.Incoming).Select(c=>(f,c.Damage)));
            }
            var expected=posture?new[]{(7,13)}:new[]{(7,13),(8,5)};
            Check(hits.SequenceEqual(expected),$"own hitstop owner={own} held={held} posture={posture}; got {string.Join(",",hits)}");
            Check(checkpoints==14 && (!held || holds==6),"own-hitstop replay horizon or exact freeze budget");
            receipts.Add(new{own,held,posture,holds,checkpoints,incoming=hits.Select(h=>new{h.Frame,h.Damage})});
        }
        File.WriteAllText(Path.Combine(path,"own-hitstop-qualification.json"),JsonSerializer.Serialize(receipts));
        Console.WriteLine($"2/2 authored own-hitstop rows; held={held}, live posture guard={posture}.");
    }

    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
}
