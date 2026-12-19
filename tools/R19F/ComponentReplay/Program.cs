using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

bool effects=args.Length==2 && args[1]=="--effects";
if(args.Length!=1 && !effects)throw new ArgumentException("Pass the generated original component directory.");
string At(string name)=>Path.Combine(args[0],name);
var f=FighterDataLoader.LoadDocument(File.ReadAllText(At("fighter.json")),"LanternPilot original").Definition;
var roster=new FightRoster(f,f);var doc=new SourceObjectPlanDocument(f,File.ReadAllText(At("source-object-plan.json")),"original full graph");
var isolated=SourceObjectPlanLoader.Load(doc,doc)!;var plan=isolated.ForRoster(roster);
var evidence=new List<object>();var mirror=new Dictionary<(int Frame,int Created,int State,int Ordinal),(long X,long Y)>();
foreach(int seat in new[]{0,1})Run(seat,false);
foreach(int seat in new[]{0,1})Run(seat,true);
File.WriteAllText(At("core-execution.json"),JsonSerializer.Serialize(new {cases=evidence,sourceSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(At("fighter.json"))))},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine("4/4 actual MatchSession component cases, both source entries and seats, interruption and byte-exact restore.");

void Check(bool ok,string message){if(!ok)throw new Exception(message);}
void Run(int seat,bool interrupt)
{
    int distance=interrupt?24:120;
    var match=new MatchSession(new(),(_,_)=>roster,_=>new BattleState(0,[
        FighterState.Create(0,1000,-distance,Facing.Right),FighterState.Create(1,1000,distance,Facing.Left)],30),sourceObjectsForRoster:isolated.ForRoster);
    match.StartMatch();var replay=new BattleSimulation(roster,sourceObjects:plan);
    BattleState? restored=null;var states=new HashSet<int>();var births=new Dictionary<int,int>();int exact=0,poses=0;
    var effectBirths=new Dictionary<int,SourceExplodOwner>();
    for(int frame=0;frame<96;frame++){
        var own=frame switch{2 or 60=>InputBits.LightPunch,30 when !interrupt=>InputBits.HeavyPunch,_=>InputBits.None};
        if(interrupt && frame!=2)own=0;
        var foe=interrupt && frame==0?InputBits.HeavyPunch:InputBits.None;
        var input=new FrameInput(frame,seat==0?own:foe,seat==1?own:foe);
        match.StepExact(1,_=>input);var state=match.CurrentBattleState!;
        if(restored is not null){restored=replay.Step(restored,input).State;Check(BattleCheckpoint.Write(state).SequenceEqual(BattleCheckpoint.Write(restored)),"component checkpoint diverged");exact++;}
        if(frame==6)restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        foreach(var e in state.SourceObjects?.Explods?.Instances??[]) {
            if(e.Owner.Seat!=seat)continue;
            effectBirths.TryAdd(e.InstanceId,e.Owner);
            Check(e.SourceId==88 && e.Animation==3300 && e.AnimationTick>=0 && e.AnimationTick<4,"effect lost its owned source animation");
        }
        var items=state.SourceObjects!.Instances.Where(o=>o.OwnerSeat==seat).ToArray();
        int ordinal=0;
        foreach(var item in items){
            Check(item.SourceId==76,"unrelated object supplied the component");births.TryAdd(item.InstanceId,item.CreatedFrame);states.Add(item.StateNumber);
            var pose=plan.VisualPoses(state).Single(p=>p.InstanceId==item.InstanceId);
            Check(pose.Animation==(item.StateNumber==703?2202:2201) && pose.X==item.Space!.Value.X && pose.Y==item.Space.Value.Y,"runtime presentation disconnected from source state");poses++;
            if(!interrupt){
                var key=(frame,item.CreatedFrame,item.StateNumber,ordinal++);
                if(seat==0)mirror[key]=(pose.X.RawValue,pose.Y.RawValue);
                else {var expected=mirror[key];Check(pose.X.RawValue==-expected.X && pose.Y.RawValue==expected.Y,"two-seat source trajectories failed mirror equality");}
            }
        }
        if(interrupt && frame>=4)Check(state.Fighter(seat).Health==987,"source action was not actually interrupted by the opponent strike");
    }
    var final=match.CurrentBattleState!;
    if(effects){Check(final.SourceObjects?.Explods?.Instances.Count is null or 0,"effect leaked after finite lifecycle");
        if(!interrupt)Check(effectBirths.Count==7 && effectBirths.Values.Count(o=>o.HelperId.HasValue)==5,"actual root/helper Explod creation chain missing");}
    Check(final.SourceObjects!.Instances.All(o=>o.OwnerSeat!=seat),"object did not finish its authored lifecycle");
    if(interrupt)Check(births.Count==0,"interrupted root created a future object");
    else Check(births.Count==5 && states.SetEquals(new[]{701,702,703}),"source entry or predecessor missing from actual execution");
    var receipt=new {seat,mode=interrupt?"interrupted-before-creation":"complete-both-entries",births=births.Values.Order().ToArray(),executedStates=states.Order().ToArray(),poses,exactRestoredFrames=exact,
        finalCheckpointSha256=Convert.ToHexString(SHA256.HashData(BattleCheckpoint.Write(final)))};
    if(effects)evidence.Add(new {receipt,effectInstances=effectBirths.Count});else evidence.Add(receipt);
}
