using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=2)throw new ArgumentException("Pass pinned source RNG observations and the generated original ZIP directory.");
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
    int Next()=>samples[used++].GetProperty("Value").GetInt32();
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
            Check(bank["var(8)"]==Next() && bank["var(9)"]==Next(),"root controller consumption/order differs from public stream");
        }
        foreach(var item in state.SourceObjects?.Instances??[]){
            Check(item.StateNumber==701,"unexpected early authored state transition");
            // Source-clocked root-controller births run their time=0 body once
            // after the older instances; they do not sample newborn CMD input.
            if(item.CreatedFrame==before.Frame)Check(item.StateTicks==1,"clocked helper birth missed its source body");
            Check(item.Execution.Variables["var(3)"]==Next(),"helper drew from a separate or reordered stream");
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
File.WriteAllText(At("shared-random-runtime-receipt.json"),JsonSerializer.Serialize(new{observations,cases},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"{observations} pinned RNG observations; {cases.Count}/6 real unified-ZIP MatchSession cases, 234 byte-exact replay frames.");
