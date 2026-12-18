using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Input;

var f=FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(args[0],"fighter.json")),"owned").Definition;
var r=new FightRoster(f,f);
var raw=File.ReadAllText(Path.Combine(args[0],"source-object-plan.json"));
var d=new SourceObjectPlanDocument(f,raw,"owned");
var p=SourceObjectPlanLoader.Load(d,d)!.ForRoster(r);
var sim=new BattleSimulation(r,sourceObjects:p);
var s=BattleState.CreateDefault();
BattleState? copy=null;var seen=new HashSet<(int,int)>();int replay=0;var ids=new Dictionary<int,int>();
for(int t=0;t<26;t++){
    var input=new FrameInput(s.Frame,0,0);
    s=sim.Step(s,input).State;
    if(copy!=null){copy=sim.Step(copy,input).State;if(!BattleCheckpoint.Write(copy).SequenceEqual(BattleCheckpoint.Write(s)))throw new Exception("checkpoint diverged");replay++;}
    foreach(int seat in new[]{0,1}){
        var o=s.SourceObjects!.Instances.Single(i=>i.OwnerSeat==seat && i.SourceId==71);
        if(o.Execution.StateType!="C" || o.Flow?.StateOwnerSeat!=seat || o.StateTicks<1 || o.StateNumber is not (901 or 907))throw new Exception("state/owner/clock");
        if(ids.TryGetValue(seat,out var id)&&id!=o.InstanceId)throw new Exception("identity changed across transition");
        ids[seat]=o.InstanceId;seen.Add((seat,o.StateNumber));
    }
    if(copy==null && s.SourceObjects!.Instances.Any(i=>i.StateNumber==907))copy=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
}
if(seen.Count!=4||replay<15)throw new Exception("insufficient runtime evidence");
Console.WriteLine($"two seats x two real object states: {seen.Count}/4; mid-transition checkpoint {replay}/{replay} exact frames.");
