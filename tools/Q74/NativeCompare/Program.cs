using System.Globalization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
bool cross=args.Length==3&&args[2]=="--cross";
if(args.Length!=2&&!cross)throw new ArgumentException("NativeCompare PRIVATE_OUTPUT PRIVATE_NATIVE_TRACE_DIRECTORY [--cross]");
byte[] Read(string file)=>File.ReadAllBytes(Path.Combine(args[0],file+".json"));
var p=cross?SourceActualNeutralProgram.ParseCrossingSession(Read("battle"),Read("root"),Read("motion"),Read("mixed"),
    Read("peer"),Read("session"),Read("roll")):SourceActualNeutralProgram.ParseRoundSession(Read("battle"),Read("root"),Read("motion"),Read("mixed"),Read("peer"),Read("session"));
int rows=0,wrong=0,checks=0,replayed=0;
const InputBits X=InputBits.LightPunch;
static int Mask(InputBits bits)=>(bits.HasFlag(InputBits.Left)?4:0)|(bits.HasFlag(InputBits.Right)?8:0)|
    (bits.HasFlag(InputBits.Down)?2:0)|(bits.HasFlag(X)?128:0)|(bits.HasFlag(InputBits.LightKick)?16:0);
// The two hosts generate keys independently. Only their observations meet.
IEnumerable<(InputBits A,InputBits D)> Commands(int seat,string owner,string mode,Func<float> distance,Func<int> facing)
{
    InputBits forward=seat==0?InputBits.Right:InputBits.Left;
    InputBits reverse=seat==0?InputBits.Left:InputBits.Right;
    if(owner!="long")
    {
        for(int tick=0;tick<250;tick++)
        {
            int first=mode=="late"?210:209;
            int last=owner=="kriz"?232:mode=="late"?215:216;
            bool guard=mode!="hit"&&tick>=first&&tick<=last;
            bool down=mode switch{"low"=>tick>209,"late"=>tick>210,"switch"=>tick>=213,_=>false};
            yield return (tick==209?X:0,guard?forward|(down?InputBits.Down:0):0);
        }
        yield break;
    }
    for(int t=0;t<209;t++)yield return (0,0);
    if(mode=="cross")
    {
        for(int t=0;t<40;t++)yield return (0,t==0?X|InputBits.LightKick:0);
        forward=facing()==1?InputBits.Right:InputBits.Left;
        reverse=facing()==1?InputBits.Left:InputBits.Right;
    }
    for(int t=0;t<36;t++)yield return (t is 0 or 8 or 16?X:0,0);
    while(distance()>57)yield return (0,reverse);
    yield return (0,0);
    for(int t=0;t<55;t++)yield return (0,t is 0 or 19?X:0);
    while(distance()>68)yield return (forward,0);
    yield return (0,0);
    for(int t=0;t<24;t++)yield return (t==0?X:0,t<=7?forward:0);
    foreach(bool low in new[]{true,false})
    {
        while(distance()>68)yield return low?(0,reverse):(forward,0);
        yield return (0,0);
        for(int t=0;t<40;t++)
            yield return (t<=23?reverse|(low&&t>0?InputBits.Down:0):0,t==0?X:0);
    }
}
foreach(string owner in cross?new[]{"long"}:new[]{"kriz","zero","long"})
foreach(int seat in new[]{0,1})
foreach(string mode in cross?new[]{"cross"}:owner=="long"?new[]{"round"}:owner=="zero"?new[]{"hit","late","switch"}:new[]{"hit","stand","low","late"})
{
    string name=$"{owner}-{seat}-{mode}";
    var trace=File.ReadLines(Path.Combine(args[1],name+".log")).Where(s=>s.StartsWith("Q74 ")).ToArray();
    int z=owner=="kriz"?1-seat:seat;
    int gap=cross?49:owner=="long"?45:owner=="zero"&&mode=="hit"?80:70;
    var sim=BattleSimulation.ForMixedOwnedBattle(p,z,new(-600,600,0,0));
    var state=sim.CreateOwnedBattleStart(-(gap/2),gap-gap/2,owner=="long"&&seat==1?1234567:1);
    float Position(int id)=>BitConverter.UInt32BitsToSingle(state.Fighter(id).SourceActualNeutralHost!.Root.PositionX);
    var diff=new Dictionary<string,(int Count,int First,string Details)>();
    int t=0;
    foreach(var (attack,guard) in Commands(seat,owner,mode,()=>Math.Abs(Position(1)-Position(0)),
        ()=>state.Fighter(seat).SourceActualNeutralHost!.Root.Facing))
    {
        if(t>=trace.Length)throw new ArgumentException("Incomplete native observation "+name);
        var input=new FrameInput(t,seat==0?attack:guard,seat==1?attack:guard);
        var snapshot=cross?BattleCheckpoint.Write(state):null;
        var step=sim.Step(state,input);
        if(cross)
        {
            var replay=BattleSimulation.ForMixedOwnedBattle(p,z,new(-600,600,0,0)).Step(BattleCheckpoint.Read(snapshot!),input);
            if(!BattleCheckpoint.Write(step.State).SequenceEqual(BattleCheckpoint.Write(replay.State))||
                !step.Events.SequenceEqual(replay.Events)||!BattleCheckpoint.Write(state).SequenceEqual(snapshot!))
                throw new Exception("Crossing round rollback drift");
            replayed++;
        }
        state=step.State;
        var fields=trace[t].Split(' ');
        if(int.Parse(fields[1])!=t)throw new ArgumentException("Native source clock discontinuity.");
        var obs=fields.Skip(2).Select(w=>w.Split('=')).ToDictionary(k=>k[0],v=>v[1].Split('/'));
        void Check<T>(string key,T engine,T core) where T:IEquatable<T>
        {
            checks++;
            if(engine.Equals(core))return;
            wrong++;
            if(diff.TryGetValue(key,out var old))diff[key]=(old.Count+1,old.First,old.Details);
            else diff[key]=(1,t,$"native={engine} core={core}");
        }
        if(owner=="long")
        {
            Check("A key",int.Parse(obs["input"][0]),Mask(attack));
            Check("D key",int.Parse(obs["input"][1]),Mask(guard));
        }
        var zp=state.Fighter(z).SourceActualNeutralHost!;
        Check("round",int.Parse(obs["round"][0]),zp.OwnedRound!.Countdown switch{>3=>0,>0=>1,_=>2});
        Check("helpers",int.Parse(obs["helpers"][0]),zp.Root.Owned!.HelperId==0?0:1);
        for(int i=0;i<2;i++)
        {
            var actor=state.Fighter(i==0?seat:1-seat);
            var host=actor.SourceActualNeutralHost!;
            var f=host.Root;
            string key=i==0?"A":"D";
            var data=obs[key];
            if(cross)Check(key+" facing",int.Parse(obs["facing"][i]),f.Facing);
            Check(key+" state",int.Parse(data[0]),f.State);
            Check(key+" time",int.Parse(data[1]),f.Time);
            Check(key+" AIR",int.Parse(data[2]),f.Animation);
            Check(key+" control",bool.Parse(data[3]),host.OwnedRound!.Control);
            var posture=host.OwnedRound.Guard?.Posture??host.OwnedRound.GuardHit?.Reaction.Posture??"S";
            Check(key+" posture",int.Parse(data[4]),posture=="C"?2:1);
            Check(key+" X",float.Parse(data[5]),BitConverter.UInt32BitsToSingle(f.PositionX));
            Check(key+" velocity",float.Parse(data[6]),BitConverter.UInt32BitsToSingle(f.VelocityX));
            Check(key+" life",int.Parse(obs["life"][i]),actor.Health);
            Check(key+" power",int.Parse(obs["pow"][i]),f.Power);
            if(i==0||owner=="long")Check(key+" pause",int.Parse(obs[i==0?"hp":"dhp"][0]),actor.HitstopRemainingFrames);
        }
        rows++;t++;
    }
    if(cross)
    {
        var a=state.Fighter(seat);
        var b=state.Fighter(1-seat);
        var za=a.SourceActualNeutralHost!;
        var kb=b.SourceActualNeutralHost!;
        if(za.Root.Facing!=(seat==0?-1:1)||kb.Root.Facing!=-za.Root.Facing||za.Root.State!=0||kb.Root.State!=0||
            za.OwnedRound is not {Control:true,Hits:3,Blocks:1,Cancels:2}||
            kb.OwnedRound is not {Control:true,Hits:2,Blocks:2,Cancels:1}||
            a.Health!=1440||b.Health!=1032||a.Power!=302||b.Power!=142)
            throw new Exception("Incomplete crossing round");
    }
    if(t!=trace.Length)throw new ArgumentException("Native observation has trailing rows "+name);
    Console.WriteLine($"{name} {trace.Length} steps, differing fields {diff.Count}");
    foreach(var (field,d) in diff)Console.WriteLine($"  {field} count={d.Count} first={d.First} {d.Details}");
}
Console.WriteLine($"compared {rows} steps, {checks} fields, {wrong} differences, {replayed} replays");
if(wrong!=0)Environment.ExitCode=1;
