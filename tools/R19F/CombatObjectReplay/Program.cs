using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

bool f10=args.Length==2 && args[1]=="--f10";
bool f9=args.Length==2 && (args[1]=="--f9" || f10);
if(args.Length!=1 && !f9)throw new ArgumentException("Usage: CombatObjectReplay <generated R19-F6 combat fixture dir>");
string fighter=Read("fighter.json"),side=Read("source-object-plan.json");
var p1=FighterDataLoader.LoadDocument(fighter,"P1").Definition;
var p2=FighterDataLoader.LoadDocument(fighter,"P2").Definition;
var roster=new FightRoster(p1,p2);
var scoped=SourceObjectPlanLoader.Load(new(p1,side,"P1"),new(p2,side,"P2"))!;
var plan=scoped.ForRoster(roster);
foreach(int seat in new[]{0,1})foreach(string mode in new[]{"hit","guard","whiff","break","direct","latch"})Run(seat,mode);
if(f10)PauseClockChainCases.Run(roster,plan);
if(f9)GlobalChainCases.Run(Path.GetDirectoryName(Path.GetFullPath(args[0]))!,fighter,side);
Console.WriteLine("12/12 combined-fixture runs: actual MatchSession commits; same-configuration mid-round replay; no graphics claims.");

void Run(int seat,string mode)
{
    int distance=mode switch{"whiff"=>100,"break"=>60,"direct" or "latch"=>30,_=>40};
    var m=new MatchSession(new(),(_,_)=>roster,_=>new BattleState(0,[
        FighterState.Create(0,1000,-distance,Facing.Right),FighterState.Create(1,1000,distance,Facing.Left)],
        BattleState.CurrentStateVersion),sourceObjectsForRoster:scoped.ForRoster);
    m.StartMatch();
    var contacts=new List<(bool incoming,bool blocked,int amount,bool destroyed)>();
    var hits=new List<(string? id,int amount,int attackerStop,int targetStop)>();
    bool liveBank=false;bool guarding=mode=="guard";bool firstPose=false, extended=false, restarted=false;int replays=0;
    var frozen=new List<int>();BattleState? restored=null;
    var replay=new BattleSimulation(roster,sourceObjects:plan);
    for(int frame=0;frame<45;frame++){
        var a=InputBits.None;var b=InputBits.None;
        InputBits fwd=seat==0?InputBits.Right:InputBits.Left;
        if(mode!="direct" && frame==6)a=InputBits.LightKick;
        if(mode is "direct" or "latch" && frame==(mode=="latch"?8:9))a=fwd|InputBits.LightPunch;
        if(guarding && frame is >=7 and <=18)b=fwd;
        if(mode=="break" && frame is >=3 and <29 && (frame-3)%2==0)b=(seat==0?InputBits.Left:InputBits.Right)|InputBits.LightPunch;
        var input=new FrameInput(frame,seat==0?a:b,seat==1?a:b);
        m.StepExact(1,_=>input);
        var s=m.CurrentBattleState!;
        if(f9 && s.SourceObjects!.RootVariables is {} bank) {
            Check(bank[0]["var(8)"]==5 && bank[1]["var(8)"]==5,"source write order before CMD");
            Check(bank[1-seat]["var(7)"]==0,"other seat cannot see provider");
            liveBank|=bank[seat]["var(7)"]==2;
        }
        if(restored is not null) {
            restored=replay.Step(restored,input).State;
            Check(BattleCheckpoint.Write(s).AsSpan().SequenceEqual(BattleCheckpoint.Write(restored)),"mid-round checkpoint replay");
            replays++;
        } else if(frame==9)restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        foreach(var c in m.CurrentRound!.LastCommittedStep!.ObjectContacts) {
            Check(c.AttackerSeat==(c.Incoming?1-seat:seat) && c.TargetSeat==(c.Incoming?seat:1-seat),"owner credit");
            contacts.Add((c.Incoming,c.Blocked,c.Damage,c.Destroyed));
        }
        foreach(var e in m.LastEvents.Select(x=>x.RoundEvent).Where(x=>x.Type is BattleEventType.Hit or BattleEventType.Blocked)) {
            hits.Add((e.MoveId,e.Amount,s.Fighter(e.SourceFighterId).HitstopRemainingFrames,s.Fighter(e.TargetFighterId).HitstopRemainingFrames));
        }
        foreach(var pose in plan.CombatPoses(s)) {
            Check(pose.OwnerSeat==seat && pose.Animation==1804 && pose.SourceState==802,"owned body and real source animation");
            firstPose|=pose.AnimationTick==0;extended|=pose.AttackBoxes.Count>0;
            if(pose.HitstopRemaining>0)frozen.Add(pose.HitstopRemaining);
        }
    }
    var expected=mode switch {
        "hit" or "latch"=>new[]{(false,false,18,false)},"guard"=>[(false,true,2,false)],
        "break"=>[(true,false,15,false),(true,false,9,true)],_=>[]};
    Check(contacts.SequenceEqual(expected),$"{mode} actual contacts {string.Join(';',contacts)}");
    int lost=mode switch{"hit"=>18,"guard"=>2,"latch"=>f9?34:32,"direct"=>15,_=>0};
    Check(m.CurrentBattleState!.Fighter(1-seat).Health==1000-lost && m.CurrentBattleState!.Fighter(seat).Health==1000,"actual HP");
    var rootHits=hits.Where(x=>x.id=="F6OwnedState188").ToArray();
    Check(mode switch{"latch"=>rootHits.SequenceEqual([("F6OwnedState188",f9?16:14,2,f9?5:3)]),
        "direct"=>rootHits.SequenceEqual([("F6OwnedState188",15,3,3)]),_=>rootHits.Length==0},"activation-time root damage and pause");
    if(mode is "hit" or "guard") {
        int stop=guarding?1:3;
        Check(frozen.Contains(stop) && hits.Count==1 && hits[0].attackerStop==0 && hits[0].targetStop==(guarding?2:5),
            "object, attacker and defender clocks are independent");
    }
    Check(firstPose==(mode!="direct") && extended==(mode!="direct"),"native pose timeline");
    if(f9 && mode!="direct")Check(liveBank,"committed provider made the root observation live");
    Check(replays==35 && m.CurrentBattleState.SourceObjects!.Instances.All(x=>x.SourceId==61),"round retires body");
    m.RestartMatch();m.StepExact(1);
    restarted=m.CurrentBattleState!.SourceObjects!.Instances.Select(x=>x.InstanceId).SequenceEqual([1,2]);
    Check(restarted,"fresh allocator");
    Console.WriteLine($"seat={seat} case={mode} targetLoss={lost} contacts={string.Join(';',contacts)} checkpointFrames={replays}");
}
string Read(string name){var bytes=File.ReadAllBytes(Path.Combine(args[0],name));Console.WriteLine($"{name} sha256={Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()}");return System.Text.Encoding.UTF8.GetString(bytes);}
static void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
