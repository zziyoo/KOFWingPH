using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length is <2 or >3)throw new ArgumentException("Pass pinned source RNG observations, generated original ZIP directory and optional pinned VarRandom observations.");
void Check(bool ok,string why){if(!ok)throw new Exception(why);}
using var reference=JsonDocument.Parse(File.ReadAllText(args[0]));
Check(reference.RootElement.GetProperty("referenceBlob").GetString()=="a741eab79603480e04b31b126971a21dcec71e7c","wrong public source identity");
int observations=0;
foreach(var c in reference.RootElement.GetProperty("cases").EnumerateArray()){
    var cursor=new SourceRandomFrame(SourceRandomState.Begin(c.GetProperty("Initial").GetInt32()));
    foreach(var draw in c.GetProperty("Draws").EnumerateArray()){
        Check(cursor.Next()==draw.GetProperty("Value").GetInt32() && cursor.State.Seed==draw.GetProperty("Seed").GetInt32(),"source RNG value/position differs");observations++;
    }
}
var samples=reference.RootElement.GetProperty("cases").EnumerateArray().Single(c=>c.GetProperty("Initial").GetInt32()==1).GetProperty("Draws");
using var ranges=args.Length==3?JsonDocument.Parse(File.ReadAllText(args[2])):null;
int rangeObservations=0;
JsonElement RangeSamples(int variant)=>ranges!.RootElement.GetProperty("cases").EnumerateArray().Single(c=>
    c.GetProperty("Initial").GetInt32()==1 && MatchesRange(c.GetProperty("Range"),variant)).GetProperty("Draws");
bool MatchesRange(JsonElement r,int variant)=>variant==0?r.ValueKind==JsonValueKind.Null:r.ValueKind==JsonValueKind.Array &&
    (variant==1?r.GetArrayLength()==2 && r[0].GetInt32()==19 && r[1].GetInt32()==-13:r.GetArrayLength()==1 && r[0].GetInt32()==37);
if(ranges is not null){
    Check(ranges.RootElement.GetProperty("commonBlob").GetString()=="a741eab79603480e04b31b126971a21dcec71e7c" &&
        ranges.RootElement.GetProperty("controllerBlob").GetString()=="f8e6981c11a59f191220192473ba185c3e5bb9f1","wrong VarRandom source identity");
    foreach(var c in ranges.RootElement.GetProperty("cases").EnumerateArray()){
        var bounds=c.GetProperty("Range");int lo=0,hi=1000;
        if(bounds.ValueKind!=JsonValueKind.Null){hi=bounds[0].GetInt32();if(bounds.GetArrayLength()==2){lo=hi;hi=bounds[1].GetInt32();}}
        var cursor=new SourceRandomFrame(SourceRandomState.Begin(c.GetProperty("Initial").GetInt32()));
        foreach(var draw in c.GetProperty("Draws").EnumerateArray()){
            Check(cursor.NextRange(lo,hi)==draw.GetProperty("Value").GetInt32() && cursor.State.Seed==draw.GetProperty("Seed").GetInt32(),"VarRandom range value/position differs");rangeObservations++;
        }
    }
}
string At(string leaf)=>Path.Combine(args[1],leaf);
var fighter=FighterDataLoader.LoadDocument(File.ReadAllText(At("fighter.json")),"original shared-stream source").Definition;
var roster=new FightRoster(fighter,fighter);
var document=new SourceObjectPlanDocument(fighter,File.ReadAllText(At("source-object-plan.json")),"original complete graph");
var plan=SourceObjectPlanLoader.Load(document,document)!.ForRoster(roster);
var cases=new List<object>();
foreach(int seatMask in new[]{1,2,3})foreach(bool swap in new[]{false,true}){
    int used=0,exact=0;
    var stage=new StageDefinition(-640,640,0,1);
    BattleState Birth(MatchRules _)=>new(0,[FighterState.Create(0,1000,swap?300:-300,swap?Facing.Left:Facing.Right),
        FighterState.Create(1,1000,swap?-300:300,swap?Facing.Right:Facing.Left)],30);
    var match=new MatchSession(new(roundTimeSeconds:20),(_,_)=>roster,initialStateFactory:Birth,
        stageFactory:_=>stage,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
    match.StartMatch();
    var shadow=new BattleSimulation(roster,stage,sourceObjects:plan,sourceRandomSeed:997);
    int Next(int variant)=> (ranges is null?samples:RangeSamples(variant))[used++].GetProperty("Value").GetInt32();
    for(int tick=0;tick<7;tick++){
        var before=match.CurrentBattleState!;
        var input=new FrameInput(before.Frame,tick==0 && (seatMask&1)!=0?InputBits.LightPunch:0,
            tick==0 && (seatMask&2)!=0?InputBits.LightPunch:0);
        match.StepExact(1,inputProvider:_=>input);
        var state=match.CurrentBattleState!;
        var restored=shadow.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(before)),input).State;
        Check(BattleCheckpoint.Write(state).SequenceEqual(BattleCheckpoint.Write(restored)),"new simulator did not resume the actual source stream");exact++;
        for(int seat=0;seat<2;seat++)if((seatMask&(1<<seat))!=0){
            var bank=state.Fighter(seat).SourceAction!.Variables;
            Check(bank["var(8)"]==Next(0) && bank["var(9)"]==Next(1),"root controller consumption/order differs from public stream");
        }
        foreach(var item in state.SourceObjects?.Instances??[]){
            Check(item.StateNumber==701,"unexpected early authored state transition");
            // Source-clocked root-controller births run their time=0 body once
            // after the older instances; they do not sample newborn CMD input.
            if(item.CreatedFrame==before.Frame)Check(item.StateTicks==1,"clocked helper birth missed its source body");
            Check(item.Execution.Variables["var(3)"]==Next(2),"helper drew from a separate or reordered stream");
        }
        Check(state.SourceRandom!.Value.Draws==used && state.SourceRandom.Value.Seed==samples[used-1].GetProperty("Seed").GetInt32(),"extra/missing source draws");
    }
    var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
    for(int tick=0;tick<32;tick++){
        match.StepExact(1);replay=shadow.Step(replay,FrameInput.Empty(replay.Frame)).State;
        Check(BattleCheckpoint.Write(match.CurrentBattleState!).SequenceEqual(BattleCheckpoint.Write(replay)),"later source transition/retirement replay differs");exact++;
    }
    cases.Add(new{seatMask,swap,referenceMatchedDraws=used,exactRestoredFrames=exact,
        finalDraws=match.CurrentBattleState!.SourceRandom!.Value.Draws});
}
File.WriteAllText(At(ranges is null?"shared-random-runtime-receipt.json":"var-random-runtime-receipt.json"),JsonSerializer.Serialize(new{observations,rangeObservations,cases},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"{observations} pinned RNG observations, {rangeObservations} pinned VarRandom observations; {cases.Count}/6 original unified-ZIP MatchSession cases, 234 byte-exact replay frames.");
