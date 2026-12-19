using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length is <1 or >2)throw new ArgumentException("Pass one or two compiled original winner fixture directories.");
string At(string name)=>Path.Combine(args[0],name);
SourceObjectPlanDocument Side(int seat) {
    var dir=args.Length==2?args[seat]:args[0];
    var definition=FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(dir,"fighter.json")),"original winner fixture").Definition;
    return new(definition,File.ReadAllText(Path.Combine(dir,"source-object-plan.json")),"original generated source");
}
var first=Side(0);var second=Side(1);
var roster=new FightRoster(first.Fighter,second.Fighter);
if(first.Json!=second.Json)
    throw new ArgumentException("Both color variants must use the same canonical source object plan.");
string json=first.Json;
var plan=SourceObjectPlanLoader.Load(first,second)!.ForRoster(roster);
using var authored=JsonDocument.Parse(json);
var winRule=authored.RootElement.GetProperty("spawnRules").EnumerateArray().Single(r=>r.GetProperty("phase").GetString()=="WinnerOutro");
int declaredTick=winRule.GetProperty("winnerTick").GetInt32();
int duration=winRule.GetProperty("winnerDuration").GetInt32();
string target=winRule.GetProperty("targetDefinitionId").GetString()!;
var winDef=authored.RootElement.GetProperty("definitions").EnumerateArray()
    .Single(d=>d.GetProperty("id").GetString()==target);
int src=winDef.GetProperty("sourceId").GetInt32();
bool roundOwned=winDef.TryGetProperty("lifetime",out var life) && life.GetString()=="WinnerUntilRoundEnd";
int visualLength=winDef.GetProperty("totalFrames").GetInt32();
var evidence=new List<object>();

foreach(int winner in new[]{0,1}) {
    int ends=0;
    var match=new MatchSession(new MatchRules(),(_,_)=>roster,_=>new BattleState(0,[
        FighterState.Create(0,100,-24,Facing.Right) with {Health=winner==0?100:8},
        FighterState.Create(1,100,24,Facing.Left) with {Health=winner==1?100:8}],30),
        eventsCommitted:e=>{if(e.RoundEvent.Type==BattleEventType.RoundEnded)ends++;},
        roundEndOutro:true,sourceObjectsForRoster:_=>plan);
    var sim=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
    match.StartMatch();
    int born=-1,window=-1,poses=0,exact=0,pastAir=0;var restored=new List<BattleState>();int terminalFrame=0;
    var observedAnimationTicks=new List<int>();
    var declaredPos=winRule.GetProperty("space");
    while(match.State.IsRoundLive) {
        var before=match.CurrentBattleState!;
        var p=before.Frame==0?InputBits.LightPunch:InputBits.None;
        var input=new FrameInput(before.Frame,winner==0?p:0,winner==1?p:0);
        match.StepExact(1,_=>input);
        var state=match.CurrentBattleState!;
        Check(state.Frame<245,"real KO winner rehearsal did not complete");
        byte[] bytes=BattleCheckpoint.Write(state);
        for(int i=0;i<restored.Count;i++){
            restored[i]=sim.Step(restored[i],input).State;
            Check(bytes.SequenceEqual(BattleCheckpoint.Write(restored[i])),"checkpoint failed to resume identical winner behavior");
            exact++;
        }
        if(state.RoundOutro.IsActive && !before.RoundOutro.IsActive)restored.Add(BattleCheckpoint.Read(bytes));
        if(state.RoundOutro.WinnerTick==0){
            window=state.Frame;
            Check(state.SourceObjects is {Instances.Count:0},"combat objects survived winner handoff");
            restored.Add(BattleCheckpoint.Read(bytes));
        }
        var instances=state.SourceObjects?.Instances??[];
        if(state.RoundOutro.WinnerTick is null){
            Check(instances.All(o=>o.SourceId!=src),"winner object born before eligibility or survived settlement");
            continue;
        }
        Check(state.Fighter(1-winner).Health==0 && state.Fighter(winner).Health==100,"not a real uncontested KO");
        if(roundOwned && state.RoundOutro.WinnerTick>declaredTick)
            Check(instances.Count==1,"round-owned prop disappeared before authoritative settlement");
        foreach(var o in instances) {
            Check(o.OwnerSeat==winner && o.SourceId==src && o.Combat is null && o.Input is null,"non-winning or combat object in win phase");
            if(born<0){born=o.CreatedFrame;restored.Add(BattleCheckpoint.Read(bytes));}
            Check(born==o.CreatedFrame && born==window+declaredTick,"winner create did not occur exactly at source tick");
            var pose=plan.VisualPoses(state).Single(v=>v.InstanceId==o.InstanceId);
            int dx=declaredPos.GetProperty("x").GetInt32()*(state.Fighter(winner).Facing==Facing.Right?1:-1);
            int dy=declaredPos.GetProperty("y").GetInt32();
            Check(pose.X==state.Fighter(winner).PositionX+FixedPoint.FromInt(dx) &&
                  pose.Y==state.Fighter(winner).PositionY-FixedPoint.FromInt(dy),
                  "actual birth pose did not mirror around the winning root");
            if(roundOwned){
                Check(o.StateTicks==state.RoundOutro.WinnerTick-declaredTick,"object logic must not clamp with its visual clock");
                Check(pose.AnimationTick==Math.Min(o.StateTicks-1,visualLength-1),"last authored pose was not held");
                observedAnimationTicks.Add(pose.AnimationTick);
                if(o.StateTicks>visualLength){
                    if(pastAir==0)restored.Add(BattleCheckpoint.Read(bytes));
                    pastAir++;
                }
            }
            poses++;
        }
    }
    var final=match.CurrentBattleState!;terminalFrame=final.Frame;
    Check(window>=0 && born>=0 && poses>0 && exact>0 && ends==1,"missing real winner creation or unique settlement");
    Check(terminalFrame==window+duration+1,"winner completion did not track authored lifetime");
    Check(final.Round.Outcome==(winner==0?RoundOutcome.P1Win:RoundOutcome.P2Win),"wrong completed winner");
    Check(final.SourceObjects is {Instances.Count:0},"winner object survived settlement");
    match.StartNextRound();
    Check(match.State.RoundNumber==2 && match.CurrentBattleState!.Frame==0 &&
          match.CurrentBattleState.SourceObjects is null,"winner objects leaked into the next round");
    string checkpointSha=Convert.ToHexString(SHA256.HashData(BattleCheckpoint.Write(final)));
    if(roundOwned) {
        Check(pastAir>0 && poses==duration-declaredTick,"fixture did not exercise held last pose through final live tick");
        evidence.Add(new {winner,window,born,poses,pastAir,observedAnimationTicks,exactRestoredFrames=exact,terminalFrame,
            finalCheckpointSha256=checkpointSha});
    } else evidence.Add(new {winner,window,born,poses,exactRestoredFrames=exact,terminalFrame,
        finalCheckpointSha256=checkpointSha});
}

File.WriteAllText(At("winner-outro-core-receipt.json"),JsonSerializer.Serialize(
    new {cases=evidence,planSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(At("source-object-plan.json"))))},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine("2/2 real MatchSession KO-to-winner lifecycles, isolated original configuration, no Windows or renderer claim.");
static void Check(bool ok,string failure){if(!ok)throw new InvalidOperationException(failure);}
