using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Original R19-F6 neutral compile output. No synthesized FighterDefinition or program.
if(args.Length!=1)throw new ArgumentException("Usage: NeutralObjectReplay <generated neutral fixture directory>");
string fighter=Read("fighter.json"),side=Read("source-object-plan.json");
foreach(int seat in new[]{0,1})foreach(bool latched in new[]{false,true})Run(seat,latched);
Console.WriteLine("PASS: 4/4 generated neutral MatchSession input/activation/settlement/restart cases (Core only).");

void Run(int seat,bool latched)
{
    var a=FighterDataLoader.LoadDocument(fighter,"P1").Definition;
    var b=FighterDataLoader.LoadDocument(fighter,"P2").Definition;
    var combined=SourceObjectPlanLoader.Load(new(a,side,"P1 sidecar"),new(b,side,"P2 sidecar"))!;
    var roster=new FightRoster(a,b);
    var match=new MatchSession(new(),(_,_)=>roster, _=>new BattleState(0,[
        FighterState.Create(0,1000,-20,Facing.Right),FighterState.Create(1,1000,20,Facing.Left)],
        BattleState.CurrentStateVersion),sourceObjectsForRoster:combined.ForRoster);
    var hits=new List<(int damage,int actorStop,int targetStop)>();
    var moves=new HashSet<string>(); bool numericProvider=false;
    BattleState State()=>match.CurrentBattleState!;
    void Step(InputBits own=0)
    {
        match.StepExact(1,i=>new(i,seat==0?own:0,seat==1?own:0));
        var s=State();var actor=s.Fighter(seat);var target=s.Fighter(1-seat);
        if(actor.MoveId is string id)moves.Add(id);
        numericProvider |= s.SourceObjects!.ReadUnique(seat,62,"var(0)") is {Kind:SourceObjectReadKind.Found,Value:6};
        foreach(var e in match.LastEvents.Select(x=>x.RoundEvent).Where(e=>e.Type==BattleEventType.Hit)) {
            Check(e.SourceFighterId==seat && e.TargetFighterId==1-seat && e.MoveId=="F6OwnedState188","actual root event");
            hits.Add((e.Amount,actor.HitstopRemainingFrames,target.HitstopRemainingFrames));
        }
    }
    match.StartMatch();Step();
    Check(State().SourceObjects!.Instances.Select(x=>(x.OwnerSeat,x.SourceId)).SequenceEqual([(0,61),(1,61)]),"two automatically created helpers");
    Step(InputBits.LightKick);
    var forward=seat==0?InputBits.Right:InputBits.Left;
    if(latched) { Step(); Step(forward|InputBits.LightPunch); Step();Step(); }
    else {for(int i=0;i<5;i++)Step(); Step(forward|InputBits.LightPunch);}
    for(int i=0;i<16;i++)Step();
    var expected=(damage:latched?14:15,actorStop:latched?2:3,targetStop:3);
    Check(moves.SetEquals(["F6OwnedState181","F6OwnedState188"]),"summon and attack source actions");
    Check(numericProvider && State().SourceObjects!.ReadUnique(seat,62,"var(0)").Kind==SourceObjectReadKind.Missing,"numeric provider wrote its own slot then expired");
    Check(hits.SequenceEqual([expected]),$"single event and activation-time pauses, got {string.Join(';',hits)}");
    Check(State().Fighter(1-seat).Health==1000-expected.damage,"actual health");
    match.RestartMatch();Step();
    Check(State().SourceObjects!.Instances.Select(x=>x.InstanceId).SequenceEqual([1,2]),"round restarts clean");
    Console.WriteLine($"seat={seat} path={(latched?"object-latch":"direct")} damage={expected.damage} actorStop={expected.actorStop} defenderStop={expected.targetStop}");
}
string Read(string name)
{
    var path=Path.Combine(args[0],name);var bytes=File.ReadAllBytes(path);
    Console.WriteLine($"{name} sha256={Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()}");
    return System.Text.Encoding.UTF8.GetString(bytes);
}
static void Check(bool yes,string explanation)
{
    if(!yes)throw new InvalidOperationException(explanation);
}
